# Provider feature matrix

The prioritized implementation and TDD backlog is in
[`EFCORE_TDD_PLAN.md`](EFCORE_TDD_PLAN.md).

Status: working audit, 2026-10-28. This is the requested implementation grid.
Rows are normalized feature families rather than every overload and every
translator method; the provider inventories linked in each section remain the
exact API-level source. `Upstream` means present in the checked-in provider
inventory. `pengdows` means present in the current pengdows source. `◐` means
partial, conditional, driver/version-dependent, or not fully proven by tests.

Legend: `✅` implemented, `◐` partial/conditional, `❌` absent, `—` not a
meaningful feature for that engine, `?` not audited/proven. `↑` means the pengdows
implementation is ahead of the checked-in upstream surface or offers a reusable
cross-provider form that upstream does not.

In this document, **pengdows** means the target repository. “Pomelo local
checkout” means the separate local Pomelo EF10 development checkout used for
comparison; it is not part of pengdows.

## Shared EF/ADO.NET feature families

| Feature | MySQL pengdows / Upstream | SQLite pengdows / Upstream | SQL Server pengdows / Upstream | PostgreSQL pengdows / Upstream | DuckDB pengdows / Upstream |
|---|---|---|---|---|---|
| Connection string options | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ |
| `DbConnection` overload | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ |
| `DbDataSource` overload | ✅ / ◐↑ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ? |
| Generic `DbContextOptionsBuilder<T>` overloads | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ |
| DI registration | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ |
| Retry execution strategy | ✅ / ✅ | ✅ / — | ◐ / ✅ | ◐ / ✅ | ◐ / ? |
| Ambient transactions | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ◐ / ? |
| Savepoints | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ❌ / ❌ |
| Multiple active readers | ◐ / ✅ | ✅ / ✅ | ◐ / ✅ | ◐ / ✅ | ? / ? |
| Schema support | ❌ / ❌ | ❌ / ❌ | ✅ / ✅ | ✅ / ✅ | ◐ / ? |
| Stored procedures | ◐ / ✅ | ❌ / ❌ | ◐ / ✅ | ◐ / ✅ | ❌ / ❌ |
| Sequences | ❌ / ❌ | ❌ / ❌ | ✅ / ✅ | ✅ / ✅ | ◐ / ✅ |
| Generated key retrieval | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ◐ / ✅ |
| Identity insert / explicit generated values | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ◐ / ✅ | ◐ / ? |
| Concurrency tokens | ◐ / ✅ | ✅ / ✅ | ◐ / ✅ | ◐ / ✅ | ◐ / ? |
| Rowversion / system-version token | ❌ / ✅ | — / — | ❌ / ✅ | ◐ `xmin` / ✅ | — / — |
| Null ordering | ◐ / ? | ✅ / ✅ | ◐ / ? | ✅ / ✅ | ✅ / ? |
| Migrations SQL generation | ✅ / ✅ | ◐ / ✅ | ✅ / ✅ | ◐ / ✅ | ◐ / ✅ |
| Migrations history repository | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ? |
| Database scaffolding/schema reader | ✅ / ✅ | ✅ / ✅ | ◐ / ✅ | ◐ / ✅ | ? / ? |
| Bulk insert/update/delete | ◐ / ✅ | ❌ / ❌ | ✅ / ✅ | ✅ / ✅ | ◐ / ? |
| JSON column mapping | ✅ / ✅ | ❌/◐ / ✅ | ❌/◐ / ✅ | ✅ / ✅ | ❌/◐ / ✅ |
| EF JSON complex/owned types | ◐ / ✅ | ❌ / ✅ | ❌ / ✅ | ◐ / ✅ | ❌ / ✅ |
| EF primitive collections | ✅ / ✅ | ◐ / ✅ | ◐ / ✅ | ◐ / ✅ | ◐ native LIST / ✅ |
| NTS/spatial base integration | ◐ / ✅ | ❌ / ✅ | ✅ / ✅ | ❌ / ✅ | ? / ✅ |
| Design-time services | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ✅ / ✅ | ◐ / ? |

The JSON rows deserve special care: many current specification failures occur
before SQL translation because the test model lacks the provider-specific JSON
store type. They are real local test-lane/configuration gaps, but should not be
interpreted as proof that every JSON translator is absent.

SQLite evidence for the three cells above, checked 2026-11-24 (full `test/pengdows.efcore.adonet.sqlite.Tests` run: 530 passed, 0 failed, 8 skipped):

- **Retry execution strategy:** upstream Microsoft SQLite has no provider-specific strategy; EF's default is non-retrying, so the
  upstream cell is `—`. pengdows does not register its retrying strategy for SQLite; it is opt-in, and
  `SqliteExecutionStrategyConformanceTests` covers it.
- **Identity insert / explicit generated values:** SQLite needs no identity-insert syntax, because an `AUTOINCREMENT` key accepts
  an explicit value. `A_temporary_integer_key_made_permanent_is_inserted_explicitly` and
  `Explicit_default_key_mixed_with_generated_identity_fails_on_save` (`SqliteDatabaseTests`) cover it.
- **Concurrency tokens:** the shared `Concurrency_conflict_is_detected` conformance test runs on `SqliteConformanceTests` and
  `LegacySqliteConformanceTests`.

## MySQL feature grid

Source baseline: [`mysql.md`](upstream-baselines/mysql.md). pengdows source:
[`MySqlDialect.cs`](../src/pengdows.efcore.adonet.mysql/MySqlDialect.cs),
[`MySqlMigrations.cs`](../src/pengdows.efcore.adonet.mysql/MySqlMigrations.cs),
[`MySqlSchemaReader.cs`](../src/pengdows.efcore.adonet.mysql/MySqlSchemaReader.cs).

| Feature | pengdows | Upstream Oracle/Pomelo | Direction / note |
|---|---:|---:|---|
| MySQL connection/provider setup | ✅ | ✅ | pengdows uses shared dialect registration. |
| Schema handling | ✅ | ✅ Pomelo | Shared core validation and identifier generation support `Throw`, `Ignore`, or `Translate`; MySQL defaults to `Throw`, as Pomelo does. |
| `DbDataSource` setup | ✅ | ◐ | pengdows surplus versus decompiled Oracle 10.0.12. |
| MySqlConnector driver | ✅ | — | pengdows driver lane. |
| Oracle MySql.Data driver | ✅ | ✅ | pengdows tests both drivers through one dialect. |
| No-backslash-escapes mode | ✅↑ | ◐ | Explicit pengdows dialect mode. |
| SingleStore mode | ✅↑ | ? | Explicit pengdows dialect mode. Real `singlestore/cluster-in-a-box` coverage (`SingleStoreAutoDetectTests`) verifies auto-detection plus EF identity-table creation, insert, query, and update. A full shared-suite attempt was blocked at schema setup because SingleStore rejected foreign-key DDL; there is no full-suite parity result. |
| Multiple statements / batch limits | ✅ | ✅ | pengdows max batch/parameter limits are explicit. |
| JSON scalar functions | ✅ | ✅ | `JSON_EXTRACT`, `JSON_UNQUOTE`, `JSON_SET`, casts. |
| JSON primitive collections / `JSON_TABLE` | ✅ | ✅ | Current EF10 shared tests are strong. |
| JSON provider-specific extension API | ✅ | ✅ Pomelo | The core `EF.Functions` surface matches the 14 overload entries in [`mysql.md`](upstream-baselines/mysql.md); the separate Microsoft and Newtonsoft packages expose JSON mapping and per-property change-tracking options. `MySqlJsonFunctionsTests`, `MySqlFunctionExecutionTests`, `MySqlMicrosoftJsonTests`, and `MySqlNewtonsoftJsonTests` cover both MySQL dialects. |
| Locking extensions | ✅ | ✅ Pomelo (local checkout) | `ForUpdate`/`ForShare`/`ForUpdateNoWait`/`ForUpdateSkipLocked` as query tags (`MySqlLocking.cs`); proven against a real conflicting lock, not just SQL text (`MySqlLockingExecutionTests`). |
| Upsert extensions | ✅ | ✅ Pomelo (local checkout) | `DbContext.UpsertAsync` (`MySqlUpsert.cs`), `INSERT ... ON DUPLICATE KEY UPDATE col = VALUES(col)` (the MariaDB-compatible form, not MySQL 8.0.19's row-alias form Pomelo's local branch uses). |
| Charset/collation model API | ✅ | ✅ Pomelo (local checkout) | `MySqlModelOptions.cs`: `HasCharSet`/`UseCollation` on `PropertyBuilder`, `EntityTypeBuilder`, `ComplexTypePropertyBuilder` and `ModelBuilder`, with `DelegationModes`, matching Pomelo's shape. |
| Full-text model/query API | ✅ | ✅ Pomelo (local checkout) | `MySqlFullTextTests.cs`: `IsFullText`, `EF.Functions.Match`/`IsMatch`. |
| Spatial core syntax | ◐ | ✅ | Checked against the engine, not just marked incomplete: `Relate`/`Boundary`/`PointOnSurface` are null for plain MySQL because MySQL 8 genuinely has no such function (MariaDB does, and already gets the real translation). `Covers` is not a MySQL-specific gap — it is not implemented for *any* dialect in this codebase (`SpatialSyntax.cs`'s `IsoFunctions` has no entry for it); closing it is a core-wide feature, not a MySQL fix. |
| Multi-table DML | ✅ | ✅ | pengdows dialect templates. |
| Auto-increment/generated columns | ✅ | ✅ | pengdows migration reorder/drop/add handling. |
| Expression defaults on TEXT/BLOB/JSON/GEOMETRY | ✅↑ | ✅ | pengdows migration-specific handling. |
| Schema reverse engineering | ✅ | ✅ | MySQL-specific information-schema reader. |
| Server-version feature gates | ✅ | ◐ | `MySqlDialect.ForServerVersion` gates LATERAL, window functions, `JSON_TABLE`, table constructors, regex functions, spatial options, expression defaults, descending indexes, and column rename. The selected read-only flags are now public through `MySqlDialect.ServerFeatures`; `MySqlServerVersionTests` covers threshold behavior. Handshake detection distinguishes MySQL/MariaDB and a version-comment probe identifies SingleStore. |
| Char-array trim translation | ✅ | ✅ | Fixed: `REGEXP_REPLACE` over an escaped character class (`FunctionSyntax.TrimCharacterSet`), not MySQL's substring-only `TRIM`. Neither Pomelo (declines to translate) nor Oracle's own provider (silently drops the characters, trims whitespace only — see `UPSTREAM_ISSUES.md`) gets this right. |
| `StringComparison` string methods | ✅ | ✅ Pomelo | Opt-in through `EnableStringComparisonTranslations`; shared core translates Equals, StartsWith, EndsWith, Contains, and IndexOf with constant or parameter comparison modes. MySQL uses binary strings for case-sensitive modes and `LOWER` for ignore-case modes. |
| PadLeft/PadRight translation | ✅ | ✅ | `LPAD`/`RPAD`; Oracle baseline supports these too. |
| MySQL 8.4 shared EF10 suite | ◐ | — | 29,923 passed, 0 failed, 425 skipped (measured 2026-12-05; see `mysql-mariadb-final.tsv`); remaining skips are catalogued in the skip audit. |

This grid records selected feature families; it is not a provider API parity
claim. The Pomelo inventory in [`mysql.md`](upstream-baselines/mysql.md) is
broader than the APIs listed here. The local MySQL provider already implements
Pomelo-shaped charset/collation delegation, Guid collation, and spatial
reference metadata, with DDL, migration, and annotation-code-generation
coverage (`MySqlDelegationTests`, `MySqlModelOptionsDdlTests`,
`MySqlMigrationExecutionTests`, and `MySqlAnnotationCodeGeneratorTests`).
Default CLR mapping choices are configurable on `MySqlDialect` through
`WithDefaultDataTypeMappings`, with tests for bool, DateTime, DateTimeOffset,
TimeSpan, and TimeOnly precision. Both MySQL options are also available by
their Pomelo names on the shared options builder:
`DefaultDataTypeMappings(...)` and `SchemaBehavior(...)`; dialect transformation
preserves any server-version settings already selected.
The schema policy is a shared-core capability so providers can use the same
validation and identifier generation path; MySQL configures its default and
translation behavior on an immutable dialect instance. `MySqlMetadataExtensions`
now exposes model charset, convention-aware model/entity delegation metadata,
GUID collation metadata, property spatial reference IDs, and the upstream
metadata accessors audited against Pomelo's published API. `MySqlEventId` now
exports the upstream validation, scaffolding, and migration event identifiers.
Pomelo's current scaffolding path itself logs general messages rather than
these provider event IDs; its migration default-value warning is used when an
unsupported default is omitted. Pengdows now emits that event and omits the
unsupported LOB default on old servers as Pomelo does. The core audit found no
safe provider-neutral code to move: MySQL's reader conversion handles Oracle `MySql.Data` quirks, while the
shared reader wrapper and dialect capabilities are already in core. Charset,
collation, spatial reference, and value-generation annotations carry MySQL
semantics, so they remain provider-owned. The JSON
function overload inventory matches the baseline; package-level behavior still
needs to be compared across every supported server and driver lane. The
DateDiff extension surface is already shared-core
behavior: all 12 units have nullable and non-nullable overloads for `DateTime`,
`DateTimeOffset`, and `DateOnly`, and MySQL maps every unit through
`TIMESTAMPDIFF` (with microsecond arithmetic for milliseconds, ticks, and
nanoseconds). The shared
EF10 black-box lane now
passes the owned JSON split-query case on MySQL after applying a composite-key
width convention; the MariaDB full-lane refresh did not produce a result
artifact. Nested complex and owned JSON equality
probes, optional-dependent JSON null/missing comparisons, nullable First/Last
aggregate comparisons, and previously skipped TPT table-sharing shapes now
pass against both MySQL and MariaDB. See the current skip audit and provider
audit for classified evidence.

## SQLite feature grid

Source baseline: [`sqlite.md`](upstream-baselines/sqlite.md). pengdows source:
[`SqliteDialect.cs`](../src/pengdows.efcore.adonet.sqlite/SqliteDialect.cs),
[`SqliteMigrations.cs`](../src/pengdows.efcore.adonet.sqlite/SqliteMigrations.cs).

| Feature | pengdows | Upstream Microsoft SQLite | Direction / note |
|---|---:|---:|---|
| Current SQLite dialect | ✅ | ✅ | Uses Microsoft.Data.Sqlite. |
| Pre-3.35 legacy dialect | ✅↑ | ◐ | Explicit pengdows `LegacySqliteDialect`. |
| Integer primary key value generation | ✅ | ✅ | Eligible single-column integer primary keys default to `AUTOINCREMENT`, matching Microsoft SQLite; explicit `None`, non-integer, composite, generated/default, and foreign-key exclusions are covered. |
| `RETURNING` capability/options | ✅ | ✅ | `UseSqlReturningClause(false)` fallback has fakeDb SQL-shape coverage and sync/async black-box coverage against Microsoft SQLite for trigger-updated generated values; default `RETURNING` remains covered by generated-key cases. |
| UDF/collation connection initialization | ✅ | ✅ | Decimal/regexp functions initialize both when EF opens a connection and when EF first adopts a caller-opened connection; paired black-box coverage passes with both adapters. |
| JSON1 scalar functions | ✅ | ✅ | SQL templates present. |
| `json_each` primitive collections | ✅ | ✅ | Requires SQLite JSON1/version support. |
| EF JSON owned/complex types | ✅ | ✅ | Sync/async owned JSON persistence/query and complex JSON filter/projection/`ExecuteUpdate` pass in the paired black-box suite. |
| Decimal-as-text arithmetic/UDFs | ✅ | ✅ | Exact comparisons, ordering, arithmetic, unary negation, Sum/Average/Min/Max, and distinct Sum use registered decimal functions/collation; high-precision results are verified by real-engine tests. |
| SQLite-specific EF functions | ✅ | ✅ | `Glob`, `Hex`, both `Unhex` overloads, both binary `Substr` overloads, and SQLite's `EF.Functions.Random` translation have SQL-shape coverage; supported functions execute against real SQLite. |
| Table rebuild migrations | ✅ | ✅ | Combined key/column rebuild SQL is covered; interleaved unrelated-table operations, row preservation, generated-column recomputation, and final indexes have real SQLite execution tests. Dependent views/triggers are not preserved by either provider's rebuild strategy. |
| Spatial / SpatiaLite / NTS | ✅ | ✅ | Dedicated `spatialite.Tests` uses the system SQLite linked to `mod_spatialite`; EF opens the connection and loads the module, then creates spatial metadata/columns, persists and reads GAIA geometry, and executes distance/intersection queries. |
| Schema reverse engineering | ✅ | ✅ | Public factory and real SQLite tests cover tables/views, keys/nullability, indexes/filters, foreign keys, typed defaults, collations, case-insensitive table selection, and generated SQL. Data-driven integer-width/sign, decimal, GUID, and date/time inference plus generated scaffold code round trips are verified. Pengdows preserves computed expressions that Microsoft currently returns empty. |
| Provider diagnostics API | ✅ | ✅ | SQLite event IDs and the conflicting value-generation event payload match the Microsoft SQLite public identifiers and metadata. |
| Lateral/correlated subquery behavior | ◐ | ✅ | A correlated derived table in a scalar subquery is written. Refused: a lateral (sibling) derived table, which SQLite cannot run, and a correlated JSON array inside a set operation, which SQLite evaluates once rather than per row (16 specification cases; see [`specification-results/SQLITE_REFERENCE_DIFF.md`](specification-results/SQLITE_REFERENCE_DIFF.md)). |

## SQL Server feature grid

Source baseline: [`sqlserver.md`](upstream-baselines/sqlserver.md). Local source:
[`SqlServerDialect.cs`](../src/pengdows.efcore.adonet.sqlserver/SqlServerDialect.cs),
[`SqlServerMigrations.cs`](../src/pengdows.efcore.adonet.sqlserver/SqlServerMigrations.cs).

| Feature | pengdows | Upstream Microsoft SQL Server | Direction / note |
|---|---:|---:|---|
| SQL Server connection/provider setup | ✅ | ✅ | Shared ADO.NET setup. |
| Compatibility-level option | ✅ | ✅ | `SqlServerDialect.ForCompatibilityLevel` selects gated T-SQL; see `SqlServerCompatibilityLevelTests`. |
| `APPLY` lateral joins | ✅ | ✅ | Local dialect. |
| `OPENJSON` primitive collections | ✅ | ✅ | Translations are gated at compatibility level 130; see `SqlServerCompatibilityLevelTests`. |
| JSON path/non-constant JSON support | ◐ | ✅ | Needs version-gated coverage. |
| Temporal tables/model API | ✅ | ✅ | `IsTemporal`, period/history configuration, conventions, and migration DDL; see `SqlServerTemporalTableTests`. |
| Temporal query operators | ✅ | ✅ | `TemporalAll`, `TemporalAsOf`, `TemporalFromTo`, `TemporalBetween`, and `TemporalContainedIn`; see `SqlServerTemporalTableTests`. |
| `rowversion` mappings | ✅ | ✅ | `[Timestamp]` maps to `rowversion`; real SQL Server test covers generated values and stale update/delete concurrency conflicts (`SqlServerRowVersionTests`). |
| Identity insert | ✅ | ✅ | Local SQL Server dialect. |
| Savepoints | ✅ | ✅ | `SAVE TRANSACTION` / rollback. |
| Spatial UDT/WKB integration | ✅ | ✅ | Local NTS package and dialect binding. |
| Full-text search | ◐ | ✅ | `FreeText`/`Contains` and language-term overloads translate with SQL-shape and argument-validation tests; real full-text-service execution is not yet proven. |
| Vector search | ❌ | ✅ | Provider-owned/newer API gap. |
| HierarchyId | ❌ | ✅ | Provider-owned gap. |
| Bulk copy / bulk loader | ✅ | ✅ | Local reusable loader/conformance path. |
| SQL Server migrations | ✅ | ✅ | Core path present; provider metadata surface incomplete. |
| Table and column comments | ✅ | ✅ | Stored as `MS_Description` extended properties by migrations. |
| Schema reverse engineering | ◐ | ✅ | Needs full metadata comparison. |

## PostgreSQL feature grid

Source baseline: [`postgresql.md`](upstream-baselines/postgresql.md). Local source:
[`PostgreSqlDialect.cs`](../src/pengdows.efcore.adonet.postgresql/PostgreSqlDialect.cs),
[`PostgreSqlIntervalReader.cs`](../src/pengdows.efcore.adonet.postgresql/PostgreSqlIntervalReader.cs).

| Feature | pengdows | Upstream Npgsql | Direction / note |
|---|---:|---:|---|
| PostgreSQL connection/provider setup | ✅ | ✅ | Shared ADO.NET setup. |
| PostgreSQL version gates | ❌ | ✅ | Major gap for version-dependent SQL. |
| Schemas / current schema | ✅ | ✅ | Local dialect. |
| JSONB mapping and path queries | ✅ | ✅ | Core JSONB templates present. |
| JSON helper extension API | ❌ | ✅ | Provider-owned API gap. |
| PostgreSQL arrays | ◐ | ✅ | Integer-array column `Contains`, `int[]` parameter collections, and string/boolean array-column `Contains` pass real PostgreSQL tests and paired black-box tests against Npgsql. Parameter type names canonicalize common PostgreSQL aliases (for example `INTEGER[]` to `int4[]`). Npgsql's full array conversion/operator surface remains open. |
| Array conversions | ◐ | ✅ | EF primitive-collection `ElementType().HasConversion<string>()` now converts enum arrays to `text[]`, round-trips, and supports `Contains` against Npgsql. `HasPostgresArrayConversion` is obsolete with an error in Npgsql 10; the standard EF API is the current target. More converter types/nullable elements remain open. |
| Ranges | ◐ | ✅ | Native scalar range mappings, literals, parameters and range arrays are covered; Npgsql's full range operator surface remains open. |
| Multiranges | ❌ | ✅ | Provider-owned/versioned gap. |
| Network types (`inet`, `cidr`, `macaddr`) | ◐ | ✅ | `IPNetwork`/`cidr` round-trip is covered; `inet` and `macaddr` mapping breadth remains incomplete. |
| Full-text search | ❌ | ✅ | Provider-owned gap. |
| Trigram/fuzzy matching | ❌ | ✅ | Provider-owned extension gap. |
| PostgreSQL extensions/migrations | ❌/◐ | ✅ | No equivalent `HasPostgresExtension` surface. |
| `xmin` concurrency | ◐ | ✅ | Generic concurrency exists; system-column mapping not proven. |
| Infinity DateTime conversions | ✅ | ✅ | Date and timestamp min/max sentinels round-trip as PostgreSQL `infinity`/`-infinity`; SQL literals and parameter sentinels are unit-covered, with paired live black-box coverage against Npgsql. |
| UTC-only DateTimeOffset | ✅ | ✅ | Nonzero offsets to `timestamptz` now fail like Npgsql; real PostgreSQL provider and paired live black-box tests verify rejection. |
| Interval materialization | ✅ | ✅ | PostgreSQL reader handles month-bearing intervals explicitly, preserves negative day/time spans, reads one-microsecond intervals as 10 ticks, and passes NULL through; provider tests cover buffered and async reads, with black-box null/precision checks against Npgsql. |
| PostgreSQL bulk loading | ✅ | ✅ | Local bulk loader. |
| Null ordering | ✅ | ✅ | Local dialect. |
| NTS/spatial | ❌ | ✅ | No PostgreSQL NTS package surface. |

## DuckDB feature grid

The complete DuckDB API and behavior parity tracker is
[`DUCKDB_PARITY_PLAN.md`](DUCKDB_PARITY_PLAN.md); this grid is only a compact
summary. Its target inventory is the skuirrels provider's full public surface.

Source baseline: [`duckdb.md`](upstream-baselines/duckdb.md). Local source:
[`DuckDbDialect.cs`](../src/pengdows.efcore.adonet.duckdb/DuckDbDialect.cs),
[`DuckDbDbContextOptionsBuilderExtensions.cs`](../src/pengdows.efcore.adonet.duckdb/DuckDbDbContextOptionsBuilderExtensions.cs).

| Feature | pengdows | Upstream DuckDB fork | Direction / note |
|---|---:|---:|---|
| DuckDB connection/provider setup | ✅ | ✅ | Shared ADO.NET setup. |
| LIST / primitive collections | ◐ | ✅ | Explicit nullable `INTEGER[]` mapping, DDL, save/readback, null versus empty values, `Contains`, count, indexing, and in-place mutation pass real-engine and paired black-box tests. Additional element types, parameter-list predicates, and the broader EF primitive-collection matrix remain open. |
| STRUCT / composite columns | ◐ | ✅ | Required and nullable root complex properties, nested required values, leaf/nested field-name overrides, `[UseStructMapping]`, standalone scalar `HasStructField` paths, generated DDL and generated-key `RETURNING`, inserts, materialization, field projection/filter, partial updates, and updating a populated STRUCT root to `null` pass local and paired black-box tests. Nullable nested values, STRUCT foreign-key paths, migrations/scaffolding, and full query/update shapes remain open. |
| JSON functions/mapping | ◐ | ✅ | Repeated generic JSON store-type failures remain. |
| Row-value/analytic features | ◐ | ✅ | Shared row-value handling exists; DuckDB `SplitPart`, `StandardDeviationSample`, tuple comparison operators, `Regex.IsMatch`, and UUID v4/v7 translation have focused/live coverage. `ArgMin`/`ArgMax` and the complete analytic behavior matrix remain open. |
| Parquet / CSV / JSON file query roots | ◐ | ✅ | Builder roots for all three sources compose with EF queries and live reads pass. Reference attributes/metadata helpers remain open. |
| Extension load/install policy | ❌ | ✅ | No provider-owned extension configuration surface. |
| Secret-safe connection configuration | ❌ | ✅ | No `ConfigureConnection` hook in the DuckDB provider. |
| DuckLake catalog profile and time travel | ❌ | ✅ | DuckLake options, attachment, maintenance, and snapshot query roots are absent. |
| Encrypted database profile | ❌ | ✅ | No encrypted attachment or key-provider API. |
| Quack remote connections/server | ❌ | ✅ | No Quack options or remote server/diagnostic APIs. |
| SaveChanges bulk batching controls | ❌ | ◐ | No provider-specific batching options; shared batching behavior only. |
| Migration table rebuild workflow | ❌ | ◐ | No opt-in table-rebuild implementation. |
| Stored procedures | ❌ | ❌ | Explicit engine limitation. |
| Savepoints | ❌ | ❌ | Explicit local/engine limitation. |
| Sequences / auto-increment | ✅ | ✅ | Sequence-backed identity DDL, generated-key readback, and native sequence tests exist. |
| Spatial/NTS | ❌ | ✅ | No DuckDB spatial syntax or provider NTS integration in this checkout. |
| Time travel query roots | ❌ | ✅ | DuckLake-specific; DuckLake profile is absent. |

## Local-surplus shortlist

These are the clearest cases where pengdows has something the corresponding
upstream provider does not expose in the checked-in baseline:

1. MySQL `DbDataSource` support and one dialect tested against both
   MySqlConnector and MySql.Data.
2. MySQL explicit `NoBackslashEscapes` and `SingleStore` dialect variants.
3. SQLite's explicit current/legacy dialect split for pre-3.35 engines.
4. PostgreSQL's reusable interval reader interceptor and shared dialect-level
   interval subtraction path, pending tests and commit.
5. DuckDB's sequence-backed identity path, partial LIST/STRUCT mappings, and
   the focused functions added in this parity pass.
6. Across all providers, a single reusable ADO.NET implementation for
   connection/data-source setup, migrations, scaffolding, SQL generation, type
   mapping, retries, and conformance tests.

These surplus rows are implementation advantages, not proof that the associated
feature is fully production-verified. The next audit pass should turn every `◐`
and `?` into a test-backed `✅`, `❌`, or explicitly documented limitation.
