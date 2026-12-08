using Microsoft.Extensions.Logging;

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>Event identifiers exposed by Microsoft's SQLite provider for diagnostics and reverse-engineering logs.</summary>
public static class SqliteEventId
{
    private const string ModelValidation = "Microsoft.EntityFrameworkCore.Model.Validation.";
    private const string Infrastructure = "Microsoft.EntityFrameworkCore.Infrastructure.";
    private const string Migrations = "Microsoft.EntityFrameworkCore.Migrations.";
    private const string Scaffolding = "Microsoft.EntityFrameworkCore.Scaffolding.";

    public static readonly EventId SchemaConfiguredWarning = new(30000, ModelValidation + nameof(SchemaConfiguredWarning));
    public static readonly EventId SequenceConfiguredWarning = new(30001, ModelValidation + nameof(SequenceConfiguredWarning));
    public static readonly EventId CompositeKeyWithValueGeneration = new(30002, ModelValidation + nameof(CompositeKeyWithValueGeneration));
    public static readonly EventId ConflictingValueGenerationStrategiesWarning = new(30003, ModelValidation + nameof(ConflictingValueGenerationStrategiesWarning));
    public static readonly EventId UnexpectedConnectionTypeWarning = new(30100, Infrastructure + nameof(UnexpectedConnectionTypeWarning));
    public static readonly EventId TableRebuildPendingWarning = new(30200, Migrations + nameof(TableRebuildPendingWarning));
    public static readonly EventId ColumnFound = new(35000, Scaffolding + nameof(ColumnFound));
    public static readonly EventId ForeignKeyFound = new(35001, Scaffolding + nameof(ForeignKeyFound));
    public static readonly EventId ForeignKeyPrincipalColumnMissingWarning = new(35002, Scaffolding + nameof(ForeignKeyPrincipalColumnMissingWarning));
    public static readonly EventId ForeignKeyReferencesMissingTableWarning = new(35003, Scaffolding + nameof(ForeignKeyReferencesMissingTableWarning));
    public static readonly EventId IndexFound = new(35004, Scaffolding + nameof(IndexFound));
    public static readonly EventId MissingTableWarning = new(35005, Scaffolding + nameof(MissingTableWarning));
    public static readonly EventId PrimaryKeyFound = new(35006, Scaffolding + nameof(PrimaryKeyFound));
    public static readonly EventId SchemasNotSupportedWarning = new(35007, Scaffolding + nameof(SchemasNotSupportedWarning));
    public static readonly EventId TableFound = new(35008, Scaffolding + nameof(TableFound));
    public static readonly EventId UniqueConstraintFound = new(35009, Scaffolding + nameof(UniqueConstraintFound));
    public static readonly EventId InferringTypes = new(35010, Scaffolding + nameof(InferringTypes));
    public static readonly EventId OutOfRangeWarning = new(35011, Scaffolding + nameof(OutOfRangeWarning));
    public static readonly EventId FormatWarning = new(35012, Scaffolding + nameof(FormatWarning));
}
