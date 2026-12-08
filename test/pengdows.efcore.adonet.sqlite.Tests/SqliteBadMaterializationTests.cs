using System.Data;
using System.Data.Common;
using System.Collections;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.Data.Sqlite;

namespace pengdows.efcore.adonet.sqlite.Tests;

public sealed class SqliteBadMaterializationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Invalid_key_cast_is_reported_for_tracking_and_no_tracking(bool noTracking)
    {
        using var context = Create("bad int", "name", true);
        var query = context.Products.AsQueryable();
        if (noTracking) query = query.AsNoTracking();

        var exception = Assert.Throws<InvalidOperationException>(() => query.ToList());
        Assert.Contains("Product", exception.Message);
        Assert.Contains("Id", exception.Message);
        Assert.Contains("System.Int32", exception.Message);
        Assert.Contains("System.String", exception.Message);
    }

    [Fact]
    public void Invalid_property_cast_is_reported_with_entity_property_and_types()
    {
        using var context = Create(1, true, 42);

        var exception = Assert.Throws<InvalidOperationException>(() => context.Products.ToList());

        Assert.Contains("Product", exception.Message);
        Assert.True(exception.Message.Contains("Name", StringComparison.Ordinal), exception.Message);
        Assert.Contains("System.String", exception.Message);
        Assert.Contains("System.Int32", exception.Message);
    }

    [Fact]
    public void Null_non_nullable_key_is_reported()
    {
        using var context = Create(null, "bad", true);
        var exception = Assert.Throws<InvalidOperationException>(() => context.Products.ToList());
        Assert.Contains("Product", exception.Message);
        Assert.Contains("Id", exception.Message);
    }

    [Fact]
    public void Null_non_nullable_key_is_reported_without_tracking()
    {
        using var context = Create(null, "bad", true);
        var exception = Assert.Throws<InvalidOperationException>(() => context.Products.AsNoTracking().ToList());
        Assert.Contains("Product", exception.Message);
        Assert.Contains("Id", exception.Message);
    }

    [Fact]
    public void Null_non_nullable_property_is_reported()
    {
        using var context = Create(1, "name", null);

        var exception = Assert.Throws<InvalidOperationException>(() => context.Products.ToList());

        Assert.Contains("Product", exception.Message);
        Assert.Contains("Active", exception.Message);
        Assert.Contains("System.Boolean", exception.Message);
    }

    [Fact]
    public void Invalid_projected_value_cast_is_reported()
    {
        using var context = Create(1, 42, true);

        var exception = Assert.Throws<InvalidOperationException>(() => context.Products.Select(product => product.Name).ToList());

        Assert.Contains("System.String", exception.Message);
        Assert.Contains("System.Int32", exception.Message);
    }

    [Fact]
    public void Null_projected_non_nullable_value_is_reported()
    {
        using var context = Create(1, "name", null);

        var exception = Assert.Throws<InvalidOperationException>(() => context.Products.Select(product => product.Active).ToList());

        Assert.Contains("System.Boolean", exception.Message);
    }

    private static ProductContext Create(params object?[] values)
    {
        var services = new ServiceCollection();
        services.AddEntityFrameworkSqlite();
        services.AddSingleton<IRelationalCommandBuilderFactory, ScriptedCommandBuilderFactory>();
        var provider = services.BuildServiceProvider();
        ScriptedCommandBuilderFactory.Values = values;
        var options = new DbContextOptionsBuilder<ProductContext>()
            .UseInternalServiceProvider(provider)
            .EnableDetailedErrors()
            .UseAdoNetSqlite(new SqliteConnection("Data Source=:memory:"))
            .Options;
        return new ProductContext(options);
    }

    private sealed class ProductContext(DbContextOptions<ProductContext> options) : DbContext(options)
    {
        public DbSet<Product> Products => Set<Product>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Product>().Property(product => product.Active).IsRequired();
    }

    private sealed class Product
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public bool Active { get; set; }
    }

    private sealed class ScriptedCommandBuilderFactory(RelationalCommandBuilderDependencies dependencies)
        : RelationalCommandBuilderFactory(dependencies)
    {
        public static object?[] Values { private get; set; } = [];

        public override IRelationalCommandBuilder Create()
            => new ScriptedCommandBuilder(Dependencies, Values);
    }

    private sealed class ScriptedCommandBuilder(RelationalCommandBuilderDependencies dependencies, object?[] values)
        : RelationalCommandBuilder(dependencies)
    {
        public override IRelationalCommand Build()
            => new ScriptedCommand(Dependencies, ToString(), ToString(), Parameters, values);
    }

    private sealed class ScriptedCommand(
        RelationalCommandBuilderDependencies dependencies,
        string commandText,
        string logCommandText,
        IReadOnlyList<IRelationalParameter> parameters,
        object?[] values)
        : RelationalCommand(dependencies, commandText, logCommandText, parameters)
    {
        public override RelationalDataReader ExecuteReader(RelationalCommandParameterObject parameterObject)
        {
            var command = parameterObject.Connection.DbConnection.CreateCommand();
            command.CommandText = CommandText;
            var reader = new RelationalDataReader();
            reader.Initialize(parameterObject.Connection, command, new ScriptedReader(values), Guid.NewGuid(), parameterObject.Logger);
            return reader;
        }
    }

    private sealed class ScriptedReader(object?[] values) : DbDataReader
    {
        private bool _read;
        public override bool Read() { if (_read) return false; _read = true; return true; }
        public override bool IsDBNull(int ordinal) => values[ordinal] is null or DBNull;
        public override object GetValue(int ordinal) => values[ordinal] ?? DBNull.Value;
        public override int GetInt32(int ordinal) => (int)GetValue(ordinal);
        public override string GetString(int ordinal) => (string)GetValue(ordinal);
        public override bool GetBoolean(int ordinal) => (bool)GetValue(ordinal);
        public override int FieldCount => values.Length;
        public override bool HasRows => true;
        public override bool IsClosed => false;
        public override int RecordsAffected => 0;
        public override int Depth => 0;
        public override bool NextResult() => false;
        public override string GetName(int ordinal) => ordinal.ToString();
        public override int GetOrdinal(string name) => int.Parse(name);
        public override Type GetFieldType(int ordinal) => GetValue(ordinal).GetType();
        public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;
        public override int GetValues(object[] destination) { var count = Math.Min(destination.Length, values.Length); Array.Copy(values, destination, count); return count; }
        public override object this[int ordinal] => GetValue(ordinal);
        public override object this[string name] => GetValue(GetOrdinal(name));
        public override long GetInt64(int ordinal) => (long)GetValue(ordinal);
        public override short GetInt16(int ordinal) => (short)GetValue(ordinal);
        public override byte GetByte(int ordinal) => (byte)GetValue(ordinal);
        public override char GetChar(int ordinal) => (char)GetValue(ordinal);
        public override Guid GetGuid(int ordinal) => (Guid)GetValue(ordinal);
        public override DateTime GetDateTime(int ordinal) => (DateTime)GetValue(ordinal);
        public override decimal GetDecimal(int ordinal) => (decimal)GetValue(ordinal);
        public override double GetDouble(int ordinal) => (double)GetValue(ordinal);
        public override float GetFloat(int ordinal) => (float)GetValue(ordinal);
        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
        public override IEnumerator GetEnumerator() => values.GetEnumerator();
    }
}
