using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace pengdows.efcore.adonet.Query;

/// <summary>EF's relational postprocessing, with a type-mapping pass that knows the core's own SQL expressions.</summary>
internal sealed class AdoNetQueryTranslationPostprocessor(
    QueryTranslationPostprocessorDependencies dependencies,
    RelationalQueryTranslationPostprocessorDependencies relationalDependencies,
    RelationalQueryCompilationContext queryCompilationContext,
    IAdoNetDialect dialect)
    : RelationalQueryTranslationPostprocessor(dependencies, relationalDependencies, queryCompilationContext)
{
    public override Expression Process(Expression query)
    {
        var processed = base.Process(query);
        if ((dialect.Sql.LateralJoins == null) && LateralJoinFinder.Finds(processed))
        {
            throw new LateralJoinNotSupportedException(
                $"This query joins a subquery correlated with the rows before it (a lateral join, EF's APPLY), which {dialect.Name} doesn't have.");
        }

        if (!dialect.Sql.SupportsOuterReferencesInDerivedTables
            && OuterReferenceInDerivedTableFinder.Finds(
                processed,
                dialect.Sql.LimitInPredicateSubqueries,
                dialect.Sql.CorrelatedDerivedTablesOutsideSetOperations))
        {
            throw new OuterReferenceInDerivedTableNotSupportedException(
                $"This query reads the outer row from inside a derived table (a subquery in FROM), which {dialect.Name} doesn't allow.");
        }

        if (!dialect.Sql.SupportsWindowFunctions && WindowFunctionFinder.Finds(processed))
        {
            throw new WindowFunctionNotSupportedException(
                $"This query needs a window function (ROW_NUMBER() OVER, for the first rows of each group), which {dialect.Name} doesn't have.");
        }

        return processed;
    }

    protected override Expression ProcessTypeMappings(Expression expression)
        => new AdoNetTypeMappingPostprocessor(
            Dependencies,
            RelationalDependencies,
            RelationalQueryCompilationContext,
            dialect.Sql.Json).Process(expression);
}

/// <summary>
///     A row value has no type mapping of its own: it is written from its values, each of which has one. A JSON array table
///     over a parameter takes its element type from how the query uses the elements, and the parameter is then serialized as a
///     JSON array of that type; the element columns read out of it take the same type.
///     Behaviour reference (not copied): EF Core's SQLite provider (MIT, .NET Foundation):
///     https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Query/Internal/SqliteTypeMappingPostprocessor.cs
/// </summary>
internal sealed class AdoNetTypeMappingPostprocessor(
    QueryTranslationPostprocessorDependencies dependencies,
    RelationalQueryTranslationPostprocessorDependencies relationalDependencies,
    RelationalQueryCompilationContext queryCompilationContext,
    JsonSyntax? json)
    : RelationalTypeMappingPostprocessor(dependencies, relationalDependencies, queryCompilationContext)
{
    private readonly Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSource _typeMappingSource
        = relationalDependencies.TypeMappingSource;

    private readonly Microsoft.EntityFrameworkCore.Metadata.IModel _model = queryCompilationContext.Model;

    // The element type mappings of the JSON array tables in the SELECT being visited, by alias.
    private Dictionary<string, Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping>? _arrayTables;
    private readonly Dictionary<(string Alias, string Column), Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping> _valueMappings = [];

    protected override bool TryGetInferredTypeMapping(
        string tableAlias,
        string columnName,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping? inferredTypeMapping)
    {
        try
        {
            return base.TryGetInferredTypeMapping(tableAlias, columnName, out inferredTypeMapping);
        }
        catch (InvalidOperationException exception) when (
            exception.Message.Contains("Conflicting type mappings were inferred for column", StringComparison.Ordinal))
        {
            return _valueMappings.TryGetValue((tableAlias, columnName), out inferredTypeMapping);
        }
    }

    protected override Expression VisitExtension(Expression expression)
    {
        if (expression is ValuesExpression values)
        {
            if (values.RowValues is { Count: > 0 } rows)
            {
                for (var index = 0; index < values.ColumnNames.Count; index++)
                {
                    var value = rows.Select(row => row.Values[index]).FirstOrDefault(candidate => candidate.Type != typeof(object));
                    if (value is not null
                        && _typeMappingSource.FindMapping(value.Type, _model) is { } mapping)
                    {
                        _valueMappings[(values.Alias, values.ColumnNames[index])] = mapping;
                    }
                }
            }
            else if (values.ValuesParameter is { } parameter)
            {
                var parameterType = parameter.Type;
                var elementType = parameterType.IsArray
                    ? parameterType.GetElementType()
                    : parameterType.GetInterfaces().Append(parameterType)
                        .FirstOrDefault(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                        ?.GetGenericArguments()[0];
                if (elementType is not null
                    && _typeMappingSource.FindMapping(elementType, _model) is { } valueElementMapping)
                {
                    _valueMappings[(values.Alias, "Value")] = valueElementMapping;
                }
            }
        }

        if (expression is RowValueSqlExpression rowValue)
        {
            return rowValue.Update(rowValue.Values.Select(value => (SqlExpression)Visit(value)).ToList());
        }

        if (expression is JsonArrayTableExpression jsonTable)
        {
            return WithElementType(jsonTable, FindElementMapping(jsonTable));
        }

        if (expression is SelectExpression select)
        {
            return VisitSelectWithArrayMappings(select);
        }

        if (expression is ColumnExpression { Name: JsonArrayTableExpression.ValueColumn } valueColumn
            && _arrayTables?.TryGetValue(valueColumn.TableAlias, out var elementMapping) is true)
        {
            var typedColumn = valueColumn.TypeMapping == null
                ? valueColumn.ApplyTypeMapping(elementMapping)
                : valueColumn;
            var elementType = Nullable.GetUnderlyingType(elementMapping.ClrType) ?? elementMapping.ClrType;
            var conversion = elementType == typeof(byte[]) ? json?.ArrayElementsBinaryValue
                : elementType == typeof(DateTime) ? json?.ArrayElementsDateTimeFromText
                : elementType == typeof(DateTimeOffset) ? json?.ArrayElementsDateTimeOffsetFromText
                : elementType == typeof(TimeOnly) ? json?.ArrayElementsTimeOnlyFromText
                : elementType == typeof(Guid) ? json?.ArrayElementsGuidFromText
                : null;
            return conversion != null
                ? SqlTemplate.Call(
                    RelationalDependencies.SqlExpressionFactory,
                    conversion,
                    [typedColumn],
                    elementMapping.ClrType,
                    elementMapping)!
                : typedColumn;
        }

        return base.VisitExtension(expression);
    }

    private Expression VisitSelectWithArrayMappings(SelectExpression select)
    {
        var outerMappings = _arrayTables;
        var localMappings = outerMappings;
        foreach (var table in select.Tables.OfType<JsonArrayTableExpression>())
        {
            var mapping = FindElementMapping(table);
            if (mapping == null)
            {
                continue;
            }

            localMappings ??= new Dictionary<string, Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping>(outerMappings ?? []);
            localMappings[table.Alias] = mapping;
        }

        _arrayTables = localMappings;
        try
        {
            return base.VisitExtension(select);
        }
        finally
        {
            _arrayTables = outerMappings;
        }
    }

    // A column collection's element mapping comes from the model; a parameter's is inferred from its use, or else the default
    // for the element type.
    private Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping? FindElementMapping(JsonArrayTableExpression table)
        => table.ElementTypeMapping
            ?? (TryGetInferredTypeMapping(table.Alias, JsonArrayTableExpression.ValueColumn, out var inferred) ? inferred : null)
            ?? _typeMappingSource.FindMapping(JsonArrayTableExpression.ElementType(table.Json.Type), _model);

    private JsonArrayTableExpression WithElementType(
        JsonArrayTableExpression table,
        Microsoft.EntityFrameworkCore.Storage.RelationalTypeMapping? elementMapping)
    {
        // A parameter is mapped before it is visited: EF refuses one without a mapping.
        var json = table.Json is SqlParameterExpression { TypeMapping: null } parameter && (elementMapping != null)
            ? parameter.ApplyTypeMapping(_typeMappingSource.FindMapping(parameter.Type, _model, elementMapping))
            : table.Json;
        return table.Update((SqlExpression)Visit(json), elementMapping);
    }
}

/// <summary>Whether a translated query holds a CROSS or OUTER APPLY of a subquery: of a plain table, it is an ordinary join.</summary>
internal sealed class LateralJoinFinder : ExpressionVisitor
{
    private bool _found;

    public static bool Finds(Expression expression)
    {
        var finder = new LateralJoinFinder();
        finder.Visit(expression);
        return finder._found;
    }

    public override Expression? Visit(Expression? node)
    {
        if (_found)
        {
            return node;
        }

        if (node is CrossApplyExpression { Table: not TableExpression } or OuterApplyExpression { Table: not TableExpression })
        {
            _found = true;
            return node;
        }

        // A shaped query isn't visited as a whole: its query and its shaper (which holds collection subqueries) are.
        if (node is ShapedQueryExpression shaped)
        {
            Visit(shaped.QueryExpression);
            Visit(shaped.ShaperExpression);
            return node;
        }

        return base.Visit(node);
    }
}

/// <summary>A query that needs a lateral join, on a database that has none: the dialect's capability, not a translation bug.</summary>
internal sealed class LateralJoinNotSupportedException(string message) : InvalidOperationException(message);

/// <summary>A query that needs a window function, on a database that has none: the dialect's capability, not a translation bug.</summary>
internal sealed class WindowFunctionNotSupportedException(string message) : InvalidOperationException(message);

/// <summary>Whether a translated query has a window function (EF's ROW_NUMBER() OVER) anywhere in it.</summary>
internal sealed class WindowFunctionFinder : ExpressionVisitor
{
    private bool _found;

    public static bool Finds(Expression expression)
    {
        var finder = new WindowFunctionFinder();
        finder.Visit(expression);
        return finder._found;
    }

    public override Expression? Visit(Expression? node)
    {
        if (_found)
        {
            return node;
        }

        if (node is RowNumberExpression)
        {
            _found = true;
            return node;
        }

        return node is ShapedQueryExpression shaped
            ? shaped.Update(Visit(shaped.QueryExpression)!, Visit(shaped.ShaperExpression)!)
            : base.Visit(node);
    }
}

/// <summary>
///     Whether a translated query has a derived table (a subquery, set operation or VALUES in FROM, joined other than laterally,
///     or a paged IN subquery the SQL generator writes as one) in
///     which anything, at any depth, reads a column of a table outside it. A lateral join reads the rows before it by
///     definition, and is refused on its own where the database has none.
/// </summary>
internal sealed class OuterReferenceInDerivedTableFinder(bool limitInPredicateSubqueries, bool correlatedOutsideSetOperations) : ExpressionVisitor
{
    private bool _found;

    // Inside a set operation (UNION and the like) SQLite evaluates a correlated derived table once, not per outer row, so any
    // outer read there is refused, not only a lateral one.
    private int _setOperationDepth;

    // Where the database can't page under IN, a paged IN subquery is written as a derived table (the SQL generator's
    // GenerateIn), so it is checked as one.
    public static bool Finds(Expression expression, bool limitInPredicateSubqueries, bool correlatedOutsideSetOperations)
    {
        var finder = new OuterReferenceInDerivedTableFinder(limitInPredicateSubqueries, correlatedOutsideSetOperations);
        finder.Visit(expression);
        return finder._found;
    }

    public override Expression? Visit(Expression? node)
    {
        if (_found)
        {
            return node;
        }

        if (node is ShapedQueryExpression shaped)
        {
            Visit(shaped.QueryExpression);
            Visit(shaped.ShaperExpression);
            return node;
        }

        if (!limitInPredicateSubqueries
            && (node is InExpression { Subquery: { } paged })
            && ((paged.Limit != null) || (paged.Offset != null))
            && ReadsOutside(paged))
        {
            _found = true;
            return node;
        }

        if (node is SetOperationBase)
        {
            _setOperationDepth++;
            try
            {
                return base.Visit(node);
            }
            finally
            {
                _setOperationDepth--;
            }
        }

        if (node is SelectExpression select)
        {
            foreach (var table in select.Tables)
            {
                if (table is CrossApplyExpression or OuterApplyExpression)
                {
                    continue;
                }

                var inner = Unwrap(table);
                var refused = correlatedOutsideSetOperations
                    // Where a correlated derived table is allowed, it may read an enclosing query's row, but not a table beside it,
                    // and never one inside a set operation (any table there, a JSON array table included).
                    ? (_setOperationDepth > 0 && inner is not TableExpression && ReadsOutside(inner))
                        || ((inner is SelectExpression or SetOperationBase or ValuesExpression) && ReadsSiblings(inner, select.Tables))
                    : (inner is SelectExpression or SetOperationBase or ValuesExpression) && ReadsOutside(inner);
                if (refused)
                {
                    _found = true;
                    return node;
                }
            }
        }

        return base.Visit(node);
    }

    private static TableExpressionBase Unwrap(TableExpressionBase table)
        => table is JoinExpressionBase join ? join.Table : table;

    // A derived table in FROM may read the rows of a table beside it in the same FROM (a lateral join, which SQLite refuses).
    // A correlated derived table inside a subquery reads an enclosing query's rows, which SQLite accepts.
    private static bool ReadsSiblings(TableExpressionBase derived, IReadOnlyList<TableExpressionBase> tables)
    {
        var aliases = new AliasCollector();
        aliases.Visit(derived);
        var siblings = tables
            .Select(Unwrap)
            .Where(table => !ReferenceEquals(table, derived) && table.Alias is not null)
            .Select(table => table.Alias!)
            .ToHashSet();
        return aliases.Read.Except(aliases.Defined).Any(siblings.Contains);
    }

    private static bool ReadsOutside(TableExpressionBase derived)
    {
        var aliases = new AliasCollector();
        aliases.Visit(derived);
        return aliases.Read.Except(aliases.Defined).Any();
    }

    private sealed class AliasCollector : ExpressionVisitor
    {
        public HashSet<string> Defined { get; } = [];
        public HashSet<string> Read { get; } = [];

        public override Expression? Visit(Expression? node)
        {
            if (node is TableExpressionBase { Alias: { } alias })
            {
                Defined.Add(alias);
            }

            if (node is ColumnExpression column)
            {
                Read.Add(column.TableAlias);
            }

            return base.Visit(node);
        }
    }
}

/// <summary>A derived table that reads the outer row, on a database that allows none: the dialect's capability, not a translation bug.</summary>
internal sealed class OuterReferenceInDerivedTableNotSupportedException(string message) : InvalidOperationException(message);

internal sealed class AdoNetQueryTranslationPostprocessorFactory(
    QueryTranslationPostprocessorDependencies dependencies,
    RelationalQueryTranslationPostprocessorDependencies relationalDependencies,
    IAdoNetDialect dialect) : IQueryTranslationPostprocessorFactory
{
    public QueryTranslationPostprocessor Create(QueryCompilationContext queryCompilationContext)
        => new AdoNetQueryTranslationPostprocessor(
            dependencies, relationalDependencies, (RelationalQueryCompilationContext)queryCompilationContext, dialect);
}
