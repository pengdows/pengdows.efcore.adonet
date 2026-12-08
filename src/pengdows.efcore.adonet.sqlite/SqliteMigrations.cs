using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using pengdows.efcore.adonet.Migrations;

namespace pengdows.efcore.adonet.sqlite;

/// <summary>
///     SQLite's ALTER TABLE renames and adds columns, nothing more. A constraint added to a table created in the same
///     migration goes into its CREATE TABLE, since SQLite checks a foreign key's table only when the key is used; any other
///     change of a table's constraints or columns rebuilds the table from the migration's target model, keeping its rows.
///     Behaviour reference (not copied):
///     https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Migrations/SqliteMigrationsSqlGenerator.cs
/// </summary>
internal class SqliteMigrationsSqlGenerator(MigrationsSqlGeneratorDependencies dependencies, IAdoNetDialect dialect)
    : AdoNetMigrationsSqlGenerator(dependencies, dialect)
{
    public override IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
        => base.Generate(Rewrite(operations, model), model, options);

    protected override void Generate(DropSchemaOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        // SQLite has no schemas; EF's provider silently ignores schema operations.
    }

    protected override void Generate(RestartSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException("SQLite does not support sequences. See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.");

    protected override void Generate(CreateSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException("SQLite does not support sequences. See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.");

    protected override void Generate(AlterSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException("SQLite does not support sequences. See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.");

    protected override void Generate(DropSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException("SQLite does not support sequences.");

    protected override void Generate(RenameIndexOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException($"SQLite does not support the migration operation '{operation.GetType().Name}'.");

    private List<MigrationOperation> Rewrite(IReadOnlyList<MigrationOperation> operations, IModel? model)
    {
        var created = operations.OfType<CreateTableOperation>().ToDictionary(c => (c.Name, c.Schema));
        var folded = new HashSet<MigrationOperation>(operations.Where(o =>
            FoldIntoCreateTable(o, created)
            || (model is null && o is AlterTableOperation { Comment: not null })));
        var rebuilt = new Dictionary<(string Table, string? Schema), int>();
        var renamedTables = operations.OfType<RenameTableOperation>()
            .Where(o => o.NewName is not null && o.NewName != o.Name)
            .ToDictionary(o => (o.Name, o.Schema), o => (o.NewName!, o.NewSchema));
        var obsoleteRebuilds = new HashSet<(string Table, string? Schema)>();
        for (var i = 0; i < operations.Count; i++)
        {
            if (!folded.Contains(operations[i]) && NeedsRebuild(operations[i]) is { } table)
            {
                rebuilt[table] = i;
            }
        }

        foreach (var oldName in rebuilt.Keys.ToArray())
        {
            if (renamedTables.TryGetValue(oldName, out var newName))
            {
                var last = Math.Max(rebuilt.GetValueOrDefault(newName), rebuilt[oldName]);
                for (var i = 0; i < operations.Count; i++)
                {
                    if (PartOfRebuild(operations[i]) == oldName)
                    {
                        last = Math.Max(last, i);
                    }
                    if (operations[i] is RenameTableOperation rename
                        && (rename.Name, rename.Schema) == oldName)
                    {
                        last = Math.Max(last, i);
                    }
                }

                rebuilt[newName] = last;
                rebuilt.Remove(oldName);
            }
        }

        foreach (var table in rebuilt.Keys.ToArray())
        {
            if (model is not null && model.GetRelationalModel().FindTable(table.Table, table.Schema) is null)
            {
                // If the migration drops the table, intermediate column/constraint changes do not
                // need to be materialized. Keep the rename/drop operations out of the rebuild path.
                obsoleteRebuilds.Add(table);
                rebuilt.Remove(table);
                continue;
            }

            if (model == null)
            {
                var operation = operations.First(o => NeedsRebuild(o) == table);
                throw new NotSupportedException(
                    $"SQLite does not support this migration operation ('{operation.GetType().Name}'). "
                    + "See https://go.microsoft.com/fwlink/?LinkId=723262 for more information and examples.");
            }

            // The last change rebuilding a table runs the rebuild, which every other change of its columns and indexes is
            // part of.
            for (var i = 0; i < operations.Count; i++)
            {
                if (PartOfRebuild(operations[i]) == table)
                {
                    rebuilt[table] = Math.Max(rebuilt[table], i);
                }
            }
        }

        var rewritten = new List<MigrationOperation>();
        for (var i = 0; i < operations.Count; i++)
        {
            var operation = operations[i];
            if (operation is RenameTableOperation { NewName: var newName, Name: var oldName }
                && (newName == oldName)
                && !Dialect.Sql.SupportsSchemas)
            {
                // SQLite discards schema annotations, so moving between schemas cannot change its table name.
                continue;
            }

            var operationTable = PartOfRebuild(operation) ?? NeedsRebuild(operation);
            if (operationTable is { } originalOperationTable
                && renamedTables.TryGetValue(originalOperationTable, out var mappedOperationTable))
            {
                operationTable = mappedOperationTable;
            }

            if ((operationTable is { } tableToSkip && obsoleteRebuilds.Contains(tableToSkip))
                || (operation is DropTableOperation dropTable
                    && obsoleteRebuilds.Contains((dropTable.Name, dropTable.Schema)))
                || (operation is RenameTableOperation obsoleteRename
                    && obsoleteRename.NewName is not null
                    && obsoleteRebuilds.Contains((obsoleteRename.NewName, obsoleteRename.NewSchema))))
            {
                if (operation is DropTableOperation or RenameTableOperation)
                {
                    rewritten.Add(operation);
                }

                continue;
            }

            if (folded.Contains(operation))
            {
                continue;
            }

            if (operation is RenameIndexOperation renameIndex
                && renameIndex.Table is not null
                && model?.GetRelationalModel().FindTable(renameIndex.Table, renameIndex.Schema) is { } indexTable
                && indexTable.Indexes.FirstOrDefault(index => index.Name == renameIndex.NewName) is { } targetIndex)
            {
                rewritten.Add(new DropIndexOperation
                {
                    Name = renameIndex.Name,
                    Table = renameIndex.Table,
                    Schema = renameIndex.Schema
                });
                rewritten.Add(CreateIndexOperation.CreateFrom(targetIndex));
                continue;
            }

            if (operation is RenameTableOperation rename && rename.NewName is not null
                && rebuilt.TryGetValue((rename.NewName, rename.NewSchema), out var rebuildIndex))
            {
                if (i == rebuildIndex)
                {
                    rewritten.AddRange(Rebuild((rename.NewName, rename.NewSchema), operations, model!, (rename.Name, rename.Schema)));
                }

                continue;
            }

            if ((PartOfRebuild(operation) is { } originalTable)
                && renamedTables.TryGetValue(originalTable, out var renamedTable)
                && rebuilt.TryGetValue(renamedTable, out var renamedLast))
            {
                if (i == renamedLast)
                {
                    rewritten.AddRange(Rebuild(renamedTable, operations, model!, originalTable));
                }

                continue;
            }

            if (operation is RenameTableOperation renameWithoutRebuild && renameWithoutRebuild.NewName is not null
                && renamedTables.ContainsKey((renameWithoutRebuild.Name, renameWithoutRebuild.Schema)))
            {
                // The rename is already represented by the rebuild sequence.
                rewritten.Add(operation);
                continue;
            }

            if ((PartOfRebuild(operation) is { } table) && rebuilt.TryGetValue(table, out var last))
            {
                if (i == last)
                {
                    var sourceName = renamedTables.FirstOrDefault(pair => pair.Value == table).Key;
                    rewritten.AddRange(Rebuild(table, operations, model!, sourceName == default ? table : sourceName));
                }

                continue;
            }

            rewritten.Add(operation);
        }

        return rewritten;
    }

    // A constraint added to a table this migration creates is declared with it; the table holds no rows to check yet.
    private static bool FoldIntoCreateTable(
        MigrationOperation operation, Dictionary<(string Name, string? Schema), CreateTableOperation> created)
    {
        switch (operation)
        {
            case AddForeignKeyOperation key when created.TryGetValue((key.Table, key.Schema), out var create):
                create.ForeignKeys.Add(key);
                return true;
            case AddPrimaryKeyOperation key when created.TryGetValue((key.Table, key.Schema), out var create):
                create.PrimaryKey = key;
                return true;
            case AddUniqueConstraintOperation unique when created.TryGetValue((unique.Table, unique.Schema), out var create):
                create.UniqueConstraints.Add(unique);
                return true;
            case AddCheckConstraintOperation check when created.TryGetValue((check.Table, check.Schema), out var create):
                create.CheckConstraints.Add(check);
                return true;
            default:
                return false;
        }
    }

    // Changes ALTER TABLE can't make. A dropped column is SQLite's own DROP COLUMN (3.35), which refuses, loudly, a column
    // still in a key or constraint, unless its table is rebuilt anyway.
    private static (string Table, string? Schema)? NeedsRebuild(MigrationOperation operation)
        => operation switch
        {
            AddForeignKeyOperation o => (o.Table, o.Schema),
            DropForeignKeyOperation o => (o.Table, o.Schema),
            AddPrimaryKeyOperation o => (o.Table, o.Schema),
            DropPrimaryKeyOperation o => (o.Table, o.Schema),
            AddUniqueConstraintOperation o => (o.Table, o.Schema),
            DropUniqueConstraintOperation o => (o.Table, o.Schema),
            AddCheckConstraintOperation o => (o.Table, o.Schema),
            DropCheckConstraintOperation o => (o.Table, o.Schema),
            AlterColumnOperation o => (o.Table, o.Schema),
            AlterTableOperation o => (o.Name, o.Schema),
            DropColumnOperation o => (o.Table, o.Schema),
            _ => null
        };

    // Changes a rebuild makes too, as the target model has them.
    private static (string Table, string? Schema)? PartOfRebuild(MigrationOperation operation)
        => NeedsRebuild(operation) ?? operation switch
        {
            AddColumnOperation o => (o.Table, o.Schema),
            DropColumnOperation o => (o.Table, o.Schema),
            RenameColumnOperation o => (o.Table, o.Schema),
            CreateIndexOperation o => (o.Table, o.Schema),
            DropIndexOperation { Table: { } t } o => (t, o.Schema),
            _ => null
        };

    // The table as the target model has it, created beside the old one, the old rows copied across (a renamed column from
    // its old name; a column this migration adds takes its default), the old table dropped and the new one renamed into
    // its place, then its indexes. Foreign keys are off meanwhile, so dropping the old table cascades nowhere; SQLite
    // ignores the pragma inside a transaction, so both run outside the migration's.
    private IEnumerable<MigrationOperation> Rebuild(
        (string Table, string? Schema) name,
        IReadOnlyList<MigrationOperation> operations,
        IModel model,
        (string Table, string? Schema) sourceName)
    {
        var table = model.GetRelationalModel().FindTable(name.Table, name.Schema)
            ?? throw new InvalidOperationException($"SQLite can't rebuild table '{name.Table}': the target model has no such table. Available: {string.Join(", ", model.GetRelationalModel().Tables.Select(t => t.Name))}");
        var temporary = "ef_temp_" + table.Name;
        var added = operations.OfType<AddColumnOperation>().Where(o => (o.Table, o.Schema) == sourceName).Select(o => o.Name).ToHashSet();
        var renamed = operations.OfType<RenameColumnOperation>().Where(o => (o.Table, o.Schema) == sourceName)
            .ToDictionary(o => o.NewName, o => o.Name);
        var orderedColumns = table.Columns.OrderBy(column => column.Order ?? int.MaxValue).ToArray();
        var copied = orderedColumns.Where(c => c.ComputedColumnSql == null).Select(c => c.Name).ToList();
        var helper = Dependencies.SqlGenerationHelper;
        var requiredDefaults = operations.OfType<AlterColumnOperation>()
            .Where(o => (o.Table, o.Schema) == sourceName && !o.IsNullable && o.OldColumn.IsNullable && o.DefaultValue is not null)
            .ToDictionary(o => o.Name, o => o.DefaultValue);
        foreach (var addedColumn in operations.OfType<AddColumnOperation>()
                     .Where(o => (o.Table, o.Schema) == sourceName && !o.IsNullable && o.DefaultValue is not null))
        {
            requiredDefaults[addedColumn.Name] = addedColumn.DefaultValue;
        }
        var expressions = copied.Select(c =>
        {
            var source = helper.DelimitIdentifier(renamed.GetValueOrDefault(c, c));
            if (added.Contains(c))
            {
                return requiredDefaults.TryGetValue(c, out var addedDefault) && addedDefault is not null
                    ? Dependencies.TypeMappingSource.GetMapping(addedDefault.GetType()).GenerateSqlLiteral(addedDefault)
                    : "NULL";
            }

            return requiredDefaults.TryGetValue(c, out var defaultValue) && defaultValue is not null
                ? $"IFNULL({source}, {Dependencies.TypeMappingSource.GetMapping(defaultValue.GetType()).GenerateSqlLiteral(defaultValue)})"
                : source;
        }).ToArray();

        yield return new SqlOperation { Sql = "PRAGMA foreign_keys = OFF;", SuppressTransaction = true };
        yield return CreateTable(table, temporary);
        foreach (var column in table.Columns.Where(column => SqliteAnnotationProvider.IsGeometryType(column.StoreType)))
        {
            yield return new SqlOperation
            {
                Sql = GeometryColumnSql(temporary, column.Name, column.StoreType!, column.PropertyMappings.Select(mapping => mapping.Property.GetSrid()).OfType<int>().FirstOrDefault(), column.IsNullable)
            };
        }

        yield return new SqlOperation
        {
            Sql = $"INSERT INTO {helper.DelimitIdentifier(temporary, table.Schema)} ({string.Join(", ", copied.Select(c => helper.DelimitIdentifier(c)))}) "
                + $"SELECT {string.Join(", ", expressions)} "
                + $"FROM {helper.DelimitIdentifier(sourceName.Table, sourceName.Schema)};"
        };
        yield return new DropTableOperation { Name = sourceName.Table, Schema = sourceName.Schema };
        yield return new RenameTableOperation { Name = temporary, Schema = table.Schema, NewName = table.Name, NewSchema = table.Schema };
        yield return new SqlOperation { Sql = "PRAGMA foreign_keys = ON;", SuppressTransaction = true };
        foreach (var index in table.Indexes)
        {
            yield return CreateIndexOperation.CreateFrom(index);
        }
    }

    private static CreateTableOperation CreateTable(ITable table, string name)
    {
        var create = new CreateTableOperation { Name = name, Schema = table.Schema, Comment = table.Comment };
        if (table.PrimaryKey != null)
        {
            create.PrimaryKey = AddPrimaryKeyOperation.CreateFrom(table.PrimaryKey);
            create.PrimaryKey.Table = name;
        }

        foreach (var column in table.Columns.OrderBy(column => column.Order ?? int.MaxValue))
        {
            var add = new AddColumnOperation
            {
                Table = name,
                Schema = table.Schema,
                Name = column.Name,
                ClrType = column.ProviderClrType,
                ColumnType = column.StoreType,
                IsNullable = column.IsNullable,
                DefaultValue = column.DefaultValue,
                DefaultValueSql = column.DefaultValueSql,
                ComputedColumnSql = column.ComputedColumnSql,
                IsStored = column.IsStored,
                Collation = column.Collation,
                Comment = column.Comment
            };
            add.AddAnnotations(column.GetAnnotations());
            create.Columns.Add(add);
        }

        foreach (var key in table.ForeignKeyConstraints)
        {
            var add = AddForeignKeyOperation.CreateFrom(key);
            add.Table = name;
            create.ForeignKeys.Add(add);
        }

        foreach (var unique in table.UniqueConstraints.Where(c => !c.GetIsPrimaryKey()))
        {
            var add = AddUniqueConstraintOperation.CreateFrom(unique);
            add.Table = name;
            create.UniqueConstraints.Add(add);
        }

        foreach (var check in table.CheckConstraints)
        {
            var add = AddCheckConstraintOperation.CreateFrom(check);
            add.Table = name;
            create.CheckConstraints.Add(add);
        }

        return create;
    }

    private string GeometryColumnSql(string table, string column, string type, int srid, bool nullable)
    {
        var text = Dependencies.TypeMappingSource.GetMapping(typeof(string));
        var number = Dependencies.TypeMappingSource.GetMapping(typeof(long));
        return $"SELECT AddGeometryColumn({text.GenerateSqlLiteral(table)}, {text.GenerateSqlLiteral(column)}, {number.GenerateSqlLiteral(srid)}, {text.GenerateSqlLiteral(type.ToUpperInvariant())}, -1, {(nullable ? "0" : "1")})" + Dependencies.SqlGenerationHelper.StatementTerminator;
    }

    private const string InlinePrimaryKey = "AdoNet:Sqlite:InlinePrimaryKey";
    private const string MigrationHistoryTable = "__EFMigrationsHistory";

    // SQLite takes AUTOINCREMENT only on an INTEGER PRIMARY KEY column constraint, so a generated key of one column is written
    // there instead of as a table constraint. Without it the key is the plain rowid, and the next insert reuses the highest
    // key after its row is deleted. Behaviour reference (not copied):
    // https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Migrations/SqliteMigrationsSqlGenerator.cs
    protected override void Generate(CreateTableOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate = true)
    {
        // A SpatiaLite geometry column is declared by AddGeometryColumn after its table, which registers it in the spatial
        // catalog. Behaviour reference (not copied):
        // https://github.com/dotnet/efcore/blob/v10.0.11/src/EFCore.Sqlite.Core/Migrations/SqliteMigrationsSqlGenerator.cs
        var geometryColumns = operation.Columns.Where(c => IsGeometryColumn(c, model)).ToList();
        foreach (var column in geometryColumns)
        {
            operation.Columns.Remove(column);
        }

        GenerateTable(operation, model, builder, terminate || (geometryColumns.Count > 0));
        foreach (var column in geometryColumns)
        {
            AddGeometryColumn(column, model, builder);
        }
    }

    protected override void Generate(AddColumnOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate = true)
    {
        if (!IsGeometryColumn(operation, model))
        {
            base.Generate(operation, model, builder, terminate);
            return;
        }

        AddGeometryColumn(operation, model, builder);
    }

    // SpatiaLite's catalog, made once, before the first geometry column.
    protected override void Generate(AlterDatabaseOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        base.Generate(operation, model, builder);
        if ((operation[SqliteAnnotationProvider.InitSpatialMetaData] is not true)
            || (operation.OldDatabase[SqliteAnnotationProvider.InitSpatialMetaData] is true))
        {
            return;
        }

        builder.Append("SELECT InitSpatialMetaData()").AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
        EndStatement(builder);
    }

    private bool IsGeometryColumn(ColumnOperation operation, IModel? model)
        => (operation is AddColumnOperation add)
            && SqliteAnnotationProvider.IsGeometryType(add.ColumnType ?? GetColumnType(add.Schema, add.Table, add.Name, add, model));

    // AddGeometryColumn(table, column, srid, type, dimension, not null); a dimension of -1 takes it from the type's suffix.
    private void AddGeometryColumn(AddColumnOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        var text = Dependencies.TypeMappingSource.GetMapping(typeof(string));
        var number = Dependencies.TypeMappingSource.GetMapping(typeof(long));
        var type = operation.ColumnType ?? GetColumnType(operation.Schema, operation.Table, operation.Name, operation, model)!;
        builder
            .Append("SELECT AddGeometryColumn(")
            .Append(text.GenerateSqlLiteral(operation.Table))
            .Append(", ")
            .Append(text.GenerateSqlLiteral(operation.Name))
            .Append(", ")
            .Append(number.GenerateSqlLiteral((long)((operation[SqliteModelOptionsExtensions.SridAnnotation] ?? operation[SqliteModelOptionsExtensions.LegacySridAnnotation]) as int? ?? 0)))
            .Append(", ")
            .Append(text.GenerateSqlLiteral(type.ToUpperInvariant()))
            .Append(", -1, ")
            .Append(operation.IsNullable ? "0" : "1")
            .Append(")")
            .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
        EndStatement(builder);
    }

    private void GenerateTable(CreateTableOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate)
    {
        if ((operation.PrimaryKey is { Columns: [var keyColumn] } key)
            && (operation.Columns.FirstOrDefault(c => c.Name == keyColumn) is { } column)
            && (IsAutoincrementKey(operation, column, model) || operation.Name == MigrationHistoryTable))
        {
            column.AddAnnotation(InlinePrimaryKey, key.Name ?? string.Empty);
            operation.PrimaryKey = null;
        }

        if (string.IsNullOrEmpty(operation.Comment) && operation.Columns.All(column => string.IsNullOrEmpty(column.Comment)))
        {
            base.Generate(operation, model, builder, terminate);
            return;
        }

        builder.Append("CREATE TABLE ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Schema))
            .AppendLine(" (");
        using (builder.Indent())
        {
            if (!string.IsNullOrEmpty(operation.Comment))
            {
                builder.AppendLines(Dependencies.SqlGenerationHelper.GenerateComment(operation.Comment)).AppendLine();
            }

            CreateTableColumnsWithComments(operation, model, builder);
            CreateTableConstraints(operation, model, builder);
            builder.AppendLine();
        }

        builder.Append(")");
        if (terminate)
        {
            builder.AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
            EndStatement(builder, false);
        }
    }

    protected override void CreateTableColumns(CreateTableOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        if (operation.Columns.All(column => string.IsNullOrEmpty(column.Comment)))
        {
            base.CreateTableColumns(operation, model, builder);
            return;
        }

        CreateTableColumnsWithComments(operation, model, builder);
    }

    private void CreateTableColumnsWithComments(CreateTableOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        for (var i = 0; i < operation.Columns.Count; i++)
        {
            var column = operation.Columns[i];
            if (i > 0)
            {
                builder.AppendLine();
            }

            if (!string.IsNullOrEmpty(column.Comment))
            {
                builder.AppendLines(Dependencies.SqlGenerationHelper.GenerateComment(column.Comment));
            }

            ColumnDefinition(column, model, builder);
            if (i < operation.Columns.Count - 1)
            {
                builder.AppendLine(",");
            }
        }
    }

    // AUTOINCREMENT is the strategy's, not the identity's: a key the database numbers is the plain rowid unless the model
    // says UseAutoincrement (Microsoft's default). Without a model (raw operations), the identity decides, as before.
    private static bool IsAutoincrementKey(CreateTableOperation operation, ColumnOperation column, IModel? model)
    {
        if (!string.Equals(column.ColumnType, "INTEGER", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (model is null)
        {
            return IsIdentity(column);
        }

        var property = model.GetEntityTypes()
            .Where(e => e.GetTableName() == operation.Name && e.GetSchema() == operation.Schema)
            .SelectMany(e => e.GetProperties())
            .FirstOrDefault(p => p.GetColumnName() == column.Name);

        var storeObject = StoreObjectIdentifier.Table(operation.Name, operation.Schema);
        return property is not null && property.GetValueGenerationStrategy(storeObject) == SqliteValueGenerationStrategy.Autoincrement;
    }

    // A generated key of several columns has no AUTOINCREMENT in SQLite (ISqlDialect.GeneratesCompositeKeyValues).
    protected override void IdentityDefinition(string? schema, string table, string name, ColumnOperation operation, MigrationCommandListBuilder builder)
    {
        if (operation[InlinePrimaryKey] is not string keyName)
        {
            return;
        }

        if (keyName.Length > 0)
        {
            builder.Append(" CONSTRAINT ").Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(keyName));
        }

        builder.Append(" PRIMARY KEY AUTOINCREMENT");
    }

    protected override void ColumnDefinition(string? schema, string table, string name, ColumnOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        base.ColumnDefinition(schema, table, name, operation, model, builder);
        if ((operation[InlinePrimaryKey] is string keyName) && !IsIdentity(operation))
        {
            if (keyName.Length > 0)
            {
                builder.Append(" CONSTRAINT ").Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(keyName));
            }

            builder.Append(" PRIMARY KEY");
        }
    }
}

internal class SqliteHistoryRepository(HistoryRepositoryDependencies dependencies, IAdoNetDialect dialect)
    : AdoNetHistoryRepository(dependencies, dialect)
{
    protected override void ConfigureTable(EntityTypeBuilder<HistoryRow> history)
    {
        history.ToTable(DefaultTableName);
        history.HasKey(row => row.MigrationId).HasName("PK___EFMigrationsHistory");
        history.Property(row => row.MigrationId).HasColumnType("TEXT").HasMaxLength(150);
        history.Property(row => row.ProductVersion).HasColumnType("TEXT").HasMaxLength(32).IsRequired();
    }

    protected override string TableExistsSql(string table, string? schema)
        => "SELECT COUNT(*) FROM \"sqlite_master\" WHERE \"type\" = 'table' AND \"name\" = '" + table.Replace("'", "''") + "'";
}
