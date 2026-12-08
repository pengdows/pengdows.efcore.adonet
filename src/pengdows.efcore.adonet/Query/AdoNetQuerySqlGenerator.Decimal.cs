using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace pengdows.efcore.adonet.Query;

public partial class AdoNetQuerySqlGenerator
{
    private bool TryWriteDecimalUnary(SqlUnaryExpression expression)
    {
        if ((expression.OperatorType != ExpressionType.Negate)
            || !IsOfType(expression.Operand, typeof(decimal))
            || dialect.Functions.DecimalNegate is not { } template)
        {
            return false;
        }

        SqlTemplate.Write(template, [expression.Operand], s => Sql.Append(s), VisitOperand);
        return true;
    }

    private bool TryWriteDecimalBinary(SqlBinaryExpression expression)
    {
        // SQLite stores values of this magnitude exactly as signed INTEGER; a decimal/REAL comparison literal rounds
        // values above 2^53 and makes an otherwise exact ulong equality miss.
        if (expression.Left.Type == typeof(ulong) || expression.Right.Type == typeof(ulong))
        {
            return false;
        }

        var hasDecimalOperand = IsOfType(expression.Left, typeof(decimal)) || IsOfType(expression.Right, typeof(decimal));
        if (!hasDecimalOperand)
        {
            return false;
        }

        var arithmeticTemplate = expression.OperatorType switch
        {
            ExpressionType.Add => dialect.Functions.DecimalAdd,
            ExpressionType.Subtract => dialect.Functions.DecimalSubtract,
            ExpressionType.Multiply => dialect.Functions.DecimalMultiply,
            ExpressionType.Divide => dialect.Functions.DecimalDivide,
            ExpressionType.Modulo => dialect.Functions.DecimalModulo,
            _ => null
        };
        if (arithmeticTemplate is not null)
        {
            SqlTemplate.Write(arithmeticTemplate, [expression.Left, expression.Right], s => Sql.Append(s), VisitOperand);
            return true;
        }

        if ((expression.OperatorType is not (ExpressionType.LessThan or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan
                or ExpressionType.GreaterThanOrEqual or ExpressionType.Equal or ExpressionType.NotEqual))
            || (dialect.Functions.DecimalCompare is not { } comparisonTemplate))
        {
            return false;
        }

        SqlTemplate.Write(comparisonTemplate, [expression.Left, expression.Right], s => Sql.Append(s), VisitOperand);
        Sql.Append(expression.OperatorType switch
        {
            ExpressionType.LessThan => " < 0",
            ExpressionType.LessThanOrEqual => " <= 0",
            ExpressionType.GreaterThan => " > 0",
            ExpressionType.GreaterThanOrEqual => " >= 0",
            ExpressionType.Equal => " = 0",
            ExpressionType.NotEqual => " <> 0",
            _ => throw new InvalidOperationException("Unexpected decimal comparison operator.")
        });
        return true;
    }

    private bool TryWriteDecimalOrdering(OrderingExpression expression)
    {
        if ((dialect.Functions.DecimalCollation is not { } collation)
            || !IsOfType(expression.Expression, typeof(decimal)))
        {
            return false;
        }

        Visit(expression.Expression);
        Sql.Append(" COLLATE ").Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(collation));
        if (!expression.IsAscending)
        {
            Sql.Append(" DESC");
        }

        return true;
    }

    private bool TryWriteDecimalAggregate(SqlFunctionExpression expression)
    {
        if (expression is not { IsBuiltIn: true, Instance: null, Arguments: [var argument] }
            || !IsOfType(argument, typeof(decimal)))
        {
            return false;
        }

        var template = expression.Name.ToUpperInvariant() switch
        {
            "SUM" => dialect.Functions.DecimalSum,
            "AVG" => dialect.Functions.DecimalAverage,
            "MIN" => dialect.Functions.DecimalMinimum,
            "MAX" => dialect.Functions.DecimalMaximum,
            _ => null
        };
        if (template is null)
        {
            return false;
        }

        SqlTemplate.Write(template, [argument], s => Sql.Append(s), value => Visit(value));
        return true;
    }
}
