using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.adonet.Query;

namespace pengdows.efcore.adonet.duckdb;

internal sealed class DuckDbStructQuerySqlGeneratorFactory(
    QuerySqlGeneratorDependencies dependencies,
    ISqlDialect dialect,
    ITypeMappingDialect typeMappings,
    IAdoNetSingletonOptions options) : IQuerySqlGeneratorFactory
{
    public QuerySqlGenerator Create()
        => new DuckDbStructQuerySqlGenerator(dependencies, dialect, typeMappings, options.ReverseNullOrdering);
}

internal sealed class DuckDbStructQuerySqlGenerator(
    QuerySqlGeneratorDependencies dependencies,
    ISqlDialect dialect,
    ITypeMappingDialect typeMappings,
    bool reverseNullOrdering)
    : AdoNetQuerySqlGenerator(dependencies, dialect, typeMappings, reverseNullOrdering)
{
    private const string StructFieldAnnotation = "AdoNet:DuckDB:StructField";

    protected override Expression VisitColumn(ColumnExpression columnExpression)
    {
        var field = columnExpression.Column?.PropertyMappings
            .Select(mapping => mapping.Property.FindAnnotation(StructFieldAnnotation)?.Value as DuckDbStructFieldInfo)
            .FirstOrDefault(candidate => candidate is not null);
        if (field is null)
        {
            return base.VisitColumn(columnExpression);
        }

        var helper = Dependencies.SqlGenerationHelper;
        Sql.Append(helper.DelimitIdentifier(columnExpression.TableAlias))
            .Append(".")
            .Append(helper.DelimitIdentifier(field.StructColumnName));
        foreach (var name in field.NestedFieldNames)
        {
            Sql.Append(".").Append(helper.DelimitIdentifier(name));
        }

        Sql.Append(".").Append(helper.DelimitIdentifier(field.LeafFieldName));
        return columnExpression;
    }
}
