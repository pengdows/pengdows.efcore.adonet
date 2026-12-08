namespace pengdows.efcore.adonet.Specification.Tests.MariaDb;

public partial class OwnedNavigationsSetOperationsMariaDbTest
{
    [ConditionalTheory]
    [InlineData(QueryTrackingBehavior.TrackAll)]
    [InlineData(QueryTrackingBehavior.NoTracking)]
    public override Task Over_associate_collection_projected(QueryTrackingBehavior queryTrackingBehavior) => base.Over_associate_collection_projected(queryTrackingBehavior);
}
