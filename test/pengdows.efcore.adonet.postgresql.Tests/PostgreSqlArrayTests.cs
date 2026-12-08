using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using pengdows.efcore.adonet.Storage;

namespace pengdows.efcore.adonet.postgresql.Tests;

public sealed class PostgreSqlArrayTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly string _connectionString = fixture.ConnectionStringFor("arrays_" + Guid.NewGuid().ToString("N")[..12]);

    private ArrayContext Context()
    {
        var context = fixture.CreateContext<ArrayContext>(options => new ArrayContext(options));
        context.Database.SetConnectionString(_connectionString);
        return context;
    }

    public async ValueTask InitializeAsync()
    {
        await using var context = Context();
        await context.Database.EnsureCreatedAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var context = Context();
        await context.Database.EnsureDeletedAsync(Ct);
    }

    [Fact]
    public async Task Integer_array_columns_and_parameters_support_contains_queries()
    {
        await using (var context = Context())
        {
            context.Rows.AddRange(
                new IntegerArrayRow { Id = 1, Values = [2, 4, 8], Labels = ["red", "blue"], Flags = [true, false] },
                new IntegerArrayRow
                {
                    Id = 2,
                    Values = [3, 5, 7],
                    Labels = ["green", "yellow"],
                    Flags = [false, true],
                    States = [ArrayState.Ready, ArrayState.Done],
                    NullableStates = [ArrayState.Ready, null, ArrayState.Done]
                });
            await context.SaveChangesAsync(Ct);
        }

        await using var verify = Context();
        var columnMatches = await verify.Rows.AsNoTracking()
            .Where(row => row.Values.Contains(5))
            .Select(row => row.Id)
            .ToListAsync(Ct);
        var stringMatches = await verify.Rows.AsNoTracking()
            .Where(row => row.Labels.Contains("green"))
            .Select(row => row.Id)
            .ToListAsync(Ct);
        var booleanMatches = await verify.Rows.AsNoTracking()
            .Where(row => row.Flags.Contains(true))
            .OrderBy(row => row.Id)
            .Select(row => row.Id)
            .ToListAsync(Ct);
        var converted = await verify.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, Ct);
        var convertedMatches = await verify.Rows.AsNoTracking()
            .Where(row => row.States.Contains(ArrayState.Done))
            .Select(row => row.Id)
            .ToListAsync(Ct);
        var requested = new[] { 1, 2 };
        var parameterMatches = await verify.Rows.AsNoTracking()
            .Where(row => requested.Contains(row.Id))
            .OrderBy(row => row.Id)
            .Select(row => row.Values)
            .ToListAsync(Ct);

        Assert.Equal([2], columnMatches);
        Assert.Equal([2], stringMatches);
        Assert.Equal([1, 2], booleanMatches);
        Assert.Equal([ArrayState.Ready, ArrayState.Done], converted.States);
        Assert.Equal([ArrayState.Ready, null, ArrayState.Done], converted.NullableStates);
        Assert.Equal([2], convertedMatches);
        Assert.Equal([[2, 4, 8], [3, 5, 7]], parameterMatches);

        var updated = await verify.Rows.SingleAsync(row => row.Id == 2, Ct);
        updated.States = [ArrayState.Done, ArrayState.Ready];
        updated.NullableStates = [null, ArrayState.Done];
        await verify.SaveChangesAsync(Ct);
        verify.ChangeTracker.Clear();
        var roundTrippedUpdate = await verify.Rows.AsNoTracking().SingleAsync(row => row.Id == 2, Ct);
        Assert.Equal([ArrayState.Done, ArrayState.Ready], roundTrippedUpdate.States);
        Assert.Equal([null, ArrayState.Done], roundTrippedUpdate.NullableStates);
    }

    [Fact]
    public void Integer_array_mapping_exposes_ef_collection_operations()
    {
        using var context = fixture.CreateContext<ArrayContext>(options => new ArrayContext(options));
        var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(int[]), "integer[]");

        var arrayMapping = Assert.IsAssignableFrom<IArrayTypeMapping>(mapping);
        Assert.Equal("{1} = ANY({0})", arrayMapping.Contains);
        Assert.Equal("CARDINALITY({0})", arrayMapping.Count);
        Assert.Equal("({0})[{1} + 1]", arrayMapping.ElementAt);
    }

    [Fact]
    public void Array_parameters_use_postgres_catalog_names_for_common_type_aliases()
    {
        using var context = fixture.CreateContext<ArrayContext>(options => new ArrayContext(options));
        var mappings = context.GetService<IRelationalTypeMappingSource>();
        (Type ClrType, string StoreType, object Value, string DataTypeName)[] cases =
        [
            (typeof(short[]), "smallint[]", new short[] { 1 }, "int2[]"),
            (typeof(int[]), "integer[]", new[] { 1 }, "int4[]"),
            (typeof(long[]), "bigint[]", new long[] { 1 }, "int8[]"),
            (typeof(bool[]), "boolean[]", new[] { true }, "bool[]"),
            (typeof(float[]), "real[]", new[] { 1f }, "float4[]"),
            (typeof(double[]), "double precision[]", new[] { 1d }, "float8[]"),
            (typeof(decimal[]), "decimal[]", new[] { 1m }, "numeric[]"),
            (typeof(string[]), "character varying[]", new[] { "value" }, "varchar[]"),
            (typeof(Guid[]), "uuid[]", new[] { Guid.Empty }, "uuid[]"),
            (typeof(DateOnly[]), "date[]", new[] { DateOnly.MinValue }, "date[]"),
            (typeof(DateTime[]), "timestamp without time zone[]", new[] { DateTime.UnixEpoch }, "timestamp[]"),
            (typeof(DateTimeOffset[]), "timestamp with time zone[]", new[] { DateTimeOffset.UnixEpoch }, "timestamptz[]"),
            (typeof(TimeOnly[]), "time without time zone[]", new[] { TimeOnly.MinValue }, "time[]"),
            (typeof(TimeSpan[]), "interval[]", new[] { TimeSpan.Zero }, "interval[]")
        ];

        using var command = new NpgsqlCommand();
        foreach (var (clrType, storeType, value, expectedTypeName) in cases)
        {
            var mapping = mappings.FindMapping(clrType, storeType);
            Assert.NotNull(mapping);
            var parameter = mapping.CreateParameter(command, "@value", value, nullable: false);
            Assert.Equal(expectedTypeName, Assert.IsType<NpgsqlParameter>(parameter).DataTypeName);
            command.Parameters.Clear();
        }
    }

    [Fact]
    public void Primitive_collection_element_conversion_is_composed_into_the_array_mapping()
    {
        using var context = fixture.CreateContext<ArrayContext>(options => new ArrayContext(options));
        var property = context.Model.FindEntityType(typeof(IntegerArrayRow))!.FindProperty(nameof(IntegerArrayRow.States))!;
        var mapping = Assert.IsAssignableFrom<RelationalTypeMapping>(property.GetTypeMapping());

        Assert.Equal("text[]", mapping.StoreType);
        Assert.NotNull(mapping.Converter);
        Assert.Equal(typeof(string[]), mapping.Converter!.ProviderClrType);
        Assert.NotNull(mapping.ElementTypeMapping!.Converter);
        Assert.Equal(typeof(string), mapping.ElementTypeMapping.Converter!.ProviderClrType);

        var nullableProperty = context.Model.FindEntityType(typeof(IntegerArrayRow))!
            .FindProperty(nameof(IntegerArrayRow.NullableStates))!;
        var nullableMapping = Assert.IsAssignableFrom<RelationalTypeMapping>(nullableProperty.GetTypeMapping());
        Assert.Equal("text[]", nullableMapping.StoreType);
        Assert.Equal(typeof(string[]), nullableMapping.Converter!.ProviderClrType);
        Assert.Equal(typeof(string), nullableMapping.ElementTypeMapping!.Converter!.ProviderClrType);
    }

    private sealed class IntegerArrayRow
    {
        public int Id { get; set; }
        public int[] Values { get; set; } = [];
        public string[] Labels { get; set; } = [];
        public bool[] Flags { get; set; } = [];
        public ArrayState[] States { get; set; } = [];
        public ArrayState?[] NullableStates { get; set; } = [];
    }

    private enum ArrayState
    {
        Ready,
        Done
    }

    private sealed class ArrayContext(DbContextOptions<ArrayContext> options) : DbContext(options)
    {
        public DbSet<IntegerArrayRow> Rows => Set<IntegerArrayRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<IntegerArrayRow>(entity =>
            {
                entity.ToTable("integer_arrays");
                entity.HasKey(row => row.Id);
                entity.Property(row => row.Values).HasColumnType("integer[]");
                entity.Property(row => row.Labels).HasColumnType("character varying[]");
                entity.Property(row => row.Flags).HasColumnType("boolean[]");
                entity.PrimitiveCollection(row => row.States)
                    .HasColumnType("text[]")
                    .ElementType()
                    .HasConversion<string>();
                entity.PrimitiveCollection(row => row.NullableStates)
                    .HasColumnType("text[]")
                    .ElementType()
                    .HasConversion<string>();
            });
    }
}
