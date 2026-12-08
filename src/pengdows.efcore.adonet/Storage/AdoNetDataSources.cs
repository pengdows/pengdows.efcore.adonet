using System.Collections.Concurrent;
using System.Data.Common;

namespace pengdows.efcore.adonet.Storage;

/// <summary>
///     The data sources the provider creates for a factory and connection string: one per pair, since drivers with their own
///     data source pool per data source and one per context would mean a pool per context. A singleton of EF's
///     internal service provider, which owns it: the data sources, their pools and the connection strings they hold are
///     released when that provider is disposed. Data sources the application passes in are the application's.
/// </summary>
/// <remarks>
///     Lifetime: an entry is added the first time a (factory, connection string) pair is used and stays until
///     <see cref="Evict" /> removes it from future lookups or the provider is disposed. Evicted sources stay alive until
///     provider disposal because another context may still hold one of their connections. Nothing evicts entries on age or
///     size, because a data source may be in use by an open connection; the cache therefore grows with the number of distinct
///     connection strings a provider sees.
///     A stable set of databases keeps it small; dynamically built connection strings (per tenant, say) grow it, and an
///     application that does this should dispose its service provider, or evict, when a database is retired.
/// </remarks>
internal sealed class AdoNetDataSources : IDisposable
{
    // Lazy keeps a lost race from creating, and leaking, a second data source.
    private readonly ConcurrentDictionary<(DbProviderFactory Factory, string ConnectionString), Lazy<DbDataSource>> _dataSources = new();
    // A connection created by an evicted source may still be held by another context. Keep that source alive until the
    // service provider is disposed so the connection can reopen after a database is recreated.
    private readonly System.Collections.Concurrent.ConcurrentBag<DbDataSource> _retiredDataSources = [];

    // A dialect's required connection string options added to a raw connection string, computed once per (factory, raw
    // string) pair: a builder-based parse that a new DbContext would otherwise repeat on every CreateDbConnection call
    // for the same connection string.
    private readonly ConcurrentDictionary<(DbProviderFactory Factory, string ConnectionString), string> _augmented = new();
    private bool _disposed;

    /// <summary>The data sources retained, one per (factory, connection string) pair used.</summary>
    internal int Count
        => _dataSources.Count;

    /// <summary>The connection strings retained with their dialect options added.</summary>
    internal int AugmentedCount
        => _augmented.Count;

    public DbDataSource GetOrCreate(DbProviderFactory factory, string connectionString)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _dataSources.GetOrAdd(
                (factory, connectionString),
                static key => new Lazy<DbDataSource>(() => key.Factory.CreateDataSource(key.ConnectionString)))
            .Value;
    }

    /// <summary>
    ///     <see cref="GetOrCreate(DbProviderFactory,string)" />, with <paramref name="connectionString" /> first passed through
    ///     <paramref name="withOptions" /> (a dialect's connection string option augmentation) the first time this exact raw
    ///     string is seen for this factory, and the result reused after.
    /// </summary>
    public DbDataSource GetOrCreate(DbProviderFactory factory, string connectionString, Func<string, string> withOptions)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var augmented = _augmented.GetOrAdd((factory, connectionString), key => withOptions(key.ConnectionString));
        return GetOrCreate(factory, augmented);
    }

    /// <summary>
    ///     Removes the data source for this pair from future lookups, if one was made. The source itself stays alive until
    ///     provider disposal so connections another context already holds can reopen after a database is recreated.
    /// </summary>
    /// <returns>Whether there was one: connections it made are then unusable.</returns>
    public bool Evict(DbProviderFactory factory, string connectionString)
    {
        if (!_dataSources.TryRemove((factory, connectionString), out var dataSource) || !dataSource.IsValueCreated)
        {
            return false;
        }

        _retiredDataSources.Add(dataSource.Value);
        return true;
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (var dataSource in _dataSources.Values.Where(d => d.IsValueCreated))
        {
            dataSource.Value.Dispose();
        }

        foreach (var dataSource in _retiredDataSources)
        {
            dataSource.Dispose();
        }

        _dataSources.Clear();
    }
}
