namespace pengdows.efcore.adonet.Specification.Tests;

public abstract partial class WithConstructorsAdoNetTest<THost>
{
    public partial class AdoNetFixture
    {
        protected override void OnModelCreating(
            global::Microsoft.EntityFrameworkCore.ModelBuilder modelBuilder,
            global::Microsoft.EntityFrameworkCore.DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);
            if (typeof(THost) == typeof(SqliteHost))
            {
                modelBuilder.Entity<BlogQuery>()
                    .ToSqlQuery("SELECT * FROM Blog");
            }
        }
    }
}
