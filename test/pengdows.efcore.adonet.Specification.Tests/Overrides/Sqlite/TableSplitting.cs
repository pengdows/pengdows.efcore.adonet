using Microsoft.EntityFrameworkCore;

namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

/// <summary>
/// SQLite's upstream table-splitting fixture gives the generated computed column a legal SQLite expression.
/// The shared relational test model only marks it value-generated, which leaves its value NULL on SQLite.
/// </summary>
public partial class TableSplittingSqliteTest
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Microsoft.EntityFrameworkCore.TestModels.TransportationModel.Engine>()
            .ToTable("Vehicles")
            .Property(e => e.Computed)
            .HasComputedColumnSql("1");
    }
}

/// <summary>Matches SQLite's upstream exclusion of a table-splitting case that is invalid for TPT.</summary>
public partial class TPTTableSplittingSqliteTest
{
    public override Task Can_insert_dependent_with_just_one_parent()
        => Task.CompletedTask;
}
