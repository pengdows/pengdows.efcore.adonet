# Feature gaps: what is still to fix or implement

Status as of 2026-10-30. Each item says where it came from, because the sources differ in strength:

- **Measured:** a failing case in the shared EF Core 10 conformance suite (`pengdows.efcore.conformance`), with the reference
  provider passing it or the reference failing it too.
- **Matrix:** a cell in [`UPSTREAM_FEATURE_MATRIX.md`](UPSTREAM_FEATURE_MATRIX.md) (dated 2026-10-28). Those cells have not all been
  re-checked against current code, so some may already be closed.
- **Known limit:** a database or driver restriction, not a provider defect.

## 1. Measured by the conformance suite

| # | Item | Engine | Status |
|---|---|---|---|
| C1 | Serializable isolation: `BeginTransaction(IsolationLevel.Serializable)` throws. DuckDB.NET accepts only Unspecified and Snapshot. | DuckDB | Open. Decision taken: leave failing and documented. The fix is a shared-test gate change, which is off the table. Known limit. |
| C2 | Savepoints are declared unsupported on DuckDB. The skuirrels reference declares them supported and fails. | DuckDB | Reference-side error, not a pengdows gap. Pengdows is correct. |
| C3 | Collection-mode capability: pengdows declares `parameterized-collection-modes` supported, the skuirrels reference declares it unsupported. | DuckDB | Reference declaration to align. The two sides run different case sets until it is. |
| C4 | Native-type probes need the driver's `DataTypes` and `DataSourceInformation` metadata. Released DuckDB.NET 1.5.6.1 has neither; Giorgi's `develop` checkout has both. The skuirrels reference therefore runs 478 cases to pengdows's 596. | DuckDB | Driver dependency. Pengdows uses the develop checkout; the references use their own packages. |
| C5 | DuckDB `ElementAt` and `ElementAtOrDefault` with a negative index: DuckDB rejects the negative LIMIT/OFFSET. SQLite fails the same tests. | DuckDB | Open. The expected behaviour is the spec's, and a fix may need translation work. |
| C6 | Entity type configuration test (generic): the shared test runs its own raw ADO.NET command with `@id`, and DuckDB needs `$`. | DuckDB (test defect) | Shared-test defect. Not a pengdows fix. |
| C7 | TPT `SaveChanges` affected-count: pengdows returns 4 where EF expects 2. Microsoft's SQLite provider fails the same test. | DuckDB, SQLite (shared) | Unresolved. Possibly EF's commands-versus-entries count. Not changed. |
| C8 | Migration `ALTER TABLE` with dependent indexes or foreign keys. | DuckDB | Known limit. Already documented in the DuckDB fixture's known gaps. |
| C9 | Foreign-key cascade and delete behaviour when rows are deleted earlier in the same transaction. | DuckDB | Known limit, documented in the DuckDB fixture. |
| C10 | `Index`, `Take(range)`, and `ElementAt(Index from-end)` are untranslatable for relational providers. | All | EF limit, shared by the reference. |
| C11 | The `DROP DATABASE ... WITH (FORCE)` leak: pooled connections killed by a forced drop were handed out dead. | PostgreSQL | **Closed** (2026-10-30). The core clears the pool after a drop as well as before. |
| C12 | Column comments: `COMMENT ON COLUMN` was not emitted. | PostgreSQL | **Closed** (2026-10-30). |

## 2. Matrix gaps (shared EF/ADO.NET families, from the 2026-10-28 matrix)

Each row is a feature the upstream provider has and pengdows is partial or missing for, per that matrix. Re-check before work starts.

| # | Feature | Engines (matrix status) | Notes |
|---|---|---|---|
| M1 | EF JSON complex and owned types | SQLite ❌, SQL Server ❌, DuckDB ❌, MySQL ◐ (measured 2026-10-31: 1,501 of 1,574 JSON specs passed before attribution; the 2 lazy-loading proxy decimal cases and the compiled-model cases are now attributed skips; the 4 unsigned 64-bit enum cases are attributed to `MySqlUnsignedEnumJsonTests`, which round-trips 0, 1, null and the maximum exact through EF; the MySQL JSON specs now run 567 passed, 0 failed, 4 skipped with reasons), PostgreSQL ◐ | Largest gap. The matrix says many current spec failures happen before SQL translation because the test model lacks the provider's JSON store type. That means part of this may be test-lane configuration, not translation. Needs a cell-by-cell check. |
| M2 | Retry execution strategy | SQLite ◐, SQL Server ◐, PostgreSQL ◐ | Partial. |
| M3 | Multiple active readers | Capability-driven: the lazy-loading cases skip where the host's `SupportsMultipleActiveReaders` is false (MySQL, MariaDB, PostgreSQL: one open reader per connection, confirmed by a raw Npgsql probe); SQL Server, SQLite and the flat file run them | MySQL is not a to-do: MySQL's protocol has one open result set per connection, and MySqlConnector has no multiple active readers. The specification suites skip it as `[SKIP:MySQL]`. |
| M4 | Stored procedures | MySQL ✅ (measured 2026-10-31: 44 passed, 6 skipped with `[SKIP:MySQL]` reasons, 0 failed, of 50); SQL Server ◐, PostgreSQL ◐ | MySQL procedures have no return value, and a procedure's outputs come back as a result set, so the six skipped cases are real engine limits. The "not yet provided" messages in the old results were stale. |
| M5 | Sequences and generated keys | DuckDB ◐ | Partial. |
| M6 | Identity insert and explicit generated values | SQLite ◐, PostgreSQL ◐ | Partial. |
| M7 | Concurrency tokens | MySQL ✅ for the concurrency-token groups (checked 2026-10-31); SQLite ◐, SQL Server ◐, PostgreSQL ◐ | The MySQL failures in `docs/specification-results/MySql.tsv` for these groups are stale: `ConcurrencyCheckAttribute_throws_if_value_in_database_changed`, `Can_insert_dependent_with_just_one_parent` and the shared-concurrency-token table splitting pass on the current code. The remaining "not yet provided" stored-procedure concurrency cases belong to M4. |
| M8 | Rowversion / system-version token | MySQL ✅ (`MySqlRowVersionTests`), SQL Server ✅ (`SqlServerRowVersionTests`), PostgreSQL ◐ (`xmin`) | Verified present; the earlier ❌ was stale. |
| M9 | Migrations SQL generation | SQLite ◐, PostgreSQL ◐, DuckDB ◐ | Partial. PostgreSQL's table and column comments are closed (C12); the rest is open. |
| M10 | Database scaffolding and schema reader | SQLite ◐, SQL Server ◐, PostgreSQL ◐, DuckDB ? | Partial. |
| M11 | Bulk insert, update, and delete | MySQL ◐ (485 of 487 bulk-update specs pass; the one open case is `Update_with_RightJoin`), DuckDB ◐ | The MySQL failures recorded in `MySql.tsv` for bulk update are stale (checked 2026-10-31). The open case: an UPDATE over a RIGHT JOIN. The core rewrites a right join as a swapped left join, which is right for SELECT but may change the UPDATE target; to confirm from the generated SQL before changing anything. |
| M12 | EF primitive collections | SQLite ◐, SQL Server ◐, PostgreSQL ◐ (improved 2026-10-30, see below), DuckDB ◐ native LIST | Partial. |
| M13 | NTS and spatial base integration | MySQL ◐, SQLite ❌, PostgreSQL ❌ | Missing on two engines. |
| M14 | Retry, and other items marked `?` in the matrix | Various | Not audited. |

**PostgreSQL primitive collections (M12), partly closed 2026-10-30:** arrays of named types and ranges now build a model and
round-trip without a store type (`PostgreSqlNativeTypeTests`). Still open: a model that names no store type for a collection whose
element has more than one PostgreSQL type (for example `uint`, `decimal`, and `DateTime` ranges) fails, by design.

## 3. Feature families pengdows already has that the matrix marks ahead of upstream

These are not gaps. Listed so the matrix can record them: `DbDataSource` overloads (MySQL), and reusable cross-provider forms that
upstream does not offer.

## 4. Things this document does not cover

- Features outside the shared conformance suite and the matrix: for example scaffolding output fidelity, performance, and the
  translation of every LINQ operator on each engine. Those need their own audits.
- The `pengdows.crud` type gaps (TYPE-023 to TYPE-029 in its `FUTURE_WORK.md`) are a separate library and are tracked there.
- SQL Server's two savepoint-release cases are upstream-only failures (the reference fails them, pengdows passes). They are not
  gaps here.

## 5. Next steps

1. Re-audit the matrix cell by cell against current code, and mark each M-item closed, open, or not applicable.
2. Start with M1 (EF JSON complex and owned types): check how much of it is test-lane configuration, then how much is translation.
3. Decide C3 with the skuirrels maintainers, or align the reference declaration ourselves.
4. Decide C5 (negative `ElementAt`) and C7 (TPT count) against the spec, not against any provider's behaviour.

## 6. Re-audit against the code (2026-10-30)

First pass, by grep for implementation and tests. "Verified" means the code exists and a test covers it; it does not mean every
matrix cell is correct. Items not listed here still need a per-feature check.

| # | Finding | Evidence |
|---|---|---|
| M2 | Retry strategy is implemented in core. The matrix's partial status is out of date; a per-provider retry test is still needed. | `AdoNetRetryingExecutionStrategy.cs`, `ExecutionStrategyConformanceTests.cs` |
| M3 | Multiple active readers: the dialect flag exists, set for FlatFile and per-connection-string for SQL Server. MySQL leaves it off, which is correct: the database has no second open result set on one connection, and the specification suites skip those cases as `[SKIP:MySQL]` (`Overrides/MySql/LazyLoadProxy.cs`). PostgreSQL still to decide. | `AdoNetDialect.cs`, `SqlServerCapabilities.cs`, `FlatFileDialect.cs`, `Overrides/MySql/LazyLoadProxy.cs` |
| M4 | Stored procedures: the flag is `false` for FlatFile and DuckDB, and no MySQL, SQL Server or PostgreSQL stored-procedure support is visible. | `ProviderConformanceTests.cs` gates on it |
| M5 | Sequences: DuckDB has migration and sequence code; MySQL has a schema reader entry. | `DuckDbMigrations.cs`, `MySqlSchemaReader.cs` |
| M6 | Identity insert: SQL Server implements `IdentityInsertSyntax`. No SQLite or PostgreSQL implementation. | `SqlServerDialect.cs:176` |
| M8 | Rowversion: **verified as present**, with tests on MySQL and SQL Server. The matrix row was out of date and is corrected. | `MySqlRowVersionTests.cs`, `SqlServerRowVersionTests.cs` |
| M1 | JSON complex and owned types: tests exist on SQLite, DuckDB, PostgreSQL, MySQL and the core. The matrix's ❌ on SQLite, SQL Server and DuckDB needs checking against these tests. | `JsonTests.cs`, `DuckDbJsonTests.cs`, `PostgreSqlJsonTests.cs`, `MySqlModelOptionsDdlTests.cs` |

**Result:** of the 14 matrix items, M2 and M8 are shown to be implemented, and M1 has tests the matrix doesn't credit. M3, M4, M5 and M6
are partial and need per-engine work. M7, M9 to M14 haven't been checked yet.

**Not done in this pass:** implementing any remaining item. Each needs its own test-first change in the matching provider, and
several (M3 MySQL and PostgreSQL, M4 across three engines, M6 on SQLite and PostgreSQL) are real multi-day work. Doing them in one
pass would not meet the repo's test-first rules.

## 7. Bulk operations on the native driver tools (2026-10-30)

- **MySQL bulk insert:** now uses MySqlConnector's `MySqlBulkCopy` (`MySqlBulkLoader`), as SQL Server uses `SqlBulkCopy` and
  PostgreSQL uses binary `COPY`. The native copy needs `AllowLoadLocalInfile=true` on the client and `local_infile` on the server;
  without the client option the loader falls back to multi-row INSERT. It isn't on by default, because `LOAD DATA LOCAL` lets the
  server ask the client for local files. Tests: `MySqlBulkLoaderTests` (4), including a round trip through the native path.
- **Still open:** DuckDB bulk insert uses multi-row INSERT; DuckDB.NET's Appender is the native tool and is not yet wired in.
  Bulk update and delete have no native driver tool in any provider here, so they stay SQL; `BulkDelete` isn't implemented
  (matrix M11).

## MySQL status, measured 2026-12-05

- **Full MySQL specification run:** 29,923 passed, 0 failed, 425 skipped of 30,348. The exact skip reasons are listed in `specification-results/mysql-skip-audit-2026-12-05.tsv`.
- **JSON equality:** MySQL and MariaDB now pass nested complex and owned JSON equality checks, including JSON null; see the updated MySQL and MariaDB specification overrides and the current full-run ledger.
- **M13, spatial:** `Covers` and `CoveredBy` are now standard predicates (`ST_Covers`, `ST_CoveredBy`) in the core's spatial table. MySQL and SQL Server decline them, with attributed skips. `Relate` on MySQL is an attributed skip for MySQL's missing `ST_Relate`; `Boundary` and `PointOnSurface` pass on MySQL.
- **Server-version gating:** built and tested. `MySqlServerFeatures` turns each MySQL and MariaDB feature on or off from the detected version (`MySqlServerVersionTests`, 30 of 30 pass). SingleStore is detected separately, by its handshake and version comment.
- **Not MySQL, still open:** the other providers' full runs haven't been repeated since these changes, and PostgreSQL's M3 is still undecided.

## MySQL real-server verification, measured 2026-12-05

- The MySQL/MariaDB provider test project passed **729, failed 0, skipped 3 of 732** against its Testcontainers fixtures. All three skips are the unsupported cross-schema history-table scenario on schema-less MySQL/MariaDB.
- The latest recorded EF Core 10 runs passed on **MySQL 8.4: 29,923 passed, 0 failed, 425 skipped of 30,348**, and **MariaDB 11.4: 29,070 passed, 0 failed, 1,273 skipped of 30,343**.
- Commands and durations are recorded in [`mysql-mariadb-final.tsv`](specification-results/mysql-mariadb-final.tsv).
