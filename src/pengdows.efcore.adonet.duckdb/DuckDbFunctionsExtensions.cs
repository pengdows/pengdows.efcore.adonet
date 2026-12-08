using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;

namespace pengdows.efcore.adonet.duckdb;

/// <summary>DuckDB-specific functions for use in LINQ queries.</summary>
public static class DuckDbFunctionsExtensions
{
    /// <summary>Compares two tuple values lexicographically using greater-than semantics.</summary>
    public static bool GreaterThan(this DbFunctions _, System.Runtime.CompilerServices.ITuple left, System.Runtime.CompilerServices.ITuple right)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <summary>Compares two tuple values lexicographically using less-than semantics.</summary>
    public static bool LessThan(this DbFunctions _, System.Runtime.CompilerServices.ITuple left, System.Runtime.CompilerServices.ITuple right)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <summary>Compares two tuple values lexicographically using greater-than-or-equal semantics.</summary>
    public static bool GreaterThanOrEqual(this DbFunctions _, System.Runtime.CompilerServices.ITuple left, System.Runtime.CompilerServices.ITuple right)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <summary>Compares two tuple values lexicographically using less-than-or-equal semantics.</summary>
    public static bool LessThanOrEqual(this DbFunctions _, System.Runtime.CompilerServices.ITuple left, System.Runtime.CompilerServices.ITuple right)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <summary>Returns the one-based part of <paramref name="value"/> separated by <paramref name="separator"/>.</summary>
    /// <remarks>Index zero returns an empty string, matching DuckDB's <c>split_part</c> function.</remarks>
    public static string SplitPart(this DbFunctions _, string value, string separator, int index)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <summary>Returns the sample standard deviation of the values in a group.</summary>
    public static double? StandardDeviationSample(this DbFunctions _, IEnumerable<int> values)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <inheritdoc cref="StandardDeviationSample(DbFunctions, IEnumerable{int})" />
    public static double? StandardDeviationSample(this DbFunctions _, IEnumerable<long> values)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <inheritdoc cref="StandardDeviationSample(DbFunctions, IEnumerable{int})" />
    public static double? StandardDeviationSample(this DbFunctions _, IEnumerable<float> values)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <inheritdoc cref="StandardDeviationSample(DbFunctions, IEnumerable{int})" />
    public static double? StandardDeviationSample(this DbFunctions _, IEnumerable<double> values)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

    /// <inheritdoc cref="StandardDeviationSample(DbFunctions, IEnumerable{int})" />
    public static double? StandardDeviationSample(this DbFunctions _, IEnumerable<decimal> values)
        => throw new InvalidOperationException("This method can only be used in an Entity Framework Core query.");

}
