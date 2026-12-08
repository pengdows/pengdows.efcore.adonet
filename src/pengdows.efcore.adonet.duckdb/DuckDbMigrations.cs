using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using pengdows.efcore.adonet.Migrations;

namespace pengdows.efcore.adonet.duckdb;

/// <summary>
///     DuckDB has no identity columns: a generated key defaults to <c>nextval</c> of a sequence created with its table.
///     Foreign keys can't cascade, so referential actions are left to EF's client-side cascade.
/// </summary>
internal class DuckDbMigrationsSqlGenerator(MigrationsSqlGeneratorDependencies dependencies, IAdoNetDialect dialect)
    : AdoNetMigrationsSqlGenerator(dependencies, dialect)
{
    protected override void Generate(CreateTableOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate = true)
    {
        var originalColumns = operation.Columns.ToArray();
        var structColumns = StructColumns(operation, model);
        if (structColumns is not null)
        {
            operation.Columns.Clear();
            operation.Columns.AddRange(structColumns);
        }

        try
        {
            foreach (var column in operation.Columns.Where(IsIdentity))
            {
                builder
                    .Append("CREATE SEQUENCE ")
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(SequenceName(operation.Name, column.Name), operation.Schema))
                    .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
                EndStatement(builder);
            }

            base.Generate(operation, model, builder, terminate);

            if (!terminate)
            {
                return;
            }

            if (operation.Comment is { Length: > 0 } tableComment)
            {
                CommentOn(builder, "TABLE", Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Schema), tableComment);
            }

            foreach (var column in operation.Columns.Where(column => column.Comment is not null))
            {
                CommentOn(builder, "COLUMN", Dependencies.SqlGenerationHelper.DelimitIdentifier(column.Name, operation.Name), column.Comment);
            }
        }
        finally
        {
            if (structColumns is not null)
            {
                operation.Columns.Clear();
                operation.Columns.AddRange(originalColumns);
            }
        }
    }

    private IReadOnlyList<AddColumnOperation>? StructColumns(CreateTableOperation operation, IModel? model)
    {
        var table = model?.GetRelationalModel().FindTable(operation.Name, operation.Schema);
        if (table is null)
        {
            return null;
        }

        var relationalColumns = table.Columns.ToDictionary(column => column.Name, StringComparer.Ordinal);
        var structFields = relationalColumns.Values
            .SelectMany(column => column.PropertyMappings
                .Select(mapping => (Column: column, Info: mapping.Property.FindAnnotation("AdoNet:DuckDB:StructField")?.Value as DuckDbStructFieldInfo)))
            .Where(item => item.Info is not null)
            .GroupBy(item => item.Info!.StructColumnName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);
        if (structFields.Count == 0)
        {
            return null;
        }

        var helper = Dependencies.SqlGenerationHelper;
        var result = new List<AddColumnOperation>();
        var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in operation.Columns)
        {
            var field = relationalColumns.TryGetValue(column.Name, out var relationalColumn)
                ? relationalColumn.PropertyMappings
                    .Select(mapping => mapping.Property.FindAnnotation("AdoNet:DuckDB:StructField")?.Value as DuckDbStructFieldInfo)
                    .FirstOrDefault(info => info is not null)
                : null;
            if (field is null)
            {
                result.Add(column);
                continue;
            }

            if (!emitted.Add(field.StructColumnName))
            {
                continue;
            }

            var fields = structFields[field.StructColumnName]
                .GroupBy(item => string.Join("/", item.Info!.NestedFieldNames.Append(item.Info.LeafFieldName)), StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(item => operation.Columns.FindIndex(candidate => candidate.Name == item.Column.Name))
                .ToArray();

            var leafOperations = fields.Select(item => operation.Columns.FirstOrDefault(candidate => candidate.Name == item.Column.Name)
                    ?? throw new InvalidOperationException($"DuckDB STRUCT leaf column '{item.Column.Name}' was not present in CREATE TABLE."))
                .ToArray();
            var structFieldsRoot = new StructFieldTypeNode();
            for (var index = 0; index < fields.Length; index++)
            {
                var item = fields[index];
                var storeType = leafOperations[index].ColumnType ?? item.Info!.StoreType
                    ?? throw new InvalidOperationException($"DuckDB STRUCT leaf '{item.Info!.LeafFieldName}' has no store type.");
                structFieldsRoot.Add(item.Info!, storeType);
            }

            var structType = structFieldsRoot.Render(helper);
            var root = fields[0].Info!;
            result.Add(new AddColumnOperation
            {
                Name = field.StructColumnName,
                Table = operation.Name,
                Schema = operation.Schema,
                ClrType = root.StructClrType,
                ColumnType = structType,
                IsNullable = root.IsRootNullable
            });
        }

        return result;
    }

    private sealed class StructFieldTypeNode(string? name = null)
    {
        private readonly List<StructFieldTypeNode> _children = [];

        public string? Name { get; } = name;

        public string? StoreType { get; private set; }

        public void Add(DuckDbStructFieldInfo field, string storeType)
        {
            var current = this;
            foreach (var nestedName in field.NestedFieldNames)
            {
                current = current.GetOrAdd(nestedName);
            }

            var leaf = current.GetOrAdd(field.LeafFieldName);
            if (leaf.StoreType is not null)
            {
                throw new InvalidOperationException($"DuckDB STRUCT field '{field.LeafFieldName}' was mapped more than once.");
            }

            leaf.StoreType = storeType;
        }

        public string Render(ISqlGenerationHelper helper)
            => "STRUCT(" + string.Join(", ", _children.Select(child =>
                helper.DelimitIdentifier(child.Name!) + " " + (child.StoreType ?? child.Render(helper)))) + ")";

        private StructFieldTypeNode GetOrAdd(string name)
        {
            var existing = _children.FirstOrDefault(child => string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                return existing;
            }

            var created = new StructFieldTypeNode(name);
            _children.Add(created);
            return created;
        }
    }

    protected override void Generate(AlterTableOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        base.Generate(operation, model, builder);
        if (operation.OldTable.Comment != operation.Comment)
        {
            CommentOn(builder, "TABLE", Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Schema), operation.Comment);
        }
    }

    protected override void Generate(AlterColumnOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        base.Generate(operation, model, builder);
        if (operation.OldColumn.Comment != operation.Comment)
        {
            CommentOn(builder, "COLUMN", Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Table), operation.Comment);
        }
    }

    /// <summary>DuckDB can't add a column with a constraint: add it with its default, then make it required.</summary>
    protected override void Generate(AddColumnOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate = true)
    {
        if (operation.IsNullable)
        {
            base.Generate(operation, model, builder, terminate);
            if (terminate && operation.Comment is not null)
            {
                CommentOn(builder, "COLUMN", Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Table), operation.Comment);
            }

            return;
        }

        operation.IsNullable = true;
        try
        {
            base.Generate(operation, model, builder, terminate: true);
        }
        finally
        {
            operation.IsNullable = false;
        }

        builder
            .Append("ALTER TABLE ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Table, operation.Schema))
            .Append(" ALTER COLUMN ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name))
            .Append(" SET NOT NULL")
            .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
        EndStatement(builder);
        if (operation.Comment is not null)
        {
            CommentOn(builder, "COLUMN", Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Table), operation.Comment);
        }
    }

    // nextval takes the sequence's name as a string: delimited and qualified as in DDL, then quoted as a literal.
    protected override void IdentityDefinition(string? schema, string table, string name, ColumnOperation operation, MigrationCommandListBuilder builder)
        => builder
            .Append(" DEFAULT nextval('")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(SequenceName(table, name), schema).Replace("'", "''", StringComparison.Ordinal))
            .Append("')");

    protected override void Generate(DropTableOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate = true)
    {
        base.Generate(operation, model, builder, terminate);

        if (operation[AdoNetAnnotationNames.IdentityColumns] is string[] columns)
        {
            foreach (var column in columns)
            {
                builder
                    .Append("DROP SEQUENCE ")
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(SequenceName(operation.Name, column), operation.Schema))
                    .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
                EndStatement(builder);
            }
        }
    }

    // DuckDB takes a foreign key only in CREATE TABLE, and can't drop a table another refers to, to rebuild it with one.
    protected override void Generate(AddForeignKeyOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate = true)
        => throw new NotSupportedException(
            $"DuckDB can't add foreign key '{operation.Name}' to existing table '{operation.Table}': it takes foreign keys only "
            + "in CREATE TABLE, so a key added later, or one closing a cycle of keys between tables, can't be declared.");

    protected override void ForeignKeyConstraint(AddForeignKeyOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => base.ForeignKeyConstraint(
            new AddForeignKeyOperation
            {
                Name = operation.Name,
                Schema = operation.Schema,
                Table = operation.Table,
                Columns = operation.Columns,
                PrincipalSchema = operation.PrincipalSchema,
                PrincipalTable = operation.PrincipalTable,
                PrincipalColumns = operation.PrincipalColumns
            },
            model,
            builder);

    // DuckDB's CREATE SEQUENCE takes no type (AS bigint); its values are BIGINT. Behaviour reference (not copied):
    // https://github.com/skuirrels/DuckDB.EFCoreProvider/blob/f49a8c3e25f28055ad139383d25e09cede39c6f8/src/DuckDB.EFCoreProvider/Migrations/DuckDBMigrationsSqlGenerator.cs
    protected override void Generate(CreateSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        builder
            .Append("CREATE SEQUENCE ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Schema))
            .Append(" START WITH ")
            .Append(Dependencies.TypeMappingSource.GetMapping(typeof(long)).GenerateSqlLiteral(operation.StartValue));
        SequenceOptions(operation, model, builder);
        builder.AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
        EndStatement(builder);
    }

    protected override void Generate(AlterSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw SequenceUnchangeable(operation.Name, "alter");

    protected override void Generate(RestartSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw SequenceUnchangeable(operation.Name, "restart");

    protected override void Generate(RenameSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw SequenceUnchangeable(operation.Name, "rename");

    private static NotSupportedException SequenceUnchangeable(string name, string change)
        => new($"DuckDB can't {change} sequence '{name}': its sequences can only be created and dropped. Drop it and create it anew.");

    private void CommentOn(MigrationCommandListBuilder builder, string objectType, string target, string? comment)
    {
        builder.Append("COMMENT ON ").Append(objectType).Append(" ").Append(target).Append(" IS ")
            .AppendLine(Dependencies.TypeMappingSource.GetMapping(typeof(string)).GenerateSqlLiteral(comment))
            .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
        EndStatement(builder);
    }

    private static string SequenceName(string table, string column)
        => $"{table}_{column}_seq";
}
