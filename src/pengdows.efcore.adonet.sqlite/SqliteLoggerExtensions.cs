using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Microsoft.EntityFrameworkCore.Sqlite.Internal;

/// <summary>SQLite provider diagnostics emitted during model validation, connection setup, migrations and scaffolding.</summary>
internal static class SqliteLoggerExtensions
{
    internal static void SchemaConfiguredWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.SchemaConfiguredWarning, "{Message}", message);
    internal static void SequenceConfiguredWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.SequenceConfiguredWarning, "{Message}", message);
    internal static void CompositeKeyWithValueGeneration(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.CompositeKeyWithValueGeneration, "{Message}", message);
    internal static void ConflictingValueGenerationStrategiesWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.ConflictingValueGenerationStrategiesWarning, "{Message}", message);
    internal static void UnexpectedConnectionTypeWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.UnexpectedConnectionTypeWarning, "{Message}", message);
    internal static void TableRebuildPendingWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.TableRebuildPendingWarning, "{Message}", message);
    internal static void ColumnFound(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.ColumnFound, "{Message}", message);
    internal static void ForeignKeyFound(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.ForeignKeyFound, "{Message}", message);
    internal static void ForeignKeyPrincipalColumnMissingWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.ForeignKeyPrincipalColumnMissingWarning, "{Message}", message);
    internal static void ForeignKeyReferencesMissingTableWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.ForeignKeyReferencesMissingTableWarning, "{Message}", message);
    internal static void IndexFound(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.IndexFound, "{Message}", message);
    internal static void MissingTableWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.MissingTableWarning, "{Message}", message);
    internal static void PrimaryKeyFound(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.PrimaryKeyFound, "{Message}", message);
    internal static void SchemasNotSupportedWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.SchemasNotSupportedWarning, "{Message}", message);
    internal static void TableFound(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.TableFound, "{Message}", message);
    internal static void UniqueConstraintFound(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.UniqueConstraintFound, "{Message}", message);
    internal static void InferringTypes(this ILogger logger, string message) => logger.LogInformation(SqliteEventId.InferringTypes, "{Message}", message);
    internal static void OutOfRangeWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.OutOfRangeWarning, "{Message}", message);
    internal static void FormatWarning(this ILogger logger, string message) => logger.LogWarning(SqliteEventId.FormatWarning, "{Message}", message);
}
