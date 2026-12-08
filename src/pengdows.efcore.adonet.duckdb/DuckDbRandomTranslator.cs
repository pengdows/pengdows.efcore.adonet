using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.adonet.Query;

namespace pengdows.efcore.adonet.duckdb;

internal sealed class DuckDbMethodCallTranslatorPlugin(ISqlExpressionFactory sqlExpressionFactory, IRelationalTypeMappingSource typeMappingSource)
    : IMethodCallTranslatorPlugin
{
    public IEnumerable<IMethodCallTranslator> Translators { get; } =
    [
        new DuckDbRandomTranslator(sqlExpressionFactory, typeMappingSource),
        new DuckDbFunctionsTranslator(sqlExpressionFactory, typeMappingSource)
    ];
}

internal sealed class DuckDbAggregateTranslatorPlugin(
    ISqlExpressionFactory sqlExpressionFactory,
    IRelationalTypeMappingSource typeMappingSource) : IAggregateMethodCallTranslatorPlugin
{
    public IEnumerable<IAggregateMethodCallTranslator> Translators { get; }
        = [new DuckDbStatisticsAggregateTranslator(sqlExpressionFactory, typeMappingSource)];
}

internal sealed class DuckDbStatisticsAggregateTranslator(
    ISqlExpressionFactory sqlExpressionFactory,
    IRelationalTypeMappingSource typeMappingSource) : IAggregateMethodCallTranslator
{
    public SqlExpression? Translate(
        MethodInfo method,
        EnumerableExpression source,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        if (method.DeclaringType != typeof(DuckDbFunctionsExtensions))
        {
            return null;
        }

        if ((method.Name != nameof(DuckDbFunctionsExtensions.StandardDeviationSample))
            || (source.Selector is not SqlExpression value))
        {
            return null;
        }

        if (source.Predicate != null)
        {
            value = sqlExpressionFactory.Case([new CaseWhenClause(source.Predicate, value)], elseResult: null);
        }

        if (source.IsDistinct)
        {
            value = new DistinctExpression(value);
        }

        return sqlExpressionFactory.Function(
            "stddev_samp",
            [value],
            nullable: true,
            [false],
            typeof(double),
            typeMappingSource.FindMapping(typeof(double)));
    }
}

internal sealed class DuckDbFunctionsTranslator(
    ISqlExpressionFactory sqlExpressionFactory,
    IRelationalTypeMappingSource typeMappingSource) : IMethodCallTranslator
{
    public SqlExpression? Translate(
        SqlExpression? instance,
        MethodInfo method,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        if ((method.DeclaringType != typeof(DuckDbFunctionsExtensions))
            || (method.Name != nameof(DuckDbFunctionsExtensions.SplitPart))
            || (arguments.Count != 4))
        {
            return null;
        }

        return sqlExpressionFactory.Function(
            "split_part",
            [
                arguments[1],
                arguments[2],
                sqlExpressionFactory.ApplyDefaultTypeMapping(arguments[3])!
            ],
            nullable: true,
            [true, true, false],
            typeof(string),
            typeMappingSource.FindMapping(typeof(string)));
    }
}

/// <summary>
///     <c>EF.Functions.Random()</c> is DuckDB's <c>random()</c>, a double from zero up to but not including one. EF's default
///     translation is <c>RAND()</c>, which DuckDB doesn't have.
/// </summary>
internal sealed class DuckDbRandomTranslator(ISqlExpressionFactory sqlExpressionFactory, IRelationalTypeMappingSource typeMappingSource)
    : IMethodCallTranslator
{
    public SqlExpression? Translate(
        SqlExpression? instance,
        MethodInfo method,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        => (method.DeclaringType == typeof(DbFunctionsExtensions)) && (method.Name == nameof(DbFunctionsExtensions.Random)) && (arguments.Count == 1)
            ? sqlExpressionFactory.Call("random()", [], typeof(double), typeMappingSource.FindMapping(typeof(double)))
            : null;
}
