# Upstream provider completeness audit

Status: working audit, started 2026-10-28 and re-audited 2026-11-18. This document records a comparison of
`pengdows.efcore.adonet` with the provider-specific EF Core surfaces in this
repository's upstream inventories and with the local MySQL comparison lanes.
It is intentionally broader than a PR review: the repository had unrelated
uncommitted changes when the audit began, and those changes were preserved.

The row-by-row implementation grid is in
[`UPSTREAM_FEATURE_MATRIX.md`](UPSTREAM_FEATURE_MATRIX.md).

## Scope and evidence

The comparison separates three questions that are easy to conflate:

1. Does the dialect implement the shared EF Core relational/ADO.NET contract?
2. Does it match behavior that the database and driver actually support?
3. Does it reproduce every provider-owned extension API?

The third question is not automatically a defect. Provider-owned features such
as PostgreSQL ranges, SQL Server temporal tables, or DuckDB external-file query
roots do not belong in the common ADO.NET abstraction unless they are designed
as an explicit provider extension. They are nevertheless recorded here so the
direction of the gap is visible.

Evidence used:

- Provider inventories in [`docs/upstream-baselines`](upstream-baselines/README.md)
  and the source under `src/pengdows.efcore.adonet.*`.
- EF Core 10.0.11 / Npgsql 10.0.3 / DuckDB.NET 1.5.6.1 package metadata in
  [`Directory.Packages.props`](../Directory.Packages.props).
- The MySQL comparison and specification records, including
  [`mysql-full-review.tsv`](specification-results/mysql-full-review.tsv).
- The historical provider result ledgers. Their totals are evidence of current
  harness behavior only; they are not normalized provider-quality scores. In
  particular, JSON fixtures without a provider-specific store type, unsupported
  upstream tests, and intentionally skipped database features must not be read
  as local regressions.

## Executive result

| Provider | Shared-contract position | Main upstream-side gap | Main local-side gap / risk | Audit confidence |
|---|---|---|---|---|
| MySQL | Strong for MySQL 8.4 + MySqlConnector | Some Oracle/Pomelo-owned mapping/configuration APIs remain unreproduced | Version-specific SQL is gated for MySQL/MariaDB; provider-owned and SingleStore-wide behavior still need broader evidence | High |
| SQLite | Broad core dialect, but not complete | SQLite provider options, UDF/collation plumbing, RETURNING conventions, and some NTS/SpatiaLite surface remain richer | JSON model validation and old/new SQLite capability split need current full-suite evidence | Medium |
| SQL Server | Broad core dialect with bulk/spatial/JSON foundations | Graph, hierarchyid, vector, richer JSON, and additional metadata APIs | Rowversion, temporal DDL/querying, compatibility-level gating, and full-text SQL translation exist; full-text service execution and other provider-owned APIs remain open | Medium |
| PostgreSQL | Broad core dialect with JSON and interval work | Arrays, ranges/multiranges, network types, full-text, extensions, Npgsql-specific version gates and mappings | No PostgreSQL server-version capability surface; DateTimeOffset/interval boundary behavior needs proof | Medium |
| DuckDB | Core relational provider with partial native LIST/STRUCT support | Provider-owned skuirrels APIs for DuckLake, encryption, Quack, file query roots, extension lifecycle, and tiered storage are absent in the checked-in source | Shared JSON/complex mapping, native type/operator breadth, and substantial provider APIs remain open | Medium |

## MySQL: “complete” is contract-complete, not provider-surface-complete

The current MySQL full review records **29,923 passed, 0 failed, 425 skipped
of 30,348** on MySQL 8.4 with MySqlConnector 2.6.2. The refreshed MariaDB 11.4
run records **29,070 passed, 0 failed, 1,273 skipped of 30,343** after restoring
five known LIMIT-order skips. The archived MySQL provider-owned test result records
**729/732**, with three skips (2026-12-05). This supports the claim that
the exercised EF Core 10 shared surface is in good shape for these server and
driver combinations, while provider-owned API parity and SingleStore remain open.

The broad suite evidence does not establish full parity: MySQL has 425 skips and
MariaDB has 1,273. The MySQL skip audit classifies
these as upstream EF issue skips, engine or fixture limits, and provider
behavior differences; the audit is at
[`mysql-skip-audit-2026-12-05.tsv`](specification-results/mysql-skip-audit-2026-12-05.tsv).
The nested complex JSON structural equality and nested owned-JSON null equality
cases now pass on both servers. Optional-dependent JSON null/missing
comparisons and nullable First/Last aggregate comparisons also pass on both
servers. The previously skipped TPT table-sharing shapes now pass on both
servers after removing a test-only generated-column default that caused EF to
materialize absent optional dependents. The owned split-query case now passes
after adding a model-finalizing key-width convention for composite keys, which
keeps unbounded string key columns within InnoDB's 3072-byte index limit. The
refreshed MariaDB run did not produce a TRX, so its previous verified counts
remain the latest evidence.
The shared suite also has version/capability and execution combinations outside
the tested MySQL 8.4 and MariaDB 11.4 lanes. MySql.Data now has a fresh full
specification run (30,349 selected: 29,630 passed, 293 failed, 426 skipped) as
well as the passing JSON and provider-conformance slices below. The full driver
lane is not green: 148 failures repeat lost fractional seconds on timestamps,
27 repeat the same issue for ancient dates, with the remaining failures spread
across driver exception behavior, diagnostic text, schema-dependent generic
fixtures, and several SQL/value differences. Thirteen standard EF assertions
also expect generic `StringComparison` translation-failure wording, while the
provider deliberately reports its opt-in `EnableStringComparisonTranslations`
API; the message is covered by a provider test and is retained. These failures
are not reflected in the MySqlConnector parity total.

The comparison still found directional gaps:

- Local pengdows supports connection strings, `DbConnection`, and `DbDataSource`
  plus two ADO.NET drivers; Oracle's EF provider exposes a narrower connection
  overload set, while Pomelo exposes a much larger MySQL/MariaDB-specific model,
  JSON, locking, upsert, charset/collation, full-text, spatial, and scaffolding
  API surface.
- Fixed since this audit was written: char-array `Trim`/`TrimStart`/`TrimEnd` now translate to a regex character class
  (`FunctionSyntax.TrimCharacterSet`, MySQL's dialect using a regex-replace function), proven against MySqlConnector,
  MySql.Data and MariaDB. This claim was itself inaccurate: Oracle's provider does not correctly translate a
  multi-character trim set either — it silently drops the trim-character argument and trims whitespace only, producing
  wrong results with no error. Pomelo declines to translate the call at all rather than risk a wrong answer. Neither
  upstream provider was a correctness bar worth matching here.
- MySQL now has a local `MySqlServerFeatures` capability set and
  `ForServerVersion` dialect factory for MySQL and MariaDB; its read-only
  feature flags are exposed as `MySqlDialect.ServerFeatures` for application
  version checks. The remaining
  version-related evidence gap is a full conformance run on SingleStore. A real
  SingleStore smoke test now verifies auto-detection and EF identity-table
  creation, insert, query, and update; broader engine-specific behavior remains
  unverified.
- The historical MySql.Data JSON run had two materialization failures where the
  driver returned `MySqlUInt64` when EF requested `byte`. The current
  `MySqlDataValueReader` converts narrow integer reads; direct MySql.Data tests
  cover narrow/wide casts plus `DateOnly`/`TimeOnly` reads in buffered and async
  query modes ([`MySqlValueReadTests.cs`](../test/pengdows.efcore.adonet.mysql.Tests/MySqlValueReadTests.cs)).
  The full 492-case MySql.Data JSON query slice has now passed with 464 passed,
  0 failed, and 28 skipped. It includes the formerly failing projection in
  both sync and async modes. The existing MySql.Data provider-conformance
  slice passed 145 tests with one expected schema-less migration skip (146
  total), including driver-specific value reads and backslash handling. These
  slices do not establish the full shared specification lane; the current broad
  MySql.Data run has 293 failures. Its largest temporal cluster is under
  investigation because MySqlConnector passes the equivalent MySQL 8.4 suite.
- A version-gate review found that the locking extension had emitted modern
  syntax on older MySQL/MariaDB servers. It now uses `LOCK IN SHARE MODE` where
  `FOR SHARE` is unavailable and refuses unsupported `NOWAIT`/`SKIP LOCKED`
  requests. The focused server-version suite passes 42/42, including each
  syntax boundary. MySQL adds these clauses in 8.0.1; MariaDB supports NOWAIT
  from 10.3 and SKIP LOCKED from 10.6.

The local Pomelo checkout is an EF10 development branch, not a released upstream
EF10 baseline. The public Pomelo release line remains EF9-compatible, and EF10
support is tracked in [issue #2007](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/issues/2007)
and [issue #2050](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/issues/2050).
Therefore the Pomelo comparison is useful for API and translation discovery but
is not a stable compatibility oracle.

## SQLite

The upstream inventory in [`sqlite.md`](upstream-baselines/sqlite.md) describes
the provider-owned surface. Local source now covers its public options,
metadata, diagnostic identifiers, and SpatiaLite/NTS entry points. Local source
also has SQLite JSON mapping/query support, decimal-as-text mappings and arithmetic functions,
SpatiaLite syntax/loading/migration integration, a pre-3.35 legacy dialect,
and `UseSqlReturningClause` fallback behavior.

The latest 645-case SQLite comparison (EF Core 10.0.14, 2026-11-21) has 604
Microsoft-reference passes, and pengdows passes all 604: zero reference-pass
gaps and zero candidate-only failures. Two BigInteger predicate failures are
shared with Microsoft SQLite; 34 cases are skipped on both. This closes the old
JSON-mapping diagnosis for the covered owned/complex cases. The much older
28,010-case ledger below
is historical and must not be used as current parity evidence.

SQLite decimal `TEXT` values now compare and order numerically through
`ef_compare` and `EF_DECIMAL`; addition, subtraction, multiplication, division,
modulo, negation, Sum/Average/Min/Max, and distinct Sum use decimal UDFs to
preserve precision. High-precision provider integration tests pass, and the
paired black-box decimal behavior test passes against Pengdows and Microsoft
SQLite.

SQLite function and collation registration now also covers caller-opened
connections when EF first obtains the connection. A provider integration test
and paired conformance tests against Pengdows and Microsoft SQLite verify
numeric decimal ordering over an already-open connection.

SQLite value generation now uses the upstream default strategy for eligible
single-column integer primary keys: `AUTOINCREMENT`. Explicit strategy
annotations override the default, and the default excludes foreign keys,
composite keys, defaults, computed columns, and non-integer mappings.

SQLite reverse engineering now recovers computed-column expressions from the
table DDL in `sqlite_master`. The public `IDatabaseModelFactory` contract passes
against both adapters while recording the current reference behavior: Microsoft
EF SQLite returns an empty expression for the same generated column; Pengdows
returns the expression, enabling scaffolding to preserve it. This is a tested
metadata improvement beyond the reference behavior, not strict parity.

SQLite parity evidence and engine boundaries:

- SQLite table rebuild generation now has a regression test for an unrelated
  table operation interleaved between changes to the rebuilt table. A real
  SQLite execution test now applies the interleaved rebuild, preserves existing
  row data, and verifies the final indexes. Generated-key behavior is covered
  separately by the existing migration and value-generation tests. As in
  Microsoft EF SQLite's rebuild strategy, dependent views/triggers are not
  preserved by rebuilding a table.
- The `RETURNING` opt-out/re-enable paths have provider unit tests, and the
  trigger fallback has paired sync/async black-box coverage. Caller-opened
  connection initialization now passes with both current and legacy dialects.
  SpatiaLite/NTS SQL mappings and aggregates have broader member and
  null-semantics tests. A dedicated system-SQLite-linked test project now
  verifies extension loading, EF spatial schema creation, geometry
  persistence/materialization, distance, and intersection. The public
  reverse-engineering factory has real SQLite coverage for tables/views,
  partial indexes, foreign keys, key nullability, typed literal defaults,
  collations, case-insensitive table selection, computed SQL, integer width and
  signedness aliases, and data-driven decimal/GUID/date/time inference. The
  generated scaffold context and entity compile, then round-trip a seeded row
  through both provider adapters. Computed-expression preservation remains a
  tested metadata improvement over Microsoft's empty expression. The public
  SQLite event identifiers and conflicting-generation diagnostic payload now
  match Microsoft's exported diagnostics contract.

Pengdows' two shared-suite failures are BigInteger constructor predicates,
which also fail on Microsoft SQLite and are handled by the shared query
translation layer. Pengdows passes five additional cases that fail on
Microsoft SQLite. SQLite cannot execute lateral/Apply joins; both providers
reject those shapes. Table rebuilds invalidate dependent views and triggers in
both providers. These are reference limitations rather than Pengdows-only
parity gaps.

The current upstream options-builder inventory declares no SQLite-specific
options methods, so an engine-version/JSON1 options object is not counted as a
parity gap. Pengdows' explicit current and pre-3.35 dialect selection is a
local capability beyond that narrow options surface.

## SQL Server

The local dialect already has substantial SQL Server-specific machinery:
`APPLY` lateral joins, `OPENJSON`, spatial UDT binding, identity insert,
savepoints, bulk loading, and SQL Server migrations. That is a strong foundation.

The earlier inventory prose is stale: local SQL Server now has
`SqlServerDialect.ForCompatibilityLevel`, rowversion mapping with generated
values and concurrency checks, temporal model conventions and migration DDL,
and all five temporal query operators. Dedicated coverage is in
`SqlServerCompatibilityLevelTests`, `SqlServerRowVersionTests`, and
`SqlServerTemporalTableTests`. Full-text `FreeText`/`Contains` overloads also
exist with SQL-shape and argument-validation coverage in
`SqlServerDbFunctionsTests`; real full-text-service execution remains unproven.
Other provider-owned gaps include vector, hierarchyid, richer JSON operations,
and additional metadata APIs.

The recorded ledger is **12,326 passed, 15,462 failed, 221 skipped of 28,009**.
The high failure count is not itself a diagnosis, but it makes a clean SQL
Server container run and per-feature triage mandatory before calling this
provider complete. In particular, JSON, spatial, and bulk update/delete need
separate evidence beyond the focused feature tests.

## PostgreSQL

The local PostgreSQL dialect has solid shared foundations: schemas, null ordering,
JSONB, `jsonb_array_elements`, PostgreSQL date arithmetic, bulk loading, and an
interval reader interceptor. The recent interval source changes are uncommitted,
so interval behavior is not yet a settled audit result.

The upstream inventory in [`postgresql.md`](upstream-baselines/postgresql.md)
shows a very large provider-owned surface absent from or only partly covered by
the local package: full array conversion/operator APIs, multiranges, broad
`inet`/`cidr`/`macaddr` mappings, hstore/citext/ltree/cube extensions, PostgreSQL
full-text, trigram and fuzzy matching, Npgsql JSON helpers, generated-column/
identity conventions, and server-version gates. Native integer arrays and
range arrays now have provider execution coverage, including inferred array
mapping for raw `int[]` SQL results. A paired test now covers both array-column
`Contains` for integer, string, and boolean arrays plus an `int[]` parameter
collection against Npgsql; this exposed and closed an alias mismatch that sent
`_INTEGER` as the Npgsql array parameter type. Common scalar array parameter
names also have unit coverage. EF's standard primitive-collection element
converter now round-trips an enum array through `text[]`, including a `Contains`
query, against Pengdows and Npgsql. Npgsql 10 marks its legacy
`HasPostgresArrayConversion` API obsolete with an error and directs users to
this standard EF API. Broader converter and array-operator coverage remains
open.

The recorded ledger is **16,956 passed, 10,834 failed, 220 skipped of 28,010**.
The `DateTimeOffset` boundary now matches Npgsql: nonzero offsets for
`timestamptz` are rejected instead of normalized. A real PostgreSQL provider
test and paired live black-box tests against Npgsql verify the same outcome.
The interval reader now has provider tests for
NULL, negative day/time spans, one-microsecond precision, month-bearing values,
and buffered/async reads; paired black-box checks cover NULL and precision
against Npgsql.

Priority follow-up:

- Add a PostgreSQL version/capability option and gate identity, multirange,
  `regexp_count`, `jsonb_set_lax`, and UUID functions accordingly.
- Add explicit array/range/network/extension decisions. If unsupported, mark
  them as provider-owned gaps rather than accidental translation failures.
- `DateTimeOffset` UTC-only behavior, infinity conversions, and interval
  materialization now have paired PostgreSQL conformance coverage. `xmin`
  concurrency and broader native type/operator parity remain open.

## DuckDB

DuckDB has partial native LIST/array and STRUCT mappings, JSON support, and row
values. A source audit for this parity effort found that earlier claims of local
DuckLake, encrypted database, Quack, file query roots, extension loading,
tiered storage, and provider batching support are not present in the checked-in
DuckDB source. Those skuirrels APIs are real parity gaps and are tracked in
[`DUCKDB_PARITY_PLAN.md`](DUCKDB_PARITY_PLAN.md).

The local DuckDB ledger is **15,219 passed, 12,563 failed, 224 skipped of
28,006**. The repeated JSON store-type failures indicate that shared EF JSON
model setup is still a real gap in the test lane. The provider also explicitly
disables stored procedures and savepoints, so those limitations must remain
visible in capability metadata and conformance skips.

The main audit concern is the gap between the broad skuirrels API and this
provider's smaller current public surface:

- DuckLake, encryption, Quack, extension loading, external-file query roots,
  tiered storage, Appender-based bulk insert, upsert, and Parquet export are
  missing from the checked-in source. Implement those APIs in dependency order
  with profile-specific tests.
- The DuckDB matrix now has paired native STRUCT and LIST probes. STRUCT covers
  generated DDL, required and nullable roots, nested fields, leaf filters, and
  partial nested updates, including leaf and nested field-name overrides,
  attribute opt-in, standalone scalar fields with nested paths, and generated-key
  readback. LIST covers explicit `INTEGER[]` mapping, generated
  DDL, round-trip, empty values, element queries, and in-place mutation. Extend
  both feature lanes and add dedicated JSON comparisons; updating a populated
  STRUCT root to `null` now passes against both skuirrels and Pengdows. Generic relational
  JSON tests are not the only oracle for DuckDB-native types.
- Add NTS/spatial mappings, provider event IDs, and the missing database APIs;
  validate each against the live engine and paired skuirrels behavior.
- Keep migrations, physical constraints, and SaveChanges batching measured
  separately from query-only external-file features.

## Cross-provider findings

1. **Capability/version modeling is the largest common gap.** MySQL, SQLite,
   SQL Server, PostgreSQL, and DuckDB all have server/engine/version-dependent
   behavior, but only the provider-specific upstreams consistently expose that
   choice. A dialect singleton is insufficient for feature-gated SQL.
2. **JSON test failures need classification before fixes.** Many current results
   fail before SQL translation because the model has no provider-specific JSON
   store type. This is a configuration/metadata gap, not proof that every JSON
   translation is wrong.
3. **Provider-owned APIs are asymmetric by design.** Local pengdows is broader
   than Oracle in shared ADO.NET connection and dialect reuse, while Pomelo,
   Npgsql, Microsoft SQL Server, and the DuckDB fork are broader in database-owned
   APIs. The correct response is selective extension packages and capability
   reporting, not indiscriminate API cloning.
4. **The historical result ledgers are not release gates.** Before declaring any
   provider complete, rerun its focused tests against a pinned engine/container,
   record the exact commit and package versions, and split pass/fail/skip totals
   into shared contract, provider-owned feature, expected engine limitation, and
   harness/infrastructure categories.

## Shared-core disposition from the MySQL parity pass

The MySQL work already exposed and moved several provider-neutral behaviors into
`pengdows.efcore.adonet`: SQL set-operation grouping, JSON value-reader/writer
propagation for scalar and collection mappings, CLR mappings for `char`,
unsigned integers and `Half`, and capability checks for lateral joins and
window functions. Those contracts are shared by multiple dialects, while each
dialect still supplies its SQL syntax and capability values. The MySql.Data
`MySqlUInt64` normalization remains in the MySQL driver adapter because it
compensates for that driver's result type. MySQL annotation names, version
thresholds, locking syntax, JSON functions, and geometry behavior also remain
provider-specific; moving them into core would couple the common layer to one
engine rather than generalize a shared contract.

During this pass, the core's paged `IN` subquery writer was also corrected to
delimit a derived-table alias independently from its projected column. The old
code treated the derived alias as a schema, which failed on schema-less
dialects. A provider-neutral `QueryGrammarTests` regression now covers that
shape.

This is an implementation-location audit, not a cross-provider verification
claim. The wider shared-core changes need their own provider-suite evidence
before they can be treated as release-ready.

## Where pengdows is ahead of the upstream provider surfaces

This is the deliberately positive half of the audit. “Ahead” here means either
an observable capability not present in the corresponding inventory/API, or a
cross-provider design that the upstream provider does not offer as one reusable
surface. It does not mean every feature below is production-complete.

| Area | Confirmed local surplus | Evidence and qualification |
|---|---|---|
| All providers | One dialect abstraction over ADO.NET connections, data sources, retries, migrations, scaffolding, type mappings, SQL generation, and conformance fixtures | [`AdoNetDialect.cs`](../src/pengdows.efcore.adonet/AdoNetDialect.cs), [`AdoNetDbContextOptionsBuilderExtensions.cs`](../src/pengdows.efcore.adonet/AdoNetDbContextOptionsBuilderExtensions.cs). This is architectural surplus, not a claim that every provider-owned API is unified. |
| MySQL | Same EF10 pengdows dialect can run through both MySqlConnector and Oracle's MySql.Data driver; includes `DbDataSource` overloads and shared driver-neutral tests | [`MySqlProviderComparisonTests.cs`](../test/pengdows.efcore.adonet.mysql.Tests/MySqlProviderComparisonTests.cs), [`MySqlDbContextOptionsBuilderExtensions.cs`](../src/pengdows.efcore.adonet.mysql/MySqlDbContextOptionsBuilderExtensions.cs). Oracle's decompiled 10.0.12 API did not expose the same `DbDataSource` overload. |
| MySQL | Explicit `NoBackslashEscapes` and `SingleStore` dialect modes, multi-statement/batch limits, JSON primitive-collection SQL, migration fixes for generated columns/expression defaults, and schema reconstruction | [`MySqlDialect.cs`](../src/pengdows.efcore.adonet.mysql/MySqlDialect.cs), [`MySqlMigrations.cs`](../src/pengdows.efcore.adonet.mysql/MySqlMigrations.cs), [`MySqlSchemaReader.cs`](../src/pengdows.efcore.adonet.mysql/MySqlSchemaReader.cs). These are local implementation features; they still need server/version matrix coverage. |
| MySQL | Correct `Trim(char[])`/`TrimStart(char[])`/`TrimEnd(char[])` (a character set, trimmed in any order), via a regex character class and a regex-replace function. Decompiled: Oracle's `MySql.EntityFrameworkCore` 10.0.12 silently drops the trim-character argument for more than one character and trims whitespace only; Pomelo declines to translate the call at all. | [`MySqlDialect.cs`](../src/pengdows.efcore.adonet.mysql/MySqlDialect.cs) (`TrimCharacterSet`), [`MySqlUpstreamGapFakeDbTests.cs`](../test/pengdows.efcore.adonet.mysql.Tests/MySqlUpstreamGapFakeDbTests.cs). This is a correctness fix, not just a feature surplus: both upstream providers get this wrong. |
| SQLite | A first-class legacy pre-3.35 dialect alongside current SQLite behavior | [`SqliteDialect.cs`](../src/pengdows.efcore.adonet.sqlite/SqliteDialect.cs). The upstream inventory describes current RETURNING behavior but does not present the same explicit two-dialect selection in the local abstraction. |
| PostgreSQL | A provider-neutral interval reader interceptor and bulk-loader integration, with PostgreSQL interval subtraction represented through the shared dialect contracts | [`PostgreSqlIntervalReader.cs`](../src/pengdows.efcore.adonet.postgresql/PostgreSqlIntervalReader.cs), [`PostgreSqlBulkLoader.cs`](../src/pengdows.efcore.adonet.postgresql/PostgreSqlBulkLoader.cs). This is currently uncommitted and therefore not release evidence yet. |
| SQL Server | A reusable ADO.NET bulk-loader/conformance path and a local convention-set layer for SQL Server-specific model finalization | [`SqlServerBulkLoader.cs`](../src/pengdows.efcore.adonet.sqlserver/SqlServerBulkLoader.cs), [`SqlServerConventionSetBuilder.cs`](../src/pengdows.efcore.adonet.sqlserver/SqlServerConventionSetBuilder.cs). The upstream provider has related capabilities, so the surplus is the shared/reusable implementation shape rather than raw feature count. |
| DuckDB | Shared ADO.NET architecture, sequence-backed identity, partial LIST/STRUCT mappings, and the features listed in the revised DuckDB grid | Current source: [`DuckDbDialect.cs`](../src/pengdows.efcore.adonet.duckdb/DuckDbDialect.cs) and [`DuckDbModelOptions.cs`](../src/pengdows.efcore.adonet.duckdb/DuckDbModelOptions.cs). Earlier claims of local DuckLake, encryption, Quack, file query roots, extension policy, and table rebuilds were not supported by this checkout. |

The most meaningful surplus is therefore architectural: pengdows can provide a
single, testable EF Core surface over multiple ADO.NET drivers and engines while
still allowing dialect-specific SQL, migrations, scaffolding, and capability
limits. The clearest provider-specific surplus is currently MySQL's two-driver
coverage, SQLite's explicit legacy/current split, and PostgreSQL's interval-reader
work. DuckDB's provider-specific operational APIs are a parity target, not local
surplus in the checked-in source.

## Review disposition

**MERGE: NO completeness claim yet.** No new P0 defect was established by this
read-only audit, but all four non-MySQL providers have material unverified or
known gaps, and MySQL is complete only for the tested shared EF Core contract.

**P1 follow-up:** capability/version modeling; SQLite JSON/RETURNING; SQL Server
rowversion/temporal/compatibility levels; PostgreSQL DateTimeOffset/interval and
server-version gates; DuckDB's missing profile APIs, query roots, and native
database operations tracked in [`DUCKDB_PARITY_PLAN.md`](DUCKDB_PARITY_PLAN.md).

**P2 follow-up:** provider-owned API parity, documentation of intentional
limitations, and more complete negative/driver-specific coverage.

## References

- Microsoft, [EF Core database providers](https://learn.microsoft.com/en-us/ef/core/providers/)
  and [provider version compatibility](https://learn.microsoft.com/en-us/ef/core/get-started/overview/install).
- [Pomelo.EntityFrameworkCore.MySql](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql),
  [EF10 tracking issue](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/issues/2007),
  and [maintenance discussion](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql/issues/2051).
- [MySQL Connector/NET](https://github.com/mysql/mysql-connector-net), whose current
  line advertises EF Core 10/.NET 10 support.
