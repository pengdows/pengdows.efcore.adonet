using Microsoft.EntityFrameworkCore;
using pengdows.efcore.adonet.Specification.Tests;

namespace pengdows.efcore.adonet.Specification.Tests;

public abstract partial class TransactionAdoNetTest<THost>
    where THost : IDatabaseHost, new()
{
    public partial class AdoNetFixture
    {
        public override async Task ReseedAsync()
        {
            if (typeof(THost) != typeof(SqliteHost))
            {
                await base.ReseedAsync();
                return;
            }

            await using var context = CreateContext();
            context.Set<TransactionCustomer>().RemoveRange(await context.Set<TransactionCustomer>().ToListAsync());
            context.Set<TransactionOrder>().RemoveRange(await context.Set<TransactionOrder>().ToListAsync());
            await context.SaveChangesAsync();
            await SeedAsync(context);
        }
    }
}
