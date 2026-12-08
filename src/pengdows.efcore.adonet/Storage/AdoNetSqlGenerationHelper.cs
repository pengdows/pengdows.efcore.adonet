using System.Text;
using Microsoft.EntityFrameworkCore.Storage;

namespace pengdows.efcore.adonet.Storage;

internal class AdoNetSqlGenerationHelper(RelationalSqlGenerationHelperDependencies dependencies, IAdoNetDialect dialect)
    : RelationalSqlGenerationHelper(dependencies)
{
    private ISqlDialect Sql => dialect.Sql;

    public override string StartTransactionStatement => Sql.StartTransactionStatement;

    // Name given to DbParameter.ParameterName.
    public override string GenerateParameterName(string name)
        => Sql.ParameterNameIncludesMarker
            ? GenerateParameterNamePlaceholder(name)
            : (name.StartsWith(Sql.ParameterMarker, StringComparison.Ordinal) ? name[Sql.ParameterMarker.Length..] : name);

    public override void GenerateParameterName(StringBuilder builder, string name)
        => builder.Append(GenerateParameterName(name));

    // Reference to the parameter inside the SQL text.
    public override string GenerateParameterNamePlaceholder(string name)
        => name.StartsWith(Sql.ParameterMarker, StringComparison.Ordinal) ? name : Sql.ParameterMarker + name;

    public override void GenerateParameterNamePlaceholder(StringBuilder builder, string name)
        => builder.Append(GenerateParameterNamePlaceholder(name));

    // A JSON path member is bare when it reads as an identifier (a letter or underscore, then letters, digits and underscores):
    // EF's own helper would also leave a leading digit bare, which no database's path grammar reads as a member name.
    public override string DelimitJsonPathElement(string pathElement)
        => IsBareJsonPathMember(pathElement) ? pathElement : $"\"{EscapeJsonPathElement(pathElement)}\"";

    private static bool IsBareJsonPathMember(string name)
        => (name.Length > 0)
            && (char.IsAsciiLetter(name[0]) || (name[0] == '_'))
            && name.All(c => char.IsAsciiLetterOrDigit(c) || (c == '_'));

    public override string EscapeIdentifier(string identifier)
        => identifier.Replace(Sql.IdentifierQuoteSuffix, Sql.IdentifierQuoteSuffix + Sql.IdentifierQuoteSuffix);

    public override void EscapeIdentifier(StringBuilder builder, string identifier)
        => builder.Append(EscapeIdentifier(identifier));

    public override string DelimitIdentifier(string identifier)
        => Sql.RequiresQuoting(identifier)
            ? Sql.IdentifierQuotePrefix + EscapeIdentifier(identifier) + Sql.IdentifierQuoteSuffix
            : identifier;

    public override void DelimitIdentifier(StringBuilder builder, string identifier)
        => builder.Append(DelimitIdentifier(identifier));

    public override string DelimitIdentifier(string name, string? schema)
    {
        if (schema is null)
        {
            return DelimitIdentifier(name);
        }

        if (Sql.SupportsSchemas)
        {
            return DelimitIdentifier(schema) + "." + DelimitIdentifier(name);
        }

        return Sql.SchemaMappingBehavior switch
        {
            SchemaMappingBehavior.Ignore => DelimitIdentifier(name),
            SchemaMappingBehavior.Throw => throw UnsupportedSchema(schema, name),
            SchemaMappingBehavior.Translate => DelimitIdentifier(Sql.TranslateSchemaName(schema, name)),
            _ => throw new InvalidOperationException($"Dialect '{dialect.Name}' has invalid schema mapping behavior.")
        };
    }

    public override void DelimitIdentifier(StringBuilder builder, string name, string? schema)
        => builder.Append(DelimitIdentifier(name, schema));

    private InvalidOperationException UnsupportedSchema(string schema, string name)
        => new($"Dialect '{dialect.Name}' does not support schemas, but object '{schema}.{name}' specifies one.");
}
