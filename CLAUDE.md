# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Read first

- `AGENTS.md`: conventions and the basic build and test commands.
- `REVIEW_POLICY.md`: the canonical standard for tests, reviews, and what a change must prove. Follow it; it is not restated here.
- `docs/PROVIDER_ARCHITECTURE.md`: which boundary owns each kind of provider difference.
- `docs/PUBLIC_API.md`: why each public type exists.

## Commands

```bash
dotnet build                                            # every project; warnings are errors in source projects
dotnet test test/pengdows.efcore.adonet.Tests           # core only: fakeDb and in-memory SQLite, no server
dotnet test test/pengdows.efcore.adonet.sqlite.Tests    # no server
dotnet test test/pengdows.efcore.adonet.flatfile.Tests  # no server
dotnet test test/pengdows.efcore.adonet.sqlserver.Tests # needs Docker (Testcontainers)
dotnet test test/pengdows.efcore.adonet.mysql.Tests     # needs Docker
dotnet test test/pengdows.efcore.adonet.postgresql.Tests # needs Docker
```

Single test or class (xUnit filter; verified on `BinaryReadTests`):

```bash
dotnet test test/pengdows.efcore.adonet.Tests --filter "FullyQualifiedName~BinaryReadTests"
dotnet test test/pengdows.efcore.adonet.Tests --filter "FullyQualifiedName~BinaryReadTests.SomeMethod"
```

Other runs:

- **Specification suite** (EF Core's own spec tests against all six databases; not run in CI):
  `dotnet test test/pengdows.efcore.adonet.Specification.Tests`. It needs Docker for SQL Server, PostgreSQL and MySQL.
  Results are recorded in `docs/specification-results/*.tsv` and `LEDGER.md`. Environment switches: `ADONET_SPEC_SQL_LOG=<file>`
  writes the SQL it runs; `PENGDOWS_MYSQL_DRIVER=MySql.Data` runs MySQL on MySql.Data instead of the default driver.
- **Packed core**, as CI's `mysql-packed` job builds a plugin against the NuGet package rather than a project reference:
  `dotnet pack src/pengdows.efcore.adonet/pengdows.efcore.adonet.csproj -c Release -p:Version=0.0.0-outside.1 -o artifacts/packages`
  then `dotnet test test/pengdows.efcore.adonet.mysql.Tests -p:UsePackedCore=true -p:PengdowsVersion=0.0.0-outside.1 -p:RestoreForce=true`.
  The outside-plugin check is `dotnet run --project test/pengdows.efcore.adonet.OutsidePluginSample` after that pack.
- **Benchmarks**: `dotnet run -c Release --project test/pengdows.efcore.adonet.mysql.Benchmarks`.

Gotchas:

- Server tests fail without Docker. This is deliberate: a skipped database would look green with no integration coverage
  (`ContainerFixture`). A capability skip must be attributed `[SKIP:<Product>]` (REVIEW_POLICY).
- `.claude/worktrees/` holds full copies of this repository, with duplicate projects and sources. Exclude it from searches and
  greps (`rg --glob '!.claude'`), or every hit appears twice.
- `nuget.config` maps `pengdows.stormgate*` and the DuckDB.NET packages to `local-packages/`, so DuckDB and the specification
  suite restore offline from there. `local-packages/README.md` says how to rebuild them.
- The working tree can hold other people's uncommitted edits (see `git status`). Do not overwrite them, and stage only the
  files you changed.

## Architecture

One ADO.NET-based EF Core provider core, with database plugins that each supply a dialect. The core never names a database;
a test enforces that it references no driver and defines no dialect other than ANSI.

**Core (`src/pengdows.efcore.adonet`)** holds all EF Core integration. Directories map to EF services:

- `Infrastructure/`: the options extension and `AdoNetDatabaseProvider`, which connect `UseAdoNet(...)` to EF.
- `Query/`: LINQ translation. It uses dialect `FunctionSyntax` templates and `SqlTemplate`s for .NET members.
- `Update/`: modification commands, batching, and the DML and key-retrieval generators.
- `Storage/`: connections, transactions, type mapping, exception detection, and value generation.
- `Migrations/`, `Scaffolding/`, `Bulk/`: ISO defaults that plugins override in `ConfigureServices`.

**Entry and dialect selection.** A context is configured with `UseAdoNet(factory, connectionString, dialect)`, or with a plugin's
shorthand such as `UseAdoNetPostgreSql`. `AdoNetDialects` is the registry: each plugin calls `RegisterDialect()` from its
`DbContextOptionsBuilderExtensions`. Without a registered dialect, EF refuses to create the context unless
`UseDialect(AdoNetDialect.Ansi)` is given. EF caches one internal service provider per distinct dialect, keyed on the dialect's
`Equals`/`GetHashCode`. Share dialect instances or give them value equality.

**Dialect composition.** `IAdoNetDialect` combines four parts:

- `Sql` (`ISqlDialect`): spelling and grammar, as parts such as `PagingSyntax`, `BooleanSyntax`, `KeyRetrieval`, `DmlSyntax`,
  `FunctionSyntax` and `SavepointSyntax`.
- `TypeMappings` (`ITypeMappingDialect`): store type names, and literal formatting.
- `Capabilities` (`IDatabaseCapabilities`): driver and runtime facts, such as batching, ambient transactions and transient errors.
- `ConfigureServices`: EF service overrides, which win over the core's defaults.

`AdoNetDialect`, `AnsiSqlDialect` and `AnsiTypeMappings` supply the ISO base, so a plugin overrides only what its database does
differently. `PROVIDER_ARCHITECTURE.md` says where each kind of difference belongs. SQL spelling goes in `ISqlDialect`, and
driver facts go in `IDatabaseCapabilities`. Do not add a second capability registry. `DialectCapabilityMatrixTests` pins the
capability matrix, so a change to a dialect fails there until the matrix is updated on purpose.

**Provider packages** (`src/pengdows.efcore.adonet.<db>`): `sqlserver`, `postgresql`, `mysql`, `sqlite`, `duckdb`, `flatfile`.
Each is a thin dialect plus its migrations, schema reader, bulk loader, and driver-specific interceptors. `mysql` also has a
`MariaDb` dialect, chosen with `UseDialect`. Side packages: `mysql.Json.Microsoft`, `mysql.Json.Newtonsoft`,
`mysql.NetTopologySuite` and `NetTopologySuite`.

**Flatfile** is different. Its dialect in `src/pengdows.efcore.adonet.flatfile` wraps the external `pengdows.flatfile` NuGet
package, which holds the ISO parser, binder, executor and storage engine. None of that engine is in this repository.

**Shared test kit.** `src/pengdows.efcore.adonet.Testing` ships the conformance suites (`*ConformanceTests`) and the fixtures
(`ProviderFixture`, `ContainerFixture`). Each provider's test project subclasses them. `docs/test-crosswalk.md` maps local tests
to the EF Core behaviors they cover.

**Specification suite.** `test/pengdows.efcore.adonet.Specification.Tests` runs EF's published relational specification tests
through `Hosts/` (`ServerHost` and `FileHost` subclasses for each database). `test/FunctionalTests.props` is the shared import.

**Public API.** Every public or protected member is declared in `PublicAPI.Unshipped.txt`, with its reason in
`PublicAPI.Reasons.txt`. The analyzer fails the build on anything undeclared. Nothing has shipped yet, so `PublicAPI.Shipped.txt` is empty. Raw ADO.NET objects (factories, data sources,
connections) must not leak through public API. EF's service implementations stay `internal` and are reached through EF's
interfaces.

**Behavior precedence** (REVIEW_POLICY 5F): EF's public contract comes first, the shared ADO.NET contract second, and database
behavior third. An upstream provider quirk is not automatically part of this library's API.

**Upstream and borrowed code.** Bugs found in EF Core, drivers or engines are logged in `UPSTREAM_ISSUES.md`, and reported
upstream bugs are tracked in `docs/upstream-bugs/MATRIX.md`. Borrowed code needs a compatible license and a pinned source link;
rewritten code cites the upstream behavior it follows (REVIEW_POLICY 4A). Oracle's MySQL connector and EF provider (MySql.Data,
MySql.EntityFrameworkCore) are GPL: read them to learn behavior, never copy from them.

**Relationship to pengdows.crud.** This project does not depend on pengdows.crud at runtime. The only reference is the
test-only `pengdows.crud.fakeDb` package, which provides the in-process ADO.NET provider behind most core tests.
