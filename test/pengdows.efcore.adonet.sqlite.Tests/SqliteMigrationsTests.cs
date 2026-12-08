using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>
///     SQLite's ALTER TABLE renames and adds columns, nothing more. A constraint added to a table created in the same
///     migration goes into its CREATE TABLE (SQLite checks a foreign key's table when it's used, not when it's declared);
///     any other change of constraints or columns rebuilds the table from the migration's target model, keeping its rows.
///     Behaviour reference (not copied):
///     https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Migrations/SqliteMigrationsSqlGenerator.cs
/// </summary>
public class SqliteMigrationsTests
{
    // A table name with every character SQLite's delimiters and literals treat specially.
    private const string Table = "we\"ird'Shelf]";
    private const string Temporary = "\"ef_temp_we\"\"ird'Shelf]\"";
    private const string Delimited = "\"we\"\"ird'Shelf]\"";

    private static (IMigrationsSqlGenerator Generator, IModel Model) Generator(bool renamedShelf = false)
    {
        DbContext context = renamedShelf
            ? new RenamedShelfContext(new DbContextOptionsBuilder<RenamedShelfContext>().UseAdoNetSqlite("Data Source=:memory:").Options)
            : new ShelfContext(new DbContextOptionsBuilder<ShelfContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        return (context.GetService<IMigrationsSqlGenerator>(), context.GetService<IDesignTimeModel>().Model);
    }

    private static string Sql(IReadOnlyList<MigrationOperation> operations, bool withModel = true, bool renamedShelf = false)
    {
        var (generator, model) = Generator(renamedShelf);
        return string.Join("", generator.Generate(operations, withModel ? model : null).Select(c => c.CommandText)).ReplaceLineEndings("\n");
    }

    // A generated key of one column is written inline as PRIMARY KEY AUTOINCREMENT, which SQLite allows only there: without it
    // the key is a plain rowid, and the next insert reuses the highest key after a delete (EF Core's fix-up then gives the
    // new row the deleted one's navigations).
    [Fact]
    public void A_generated_single_column_key_is_an_autoincrement_primary_key()
    {
        var sql = Sql(
        [
            new CreateTableOperation
            {
                Name = "Counters",
                Columns =
                {
                    new AddColumnOperation
                    {
                        Name = "Id", Table = "Counters", ClrType = typeof(int), ColumnType = "INTEGER",
                        [AdoNetAnnotationNames.Identity] = true
                    },
                    new AddColumnOperation { Name = "Label", Table = "Counters", ClrType = typeof(string), IsNullable = true }
                },
                PrimaryKey = new AddPrimaryKeyOperation { Name = "PK_Counters", Table = "Counters", Columns = ["Id"] }
            }
        ], withModel: false);

        Assert.Contains("\"Id\" INTEGER CONSTRAINT \"PK_Counters\" PRIMARY KEY AUTOINCREMENT NOT NULL", sql);
        Assert.Equal(1, sql.Split("PRIMARY KEY").Length - 1);
    }

    [Fact]
    public void A_foreign_key_closing_a_cycle_goes_into_the_create_table_of_the_same_migration()
    {
        var sql = Sql(
        [
            new CreateTableOperation
            {
                Name = "Households",
                Columns = { new AddColumnOperation { Name = "Id", Table = "Households", ClrType = typeof(int) }, new AddColumnOperation { Name = "HeadId", Table = "Households", ClrType = typeof(int), IsNullable = true } }
            },
            new CreateTableOperation
            {
                Name = "People",
                Columns = { new AddColumnOperation { Name = "Id", Table = "People", ClrType = typeof(int) } }
            },
            new AddForeignKeyOperation
            {
                Name = "FK_Households_People", Table = "Households", Columns = ["HeadId"], PrincipalTable = "People", PrincipalColumns = ["Id"]
            }
        ], withModel: false);

        Assert.DoesNotContain("ALTER TABLE", sql);
        Assert.Contains("CONSTRAINT \"FK_Households_People\" FOREIGN KEY (\"HeadId\") REFERENCES \"People\" (\"Id\")", sql);
        Assert.True(sql.IndexOf("FK_Households_People", StringComparison.Ordinal) < sql.IndexOf("CREATE TABLE \"People\"", StringComparison.Ordinal));
    }

    [Fact]
    public void A_foreign_key_added_to_an_existing_table_rebuilds_it_and_keeps_its_rows_and_indexes()
    {
        var sql = Sql(
        [
            new AddForeignKeyOperation
            {
                Name = "FK_Shelf_Owner", Table = Table, Columns = ["OwnerId"], PrincipalTable = "Owners", PrincipalColumns = ["Id"]
            }
        ]);

        Assert.DoesNotContain("ADD CONSTRAINT", sql);
        Assert.Equal(
        [
            "PRAGMA foreign_keys = OFF;",
            $"CREATE TABLE {Temporary} (",
            $"INSERT INTO {Temporary} (\"Id\", \"Label\", \"OwnerId\") SELECT \"Id\", \"Label\", \"OwnerId\" FROM {Delimited};",
            $"DROP TABLE {Delimited};",
            $"ALTER TABLE {Temporary} RENAME TO {Delimited};",
            "PRAGMA foreign_keys = ON;",
            $"CREATE INDEX \"IX_Shelf_Label\" ON {Delimited} (\"Label\");",
            $"CREATE INDEX \"IX_we\"\"ird'Shelf]_OwnerId\" ON {Delimited} (\"OwnerId\");"
        ], Landmarks(sql));
        Assert.Contains("CONSTRAINT \"FK_Shelf_Owner\" FOREIGN KEY (\"OwnerId\") REFERENCES \"Owners\" (\"Id\")", sql);
    }

    [Fact]
    public void A_rebuild_copies_renamed_columns_from_their_old_names_and_leaves_added_ones_to_their_defaults()
    {
        var sql = Sql(
        [
            new RenameColumnOperation { Table = Table, Name = "Name", NewName = "Label" },
            new AddColumnOperation { Table = Table, Name = "OwnerId", ClrType = typeof(int), IsNullable = true },
            new DropColumnOperation { Table = Table, Name = "Obsolete" },
            new AlterColumnOperation { Table = Table, Name = "Label", ClrType = typeof(string), IsNullable = false, DefaultValue = "none" }
        ]);
        Assert.Single(Landmarks(sql), l => l.StartsWith("CREATE TABLE", StringComparison.Ordinal));
        Assert.Contains($"INSERT INTO {Temporary} (\"Id\", \"Label\", \"OwnerId\") SELECT \"Id\", \"Name\", NULL FROM {Delimited};", sql);
        Assert.DoesNotContain("RENAME COLUMN", sql);
        Assert.DoesNotContain("DROP COLUMN", sql);
    }

    [Fact]
    public void A_rebuild_waits_for_the_last_table_change_and_keeps_interleaved_other_table_operations_in_order()
    {
        var sql = Sql(
        [
            new AddForeignKeyOperation
            {
                Name = "FK_Shelf_Owner", Table = Table, Columns = ["OwnerId"], PrincipalTable = "Owners", PrincipalColumns = ["Id"]
            },
            new CreateIndexOperation { Name = "IX_Other_Label", Table = "Other", Columns = ["Label"] },
            new RenameColumnOperation { Table = Table, Name = "Name", NewName = "Label" }
        ]);

        var landmarks = Landmarks(sql);
        var otherIndex = landmarks.FindIndex(line => line.StartsWith("CREATE INDEX \"IX_Other_Label\"", StringComparison.Ordinal));
        var rebuildInsert = landmarks.FindIndex(line => line.StartsWith("INSERT INTO", StringComparison.Ordinal));

        Assert.True(otherIndex >= 0);
        Assert.True(rebuildInsert > otherIndex);
        Assert.Equal(1, landmarks.Count(line => line.StartsWith("CREATE TABLE \"ef_temp_", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_rebuild_folds_a_column_added_after_a_deferred_table_rename()
    {
        var sql = Sql(
        [
            new DropColumnOperation { Table = Table, Name = "Obsolete" },
            new RenameTableOperation { Name = Table, NewName = "RenamedShelf" },
            new AddColumnOperation { Table = Table, Name = "OwnerId", ClrType = typeof(int), IsNullable = true }
        ], renamedShelf: true);

        Assert.Contains("CREATE TABLE \"ef_temp_RenamedShelf\"", sql);
        Assert.Contains("INSERT INTO \"ef_temp_RenamedShelf\"", sql);
        Assert.DoesNotContain("ALTER TABLE " + Delimited + " RENAME TO", sql);
    }

    [Fact]
    public void A_unique_index_created_after_a_deferred_table_rebuild_is_created_last()
    {
        var sql = Sql(
        [
            new DropColumnOperation { Table = Table, Name = "Obsolete" },
            new CreateIndexOperation { Name = "IX_Shelf_Label", Table = Table, Columns = ["Label"], IsUnique = true }
        ]);

        var finalRename = sql.IndexOf("ALTER TABLE " + Temporary + " RENAME", StringComparison.Ordinal);
        var uniqueIndex = sql.IndexOf("CREATE INDEX \"IX_Shelf_Label\"", StringComparison.Ordinal);
        Assert.True(uniqueIndex > finalRename && finalRename >= 0, sql);
        Assert.Contains("CREATE INDEX \"IX_Shelf_Label\"", sql);
    }

    [Fact]
    public void A_column_rename_after_a_drop_is_used_by_the_rebuild_copy()
    {
        var sql = Sql(
        [
            new DropColumnOperation { Table = Table, Name = "Obsolete" },
            new RenameColumnOperation { Table = Table, Name = "Name", NewName = "Label" }
        ]);

        Assert.Contains("INSERT INTO " + Temporary + " (\"Id\", \"Label\", \"OwnerId\") SELECT \"Id\", \"Name\", \"OwnerId\"", sql);
        Assert.DoesNotContain("RENAME COLUMN", sql);
    }

    [Fact]
    public void An_interleaved_table_rebuild_executes_and_preserves_rows_and_final_indexes()
    {
        var (generator, model) = Generator();
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Execute("CREATE TABLE \"Owners\" (\"Id\" INTEGER NOT NULL PRIMARY KEY);");
        Execute("CREATE TABLE \"Other\" (\"Label\" TEXT NOT NULL);");
        Execute($"CREATE TABLE {Delimited} (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"Name\" TEXT NULL, \"Obsolete\" TEXT NULL);");
        Execute($"INSERT INTO {Delimited} (\"Id\", \"Name\", \"Obsolete\") VALUES (4, 'kept', 'removed');");

        var commands = generator.Generate(
        [
            new AddForeignKeyOperation
            {
                Name = "FK_Shelf_Owner", Table = Table, Columns = ["OwnerId"], PrincipalTable = "Owners", PrincipalColumns = ["Id"]
            },
            new CreateIndexOperation { Name = "IX_Other_Label", Table = "Other", Columns = ["Label"] },
            new RenameColumnOperation { Table = Table, Name = "Name", NewName = "Label" },
            new AddColumnOperation { Table = Table, Name = "OwnerId", ClrType = typeof(int), IsNullable = true },
            new DropColumnOperation { Table = Table, Name = "Obsolete" },
            new AlterColumnOperation { Table = Table, Name = "Label", ClrType = typeof(string), IsNullable = false, DefaultValue = "none" }
        ], model);

        foreach (var migrationCommand in commands)
        {
            Execute(migrationCommand.CommandText);
        }

        using var verify = connection.CreateCommand();
        verify.CommandText = $"SELECT \"Id\" || ':' || \"Label\" || ':' || COALESCE(\"OwnerId\", -1) FROM {Delimited};";
        Assert.Equal("4:kept:-1", verify.ExecuteScalar());
        verify.CommandText = $"""SELECT COUNT(*) FROM pragma_index_list('{Table.Replace("'", "''", StringComparison.Ordinal)}') WHERE name IN ('IX_Shelf_Label', 'IX_we"ird''Shelf]_OwnerId');""";
        Assert.Equal(2L, (long)verify.ExecuteScalar()!);

        void Execute(string sql)
        {
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
    }

    [Fact]
    public void A_table_rebuild_recomputes_stored_generated_columns_instead_of_copying_them()
    {
        var options = new DbContextOptionsBuilder<ComputedShelfContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        using var context = new ComputedShelfContext(options);
        var generator = context.GetService<IMigrationsSqlGenerator>();
        var model = context.GetService<IDesignTimeModel>().Model;
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var setup = connection.CreateCommand())
        {
            setup.CommandText = "CREATE TABLE \"ComputedShelves\" (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"Label\" TEXT NULL, \"DoubleId\" INTEGER GENERATED ALWAYS AS (\"Id\" * 2) STORED); INSERT INTO \"ComputedShelves\" (\"Id\", \"Label\") VALUES (9, 'kept');";
            setup.ExecuteNonQuery();
        }

        var commands = generator.Generate(
        [
            new AlterColumnOperation
            {
                Table = "ComputedShelves", Name = "Label", ClrType = typeof(string), IsNullable = false,
                OldColumn = new AddColumnOperation { Table = "ComputedShelves", Name = "Label", ClrType = typeof(string), IsNullable = true }
            }
        ], model);
        foreach (var migrationCommand in commands)
        {
            using var command = connection.CreateCommand();
            command.CommandText = migrationCommand.CommandText;
            command.ExecuteNonQuery();
        }

        using var verify = connection.CreateCommand();
        verify.CommandText = "SELECT \"Label\" || ':' || \"DoubleId\" FROM \"ComputedShelves\";";
        Assert.Equal("kept:18", verify.ExecuteScalar());
    }

    public static TheoryData<MigrationOperation> ChangesNeedingARebuild
        => new()
        {
            new DropForeignKeyOperation { Table = Table, Name = "FK_Shelf_Owner" },
            new AddCheckConstraintOperation { Table = Table, Name = "CK_Shelf_Label", Sql = "1 = 1" },
            new AddPrimaryKeyOperation { Table = Table, Name = "PK_Shelf", Columns = ["Id"] },
            new AddUniqueConstraintOperation { Table = Table, Name = "AK_Shelf_Label", Columns = ["Label"] },
            new AlterColumnOperation
            {
                Table = Table, Name = "Label", ClrType = typeof(string), IsNullable = true,
                OldColumn = new AddColumnOperation { Table = Table, Name = "Label", ClrType = typeof(string) }
            },
            new AlterColumnOperation
            {
                Table = Table, Name = "Label", ClrType = typeof(string), ComputedColumnSql = "42",
                OldColumn = new AddColumnOperation { Table = Table, Name = "Label", ClrType = typeof(string) }
            },
            new DropColumnOperation { Table = Table, Name = "Label" },
            new DropPrimaryKeyOperation { Table = Table, Name = "PK_Shelf" },
            new DropUniqueConstraintOperation { Table = Table, Name = "AK_Shelf_Label" }
        };

    [Theory]
    [MemberData(nameof(ChangesNeedingARebuild))]
    public void A_rebuild_without_the_target_model_is_refused_by_name(MigrationOperation operation)
    {
        var refused = Assert.Throws<NotSupportedException>(() => Sql([operation], withModel: false));

        Assert.Contains(operation.GetType().Name, refused.Message);
        Assert.Contains("https://go.microsoft.com/fwlink/?LinkId=723262", refused.Message);
    }

    [Fact]
    public void A_rebuild_defers_a_subsequent_index_until_after_the_table_is_renamed()
    {
        var sql = Sql(
        [
            new DropColumnOperation { Table = Table, Name = "Obsolete" },
            new CreateIndexOperation { Name = "IX_Shelf_Label", Table = Table, Columns = ["Label"] }
        ]);
        var landmarks = Landmarks(sql);
        Assert.True(landmarks.FindIndex(line => line.StartsWith("ALTER TABLE", StringComparison.Ordinal))
            < landmarks.FindIndex(line => line.StartsWith("CREATE INDEX", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_rebuild_preserves_target_model_column_order()
    {
        var options = new DbContextOptionsBuilder<OrdinalContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        using var context = new OrdinalContext(options);
        var generator = context.GetService<IMigrationsSqlGenerator>();
        var model = context.GetService<IDesignTimeModel>().Model;
        var sql = string.Join("", generator.Generate([new DropColumnOperation { Table = "Ordinal", Name = "Removed" }], model).Select(command => command.CommandText));

        var create = sql[sql.IndexOf("CREATE TABLE \"ef_temp_Ordinal\"", StringComparison.Ordinal)..sql.IndexOf("INSERT INTO", StringComparison.Ordinal)];
        Assert.True(create.IndexOf("\"B\"", StringComparison.Ordinal) < create.IndexOf("\"A\"", StringComparison.Ordinal));
        var insert = sql[sql.IndexOf("INSERT INTO", StringComparison.Ordinal)..sql.IndexOf("DROP TABLE", StringComparison.Ordinal)];
        Assert.Contains("(\"B\", \"A\", \"Id\") SELECT \"B\", \"A\", \"Id\"", insert);
    }

    [Fact]
    public void A_rebuild_folds_added_required_columns_and_uses_their_default_for_existing_rows()
    {
        var options = new DbContextOptionsBuilder<RequiredColumnContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        using var context = new RequiredColumnContext(options);
        var generator = context.GetService<IMigrationsSqlGenerator>();
        var model = context.GetService<IDesignTimeModel>().Model;
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var setup = connection.CreateCommand())
        {
            setup.CommandText = "CREATE TABLE \"RequiredRows\" (\"Id\" INTEGER NOT NULL PRIMARY KEY, \"Label\" TEXT NULL); INSERT INTO \"RequiredRows\" VALUES (1, 'kept');";
            setup.ExecuteNonQuery();
        }

        var commands = generator.Generate(
        [
            new DropColumnOperation { Table = "RequiredRows", Name = "Legacy" },
            new AddColumnOperation { Table = "RequiredRows", Name = "Required", ClrType = typeof(string), IsNullable = false, DefaultValue = "new" }
        ], model);
        foreach (var migrationCommand in commands)
        {
            using var command = connection.CreateCommand();
            command.CommandText = migrationCommand.CommandText;
            command.ExecuteNonQuery();
        }

        using var verify = connection.CreateCommand();
        verify.CommandText = "SELECT \"Label\" || ':' || \"Required\" FROM \"RequiredRows\";";
        Assert.Equal("kept:new", verify.ExecuteScalar());
    }

    [Fact]
    public void A_generated_key_converted_to_a_string_does_not_use_autoincrement()
    {
        var sql = Sql(
        [
            new CreateTableOperation
            {
                Name = "Converted",
                Columns = { new AddColumnOperation { Name = "Id", Table = "Converted", ClrType = typeof(string), ColumnType = "TEXT", [AdoNetAnnotationNames.Identity] = true } },
                PrimaryKey = new AddPrimaryKeyOperation { Name = "PK_Converted", Table = "Converted", Columns = ["Id"] }
            }
        ], withModel: false);

        Assert.DoesNotContain("AUTOINCREMENT", sql);
        Assert.Contains("PRIMARY KEY", sql);
    }

    [Fact]
    public void A_composite_generated_key_does_not_use_autoincrement()
    {
        var sql = Sql(
        [
            new CreateTableOperation
            {
                Name = "Composite",
                Columns =
                {
                    new AddColumnOperation { Name = "Left", Table = "Composite", ClrType = typeof(int), ColumnType = "INTEGER", [AdoNetAnnotationNames.Identity] = true },
                    new AddColumnOperation { Name = "Right", Table = "Composite", ClrType = typeof(int), ColumnType = "INTEGER", [AdoNetAnnotationNames.Identity] = true }
                },
                PrimaryKey = new AddPrimaryKeyOperation { Name = "PK_Composite", Table = "Composite", Columns = ["Left", "Right"] }
            }
        ], withModel: false);

        Assert.DoesNotContain("AUTOINCREMENT", sql);
        Assert.Contains("PRIMARY KEY (" + "\"Left\", \"Right\")", sql);
    }

    [Fact]
    public void A_non_integer_default_generated_key_does_not_use_autoincrement()
    {
        var sql = Sql(
        [
            new CreateTableOperation
            {
                Name = "Generated",
                Columns = { new AddColumnOperation { Name = "Id", Table = "Generated", ClrType = typeof(long), ColumnType = "BIGINT", [AdoNetAnnotationNames.Identity] = true } },
                PrimaryKey = new AddPrimaryKeyOperation { Name = "PK_Generated", Table = "Generated", Columns = ["Id"] }
            }
        ], withModel: false);

        Assert.DoesNotContain("AUTOINCREMENT", sql);
    }

    [Fact]
    public void A_generated_integer_key_added_to_a_model_gets_the_sqlite_autoincrement_annotation()
    {
        using var context = new ShelfContext(new DbContextOptionsBuilder<ShelfContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var model = context.GetService<IDesignTimeModel>().Model;
        var relational = model.GetRelationalModel();
        var column = relational.Tables.Single(table => table.Name == Table).Columns.Single(c => c.Name == "Id");
        var annotations = context.GetService<IRelationalAnnotationProvider>().For(column, designTime: true).ToArray();

        Assert.Contains(annotations, annotation => annotation.Name == AdoNetAnnotationNames.Identity && Equals(annotation.Value, true));
    }

    [Fact]
    public void Default_integer_properties_do_not_get_the_autoincrement_annotation()
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseAdoNetSqlite("Data Source=:memory:").Options);
        var builder = new ModelBuilder();
        builder.Entity<DefaultKey>().HasKey(entity => entity.Id);
        var model = context.GetService<IModelRuntimeInitializer>().Initialize(builder.FinalizeModel(), designTime: true);
        var column = model.GetRelationalModel().Tables.Single().Columns.Single(c => c.Name == "Id");
        var annotations = context.GetService<IRelationalAnnotationProvider>().For(column, designTime: true);

        Assert.DoesNotContain(annotations, annotation => annotation.Name == AdoNetAnnotationNames.Identity);
    }

    [Theory]
    [InlineData(typeof(int), ValueGenerated.OnAddOrUpdate)]
    [InlineData(typeof(int), ValueGenerated.OnUpdate)]
    [InlineData(typeof(int), ValueGenerated.Never)]
    public void Non_identity_generation_strategies_do_not_get_the_identity_annotation(Type clrType, ValueGenerated generated)
    {
        using var context = new DbContext(new DbContextOptionsBuilder().UseAdoNetSqlite("Data Source=:memory:").Options);
        var builder = new ModelBuilder();
        var entity = builder.Entity<DefaultKey>();
        entity.HasKey(nameof(DefaultKey.Id));
        var property = entity.Property(nameof(DefaultKey.Id));
        property.Metadata.ValueGenerated = generated;
        property.Metadata.SetColumnType(clrType == typeof(string) ? "TEXT" : "INTEGER");
        var model = context.GetService<IModelRuntimeInitializer>().Initialize(builder.FinalizeModel(), designTime: true);
        var column = model.GetRelationalModel().Tables.Single().Columns.Single(c => c.Name == nameof(DefaultKey.Id));
        var annotations = context.GetService<IRelationalAnnotationProvider>().For(column, designTime: true);

        Assert.DoesNotContain(annotations, annotation => annotation.Name == AdoNetAnnotationNames.Identity);
    }

    [Fact]
    public void The_model_differ_carries_autoincrement_on_a_new_integer_key()
    {
        using var context = new ShelfContext(new DbContextOptionsBuilder<ShelfContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var target = context.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        var operations = context.GetService<IMigrationsModelDiffer>().GetDifferences(null, target);
        var create = Assert.Single(operations.OfType<CreateTableOperation>(), operation => operation.Name == Table);

        Assert.Contains(create.Columns, column => column.Name == "Id" && column.ColumnType == "INTEGER");
    }

    [Fact]
    public void A_converted_integer_key_keeps_the_same_autoincrement_operation_across_model_diffs()
    {
        var options = new DbContextOptionsBuilder<ConvertedKeyContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        using var context = new ConvertedKeyContext(options);
        var model = context.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        var differ = context.GetService<IMigrationsModelDiffer>();

        Assert.Empty(differ.GetDifferences(model, model));
    }

    [Fact]
    public void Adding_autoincrement_to_a_converted_integer_key_emits_an_alter_column()
    {
        var sourceOptions = new DbContextOptionsBuilder<ConvertedKeyContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        var targetOptions = new DbContextOptionsBuilder<ConvertedAutoincrementKeyContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        using var source = new ConvertedKeyContext(sourceOptions);
        using var target = new ConvertedAutoincrementKeyContext(targetOptions);
        var differ = source.GetService<IMigrationsModelDiffer>();
        var operations = differ.GetDifferences(
            source.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            target.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        var alter = Assert.Single(operations.OfType<AlterColumnOperation>());
        Assert.Equal("Id", alter.Name);
    }

    [Fact]
    public void Adding_autoincrement_strategy_emits_one_alter_column()
    {
        using var source = new StrategyKeyWithoutAutoincrementContext(new DbContextOptionsBuilder<StrategyKeyWithoutAutoincrementContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        using var target = new StrategyKeyWithAutoincrementContext(new DbContextOptionsBuilder<StrategyKeyWithAutoincrementContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var operations = source.GetService<IMigrationsModelDiffer>().GetDifferences(
            source.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            target.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        var alter = Assert.Single(operations.OfType<AlterColumnOperation>());
        Assert.Equal("Id", alter.Name);
    }

    [Fact]
    public void Removing_autoincrement_strategy_emits_one_alter_column()
    {
        using var source = new StrategyKeyWithAutoincrementContext(new DbContextOptionsBuilder<StrategyKeyWithAutoincrementContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        using var target = new StrategyKeyWithoutAutoincrementContext(new DbContextOptionsBuilder<StrategyKeyWithoutAutoincrementContext>().UseAdoNetSqlite("Data Source=:memory:").Options);
        var operations = source.GetService<IMigrationsModelDiffer>().GetDifferences(
            source.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            target.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        var alter = Assert.Single(operations.OfType<AlterColumnOperation>());
        Assert.Equal("Id", alter.Name);
    }

    [Fact]
    public void Replacing_a_plain_integer_key_with_an_equivalent_converted_autoincrement_key_is_a_noop()
    {
        var sourceOptions = new DbContextOptionsBuilder<PlainIntegerKeyContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        var targetOptions = new DbContextOptionsBuilder<ConvertedAutoincrementKeyContext>().UseAdoNetSqlite("Data Source=:memory:").Options;
        using var source = new PlainIntegerKeyContext(sourceOptions);
        using var target = new ConvertedAutoincrementKeyContext(targetOptions);
        var operations = source.GetService<IMigrationsModelDiffer>().GetDifferences(
            source.GetService<IDesignTimeModel>().Model.GetRelationalModel(),
            target.GetService<IDesignTimeModel>().Model.GetRelationalModel());

        Assert.Empty(operations);
    }

    [Fact]
    public void A_datetime_default_value_uses_the_sqlite_literal_format()
    {
        var sql = Sql(
        [new CreateTableOperation
        {
            Name = "Moments",
            Columns = { new AddColumnOperation { Name = "At", Table = "Moments", ClrType = typeof(DateTime), ColumnType = "TEXT", DefaultValue = new DateTime(2024, 3, 5, 6, 7, 8, DateTimeKind.Utc) } }
        }], withModel: false);

        Assert.Contains("DEFAULT '2024-03-05 06:07:08'", sql);
    }

    [Fact]
    public void Ensure_schema_is_ignored_when_schemas_are_unsupported()
        => Assert.Empty(Sql([new EnsureSchemaOperation { Name = "app" }], withModel: false));

    [Fact]
    public void Add_check_constraint_without_model_requires_a_rebuild()
        => Assert.Contains("AddCheckConstraintOperation", Assert.Throws<NotSupportedException>(() => Sql(
            [new AddCheckConstraintOperation { Table = Table, Name = "CK_Shelf", Sql = "1 = 1" }], withModel: false)).Message);

    [Fact]
    public void Add_primary_key_without_model_requires_a_rebuild()
        => Assert.Contains("AddPrimaryKeyOperation", Assert.Throws<NotSupportedException>(() => Sql(
            [new AddPrimaryKeyOperation { Table = Table, Name = "PK_Shelf", Columns = ["Id"] }], withModel: false)).Message);

    [Fact]
    public void Add_unique_constraint_without_model_requires_a_rebuild()
        => Assert.Contains("AddUniqueConstraintOperation", Assert.Throws<NotSupportedException>(() => Sql(
            [new AddUniqueConstraintOperation { Table = Table, Name = "AK_Shelf", Columns = ["Label"] }], withModel: false)).Message);

    [Fact]
    public void Drop_foreign_key_without_model_requires_a_rebuild()
        => Assert.Contains("DropForeignKeyOperation", Assert.Throws<NotSupportedException>(() => Sql(
            [new DropForeignKeyOperation { Table = Table, Name = "FK_Shelf_Owner" }], withModel: false)).Message);

    [Fact]
    public void Drop_primary_key_without_model_requires_a_rebuild()
        => Assert.Contains("DropPrimaryKeyOperation", Assert.Throws<NotSupportedException>(() => Sql(
            [new DropPrimaryKeyOperation { Table = Table, Name = "PK_Shelf" }], withModel: false)).Message);

    [Fact]
    public void Drop_unique_constraint_without_model_requires_a_rebuild()
        => Assert.Contains("DropUniqueConstraintOperation", Assert.Throws<NotSupportedException>(() => Sql(
            [new DropUniqueConstraintOperation { Table = Table, Name = "AK_Shelf" }], withModel: false)).Message);

    [Fact]
    public void Drop_schema_is_ignored_when_schemas_are_unsupported()
        => Assert.Empty(Sql([new DropSchemaOperation { Name = "app" }], withModel: false));

    [Fact]
    public void Alter_table_comment_is_ignored_without_a_model()
        => Assert.Empty(Sql([new AlterTableOperation { Name = Table, Comment = "ignored" }], withModel: false));

    [Fact]
    public void Add_column_comment_is_ignored_without_a_model()
    {
        var sql = Sql([new AddColumnOperation
        {
            Table = "Comments", Name = "Text", ClrType = typeof(string), IsNullable = true, Comment = "ignored"
        }], withModel: false);

        Assert.Equal("ALTER TABLE \"Comments\" ADD \"Text\" TEXT;\n", sql);
    }

    [Fact]
    public void Restart_sequence_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Sql([new RestartSequenceOperation { Name = "Rows" }], withModel: false));

    [Fact]
    public void Create_sequence_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Sql([new CreateSequenceOperation { Name = "Rows" }], withModel: false));

    [Fact]
    public void Alter_sequence_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Sql([new AlterSequenceOperation { Name = "Rows" }], withModel: false));

    [Fact]
    public void Drop_sequence_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Sql([new DropSequenceOperation { Name = "Rows" }], withModel: false));

    [Fact]
    public void Rename_index_is_not_supported()
        => Assert.Throws<NotSupportedException>(() => Sql(
            [new RenameIndexOperation { Table = Table, Name = "IX_Old", NewName = "IX_New" }], withModel: false));

    // The statements that show a rebuild's order, each from the start of its line.
    private static List<string> Landmarks(string sql)
        => sql.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.StartsWith("PRAGMA", StringComparison.Ordinal) || l.StartsWith("CREATE TABLE", StringComparison.Ordinal)
                || l.StartsWith("INSERT", StringComparison.Ordinal) || l.StartsWith("DROP", StringComparison.Ordinal)
                || l.StartsWith("ALTER", StringComparison.Ordinal) || l.StartsWith("CREATE INDEX", StringComparison.Ordinal))
            .Select(l => l.StartsWith("CREATE TABLE", StringComparison.Ordinal) ? l[..(l.IndexOf('(') + 1)] : l)
            .ToList();

    private sealed class RequiredColumnContext(DbContextOptions<RequiredColumnContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<RequiredColumnRow>(entity =>
            {
                entity.ToTable("RequiredRows");
                entity.Property(row => row.Required).IsRequired().HasDefaultValue("new");
            });
    }

    private sealed class RequiredColumnRow
    {
        public int Id { get; set; }
        public string? Label { get; set; }
        public string Required { get; set; } = "new";
    }

    private sealed class OrdinalContext(DbContextOptions<OrdinalContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<OrdinalRow>(entity =>
            {
                entity.ToTable("Ordinal");
                entity.HasKey(row => row.Id);
                entity.Property(row => row.B).HasColumnOrder(1);
                entity.Property(row => row.A).HasColumnOrder(2);
            });
    }

    private sealed class OrdinalRow
    {
        public int Id { get; set; }
        public string? B { get; set; }
        public string? A { get; set; }
    }

    private sealed class Owner
    {
        public int Id { get; set; }
    }

    private sealed class DefaultKey
    {
        public int Id { get; set; }
    }

    private sealed class ConvertedKeyContext(DbContextOptions<ConvertedKeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ConvertedKey>(entity =>
            {
                entity.ToTable("ProductWithConverter");
                entity.Property(row => row.Id).HasConversion<ConvertedIdConverter>();
            });
        }
    }

    private sealed class ConvertedAutoincrementKeyContext(DbContextOptions<ConvertedAutoincrementKeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ConvertedKey>(entity =>
            {
                entity.ToTable("ProductWithConverter");
                entity.Property(row => row.Id).HasConversion<ConvertedIdConverter>().UseAutoincrement();
            });
        }
    }

    private abstract class StrategyKeyContextBase(DbContextOptions options) : DbContext(options)
    {
        protected bool ConfigureAutoincrement { get; init; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<PlainIntegerKey>();
            entity.ToTable("StrategyKeys");
            entity.HasKey(row => row.Id);
            if (ConfigureAutoincrement)
            {
                entity.Property(row => row.Id).UseAutoincrement();
            }
            else
            {
                entity.Property(row => row.Id).ValueGeneratedNever();
            }
        }
    }

    private sealed class StrategyKeyWithoutAutoincrementContext(DbContextOptions<StrategyKeyWithoutAutoincrementContext> options)
        : StrategyKeyContextBase(options);

    private sealed class StrategyKeyWithAutoincrementContext(DbContextOptions<StrategyKeyWithAutoincrementContext> options)
        : StrategyKeyContextBase(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<PlainIntegerKey>();
            entity.ToTable("StrategyKeys");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).UseAutoincrement();
        }
    }

    private sealed class PlainIntegerKeyContext(DbContextOptions<PlainIntegerKeyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<PlainIntegerKey>(entity =>
            {
                entity.ToTable("ProductWithConverter");
                entity.HasKey(row => row.Id);
            });
        }
    }

    private sealed class PlainIntegerKey
    {
        public int Id { get; set; }
    }

    private sealed class ConvertedKey
    {
        public ConvertedId Id { get; set; }
    }

    private readonly record struct ConvertedId(int Value)
    {
        public static implicit operator int(ConvertedId id) => id.Value;
        public static implicit operator ConvertedId(int value) => new(value);
    }

    private sealed class ConvertedIdConverter() : ValueConverter<ConvertedId, int>(id => id.Value, value => new ConvertedId(value));

    private sealed class Shelf
    {
        public int Id { get; set; }
        public string Label { get; set; } = "";
        public int? OwnerId { get; set; }
        public Owner? Owner { get; set; }
    }

    private static void ConfigureShelfModel(ModelBuilder modelBuilder, string shelfTable)
    {
        modelBuilder.Entity<Owner>().ToTable("Owners");
        modelBuilder.Entity<Shelf>(b =>
        {
            b.ToTable(shelfTable);
            b.HasIndex(s => s.Label).HasDatabaseName("IX_Shelf_Label");
            b.HasOne(s => s.Owner).WithMany().HasForeignKey(s => s.OwnerId).HasConstraintName("FK_Shelf_Owner");
        });
    }

    private sealed class ShelfContext(DbContextOptions<ShelfContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => ConfigureShelfModel(modelBuilder, Table);
    }

    private sealed class RenamedShelfContext(DbContextOptions<RenamedShelfContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => ConfigureShelfModel(modelBuilder, "RenamedShelf");
    }

    private sealed class ComputedShelfContext(DbContextOptions<ComputedShelfContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ComputedShelf>(builder =>
            {
                builder.ToTable("ComputedShelves");
                builder.Property(row => row.Label).IsRequired();
                builder.Property(row => row.DoubleId).HasComputedColumnSql("\"Id\" * 2", stored: true);
            });
        }
    }

    private sealed class ComputedShelf
    {
        public int Id { get; set; }
        public string Label { get; set; } = "";
        public int DoubleId { get; private set; }
    }
}
