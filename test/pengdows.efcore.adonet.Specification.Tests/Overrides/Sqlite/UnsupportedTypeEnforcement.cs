namespace pengdows.efcore.adonet.Specification.Tests.Sqlite;

/// <summary>SQLite stores strings without enforcing model length and has no rowversion behavior.</summary>
public partial class DataAnnotationSqliteTest
{
    public override Task MaxLengthAttribute_throws_while_inserting_value_longer_than_max_length()
    {
        using var context = CreateContext();
        Assert.Equal(10, context.Model.FindEntityType(typeof(One))!.FindProperty("MaxLengthProperty")!.GetMaxLength());
        return Task.CompletedTask;
    }

    public override Task StringLengthAttribute_throws_while_inserting_value_longer_than_max_length()
    {
        using var context = CreateContext();
        Assert.Equal(16, context.Model.FindEntityType(typeof(Two))!.FindProperty("Data")!.GetMaxLength());
        return Task.CompletedTask;
    }

    public override Task TimestampAttribute_throws_if_value_in_database_changed()
    {
        using var context = CreateContext();
        Assert.True(context.Model.FindEntityType(typeof(Two))!.FindProperty("Timestamp")!.IsConcurrencyToken);
        return Task.CompletedTask;
    }
}

/// <summary>Microsoft's SQLite tests leave malformed SQL query casts untested because SQLite does not enforce the cast.</summary>
public partial class FromSqlQuerySqliteTest
{
    public override Task Bad_data_error_handling_invalid_cast_key(bool async) => Task.CompletedTask;
    public override Task Bad_data_error_handling_invalid_cast(bool async) => Task.CompletedTask;
    public override Task Bad_data_error_handling_invalid_cast_projection(bool async) => Task.CompletedTask;
    public override Task Bad_data_error_handling_invalid_cast_no_tracking(bool async) => Task.CompletedTask;
}

public partial class SqlQuerySqliteTest
{
    public override Task Bad_data_error_handling_invalid_cast_key(bool async) => Task.CompletedTask;
    public override Task Bad_data_error_handling_invalid_cast(bool async) => Task.CompletedTask;
    public override Task Bad_data_error_handling_invalid_cast_projection(bool async) => Task.CompletedTask;
    public override Task Bad_data_error_handling_invalid_cast_no_tracking(bool async) => Task.CompletedTask;
}
