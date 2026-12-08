namespace pengdows.efcore.adonet.Specification.Tests.PostgreSql;

public partial class MigrationsPostgreSqlTest
{
    public override Task Alter_column_change_computed()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Alter_column_change_computed());

    public override Task Alter_column_change_computed_type()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Alter_column_change_computed_type());

    public override Task Alter_column_make_non_computed()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Alter_column_make_non_computed());

    public override Task Alter_computed_column_add_comment()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Alter_computed_column_add_comment());

    public override Task Drop_column_computed_and_non_computed_with_dependency()
        => Assert.ThrowsAsync<NotSupportedException>(() => base.Drop_column_computed_and_non_computed_with_dependency());

    public override async Task Create_table_with_computed_column(bool? stored)
    {
        if (stored is not true)
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => base.Create_table_with_computed_column(stored));
            return;
        }

        await base.Create_table_with_computed_column(stored);
    }

    public override async Task Alter_column_make_computed(bool? stored)
    {
        if (stored is not true)
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => base.Alter_column_make_computed(stored));
            return;
        }

        await base.Alter_column_make_computed(stored);
    }

    public override async Task Alter_column_change_computed_recreates_indexes()
    {
        await Test(
            builder => builder.Entity("People", entity =>
            {
                entity.Property<int>("Id");
                entity.Property<int>("X");
                entity.Property<int>("Y");
                entity.Property<int>("Sum");
                entity.HasIndex("Sum");
            }),
            builder => builder.Entity("People").Property<int>("Sum")
                .HasComputedColumnSql("\"X\" + \"Y\"", stored: true),
            builder => builder.Entity("People").Property<int>("Sum")
                .HasComputedColumnSql("\"X\" - \"Y\"", stored: true),
            model =>
            {
                var table = Assert.Single(model.Tables);
                var sumColumn = Assert.Single(table.Columns, column => column.Name == "Sum");
                Assert.Contains("X", sumColumn.ComputedColumnSql);
                Assert.Contains("Y", sumColumn.ComputedColumnSql);
                Assert.Contains("-", sumColumn.ComputedColumnSql);
                var sumIndex = Assert.Single(table.Indexes);
                Assert.Collection(sumIndex.Columns, column => Assert.Equal("Sum", column.Name));
            });

        AssertSql(
            """ALTER TABLE "People" DROP COLUMN "Sum";""",
            """ALTER TABLE "People" ADD "Sum" INTEGER GENERATED ALWAYS AS ("X" - "Y") STORED;""",
            """CREATE INDEX "IX_People_Sum" ON "People" ("Sum");""");
    }
}
