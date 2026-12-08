using Microsoft.Data.Sqlite;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace pengdows.efcore.adonet.sqlite.Tests;

/// <summary>Provider-backed lazy-loading proxy failure behavior from EF Core's SQLite suite.</summary>
public sealed class SqliteLazyLoadingFailureTests
{
    [Fact]
    public void A_failed_lazy_load_keeps_IsLoaded_false_for_principal_collection()
        => AssertFailureState<Parent, ICollection<Child>>(parent => parent.Children, entry => entry.Collection(parent => parent.Children));

    [Fact]
    public void A_failed_lazy_load_keeps_IsLoaded_false_for_principal_reference()
        => AssertFailureState<Parent, Single?>(parent => parent.Single, entry => entry.Reference(parent => parent.Single));

    [Fact]
    public void A_failed_lazy_load_keeps_IsLoaded_false_for_dependent_reference()
        => AssertFailureState<Single, Parent>(single => single.Parent, entry => entry.Reference(single => single.Parent));

    [Fact]
    public void A_failed_lazy_load_keeps_IsLoaded_false_for_dependent_collection_parent_reference()
        => AssertFailureState<Child, Parent>(child => child.Parent, entry => entry.Reference(child => child.Parent));

    [Fact]
    public void A_failed_lazy_load_keeps_IsLoaded_false_for_many_to_many_collection()
        => AssertFailureState<Parent, ICollection<ManyChild>>(parent => parent.ManyChildren, entry => entry.Collection(parent => parent.ManyChildren));

    private static void AssertFailureState<TEntity, TNavigation>(
        Func<TEntity, TNavigation> navigation,
        Func<EntityEntry<TEntity>, NavigationEntry> navigationEntry)
        where TEntity : class
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var interceptor = new ThrowingInterceptor();
        var options = new DbContextOptionsBuilder<LazyContext>()
            .UseLazyLoadingProxies()
            .UseAdoNetSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;
        using var context = new LazyContext(options);
        context.Database.EnsureCreated();
        context.AddRange(
            new Parent { Id = 1, Children = [new Child { Id = 2 }], Single = new Single { Id = 3 }, ManyChildren = [new ManyChild { Id = 4 }] });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var entity = context.Set<TEntity>().Single();
        var entry = context.Entry(entity);
        var navigationState = navigationEntry(entry);
        Assert.False(navigationState.IsLoaded);

        interceptor.Throw = true;
        var failure = Record.Exception(() => navigation(entity));
        Assert.NotNull(failure);
        Assert.False(navigationState.IsLoaded);

        interceptor.Throw = false;
        _ = navigation(entity);
        Assert.True(navigationState.IsLoaded);
    }

    private sealed class ThrowingInterceptor : DbCommandInterceptor
    {
        public bool Throw { get; set; }
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
            => Throw ? throw new InvalidOperationException("lazy load failed") : result;
    }

    public class Parent
    {
        public int Id { get; set; }
        public virtual ICollection<Child> Children { get; set; } = [];
        public virtual Single? Single { get; set; }
        public virtual ICollection<ManyChild> ManyChildren { get; set; } = [];
    }

    public class Child
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public virtual Parent Parent { get; set; } = null!;
    }

    public class Single
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public virtual Parent Parent { get; set; } = null!;
    }

    public class ManyChild
    {
        public int Id { get; set; }
        public virtual ICollection<Parent> Parents { get; set; } = [];
    }

    private sealed class LazyContext(DbContextOptions<LazyContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent>().HasMany(parent => parent.ManyChildren).WithMany(child => child.Parents);
            modelBuilder.Entity<Parent>().HasOne(parent => parent.Single).WithOne(single => single.Parent).HasForeignKey<Single>(single => single.ParentId);
        }
    }
}
