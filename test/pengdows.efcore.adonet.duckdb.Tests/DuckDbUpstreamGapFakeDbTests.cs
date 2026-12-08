using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace pengdows.efcore.adonet.duckdb.Tests;

/// <summary>Unit probes for DuckDB native composite type mapping.</summary>
public sealed class DuckDbUpstreamGapFakeDbTests
{
    [Fact]
    public void Explicit_struct_store_type_resolves_the_clr_mapping_but_cannot_be_written_as_a_scalar_literal()
    {
        var db = new FakeDuckDb();
        using var context = db.Context<StructContext>(options => new StructContext(options));
        var mappings = context.GetService<IRelationalTypeMappingSource>();

        var mapping = mappings.FindMapping(typeof(StructValue), "STRUCT(Color VARCHAR, Weight INTEGER)");

        Assert.NotNull(mapping);
        Assert.Equal("STRUCT(Color VARCHAR, Weight INTEGER)", mapping.StoreType);
        Assert.Throws<NotSupportedException>(() => mapping.GenerateSqlLiteral(new StructValue()));
    }

    [Fact]
    public void UseStructMapping_marks_the_complex_property_and_custom_root_column()
    {
        var db = new FakeDuckDb();
        using var context = db.Context<StructContext>(options => new StructContext(options));
        var property = context.Model.FindEntityType(typeof(StructRow))!
            .FindComplexProperty(nameof(StructRow.Value))!;

        Assert.Equal(true, property.FindAnnotation("AdoNet:DuckDB:UseStructMapping")?.Value);
        Assert.Equal("value_column", property.FindAnnotation("AdoNet:DuckDB:StructColumnName")?.Value);
    }

    [Fact]
    public void UseStructMapping_rejects_an_empty_root_column_name_without_marking_the_property()
    {
        var property = new ModelBuilder().Entity<StructRow>().ComplexProperty(row => row.Value);

        Assert.Throws<ArgumentException>(() => property.UseStructMapping(" "));
        Assert.Null(property.Metadata.FindAnnotation("AdoNet:DuckDB:UseStructMapping"));
    }

    [Fact]
    public void UseStructMapping_attribute_opts_the_complex_property_into_native_storage()
    {
        var db = new FakeDuckDb();
        using var context = db.Context<AttributedStructContext>(options => new AttributedStructContext(options));
        var property = context.Model.FindEntityType(typeof(AttributedStructRow))!
            .FindComplexProperty(nameof(AttributedStructRow.Value))!;

        Assert.Contains("STRUCT(", context.Database.GenerateCreateScript(), StringComparison.OrdinalIgnoreCase);
        var color = property.ComplexType.FindProperty(nameof(StructValue.Color))!;
        Assert.IsType<DuckDbStructFieldInfo>(color.FindAnnotation("AdoNet:DuckDB:StructField")?.Value);
    }

    [Fact]
    public void Struct_mapping_records_leaf_to_native_field_paths()
    {
        var db = new FakeDuckDb();
        using var context = db.Context<StructContext>(options => new StructContext(options));
        var complexProperty = context.Model.FindEntityType(typeof(StructRow))!
            .FindComplexProperty(nameof(StructRow.Value))!;
        var color = complexProperty.ComplexType.FindProperty(nameof(StructValue.Color))!;
        var weight = complexProperty.ComplexType.FindProperty(nameof(StructValue.Weight))!;
        var colorInfo = Assert.IsType<DuckDbStructFieldInfo>(color.FindAnnotation("AdoNet:DuckDB:StructField")?.Value);
        var weightInfo = Assert.IsType<DuckDbStructFieldInfo>(weight.FindAnnotation("AdoNet:DuckDB:StructField")?.Value);

        Assert.Equal("value_column", colorInfo.StructColumnName);
        Assert.Equal("hue", colorInfo.LeafFieldName);
        Assert.Equal("value_column", weightInfo.StructColumnName);
        Assert.Equal("weight", weightInfo.LeafFieldName);
    }

    [Fact]
    public void Complex_leaf_queries_read_the_native_struct_field()
    {
        var db = new FakeDuckDb();
        using var context = db.Context<StructContext>(options => new StructContext(options));

        var sql = context.Rows.Select(row => row.Value.Color).ToQueryString();

        Assert.Contains("value_column", sql);
        Assert.Contains("hue", sql);
        Assert.DoesNotContain("Value_Color", sql);
    }

    [Fact]
    public void Struct_complex_properties_generate_a_native_column_definition()
    {
        var db = new FakeDuckDb();
        using var context = db.Context<StructContext>(options => new StructContext(options));

        var sql = context.Database.GenerateCreateScript();

        Assert.Contains("STRUCT(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"hue\"", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Value_Color", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Value_Weight", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Struct_insert_keeps_returning_generated_values()
    {
        var db = new FakeDuckDb();
        await using var context = db.Context<GeneratedKeyContext>(options => new GeneratedKeyContext(options));
        db.Returns([17]);
        var row = new GeneratedKeyRow { Value = new GeneratedKeyValue { Name = "generated", Count = 5 } };

        context.Rows.Add(row);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(17, row.Id);
        Assert.Contains("struct_pack", Assert.Single(db.Commands), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RETURNING \"Id\"", Assert.Single(db.Commands), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Value_Count", Assert.Single(db.Commands), StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StructValue
    {
        public string Color { get; set; } = "";
        public int Weight { get; set; }
    }

    private sealed class StructRow
    {
        public int Id { get; set; }
        public StructValue Value { get; set; } = new();
    }

    private sealed class StructContext(DbContextOptions<StructContext> options) : DbContext(options)
    {
        public DbSet<StructRow> Rows => Set<StructRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<StructRow>();
            var value = entity.ComplexProperty(row => row.Value).UseStructMapping("value_column");
            value.Property(item => item.Color).HasStructFieldName("hue");
        }
    }

    private sealed class AttributedStructRow
    {
        public int Id { get; set; }
        [UseStructMapping]
        public StructValue Value { get; set; } = new();
    }

    private sealed class AttributedStructContext(DbContextOptions<AttributedStructContext> options) : DbContext(options)
    {
        public DbSet<AttributedStructRow> Rows => Set<AttributedStructRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<AttributedStructRow>();
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedNever();
            entity.ComplexProperty(row => row.Value);
        }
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
            row.HasKey(value => value.Id);
            row.Property(value => value.Id).UseAutoIncrement();
            var value = row.ComplexProperty(item => item.Value).UseStructMapping("payload");
            value.Property(item => item.Name).IsRequired();
            value.Property(item => item.Count).IsRequired();
        }
    }
}
