namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

using pengdows.efcore.adonet.sqlite;

public partial class PrimitiveCollectionsQuerySqliteTest
{
    public override async Task Column_collection_index_datetime()
    {
        try
        {
            await base.Column_collection_index_datetime();
        }
        catch (Exception exception)
        {
            using var context = Fixture.CreateContext();
            var property = context.Model.FindEntityType(typeof(PrimitiveCollectionsEntity))!.FindProperty("DateTimes")!;
            var source = context.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalTypeMappingSource>();
            var elementMapping = source.FindMapping(property.GetElementType()!);
            var dateMapping = source.FindMapping(typeof(DateTime));
            var dialectJson = SqliteDialect.Instance.TypeMappings.GetJsonValueReaderWriter(typeof(DateTime));
            throw new InvalidOperationException($"elementReaderWriter={property.GetElementType()?.GetJsonValueReaderWriter()?.GetType()}; "
                + $"elementMapping={elementMapping?.GetType()}; elementJson={elementMapping?.JsonValueReaderWriter?.GetType()}; "
                + $"dateJson={dateMapping?.JsonValueReaderWriter?.GetType()}; "
                + $"dialectJson={dialectJson?.GetType()}; "
                + Fixture.TestSqlLoggerFactory.Sql, exception);
        }
    }
}
