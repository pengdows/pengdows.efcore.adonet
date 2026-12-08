using System.Text;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Update;
using pengdows.efcore.adonet.Update;

namespace pengdows.efcore.adonet.duckdb;

internal sealed class DuckDbStructUpdateSqlGenerator(
    UpdateSqlGeneratorDependencies dependencies,
    IAdoNetDialect dialect) : AdoNetUpdateSqlGenerator(dependencies, dialect)
{
    private const string StructFieldAnnotation = "AdoNet:DuckDB:StructField";

    public override ResultSetMapping AppendInsertOperation(
        StringBuilder commandStringBuilder,
        IReadOnlyModificationCommand command,
        int commandPosition,
        out bool requiresTransaction)
    {
        var operations = command.ColumnModifications;
        if (command.EntityState != Microsoft.EntityFrameworkCore.EntityState.Added
            || !operations.Any(operation => operation.IsWrite && GetFieldInfo(operation) is not null))
        {
            return base.AppendInsertOperation(commandStringBuilder, command, commandPosition, out requiresTransaction);
        }

        var writes = operations.Where(operation => operation.IsWrite).ToArray();
        var values = new List<InsertValue>();
        var structGroups = new Dictionary<string, List<(IColumnModification Modification, DuckDbStructFieldInfo Info)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var operation in writes)
        {
            if (GetFieldInfo(operation) is { } info)
            {
                if (!structGroups.TryGetValue(info.StructColumnName, out var group))
                {
                    group = [];
                    structGroups.Add(info.StructColumnName, group);
                    values.Add(new InsertValue(info.StructColumnName, group));
                }

                group.Add((operation, info));
            }
            else
            {
                values.Add(new InsertValue(operation.ColumnName, operation));
            }
        }

        var helper = Dependencies.SqlGenerationHelper;
        commandStringBuilder.Append("INSERT INTO ");
        helper.DelimitIdentifier(commandStringBuilder, command.TableName, command.Schema);
        commandStringBuilder.Append(" (");
        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0) commandStringBuilder.Append(", ");
            helper.DelimitIdentifier(commandStringBuilder, values[index].ColumnName);
        }

        commandStringBuilder.Append(") VALUES (");
        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0) commandStringBuilder.Append(", ");
            values[index].AppendValue(commandStringBuilder, helper);
        }

        commandStringBuilder.Append(")");
        var readOperations = operations.Where(operation => operation.IsRead).ToArray();
        AppendReturningClause(commandStringBuilder, readOperations);
        commandStringBuilder.AppendLine(helper.StatementTerminator);
        requiresTransaction = false;
        return readOperations.Length > 0 ? ResultSetMapping.LastInResultSet : ResultSetMapping.NoResults;
    }

    public override ResultSetMapping AppendUpdateOperation(
        StringBuilder commandStringBuilder,
        IReadOnlyModificationCommand command,
        int commandPosition,
        out bool requiresTransaction)
    {
        var operations = command.ColumnModifications;
        if (command.EntityState != Microsoft.EntityFrameworkCore.EntityState.Modified
            || operations.Any(operation => operation.IsRead)
            || !operations.Any(operation => operation.IsWrite && GetFieldInfo(operation) is not null))
        {
            return base.AppendUpdateOperation(commandStringBuilder, command, commandPosition, out requiresTransaction);
        }

        var writes = operations.Where(operation => operation.IsWrite).ToArray();
        var conditions = operations.Where(operation => operation.IsCondition).ToArray();
        var assignments = new List<UpdateValue>();
        var structGroups = new Dictionary<string, List<(IColumnModification Modification, DuckDbStructFieldInfo Info)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var operation in writes)
        {
            if (GetFieldInfo(operation) is { } info)
            {
                if (!structGroups.TryGetValue(info.StructColumnName, out var group))
                {
                    group = [];
                    structGroups.Add(info.StructColumnName, group);
                    assignments.Add(new UpdateValue(info.StructColumnName, group));
                }

                group.Add((operation, info));
            }
            else
            {
                assignments.Add(new UpdateValue(operation.ColumnName, operation));
            }
        }

        var helper = Dependencies.SqlGenerationHelper;
        commandStringBuilder.Append("UPDATE ");
        helper.DelimitIdentifier(commandStringBuilder, command.TableName, command.Schema);
        commandStringBuilder.Append(" SET ");
        for (var index = 0; index < assignments.Count; index++)
        {
            if (index > 0) commandStringBuilder.Append(", ");
            assignments[index].AppendAssignment(commandStringBuilder, helper);
        }

        AppendWhereClause(commandStringBuilder, conditions);
        commandStringBuilder.AppendLine(helper.StatementTerminator);
        requiresTransaction = false;
        return ResultSetMapping.NoResults;
    }

    private static DuckDbStructFieldInfo? GetFieldInfo(IColumnModification modification)
        => modification.Property?.FindAnnotation(StructFieldAnnotation)?.Value as DuckDbStructFieldInfo;

    private static bool IsNullStructRoot(IReadOnlyList<(IColumnModification Modification, DuckDbStructFieldInfo Info)> fields)
        => fields.All(field => field.Modification.Entry is { } entry
            && ResolveRootComplexProperty(field.Modification.Property) is { } root
            && entry.GetCurrentValue(root) is null);

    private static IComplexProperty? ResolveRootComplexProperty(IProperty? property)
    {
        if (property?.DeclaringType is not IComplexType complexType)
        {
            return null;
        }

        var root = complexType.ComplexProperty;
        while (root.DeclaringType is IComplexType parent)
        {
            root = parent.ComplexProperty;
        }

        return root;
    }

    private static void AppendParameter(
        StringBuilder builder,
        Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper helper,
        IColumnModification modification)
    {
        var parameter = modification.ParameterName
            ?? throw new InvalidOperationException($"Column '{modification.ColumnName}' has no parameter name.");
        builder.Append(helper.GenerateParameterNamePlaceholder(parameter));
    }

    private sealed class InsertValue(string columnName, object value)
    {
        public string ColumnName { get; } = columnName;

        public void AppendValue(StringBuilder builder, Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper helper)
        {
            if (value is IColumnModification modification)
            {
                AppendParameter(builder, helper, modification);
                return;
            }

            var fields = (List<(IColumnModification Modification, DuckDbStructFieldInfo Info)>)value;
            if (IsNullStructRoot(fields))
            {
                builder.Append("NULL");
                return;
            }

            StructWriteNode.From(fields).AppendPackedValue(builder, helper);
        }

    }

    private sealed class UpdateValue(string columnName, object value)
    {
        public void AppendAssignment(StringBuilder builder, Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper helper)
        {
            helper.DelimitIdentifier(builder, columnName);
            builder.Append(" = ");
            if (value is IColumnModification modification)
            {
                AppendParameter(builder, helper, modification);
                return;
            }

            var fields = (List<(IColumnModification Modification, DuckDbStructFieldInfo Info)>)value;
            if (IsNullStructRoot(fields))
            {
                builder.Append("NULL");
                return;
            }

            StructWriteNode.From(fields).AppendUpdatedValue(builder, helper, helper.DelimitIdentifier(columnName));
        }
    }

    private sealed class StructWriteNode(string? name = null)
    {
        private readonly List<StructWriteNode> _children = [];
        private IColumnModification? _modification;

        private string? Name { get; } = name;

        public static StructWriteNode From(IEnumerable<(IColumnModification Modification, DuckDbStructFieldInfo Info)> fields)
        {
            var root = new StructWriteNode();
            foreach (var (modification, info) in fields)
            {
                var current = root;
                foreach (var pathPart in info.NestedFieldNames)
                {
                    current = current.GetOrAdd(pathPart);
                }

                var leaf = current.GetOrAdd(info.LeafFieldName);
                if (leaf._modification is not null || leaf._children.Count > 0)
                {
                    throw new InvalidOperationException($"DuckDB STRUCT field '{info.LeafFieldName}' appears more than once in one modification.");
                }

                leaf._modification = modification;
            }

            return root;
        }

        public void AppendPackedValue(StringBuilder builder, Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper helper)
        {
            builder.Append("struct_pack(");
            AppendNamedValues(builder, helper, isUpdate: false, currentExpression: null);
            builder.Append(")");
        }

        public void AppendUpdatedValue(
            StringBuilder builder,
            Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper helper,
            string currentExpression)
        {
            builder.Append("struct_update(").Append(currentExpression).Append(", ");
            AppendNamedValues(builder, helper, isUpdate: true, currentExpression);
            builder.Append(")");
        }

        private void AppendNamedValues(
            StringBuilder builder,
            Microsoft.EntityFrameworkCore.Storage.ISqlGenerationHelper helper,
            bool isUpdate,
            string? currentExpression)
        {
            for (var index = 0; index < _children.Count; index++)
            {
                if (index > 0) builder.Append(", ");
                var child = _children[index];
                helper.DelimitIdentifier(builder, child.Name!);
                builder.Append(" := ");
                if (child._modification is { } modification)
                {
                    AppendParameter(builder, helper, modification);
                }
                else if (isUpdate)
                {
                    var childExpression = currentExpression + "." + helper.DelimitIdentifier(child.Name!);
                    child.AppendUpdatedValue(builder, helper, childExpression);
                }
                else
                {
                    child.AppendPackedValue(builder, helper);
                }
            }
        }

        private StructWriteNode GetOrAdd(string name)
        {
            var existing = _children.FirstOrDefault(child => string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                if (existing._modification is not null)
                {
                    throw new InvalidOperationException($"DuckDB STRUCT field '{name}' is both a scalar and a nested field.");
                }

                return existing;
            }

            var created = new StructWriteNode(name);
            _children.Add(created);
            return created;
        }
    }
}
