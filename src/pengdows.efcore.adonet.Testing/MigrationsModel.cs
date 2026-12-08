using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace pengdows.efcore.adonet.Testing;

public class Author
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    public List<Book> Books { get; set; } = [];
}

public class Book
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public Author Author { get; set; } = null!;

    [MaxLength(200)]
    public string Title { get; set; } = "";

    public decimal Price { get; set; }
    public bool InPrint { get; set; }
    public DateTime Published { get; set; }
    public Guid Isbn { get; set; }
    public string? Notes { get; set; }
}

/// <summary>A table whose foreign key references the table itself: a tree.</summary>
public class Category
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = "";

    public int? ParentId { get; set; }
    public Category? Parent { get; set; }
    public List<Category> Children { get; set; } = [];
}

/// <summary>Schema built by EF from the model (CreateTables) rather than by hand-written DDL.</summary>
public class SchemaContext(DbContextOptions<SchemaContext> options) : DbContext(options)
{
    public DbSet<Author> Authors => Set<Author>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Author>().ToTable("SchemaAuthors");
        modelBuilder.Entity<Category>().ToTable("SchemaCategories");
        modelBuilder.Entity<Book>(b =>
        {
            b.ToTable("SchemaBooks");
            b.Property(x => x.Price).HasPrecision(10, 2);
            b.HasIndex(x => x.Title).IsUnique();
        });
    }
}

/// <summary>
///     Names longer than any database's identifier limit, alike for their first 70 characters: the column and index names
///     EF makes from them must be shortened to fit and still differ.
/// </summary>
public class LongNamed
{
    public int Id { get; set; }
    public int TheReferenceNumberThatTheWarehouseAssignsWhenAParcelArrivesAtTheDockOne { get; set; }
    public int TheReferenceNumberThatTheWarehouseAssignsWhenAParcelArrivesAtTheDockTwo { get; set; }
}

public class LongNamesContext(DbContextOptions<LongNamesContext> options) : DbContext(options)
{
    public DbSet<LongNamed> LongNames => Set<LongNamed>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<LongNamed>(b =>
        {
            b.HasIndex(x => x.TheReferenceNumberThatTheWarehouseAssignsWhenAParcelArrivesAtTheDockOne);
            b.HasIndex(x => x.TheReferenceNumberThatTheWarehouseAssignsWhenAParcelArrivesAtTheDockTwo);
        });
}

/// <summary>Unsized strings and bytes as a key and as indexed columns, which some databases can't index unbounded.</summary>
public class Keyed
{
    [Key]
    public string Code { get; set; } = "";

    public string Indexed { get; set; } = "";
    public string AnsiIndexed { get; set; } = "";
    public byte[] Hash { get; set; } = [];
}

public class KeyedContext(DbContextOptions<KeyedContext> options) : DbContext(options)
{
    public DbSet<Keyed> Keyed => Set<Keyed>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.Entity<Keyed>(b =>
        {
            b.ToTable("Keyed");
            b.HasIndex(k => k.Indexed).IsUnique();
            b.HasIndex(k => k.AnsiIndexed);
            b.Property(k => k.AnsiIndexed).IsUnicode(false);
            b.HasIndex(k => k.Hash);
        });
}

/// <summary>Schema built by applying the migrations below.</summary>
public class MigrationsContext(DbContextOptions<MigrationsContext> options) : DbContext(options)
{
    public DbSet<Author> Authors => Set<Author>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Author>(a =>
        {
            a.ToTable("Writers");
            a.Property(x => x.Name).HasColumnName("FullName");
            a.Ignore(x => x.Books);
        });
        modelBuilder.Ignore<Book>();
    }
}

public static class MigrationIds
{
    public const string Initial = "20260101000000_Initial";
    public const string Reshape = "20260102000000_Reshape";
    public const string AlterCode = "20260103000000_AlterCode";
}

/// <summary>Creates a table with an identity key, then a second with a foreign key and indexes.</summary>
[DbContext(typeof(MigrationsContext))]
[Migration(MigrationIds.Initial)]
public class InitialMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Authors",
            columns: t => new
            {
                Id = t.Column<int>(nullable: false).Annotation(AdoNetAnnotationNames.Identity, true),
                Name = t.Column<string>(maxLength: 100, nullable: false)
            },
            constraints: t => t.PrimaryKey("PK_Authors", x => x.Id));

        migrationBuilder.CreateTable(
            name: "Shelves",
            columns: t => new
            {
                Id = t.Column<int>(nullable: false).Annotation(AdoNetAnnotationNames.Identity, true),
                AuthorId = t.Column<int>(nullable: false),
                Label = t.Column<string>(maxLength: 50, nullable: true),
                Code = t.Column<string>(maxLength: 20, nullable: true)
            },
            constraints: t =>
            {
                t.PrimaryKey("PK_Shelves", x => x.Id);
                t.ForeignKey("FK_Shelves_Authors", x => x.AuthorId, "Authors", "Id");
            });

        migrationBuilder.CreateIndex("IX_Shelves_AuthorId", "Shelves", "AuthorId");
        migrationBuilder.CreateIndex("IX_Shelves_Code", "Shelves", "Code");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("Shelves").Annotation(AdoNetAnnotationNames.IdentityColumns, new[] { "Id" });
        migrationBuilder.DropTable("Authors").Annotation(AdoNetAnnotationNames.IdentityColumns, new[] { "Id" });
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("Authors", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasAnnotation(AdoNetAnnotationNames.Identity, true);
            b.Property<string>("Name").IsRequired().HasMaxLength(100);
            b.HasKey("Id").HasName("PK_Authors");
            b.ToTable("Authors");
        });

        modelBuilder.Entity("Shelves", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasAnnotation(AdoNetAnnotationNames.Identity, true);
            b.Property<int>("AuthorId");
            b.Property<string>("Label").HasMaxLength(50);
            b.Property<string>("Code").HasMaxLength(20);
            b.HasKey("Id").HasName("PK_Shelves");
            b.HasIndex("AuthorId").HasDatabaseName("IX_Shelves_AuthorId");
            b.HasIndex("Code").HasDatabaseName("IX_Shelves_Code");
            b.HasOne("Authors", null).WithMany().HasForeignKey("AuthorId").HasConstraintName("FK_Shelves_Authors")
                .OnDelete(DeleteBehavior.NoAction);
            b.ToTable("Shelves");
        });
    }
}

/// <summary>Renames and adds columns, renames a table, and swaps an index.</summary>
[DbContext(typeof(MigrationsContext))]
[Migration(MigrationIds.Reshape)]
public class ReshapeMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_Shelves_Code", "Shelves");
        migrationBuilder.AddColumn<int>("Capacity", "Shelves", nullable: false, defaultValue: 10);
        migrationBuilder.CreateIndex("IX_Shelves_Label", "Shelves", "Label", unique: true);
        migrationBuilder.RenameColumn("Name", "Authors", "FullName");
        migrationBuilder.RenameTable("Authors", newName: "Writers").Annotation(AdoNetAnnotationNames.IdentityColumns, new[] { "Id" });
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
        => MigrationTargets.Shelves(modelBuilder, codeLength: 20, codeRequired: false);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameTable("Writers", newName: "Authors").Annotation(AdoNetAnnotationNames.IdentityColumns, new[] { "Id" });
        migrationBuilder.RenameColumn("FullName", "Authors", "Name");
        migrationBuilder.DropIndex("IX_Shelves_Label", "Shelves");
        migrationBuilder.DropColumn("Capacity", "Shelves");
        migrationBuilder.CreateIndex("IX_Shelves_Code", "Shelves", "Code");
    }
}

/// <summary>Widens an unindexed column and makes it required with a default.</summary>
[DbContext(typeof(MigrationsContext))]
[Migration(MigrationIds.AlterCode)]
public class AlterCodeMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AlterColumn<string>(
            "Code", "Shelves", maxLength: 40, nullable: false, defaultValue: "none", oldMaxLength: 20, oldNullable: true);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.AlterColumn<string>(
            "Code", "Shelves", maxLength: 20, nullable: true, oldMaxLength: 40, oldNullable: false, oldDefaultValue: "none");

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
        => MigrationTargets.Shelves(modelBuilder, codeLength: 40, codeRequired: true);
}

/// <summary>
///     The schema after a migration, as the designer file EF scaffolds beside one records it: a database that rebuilds a
///     table to change it (SQLite) builds the new table from this.
/// </summary>
internal static class MigrationTargets
{
    public static void Shelves(ModelBuilder modelBuilder, int codeLength, bool codeRequired)
    {
        modelBuilder.Entity("Writers", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasAnnotation(AdoNetAnnotationNames.Identity, true);
            b.Property<string>("FullName").IsRequired().HasMaxLength(100);
            b.HasKey("Id").HasName("PK_Authors");
            b.ToTable("Writers");
        });

        modelBuilder.Entity("Shelves", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasAnnotation(AdoNetAnnotationNames.Identity, true);
            b.Property<int>("AuthorId");
            b.Property<int>("Capacity").HasDefaultValue(10);
            var code = b.Property<string>("Code").HasMaxLength(codeLength);
            if (codeRequired)
            {
                code.IsRequired().HasDefaultValue("none");
            }

            b.Property<string>("Label").HasMaxLength(50);
            b.HasKey("Id").HasName("PK_Shelves");
            b.HasIndex("AuthorId").HasDatabaseName("IX_Shelves_AuthorId");
            b.HasIndex("Label").IsUnique().HasDatabaseName("IX_Shelves_Label");
            b.HasOne("Writers", null).WithMany().HasForeignKey("AuthorId").HasConstraintName("FK_Shelves_Authors")
                .OnDelete(DeleteBehavior.NoAction);
            b.ToTable("Shelves");
        });
    }
}

/// <summary>A context whose only migration fails while its SQL is generated, after EF has begun its transaction.</summary>
public class BrokenMigrationsContext(DbContextOptions<BrokenMigrationsContext> options) : DbContext(options);

[DbContext(typeof(BrokenMigrationsContext))]
[Migration("20260201000000_Broken")]
public class BrokenMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => throw new NotSupportedException("This migration can't be generated.");
}

public static class MigrationsOptions
{
    /// <summary>The test migrations have no model snapshot, which EF otherwise reports as pending model changes.</summary>
    public static DbContextOptionsBuilder<TContext> ForTestMigrations<TContext>(this DbContextOptionsBuilder<TContext> builder)
        where TContext : DbContext
        => builder.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
}
