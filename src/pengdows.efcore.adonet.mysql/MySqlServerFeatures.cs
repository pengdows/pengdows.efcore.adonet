namespace pengdows.efcore.adonet.mysql;

/// <summary>
///     What a MySQL or MariaDB server of a version has that this dialect writes, as Pomelo's ServerVersion support flags say;
///     a dialect for an older server turns off what it lacks. Behaviour reference (not copied):
///     https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/blob/14c2cd558e37c71e7a2fca75e339ef902effdf60/src/EFCore.MySql/Infrastructure/MySqlServerVersion.cs
///     https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/blob/14c2cd558e37c71e7a2fca75e339ef902effdf60/src/EFCore.MySql/Infrastructure/MariaDbServerVersion.cs
/// </summary>
public sealed record MySqlServerFeatures
{
    internal MySqlServerFeatures(
        bool lateralJoins,
        bool outerReferencesInDerivedTables,
        bool windowFunctions,
        bool jsonTable,
        bool jsonEquals,
        bool tableValueConstructor,
        bool regexpFunctions,
        bool geometryAxisOrder,
        bool expressionDefaults,
        bool columnSrid,
        bool descendingIndexes,
        bool renameColumn,
        bool geographicDistance,
        bool distanceSphere,
        bool forShareSyntax,
        bool lockingNoWait,
        bool lockingSkipLocked)
    {
        LateralJoins = lateralJoins;
        OuterReferencesInDerivedTables = outerReferencesInDerivedTables;
        WindowFunctions = windowFunctions;
        JsonTable = jsonTable;
        JsonEquals = jsonEquals;
        TableValueConstructor = tableValueConstructor;
        RegexpFunctions = regexpFunctions;
        GeometryAxisOrder = geometryAxisOrder;
        ExpressionDefaults = expressionDefaults;
        ColumnSrid = columnSrid;
        DescendingIndexes = descendingIndexes;
        RenameColumn = renameColumn;
        GeographicDistance = geographicDistance;
        DistanceSphere = distanceSphere;
        ForShareSyntax = forShareSyntax;
        LockingNoWait = lockingNoWait;
        LockingSkipLocked = lockingSkipLocked;
    }

    public bool LateralJoins { get; }
    public bool OuterReferencesInDerivedTables { get; }
    public bool WindowFunctions { get; }
    public bool JsonTable { get; }
    public bool JsonEquals { get; }
    public bool TableValueConstructor { get; }
    public bool RegexpFunctions { get; }
    public bool GeometryAxisOrder { get; }
    public bool ExpressionDefaults { get; }
    public bool ColumnSrid { get; }
    public bool DescendingIndexes { get; }
    public bool RenameColumn { get; }
    public bool GeographicDistance { get; }
    public bool DistanceSphere { get; }
    public bool ForShareSyntax { get; }
    public bool LockingNoWait { get; }
    public bool LockingSkipLocked { get; }

    // The oldest servers with the JSON functions every MySqlDialect writes: MySQL 5.7.8, and MariaDB 10.2.4 (JSON_COMPACT).
    internal static readonly Version OldestMySql = new(5, 7, 8);
    internal static readonly Version OldestMariaDb = new(10, 2, 4);

    internal static MySqlServerFeatures For(bool mariaDb, Version? version)
        => mariaDb ? MariaDb(version) : MySql(version);

    private static MySqlServerFeatures MySql(Version? version)
    {
        bool From(int major, int minor, int build)
            => (version == null) || (version >= new Version(major, minor, build));

        return new MySqlServerFeatures(
            lateralJoins: From(8, 0, 14),
            outerReferencesInDerivedTables: From(8, 0, 14),
            windowFunctions: From(8, 0, 0),
            jsonTable: From(8, 0, 4),
            jsonEquals: true,
            tableValueConstructor: From(8, 0, 19),
            regexpFunctions: From(8, 0, 4),
            geometryAxisOrder: From(8, 0, 1),
            expressionDefaults: From(8, 0, 13),
            columnSrid: From(8, 0, 3),
            descendingIndexes: From(8, 0, 1),
            renameColumn: From(8, 0, 0),
            geographicDistance: From(8, 0, 0),
            distanceSphere: From(8, 0, 0),
            forShareSyntax: From(8, 0, 1),
            lockingNoWait: From(8, 0, 1),
            lockingSkipLocked: From(8, 0, 1));
    }

    // MariaDB has no LATERAL (MDEV-19078), reads no outer row from a derived table, has no axis-order option and measures no
    // geographic distance; it writes a column's SRID (REF_SYSTEM_ID) and DESC indexes it accepts at every version this
    // dialect takes. ST_DISTANCE_SPHERE came in 10.5.10 and was backported to 10.2.38, 10.3.29 and 10.4.19
    // (MDEV-13467: https://mariadb.com/docs/server/ref/mdb/functions/ST_DISTANCE_SPHERE).
    private static MySqlServerFeatures MariaDb(Version? version)
    {
        bool From(int major, int minor, int build)
            => (version == null) || (version >= new Version(major, minor, build));

        var distanceSphere = (version == null)
            || (version >= new Version(10, 5, 10))
            || ((version.Major == 10) && (version.Minor == 4) && (version.Build >= 19))
            || ((version.Major == 10) && (version.Minor == 3) && (version.Build >= 29))
            || ((version.Major == 10) && (version.Minor == 2) && (version.Build >= 38));
        return new MySqlServerFeatures(
            lateralJoins: false,
            outerReferencesInDerivedTables: false,
            windowFunctions: From(10, 2, 0),
            jsonTable: From(10, 6, 0),
            jsonEquals: From(10, 7, 0),
            tableValueConstructor: From(10, 3, 3),
            regexpFunctions: true,
            geometryAxisOrder: false,
            expressionDefaults: From(10, 2, 7),
            columnSrid: true,
            descendingIndexes: true,
            renameColumn: From(10, 5, 2),
            geographicDistance: false,
            distanceSphere: distanceSphere,
            forShareSyntax: false,
            lockingNoWait: From(10, 3, 0),
            lockingSkipLocked: From(10, 6, 0));
    }
}
