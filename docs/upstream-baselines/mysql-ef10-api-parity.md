# Pomelo EF10 port: provider-owned API parity (concept level)

Baseline: `~/prj/pomelo-kit` at `1217f926` (Pomelo.EntityFrameworkCore.MySql 10.0.0, EF Core 10). Public surface taken from the
non-internal sources under `src/EFCore.MySql*`. Compared against `src/pengdows.efcore.adonet.mysql*` and the shared core.

Statuses: `full` (same option or default behaviour, with evidence); `partial` (behaviour present but not switchable, or only part
of the surface); `by design` (deliberately different, with the reason); `not supported` (cannot be done safely with the current
driver); `absent` (no equivalent found yet).

| # | Pomelo concept | pengdows status | Evidence / note |
|---|---|---|---|
| 1 | `UseMySql` overloads (string, `DbConnection`, `DbDataSource`, generic) | full | `UseAdoNet*` and dialect shorthand; `DbDataSource` overloads present |
| 2 | `AddMySql<TContext>` DI shortcut | full | `MySqlServiceCollectionExtensions.AddMySql`; the server-version argument is dropped because the provider detects it. `MySqlPomeloShapeTests` |
| 3 | `ServerVersion` detection and `Supports.*` gates | full | `MySqlDialect.ForServerVersion`, `ServerFeatures`, handshake detection |
| 4 | `SchemaBehavior` (`Throw`, `Ignore`, `Translate`) | full | `MySqlSchemaBehavior`, `AdoNetDbContextOptionsBuilder.SchemaBehavior` |
| 5 | `DefaultDataTypeMappings` | full | `WithDefaultDataTypeMappings` on `MySqlDialect` |
| 6 | `EnableIndexOptimizedBooleanColumns` (opt-in) | by design | Keep the existing sargable boolean predicate form; the option controls SQL shape, not supported behavior. No separate compatibility switch is planned |
| 7 | `LimitKeyedOrIndexedStringColumnLength` | full | `LimitKeyedOrIndexedStringColumnLength(3072)` is the default; callers can select `767` or `null` to disable. `MySqlKeyColumnTests` covers all three settings |
| 8 | `EnableStringComparisonTranslations` | full | Shared string method translator, opt-in |
| 9 | `EnablePrimitiveCollectionsSupport` | by design | JSON_TABLE primitive collections are always available; Pomelo's opt-in exists because its own support was incomplete. No option is needed here |
| 10 | `DisableBackslashEscaping` (no-backslash mode) | full | `MySqlDialect.NoBackslashEscapes` dialect variant |
| 11 | `SetSqlModeOnOpen` | not supported | Tried and reverted. An open-time `SET SESSION sql_mode = ... NO_BACKSLASH_ESCAPES` makes the server report the mode, but MySqlConnector decides how to escape parameters at handshake, so it still treats backslashes as escapes: a stored `C:\temp\new` became `C:\\temp\\new`. The mode has to be set in the server or the connection configuration |
| 12 | `DisableLineBreakToCharSubstition` | full | No option needed: the provider writes line breaks as characters, and `MySqlLineBreakLiteralTests` shows a constant with CRLF and LF matches the stored row |
| 13 | `DatabaseFacade.SetDbDataSource` | by design | Would expose a raw `DbDataSource` through public API, which the review policy (Ring 2) forbids |
| 14 | `EnableRetryOnFailure` | full | Shared `AdoNetRetryingExecutionStrategy` |
| 15 | Json.Microsoft and Json.Newtonsoft packages | full | `pengdows.efcore.adonet.mysql.Json.Microsoft`, `.Json.Newtonsoft` |
| 16 | NetTopologySuite package | full | `pengdows.efcore.adonet.mysql.NetTopologySuite` |
| 17 | Locking (`ForUpdate`, `ForShare`, NOWAIT, SKIP LOCKED) | full | `MySqlLocking.cs`, with version gates |
| 18 | Upsert: `UpsertAsync` and `UpsertRangeAsync` | full | `UpsertRangeAsync`: one multi-row `INSERT ... VALUES (...), (...) ON DUPLICATE KEY UPDATE`; empty input sends nothing. `MySqlUpsertTests` |
| 19 | Charset, collation, guid collation, table options | full | `MySqlModelOptions.cs`, annotations |
| 20 | Full-text (`IsFullText`, `Match`) | full | `MySqlFullText.cs` |
| 21 | Spatial SRID and spatial index options | full | `MySqlMetadataExtensions.GetSpatialReferenceSystem`, SRID DDL in `MySqlMigrations.cs` (`SRID` / `REF_SYSTEM_ID`), tested in `MySqlModelOptionsDdlTests` |
| 22 | Metadata accessors (`MySqlModelExtensions` and siblings) | full | `MySqlMetadataExtensions`, `MySqlModelOptionsExtensions` |
| 23 | Event IDs (`MySqlEventId`) | full | Per `UPSTREAM_FEATURE_MATRIX.md` |
| 24 | Sequential GUID value generator | full | `MySqlSequentialGuid.cs`: time-prefixed RFC 4122 version 4 GUIDs for `OnAdd` Guid properties with no SQL default, chosen by `MySqlValueGeneratorSelector`. Tests: `MySqlSequentialGuidGeneratorTests` (version bits, ordering, uniqueness, selection) and `MySqlSequentialGuidExecutionTests` (insertion order holds under a text sort on a real server). The Guid and value-generation specification tests on MySQL pass (75 passed, 0 failed, 1 skipped) |
| 25 | JSON change-tracking options (`UseJsonChangeTrackingOptions`) | full | Present in the Json packages |

## Totals

- **Full:** 21 of 25
- **Partial:** 0
- **By design:** 3 (6, 9, 13)
- **Not supported with the current driver:** 1 (11)
- **Absent:** 0

Strict (full only): 21 / 25 = **84%**. Excluding the three by-design rows, which are deliberate choices: 21 / 22 = **95%**. These figures cover only this selected API-concept set; they do not measure provider-owned test parity.

## Still open

1. **Boolean predicate option (6):** retain the sargable predicate form by design; there is no semantic gap and no separate option is planned.
2. **`SetSqlModeOnOpen` (11):** unsupported by design because issuing `SET SESSION` after handshake cannot change the driver's parameter escaping choice. Configure server/driver mode to match the explicit no-backslash dialect.
3. **Pomelo's own tests:** tracked separately in `docs/upstream-tests/mysql-pomelo-coverage.tsv`; 629 active methods collapse into 526 behavior groups. Twenty-six groups now have direct local facts; 500 still need direct comparison. The EF Core specification run does not replace this provider-owned behavior comparison.

4. **JSON design-time literals:** `JsonDocument` and `JsonElement` code literals now generate reconstructible C# through the MySQL JSON mapping. Focused tests verify the parse call, JSON value, and `RootElement` for elements.

## Fixed composition gap

`ForServerVersion(version, mariaDb, backslashEscapes)` now preserves no-backslash literal behavior while applying server-version
feature gates. The two-argument overload retains its existing behavior. Tests cover MySQL 5.7/8.0 and MariaDB 10.5/11.4. A session
mode still needs to be configured consistently with the selected dialect because ADO.NET drivers choose parameter escaping at
connection handshake.

## Limits

- The 25 concepts are a selection from the `mysql.md` inventory, not the full surface. The count shows the shape, not an exact figure.
- The selected API concepts are not a measure of Pomelo test parity. Direct behavior evidence is counted separately in the Pomelo inventory.
