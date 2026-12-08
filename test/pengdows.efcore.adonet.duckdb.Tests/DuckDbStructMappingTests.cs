using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.duckdb.Tests;

public sealed class DuckDbStructMappingTests(DuckDbFixture fixture) : IClassFixture<DuckDbFixture>
{
    [Fact]
    public async Task Struct_insert_reads_back_a_generated_key()
    {
        const string tableName = "StructGeneratedKey";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var setup = fixture.CreateContext<GeneratedKeyContext>(options => new GeneratedKeyContext(options)))
        {
            await setup.Database.ExecuteSqlRawAsync($"DROP TABLE IF EXISTS \"{tableName}\"", cancellationToken);
            await setup.Database.ExecuteSqlRawAsync(setup.Database.GenerateCreateScript(), cancellationToken);
        }

        int id;
        await using (var context = fixture.CreateContext<GeneratedKeyContext>(options => new GeneratedKeyContext(options)))
        {
            var row = new GeneratedKeyRow
            {
                Value = new GeneratedKeyValue { Name = "generated", Count = 5 }
            };
            context.Rows.Add(row);
            await context.SaveChangesAsync(cancellationToken);
            id = row.Id;
            Assert.True(id > 0);
        }

        await using (var verify = fixture.CreateContext<GeneratedKeyContext>(options => new GeneratedKeyContext(options)))
        {
            var row = await verify.Rows.AsNoTracking().SingleAsync(value => value.Id == id, cancellationToken);
            Assert.Equal("generated", row.Value.Name);
            Assert.Equal(5, row.Value.Count);
            await verify.Database.ExecuteSqlRawAsync($"DROP TABLE \"{tableName}\"", cancellationToken);
        }
    }

    [Fact]
    public async Task Required_complex_property_round_trips_as_native_struct()
    {
        const string tableName = "StructMappingRoundTrip";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var setup = fixture.CreateContext<StructContext>(options => new StructContext(options)))
        {
            await setup.Database.ExecuteSqlRawAsync($"DROP TABLE IF EXISTS \"{tableName}\"", cancellationToken);
            var createScript = setup.Database.GenerateCreateScript();
            Assert.Contains("\"road\"", createScript, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"extra\"", createScript, StringComparison.OrdinalIgnoreCase);
            await setup.Database.ExecuteSqlRawAsync(createScript, cancellationToken);
        }

        var expected = new Address
        {
            Street = "42 Test Way",
            City = "Duckburg",
            Details = new AddressDetails { Code = "F1" }
        };
        await using (var write = fixture.CreateContext<StructContext>(options => new StructContext(options)))
        {
            write.Rows.AddRange(
                new StructRow { Id = 1, Address = expected },
                new StructRow { Id = 2, Address = null });
            await write.SaveChangesAsync(cancellationToken);
        }

        await using (var read = fixture.CreateContext<StructContext>(options => new StructContext(options)))
        {
            var actual = await read.Rows.AsNoTracking().SingleAsync(row => row.Id == 1, cancellationToken);
            Assert.Equal(expected.Street, actual.Address!.Street);
            Assert.Equal(expected.City, actual.Address.City);
            Assert.Equal(expected.Details.Code, actual.Address.Details.Code);
            Assert.Equal(1, await read.Rows.CountAsync(row => row.Address!.City == "Duckburg", cancellationToken));
            Assert.Equal(1, await read.Rows.CountAsync(row => row.Address!.Details.Code == "F1", cancellationToken));

            var tracked = await read.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
            tracked.Address!.Details.Code = "F2";
            await read.SaveChangesAsync(cancellationToken);
            read.ChangeTracker.Clear();

            var updated = await read.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
            Assert.Equal(expected.Street, updated.Address!.Street);
            Assert.Equal(expected.City, updated.Address.City);
            Assert.Equal("F2", updated.Address.Details.Code);
            var nullRow = await read.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, cancellationToken);
            Assert.Null(nullRow.Address);

            var toNull = await read.Rows.SingleAsync(row => row.Id == 1, cancellationToken);
            toNull.Address = null;
            await read.SaveChangesAsync(cancellationToken);
            read.ChangeTracker.Clear();

            var updatedToNull = await read.Rows.AsNoTracking().SingleAsync(row => row.Id == 1, cancellationToken);
            Assert.Null(updatedToNull.Address);
        }
    }

    private sealed class StructRow
    {
        public int Id { get; set; }
        public Address? Address { get; set; } = new();
    }

    private sealed class GeneratedKeyRow
    {
        public int Id { get; set; }
        public GeneratedKeyValue Value { get; set; } = new();
    }

    private sealed class GeneratedKeyValue
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
    }

    private sealed class GeneratedKeyContext(DbContextOptions<GeneratedKeyContext> options) : DbContext(options)
    {
        public DbSet<GeneratedKeyRow> Rows => Set<GeneratedKeyRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var row = modelBuilder.Entity<GeneratedKeyRow>();
            row.ToTable("StructGeneratedKey");
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).UseAutoIncrement();
            var value = row.ComplexProperty(item => item.Value).UseStructMapping("payload");
            value.Property(item => item.Name).IsRequired();
            value.Property(item => item.Count).IsRequired();
        }
    }

    private sealed class Address
    {
        public string Street { get; set; } = "";
        public string City { get; set; } = "";
        public AddressDetails Details { get; set; } = new();
    }

    private sealed class AddressDetails
    {
        public string Code { get; set; } = "";
    }

    private sealed class StructContext(DbContextOptions<StructContext> options) : DbContext(options)
    {
        public DbSet<StructRow> Rows => Set<StructRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<StructRow>();
            entity.ToTable("StructMappingRoundTrip");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            var address = entity.ComplexProperty(row => row.Address).IsRequired(false).UseStructMapping("Address");
            address.Property(value => value.Street).HasStructFieldName("road").IsRequired();
            address.Property(value => value.City).IsRequired();
            var details = address.ComplexProperty(value => value.Details).IsRequired().HasStructFieldName("extra");
            details.Property(value => value.Code);
        }
    }
}
