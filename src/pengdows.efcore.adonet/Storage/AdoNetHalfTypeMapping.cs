using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace pengdows.efcore.adonet.Storage;

internal sealed class AdoNetHalfTypeMapping : RelationalTypeMapping
{
    private static readonly ValueConverter<Half, double> HalfConverter = new(value => (double)value, value => (Half)value);

    private AdoNetHalfTypeMapping(string storeType)
        : this(new RelationalTypeMappingParameters(
            new CoreTypeMappingParameters(typeof(Half), HalfConverter), storeType, dbType: System.Data.DbType.Double))
    {
    }

    private AdoNetHalfTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    public static AdoNetHalfTypeMapping Create(string storeType) => new(storeType);

    protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
        => new AdoNetHalfTypeMapping(parameters);

    protected override string GenerateNonNullSqlLiteral(object value)
        => ((double)(Half)value).ToString("R", CultureInfo.InvariantCulture);
}
