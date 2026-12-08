# DuckDB provider parity with skuirrels

Target: the DuckDB.EFCoreProvider (skuirrels fork) EF Core 10 surface recorded in
[`upstream-baselines/duckdb.md`](upstream-baselines/duckdb.md), including its
documented limitations and behavior evidence in
[`upstream-baselines/duckdb-tests.md`](upstream-baselines/duckdb-tests.md).

The goal is behavior-level parity for every public provider feature. Match
provider APIs where they make sense for Pengdows' provider package, and keep
DuckDB engine limitations explicit. This is a work tracker, not a claim that
the provider is already complete. The inventory is the detailed checklist;
this file groups its scope into implementation tracks and records the current
known position.

## Working rules

- Close an item only with an observable test and the required live DuckDB or
  paired skuirrels evidence. A public method or generated SQL string alone is
  not behavior parity.
- Keep profile differences explicit: native DuckDB, encrypted database,
  DuckLake, and experimental Quack.
- Preserve the reference's unsupported cases and experimental annotations as
  documented behavior. Where Pengdows adds more, record the surplus separately.
- Use a separate NTS integration package for spatial API parity if needed; do
  not make the base DuckDB package require spatial extensions.
- Record upstream engine/driver versions and compare the same supported cases.
  The checked-in skuirrels test inventory is a static behavior record, not a
  current passing run.

## Parity tracks

| Track | Upstream inventory scope | Current Pengdows position | Status |
|---|---|---|---|
| Options and profiles | §1: provider entry points, DI, DuckLake, encrypted DB, Quack, connection initialization, tuning, extension load policy, migration options | Only the common `UseAdoNetDuckDb` entry points are present. No DuckLake, encrypted DB, Quack, extension policy, settings, or provider-owned connection initialization API is implemented in this checkout. | Open |
| Model building and metadata | §2: auto-increment, file-source attributes/builders, STRUCT mapping and paths/FKs, tiered-store model, annotations and conventions | Auto-increment plus partial LIST/STRUCT mappings and builder-based Parquet/CSV/JSON roots exist. File-source attributes/metadata helpers, tiered-store APIs, STRUCT foreign keys, and many reference annotations/conventions remain absent or incomplete. | Partial |
| Generated values | §3: sequences, identity conventions, UUID functions, native/DuckLake generated-value semantics | Native sequences, generated-key readback, and UUID v4/v7 translation exist; UUID v4/v7 have live coverage. DuckLake behavior is absent with the DuckLake profile. | Partial |
| EF.Functions API | §4: SplitPart, standard deviation, ArgMin/ArgMax, row comparisons | SplitPart, sample standard deviation, and all four tuple comparison operators have live DuckDB checks. ArgMin/ArgMax remain open pending tuple-selector aggregate translation. | Partial |
| Scalar LINQ translation | §5a–5d: strings/chars, math, dates/times, GUID/random | Core dialect translators cover a broad shared set; Regex.IsMatch maps to DuckDB `regexp_matches`; GUID v4/v7 map to native generators. Exact overload matrix, negative indexes, DateTimeOffset cases, and provider-specific differences still need a method-by-method crosswalk. | Audit and close behavior gaps |
| Collections, STRUCT, JSON | §5e–5g: LIST operations, STRUCT query/update shapes, JSON paths/collections | LIST and STRUCT support are partial; JSON has basic mapping and path/query support. Broader overloads, nullable/nested paths, updates, and paired cases remain. | Partial |
| Aggregates, row values, query roots | §5h–5i: aggregate behavior, row values, paging, Parquet/CSV/JSON roots, DuckLake time travel, tiered views | Paging works; shared row values exist. Builder-based Parquet/CSV/JSON roots have live read coverage. Attribute roots, DuckLake time travel, and tiered views remain absent. | Partial |
| Spatial/NTS | §5j and §6: spatial mappings, translators, aggregates, and NTS service registration | No DuckDB NTS package or equivalent verified surface is present. | Open |
| Type mappings | §6: scalar, unsigned, JSON, LIST, STRUCT, spatial and introspection API | Common scalar mappings and LIST/STRUCT plugins exist. Full unsigned/native type matrix, type introspection, and conversion parity need comparison. | Partial |
| Migrations and scaffolding | §7 and §8: constraints, table rebuilds, idempotence, sequences, histories/locks, schema factory | A DuckDB migration generator, sequences, shared history/locking, and a schema reader exist. Table rebuilds, idempotent scripts, and several upstream operations are absent or unsupported. | Partial |
| Database APIs | §8: Appender bulk insert, upsert, Parquet export, dynamic query streaming, command plans, DuckLake maintenance, tiered lifecycle, Quack server/diagnostics | Shared bulk loader exists. Appender bulk insert, upsert, export, dynamic query/command plans, DuckLake maintenance, tiered lifecycle, and Quack server/diagnostics APIs are absent. | Open |
| Diagnostics and events | §9: provider event IDs, payloads, and logging for bulk, export, tiering, Quack, extension, encrypted DB, DuckLake, batching | Pengdows has shared logging and migration diagnostics; the skuirrels DuckDB-specific event IDs and payloads are absent. | Open |

## Known engine and reference limits

Parity does not mean pretending every case is supported. The source inventory
documents DuckDB limits including no stored procedures or savepoints, no
multidimensional LIST support, no selected migration operations, DuckLake's
restricted migrations/generated values, and Quack's experimental state. Verify
each limit against the current engine and reference version before encoding it
as Pengdows behavior. Existing classifications and disagreements are tracked
in [`FEATURE_GAPS.md`](FEATURE_GAPS.md).

The reference test inventory reports roughly 12,500 inherited EF specification
methods, with about 3,800–4,160 marked TBD-skipped, plus 659 provider-only
tests. These static counts show the breadth of the target; they are not a
parity percentage or evidence that all reference cases currently pass.

## Completed in this tranche

- `EF.Functions.SplitPart(value, separator, index)` translates to DuckDB's
  `split_part` function. Focused fakeDb and live DuckDB execution tests pass.
- `EF.Functions.StandardDeviationSample` translates grouped selectors,
  including the reference's supported numeric sequence types, to
  `stddev_samp`; focused SQL and live aggregate tests pass. Filtered and
  distinct aggregate cases still need explicit paired coverage.
- `Guid.NewGuid()` and `Guid.CreateVersion7()` use `uuidv4()` and `uuidv7()`;
  SQL translation and live version 7 generation pass.
- `Regex.IsMatch(input, pattern)` translates through the shared translator to
  DuckDB `regexp_matches`; SQL-shape and live execution tests pass. Regex option
  overloads and other regex APIs are outside the skuirrels inventory.
- `FromParquet`, `FromCsv`, and `FromJsonFile` builder roots compose with EF
  queries; SQL-shape and live Parquet/CSV/JSON reads pass. Attribute-based roots
  and file-source metadata helpers remain open.
- `GreaterThan`, `LessThan`, `GreaterThanOrEqual`, and `LessThanOrEqual` translate
  `ValueTuple.Create` operands to DuckDB row-value operators; SQL-shape and
  live lexicographic comparisons pass.

## Next implementation batches

1. Add paired skuirrels tests for SplitPart, StandardDeviationSample, both UUID
   generators, and Regex.IsMatch; add a tuple-selector translation hook for
   ArgMin/ArgMax and provider tuple comparisons.
2. Implement the §1 DuckLake, encrypted DB, and Quack profile options and their
   connection lifecycle before building the profile-specific model/query APIs.
3. Establish the exact §5 scalar translation crosswalk, filling the observable
   missing behaviors and overloads in focused groups.
4. Complete LIST/STRUCT/JSON model and query/update shapes, then add
   attribute-based file roots and live CSV/JSON read coverage.
5. Add a separately packaged spatial/NTS surface and compare the full spatial
   matrix.
6. Implement the missing database APIs in dependency order: Appender bulk
   insert, upsert, Parquet export, dynamic query/command plans, then tiered and
   DuckLake maintenance lifecycles.
7. Finish migrations, scaffolding, diagnostics, and cross-profile behavior;
   regenerate the paired comparison and revise the feature matrix from evidence.

