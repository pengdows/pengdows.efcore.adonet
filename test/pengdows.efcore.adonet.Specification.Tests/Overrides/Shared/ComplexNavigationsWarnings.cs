namespace pengdows.efcore.adonet.Specification.Tests;

public abstract partial class ComplexNavigationsQueryAdoNetTest<THost>
{
    public partial class AdoNetFixture
    {
        public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        {
            builder = base.AddOptions(builder);
            if (new THost() is SqliteHost)
            {
                builder.ConfigureWarnings(warnings => warnings
                    .Ignore(CoreEventId.DistinctAfterOrderByWithoutRowLimitingOperatorWarning)
                    .Ignore(CoreEventId.FirstWithoutOrderByAndFilterWarning));
            }

            return builder;
        }
    }
}
