using System.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteTypeMappingParityTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class UnknownValue { }

    [Fact]
    public void Default_clr_mappings_cover_sqlite_store_types_and_db_types()
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseAdoNetSqlite("Data Source=:memory:").Options);
        var mappings = context.GetService<IRelationalTypeMappingSource>();
        var expected = new Dictionary<Type, (string StoreType, DbType? DbType)>
        {
            [typeof(bool)] = ("INTEGER", DbType.Boolean), [typeof(byte)] = ("INTEGER", DbType.Byte),
            [typeof(sbyte)] = ("INTEGER", DbType.SByte), [typeof(short)] = ("INTEGER", DbType.Int16),
            [typeof(ushort)] = ("INTEGER", DbType.UInt16), [typeof(uint)] = ("INTEGER", DbType.UInt32),
            [typeof(ulong)] = ("INTEGER", DbType.UInt64), [typeof(int)] = ("INTEGER", DbType.Int32),
            [typeof(long)] = ("INTEGER", DbType.Int64), [typeof(float)] = ("REAL", DbType.Single),
            [typeof(double)] = ("REAL", DbType.Double), [typeof(decimal)] = ("TEXT", DbType.Decimal),
            [typeof(string)] = ("TEXT", null), [typeof(byte[])] = ("BLOB", DbType.Binary),
            [typeof(Guid)] = ("TEXT", DbType.Guid), [typeof(TimeSpan)] = ("TEXT", DbType.Time),
            [typeof(DateTime)] = ("TEXT", DbType.DateTime), [typeof(DateTimeOffset)] = ("TEXT", DbType.DateTimeOffset),
            [typeof(DateOnly)] = ("TEXT", DbType.Date), [typeof(TimeOnly)] = ("TEXT", DbType.Time)
        };

        Assert.Equal("TEXT", mappings.FindMapping(typeof(char))!.StoreType);

        foreach (var pair in expected)
        {
            var mapping = mappings.FindMapping(pair.Key);
            Assert.NotNull(mapping);
            Assert.Equal(pair.Value.StoreType, mapping!.StoreType);
            Assert.Equal(pair.Key, mapping.ClrType);
            Assert.Equal(pair.Value.DbType, mapping.DbType);
        }
    }

    [Fact]
    public void Store_type_lookup_is_case_insensitive_and_honors_clr_type()
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseAdoNetSqlite("Data Source=:memory:").Options);
        var mappings = context.GetService<IRelationalTypeMappingSource>();

        Assert.Equal(typeof(long), mappings.FindMapping("integer")!.ClrType);
        Assert.Equal(typeof(string), mappings.FindMapping("VaRcHaR(32)")!.ClrType);
        Assert.Equal(typeof(long), mappings.FindMapping("MINTED")?.ClrType);
        Assert.Equal(typeof(string), mappings.FindMapping("PRETEXT")!.ClrType);
        Assert.Null(mappings.FindMapping("COMBINATORIAL"));
        Assert.Equal(typeof(double), mappings.FindMapping("REALIZATION")!.ClrType);
        Assert.Null(mappings.FindMapping("GEOMETRY"));
        Assert.Equal(typeof(decimal), mappings.FindMapping("NUMERIC")!.ClrType);
        Assert.Equal("NUMERIC(10,2)", mappings.FindMapping(typeof(decimal), "NUMERIC(10,2)")!.StoreType);
        Assert.Equal("VARCHAR(12)", mappings.FindMapping(typeof(string), "VARCHAR(12)")!.StoreType);
        Assert.Equal(typeof(Guid), mappings.FindMapping(typeof(Guid), "UUID")!.ClrType);
    }

    [Fact]
    public void Value_mapping_selects_types_for_literals_and_null()
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseAdoNetSqlite("Data Source=:memory:").Options);
        var mappings = context.GetService<IRelationalTypeMappingSource>();

        Assert.Equal("TEXT", mappings.GetMappingForValue("sample").StoreType);
        Assert.Equal("BLOB", mappings.GetMappingForValue(new byte[] { 1 }).StoreType);
        Assert.Equal("TEXT", mappings.GetMappingForValue(new DateTime(2024, 1, 2)).StoreType);
        Assert.Equal("INTEGER", mappings.GetMappingForValue(42).StoreType);
        Assert.Equal("NULL", mappings.GetMappingForValue(null).StoreType);
        Assert.Equal("NULL", mappings.GetMappingForValue(DBNull.Value).StoreType);
    }

    [Fact]
    public void Registered_type_mapping_plugins_override_sqlite_builtin_mappings()
    {
        var services = new ServiceCollection();
        services.AddEntityFrameworkSqlite();
        services.AddSingleton<IRelationalTypeMappingSourcePlugin, JsonTextMappingPlugin>();
        using var provider = services.BuildServiceProvider();
        var mappings = provider.GetRequiredService<IRelationalTypeMappingSource>();

        Assert.Equal("JSON_TEXT", mappings.FindMapping("TEXT")!.StoreType);
        Assert.Equal(typeof(string), mappings.FindMapping("TEXT")!.ClrType);
    }

    private sealed class JsonTextMappingPlugin : IRelationalTypeMappingSourcePlugin
    {
        public RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
            => mappingInfo.StoreTypeNameBase == "TEXT" ? new StringTypeMapping("JSON_TEXT", DbType.String) : null;
    }

    [Fact]
    public async Task An_unrecognized_named_store_type_round_trips_an_enum()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using var context = new ForeignStoreContext(new DbContextOptionsBuilder<ForeignStoreContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(Ct);
        var row = new ForeignStoreRow { Id = 1, State = SampleState.Ready };
        context.Add(row);
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();

        var actual = await context.Rows.SingleAsync(Ct);
        Assert.Equal(SampleState.Ready, actual.State);
        Assert.Equal("ENUM_STATE", context.Model.FindEntityType(typeof(ForeignStoreRow))!.FindProperty(nameof(ForeignStoreRow.State))!.GetColumnType());
    }

    private enum SampleState { Unknown, Ready }

    private sealed class ForeignStoreRow
    {
        public int Id { get; set; }
        public SampleState State { get; set; }
    }

    private sealed class ForeignStoreContext(DbContextOptions<ForeignStoreContext> options) : DbContext(options)
    {
        public DbSet<ForeignStoreRow> Rows => Set<ForeignStoreRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ForeignStoreRow>().Property(row => row.State).HasColumnType("ENUM_STATE");
    }

    [Fact]
    public void Converter_properties_keep_provider_store_type_and_nullability()
    {
        using var context = new ConverterMetadataContext(new DbContextOptionsBuilder<ConverterMetadataContext>()
            .UseAdoNetSqlite("Data Source=:memory:").Options);
        var property = context.Model.FindEntityType(typeof(ConverterMetadataRow))!.FindProperty(nameof(ConverterMetadataRow.Value))!;

        Assert.Equal("VARCHAR(64)", property.GetColumnType());
        Assert.Equal(64, property.GetMaxLength());
        Assert.True(property.IsNullable);
        Assert.Equal(typeof(string), context.GetService<IRelationalTypeMappingSource>().FindMapping(property)!.Converter!.ProviderClrType);
    }

    private sealed class ConverterMetadataRow
    {
        public int Id { get; set; }
        public int? Value { get; set; }
    }

    private sealed class ConverterMetadataContext(DbContextOptions<ConverterMetadataContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ConverterMetadataRow>().Property(row => row.Value).HasConversion<string>().HasMaxLength(64);
    }

    [Fact]
    public void Unsupported_clr_types_have_no_mapping()
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseAdoNetSqlite("Data Source=:memory:").Options);
        var mappings = context.GetService<IRelationalTypeMappingSource>();

        Assert.Throws<InvalidOperationException>(() => mappings.GetMapping(typeof(UnknownValue)));
        Assert.Throws<InvalidOperationException>(() => mappings.GetMapping(typeof(object)));
    }

    [Fact]
    public void Model_column_types_match_the_registered_sqlite_mappings()
    {
        using var context = new SampleContext(new DbContextOptionsBuilder<SampleContext>()
            .UseAdoNetSqlite("Data Source=:memory:").Options);
        var mappings = context.GetService<IRelationalTypeMappingSource>();

        foreach (var property in context.Model.FindEntityType(typeof(Sample))!.GetProperties())
        {
            Assert.NotNull(property.GetColumnType());
            Assert.Equal(mappings.FindMapping(property)!.StoreType, property.GetColumnType());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Mapped_nullable_and_sized_types_round_trip_with_and_without_identity(bool withIdentity, bool batched)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using var context = new MatrixContext(new DbContextOptionsBuilder<MatrixContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(Ct);
        var rows = Enumerable.Range(0, batched ? 3 : 1).Select(i => new TypeMatrixRow
        {
            Name = i == 0 ? "alpha" : $"alpha-{i}",
            Note = i == 1 ? null : $"note-{i}",
            Decimal = i == 2 ? null : 123.45m + i,
            Day = i == 1 ? null : new DateOnly(2024, 3, 5).AddDays(i),
            At = i == 2 ? null : new DateTime(2024, 3, 5, 6, 7, 8).AddMinutes(i),
            Data = i == 1 ? null : [1, 2, (byte)i]
        }).ToArray();
        if (withIdentity)
        {
            context.AddRange(rows);
        }
        else
        {
            for (var i = 0; i < rows.Length; i++) rows[i].Id = 100 + i;
            context.AddRange(rows);
        }

        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();
        var actual = await context.Rows.OrderBy(row => row.Id).ToArrayAsync(Ct);

        Assert.Equal(rows.Length, actual.Length);
        for (var i = 0; i < rows.Length; i++)
        {
            Assert.True(actual[i].Id > 0);
            Assert.Equal(rows[i].Name, actual[i].Name);
            Assert.Equal(rows[i].Note, actual[i].Note);
            Assert.Equal(rows[i].Decimal, actual[i].Decimal);
            Assert.Equal(rows[i].Day, actual[i].Day);
            Assert.Equal(rows[i].At, actual[i].At);
            Assert.Equal(rows[i].Data, actual[i].Data);
        }
    }

    [Fact]
    public void Sized_and_scaled_mapping_facets_are_preserved_in_the_model()
    {
        using var context = new MatrixContext(new DbContextOptionsBuilder<MatrixContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var entity = context.Model.FindEntityType(typeof(TypeMatrixRow))!;

        Assert.Equal(32, entity.FindProperty(nameof(TypeMatrixRow.Name))!.GetMaxLength());
        Assert.Equal(12, entity.FindProperty(nameof(TypeMatrixRow.Decimal))!.GetPrecision());
        Assert.Equal(3, entity.FindProperty(nameof(TypeMatrixRow.Decimal))!.GetScale());
        Assert.True(entity.FindProperty(nameof(TypeMatrixRow.Id))!.ValueGenerated == Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAdd);
    }

    private sealed class TypeMatrixRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string? Note { get; set; }
        public decimal? Decimal { get; set; }
        public DateOnly? Day { get; set; }
        public DateTime? At { get; set; }
        public byte[]? Data { get; set; }
    }

    private sealed class MatrixContext(DbContextOptions<MatrixContext> options) : DbContext(options)
    {
        public DbSet<TypeMatrixRow> Rows => Set<TypeMatrixRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TypeMatrixRow>(entity =>
            {
                entity.Property(row => row.Name).HasMaxLength(32);
                entity.Property(row => row.Note).HasMaxLength(16);
                entity.Property(row => row.Decimal).HasPrecision(12, 3);
            });
        }
    }

    [Fact]
    public async Task Decimal_values_can_be_inserted_and_queried_by_value()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(Ct);
        await using var context = new SampleContext(new DbContextOptionsBuilder<SampleContext>()
            .UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(Ct);
        var row = new Sample
        {
            Decimal = 123.45m, Text = "decimal", At = new DateTime(2024, 1, 2), Day = new DateOnly(2024, 1, 2),
            Time = new TimeOnly(12, 30), Uid = Guid.NewGuid(), Data = [1, 2]
        };
        context.Add(row);
        await context.SaveChangesAsync(Ct);

        Assert.Equal(row.Id, await context.Samples.Where(sample => sample.Decimal == 123.45m)
            .Select(sample => sample.Id).SingleAsync(Ct));
    }
}
