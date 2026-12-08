using pengdows.efcore.adonet.Infrastructure;
using System.Globalization;
using System.Text;
using pengdows.efcore.adonet.sqlite;
using Microsoft.Data.Sqlite;

namespace pengdows.efcore.adonet.Specification.Tests;

/// <summary>
///     A database for one test store, on any of the six databases: made empty, its schema created by the provider from the
///     model, then seeded by EF. Nothing in it names a database.
/// </summary>
public class AdoNetTestStore<THost> : RelationalTestStore
    where THost : IDatabaseHost, new()
{
    private static readonly THost Host = new();

    // EF keys shared stores by store type name and store name, which is the same for every host; one index per host keeps
    // each database's stores apart.
    private static readonly TestStoreIndex Index = new();

    private readonly string _databaseName;

    // A shared store is one database per name. A store of one test's own (EF's ad-hoc suites) is a database of its own,
    // dropped when the test is done: suites deriving from one EF base share its store name, and on a server they run at
    // once, each dropping and recreating the other's database under its connections.
    public AdoNetTestStore(string name, bool shared)
        : this(name, shared, shared ? DatabaseName(name) : OwnDatabaseName(name))
    {
    }

    private AdoNetTestStore(string name, bool shared, string databaseName)
        : base(name, shared, Host.CreateConnection(ConnectionStringFor(name, databaseName)))
        => _databaseName = databaseName;

    private static string ConnectionStringFor(string storeName, string databaseName)
    {
        var connectionString = Host.ConnectionStringFor(databaseName);
        if (Host is SqliteHost && (storeName.StartsWith("Transaction", StringComparison.Ordinal) || storeName == "Interception"))
        {
            connectionString = new SqliteConnectionStringBuilder(connectionString) { Cache = SqliteCacheMode.Shared }.ToString();
        }

        return connectionString;
    }

    // Test store names are EF's (e.g. "Northwind"); one database per name and host.
    private static string DatabaseName(string name)
        => "ef_" + name.ToLowerInvariant();

    // The store's name and a suffix of its own, within every server's identifier limit (PostgreSQL's is 63 bytes).
    private static string OwnDatabaseName(string name)
    {
        var database = DatabaseName(name);
        return (database.Length > 48 ? database[..48] : database) + "_" + Guid.NewGuid().ToString("N")[..8];
    }

    protected override TestStoreIndex GetTestStoreIndex(IServiceProvider? serviceProvider)
        => Index;

    // As EF's own test stores: the store's connection, which every context shares (so a nested context can join the outer
    // one's transaction), unless a test asks for a connection string.
    public override DbContextOptionsBuilder AddProviderOptions(DbContextOptionsBuilder builder)
    {
        DbContextOptionsBuilder providerOptions;
        if (SqliteHost.UsesMicrosoftReference)
        {
            // The reference run configures only Microsoft's provider: no pengdows options, dialect or test services.
            providerOptions = UseConnectionString
                ? Host.UseProvider(builder, ConnectionString, _ => { })
                : Host.UseProvider(builder, Connection, _ => { });
        }
        else if (Host is SqliteHost && Name == "Interception")
        {
            // EF's SQLite interception fixture gives each context its own open connection. Keep that lifecycle while
            // using the same file-backed store so raw BeginTransaction calls work without sharing transaction state.
            var connection = Host.CreateConnection(ConnectionString);
            connection.Open();
            providerOptions = builder.UseAdoNetSqlite(connection, contextOwnsConnection: true, Configure);
        }
        else
        {
            providerOptions = UseConnectionString
                ? Host.UseProvider(builder, ConnectionString, Configure)
                : Host.UseProvider(builder, Connection, Configure);
        }

        var options = SqlLog.AddTo(providerOptions);

        return options;
    }

    private void Configure(AdoNetDbContextOptionsBuilder options)
    {
        var jsonGeometryFixture = Host is SqliteHost && (Name is "JsonTypes" or "BadDataJsonDeserialization");
        TestServices.Use(
            Host,
            options.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery).CommandTimeout(300),
            enableNetTopologySuite: jsonGeometryFixture);
    }

    // As EF's own stores: an empty database, then EnsureCreated, which creates the tables and runs the model's seeding
    // (UseSeeding/UseAsyncSeeding), then the test's own seed. Behaviour reference (not copied):
    // https://github.com/dotnet/efcore/blob/v10.0.11/test/EFCore.Sqlite.FunctionalTests/TestUtilities/SqliteTestStore.cs
    protected override async Task InitializeAsync(Func<DbContext> createContext, Func<DbContext, Task>? seed, Func<DbContext, Task>? clean)
    {
        // A store initialized again (an ad-hoc test's second model) still has its connection open from the first time: closed
        // first, as CleanAsync does, or dropping the database ends it under the store (PostgreSQL's DROP ... WITH (FORCE)).
        CloseIfOpen();
        await Host.CreateEmptyDatabaseAsync(_databaseName);
        await using var context = createContext();
        if (clean != null)
        {
            await clean(context);
        }

        await context.Database.EnsureCreatedAsync();
        if (seed != null)
        {
            await seed(context);
        }

        // ShipVia is intentionally unmapped in the LINQ model (upstream uses the complete Northwind SQL script).
        // EnsureCreated cannot seed that omitted column, but raw-SQL composition tests read it from Orders.
        if ((Name == "Northwind") && (Host is SqliteHost))
        {
            var data = Microsoft.EntityFrameworkCore.TestModels.Northwind.NorthwindData.Instance;
            await AddColumnsAsync(context, "Employees", [
                ("Address", "TEXT"), ("BirthDate", "TEXT"), ("Extension", "TEXT"), ("HireDate", "TEXT"),
                ("HomePhone", "TEXT"), ("LastName", "TEXT"), ("Notes", "TEXT"), ("Photo", "BLOB"),
                ("PhotoPath", "TEXT"), ("PostalCode", "TEXT"), ("Region", "TEXT"), ("TitleOfCourtesy", "TEXT")
            ]);
            await context.Database.ExecuteSqlRawAsync(UpdateColumns("Employees", "EmployeeID", data.Employees,
                ("Address", employee => employee.Address), ("BirthDate", employee => employee.BirthDate),
                ("Extension", employee => employee.Extension), ("HireDate", employee => employee.HireDate),
                ("HomePhone", employee => employee.HomePhone), ("LastName", employee => employee.LastName),
                ("Notes", employee => employee.Notes), ("Photo", employee => employee.Photo),
                ("PhotoPath", employee => employee.PhotoPath), ("PostalCode", employee => employee.PostalCode),
                ("Region", employee => employee.Region), ("TitleOfCourtesy", employee => employee.TitleOfCourtesy)));

            await AddColumnsAsync(context, "Products", [
                ("CategoryID", "INTEGER"), ("QuantityPerUnit", "TEXT"), ("ReorderLevel", "INTEGER"), ("UnitsOnOrder", "INTEGER")
            ]);
            await context.Database.ExecuteSqlRawAsync(UpdateColumns("Products", "ProductID", data.Products,
                ("CategoryID", product => product.CategoryID), ("QuantityPerUnit", product => product.QuantityPerUnit),
                ("ReorderLevel", product => product.ReorderLevel), ("UnitsOnOrder", product => product.UnitsOnOrder)));

            await AddColumnsAsync(context, "Orders", [
                ("Freight", "TEXT"), ("RequiredDate", "TEXT"), ("ShipAddress", "TEXT"), ("ShipCity", "TEXT"),
                ("ShipCountry", "TEXT"), ("ShipName", "TEXT"), ("ShipPostalCode", "TEXT"), ("ShipRegion", "TEXT"),
                ("ShippedDate", "TEXT"), ("ShipVia", "INTEGER")
            ]);
            await context.Database.ExecuteSqlRawAsync(UpdateColumns("Orders", "OrderID", data.Orders,
                ("Freight", order => order.Freight), ("RequiredDate", order => order.RequiredDate),
                ("ShipAddress", order => order.ShipAddress), ("ShipCity", order => order.ShipCity),
                ("ShipCountry", order => order.ShipCountry), ("ShipName", order => order.ShipName),
                ("ShipPostalCode", order => order.ShipPostalCode), ("ShipRegion", order => order.ShipRegion),
                ("ShippedDate", order => order.ShippedDate), ("ShipVia", order => order.ShipVia)));

            // The upstream SQLite Northwind database is loaded from SQL literals. EF's model seed binds Discount as
            // single-precision float, which widens its binary approximation to double in SQLite and changes decimal casts.
            var details = Microsoft.EntityFrameworkCore.TestModels.Northwind.NorthwindData.Instance.OrderDetails;
            var discountCases = string.Join(" ", details.Select(detail =>
                $"WHEN '{detail.OrderID}:{detail.ProductID}' THEN {detail.Discount.ToString("G7", System.Globalization.CultureInfo.InvariantCulture)}"));
            await context.Database.ExecuteSqlRawAsync(
                $"UPDATE \"Order Details\" SET \"Discount\" = CASE (CAST(\"OrderID\" AS TEXT) || ':' || CAST(\"ProductID\" AS TEXT)) {discountCases} ELSE \"Discount\" END");
        }

        // The MySQL fixture's LINQ model intentionally omits ShipVia, but EF's raw-SQL Northwind cases project that
        // canonical column. Unlike the upstream MySQL fixture's prebuilt database, EnsureCreated only creates mapped
        // properties, so restore the physical column and its seed values here.
        if ((Name == "Northwind") && (Host is MySqlHost))
        {
            var data = Microsoft.EntityFrameworkCore.TestModels.Northwind.NorthwindData.Instance;
            await AddColumnsAsync(context, "Orders", [("ShipVia", "INTEGER")]);
            await context.Database.ExecuteSqlRawAsync(UpdateColumns("Orders", "OrderID", data.Orders,
                ("ShipVia", order => order.ShipVia)));
        }

        // Northwind is shared by fixtures of several suites, whichever creates it first; its procedures come with it.
        if (Name == "Northwind")
        {
            await NorthwindProcedureSeeding.CreateAsync<THost>(context);
        }
    }

    private static async Task AddColumnsAsync(DbContext context, string table, (string Name, string Type)[] columns)
    {
        foreach (var (name, type) in columns)
        {
            await context.Database.ExecuteSqlRawAsync(
                $"ALTER TABLE {QuoteIdentifier(table)} ADD COLUMN {QuoteIdentifier(name)} {type}");
        }
    }

    private static string UpdateColumns<TEntity>(string table, string key, IEnumerable<TEntity> rows,
        params (string Name, Func<TEntity, object?> Value)[] columns)
    {
        var rowList = rows.ToArray();
        var updates = columns.Select(column =>
            $"{QuoteIdentifier(column.Name)} = CASE {QuoteIdentifier(key)} {string.Join(" ", rowList.Select(row => $"WHEN {SqlLiteral(typeof(TEntity).GetProperty(key)?.GetValue(row))} THEN {SqlLiteral(column.Value(row))}"))} ELSE {QuoteIdentifier(column.Name)} END");
        return $"UPDATE {QuoteIdentifier(table)} SET {string.Join(", ", updates)}";
    }

    private static string QuoteIdentifier(string identifier)
    {
        var sql = Host.Dialect.Sql;
        var escaped = identifier.Replace(sql.IdentifierQuoteSuffix, sql.IdentifierQuoteSuffix + sql.IdentifierQuoteSuffix, StringComparison.Ordinal);
        return $"{sql.IdentifierQuotePrefix}{escaped}{sql.IdentifierQuoteSuffix}";
    }

    private static string SqlLiteral(object? value)
        => value switch
        {
            null => "NULL",
            string text => "'" + text.Replace("'", "''", StringComparison.Ordinal) + "'",
            byte[] bytes => "X'" + Convert.ToHexString(bytes) + "'",
            DateTime dateTime => "'" + dateTime.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) + "'",
            DateTimeOffset dateTimeOffset => "'" + dateTimeOffset.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture) + "'",
            TimeSpan timeSpan => "'" + timeSpan.ToString("c", CultureInfo.InvariantCulture) + "'",
            bool boolean => boolean ? "1" : "0",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture) ?? "NULL",
            _ => throw new NotSupportedException($"Cannot write a Northwind seed value of type '{value.GetType()}'.")
        };

    // EF's relational store leaves its own connection open after setup. Closed here, as every context's is between uses: a
    // database with one writer at a time (pengdows.flatfile) would otherwise be locked against the tests themselves.
    public override async Task<TestStore> InitializeAsync(
        IServiceProvider? serviceProvider,
        Func<DbContext>? createContext,
        Func<DbContext, Task>? seed = null,
        Func<DbContext, Task>? clean = null)
    {
        await base.InitializeAsync(serviceProvider, createContext, seed, clean);
        if (!Host.KeepStoreConnectionOpen)
        {
            CloseIfOpen();
        }
        return this;
    }

    // EF's raw-SQL tests write [name]; each database quotes it its own way.
    protected override string OpenDelimiter
        => Host.Dialect.Sql.IdentifierQuotePrefix;

    protected override string CloseDelimiter
        => Host.Dialect.Sql.IdentifierQuoteSuffix;

    // Only an open connection: DuckDB.NET throws on closing a closed one (UPSTREAM_ISSUES).
    private void CloseIfOpen()
    {
        if (ConnectionState != System.Data.ConnectionState.Closed)
        {
            CloseConnection();
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (!Shared)
        {
            await Host.DropDatabaseAsync(_databaseName);
        }
    }

    // The database starts empty, as when a test reseeds it: the schema is the model's, created by the provider.
    public override async Task CleanAsync(DbContext context)
    {
        // The store's connection, which the context shares, may be open: a test opened it.
        CloseIfOpen();
        await Host.CreateEmptyDatabaseAsync(_databaseName);
        // EF's database cleaner drops everything and creates the tables again: an empty schema, ready to seed.
        await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }
}

public class AdoNetTestStoreFactory<THost> : RelationalTestStoreFactory
    where THost : IDatabaseHost, new()
{
    public static AdoNetTestStoreFactory<THost> Instance { get; } = new();

    public override TestStore Create(string storeName)
        => new AdoNetTestStore<THost>(storeName, shared: false);

    public override TestStore GetOrCreate(string storeName)
        => new AdoNetTestStore<THost>(storeName, shared: true);

    public override IServiceCollection AddProviderServices(IServiceCollection serviceCollection)
        => SqliteHost.UsesMicrosoftReference && typeof(THost) == typeof(SqliteHost)
            ? SqliteHost.AddMicrosoftSqliteServices(serviceCollection)
            : TestServices.Add(new THost(), serviceCollection.AddEntityFrameworkAdoNet(new THost().Dialect));
}
