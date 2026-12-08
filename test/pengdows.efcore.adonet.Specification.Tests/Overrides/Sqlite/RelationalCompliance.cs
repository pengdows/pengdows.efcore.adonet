using Microsoft.EntityFrameworkCore.Diagnostics;
using pengdows.efcore.adonet.sqlite;
using pengdows.efcore.adonet.Infrastructure;
using pengdows.efcore.adonet.Diagnostics;

namespace pengdows.efcore.adonet.Specification.Tests.Sqlite
{

public partial class RelationalComplianceSqliteTest
{
    protected override ICollection<Type> IgnoredTestBases { get; } =
    [
        typeof(Microsoft.EntityFrameworkCore.Query.FromSqlSprocQueryTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Query.SqlExecutorTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Query.UdfDbFunctionTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Query.TPCRelationshipsQueryTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Update.StoredProcedureUpdateTestBase),
        typeof(Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsProjectionTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations.OwnedNavigationsProjectionRelationalTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson.OwnedJsonProjectionRelationalTestBase<>),
        typeof(Microsoft.EntityFrameworkCore.Query.Associations.OwnedTableSplitting.OwnedTableSplittingProjectionRelationalTestBase<>)
    ];
}

public class ConferencePlannerSqliteTest(
    ConferencePlannerSqliteTest.AdoNetFixture fixture)
    : Microsoft.EntityFrameworkCore.ConferencePlannerTestBase<ConferencePlannerSqliteTest.AdoNetFixture>(fixture)
{
    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    public class AdoNetFixture : ConferencePlannerFixtureBase
    {
        protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;
    }
}

public class FieldMappingSqliteTest
{
    public abstract class FieldMappingSqliteTestBase<TFixture>(TFixture fixture) : FieldMappingTestBase<TFixture>(fixture)
        where TFixture : FieldMappingSqliteTestBase<TFixture>.FieldMappingSqliteFixtureBase, new()
    {
        protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
            => facade.UseTransaction(transaction.GetDbTransaction());

        public abstract class FieldMappingSqliteFixtureBase : FieldMappingFixtureBase
        {
            protected override ITestStoreFactory TestStoreFactory
                => AdoNetTestStoreFactory<SqliteHost>.Instance;
        }
    }

    public class DefaultMappingTest(DefaultMappingTest.DefaultMappingFixture fixture)
        : FieldMappingSqliteTestBase<DefaultMappingTest.DefaultMappingFixture>(fixture)
    {
        public class DefaultMappingFixture : FieldMappingSqliteFixtureBase;
    }

    public class EnforceFieldTest(EnforceFieldTest.EnforceFieldFixture fixture)
        : FieldMappingSqliteTestBase<EnforceFieldTest.EnforceFieldFixture>(fixture)
    {
        public class EnforceFieldFixture : FieldMappingSqliteFixtureBase
        {
            protected override string StoreName
                => "FieldMappingEnforceFieldTest";

            protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            {
                modelBuilder.UsePropertyAccessMode(PropertyAccessMode.Field);
                base.OnModelCreating(modelBuilder, context);
            }
        }
    }

    public class EnforceFieldForQueryTest(EnforceFieldForQueryTest.EnforceFieldForQueryFixture fixture)
        : FieldMappingSqliteTestBase<EnforceFieldForQueryTest.EnforceFieldForQueryFixture>(fixture)
    {
        public class EnforceFieldForQueryFixture : FieldMappingSqliteFixtureBase
        {
            protected override string StoreName
                => "FieldMappingFieldQueryTest";

            protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            {
                modelBuilder.UsePropertyAccessMode(PropertyAccessMode.FieldDuringConstruction);
                base.OnModelCreating(modelBuilder, context);
            }
        }
    }

    public class EnforcePropertyTest(EnforcePropertyTest.EnforcePropertyFixture fixture)
        : FieldMappingSqliteTestBase<EnforcePropertyTest.EnforcePropertyFixture>(fixture)
    {
        // Cannot force property access when properties missing getter/setter
        public override void Simple_query_read_only_props(bool tracking)
        {
        }

        public override void Include_collection_read_only_props(bool tracking)
        {
        }

        public override void Include_reference_read_only_props(bool tracking)
        {
        }

        public override void Load_collection_read_only_props()
        {
        }

        public override void Load_reference_read_only_props()
        {
        }

        public override void Query_with_conditional_constant_read_only_props(bool tracking)
        {
        }

        public override void Query_with_conditional_param_read_only_props(bool tracking)
        {
        }

        public override void Projection_read_only_props(bool tracking)
        {
        }

        public override Task Update_read_only_props()
            => Task.CompletedTask;

        public override void Simple_query_read_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Include_collection_read_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Include_reference_read_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Load_collection_read_only_props_with_named_fields()
        {
        }

        public override void Load_reference_read_only_props_with_named_fields()
        {
        }

        public override void Query_with_conditional_constant_read_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Query_with_conditional_param_read_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Projection_read_only_props_with_named_fields(bool tracking)
        {
        }

        public override Task Update_read_only_props_with_named_fields()
            => Task.CompletedTask;

        public override void Simple_query_write_only_props(bool tracking)
        {
        }

        public override void Include_collection_write_only_props(bool tracking)
        {
        }

        public override void Include_reference_write_only_props(bool tracking)
        {
        }

        public override void Load_collection_write_only_props()
        {
        }

        public override void Load_reference_write_only_props()
        {
        }

        public override void Query_with_conditional_constant_write_only_props(bool tracking)
        {
        }

        public override void Query_with_conditional_param_write_only_props(bool tracking)
        {
        }

        public override void Projection_write_only_props(bool tracking)
        {
        }

        public override Task Update_write_only_props()
            => Task.CompletedTask;

        public override void Simple_query_write_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Include_collection_write_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Include_reference_write_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Load_collection_write_only_props_with_named_fields()
        {
        }

        public override void Load_reference_write_only_props_with_named_fields()
        {
        }

        public override void Query_with_conditional_constant_write_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Query_with_conditional_param_write_only_props_with_named_fields(bool tracking)
        {
        }

        public override void Projection_write_only_props_with_named_fields(bool tracking)
        {
        }

        public override Task Update_write_only_props_with_named_fields()
            => Task.CompletedTask;

        public override void Simple_query_fields_only(bool tracking)
        {
        }

        public override void Include_collection_fields_only(bool tracking)
        {
        }

        public override void Include_reference_fields_only(bool tracking)
        {
        }

        public override void Load_collection_fields_only()
        {
        }

        public override void Load_reference_fields_only()
        {
        }

        public override void Query_with_conditional_constant_fields_only(bool tracking)
        {
        }

        public override void Query_with_conditional_param_fields_only(bool tracking)
        {
        }

        public override void Projection_fields_only(bool tracking)
        {
        }

        public override Task Update_fields_only()
            => Task.CompletedTask;

        public override void Simple_query_fields_only_for_navs_too(bool tracking)
        {
        }

        public override void Include_collection_fields_only_for_navs_too(bool tracking)
        {
        }

        public override void Include_reference_fields_only_only_for_navs_too(bool tracking)
        {
        }

        public override void Load_collection_fields_only_only_for_navs_too()
        {
        }

        public override void Load_reference_fields_only_only_for_navs_too()
        {
        }

        public override void Query_with_conditional_constant_fields_only_only_for_navs_too(bool tracking)
        {
        }

        public override void Query_with_conditional_param_fields_only_only_for_navs_too(bool tracking)
        {
        }

        public override void Projection_fields_only_only_for_navs_too(bool tracking)
        {
        }

        public override Task Update_fields_only_only_for_navs_too()
            => Task.CompletedTask;

        public override void Include_collection_full_props(bool tracking)
        {
        }

        public override void Include_reference_full_props(bool tracking)
        {
        }

        public override void Load_collection_full_props()
        {
        }

        public override void Load_reference_full_props()
        {
        }

        public override Task Update_full_props()
            => Task.CompletedTask;

        public override void Simple_query_props_with_IReadOnlyCollection(bool tracking)
        {
        }

        public override void Include_collection_props_with_IReadOnlyCollection(bool tracking)
        {
        }

        public override void Include_reference_props_with_IReadOnlyCollection(bool tracking)
        {
        }

        public override void Load_collection_props_with_IReadOnlyCollection()
        {
        }

        public override void Load_reference_props_with_IReadOnlyCollection()
        {
        }

        public override void Query_with_conditional_constant_props_with_IReadOnlyCollection(bool tracking)
        {
        }

        public override void Query_with_conditional_param_props_with_IReadOnlyCollection(bool tracking)
        {
        }

        public override void Projection_props_with_IReadOnlyCollection(bool tracking)
        {
        }

        public override Task Update_props_with_IReadOnlyCollection()
            => Task.CompletedTask;

        public class EnforcePropertyFixture : FieldMappingSqliteFixtureBase
        {
            protected override string StoreName
                => "FieldMappingEnforcePropertyTest";

            protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            {
                modelBuilder.UsePropertyAccessMode(PropertyAccessMode.Property);
                base.OnModelCreating(modelBuilder, context);
            }
        }
    }
}

public class LoggingSqliteTest : Microsoft.EntityFrameworkCore.LoggingRelationalTestBase<AdoNetDbContextOptionsBuilder, AdoNetOptionsExtension>
{
    protected override DbContextOptionsBuilder CreateOptionsBuilder(IServiceCollection services,
        Action<RelationalDbContextOptionsBuilder<AdoNetDbContextOptionsBuilder, AdoNetOptionsExtension>>? relationalAction)
        => new DbContextOptionsBuilder()
            .UseInternalServiceProvider(services.AddEntityFrameworkAdoNet(pengdows.efcore.adonet.sqlite.SqliteDialect.Instance).BuildServiceProvider(validateScopes: true))
            .UseSqlite("Data Source=LoggingSqliteTest.db", relationalAction);

    protected override TestLogger CreateTestLogger() => new TestLogger<AdoNetLoggingDefinitions>();
    protected override string ProviderName => "pengdows.efcore.adonet.sqlite";
    protected override string ProviderVersion => typeof(AdoNetOptionsExtension).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
}

public class ModelBuilding101SqliteTest : Microsoft.EntityFrameworkCore.ModelBuilding101RelationalTestBase
{
    protected override DbContextOptionsBuilder ConfigureContext(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlite();
}

public class TwoDatabasesSqliteTest(TwoDatabasesSqliteTest.AdoNetFixture fixture)
    : Microsoft.EntityFrameworkCore.TwoDatabasesTestBase(fixture), IClassFixture<TwoDatabasesSqliteTest.AdoNetFixture>
{
    protected new AdoNetFixture Fixture => (AdoNetFixture)base.Fixture;

    protected override DbContextOptionsBuilder CreateTestOptions(DbContextOptionsBuilder builder, bool withConnectionString = false, bool withNullConnectionString = false)
        => withConnectionString
            ? withNullConnectionString ? builder.UseSqlite((string?)null) : builder.UseSqlite(DummyConnectionString)
            : builder.UseSqlite();

    protected override TwoDatabasesWithDataContext CreateBackingContext(string databaseName)
        => new(Fixture.CreateOptions(AdoNetTestStoreFactory<SqliteHost>.Instance.Create(databaseName)));

    protected override string DummyConnectionString => "DataSource=DummyDatabase";

    public class AdoNetFixture : ServiceProviderFixtureBase
    {
        protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;
    }
}

public class OperatorsProceduralSqliteTest(NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.Query.OperatorsProceduralQueryTestBase(fixture)
{
    protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;
}

public class MaterializationInterceptionSqliteTest(NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.MaterializationInterceptionTestBase<MaterializationInterceptionSqliteTest.AdoNetLibraryContext>(fixture)
{
    public override async Task Intercept_query_materialization_with_owned_types_projecting_collection(bool async, bool usePooling)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => base.Intercept_query_materialization_with_owned_types_projecting_collection(async, usePooling));
        Assert.NotNull(exception.Message);
    }

    protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;

    public class AdoNetLibraryContext(DbContextOptions options) : Microsoft.EntityFrameworkCore.SingletonInterceptorsTestBase<AdoNetLibraryContext>.LibraryContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Microsoft.EntityFrameworkCore.SingletonInterceptorsTestBase<AdoNetLibraryContext>.TestEntity30244>()
                .OwnsMany(entity => entity.Settings, builder => builder.ToJson());
        }
    }
}

public class OptimisticConcurrencySqliteTest(OptimisticConcurrencySqliteTest.F1Fixture fixture) : OptimisticConcurrencySqliteTestBase<OptimisticConcurrencySqliteTest.F1Fixture, byte[]>(fixture)
{
    public class F1Fixture : F1RelationalFixture<byte[]>
    {
        protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;
        public override TestHelpers TestHelpers => AdoNetTestHelpers<SqliteHost>.Instance;
    }
}

public abstract class OptimisticConcurrencySqliteTestBase<TFixture, TRowVersion>(TFixture fixture)
    : Microsoft.EntityFrameworkCore.OptimisticConcurrencyRelationalTestBase<TFixture, TRowVersion>(fixture)
    where TFixture : F1RelationalFixture<TRowVersion>, new()
{
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Simple_concurrency_exception_can_be_resolved_with_store_values() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Simple_concurrency_exception_can_be_resolved_with_client_values() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Simple_concurrency_exception_can_be_resolved_with_new_values() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Simple_concurrency_exception_can_be_resolved_with_store_values_using_equivalent_of_accept_changes() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Simple_concurrency_exception_can_be_resolved_with_store_values_using_Reload() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Updating_then_deleting_the_same_entity_results_in_DbUpdateConcurrencyException() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Updating_then_deleting_the_same_entity_results_in_DbUpdateConcurrencyException_which_can_be_resolved_with_store_values() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Change_in_independent_association_after_change_in_different_concurrency_token_results_in_independent_association_exception() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Change_in_independent_association_results_in_independent_association_exception() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Two_concurrency_issues_in_one_to_many_related_entities_can_be_handled_by_dealing_with_dependent_first() => Task.CompletedTask;
    [Fact(Skip = "SQLite does not support the offline-lock test cases covered by EF Core's SQLite suite")]
    public override Task Two_concurrency_issues_in_one_to_one_related_entities_can_be_handled_by_dealing_with_dependent_first() => Task.CompletedTask;

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());
}

public class SingletonInterceptorsSqliteTest(NonSharedFixture fixture)
    : Microsoft.EntityFrameworkCore.SingletonInterceptorsTestBase<SingletonInterceptorsSqliteTest.SqliteLibraryContext>(fixture)
{
    public class SqliteLibraryContext(DbContextOptions options) : LibraryContext(options);
    protected override string StoreName => "SingletonInterceptors";
    protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;
}

public abstract class TypeSqliteTestBase<T, TFixture>(TFixture fixture, ITestOutputHelper testOutputHelper)
    : Microsoft.EntityFrameworkCore.Types.RelationalTypeTestBase<T, TFixture>(fixture, testOutputHelper)
    where TFixture : Microsoft.EntityFrameworkCore.Types.RelationalTypeFixtureBase<T>
    where T : notnull
{
}

public abstract class RelationalTypeFixtureBase<T> : Microsoft.EntityFrameworkCore.Types.RelationalTypeFixtureBase<T>
    where T : notnull
{
    protected override ITestStoreFactory TestStoreFactory => AdoNetTestStoreFactory<SqliteHost>.Instance;
}

    namespace Numeric
    {
    public class ByteTypeTest(ByteTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<byte, ByteTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<byte> { public override byte Value => byte.MinValue; public override byte OtherValue => byte.MaxValue; }
    }
    public class IntTypeTest(IntTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<int, IntTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<int> { public override int Value => int.MinValue; public override int OtherValue => int.MaxValue; }
    }
    public class LongTypeTest(LongTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<long, LongTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<long> { public override long Value => long.MinValue; public override long OtherValue => long.MaxValue; }
    }
    public class DecimalTypeTest(DecimalTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<decimal, DecimalTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<decimal> { public override decimal Value => 30.5m; public override decimal OtherValue => 30m; }
    }
    public class DoubleTypeTest(DoubleTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<double, DoubleTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<double> { public override double Value => 30.5d; public override double OtherValue => 30d; }
    }
    public class FloatTypeTest(FloatTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<float, FloatTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<float> { public override float Value => 30.5f; public override float OtherValue => 30f; }
    }
}

    namespace Temporal
    {
    public class DateTimeTypeTest(DateTimeTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<DateTime, DateTimeTypeTest.Fixture>(fixture, output)
    {
        public override async Task ExecuteUpdate_within_json_to_nonjson_column() => await Assert.ThrowsAsync<InvalidOperationException>(base.ExecuteUpdate_within_json_to_nonjson_column);
        public class Fixture : RelationalTypeFixtureBase<DateTime> { public override DateTime Value => new(2020,1,5,12,30,45); public override DateTime OtherValue => new(2022,5,3,0,0,0); }
    }
    public class DateTimeOffsetTypeTest(DateTimeOffsetTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<DateTimeOffset, DateTimeOffsetTypeTest.Fixture>(fixture, output)
    {
        public override async Task ExecuteUpdate_within_json_to_nonjson_column() => await Assert.ThrowsAsync<InvalidOperationException>(base.ExecuteUpdate_within_json_to_nonjson_column);
        public class Fixture : RelationalTypeFixtureBase<DateTimeOffset> { public override DateTimeOffset Value => new(2020,1,5,12,30,45,TimeSpan.FromHours(2)); public override DateTimeOffset OtherValue => new(2020,1,5,12,30,45,TimeSpan.FromHours(3)); }
    }
    public class DateOnlyTypeTest(DateOnlyTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<DateOnly, DateOnlyTypeTest.Fixture>(fixture, output)
    {
        public override async Task ExecuteUpdate_within_json_to_nonjson_column() => await Assert.ThrowsAsync<InvalidOperationException>(base.ExecuteUpdate_within_json_to_nonjson_column);
        public class Fixture : RelationalTypeFixtureBase<DateOnly> { public override DateOnly Value => new(2020,1,5); public override DateOnly OtherValue => new(2022,5,3); }
    }
    public class TimeOnlyTypeTest(TimeOnlyTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<TimeOnly, TimeOnlyTypeTest.Fixture>(fixture, output)
    {
        public override async Task ExecuteUpdate_within_json_to_nonjson_column() => await Assert.ThrowsAsync<InvalidOperationException>(base.ExecuteUpdate_within_json_to_nonjson_column);
        public class Fixture : RelationalTypeFixtureBase<TimeOnly> { public override TimeOnly Value => new(12,30,45); public override TimeOnly OtherValue => new(14,0,0); }
    }
    public class TimeSpanTypeTest(TimeSpanTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<TimeSpan, TimeSpanTypeTest.Fixture>(fixture, output)
    {
        public override async Task ExecuteUpdate_within_json_to_nonjson_column() => await Assert.ThrowsAsync<InvalidOperationException>(base.ExecuteUpdate_within_json_to_nonjson_column);
        public class Fixture : RelationalTypeFixtureBase<TimeSpan> { public override TimeSpan Value => new(12,30,45); public override TimeSpan OtherValue => new(14,0,0); }
    }
}

    namespace Miscellaneous
    {
    public class BoolTypeTest(BoolTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<bool, BoolTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<bool> { public override bool Value => true; public override bool OtherValue => false; }
    }
    public class StringTypeTest(StringTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<string, StringTypeTest.Fixture>(fixture, output)
    {
        public class Fixture : RelationalTypeFixtureBase<string> { public override string Value => "foo"; public override string OtherValue => "bar"; }
    }
    public class GuidTypeTest(GuidTypeTest.Fixture fixture, ITestOutputHelper output) : TypeSqliteTestBase<Guid, GuidTypeTest.Fixture>(fixture, output)
    {
        public override async Task ExecuteUpdate_within_json_to_nonjson_column() => await Assert.ThrowsAsync<InvalidOperationException>(base.ExecuteUpdate_within_json_to_nonjson_column);
        public class Fixture : RelationalTypeFixtureBase<Guid> { public override Guid Value => Guid.Parse("8f7331d6-cde9-44fb-8611-81fff686f280"); public override Guid OtherValue => Guid.Parse("ae192c36-9004-49b2-b785-8be10d169627"); }
    }
}

}
