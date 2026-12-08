# EF Core provider-parity plan

This document is the execution plan for bringing Pengdows' SQLite, DuckDB,
MySQL, PostgreSQL, and SQL Server providers to feature parity with their
established EF Core provider counterparts. Flatfile is tracked as a separate
provider because it has no upstream EF provider whose behavior can serve as a
direct compatibility target.

The goal is broad, behavior-level parity across the public EF provider
surfaces—not merely a green run of shared EF specification tests. A feature is
complete only when the same supported scenarios behave correctly through
Pengdows' public EF APIs, the provider's reference implementation, and the real
database where engine behavior matters. Engine limitations must be explicit in
capability reporting and documentation; they must not be hidden by silently
skipping or claiming unsupported behavior that the engine can support.

## Parity definition and working rules

For each provider, build and maintain an inventory of:

- Public EF APIs and provider services, conventions, annotations, type
  mappings, translators, migrations, scaffolding, execution strategies, and
  diagnostics exposed by the reference provider.
- Shared EF Core behaviors supported by both providers, including model
  building, query translation, parameterization, materialization, updates,
  transactions, migrations, and design-time services.
- Provider-specific behavior and engine/version constraints, including the
  reference provider's documented limitations.
- Every mismatch, classified as missing implementation, incorrect behavior,
  intentional engine limitation, version-gated behavior, or test/evidence gap.

Use these rules for every feature:

1. **TDD:** add or convert a focused test that fails for the missing behavior
   before implementing it. The test must assert observable behavior, not only
   that a service or method exists.
2. **Unit and black-box coverage:** add unit/provider tests in this repository
   and black-box tests in `pengdows.efcore.conformance`. Exercise matching cases
   against Pengdows and the reference provider wherever both can run the same
   scenario. Keep provider-internal tests for contracts that black-box tests
   cannot isolate.
3. **Right test environment:** use FakeDb for EF pipeline contracts; use the
   real engine for SQL parsing/execution, native types, transaction semantics,
   migrations, extensions, and version-specific behavior. Keep both when both
   layers can fail independently.
4. **Version-aware behavior:** record engine, driver, EF Core, and reference
   provider versions for comparisons. Test supported version boundaries and
   capability gates instead of assuming the newest server describes all
   versions.
5. **Evidence:** update the provider matrix and audit with test names, commands,
   versions, and comparison reports. Re-run the affected paired comparison
   after fixes. A shared-suite pass count is evidence for that suite only; it
   does not prove parity for APIs that suite never exercises.
6. **Public surface:** update shipped/unshipped API files and provider
   documentation whenever public API or support claims change.
7. **No false completion:** do not close an item while its implementation,
   paired black-box test, unit/provider test, required real-engine proof, or
   matrix evidence is missing. If the engine cannot provide a feature, record
   the exact limitation and verify Pengdows reports it consistently.

## Baseline evidence already available

These are dated comparison snapshots, not a claim that every provider API is
complete:

| Provider | Verified shared-suite result | Remaining interpretation |
|---|---|---|
| SQLite | Paired 645-case comparison: all 604 Microsoft-reference-passing cases pass in Pengdows. Provider suite: 533 passed, 0 failed, 8 skipped (2026-11-25). Generated EF specification run: 28,812 passed, 387 failed, 1,226 skipped (2026-11-25, before the latest migration fixes). | The paired sample has no Pengdows-only failures, but the broad generated suite disproves full parity. The 276 provider-owned behaviors are mapped to direct tests; broader EF behavior gaps remain under active triage. |
| DuckDB | 810 comparison cases; all 647 reference-passing cases pass in Pengdows; zero reference-pass gaps. | Strong shared-suite parity. Native LIST/STRUCT, migrations/scaffolding, sequences, spatial, DuckLake, and extension/secret APIs still need provider-surface evidence. |
| MySQL | MySQL 8.4 + MySqlConnector shared contract: 29,923 passed, 0 failed, 425 skipped of 30,348; MariaDB 11.4: latest verified 29,070 passed, 0 failed, 1,273 skipped of 30,343; MySql.Data full lane: 29,630 passed, 293 failed, 426 skipped of 30,349; provider suite (MySqlConnector): 729 passed, 0 failed, 3 skipped of 732 (2026-12-05). | MySQL/MariaDB are green on the verified MySqlConnector lanes, but the MySql.Data full lane remains red with driver-specific temporal, diagnostic, schema-fixture, and value/SQL gaps. Provider API parity and broad SingleStore coverage also remain. Optional-dependent JSON null/missing, nullable First/Last aggregates, TPT table-sharing, and owned split-query cases pass on MySQL. See `mysql-full-review.tsv` and the 2026-12-05 MySQL skip audit. |
| PostgreSQL | Focused provider suite 235 passed, 1 skipped; recent infinity, interval, array, and UTC-offset work has targeted live evidence. | Large provider-specific surface remains, including ranges, network types, xmin, JSONB, extensions, and broad array/operator parity. |
| SQL Server | Rowversion, temporal, compatibility-level, and selected query behavior have focused coverage. | Refresh and classify the large historical comparison ledger; HierarchyId, vector, and actual full-text service execution remain open. |

Comparison artifacts currently referenced by the audit include
`/tmp/pengdows-sqlite-decimal-full-comparison-2.json` and
`/tmp/pengdows-duckdb-release-comparison-20261118.json`. Keep durable summary
results in repository docs; `/tmp` artifacts are supporting evidence and may
not be available on another machine. Regenerate snapshots when the test corpus,
engine, reference provider, or candidate changes.

## Execution order

Order is based on the distance from verified shared-suite parity and the
remaining provider-specific surface. Work should proceed in small vertical
slices: failing tests, implementation, black-box comparison, provider test
run, then evidence update.

### Phase 0 — Establish complete, reproducible inventories

- [ ] For each of the five target providers, capture the upstream provider
  version, EF Core version, driver version, database version, suite commit, and
  exact comparison command.
- [ ] Inventory public provider APIs and EF service registrations against
  Microsoft documentation and reference provider source/docs. Include
  conventions, annotations, type mappings, query functions, migrations,
  scaffolding, reverse engineering, execution strategies, diagnostics, and
  provider-specific options.
- [ ] Map every shared test and provider-owned feature to a conformance test or
  an explicit reason the behavior cannot be shared.
- [ ] Re-run and archive a clean baseline for SQLite, DuckDB, MySQL, PostgreSQL,
  and SQL Server. Separate reference-pass gaps, candidate-only behavior,
  unsupported skips, translation failures, and infrastructure failures.
- [ ] Replace stale or ambiguous matrix statuses with a linked evidence record
  or a concrete open item.

### Phase 1 — SQLite

The paired comparison has zero reference-pass gaps within its 645 cases. The
reviewed SQLite provider-owned inventory contains 276 behaviors, each mapped to
a direct local test. The first full generated EF specification run on
2026-11-25 had 860 failures (28,522 passes, 1,043 skips). Fixes for generated
key conventions and host collations reduced that to 599 failures (28,783
passes, 1,043 skips). With spatial and sequence capability skips, malformed
JSON fixture coverage, migration changes, and `Guid.NewGuid()` translation,
the latest full run has 28,812 passes, 387 failures, and 1,226 skips (30,425
total). The focused migration suite has 168 passes, 30 failures, and 13 skips
in the latest rerun (`/tmp/pengdows-sqlite-spec-results/migrations-current/sqlite-migrations-current.trx`).
The 387 failures are still open and untriaged against Microsoft SQLite, so this
does not establish feature parity. The latest full result is in
`/tmp/pengdows-sqlite-spec-results/current/sqlite-spec-current.trx`.

- [x] JSON owned and complex types: persistence, query, filters, projection,
  and updates. Paired black-box evidence exists.
- [x] Decimal exact arithmetic, aggregate behavior, text-backed mapping, and
  caller-opened connection function/collation registration. Paired engine
  evidence exists.
- [x] `RETURNING` default, opt-out, re-enable, and trigger-observed generated
  values through SaveChanges.
- [x] Default and explicit SQLite integer key generation strategies, including
  the `AUTOINCREMENT` migration DDL.
- [x] **Capability and version gates:** SQLite upstream 10.0.11 declares no
  SQLite-specific options-builder methods. `RETURNING` is available from
  SQLite 3.35 and has current/legacy dialect plus per-table opt-out coverage;
  `DROP COLUMN` and math functions also require 3.35, `json_each` requires
  JSON1, and `UNHEX` requires 3.41. A live engine test records the SQLite
  version and verifies `UNHEX`; remaining version-gated functions must fail
  or skip with an explicit minimum engine version where exercised.
- [x] **Metadata and scaffolding:** the public `AdoNetDatabaseModelFactory`
  now reads a real SQLite schema covering tables/views, cascade foreign keys,
  key nullability, partial indexes, defaults, collations, case-insensitive
  table filters, and generated expressions. It covers
  data-driven CLR type inference, typed defaults, and generated scaffold code
  round trips. Integer width/sign aliases, decimal/GUID/date/time values, and
  computed-expression preservation are covered. The generated context/entity
  code compiled and round-tripped a seeded row through both provider adapters.
- [x] **Migrations:** table rebuild SQL and real execution cover interleaved
  table operations, indexes, foreign keys, generated keys, and stored computed
  columns. Dependent views/triggers are dropped or invalidated by both
  providers' rebuild strategies and are outside the supported migration
  contract.
- [x] **Spatial / SpatiaLite:** NTS mappings, methods, aggregates, GAIA blobs,
  SRID metadata, migrations, extension loading, spatial persistence, and
  distance/intersection execution pass in the dedicated system-SQLite-linked
  `pengdows.efcore.adonet.spatialite.Tests` lane.
- [x] Refresh the full SQLite comparison: all 604 Microsoft-reference-passing
  cases pass; Pengdows has zero candidate-only failures. The two shared failures
  are unsupported BigInteger constructor predicates in the common translator.

Verification on 2026-11-25: `dotnet test test/pengdows.efcore.adonet.sqlite.Tests --no-restore`
passed 533, failed 0, skipped 8. The behavior inventory and direct-test mapping are checked by
`SqliteUpstreamCoverageGateTests`; this focused project does not replace the
broader generated EF specification suite, which currently has unresolved
failures.

### Phase 2 — DuckDB

The common comparison currently has zero reference-pass gaps. Native-type and
DuckDB-specific APIs now define most of the remaining work.

- [x] Core nullable `LIST` behavior: DDL, save/read, null versus empty,
  `Contains`, count, index, and mutation.
- [ ] **LIST completion:** add element types, null elements, nested collections,
  list parameters, primitive collection translation, conversions, and the full
  query/update matrix; compare with skuirrels for every supported case.
- [x] Root and nested `STRUCT` mapping for covered required shapes, field-name
  overrides, scalar paths, generated values, projections, filters, partial
  updates, and root-to-null updates.
- [ ] **STRUCT completion:** nullable nested values, foreign-key paths,
  migrations, scaffolding round trips, value conversions, and broader query,
  update, and materialization shapes.
- [ ] **JSON:** map the provider's JSON APIs and compare storage, owned/complex
  types, path queries, updates, and materialization with skuirrels.
- [ ] **Identity and sequences:** cover conventions, generated values,
  explicit values, sequence APIs, migrations, and version-specific behavior.
- [ ] **Spatial:** map the supported DuckDB spatial extension surface, install
  and load the extension in the test lane, then test mappings, operators,
  functions, and migrations.
- [ ] **DuckLake and time travel:** implement and test query roots, snapshots,
  options, and failures against a reproducible DuckLake environment where
  skuirrels exposes equivalent behavior.
- [ ] **Extensions and secrets:** test EF connection setup, extension loading,
  secret configuration, validation, and failure paths without leaking secret
  values into logs.
- [ ] Re-run the full skuirrels comparison and reconcile all 73 historical
  Pengdows-only passes into supported behavior, intentional divergence, or
  obsolete test cases; verify no reference-pass gaps remain.

### Phase 3 — MySQL, MariaDB, and SingleStore

MySQL has the broadest passing shared contract so far. The next goal is to
separate the three related engines and both established provider surfaces.

**MySQL/MariaDB checkpoint (2026-12-05):** the EF Core 10.0.11 MySQL 8.4
shared specification filter completed with 29,923 passed, 425 skipped, and 0
failed (30,348 total; run artifact
`/tmp/pengdows-mysql-parity-keylimit/mysql-parity-keylimit.trx`). MariaDB's latest verified run completed with 29,070 passed, 1,273 skipped, and 0 failed (30,343 total; artifact
`/tmp/pengdows-mariadb-parity-current-final/mariadb-parity-current-final.trx`).
The latest provider-owned suite artifact completed with 729 passed, 3 skipped, and 0 failed
(732 total; artifact `/tmp/pengdows-mysql-provider-feature-flags/mysql-provider-feature-flags.trx`). A later local rerun after the MySQL default type mapping, schema behavior, and StringComparison changes completed with 756 passed, 3 skipped, and 0 failed (759 total). It includes a real SingleStore smoke test for auto-detection and
EF identity-table create/insert/query/update. These results confirm the shared
suite and provider tests for the exercised engine/driver lanes; they do not
complete every upstream provider-owned API or full SingleStore parity. A full
SingleStore shared-suite attempt on 2026-12-05 was stopped after broad fixture
failures; a focused `Select_constant_int` repro showed the harness fails while
creating its schema because SingleStore rejects foreign-key DDL. This is a
host/capability setup failure, not query-parity evidence. Do not count that run
as a SingleStore baseline. Before retrying it, model SingleStore's lack of
foreign-key support in the host and classify FK-dependent specifications. A
probe that set the server's suggested `ignore_foreign_keys` global variable
changed the failure to an incomplete MySQL protocol response during schema
creation, so that setting is not yet a validated harness workaround.
Recent fixes closed nested set-operation aliasing, DateTimeOffset static-member
translation, the Northwind `ShipVia` fixture column, byte-array primitive
collection SQL, inline collection `Contains` type inference, and migration
transaction statement termination. Three MySQL string translation cases
(`FirstOrDefault`, `LastOrDefault`, and `Join_non_aggregate`) were re-enabled;
the full StringTranslations class passes 104/104. The four inline collection
cases now run against EF shared expectations and pass on both MySQL and
MariaDB. A paired Oracle-provider comparison passes sync/async inline and
captured-array queries through Pengdows with both MySqlConnector and MySql.Data.
The 425 remaining MySQL skips are individually listed with exact reasons in
`docs/specification-results/mysql-skip-audit-2026-12-05.tsv`. The audit includes
276 upstream EF issue/known skips, 7 upstream shared-test skips, 64 MySQL
engine/driver constraints, 60 provider-neutral fixture/assertion mismatches,
18 provider behavior divergences, and 1 shared test-inventory skip. The owned
split-query materialization case remains a provider behavior divergence; the
model's composite key would exceed InnoDB's index limit if the fixture created
tables, but the current suite runtime-skips it for a mismatch in that contract.
The seven
`InnerJoin` skips are inherited from the shared EF test base, rather than gaps
in MySQL SQL translation.

- [ ] Refresh the baseline against pinned MySQL, MariaDB, and SingleStore
  versions, using MySqlConnector and MySql.Data where the reference supports
  both drivers. MySQL 8.4 is recorded above; MariaDB and SingleStore remain.
- [x] Classify every skip in the MySQL shared-suite run with its test name and
  exact reason in `mysql-skip-audit-2026-12-05.tsv`.
- [ ] Resolve or document each MySQL translation gap, behavior divergence, and
  fixture mismatch; add paired tests for every supported scenario.
- [ ] Compare the Pomelo and Oracle provider-specific APIs: server-version
  detection, type mappings, JSON, full text, spatial, charset/collation,
  indexes, locking, migrations, scaffolding, and provider options.
- [ ] Add version capability thresholds and paired tests for MySQL/MariaDB
  syntax changes; row-lock syntax is now gated and boundary-tested, while the
  full capability matrix still needs paired engine evidence. Detection of
  server family alone is not sufficient.
- [ ] Run the applicable shared and provider-owned suites on SingleStore. Mark
  differences explicitly where its distributed transaction, DDL, or type
  semantics differ from MySQL/MariaDB.
- [ ] Reconcile the MySQL-only native-type probes and parameterized collection
  cases against both reference providers and real engines; maintain supported
  value and nullability matrices.
- [ ] Regenerate reports and close all reference-pass gaps for each supported
  engine/driver tuple.

### Phase 4 — PostgreSQL / Npgsql

The core date/time and some array paths are covered; continue through Npgsql's
provider-specific mappings, services, and extensions.

- [ ] **Arrays:** complete type mappings, parameter inference, conversions,
  null/empty distinctions, `Contains`/overlap/any/all and indexed queries for
  supported element types; compare with Npgsql.
- [ ] **Ranges and multiranges:** mappings, operators, parameters, nullability,
  materialization, and migrations.
- [ ] **Network types:** `inet`, `cidr`, MAC types, mappings, operators, and
  scaffolding.
- [ ] **Concurrency:** `xmin` mapping, original-value handling, update/delete
  predicates, and conflict behavior through SaveChanges.
- [ ] **JSONB:** owned and complex types, nested materialization, path
  operators, updates, indexing, and migrations.
- [ ] **Extensions and migrations:** extension annotations, create/drop
  generation, history repository behavior, schemas, and failure cases.
- [ ] **Other provider-owned APIs:** audit full-text search, trigram, PostGIS,
  generated identity conventions, enum/composite mappings, and any Npgsql
  design-time or diagnostics surface that Pengdows intends to support.
- [x] Date/timestamp infinities, UTC-only `DateTimeOffset` for `timestamptz`,
  and month-bearing/negative/microsecond interval materialization have focused
  unit and paired live black-box coverage.
- [ ] Run paired tests for each supported driver/server version and refresh the
  Npgsql comparison after each mapping or translator batch.

### Phase 5 — SQL Server

First replace the stale comparison baseline, then close major provider-native
API families with Microsoft EF SQL Server as the reference.

- [ ] Rebuild the historical conformance baseline from current commits and
  supported SQL Server versions. Classify old failures into fixed, missing,
  unsupported, obsolete, and infrastructure categories before using the old
  totals as a progress measure.
- [x] `rowversion` mapping, generated values, and concurrency conflicts.
- [x] Temporal-table annotations, DDL, query operators, and period columns.
- [x] Compatibility-level feature gates and selected database functions.
- [ ] **HierarchyId:** mapping, parameters, materialization, query methods,
  migrations, and required SQL Server CLR type support.
- [ ] **Vector:** mapping, parameter handling, distance/similarity functions,
  query translation, and server-version/edition gates.
- [ ] **Full text:** complete the EF function and model API matrix, then verify
  actual catalog/index creation and query execution on a SQL Server image with
  full-text service support. SQL translation alone is not completion.
- [ ] **JSON and schema metadata:** compare native JSON operations, computed
  columns, temporal/schema metadata, scaffolding, and migrations with the
  Microsoft provider.
- [ ] Audit remaining provider APIs and options: spatial, sequences, memory
  optimized tables, sparse columns, encryption, execution strategy, retry
  semantics, and design-time services; classify in/out-of-scope items
  explicitly.
- [ ] Run current paired conformance against supported SQL Server versions and
  close the refreshed reference-pass gap list.

### Phase 6 — Flatfile, tracked separately

Flatfile has no upstream provider to match. Its finish line is the documented
Pengdows contract, the shared EF contract it can support, and explicit engine
capability limits.

- [ ] Re-run and triage built-in data type failures, remaining complex-type
  query failures, idempotent migration scripts, migration lock/history
  concurrency, and historical model-diff failures.
- [x] Generated-value INSERT/UPDATE uses Pengdows `INCLUDE`; retain `DEFAULT
  VALUES` coverage.
- [x] Date and `TimeOnly` arithmetic using parameterized ISO intervals.
- [ ] Resolve the `TimeSpan.TotalDays` limitation only when the engine supports
  an ISO interval-to-days operation; until then, retain a precise capability
  skip and document the engine limitation. Do not emulate another dialect's
  date functions in the ISO adapter.

## Cross-provider completion and release gates

- [ ] Every target provider has a current public API inventory against its
  reference provider and a documented supported database/version range.
- [ ] Every feature inventory item is implemented with matching behavior,
  explicitly out of scope with a rationale, or tied to a verified engine
  limitation and capability result.
- [ ] Each implementation slice has a focused unit/provider test and a paired
  black-box conformance test in `pengdows.efcore.conformance`; real-engine
  coverage is present when engine behavior affects correctness.
- [ ] Provider-specific suites and relevant black-box comparisons pass. All
  skipped, unsupported, candidate-only, or failed cases have an owner and
  classification; none are silently treated as parity.
- [ ] Comparison reports include pinned versions and are checked into durable
  repository documentation or attached to the release record.
- [ ] Public API baselines, package docs, feature matrix, and provider audit
  agree with actual behavior.
- [ ] Full solution build and required provider test suites pass with warnings
  treated as errors before a provider is declared complete.

## Immediate next steps

1. Complete Phase 0's reproducible inventories and refreshed baselines; keep
   current SQLite/DuckDB zero-gap results scoped to the shared suites they
   represent.
2. Triage the generated SQLite specification failures, first fixing the
   convention-time value-generation bug and test-host collation setup, then
   reconciling spatial, JSON, migrations, transaction, and query translation
   behavior against the Microsoft SQLite baseline.
3. Finish DuckDB LIST/STRUCT shapes, then JSON, sequences, spatial, DuckLake,
   and extension configuration.
4. Close MySQL's skipped shared contract and provider API matrix across MySQL,
   MariaDB, and SingleStore.
5. Work through PostgreSQL and SQL Server provider-owned API inventories in
   TDD slices, refreshing paired comparisons continuously.
6. Continue flatfile independently against its documented contract and engine
   capabilities.

This plan is complete only when all six release gates above are met for each
provider. The current evidence shows strong or complete parity for selected
shared suites, but it does not yet establish full feature parity with all five
reference providers.
