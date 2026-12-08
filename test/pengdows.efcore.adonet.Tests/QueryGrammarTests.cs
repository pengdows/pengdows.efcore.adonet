using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.Tests;

/// <summary>Each query grammar part, written by the core for a dialect that chose it.</summary>
public class QueryGrammarTests
{
    private readonly FakeDatabase _db = new();

    private string Sql(IAdoNetDialect dialect, Func<ItemContext, IQueryable> query)
    {
        using var context = _db.Context(dialect);
        return query(context).ToQueryString().ReplaceLineEndings("\n");
    }

    // A paged subquery correlated by more than equality, joined per row: EF can't make it a plain join, so it is EF's CROSS
    // APPLY and OUTER APPLY.
    private static IQueryable FirstPartPerItem(ItemContext c)
        => c.Items.SelectMany(i => c.Parts.Where(p => p.Id > i.Id).OrderBy(p => p.Id).Take(1), (i, p) => new { i.Id, p.Label });

    private static IQueryable FirstPartPerItemOrNone(ItemContext c)
        => c.Items.SelectMany(
            i => c.Parts.Where(p => p.Id > i.Id).OrderBy(p => p.Id).Take(1).DefaultIfEmpty(), (i, p) => new { i.Id, p!.Label });

    [Fact]
    public void Correlated_joins_are_iso_lateral_joins()
    {
        Assert.Contains("CROSS JOIN LATERAL (", Sql(TestDialects.Ansi, FirstPartPerItem));
        Assert.Matches(@"LEFT JOIN LATERAL \([^;]*\) AS ""p0"" ON TRUE", Sql(TestDialects.Ansi, FirstPartPerItemOrNone));
        Assert.DoesNotContain("APPLY", Sql(TestDialects.Ansi, FirstPartPerItemOrNone));
    }

    [Fact]
    public void Correlated_joins_are_apply_where_the_dialect_says_so()
    {
        Assert.Contains("CROSS APPLY (", Sql(TestDialects.ApplyJoins, FirstPartPerItem));
        var outer = Sql(TestDialects.ApplyJoins, FirstPartPerItemOrNone);
        Assert.Contains("OUTER APPLY (", outer);
        Assert.DoesNotContain("ON TRUE", outer);
    }

    // Every item's collection is all parts, in a reversed order: EF applies the plain table, with nothing to correlate.
    private static IQueryable AllPartsPerItem(ItemContext c)
        => c.Items.OrderBy(i => i.Id).Select(i => c.Parts.OrderBy(p => p.Label).ThenByDescending(p => p.Id).Reverse().ToList());

    [Fact]
    public void A_plain_table_is_joined_without_lateral()
    {
        var sql = Sql(TestDialects.Ansi, AllPartsPerItem);

        Assert.Contains(@"LEFT JOIN ""Parts"" AS ""p"" ON TRUE", sql);
        Assert.DoesNotContain("LATERAL", sql);
        Assert.Contains(@"OUTER APPLY ""Parts"" AS ""p""", Sql(TestDialects.ApplyJoins, AllPartsPerItem));
    }

    [Fact]
    public void A_plain_table_is_joined_even_without_lateral_joins()
        => Assert.Contains(@"LEFT JOIN ""Parts"" AS ""p"" ON TRUE", Sql(TestDialects.NoLateralJoins, AllPartsPerItem));

    [Fact]
    public void Correlated_joins_fail_to_translate_without_lateral_joins()
    {
        // Its own type, so a caller (the specification suite's capability skip) can tell the refusal from a translation bug.
        var error = Assert.Throws<pengdows.efcore.adonet.Query.LateralJoinNotSupportedException>(
            () => Sql(TestDialects.NoLateralJoins, FirstPartPerItem));

        Assert.Contains("lateral join", error.Message);
        Assert.Contains("No lateral joins", error.Message);
    }

    // A DISTINCT subquery taken FIRST: a derived table inside the scalar subquery, and its WHERE reads the outer row.
    private static IQueryable FirstDistinctPartLabelPerItem(ItemContext c)
        => c.Items.Select(i => i.Parts.Distinct().OrderBy(p => p.Id).Select(p => p.Label).FirstOrDefault());

    // MariaDB's rule (it has no LATERAL, MDEV-19078): nothing inside a derived table may read a table outside it, at any
    // depth; a subquery that is not a FROM item still reads the outer row.
    [Fact]
    public void A_derived_table_reads_the_outer_row_where_the_database_allows_it()
        => Assert.Contains(@"WHERE ""i"".""Id"" = ""p"".""ItemId""", Sql(TestDialects.OuterReferencesInDerivedTables, FirstDistinctPartLabelPerItem));

    // The first of each group is EF's ROW_NUMBER() OVER (PARTITION BY ...): an ISO window function, which an older server
    // lacks; the query is refused by its own type, as a capability.
    private static IQueryable FirstPartOfEachGroup(ItemContext c)
        => c.Parts.GroupBy(p => p.ItemId).Select(g => g.OrderBy(p => p.Id).First());

    [Fact]
    public void A_window_function_is_written_where_the_database_has_them_and_refused_where_not()
    {
        Assert.Contains("ROW_NUMBER() OVER(PARTITION BY", Sql(TestDialects.OuterReferencesInDerivedTables, FirstPartOfEachGroup));

        var error = Assert.Throws<pengdows.efcore.adonet.Query.WindowFunctionNotSupportedException>(
            () => Sql(TestDialects.NoWindowFunctions, FirstPartOfEachGroup));

        Assert.Contains("No window functions", error.Message);
        Assert.DoesNotContain("ROW_NUMBER", Sql(TestDialects.NoWindowFunctions, c => c.Parts.Where(p => p.ItemId > 1)));
    }

    [Fact]
    public void A_derived_table_reading_the_outer_row_is_refused_where_the_database_has_none()
    {
        // Its own type, so a caller (the specification suite's capability skip) can tell the refusal from a translation bug.
        var error = Assert.Throws<pengdows.efcore.adonet.Query.OuterReferenceInDerivedTableNotSupportedException>(
            () => Sql(TestDialects.NoOuterReferencesInDerivedTables, FirstDistinctPartLabelPerItem));

        Assert.Contains("No outer references in derived tables", error.Message);

        // An inline collection of the outer row's columns is a VALUES table in FROM.
        Assert.Throws<pengdows.efcore.adonet.Query.OuterReferenceInDerivedTableNotSupportedException>(
            () => Sql(TestDialects.NoOuterReferencesInDerivedTables, c => c.Items.Select(i => new[] { i.Id, i.Version }.Max())));
        Assert.Contains("VALUES", Sql(TestDialects.OuterReferencesInDerivedTables, c => c.Items.Select(i => new[] { i.Id, i.Version }.Max())));
    }

    // SQLite reads an enclosing query's row from a derived table in a scalar subquery, so that shape is written, not refused.
    [Fact]
    public void A_correlated_derived_table_outside_a_set_operation_is_written_where_the_database_allows_it()
        => Assert.Contains(@"""i"".""Id"" = ""p"".""ItemId""", Sql(TestDialects.CorrelatedDerivedTablesOutsideSetOperations, FirstDistinctPartLabelPerItem));

    // Inside a set operation SQLite evaluates a correlated derived table once, not per outer row, so it is refused even then.
    [Fact]
    public void A_correlated_derived_table_inside_a_set_operation_is_refused_where_the_database_evaluates_it_once()
        => Assert.Throws<pengdows.efcore.adonet.Query.OuterReferenceInDerivedTableNotSupportedException>(
            () => Sql(TestDialects.CorrelatedDerivedTablesOutsideSetOperations,
                c => c.Items.Select(i => i.Parts.Distinct().OrderBy(p => p.Id).Select(p => p.Id).Union(i.Parts.Select(p => p.Id)).Count())));

    // A paged IN subquery is written as a derived table where the database can't page under IN (LimitInPredicateSubqueries):
    // reading the outer row inside it is then an outer reference in a derived table too (MariaDB's "Unknown column").
    private static IQueryable ItemsAmongTheirFirstTwoParts(ItemContext c)
        => c.Items.Where(i => c.Parts.Where(p => p.ItemId == i.Id).OrderBy(p => p.Id).Select(p => p.Id).Take(2).Contains(i.Version));

    [Fact]
    public void A_paged_in_subquery_reading_the_outer_row_is_refused_where_it_becomes_a_derived_table()
    {
        Assert.Throws<pengdows.efcore.adonet.Query.OuterReferenceInDerivedTableNotSupportedException>(
            () => Sql(TestDialects.NoOuterReferencesNorLimitInPredicates, ItemsAmongTheirFirstTwoParts));

        // Where IN takes the LIMIT itself, no derived table is written, so the outer row is read as usual.
        Assert.Contains("IN (", Sql(TestDialects.NoOuterReferencesInDerivedTables, ItemsAmongTheirFirstTwoParts));
    }

    [Fact]
    public void What_reads_the_outer_row_outside_a_derived_table_is_written_where_the_database_has_no_outer_references_in_them()
    {
        Assert.Contains("DISTINCT", Sql(TestDialects.NoOuterReferencesInDerivedTables, c => c.Parts.Select(p => p.Label).Distinct().Skip(1)));
        Assert.Contains("EXISTS", Sql(TestDialects.NoOuterReferencesInDerivedTables, c => c.Items.Where(i => c.Parts.Any(p => p.ItemId == i.Id))));
        Assert.Contains(
            @"WHERE ""i"".""Id"" = ""p"".""ItemId""",
            Sql(TestDialects.NoOuterReferencesInDerivedTables, c => c.Items.Select(i => i.Parts.OrderBy(p => p.Id).Select(p => p.Label).FirstOrDefault())));
    }

    [Fact]
    public void Operators_are_parenthesized_only_where_precedence_needs_it()
    {
        string Where(Func<ItemContext, IQueryable> query)
            => Sql(TestDialects.Ansi, query).Split("WHERE ")[1];

        Assert.Equal(@"""i"".""Version"" % 2 = 0", Sql(TestDialects.Functions, c => c.Items.Where(i => i.Version % 2 == 0)).Split("WHERE ")[1]);
        Assert.Equal(@"(""i"".""Version"" + 1) * 2 = 4", Where(c => c.Items.Where(i => (i.Version + 1) * 2 == 4)));
        Assert.Equal(@"CAST(""i"".""Version"" AS BIGINT) - (""i"".""Big"" - 1) = 0", Where(c => c.Items.Where(i => i.Version - (i.Big - 1) == 0)));
        Assert.Equal(@"COALESCE(""i"".""Name"", '') || 'x' = 'ax'", Where(c => c.Items.Where(i => i.Name + "x" == "ax")));
        Assert.Equal(@"""i"".""Version"" > 1 AND ""i"".""Big"" IN (1, 2)", Where(c => c.Items.Where(i => i.Version > 1 && (i.Big == 1 || i.Big == 2))));
        Assert.Equal(@"""i"".""Version"" > 1 AND (""i"".""Big"" = 1 OR ""i"".""Tiny"" = 2)",
            Where(c => c.Items.Where(i => i.Version > 1 && (i.Big == 1 || i.Tiny == 2))));
        Assert.Equal(@"-(""i"".""Version"" + 1) = 0", Where(c => c.Items.Where(i => -(i.Version + 1) == 0)));
        Assert.Equal(@"""i"".""Version"" / (""i"".""Version"" / 2) = 1", Where(c => c.Items.Where(i => i.Version / (i.Version / 2) == 1)));
        Assert.Equal(
            @"((""i"".""Version"" & 1) | 2) ^ 4 = 0",
            Sql(TestDialects.Functions, c => c.Items.Where(i => ((i.Version & 1 | 2) ^ 4) == 0)).Split("WHERE ")[1]);
        Assert.Equal(@"~(""i"".""Version"" + 1) = 0", Sql(TestDialects.Functions, c => c.Items.Where(i => ~(i.Version + 1) == 0)).Split("WHERE ")[1]);
        Assert.Equal(@"CAST(""i"".""Version"" AS BIGINT) * 2 = 4", Where(c => c.Items.Where(i => (long)i.Version * 2 == 4)));
        Assert.Equal(@"""i"".""Name"" COLLATE ""c"" = 'a'", Where(c => c.Items.Where(i => EF.Functions.Collate(i.Name, "c") == "a")));
        Assert.Equal(@"NOT (""i"".""Active"") AND ""i"".""Version"" <> 2 AND ""i"".""Name"" IS NULL",
            Where(c => c.Items.Where(i => !(i.Active || i.Version == 2) && i.Name == null)));
        Assert.Equal(@"""i"".""Name"" LIKE 'a%' AND ""i"".""Version"" = 1", Where(c => c.Items.Where(i => EF.Functions.Like(i.Name!, "a%") && i.Version == 1)));
        // At equal precedence EF keeps parentheses around a non-associative operator, or a different one; an associative
        // operator nested in itself needs none.
        Assert.Equal(
            @"""i"".""Version"" % (""i"".""Version"" % 3) = 0",
            Sql(TestDialects.Functions, c => c.Items.Where(i => i.Version % (i.Version % 3) == 0)).Split("WHERE ")[1]);
        Assert.Equal(@"MOD(""i"".""Version"", MOD(""i"".""Version"", 3)) = 0", Where(c => c.Items.Where(i => i.Version % (i.Version % 3) == 0)));
        Assert.Equal(@"(""i"".""Version"" - ""i"".""Tiny"") - 1 = 0", Where(c => c.Items.Where(i => i.Version - i.Tiny - 1 == 0)));
        Assert.Equal(@"""i"".""Version"" * ""i"".""Tiny"" * 2 = 0", Where(c => c.Items.Where(i => i.Version * (i.Tiny * 2) == 0)));
        Assert.Equal(@"""i"".""Version"" + ""i"".""Tiny"" + 2 = 0", Where(c => c.Items.Where(i => i.Version + (i.Tiny + 2) == 0)));
        Assert.Equal(@"(""i"".""Version"" / 2) * 3 = 0", Where(c => c.Items.Where(i => i.Version / 2 * 3 == 0)));
        Assert.Equal(@"""i"".""Name"" IS NOT NULL OR ""i"".""Flag"" IS NULL", Where(c => c.Items.Where(i => i.Name != null || i.Flag == null)));
    }

    [Fact]
    public void A_limited_in_subquery_goes_through_a_derived_table_where_the_dialect_needs_it()
    {
        IQueryable Query(ItemContext c)
            => c.Items.Where(i => c.Items.OrderBy(x => x.Id).Take(2).Select(x => x.Id).Contains(i.Id));

        var wrapped = Sql(TestDialects.NoLimitInSubqueryPredicates, Query).ReplaceLineEndings("\n");
        Assert.Matches(@"""i""\.""Id"" IN \(SELECT ""limited""\.""Id"" FROM \(\s*SELECT ""i0""\.""Id""[\s\S]*\) AS ""limited""\)", wrapped);
        Assert.DoesNotContain("limited", Sql(TestDialects.Ansi, Query));
        var schemaLess = new PartsDialect("No schemas", new PartsSql(limitInPredicateSubqueries: false, supportsSchemas: false));
        Assert.Matches(@"""i""\.""Id"" IN \(SELECT ""limited""\.""Id"" FROM \(", Sql(schemaLess, Query));
    }

    [Fact]
    public void A_nullable_in_subquery_can_be_written_as_exists()
    {
        var withIn = Sql(TestDialects.Ansi, c => c.Items.Where(i => !i.Parts.Select(p => p.Label).Contains("x")));
        var withExists = Sql(TestDialects.PreferExists, c => c.Items.Where(i => !i.Parts.Select(p => p.Label).Contains("x")));

        Assert.Contains("COALESCE", withIn);
        Assert.Contains("'x' IN (", withIn);
        Assert.Contains("WHERE NOT EXISTS (", withExists);
        Assert.DoesNotContain("COALESCE", withExists);
    }

    [Fact]
    public void Offset_fetch_writes_fetch_first_for_a_limit_alone()
    {
        var sql = Sql(TestDialects.Ansi, c => c.Items.OrderBy(i => i.Id).Take(3));

        Assert.Matches(@"FETCH FIRST @p\w* ROWS ONLY", sql);
        Assert.DoesNotContain("OFFSET", sql);
    }

    [Fact]
    public void Offset_fetch_writes_offset_alone()
    {
        var sql = Sql(TestDialects.Ansi, c => c.Items.OrderBy(i => i.Id).Skip(3));

        Assert.Matches(@"OFFSET @p\w* ROWS$", sql);
        Assert.DoesNotContain("FETCH", sql);
    }

    [Fact]
    public void Top_writes_top_for_a_limit_alone()
    {
        var sql = Sql(TestDialects.Top, c => c.Items.Take(3));

        Assert.Matches(@"(^|\n)SELECT TOP\(@p\w*\) ", sql);
        Assert.DoesNotContain("OFFSET", sql);
    }

    [Fact]
    public void Top_adds_an_ordering_only_when_an_offset_has_none()
    {
        var unordered = Sql(TestDialects.Top, c => c.Items.Skip(3));
        var ordered = Sql(TestDialects.Top, c => c.Items.OrderBy(i => i.Id).Skip(3).Take(2));

        Assert.Matches(@"ORDER BY \(SELECT 1\)\nOFFSET @p\w* ROWS$", unordered);
        Assert.DoesNotContain("(SELECT 1)", ordered);
        Assert.DoesNotContain("TOP", ordered);
        Assert.Matches(@"ORDER BY ""i"".""Id""\nOFFSET @p\w* ROWS FETCH NEXT @p\w* ROWS ONLY$", ordered);
    }

    [Fact]
    public void Top_uses_zero_top_instead_of_zero_fetch()
    {
        var sql = Sql(TestDialects.Top, c => c.Items.OrderBy(i => i.Id).Skip(3).Take(0));

        Assert.Contains("TOP(0)", sql);
        Assert.DoesNotContain("FETCH", sql);
    }

    [Fact]
    public void Limit_offset_writes_a_bare_offset_without_a_no_limit_value()
    {
        var sql = Sql(TestDialects.Limit, c => c.Items.OrderBy(i => i.Id).Skip(3));

        Assert.Matches(@"\nOFFSET @p\w*$", sql);
        Assert.DoesNotContain("LIMIT", sql);
    }

    [Fact]
    public void Limit_offset_writes_the_no_limit_value_for_an_offset_alone()
        => Assert.Matches(@"\nLIMIT -1\nOFFSET @p\w*$", Sql(TestDialects.LimitWithNoLimitValue, c => c.Items.OrderBy(i => i.Id).Skip(3)));

    [Fact]
    public void Limit_offset_writes_a_limit_alone()
    {
        var sql = Sql(TestDialects.Limit, c => c.Items.OrderBy(i => i.Id).Take(3));

        Assert.Matches(@"\nLIMIT @p\w*$", sql);
        Assert.DoesNotContain("OFFSET", sql);
    }

    [Fact]
    public void Literal_paging_inlines_values_and_varies_with_them()
    {
        var take = 3;
        var first = Sql(TestDialects.LiteralPaging, c => c.Items.OrderBy(i => i.Id).Take(take));
        take = 4;
        var second = Sql(TestDialects.LiteralPaging, c => c.Items.OrderBy(i => i.Id).Take(take));

        Assert.EndsWith("FETCH FIRST 3 ROWS ONLY", first);
        Assert.EndsWith("FETCH FIRST 4 ROWS ONLY", second);
    }

    [Fact]
    public void Native_booleans_are_used_as_predicates()
        => Assert.EndsWith("WHERE \"i\".\"Active\"", Sql(TestDialects.Ansi, c => c.Items.Where(i => i.Active)));

    [Fact]
    public void Bit_values_become_comparisons_where_a_predicate_is_needed()
    {
        Assert.EndsWith("WHERE \"i\".\"Active\" = 1", Sql(TestDialects.Bit, c => c.Items.Where(i => i.Active)));
        Assert.EndsWith("WHERE \"i\".\"Active\" = 0", Sql(TestDialects.Bit, c => c.Items.Where(i => !i.Active)));
        Assert.EndsWith(
            "WHERE \"i\".\"Active\" = 1 OR \"i\".\"Flag\" = 1",
            Sql(TestDialects.Bit, c => c.Items.Where(i => i.Active || i.Flag == true)));
    }

    [Fact]
    public void Every_comparison_used_as_a_bit_value_becomes_a_case()
    {
        string Projected(System.Linq.Expressions.Expression<Func<Item, bool>> comparison)
            => System.Text.RegularExpressions.Regex.Replace(Sql(TestDialects.Bit, c => c.Items.Select(comparison)).Split("FROM")[0], @"\s+", " ");

        Assert.Contains("CASE WHEN \"i\".\"Version\" > 1 THEN 1 ELSE 0 END", Projected(i => i.Version > 1));
        Assert.Contains("CASE WHEN \"i\".\"Version\" >= 1 THEN 1 ELSE 0 END", Projected(i => i.Version >= 1));
        Assert.Contains("CASE WHEN \"i\".\"Version\" < 1 THEN 1 ELSE 0 END", Projected(i => i.Version < 1));
        Assert.Contains("CASE WHEN \"i\".\"Version\" <= 1 THEN 1 ELSE 0 END", Projected(i => i.Version <= 1));
        Assert.Contains("CASE WHEN \"i\".\"Version\" <> 1 THEN 1 ELSE 0 END", Projected(i => i.Version != 1));
        Assert.Contains("CASE WHEN \"i\".\"Name\" IS NOT NULL THEN 1 ELSE 0 END", Projected(i => i.Name != null));
        Assert.Contains("CASE WHEN \"i\".\"Active\" = 1 AND \"i\".\"Version\" = 1 THEN 1 ELSE 0 END", Projected(i => i.Active && i.Version == 1));
    }

    [Fact]
    public void Constant_predicates_compare_integers()
    {
        Assert.EndsWith("WHERE 0 = 1", Sql(TestDialects.Bit, c => c.Items.Where(i => false)));
        Assert.EndsWith("WHERE 0 = 1", Sql(TestDialects.BitXor, c => c.Items.Where(i => i.Name == null && i.Name != null)));
    }

    [Fact]
    public void Bitwise_operators_compare_and_negate_bit_values_where_the_dialect_has_them()
    {
        Assert.Contains("SELECT ~\"i\".\"Active\"", Sql(TestDialects.BitXor, c => c.Items.Select(i => !i.Active)));
        Assert.Matches(@"SELECT ""i"".""Active"" \^ CASE", Sql(TestDialects.BitXor, c => c.Items.Select(i => i.Active != (i.Price > 5))));
        Assert.Matches(@"SELECT ~\(""i"".""Active"" \^ CASE", Sql(TestDialects.BitXor, c => c.Items.Select(i => i.Active == (i.Price > 5))));

        // Without them, a negation is a condition written as a value.
        Assert.Contains("WHEN \"i\".\"Active\" = 0 THEN 1", Sql(TestDialects.Bit, c => c.Items.Select(i => !i.Active)));
    }

    [Fact]
    public void Conditions_become_case_where_a_value_is_needed()
    {
        Assert.Contains(
            "CASE\n    WHEN \"i\".\"Price\" > 5.0 THEN 1\n    ELSE 0\nEND",
            Sql(TestDialects.Bit, c => c.Items.Select(i => i.Price > 5)));
        Assert.Contains(
            "CASE\n    WHEN \"i\".\"Name\" IS NULL THEN 1\n    ELSE 0\nEND",
            Sql(TestDialects.Bit, c => c.Items.Select(i => i.Name == null)));

        var ids = new[] { 1, 2 };
        Assert.Matches(@"CASE\n    WHEN ""i"".""Id"" IN \(", Sql(TestDialects.Bit, c => c.Items.Select(i => ids.Contains(i.Id))));
        Assert.Contains(
            "WHEN \"i\".\"Name\" LIKE 'a%'",
            Sql(TestDialects.Bit, c => c.Items.Select(i => EF.Functions.Like(i.Name!, "a%"))));
    }

    [Fact]
    public void Case_tests_are_predicates_and_case_results_are_values()
    {
        var sql = Sql(TestDialects.Bit, c => c.Items.Select(i => i.Active ? i.Price > 1 : i.Flag == true));

        Assert.Contains("WHEN \"i\".\"Active\" = 1 THEN CASE", sql);
    }

    [Fact]
    public void Orderings_are_values()
        => Assert.Contains(
            "ORDER BY CASE\n    WHEN \"i\".\"Price\" > 1.0 THEN 1\n    ELSE 0\nEND",
            Sql(TestDialects.Bit, c => c.Items.OrderBy(i => i.Price > 1)));

    [Fact]
    public void Exists_is_written_as_a_value()
        => Assert.Contains(
            "WHEN EXISTS (",
            Sql(TestDialects.Bit, c => c.Items.Select(i => i.Parts.Any())));

    [Fact]
    public void Join_predicates_are_converted_too()
    {
        Assert.Contains(
            "INNER JOIN \"Parts\" AS \"p\" ON \"i\".\"Id\" = \"p\".\"ItemId\"",
            Sql(TestDialects.Bit, c => c.Items.Join(c.Parts, i => i.Id, p => p.ItemId, (i, p) => new { i.Name, p.Label })));
        Assert.Contains(
            "LEFT JOIN \"Parts\" AS \"p\" ON \"i\".\"Id\" = \"p\".\"ItemId\"",
            Sql(TestDialects.Bit, c => c.Items.LeftJoin(c.Parts, i => i.Id, p => p.ItemId, (i, p) => new { i.Name, p!.Label })));
        // A right join is written as a left join of the operands swapped, so the left side's filter can't drop its rows.
        Assert.Contains(
            "LEFT JOIN \"Items\" AS \"i\" ON \"p\".\"ItemId\" = \"i\".\"Id\"",
            Sql(TestDialects.Bit, c => c.Items.RightJoin(c.Parts, i => i.Id, p => p.ItemId, (i, p) => new { i!.Name, p.Label })));
    }

    [Fact]
    public void Long_count_uses_the_dialects_function()
    {
        Assert.Contains("COUNT_BIG(*)", Sql(TestDialects.Bit, c => c.Items.GroupBy(i => i.Name).Select(g => g.LongCount())));
        Assert.DoesNotContain("COUNT_BIG", Sql(TestDialects.Bit, c => c.Items.GroupBy(i => i.Name).Select(g => g.Count())));
        Assert.Contains("COUNT(*)", Sql(TestDialects.Ansi, c => c.Items.GroupBy(i => i.Name).Select(g => g.LongCount())));
    }

    [Fact]
    public void Parameters_use_the_dialects_marker()
    {
        var name = "x";

        Assert.EndsWith("WHERE \"i\".\"Name\" = :name", Sql(TestDialects.ColonParameters, c => c.Items.Where(i => i.Name == name)));
    }
}
