namespace pengdows.efcore.adonet.mysql;

/// <summary>Schema handling options for MySQL, which has databases rather than EF schemas.</summary>
public enum MySqlSchemaBehavior
{
    /// <summary>Refuse models and SQL that specify a schema.</summary>
    Throw,
    /// <summary>Ignore schema names.</summary>
    Ignore,
    /// <summary>Pass schema and object names to a translator and use its result as the object name.</summary>
    Translate
}

