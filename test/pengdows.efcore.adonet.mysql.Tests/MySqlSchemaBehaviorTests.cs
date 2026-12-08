using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using pengdows.efcore.adonet.Testing;

namespace pengdows.efcore.adonet.mysql.Tests;

public sealed class MySqlSchemaBehaviorTests
{
    [Fact]
    public void Default_schema_behavior_throws_for_schema_mapped_entities()
    {
        using var context = CreateContext();

        var error = Assert.Throws<InvalidOperationException>(() => _ = context.Model);

        Assert.Contains("schema", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Default_schema_behavior_throws_for_model_default_schema()
    {
        using var context = new DefaultSchemaContext(new DbContextOptionsBuilder<DefaultSchemaContext>()
            .AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost")
            .Options);

        var error = Assert.Throws<InvalidOperationException>(() => _ = context.Model);

        Assert.Contains("default schema", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Ignore_schema_behavior_drops_the_schema_from_identifiers()
    {
        using var context = CreateContext(options => options.SchemaBehavior(MySqlSchemaBehavior.Ignore));

        Assert.Equal("`Blogs`", context.GetService<ISqlGenerationHelper>().DelimitIdentifier("Blogs", "OtherDb"));
        Assert.NotNull(context.Model);
    }

    [Fact]
    public void Translate_schema_behavior_uses_the_translated_object_name()
    {
        using var context = CreateContext(options => options.SchemaBehavior(MySqlSchemaBehavior.Translate, (schema, name) => $"{schema}_{name}"));

        Assert.Equal("`OtherDb_Blogs`", context.GetService<ISqlGenerationHelper>().DelimitIdentifier("Blogs", "OtherDb"));
        Assert.NotNull(context.Model);
    }

    private static SchemaContext CreateContext(Action<pengdows.efcore.adonet.Infrastructure.AdoNetDbContextOptionsBuilder>? configure = null)
        => new(new DbContextOptionsBuilder<SchemaContext>()
            .AllowManyDialects()
            .UseAdoNetMySqlWithoutDetection("Server=localhost", configure)
            .Options);

    private sealed class SchemaContext(DbContextOptions<SchemaContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<SchemaEntity>().ToTable("Blogs", "OtherDb");
    }

    private sealed class SchemaEntity
    {
        public int Id { get; set; }
    }

    private sealed class DefaultSchemaContext(DbContextOptions<DefaultSchemaContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("OtherDb");
            modelBuilder.Entity<DefaultSchemaEntity>();
        }
    }

    private sealed class DefaultSchemaEntity
    {
        public int Id { get; set; }
    }
}
