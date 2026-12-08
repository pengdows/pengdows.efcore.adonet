using Microsoft.Extensions.Logging;

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>Event identifiers exposed by MySQL providers for model validation and reverse-engineering logs.</summary>
public static class MySqlEventId
{
    private const string ModelValidation = "Microsoft.EntityFrameworkCore.Model.Validation.";
    private const string Scaffolding = "Microsoft.EntityFrameworkCore.Scaffolding.";
    private const string Migrations = "Microsoft.EntityFrameworkCore.Migrations.";

    public static readonly EventId DecimalTypeDefaultWarning = new(30000, ModelValidation + nameof(DecimalTypeDefaultWarning));
    public static readonly EventId ByteIdentityColumnWarning = new(30001, ModelValidation + nameof(ByteIdentityColumnWarning));

    public static readonly EventId ColumnFound = new(35000, Scaffolding + nameof(ColumnFound));
    [Obsolete]
    public static readonly EventId ColumnNotNamedWarning = new(35001, Scaffolding + nameof(ColumnNotNamedWarning));
    [Obsolete]
    public static readonly EventId ColumnSkipped = new(35002, Scaffolding + nameof(ColumnSkipped));
    public static readonly EventId DefaultSchemaFound = new(35003, Scaffolding + nameof(DefaultSchemaFound));
    [Obsolete]
    public static readonly EventId ForeignKeyColumnFound = new(35004, Scaffolding + nameof(ForeignKeyColumnFound));
    [Obsolete]
    public static readonly EventId ForeignKeyColumnMissingWarning = new(35005, Scaffolding + nameof(ForeignKeyColumnMissingWarning));
    [Obsolete]
    public static readonly EventId ForeignKeyColumnNotNamedWarning = new(35006, Scaffolding + nameof(ForeignKeyColumnNotNamedWarning));
    [Obsolete]
    public static readonly EventId ForeignKeyColumnsNotMappedWarning = new(35007, Scaffolding + nameof(ForeignKeyColumnsNotMappedWarning));
    [Obsolete]
    public static readonly EventId ForeignKeyNotNamedWarning = new(35008, Scaffolding + nameof(ForeignKeyNotNamedWarning));
    public static readonly EventId ForeignKeyReferencesMissingPrincipalTableWarning = new(35009, Scaffolding + nameof(ForeignKeyReferencesMissingPrincipalTableWarning));
    [Obsolete]
    public static readonly EventId IndexColumnFound = new(35010, Scaffolding + nameof(IndexColumnFound));
    [Obsolete]
    public static readonly EventId IndexColumnNotNamedWarning = new(35011, Scaffolding + nameof(IndexColumnNotNamedWarning));
    [Obsolete]
    public static readonly EventId IndexColumnSkipped = new(35012, Scaffolding + nameof(IndexColumnSkipped));
    [Obsolete]
    public static readonly EventId IndexColumnsNotMappedWarning = new(35013, Scaffolding + nameof(IndexColumnsNotMappedWarning));
    [Obsolete]
    public static readonly EventId IndexNotNamedWarning = new(35014, Scaffolding + nameof(IndexNotNamedWarning));
    [Obsolete]
    public static readonly EventId IndexTableMissingWarning = new(35015, Scaffolding + nameof(IndexTableMissingWarning));
    public static readonly EventId MissingSchemaWarning = new(35016, Scaffolding + nameof(MissingSchemaWarning));
    public static readonly EventId MissingTableWarning = new(35017, Scaffolding + nameof(MissingTableWarning));
    public static readonly EventId SequenceFound = new(35018, Scaffolding + nameof(SequenceFound));
    [Obsolete]
    public static readonly EventId SequenceNotNamedWarning = new(35019, Scaffolding + nameof(SequenceNotNamedWarning));
    public static readonly EventId TableFound = new(35020, Scaffolding + nameof(TableFound));
    [Obsolete]
    public static readonly EventId TableSkipped = new(35021, Scaffolding + nameof(TableSkipped));
    public static readonly EventId TypeAliasFound = new(35022, Scaffolding + nameof(TypeAliasFound));
    [Obsolete]
    public static readonly EventId ForeignKeyTableMissingWarning = new(35023, Scaffolding + nameof(ForeignKeyTableMissingWarning));
    public static readonly EventId PrimaryKeyFound = new(35024, Scaffolding + nameof(PrimaryKeyFound));
    public static readonly EventId UniqueConstraintFound = new(35025, Scaffolding + nameof(UniqueConstraintFound));
    public static readonly EventId IndexFound = new(35026, Scaffolding + nameof(IndexFound));
    public static readonly EventId ForeignKeyFound = new(35027, Scaffolding + nameof(ForeignKeyFound));
    public static readonly EventId ForeignKeyPrincipalColumnMissingWarning = new(35028, Scaffolding + nameof(ForeignKeyPrincipalColumnMissingWarning));
    public static readonly EventId ReflexiveConstraintIgnored = new(35029, Scaffolding + nameof(ReflexiveConstraintIgnored));
    public static readonly EventId DefaultValueNotSupportedWarning = new(35030, Migrations + nameof(DefaultValueNotSupportedWarning));
}
