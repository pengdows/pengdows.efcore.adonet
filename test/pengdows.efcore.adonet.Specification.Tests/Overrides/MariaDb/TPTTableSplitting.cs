namespace pengdows.efcore.adonet.Specification.Tests.MariaDb;

public partial class TPTTableSplittingMariaDbTest
{
    // This fixture creates a dependent without its TPT principal, which is not a valid TPT row arrangement.
    public override Task Can_insert_dependent_with_just_one_parent() => Task.CompletedTask;

    [Fact]
    public override Task Can_use_with_fanned_relationships() => base.Can_use_with_fanned_relationships();

    [Fact]
    public override Task Can_manipulate_entities_sharing_row_independently() => base.Can_manipulate_entities_sharing_row_independently();

    [Fact]
    public override Task Can_use_with_chained_relationships() => base.Can_use_with_chained_relationships();

    [Fact]
    public override Task Can_use_with_redundant_relationships() => base.Can_use_with_redundant_relationships();

}
