using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteModelValidatorTests
{
    [Fact]
    public void Same_check_constraint_name_on_different_tables_is_allowed()
    {
        using var context = new DuplicateCheckNamesContext(new DbContextOptionsBuilder<DuplicateCheckNamesContext>()
            .UseAdoNetSqlite("Data Source=:memory:")
            .Options);

        var model = context.Model;

        Assert.Equal("SharedCheck", context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(FirstCheckRow))!.GetCheckConstraints().Single().Name);
        Assert.Equal("SharedCheck", context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(SecondCheckRow))!.GetCheckConstraints().Single().Name);
    }

    [Fact]
    public void Configured_schema_emits_the_sqlite_warning()
    {
        var messages = new List<string>();
        using var loggerFactory = CreateLoggerFactory(messages);
        using var context = new SchemaContext(Options<SchemaContext>(loggerFactory));

        _ = context.Model;
        Assert.Equal("app", context.Model.FindEntityType(typeof(Row))!.GetSchema());

        Assert.Contains(messages, message => message.Contains(SqliteEventId.SchemaConfiguredWarning.Name!, StringComparison.Ordinal));
    }

    [Fact]
    public void Configured_sequence_emits_the_sqlite_warning()
    {
        var messages = new List<string>();
        using var loggerFactory = CreateLoggerFactory(messages);
        using var context = new SequenceContext(Options<SequenceContext>(loggerFactory));

        _ = context.Model;

        Assert.Contains(messages, message => message.Contains(SqliteEventId.SequenceConfiguredWarning.Name!, StringComparison.Ordinal));
    }

    [Fact]
    public void Shared_columns_with_different_srids_are_rejected()
    {
        using var context = new SridMismatchContext(new DbContextOptionsBuilder<SridMismatchContext>()
            .UseAdoNetSqlite("Data Source=:memory:")
            .Options);

        var exception = Assert.ThrowsAny<InvalidOperationException>(() => _ = context.Model);

        Assert.Contains("SRID", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Shared", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Shared_tables_with_conflicting_returning_settings_are_rejected()
    {
        using var context = new ReturningMismatchContext(new DbContextOptionsBuilder<ReturningMismatchContext>()
            .UseAdoNetSqlite("Data Source=:memory:")
            .Options);

        var exception = Assert.ThrowsAny<InvalidOperationException>(() => _ = context.Model);

        Assert.Contains("RETURNING", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Shared", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Generated_integer_members_of_a_composite_key_emit_the_sqlite_warning()
    {
        var messages = new List<string>();
        using var loggerFactory = CreateLoggerFactory(messages);
        using var context = new CompositeKeyContext(Options<CompositeKeyContext>(loggerFactory));

        _ = context.Model;

        Assert.Contains(messages, message => message.Contains(SqliteEventId.CompositeKeyWithValueGeneration.Name!, StringComparison.Ordinal));
    }

    [Fact]
    public void Conflicting_identity_and_default_value_emit_the_sqlite_warning()
    {
        var messages = new List<string>();
        using var loggerFactory = CreateLoggerFactory(messages);
        using var context = new DefaultGenerationContext(Options<DefaultGenerationContext>(loggerFactory));

        _ = context.Model;

        Assert.Contains(messages, message => message.Contains(SqliteEventId.ConflictingValueGenerationStrategiesWarning.Name!, StringComparison.Ordinal));
    }

    [Fact]
    public void Conflicting_identity_and_computed_value_emit_the_sqlite_warning()
    {
        var messages = new List<string>();
        using var loggerFactory = CreateLoggerFactory(messages);
        using var context = new ComputedGenerationContext(Options<ComputedGenerationContext>(loggerFactory));

        _ = context.Model;

        Assert.Contains(messages, message => message.Contains(SqliteEventId.ConflictingValueGenerationStrategiesWarning.Name!, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("insert")]
    [InlineData("update")]
    [InlineData("delete")]
    public void Stored_procedure_mappings_are_rejected(string operation)
    {
        using var context = new StoredProcedureContext(modelBuilder =>
        {
            var entity = modelBuilder.Entity<Row>();
            switch (operation)
            {
                case "insert":
                    entity.InsertUsingStoredProcedure("InsertRow", _ => { });
                    break;
                case "update":
                    entity.UpdateUsingStoredProcedure("UpdateRow", _ => { });
                    break;
                case "delete":
                    entity.DeleteUsingStoredProcedure("DeleteRow", _ => { });
                    break;
            }
        });

        var exception = Assert.ThrowsAny<InvalidOperationException>(() => _ = context.Model);

        Assert.Contains("stored procedures", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SQLite", exception.Message, StringComparison.Ordinal);
    }

    private static DbContextOptions<TContext> Options<TContext>(ILoggerFactory loggerFactory)
        where TContext : DbContext
        => new DbContextOptionsBuilder<TContext>()
            .UseAdoNetSqlite("Data Source=:memory:")
            .UseLoggerFactory(loggerFactory)
            .ConfigureWarnings(warnings => warnings.Log(
                SqliteEventId.SchemaConfiguredWarning,
                SqliteEventId.SequenceConfiguredWarning,
                SqliteEventId.CompositeKeyWithValueGeneration,
                SqliteEventId.ConflictingValueGenerationStrategiesWarning))
            .Options;

    private static ILoggerFactory CreateLoggerFactory(List<string> messages)
        => LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(new CapturingLoggerProvider(messages)));

    private sealed class SchemaContext(DbContextOptions<SchemaContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().ToTable("Rows", "app");
    }

    private sealed class StoredProcedureContext(Action<ModelBuilder> configure) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseAdoNetSqlite("Data Source=:memory:");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => configure(modelBuilder);
    }

    private sealed class SequenceContext(DbContextOptions<SequenceContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.HasSequence<int>("RowNumbers");
    }

    private sealed class SridMismatchContext(DbContextOptions<SridMismatchContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<FirstSharedRow>().ToTable("Shared").Property(row => row.Value).HasColumnName("Value").HasSrid(4326);
            modelBuilder.Entity<SecondSharedRow>().ToTable("Shared").Property(row => row.Value).HasColumnName("Value").HasSrid(3857);
            modelBuilder.Entity<FirstSharedRow>()
                .HasOne(row => row.Details)
                .WithOne(row => row.Owner)
                .HasForeignKey<SecondSharedRow>(row => row.Id);
        }
    }

    private sealed class ReturningMismatchContext(DbContextOptions<ReturningMismatchContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ReturningBase>().ToTable("Shared", table => table.UseSqlReturningClause(false));
            modelBuilder.Entity<ReturningDerived>().ToTable("Shared", table => table.UseSqlReturningClause(true));
        }
    }

    private sealed class CompositeKeyContext(DbContextOptions<CompositeKeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CompositeRow>(builder =>
            {
                builder.HasKey(row => new { row.Id, row.Part });
                builder.Property(row => row.Id).ValueGeneratedOnAdd();
            });
    }

    private sealed class DefaultGenerationContext(DbContextOptions<DefaultGenerationContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().Property(row => row.Id).UseAutoincrement().HasDefaultValueSql("42");
    }

    private sealed class ComputedGenerationContext(DbContextOptions<ComputedGenerationContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Row>().Property(row => row.Id).UseAutoincrement().HasComputedColumnSql("42");
    }

    private sealed class DuplicateCheckNamesContext(DbContextOptions<DuplicateCheckNamesContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<FirstCheckRow>().ToTable("First", table => table.HasCheckConstraint("SharedCheck", "1 = 1"));
            modelBuilder.Entity<SecondCheckRow>().ToTable("Second", table => table.HasCheckConstraint("SharedCheck", "1 = 1"));
        }
    }

    private sealed class Row
    {
        public int Id { get; set; }
    }

    private sealed class FirstSharedRow
    {
        public int Id { get; set; }
        public string? Value { get; set; }
        public SecondSharedRow? Details { get; set; }
    }

    private sealed class SecondSharedRow
    {
        public int Id { get; set; }
        public string? Value { get; set; }
        public FirstSharedRow? Owner { get; set; }
    }

    private class ReturningBase
    {
        public int Id { get; set; }
    }

    private sealed class ReturningDerived : ReturningBase
    {
        public string? Value { get; set; }
    }

    private sealed class CompositeRow
    {
        public int Id { get; set; }
        public int Part { get; set; }
    }

    private sealed class FirstCheckRow { public int Id { get; set; } }
    private sealed class SecondCheckRow { public int Id { get; set; } }

    private sealed class CapturingLoggerProvider(List<string> messages) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName)
            => new CapturingLogger(categoryName, messages);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(string categoryName, List<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel)
            => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => messages.Add($"{categoryName} {logLevel} {eventId.Name} {formatter(state, exception)}");
    }
}
