using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using pengdows.efcore.adonet.sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Data.Sqlite;

namespace Microsoft.EntityFrameworkCore.Sqlite.Tests;

/// <summary>
///     Microsoft's <c>UseAutoincrement</c>: an integer key is AUTOINCREMENT in SQLite's DDL, and its strategy reads back as
///     <c>SqliteValueGenerationStrategy.Autoincrement</c>.
/// </summary>
public class SqliteUpstreamValueGenerationTests
{
    public sealed class Counter
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class MetadataCustomer
    {
        public int Id { get; set; }
        public int OtherId { get; set; }
        public int CustomerId { get; set; }
        public string StringId { get; set; } = "";
        public int Id1 { get; set; }
        public int Id2 { get; set; }
        public int? OptionalId { get; set; }
        public string? Name { get; set; }
    }

    private sealed class MetadataOrder
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
    }

    private sealed class MetadataCustomerWithStringKey
    {
        public string Id { get; set; } = "";
    }

    [Fact]
    public void Value_generation_strategy_property_get_set_reset()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.Id).Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
        property.SetValueGenerationStrategy(SqliteValueGenerationStrategy.Autoincrement);
        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.GetValueGenerationStrategy());
        property.SetValueGenerationStrategy(null);
        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_set_on_mutable_property()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.Id).Metadata;

        property.SetValueGenerationStrategy(SqliteValueGenerationStrategy.Autoincrement);

        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_default_none_without_conventions()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.Id).Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_for_non_key_property()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.OtherId).Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_for_non_integer_key()
    {
        var property = new ModelBuilder().Entity<MetadataCustomerWithStringKey>().Property(customer => customer.Id).Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_for_composite_key()
    {
        var modelBuilder = new ModelBuilder();
        modelBuilder.Entity<MetadataCustomer>().HasKey(customer => new { customer.Id1, customer.Id2 });

        var entity = modelBuilder.Entity<MetadataCustomer>();
        Assert.Equal(SqliteValueGenerationStrategy.None, entity.Property(customer => customer.Id1).Metadata.GetValueGenerationStrategy());
        Assert.Equal(SqliteValueGenerationStrategy.None, entity.Property(customer => customer.Id2).Metadata.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_when_default_value_set()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.Id).HasDefaultValue(42).Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_when_default_value_sql_set()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.Id).HasDefaultValueSql("1").Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_when_computed_column_sql_set()
    {
        var property = new ModelBuilder().Entity<MetadataCustomer>().Property(customer => customer.Id).HasComputedColumnSql("1").Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Value_generation_strategy_none_for_foreign_key_property()
    {
        var modelBuilder = new ModelBuilder();
        modelBuilder.Entity<MetadataOrder>(entity =>
        {
            entity.HasKey(order => order.Id);
            entity.HasOne<MetadataCustomer>().WithMany().HasForeignKey(order => order.CustomerId);
        });

        var property = modelBuilder.Entity<MetadataOrder>().Property(order => order.CustomerId).Metadata;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
    }

    public sealed class AutoincrementContext(DbContextOptions<AutoincrementContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Counter>(b => b.Property(x => x.Id).UseAutoincrement());
    }

    public sealed class NonKeyAutoincrementContext(DbContextOptions<NonKeyAutoincrementContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Counter>().Property(x => x.Name).UseAutoincrement();
    }

    public sealed class TableOverrideContext(DbContextOptions<TableOverrideContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Counter>().ToTable("Counters", table => table.Property(row => row.Id).UseAutoincrement());
    }

    public sealed class PlainContext(DbContextOptions<PlainContext> options) : DbContext(options)
    {
        public DbSet<Counter> Counters => Set<Counter>();
    }

    public sealed class ExplicitNoneContext(DbContextOptions<ExplicitNoneContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Counter>().Property(x => x.Id).HasAnnotation(
                SqlitePropertyExtensions.ValueGenerationStrategyAnnotation, SqliteValueGenerationStrategy.None);
    }


    private static DbContextOptions<T> Options<T>() where T : DbContext
        => new DbContextOptionsBuilder<T>().ConfigureWarnings(w => w.Ignore(CoreEventId.ManyServiceProvidersCreatedWarning)).UseAdoNetSqlite("Data Source=:memory:").Options;

    [Fact]
    public void UseAutoincrement_sets_the_autoincrement_strategy()
    {
        using var context = new AutoincrementContext(Options<AutoincrementContext>());

        var property = context.Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Id))!;

        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.GetDefaultValueGenerationStrategy());
        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void Generic_UseAutoincrement_sets_the_autoincrement_strategy()
    {
        var property = new ModelBuilder().Entity<Counter>().Property(row => row.Id).UseAutoincrement();

        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.Metadata.GetValueGenerationStrategy());
    }

    [Fact]
    public void UseAutoincrement_marks_a_property_for_value_generation()
    {
        using var context = new NonKeyAutoincrementContext(Options<NonKeyAutoincrementContext>());
        var property = context.Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Name))!;

        Assert.Equal(ValueGenerated.OnAdd, property.ValueGenerated);
        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.GetValueGenerationStrategy());
    }

    [Fact]
    public void ColumnBuilder_UseAutoincrement_sets_the_store_object_override()
    {
        using var context = new TableOverrideContext(Options<TableOverrideContext>());
        var property = context.Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Id))!;
        var storeObject = StoreObjectIdentifier.Table("Counters");

        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.FindOverrides(storeObject)!.GetValueGenerationStrategy());
        Assert.Contains("AUTOINCREMENT", context.Database.GenerateCreateScript());
    }

    [Fact]
    public void Convention_metadata_apis_preserve_annotation_configuration_source()
    {
        var modelBuilder = new ModelBuilder();
        var property = modelBuilder.Entity<Counter>().Property(x => x.Id).Metadata;
        var conventionProperty = (IConventionProperty)property;

        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement,
            conventionProperty.SetValueGenerationStrategy(SqliteValueGenerationStrategy.Autoincrement, fromDataAnnotation: true));
        Assert.Equal(ConfigurationSource.DataAnnotation, conventionProperty.GetValueGenerationStrategyConfigurationSource());
        var storeObject = StoreObjectIdentifier.Table("Counters");
        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement,
            conventionProperty.SetValueGenerationStrategy(SqliteValueGenerationStrategy.Autoincrement, storeObject, fromDataAnnotation: true));
        Assert.Equal(ConfigurationSource.DataAnnotation, conventionProperty.GetValueGenerationStrategyConfigurationSource(storeObject));
        Assert.Equal(4326, conventionProperty.SetSrid(4326, fromDataAnnotation: true));
        Assert.Equal(ConfigurationSource.DataAnnotation, conventionProperty.GetSridConfigurationSource());
    }

    [Fact]
    public void An_autoincrement_key_is_created_with_AUTOINCREMENT()
    {
        using var context = new AutoincrementContext(Options<AutoincrementContext>());

        Assert.Contains("AUTOINCREMENT", context.Database.GenerateCreateScript());
    }

    // Microsoft SQLite defaults an eligible integer primary key to AUTOINCREMENT.
    [Fact]
    public void An_eligible_key_without_explicit_strategy_uses_autoincrement_by_default()
    {
        using var context = new PlainContext(Options<PlainContext>());

        var property = context.Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Id))!;

        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, property.GetValueGenerationStrategy());
        Assert.Contains("AUTOINCREMENT", context.Database.GenerateCreateScript());
    }

    [Fact]
    public void An_explicit_none_strategy_overrides_the_default()
    {
        using var context = new ExplicitNoneContext(Options<ExplicitNoneContext>());
        var property = context.Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Id))!;

        Assert.Equal(SqliteValueGenerationStrategy.None, property.GetValueGenerationStrategy());
        Assert.DoesNotContain("AUTOINCREMENT", context.Database.GenerateCreateScript());
    }

    [Fact]
    public async Task Converted_enum_string_and_uint_keys_read_back_autoincrement_values()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new ConvertedKeyContext(new DbContextOptionsBuilder<ConvertedKeyContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);

        var uintRows = new[] { new UIntKeyRow(), new UIntKeyRow() };
        context.AddRange(uintRows);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        var intEnumRows = new[] { new IntEnumKeyRow(), new IntEnumKeyRow() };
        context.AddRange(intEnumRows);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        var ushortEnumRows = new[] { new UShortEnumKeyRow(), new UShortEnumKeyRow() };
        context.AddRange(ushortEnumRows);
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        var stringRows = new[] { new StringKeyRow(), new StringKeyRow() };
        context.AddRange(stringRows);
        await context.SaveChangesAsync(ct);

        Assert.Equal([1u, 2u], uintRows.Select(row => row.Id));
        Assert.Equal([1, 2], intEnumRows.Select(row => (int)row.Id));
        Assert.Equal([1, 2], ushortEnumRows.Select(row => (int)row.Id));
        Assert.Equal(["1", "2"], stringRows.Select(row => row.Id));
    }

    private enum IntEnumKey { Zero, One }
    private enum UShortEnumKey : ushort { Zero, One }

    private sealed class UIntKeyRow { public uint Id { get; set; } }
    private sealed class IntEnumKeyRow { public IntEnumKey Id { get; set; } }
    private sealed class UShortEnumKeyRow { public UShortEnumKey Id { get; set; } }
    private sealed class StringKeyRow { public string Id { get; set; } = null!; }
    private static int ParseStringKey(string value) => int.TryParse(value, out var parsed) ? parsed : 0;
    private static string FormatStringKey(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private sealed class TemporaryStringValueGenerator : Microsoft.EntityFrameworkCore.ValueGeneration.ValueGenerator<string>
    {
        private int _next;
        public override bool GeneratesTemporaryValues => true;
        public override string Next(EntityEntry entry) => $"temporary-{Interlocked.Increment(ref _next)}";
    }

    private sealed class ConvertedKeyContext(DbContextOptions<ConvertedKeyContext> options) : DbContext(options)
    {
        public DbSet<UIntKeyRow> UIntRows => Set<UIntKeyRow>();
        public DbSet<IntEnumKeyRow> IntEnumRows => Set<IntEnumKeyRow>();
        public DbSet<UShortEnumKeyRow> UShortEnumRows => Set<UShortEnumKeyRow>();
        public DbSet<StringKeyRow> StringRows => Set<StringKeyRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<UIntKeyRow>().Property(row => row.Id).HasConversion<int>();
            modelBuilder.Entity<IntEnumKeyRow>().Property(row => row.Id).ValueGeneratedOnAdd();
            modelBuilder.Entity<UShortEnumKeyRow>().Property(row => row.Id).ValueGeneratedOnAdd();
            modelBuilder.Entity<StringKeyRow>().Property(row => row.Id)
                .HasValueGenerator<TemporaryStringValueGenerator>()
                .HasConversion(value => ParseStringKey(value), value => FormatStringKey(value))
                .ValueGeneratedOnAdd();
        }
    }

    [Fact]
    public void Runtime_model_does_not_retain_design_time_sqlite_autoincrement_and_srid_annotations()
    {
        using var context = new AutoincrementContext(Options<AutoincrementContext>());
        var runtimeProperty = context.Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Id))!;
        var designProperty = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Counter))!.FindProperty(nameof(Counter.Id))!;

        Assert.Null(runtimeProperty.FindAnnotation("Sqlite:Autoincrement"));
        Assert.Null(runtimeProperty.FindAnnotation("Sqlite:Srid"));
        Assert.NotNull(designProperty.FindAnnotation("Sqlite:ValueGenerationStrategy"));
    }

    [Fact]
    public async Task Generated_integer_key_can_insert_explicit_default_values_when_generation_is_disabled()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new NeverGeneratedKeyContext(new DbContextOptionsBuilder<NeverGeneratedKeyContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        context.Rows.AddRange(new NeverGeneratedKeyRow { Id = 0 }, new NeverGeneratedKeyRow { Id = 1 });
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        var persistedKeys = await context.Rows.OrderBy(row => row.Id).Select(row => row.Id).ToArrayAsync(ct);
        Assert.Equal(new[] { 0, 1 }, persistedKeys);
    }

    [Fact]
    public async Task Nullable_non_generated_key_accepts_explicit_zero_and_nonzero_values()
    {
        var ct = Ct;
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(ct);
        await using var context = new NullableKeyContext(new DbContextOptionsBuilder<NullableKeyContext>().UseAdoNetSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync(ct);
        context.Rows.AddRange(new NullableKeyRow { Id = 0 }, new NullableKeyRow { Id = 7 });
        await context.SaveChangesAsync(ct);
        context.ChangeTracker.Clear();

        var persistedKeys = await context.Rows.OrderBy(row => row.Id).Select(row => row.Id).ToArrayAsync(ct);
        Assert.Equal(new int?[] { 0, 7 }, persistedKeys);
    }

    private sealed class NeverGeneratedKeyRow { public int Id { get; set; } }
    private sealed class NeverGeneratedKeyContext(DbContextOptions<NeverGeneratedKeyContext> options) : DbContext(options)
    {
        public DbSet<NeverGeneratedKeyRow> Rows => Set<NeverGeneratedKeyRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<NeverGeneratedKeyRow>().Property(row => row.Id).ValueGeneratedNever();
    }

    private sealed class NullableKeyRow { public int? Id { get; set; } }
    private sealed class NullableKeyContext(DbContextOptions<NullableKeyContext> options) : DbContext(options)
    {
        public DbSet<NullableKeyRow> Rows => Set<NullableKeyRow>();
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<NullableKeyRow>().Property(row => row.Id).ValueGeneratedNever();
    }

}
