using Microsoft.Extensions.Logging;
using System.Reflection;
using pengdows.efcore.adonet.sqlite;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteEventIdTests
{
    [Fact]
    public void Every_sqlite_event_id_has_a_provider_logger_or_warning_emission_site()
    {
        var ids = typeof(SqliteDialect).Assembly.GetType("Microsoft.EntityFrameworkCore.Diagnostics.SqliteEventId")!;
        var loggerExtensions = typeof(SqliteDialect).Assembly.GetType("Microsoft.EntityFrameworkCore.Sqlite.Internal.SqliteLoggerExtensions");
        Assert.NotNull(loggerExtensions);
        foreach (var field in ids.GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.FieldType != typeof(EventId)) continue;
            Assert.Contains(loggerExtensions!.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static), method => method.Name == field.Name);
        }
    }

    [Fact]
    public void Public_event_ids_match_the_microsoft_sqlite_provider_contract()
    {
        var eventIdType = typeof(SqliteDialect).Assembly.GetType("Microsoft.EntityFrameworkCore.Diagnostics.SqliteEventId");

        Assert.NotNull(eventIdType);
        Assert.Equal(30000, Read("SchemaConfiguredWarning").Id);
        Assert.Equal("Microsoft.EntityFrameworkCore.Model.Validation.SchemaConfiguredWarning", Read("SchemaConfiguredWarning").Name);
        Assert.Equal(30001, Read("SequenceConfiguredWarning").Id);
        Assert.Equal(30002, Read("CompositeKeyWithValueGeneration").Id);
        Assert.Equal(30003, Read("ConflictingValueGenerationStrategiesWarning").Id);
        Assert.Equal(30100, Read("UnexpectedConnectionTypeWarning").Id);
        Assert.Equal(30200, Read("TableRebuildPendingWarning").Id);
        Assert.Equal(35000, Read("ColumnFound").Id);
        Assert.Equal(35001, Read("ForeignKeyFound").Id);
        Assert.Equal(35002, Read("ForeignKeyPrincipalColumnMissingWarning").Id);
        Assert.Equal(35003, Read("ForeignKeyReferencesMissingTableWarning").Id);
        Assert.Equal(35004, Read("IndexFound").Id);
        Assert.Equal(35005, Read("MissingTableWarning").Id);
        Assert.Equal(35006, Read("PrimaryKeyFound").Id);
        Assert.Equal(35007, Read("SchemasNotSupportedWarning").Id);
        Assert.Equal(35008, Read("TableFound").Id);
        Assert.Equal(35009, Read("UniqueConstraintFound").Id);
        Assert.Equal(35010, Read("InferringTypes").Id);
        Assert.Equal(35011, Read("OutOfRangeWarning").Id);
        Assert.Equal(35012, Read("FormatWarning").Id);
        var eventDataType = typeof(SqliteDialect).Assembly.GetType("Microsoft.EntityFrameworkCore.Diagnostics.ConflictingValueGenerationStrategiesEventData");
        Assert.NotNull(eventDataType);
        Assert.Equal(typeof(Microsoft.EntityFrameworkCore.Metadata.SqliteValueGenerationStrategy), eventDataType!.GetProperty("SqliteValueGenerationStrategy")!.PropertyType);
        Assert.Equal(typeof(string), eventDataType.GetProperty("OtherValueGenerationStrategy")!.PropertyType);
        Assert.Equal(typeof(Microsoft.EntityFrameworkCore.Metadata.IReadOnlyProperty), eventDataType.GetProperty("Property")!.PropertyType);

        EventId Read(string name)
            => (EventId)eventIdType!.GetField(name)!.GetValue(null)!;
    }
}
