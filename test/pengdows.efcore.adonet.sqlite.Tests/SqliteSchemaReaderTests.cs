using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Scaffolding;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.Sqlite;
using pengdows.efcore.adonet.Scaffolding;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore.Diagnostics;
using pengdows.crud.fakeDb;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
///     Reverse engineering reads what Microsoft's SQLite model factory reads from sqlite_master and the PRAGMA table functions:
///     AUTOINCREMENT keys, generated columns, unique constraints, descending and partial indexes, and foreign keys naming no
///     column (the principal's key). Over fakeDb's scripted catalog rows, in the order the reader asks for them.
///     Behaviour reference (not copied):
///     https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Scaffolding/Internal/SqliteDatabaseModelFactory.cs
/// </summary>
public class SqliteSchemaReaderTests
{
    [Fact]
    public void Scaffold_warnings_report_unsupported_schemas_and_missing_requested_tables()
    {
        var messages = new List<(EventId Id, string Message)>();
        using var loggerFactory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(new ScaffoldLoggerProvider(messages)));
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Existing (Id INTEGER PRIMARY KEY);";
            command.ExecuteNonQuery();
        }

        using var serviceProvider = CreateScaffoldingServices(loggerFactory);
        var factory = serviceProvider.GetRequiredService<IDatabaseModelFactory>();
        _ = factory.Create(connection, new DatabaseModelFactoryOptions(["Missing"], ["unsupported"]));

        Assert.Contains(messages, entry => entry.Id == SqliteEventId.SchemasNotSupportedWarning);
        Assert.Contains(messages, entry => entry.Id == SqliteEventId.MissingTableWarning && entry.Message.Contains("Missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Scaffold_warnings_report_missing_foreign_key_principals_and_columns()
    {
        var messages = new List<(EventId Id, string Message)>();
        using var loggerFactory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(new ScaffoldLoggerProvider(messages)));
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Principal (Id INTEGER PRIMARY KEY); CREATE TABLE Child (Id INTEGER PRIMARY KEY, PrincipalId INTEGER REFERENCES Principal(MissingColumn));";
            command.ExecuteNonQuery();
        }

        using var serviceProvider = CreateScaffoldingServices(loggerFactory);
        var factory = serviceProvider.GetRequiredService<IDatabaseModelFactory>();
        _ = factory.Create(connection, new DatabaseModelFactoryOptions(["Child", "Principal"], []));

        Assert.Contains(messages, entry => entry.Id == SqliteEventId.ForeignKeyPrincipalColumnMissingWarning);
    }

    [Fact]
    public void Scaffold_warning_reports_a_missing_foreign_key_principal_table()
    {
        var messages = new List<(EventId Id, string Message)>();
        using var loggerFactory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(new ScaffoldLoggerProvider(messages)));
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Principal (Id INTEGER PRIMARY KEY); CREATE TABLE Child (Id INTEGER PRIMARY KEY, PrincipalId INTEGER REFERENCES Principal(Id));";
            command.ExecuteNonQuery();
        }

        using var serviceProvider = CreateScaffoldingServices(loggerFactory);
        var factory = serviceProvider.GetRequiredService<IDatabaseModelFactory>();
        _ = factory.Create(connection, new DatabaseModelFactoryOptions(["Child"], []));

        Assert.Contains(messages, entry => entry.Id == SqliteEventId.ForeignKeyReferencesMissingTableWarning);
    }

    private sealed class ScaffoldLoggerProvider(List<(EventId Id, string Message)> messages) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ScaffoldLogger(messages);
        public void Dispose() { }
    }

    private static ServiceProvider CreateScaffoldingServices(ILoggerFactory loggerFactory)
    {
        var services = new ServiceCollection();
        services.AddSingleton(loggerFactory);
        new SqliteDesignTimeServices().ConfigureDesignTimeServices(services);
        return services.BuildServiceProvider();
    }

    private sealed class ScaffoldLogger(List<(EventId Id, string Message)> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => messages.Add((eventId, formatter(state, exception)));
    }
    [Fact]
    public void The_public_database_model_factory_reads_a_real_sqlite_schema()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Blogs (Id INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, Name TEXT COLLATE NOCASE DEFAULT 'guest', Doubled INTEGER GENERATED ALWAYS AS (Id * 2) STORED);
                CREATE TABLE Posts (Id INTEGER PRIMARY KEY, BlogId INTEGER REFERENCES Blogs(Id) ON DELETE CASCADE, Slug TEXT UNIQUE);
                CREATE INDEX IX_Posts_BlogId ON Posts(BlogId DESC) WHERE BlogId > 0;
                CREATE VIEW BlogNames AS SELECT Name FROM Blogs;
                """;
            command.ExecuteNonQuery();
        }

        var pengdows = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions());
        Assert.Equal(new[] { "BlogNames", "Blogs", "Posts" }, pengdows.Tables.Select(t => t.Name).Order());
        Assert.Equal(ReferentialAction.Cascade, pengdows.Tables.Single(t => t.Name == "Posts").ForeignKeys.Single().OnDelete);
        Assert.Equal("BlogId > 0", pengdows.Tables.Single(t => t.Name == "Posts").Indexes.Single().Filter);
        Assert.IsType<DatabaseView>(pengdows.Tables.Single(t => t.Name == "BlogNames"));
        Assert.False(pengdows.Tables.Single(t => t.Name == "Posts").Columns.Single(c => c.Name == "Id").IsNullable);
        var blogs = pengdows.Tables.Single(t => t.Name == "Blogs");
        Assert.Equal("Id * 2", blogs.Columns.Single(c => c.Name == "Doubled").ComputedColumnSql);
        Assert.Equal("NOCASE", blogs.Columns.Single(c => c.Name == "Name").Collation);
        Assert.Equal("'guest'", blogs.Columns.Single(c => c.Name == "Name").DefaultValueSql);
    }

    [Fact]
    public void The_public_factory_matches_table_filters_case_insensitively()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Blogs (Id INTEGER PRIMARY KEY); CREATE TABLE Posts (Id INTEGER PRIMARY KEY, BlogId INTEGER REFERENCES Blogs(Id));";
            command.ExecuteNonQuery();
        }

        var model = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions(tables: ["blogs"]));

        Assert.Equal(["Blogs"], model.Tables.Select(t => t.Name));
        Assert.Empty(model.Tables.Single().ForeignKeys);
    }

    [Fact]
    public void The_public_factory_parses_typed_column_defaults()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Defaults (Count INTEGER DEFAULT (42), Enabled BOOLEAN DEFAULT 1, Name TEXT DEFAULT 'guest', Ratio REAL DEFAULT 1.25);";
            command.ExecuteNonQuery();
        }

        var table = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single();

        Assert.Equal(42L, Convert.ToInt64(table.Columns.Single(c => c.Name == "Count").DefaultValue, CultureInfo.InvariantCulture));
        Assert.Equal(true, table.Columns.Single(c => c.Name == "Enabled").DefaultValue);
        Assert.Equal("guest", table.Columns.Single(c => c.Name == "Name").DefaultValue);
        Assert.Equal(1.25d, table.Columns.Single(c => c.Name == "Ratio").DefaultValue);
    }

    [Fact]
    public void The_public_factory_parses_boolean_double_and_quoted_string_defaults()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Defaults (Enabled BOOLEAN DEFAULT 1, Disabled BOOLEAN DEFAULT 0, Ratio REAL DEFAULT 1.25, Quoted TEXT DEFAULT 'it''s ready');";
            command.ExecuteNonQuery();
        }

        var table = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single();

        Assert.Equal(true, table.Columns.Single(c => c.Name == "Enabled").DefaultValue);
        Assert.Equal(false, table.Columns.Single(c => c.Name == "Disabled").DefaultValue);
        Assert.Equal(1.25d, table.Columns.Single(c => c.Name == "Ratio").DefaultValue);
        Assert.Equal("it's ready", table.Columns.Single(c => c.Name == "Quoted").DefaultValue);
    }

    [Fact]
    public void The_public_factory_keeps_non_literal_datetime_defaults_as_sql()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Defaults (CurrentTime DATETIME DEFAULT CURRENT_TIMESTAMP, InvalidTime DATETIME DEFAULT 'not a date');";
            command.ExecuteNonQuery();
        }

        var columns = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single().Columns;

        Assert.Null(columns.Single(c => c.Name == "CurrentTime").DefaultValue);
        Assert.Contains("CURRENT_TIMESTAMP", columns.Single(c => c.Name == "CurrentTime").DefaultValueSql);
        Assert.Null(columns.Single(c => c.Name == "InvalidTime").DefaultValue);
        Assert.Equal("'not a date'", columns.Single(c => c.Name == "InvalidTime").DefaultValueSql);
    }

    [Fact]
    public void The_public_factory_reads_multiple_foreign_keys_from_one_table()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Authors (Id INTEGER PRIMARY KEY); CREATE TABLE Reviewers (Id INTEGER PRIMARY KEY); CREATE TABLE Reviews (Id INTEGER PRIMARY KEY, AuthorId INTEGER REFERENCES Authors(Id), ReviewerId INTEGER REFERENCES Reviewers(Id));";
            command.ExecuteNonQuery();
        }

        var tables = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables;
        var review = tables.Single(t => t.Name == "Reviews");

        Assert.Equal(2, review.ForeignKeys.Count);
        Assert.Equal(new[] { "Authors", "Reviewers" }, review.ForeignKeys.Select(fk => fk.PrincipalTable.Name).Order(StringComparer.Ordinal));
        Assert.All(review.ForeignKeys, fk => Assert.Single(fk.Columns));
    }

    [Fact]
    public void The_public_factory_parses_defaults_for_sqlite_scalar_types()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Defaults (
                    SmallByte TINYINT DEFAULT 7, SmallInt SMALLINT DEFAULT 8, BigInt BIGINT DEFAULT 9000000000, IntValue INT DEFAULT 42,
                    Single SINGLE DEFAULT 1.5, DecimalValue DECIMAL DEFAULT '123.45',
                    Identifier GUID DEFAULT '8e21b956-8b3b-4ba2-8c7e-176962764317',
                    DateValue DATE DEFAULT '2024-03-05', TimeValue TIMEONLY DEFAULT '06:07:08',
                    DateTimeValue DATETIME DEFAULT '2024-03-05 06:07:08',
                    DateTimeOffsetValue DATETIMEOFFSET DEFAULT '2024-03-05T06:07:08+02:00',
                    NonLiteral DATETIME DEFAULT CURRENT_TIMESTAMP);
                INSERT INTO Defaults VALUES (1, 2, 3, 4, '1.5', '4.5', '8e21b956-8b3b-4ba2-8c7e-176962764317', '2024-03-05', '06:07:08', '2024-03-05 06:07:08', '2024-03-05 06:07:08+02:00', '2024-03-05 06:07:08');
                """;
            command.ExecuteNonQuery();
        }

        var table = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single();

        Assert.IsType<byte>(table.Columns.Single(c => c.Name == "SmallByte").DefaultValue);
        Assert.IsType<short>(table.Columns.Single(c => c.Name == "SmallInt").DefaultValue);
        Assert.IsType<long>(table.Columns.Single(c => c.Name == "BigInt").DefaultValue);
        Assert.IsType<int>(table.Columns.Single(c => c.Name == "IntValue").DefaultValue);
        Assert.IsType<float>(table.Columns.Single(c => c.Name == "Single").DefaultValue);
        Assert.Equal(123.45m, Assert.IsType<decimal>(table.Columns.Single(c => c.Name == "DecimalValue").DefaultValue));
        Assert.IsType<Guid>(table.Columns.Single(c => c.Name == "Identifier").DefaultValue);
        Assert.Equal(new DateOnly(2024, 3, 5), table.Columns.Single(c => c.Name == "DateValue").DefaultValue);
        Assert.IsType<TimeOnly>(table.Columns.Single(c => c.Name == "TimeValue").DefaultValue);
        Assert.IsType<DateTime>(table.Columns.Single(c => c.Name == "DateTimeValue").DefaultValue);
        Assert.IsType<DateTimeOffset>(table.Columns.Single(c => c.Name == "DateTimeOffsetValue").DefaultValue);
        Assert.Null(table.Columns.Single(c => c.Name == "NonLiteral").DefaultValue);
        Assert.Contains("CURRENT_TIMESTAMP", table.Columns.Single(c => c.Name == "NonLiteral").DefaultValueSql);
    }

    [Theory]
    [InlineData("BIT", typeof(bool))]
    [InlineData("TINYINT", typeof(byte))]
    [InlineData("SMALLINT", typeof(short))]
    [InlineData("INTEGER", typeof(int))]
    [InlineData("BIGINT", null)]
    [InlineData("INT8", typeof(sbyte))]
    [InlineData("UINT16", typeof(ushort))]
    [InlineData("UINT", typeof(uint))]
    [InlineData("UINT64", typeof(ulong))]
    [InlineData("SINGLE", typeof(float))]
    [InlineData("REAL", null)]
    [InlineData("DATEONLY", typeof(DateOnly))]
    [InlineData("DATE", typeof(DateTime))]
    [InlineData("DATETIMEOFFSET", typeof(DateTimeOffset))]
    [InlineData("DECIMAL(18, 0)", typeof(decimal))]
    [InlineData("GUID", typeof(Guid))]
    [InlineData("TIMEONLY", typeof(TimeOnly))]
    [InlineData("TIME(7)", typeof(TimeSpan))]
    [InlineData("BLOB", null)]
    [InlineData("GEOMETRY", null)]
    public void The_public_factory_infers_declared_clr_type_without_rows(string storeType, Type? expectedClrType)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"CREATE TABLE Types (Value {storeType});";
            command.ExecuteNonQuery();
        }

        var column = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single().Columns.Single();

        Assert.Equal(expectedClrType, column["ClrType"] as Type);
    }

    [Fact]
    public void The_public_factory_parses_decimal_defaults_invariantly()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("da-DK");
            using var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "CREATE TABLE Defaults (Amount DECIMAL DEFAULT '1.25'); INSERT INTO Defaults VALUES ('3.50');";
                command.ExecuteNonQuery();
            }

            var column = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
                .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single().Columns.Single();

            Assert.Equal(1.25m, Assert.IsType<decimal>(column.DefaultValue));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("INTEGER", "0.1", typeof(double))]
    [InlineData("BIT", "2", typeof(int))]
    [InlineData("TINYINT", "-1", typeof(int))]
    [InlineData("SINGLE", "3.402824E+38", typeof(double))]
    [InlineData("TEXT", "x'00'", typeof(byte[]))]
    [InlineData("DATE", "'A'", typeof(string))]
    [InlineData("TIMEONLY", "'24:00:00'", typeof(TimeSpan))]
    [InlineData("DECIMAL", "'A'", typeof(string))]
    [InlineData("GUID", "'A'", typeof(string))]
    [InlineData("BLOB", "1", null)]
    public void The_public_factory_uses_the_stored_value_when_declared_type_disagrees(string storeType, string value, Type? expectedClrType)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"CREATE TABLE Types (Value {storeType}); INSERT INTO Types VALUES ({value});";
            command.ExecuteNonQuery();
        }

        var column = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single().Columns.Single();

        Assert.Equal(expectedClrType, column["ClrType"] as Type);
    }

    [Fact]
    public void The_public_factory_infers_common_sqlite_clr_types_from_stored_values()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Samples (SmallNumber INTEGER DEFAULT 10, Day VARCHAR(10), LargeNumber INTEGER, Price TEXT DEFAULT '0.00', Identifier TEXT, HappenedAt TEXT, SmallInt SMALLINT); INSERT INTO Samples VALUES (12, '2026-11-21', 3000000000, '123.45', '8e21b956-8b3b-4ba2-8c7e-176962764317', '2026-11-21 13:14:15', 123);";
            command.ExecuteNonQuery();
        }

        var table = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single();

        Assert.Equal(typeof(int), table.Columns.Single(c => c.Name == "SmallNumber")["ClrType"]);
        Assert.IsType<int>(table.Columns.Single(c => c.Name == "SmallNumber").DefaultValue);
        Assert.Equal(typeof(DateOnly), table.Columns.Single(c => c.Name == "Day")["ClrType"]);
        Assert.Equal(typeof(long), table.Columns.Single(c => c.Name == "LargeNumber")["ClrType"]);
        Assert.Equal(typeof(short), table.Columns.Single(c => c.Name == "SmallInt")["ClrType"]);
        Assert.Equal(typeof(decimal), table.Columns.Single(c => c.Name == "Price")["ClrType"]);
        Assert.Equal(0.00m, table.Columns.Single(c => c.Name == "Price").DefaultValue);
        Assert.Equal(typeof(Guid), table.Columns.Single(c => c.Name == "Identifier")["ClrType"]);
        Assert.Equal(typeof(DateTime), table.Columns.Single(c => c.Name == "HappenedAt")["ClrType"]);
    }

    [Fact]
    public void The_public_factory_reads_composite_keys_constraints_indexes_and_foreign_keys()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Principals (A INTEGER NOT NULL, B TEXT NOT NULL, CONSTRAINT PK_Principals PRIMARY KEY (A, B), CONSTRAINT AK_Principals UNIQUE (B, A));
                CREATE TABLE Dependents (X INTEGER, Y TEXT, CONSTRAINT FK_Dependents_Principals FOREIGN KEY (X, Y) REFERENCES Principals ON DELETE SET NULL);
                CREATE TABLE UniqueDependents (X TEXT, Y INTEGER, CONSTRAINT FK_UniqueDependents_Principals FOREIGN KEY (X, Y) REFERENCES Principals (B, A));
                CREATE INDEX IX_Dependents_XY ON Dependents (X DESC, Y);
                """;
            command.ExecuteNonQuery();
        }

        var model = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions());
        var principal = model.Tables.Single(t => t.Name == "Principals");
        var dependent = model.Tables.Single(t => t.Name == "Dependents");
        var foreignKey = Assert.Single(dependent.ForeignKeys);
        var index = Assert.Single(dependent.Indexes);

        Assert.Equal(["A", "B"], principal.PrimaryKey!.Columns.Select(c => c.Name));
        Assert.Equal(["B", "A"], Assert.Single(principal.UniqueConstraints).Columns.Select(c => c.Name));
        Assert.Equal(["X", "Y"], foreignKey.Columns.Select(c => c.Name));
        Assert.Equal(["A", "B"], foreignKey.PrincipalColumns.Select(c => c.Name));
        Assert.Equal(ReferentialAction.SetNull, foreignKey.OnDelete);
        Assert.Equal(["B", "A"], Assert.Single(model.Tables.Single(t => t.Name == "UniqueDependents").ForeignKeys).PrincipalColumns.Select(c => c.Name));
        Assert.Equal(["X", "Y"], index.Columns.Select(c => c.Name));
        Assert.Equal([true, false], index.IsDescending);
    }

    [Fact]
    public void The_public_factory_reads_column_store_types_nullability_and_collation()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Samples (Required INTEGER NOT NULL, Optional VARCHAR(24), Name TEXT COLLATE NOCASE);";
            command.ExecuteNonQuery();
        }

        var table = new AdoNetDatabaseModelFactory(SqliteDialect.Instance, SqliteFactory.Instance)
            .Create(connection, new DatabaseModelFactoryOptions()).Tables.Single();

        Assert.Equal("INTEGER", table.Columns.Single(c => c.Name == "Required").StoreType);
        Assert.False(table.Columns.Single(c => c.Name == "Required").IsNullable);
        Assert.Equal("VARCHAR(24)", table.Columns.Single(c => c.Name == "Optional").StoreType);
        Assert.True(table.Columns.Single(c => c.Name == "Optional").IsNullable);
        Assert.Equal("NOCASE", table.Columns.Single(c => c.Name == "Name").Collation);
    }

    private static Dictionary<string, object?> Row(params (string Name, object? Value)[] values)
        => values.ToDictionary(v => v.Name, v => v.Value);

    private static Dictionary<string, object?> Column(string name, string type, int pk = 0, int hidden = 0, int notNull = 0)
        => Row(("name", name), ("type", type), ("notnull", notNull), ("dflt_value", null), ("pk", pk), ("hidden", hidden));

    private static DatabaseModel Read()
    {
        using var connection = new fakeDbConnection { ConnectionString = "Data Source=fake;EmulatedProduct=Sqlite" };
        connection.Open();
        connection.EnqueueReaderResult(
        [
            Row(("name", "Blogs"), ("type", "table"), ("sql", "CREATE TABLE \"Blogs\" (\"Id\" INTEGER NOT NULL CONSTRAINT \"PK_Blogs\" PRIMARY KEY autoincrement, \"Name\" TEXT, \"Doubled\" INTEGER AS (\"Id\" * 2) STORED)")),
            Row(("name", "Posts"), ("type", "table"), ("sql", "CREATE TABLE \"Posts\" (\"Id\" INTEGER PRIMARY KEY, \"BlogId\" INTEGER REFERENCES \"Blogs\" ON DELETE CASCADE, \"Title\" TEXT, \"Slug\" TEXT UNIQUE, \"Note\" TEXT DEFAULT 'AUTOINCREMENT')")),
            Row(("name", "V"), ("type", "view"), ("sql", "CREATE VIEW \"V\" AS SELECT \"Id\" FROM \"Blogs\""))
        ]);
        connection.EnqueueReaderResult(
        [
            Row(("name", "IX_Posts_Title"), ("sql", "CREATE INDEX \"IX_Posts_Title\" ON \"Posts\" (\"Title\" DESC, \"Slug\") WHERE \"Title\" <> ')' AND \"Slug\" IS NOT NULL"))
        ]);
        connection.EnqueueReaderResult([Column("Id", "INTEGER", pk: 1, notNull: 1), Column("Name", "TEXT"), Column("Doubled", "INTEGER", hidden: 3)]);
        connection.EnqueueReaderResult(new List<Dictionary<string, object?>>());
        connection.EnqueueReaderResult([Column("Id", "INTEGER", pk: 1), Column("BlogId", "INTEGER"), Column("Title", "TEXT"), Column("Slug", "TEXT"), Column("Note", "TEXT")]);
        connection.EnqueueReaderResult(
        [
            Row(("seq", 0), ("name", "sqlite_autoindex_Posts_1"), ("unique", 1), ("origin", "u"), ("partial", 0)),
            Row(("seq", 1), ("name", "IX_Posts_Title"), ("unique", 0), ("origin", "c"), ("partial", 1))
        ]);
        connection.EnqueueReaderResult(
        [
            Row(("seqno", 0), ("cid", 3), ("name", "Slug"), ("desc", 0), ("key", 1)),
            Row(("seqno", 1), ("cid", -1), ("name", null), ("desc", 0), ("key", 0))
        ]);
        connection.EnqueueReaderResult(
        [
            Row(("seqno", 0), ("cid", 2), ("name", "Title"), ("desc", 1), ("key", 1)),
            Row(("seqno", 1), ("cid", 3), ("name", "Slug"), ("desc", 0), ("key", 1)),
            Row(("seqno", 2), ("cid", -1), ("name", null), ("desc", 0), ("key", 0))
        ]);
        connection.EnqueueReaderResult([Column("Id", "INTEGER")]);
        connection.EnqueueReaderResult(new List<Dictionary<string, object?>>());
        connection.EnqueueReaderResult(
        [
            Row(("id", 0), ("seq", 0), ("table", "Blogs"), ("from", "BlogId"), ("to", null), ("on_update", "NO ACTION"), ("on_delete", "CASCADE"))
        ]);

        return SqliteSchemaReader.Instance.Read(connection, new DatabaseModelFactoryOptions(), SqliteDialect.Instance.Sql);
    }

    [Fact]
    public void Only_an_autoincrement_key_is_generated_on_add()
    {
        var model = Read();

        Assert.Equal(ValueGenerated.OnAdd, model.Tables.Single(t => t.Name == "Blogs").Columns.Single(c => c.Name == "Id").ValueGenerated);
        Assert.Null(model.Tables.Single(t => t.Name == "Posts").Columns.Single(c => c.Name == "Id").ValueGenerated);
    }

    [Fact]
    public void A_generated_column_is_computed_and_stored_when_hidden_says_so()
    {
        var doubled = Read().Tables.Single(t => t.Name == "Blogs").Columns.Single(c => c.Name == "Doubled");

        Assert.Equal("\"Id\" * 2", doubled.ComputedColumnSql);
        Assert.True(doubled.IsStored);
    }

    [Fact]
    public void A_unique_column_is_a_unique_constraint_not_an_index()
    {
        var posts = Read().Tables.Single(t => t.Name == "Posts");

        Assert.Equal(["Slug"], Assert.Single(posts.UniqueConstraints).Columns.Select(c => c.Name));
        Assert.Equal(["Id"], posts.PrimaryKey!.Columns.Select(c => c.Name));
    }

    [Fact]
    public void An_index_keeps_its_order_and_only_its_where_clause_as_filter()
    {
        var index = Assert.Single(Read().Tables.Single(t => t.Name == "Posts").Indexes);

        Assert.Equal(["Title", "Slug"], index.Columns.Select(c => c.Name));
        Assert.Equal([true, false], index.IsDescending);
        Assert.Equal("\"Title\" <> ')' AND \"Slug\" IS NOT NULL", index.Filter);
    }

    [Fact]
    public void A_foreign_key_naming_no_column_references_the_principals_key()
    {
        var key = Assert.Single(Read().Tables.Single(t => t.Name == "Posts").ForeignKeys);

        Assert.Equal("Blogs", key.PrincipalTable.Name);
        Assert.Equal(["Id"], key.PrincipalColumns.Select(c => c.Name));
        Assert.Equal(["BlogId"], key.Columns.Select(c => c.Name));
        Assert.Equal(ReferentialAction.Cascade, key.OnDelete);
    }

    [Fact]
    public void A_view_has_its_columns()
    {
        var view = Read().Tables.Single(t => t.Name == "V");

        Assert.IsType<DatabaseView>(view);
        Assert.Equal(["Id"], view.Columns.Select(c => c.Name));
    }

    [Theory]
    [InlineData("CREATE INDEX \"i\" ON \"t\" (\"a\")", null)]
    [InlineData("CREATE UNIQUE INDEX \"i(\" ON \"t)\" (\"a)\", [b(]) WHERE a > 1", "a > 1")]
    [InlineData("create index i on t (lower(a), 'x)') where (b = ')') ", "(b = ')')")]
    public void A_partial_index_filter_is_the_text_after_where(string sql, string? filter)
        => Assert.Equal(filter, SqliteSchemaReader.IndexFilter(sql));
}
