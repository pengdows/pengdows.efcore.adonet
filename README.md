# pengdows.efcore.adonet

A reusable ADO.NET core that EF Core providers build on. The **core** knows only ADO.NET, EF Core and a plugin contract;
**dialect plugins** describe and implement what makes each database different. Any database that has an ADO.NET driver can be
added as a plugin, and the EF Core provider for it is then the core plus that plugin.

```csharp
// Switching databases changes two arguments: the ADO.NET factory and the dialect.
options.UseAdoNet(NpgsqlFactory.Instance,          connectionString, PostgreSqlDialect.Instance);
options.UseAdoNet(SqlClientFactory.Instance,       connectionString, SqlServerDialect.Instance);
options.UseAdoNet(MySqlConnectorFactory.Instance,  connectionString, MySqlDialect.Instance);

// Or each plugin's shorthand.
options.UseAdoNetPostgreSql(connectionString);
```

The core never names a database. Adding one must not require changing it; if it does, that's a missing extension
point. A test enforces that the core references no driver and defines no dialect but ANSI.

## Database-free EF Core testing

**The EF Core implementation can be tested without a database server or database engine** using
[`pengdows.crud.fakeDb`](https://github.com/pengdows/pengdows.crud/tree/2.0.6/pengdows.crud.fakeDb),
an in-process ADO.NET provider. It is a **test-only dependency**; the runtime packages do not reference it.

FakeDb exercises real EF Core code paths rather than mocking EF Core internals:
LINQ translation, command creation, parameter binding, reader materialization,
tracking and fix-up, `SaveChanges`, generated values, transactions, async execution,
and failure handling. Tests can inspect generated SQL and parameters, provide
deterministic results, and inject provider failures without starting Docker
or a real database. See [fakeDb EF Core coverage](docs/FAKEDB_EFCORE_COVERAGE.md).

**This does not eliminate real-database tests.** FakeDb validates the provider's
use of the ADO.NET contract and EF Core pipeline. Actual SQL execution,
database-specific semantics, migration behavior, and type fidelity still need
integration and EF Core specification tests against the target engines.
Some core tests also use in-memory SQLite; these need no external server.

## Layers

| Layer | Responsibility |
|---|---|
| EF Core | LINQ, mapping, change tracking |
| **pengdows.efcore.adonet** (core, the reusable ADO.NET layer) | Connections and `DbDataSource`s, transactions and savepoints, parameter binding through `DbType`, batching, concurrency checks, the query pipeline, and ISO SQL defaults for everything a dialect may override |
| **Dialect plugin** | SQL words and grammar, type names, capabilities; optionally migrations, LINQ translations, bulk loading — and it may use its driver's own APIs |
| ADO.NET driver | The database access contract |

## The plugin contract

```csharp
public interface IAdoNetDialect
{
    string Name { get; }
    ISqlDialect Sql { get; }                    // required: words + grammar parts
    ITypeMappingDialect TypeMappings { get; }   // required: store type names
    IDatabaseCapabilities Capabilities { get; } // required: what the driver accepts
    void ConfigureServices(IServiceCollection services); // optional EF services; these win over the core's
}
```

`AdoNetDialect`, `AnsiSqlDialect` and `AnsiTypeMappings` supply ISO SQL throughout, so a dialect overrides only what
its database does differently. Grammar comes in parts a dialect picks, named for their shape rather than a database:

| Part | Variants |
|---|---|
| `PagingSyntax` | `OffsetFetch`, `TopOrOffsetFetch`, `LimitOffset(noLimitValue)`, any `.WithLiteralValues()` |
| `BooleanSyntax` | `Native`, `BitValues` (values aren't predicates: `x = TRUE` / `CASE WHEN`) |
| `KeyRetrieval` | `Returning`, `SelectAfter(identityFunction, rowsAffectedFunction)`, `Sequence(...)` |
| `DmlSyntax` (`ExecuteUpdate`/`ExecuteDelete`) | `Standard`, `UnaliasedTarget`, `TargetAliasFrom`, `MultiTable` |
| `FunctionSyntax` | SQL templates (`"CHAR_LENGTH({0})"`) for what .NET members translate to; ISO by default, `null` = unsupported; checked when the dialect is configured |
| `SavepointSyntax` | savepoints as SQL where the driver's transactions have none: ISO `SAVEPOINT` by default, SQL Server's `SAVE TRANSACTION`, `null` = none |

Each part is an abstract class: a database with its own form (Firebird's `FIRST`/`SKIP`, Oracle's `ROWNUM`) subclasses it.
String constants go through `ISqlDialect.StringLiteral` (SQL Server prefixes `N`, MySQL doubles backslashes unless the
server has `NO_BACKSLASH_ESCAPES`: `MySqlDialect.NoBackslashEscapes`); other constants through
`ITypeMappingDialect.FormatLiteral`, which must write what a parameter of the same value would store. Identifiers are
quoted where `RequiresQuoting` says (always, by default; PostgreSQL leaves lower-case names bare). A few single
words too: `DefaultValues` (an INSERT with no columns: MySQL's `() VALUES ()`) and `CurrentSchema`. Store types come
from `GetStoreType(clrType, StoreTypeFacets)`: size, precision, scale, fixed length, Unicode.

### Translations

The core maps .NET members to `FunctionSyntax` templates once; a plugin overrides only the spellings its database
uses, e.g. SQL Server's `"DATEPART(year, {0})"` for `EXTRACT(YEAR FROM {0})`:

| .NET | ISO template |
|---|---|
| `a + b` on strings | `{0} \|\| {1}` |
| `ToUpper`, `ToLower`, `Trim`, `TrimStart`, `TrimEnd` | `UPPER`, `LOWER`, `TRIM`, `TRIM(LEADING FROM ...)`, `TRIM(TRAILING FROM ...)` |
| `Length`, `Substring`, `IndexOf`, `Replace` | `CHAR_LENGTH`, `SUBSTRING(... FROM ... FOR ...)`, `POSITION(... IN ...)`, `REPLACE` |
| `StartsWith`, `EndsWith`, `Contains` | constants and parameters: `LIKE` with wildcards escaped (a parameter's pattern is computed at run time, so an index serves it); columns, or anything where LIKE has no `ESCAPE`: compared by position |
| `string.IsNullOrWhiteSpace` | `x IS NULL OR TRIM(x) = ''` |
| `Math.Abs`, `Floor`, `Ceiling`, `Round`, `Pow`, `Sqrt` | `ABS`, `FLOOR`, `CEILING`, `ROUND`, `POWER`, `SQRT` |
| `tuple.Equals(other)` (`Tuple`, `ValueTuple`, `.Create`) | ISO row values `(a, b) = (x, y)`, nullable pairs compared on their own; `ISqlDialect.RowValues = false` (SQL Server) leaves them untranslated |
| `Year` ... `Second` of `DateTime`, `DateTimeOffset`, `DateOnly` | `EXTRACT(YEAR FROM ...)` ... (whole seconds); a `DateTimeOffset` first through `OffsetDateTime`, so parts are those of the value as it reads back |

Anything else a plugin translates registers EF's own `IMethodCallTranslatorPlugin`/`IMemberTranslatorPlugin` in
`ConfigureServices`; `SqlTemplate.Call` builds a templated function for them too.

Optional services a dialect may register in `ConfigureServices`, each with an ISO default in the core:

| Service | Core default | Plugins overriding it |
|---|---|---|
| `IMigrationsSqlGenerator` | `AdoNetMigrationsSqlGenerator`: ISO DDL, identity as `GENERATED BY DEFAULT AS IDENTITY` | SQL Server, MySQL, SQLite, DuckDB |
| `IHistoryRepository` | `AdoNetHistoryRepository`: `INFORMATION_SCHEMA`, a lock row in `__EFMigrationsLock` | MySQL, SQLite |
| `IAdoNetBulkLoader` | `AdoNetInsertBulkLoader`: multi-row `INSERT ... VALUES` | SQL Server (`SqlBulkCopy`), PostgreSQL (binary `COPY`) |
| `IMethodCallTranslatorProvider`, `IMemberTranslatorProvider` | EF's relational translators plus the core's, through `FunctionSyntax` | — (plugins add `IMethodCallTranslatorPlugin`s) |
| anything else EF resolves | EF's relational defaults | — |

EF builds one internal service provider per distinct dialect, as decided by the dialect's `Equals`/`GetHashCode`.
Share instances (`SqlServerDialect.Instance`), or give a configurable dialect value equality.

Without `UseDialect`, the dialect is looked up in `AdoNetDialects`, where plugins register through
`XxxDbContextOptionsBuilderExtensions.RegisterDialect()`. A factory with no dialect registered and none chosen is refused
when the context is created; ISO SQL is chosen like any other dialect, with `UseDialect(AdoNetDialect.Ansi)`.

## Databases

| Plugin | Driver | Queries, saves, bulk DML, bulk insert | Migrations | Known gaps |
|---|---|---|---|---|
| `postgresql` | Npgsql | ✅ (bulk insert: binary `COPY`) | ✅ | — |
| `sqlserver` | Microsoft.Data.SqlClient | ✅ (bulk insert: `SqlBulkCopy`, checking constraints and firing triggers) | ✅ | — |
| `mysql` | MySqlConnector or MySql.Data | ✅ | ✅ | — |
| `sqlite` (+ pre-3.35) | Microsoft.Data.Sqlite | ✅ | ✅ except `ALTER COLUMN` | Needs a table rebuild, not implemented |
| `duckdb` | DuckDB.NET | ✅ (no savepoints) | `CreateTables` only | DuckDB can't `ALTER` a table with indexes or foreign keys |
| `flatfile` | pengdows.flatfile | ✅ except below | ✅ except below | Engine (0.2.1-preview.14): literals with an exponent, no `POWER`, interval literals of one field only, renaming a table leaves foreign keys naming the old one; strict ISO has no `UPDATE ... FROM` |

Gaps are only what a database lacks, recorded per fixture in `KnownEngineGaps` and reported as skipped tests,
attributed `[SKIP:<dialect>]`. Defects found in EF Core, drivers and engines while building this are listed in
[UPSTREAM_ISSUES.md](UPSTREAM_ISSUES.md) for issues and pull requests.

MySQL identifiers are quoted its own way, `` `name` ``: no session-level mode is needed before this dialect's SQL means
what it says, so `ISqlDialect.SessionSetup` is unused for it. Backslash-escaping of string literals still depends on the
server's `sql_mode`; nothing here changes that, so pick `MySqlDialect.Instance` for the common case (no
`NO_BACKSLASH_ESCAPES`) or `MySqlDialect.NoBackslashEscapes` to match a server configured with it.

`BulkInsert` doesn't read back keys the database generates (sequence keys are drawn first and set on the entities),
writes every mapped column (database defaults don't apply), and doesn't support owned or complex types.

**Single-writer databases.** SQLite, DuckDB, pengdows.flatfile, and (when added) Access allow one writer at a time and
any number of readers. Their migrations take an exclusive lock file beside the database (`<database>.migrations.lock`), and a
single-writer database that can be opened by another process refuses to migrate without one. A lock file on a network share (UNC, NFS or SMB, or a mapped network drive on Windows) is refused too; macOS mounts are not checked: an exclusive file lock is not exclusive across hosts, so a file-based database must be on local storage, or behind a server, to migrate. This coordinates migrations only.
This project does not control writers during normal use: that cannot be done reliably from an EF Core provider, and it is what
pengdows.crud is for.

## Relationship to `pengdows.crud`

`pengdows.efcore.adonet` makes EF Core providers smaller, more reusable, and more consistent. It keeps EF Core's programming
and execution model: LINQ queries, `DbContext`, change tracking, EF transactions, and provider-managed connection lifetimes.
It does not provide the execution coordinator or operational policies that distinguish [`pengdows.crud`](https://github.com/pengdows/pengdows.crud),
a SQL-first DAL. Those are different layers with different goals; improving EF Core's provider foundation does not make EF Core
equivalent to CRUD.

| Capability | EF Core runtime | `pengdows.efcore.adonet` | StormGate EF integration | Extra application infrastructure | `pengdows.crud` |
|---|---|---|---|---|---|
| LINQ, mapping, change tracking, `SaveChanges` | Built in | Supplies shared provider plumbing and dialect plugins | — | — | Not its model; explicit SQL and gateways |
| Transactions and provider execution strategies | Built in, provider-dependent | Supplies common ADO.NET transaction plumbing | — | Coordinate routing, retries, idempotency, and transaction affinity when needed | Integrated with its connection and transaction execution |
| Read/write profiles and intent routing | Separate options and context factories can be configured | No routing policy | Can limit connection use | Own the profiles, factories, routing, and transaction affinity | Read/write pools and intent-aware execution |
| Connection admission | No shared admission governor | No governor | Bounds concurrent open/in-use EF connection leases per shared `StormGate`; saturation fails with timeout/backpressure | Share and size gates; decide how saturation interacts with retries | Coordinated reader/writer pool governors, reserves, limits, and backpressure |
| Read-only enforcement | No universal switch covering every write path | No read-only policy | No write blocking | Prefer database permissions/read-only sessions; cover tracked saves, set-based DML, and raw commands | Read/write modes, read-only connections/transactions, and write refusal |
| Single-writer policy | No operation-level policy | Migration locks only for applicable engines | Connection limit only; not writer-aware scheduling | Coordinate complete write operations and transaction lifetimes | `SingleWriter` governor mode with writer preference |
| One persistent connection | An external `DbConnection` can be supplied | Accepts connections and follows EF lifecycle | Open/close interception does not govern work on an already-open connection | Own the connection, serialize access, and handle recovery/disposal | `SingleConnection` mode owns and serializes the shared connection |
| Keep a database loaded while idle | No sentinel mode | No sentinel mode | No sentinel mode | Own and recover a sentinel connection per applicable pool | `PreventDatabaseUnload` mode uses passive sentinels |
| SQL dialect, type mappings, provider translation | Provider-specific | Shared EF provider base plus database dialects | — | — | Database-aware SQL-first dialect and gateways |
| Audit fields, business-key gateway operations, operational metrics | Some overlap through EF features and diagnostics | No CRUD gateway or CRUD metrics subsystem | Admission-related behavior only | Add domain, gateway, and metrics policies | Gateways, audit resolver, concurrency/version handling, and database metrics |

StormGate is useful when EF Core needs bounded connection admission. Register a long-lived `StormGate` and share its interceptor
across the contexts it should govern. A single shared gate provides one admission budget; separate gates have independent budgets.
Neither arrangement supplies CRUD's separate read/write budgets, adaptive concurrency, writer fairness, operation scheduling,
or coordinated pool metrics. EF execution strategies can retry transient failures; when a gate timeout is classified as transient,
that retry policy can retry admission failures too, so the application must choose and test the desired behavior.

An application can assemble read and write `DbContext` options and factories, StormGate, database-enforced read-only sessions,
interceptors, routing, retry rules, and synchronization. That can approximate selected behaviors, but configuration alone does not
create an operation coordinator. In particular, `Max Pool Size=1` limits one ADO.NET pool; it does not coordinate readers and
writers, guarantee fairness, or coordinate other pools and processes. Likewise, supplying one `DbConnection` is supported by EF
Core, but safely sharing it requires application-owned lifetime and serialization policy. See [the detailed comparison](docs/EFCORE-VS-CRUD.md)
for the boundaries and assembly work involved.

**Not supported: Google Cloud Spanner's native ADO.NET provider** (`Google.Cloud.Spanner.Data`). It does not satisfy the ADO.NET
contract that pengdows.crud and pengdows.efcore.adonet require: our conformance tests identify violations that prevent reliable
provider substitution. We will not add provider-specific workarounds that compromise correctness or the shared architecture.

We reported the defects to `googleapis/google-cloud-dotnet` as PRs and issues (#16037, #16041–#16056). The maintainer has not
accepted them as proposed. She says the library does not aim to conform to the third-party suite, sets a high bar for
behavior changes, disputes the contract reading for some of the cases, and asks for production repros rather than emulator
ones. The PRs are waiting on the multi-approver review Google requires, so none has merged. The full record is in
[docs/UPSTREAM.md](https://github.com/pengdows/pengdows.AdoNetApiTest.conformance/blob/main/docs/UPSTREAM.md) in the conformance repo.

Support will be reconsidered when those fixes are merged and verified against production Spanner. Spanner remains supported in
pengdows.crud through Npgsql and PGAdapter, using its PostgreSQL interface.

## Size

Code lines (no blanks or comments) and Release DLL size, against the official providers on the same EF Core:

| Package | Lines | DLL |
|---|---|---|
| core (at commit 34a1443) | 8,464 | 309 KB |
| sqlserver | 476 | 28 KB |
| postgresql | 198 | 16 KB |
| mysql | 684 | 51 KB |
| sqlite | 160 | 13 KB |
| duckdb | 189 | 13 KB |
| flatfile | 133 | 9 KB |
| Microsoft.EntityFrameworkCore.SqlServer 10.0.11 | 23,474 | 627 KB |
| Microsoft.EntityFrameworkCore.Sqlite.Core 10.0.11 | 8,677 | 304 KB |
| Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3 | — | 663 KB |

The core row is measured at commit `34a1443`; the plugin and official-provider rows were measured at an earlier commit and
will be measured again with the next release.

Not a feature-for-feature comparison: the official providers also scaffold, translate hundreds of LINQ methods, and
support spatial, JSON, temporal tables and more. The number to watch is how large a plugin grows as it reaches parity
on what it needs, while the core stays put. About 45 lines of each plugin are its `UseAdoNetXxx` entry points (a
connection string, a connection, a data source, or one set later, each also generic).

## Tests

```bash
dotnet test     # every project; server databases run in Docker (Testcontainers), and fail without it
dotnet test test/pengdows.efcore.adonet.Tests   # the core alone: fakeDb and an in-memory SQLite connection, no servers
```

- **Core** (`pengdows.efcore.adonet.Tests`): every grammar part, key strategy, DML form, DDL form, the history lock,
  bulk loading, connection lifecycle and failure paths, against dialects composed from parts the way an outside plugin
  would, on `pengdows.crud.fakeDb`. SQL is read from EF's own command log. 99.2% line, 91.8% branch coverage of the core
  from these tests alone.
- **Testing package** (`pengdows.efcore.adonet.Testing`): the conformance suites a plugin runs —
  `ProviderConformanceTests`, `MigrationsConformanceTests`, `BulkConformanceTests`, `TranslationConformanceTests` (each
  translated member run on the server and compared with .NET), `LiteralConformanceTests` (each type's constant matched
  against the same value saved through a parameter). Write a `ProviderFixture` (factory, connection string,
  dialect, DDL) and a one-line subclass of each suite.
- **Plugins** (`pengdows.efcore.adonet.<db>.Tests`): their fixture, the suites, their entry points and SQL shapes.
- **EF Core's specification tests** (`pengdows.efcore.adonet.Specification.Tests`), run unchanged on all six databases
  through one database-neutral test store (harness: `pengdows.efcore.adonet.FunctionalTests.Shared`,
  `test/FunctionalTests.props`). Results only: no provider's SQL baselines. Where-query suite: 408 of 408 on all six (SQL Server,
  PostgreSQL, MySQL, SQLite, DuckDB and pengdows.flatfile 0.2.1-preview.14).

  Latest local validation on 2026-10-27: core unit tests **340 passed / 0 failed**, MySQL provider tests **289 passed / 0 failed / 2 skipped**,
  the targeted MySQL specification slice **464 passed / 0 failed / 28 skipped**, and the benchmark project builds with **0 errors**.
  The full MySQL specification run is recorded in `docs/specification-results/mysql-full-review.tsv`.
  The same generated matrix can be run through Oracle's `MySql.Data` driver with `PENGDOWS_MYSQL_DRIVER=MySql.Data`;
  its driver-specific result is kept separate from the MySqlConnector baseline.

### Coverage against the other MySQL providers

Each provider's own tests, run against MySQL 8.4 under coverlet 10.1.0 and measured on the provider's own assemblies (for
us, the core plus the MySQL plugin, since a MySQL user runs both). Measured 2026-10-26, on commit d238404.

| Provider | Code (lines / coverable) | Line | Branch | Method | Tests run (passed / failed / skipped) |
|---|---|---|---|---|---|
| pengdows.efcore.adonet + mysql† | 6,591 / 3,300 | **95.8%** | **89.0%** | **97.2%** | 27,927 / 1,692† / 225 |
| Pomelo.EntityFrameworkCore.MySql 9.0.1 (EF Core 9) | 30,595 / 14,381 | 73.3% | 65.6% | 64.7% | 29,601 / 10 / 1,288 |
| MySql.EntityFrameworkCore 26.10.0 (Oracle) | 18,085 / 6,859 | 58.9% | 42.0% | 53.6% | 137 / 3 / 2 |

† Historical snapshot: measured on commit `d238404` on 2026-10-26 and not re-run. The 1,692 failures in that run have not been
examined again here; the current MySQL results are the specification and provider runs below.

The latest recorded EF Core 10 MySQL specification run (MySqlConnector) is **29,923 passed / 0 failed / 425 skipped / 30,348 total**;
the MySQL/MariaDB provider test run covers MySqlConnector and MySql.Data (**729 passed / 0 failed / 3 skipped / 732 total**).
The full MySQL and MariaDB server results are in `docs/specification-results/mysql-mariadb-final.tsv`; the MySQL skip reasons
are in `docs/specification-results/mysql-skip-audit-2026-12-05.tsv`. These are result counts, not code-coverage percentages.

- **Ours:** the core's unit tests on fakeDb, the MySQL plugin's conformance suites, and EF Core 10.0.11's specification
  suites on MySQL. The historical coverage row above is retained for code-coverage context; the current specification
  result is recorded separately so it cannot be mistaken for a fresh run.
- **Pomelo:** its unit tests and its functional tests (EF Core 9's specification suites with Pomelo's MySQL baselines). It
  targets .NET 9 and was run there. Its test discoverer queries the server, so the run pins `ServerVersion` rather than
  `auto`, and its 200-connection pool needs the server's `max_connections` raised.
- **Oracle:** the three test projects in its source release (basic, design-time, migrations), run as a test-only tool
  (GPL: read and run, never copied). It ships no specification-suite run.

### Performance comparisons

The correctness workload is exercised by `Providers_return_the_same_results_for_the_same_workload`. Performance claims
must come from `test/pengdows.efcore.adonet.mysql.Benchmarks`, which uses BenchmarkDotNet's process isolation, warmup,
iterations and variance reporting. Its baseline is Oracle `MySql.EntityFrameworkCore` **10.0.12 on EF Core 10**;
MySqlConnector and MySql.Data are separate benchmarks, and the current Pomelo lane is built from the local EF 10
checkout with MySqlConnector. The older **Pomelo 8.0.2 on EF Core 8/net8.0** console lane is historical only. No
unrecorded percentage advantage is claimed.

Run the primary comparison with:

```text
dotnet run -c Release --project test/pengdows.efcore.adonet.mysql.Benchmarks
```

A percentage is of each provider's own code, so the numbers say how much of what each ships its tests reach, not how much
each does. Pomelo's tests reach more lines than ours in total (about 10,500 against 3,200), and do so over a much
larger codebase.

Public API is declared in each project's `PublicAPI.*.txt` and enforced by PublicApiAnalyzers; why each public type is
public is in [docs/PUBLIC_API.md](docs/PUBLIC_API.md). Reviews follow [REVIEW_POLICY.md](REVIEW_POLICY.md).

**DuckDB dependency.** The DuckDB plugin uses DuckDB.NET packages from [local-packages](local-packages/README.md), built from
Giorgi's `Giorgi-DuckDB.NET` develop checkout (version `0.0.0-local.4240e4d`), because the release it needs isn't published yet.
The native `libduckdb` comes from `DuckDB.NET.Bindings.Full` on nuget.org. Once Giorgi publishes, the plugin moves to the NuGet
release and the local packages are removed. CI does not build the DuckDB plugin or the specification project until then.

## Writing a plugin

1. Reference `pengdows.efcore.adonet` (and your driver, if you use its APIs). A plugin needs only the packed core
   and its public surface: the core grants no plugin `InternalsVisibleTo`, and `docs/PUBLIC_API.md` lists the
   extension points (`AdoNetProviderOptions`, the annotation, convention and value generator bases, and others).
2. Subclass `AdoNetDialect`; override `Sql`, `TypeMappings`, `Capabilities` with what differs from ISO.
3. Add a `UseAdoNetXxx` extension and a `RegisterDialect()`.
4. In a test project, reference `pengdows.efcore.adonet.Testing`, write a fixture, subclass the five suites.
5. Where a suite fails, override a grammar part or register a service in `ConfigureServices` (migrations,
   history, bulk loader, translators); record what the engine itself can't do in `KnownEngineGaps`.

The SQL Server plugin is the fullest example: words, `TopOrOffsetFetch`, `BitValues`, `SelectAfter`,
`TargetAliasFrom`, savepoint SQL, a migrations generator, a native bulk loader and a `ToQueryString` that writes
runnable T-SQL, in 476 lines.

## Relationship to pengdows.crud

`pengdows.efcore.adonet` is a separate project from [pengdows.crud](https://github.com/pengdows/pengdows.crud), and like EF Core
in general it does not have what makes pengdows.crud different. It is a different architecture: pengdows.crud is SQL-first, not an
ORM, and porting its behavior to EF Core would mean rearchitecting EF Core. Those things will not be integrated here.

Not in this project, and not planned for it:

- **Connection governance:** `PoolGovernor`, separate reader and writer pools, pool protection, reserves, adaptive gates, fairness,
  and backpressure.
- **Intent-based data access:** automatic reader and writer selection, read-replica routing, and read-only enforcement.
- **Database execution modes:** `Standard`, `PreventDatabaseUnload` (KeepAlive), `SingleWriter`, and `SingleConnection`.
- **Tenant database orchestration:** database-per-tenant context selection and routing. EF Core applications can still use
  tenant-specific connection strings; this package adds no tenancy manager.
- **Explicit SQL and gateway APIs:** `ISqlContainer`, `TableGateway`, upsert helpers, and gateway-based audit and version
  handling. EF Core has its own SQL generation and change tracking.
- **Operating policies:** `RetryContext`, adaptive load control, and pengdows-specific metrics such as pool saturation, queue wait
  times, and latency percentiles. Standard EF Core logging, diagnostics, and framework metrics remain available.

What the EF Core provider takes from pengdows.crud:

- **`pengdows.crud.fakeDb`**, the in-process ADO.NET provider used for the database-free tests above.
- **`pengdows.stormgate.EntityFrameworkCore`**, optional pool protection: a limit on concurrently open EF Core connections with
  fail-fast backpressure. It is injected and configured separately; the provider contains no `PoolGovernor` or admission policy.

```csharp
using pengdows.stormgate;
using pengdows.stormgate.EntityFrameworkCore;

// Create once and share across the contexts governed by the same budget.
var gate = StormGate.Create(
    NpgsqlFactory.Instance,
    connectionString,
    maxConcurrentOpens: 32,
    acquireTimeout: TimeSpan.FromSeconds(1));

var interceptor = new StormGateConnectionInterceptor(gate);

services.AddDbContext<AppDbContext>(options => options
    .UseAdoNet(NpgsqlFactory.Instance, connectionString, PostgreSqlDialect.Instance)
    .UseStormGate(interceptor));
```

A permit is held for the EF connection's open lifetime, and saturation results in a timeout rather than unlimited waiting. Share one
`StormGate` across the contexts that must share a concurrency budget. StormGate does not add read/write pool splitting, routing,
connection modes, pengdows metrics, or the rest of the pengdows.crud governance model, and it does not cap idle physical connections
held by a driver's own pool. See the [StormGate EF Core README](https://github.com/pengdows/pengdows.crud/blob/2.0.6/pengdows.stormgate.EntityFrameworkCore/README.md)
for setup, connection-lifecycle constraints, and retry-policy interactions.

For SQL-first, explicitly governed data access, use [pengdows.crud](https://github.com/pengdows/pengdows.crud).
For the code review, see [docs/CODE_REVIEW.md](docs/CODE_REVIEW.md).
