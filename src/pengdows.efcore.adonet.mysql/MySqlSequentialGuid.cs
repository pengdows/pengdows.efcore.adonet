using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using pengdows.efcore.adonet.Storage;

namespace pengdows.efcore.adonet.mysql;

/// <summary>
///     A client-side Guid for a key with no SQL default. The leading 60 bits are the UTC timestamp in ticks, so keys written
///     later sort later as text (MySQL stores Guids as <c>CHAR(36)</c>) and inserts cluster in the index. The version and
///     variant bits are RFC 4122 version 4 and the rest is random. Behaviour reference (not copied):
///     https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/blob/1217f926be3771c016eb26b8192119569902d215/src/EFCore.MySql/ValueGeneration/Internal/MySqlSequentialGuidValueGenerator.cs
/// </summary>
internal sealed class MySqlSequentialGuidValueGenerator : ValueGenerator<Guid>
{
    private const ulong TimestampMask = 0x0FFF_FFFF_FFFF_FFFF;

    public override Guid Next(EntityEntry entry)
        => Next(DateTimeOffset.UtcNow);

    public override bool GeneratesTemporaryValues => false;

    internal Guid Next(DateTimeOffset instant)
    {
        var timestamp = (ulong)instant.UtcTicks & TimestampMask;
        var random = RandomNumberGenerator.GetBytes(8);

        var high = (uint)(timestamp >> 28);
        var middle = (ushort)((timestamp >> 12) & 0xFFFF);
        var low = (ushort)(0x4000 | (timestamp & 0x0FFF));
        var clockSequence = (byte)(0x80 | (random[0] & 0x3F));

        return new Guid(
            high,
            middle,
            low,
            clockSequence,
            random[1],
            random[2],
            random[3],
            random[4],
            random[5],
            random[6],
            random[7]);
    }
}

/// <summary>
///     Selects <see cref="MySqlSequentialGuidValueGenerator" /> for a Guid property that EF generates on add with no SQL
///     default and no value generator factory. Every other property keeps the core's selection.
/// </summary>
internal sealed class MySqlValueGeneratorSelector(
    ValueGeneratorSelectorDependencies dependencies,
    ISqlDialect dialect,
    Microsoft.EntityFrameworkCore.Storage.IRelationalConnection connection,
    Microsoft.EntityFrameworkCore.Storage.IRawSqlCommandBuilder rawSqlCommandBuilder,
    Microsoft.EntityFrameworkCore.Diagnostics.IRelationalCommandDiagnosticsLogger commandLogger,
    ISqlGenerationHelper sqlGenerationHelper)
    : AdoNetValueGeneratorSelector(dependencies, dialect, connection, rawSqlCommandBuilder, commandLogger, sqlGenerationHelper)
{
    public override bool TrySelect(IProperty property, ITypeBase typeBase, out ValueGenerator? valueGenerator)
    {
        var clrType = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
        if (clrType == typeof(Guid)
            && property.ValueGenerated == ValueGenerated.OnAdd
            && property.GetDefaultValueSql() == null
            && property.GetValueGeneratorFactory() == null)
        {
            valueGenerator = new MySqlSequentialGuidValueGenerator();
            return true;
        }

        return base.TrySelect(property, typeBase, out valueGenerator);
    }
}
