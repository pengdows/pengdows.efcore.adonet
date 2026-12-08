# EF Core and `pengdows.crud` solve different problems

`pengdows.efcore.adonet` makes EF Core providers better. It removes duplicated provider plumbing, centralizes the shared ADO.NET
integration, and leaves database differences in dialect plugins. It preserves EF Core's programming model and execution
architecture.

[`pengdows.crud`](https://github.com/pengdows/pengdows.crud) is a SQL-first, database-aware DAL. Its `DatabaseContext` is a
long-lived execution coordinator for a provider and database configuration; it is not equivalent to EF Core's short-lived,
unit-of-work `DbContext`. CRUD manages execution policy, connection lifecycle, routing, and database-specific behavior in
addition to SQL execution.

**The EF provider foundation does not make EF Core equivalent to `pengdows.crud`.** The projects overlap in their use of
ADO.NET and databases, but they address different architectural concerns.

## Responsibility matrix

| Capability | EF Core runtime | `pengdows.efcore.adonet` | StormGate EF integration | Application assembly | `pengdows.crud` |
|---|---|---|---|---|---|
| LINQ, entity mapping, tracking, `SaveChanges` | Built in | Common provider plumbing, translations, type mapping, and dialect plugins | — | — | Explicit SQL and gateway model instead |
| Transactions and savepoints | Built in, with provider-dependent capabilities | Shared ADO.NET transaction plumbing and dialect capabilities | — | Select transaction ownership and coordinate it with routing/retries | Integrated transaction and connection execution |
| Transient retries | EF execution strategies; classification and support depend on provider | No universal retry policy | Gate saturation can surface as a timeout; an EF strategy may retry it if classified transient | Classify failures, bound retries, preserve idempotency, handle ambiguous commits | Connection and transaction policy are integrated; do not assume an EF execution-strategy equivalent, and verify retry APIs in the selected CRUD version |
| Read/write configuration | Separate option sets, contexts, and factories can be built | No read/write profiles | Can gate connections from either profile | Own read/write options, factories, routing, and transaction affinity | Separate read and write configuration/pools, with intent-aware execution |
| Connection admission and pool governance | Provider pool settings limit that provider pool | No operation governor | A shared `StormGate` bounds concurrent open/in-use EF connection leases and applies timeout backpressure | Choose shared or separate gates; handle saturation and align limits with driver pools | Coordinated per-role governors, reserves, admission, backpressure, and pool statistics |
| Adaptive concurrency and scheduling | Not provided as a coordinated execution policy | Not provided | Not provided | Build and maintain a coordinator | Governor and scheduling policies are part of CRUD's execution model |
| Read-only use | `AsNoTracking` only changes tracking; it does not prevent writes | No read-only enforcement | No write enforcement | Prefer database permissions/read-only transaction or session settings; also cover tracked saves, `ExecuteUpdate`, `ExecuteDelete`, and raw commands as required | Read/write modes, read-only connections/transactions, and refusal of disallowed writes |
| Single-writer behavior | No writer-aware operation scheduler | Migration locking only where configured; it does not serialize normal application writes | A connection cap is not a writer-aware policy | Coordinate complete writes and transaction lifetimes across the relevant contexts | `SingleWriter` mode limits concurrent writers through its governor and can give waiting writers preference |
| One persistent connection | Accepts a caller-supplied `DbConnection`; `DbContext` is not thread-safe | Accepts caller-owned connections and integrates their EF lifecycle | Cannot govern each operation on an already-open connection through open/close events | Own one connection, serialize all use, and handle cancellation, failures, recovery, and disposal | `SingleConnection` mode owns the persistent connection and serializes operations |
| Prevent database unload | No sentinel connection mode | No sentinel connection mode | No sentinel mode | Own sentinel startup, shutdown, failure recovery, pool budget, and engine selection | `PreventDatabaseUnload` mode maintains passive sentinel connections for supported cases |
| Session setup | Provider hooks/interceptors can configure sessions | Dialect/session hooks where a provider needs them | No database session policy | Ensure setup runs on each physical session after pool checkout/reset | Database-aware session setup on governed connections |
| SQL dialect and types | Provider-specific | Shared EF provider base and provider dialects | — | — | Database-aware SQL dialect and SQL-first gateway/container APIs |
| Audit and business-key operations | EF has change tracking, generated values, concurrency tokens, and interceptors; applications define domain audit policy | No CRUD gateway or audit resolver | — | Add explicit domain and persistence policies | `TableGateway`, business-key operations, audit value resolution, optimistic version handling |
| Metrics | EF diagnostics and standard framework instrumentation | Standard EF/provider diagnostics; not CRUD's metrics subsystem | Admission behavior/telemetry only | Add unified pool, role, and operation metrics | Database and pool metrics with an OpenTelemetry adapter |
| Tenant/database orchestration | Can be assembled with context factories and application routing | No tenant coordinator | No tenant coordinator | Resolve tenant, choose config, manage factory/cache lifetimes | Tenant/database orchestration is available in CRUD |

The table distinguishes EF Core itself from this provider foundation. The foundation implements shared provider integration; it
does not replace the EF Core runtime or claim that EF Core lacks transactions, retry APIs, context factories, supplied
connections, set-based updates/deletes, or raw SQL.

## What approximating CRUD around EF Core entails

### Read and write profiles

An application can create one logical database configuration with independent read and write profiles. Each profile needs its
own connection string, EF options, context factory, StormGate policy, read-only/session configuration, and any provider-specific
settings. A coordinator must route operations and keep queries inside an existing transaction on its owning profile. The
coordinator should own the factories and long-lived gate/interceptor instances, not retain `DbContext` instances. Create
contexts per unit of work; EF Core contexts are not thread-safe.

Separate gates have separate budgets. Reusing one `StormGate` across contexts provides one shared admission limit, but does not
create separate coordinated reader and writer limits, adaptive concurrency, fairness, or an operation scheduler. `StormGate`
is connection admission control; CRUD's PoolGovernor governs the wider read/write execution policy.

### Read-only enforcement

`AsNoTracking()` controls whether query results are tracked. It does not prevent database writes. A complete read-only boundary
must account for `SaveChanges`, `ExecuteUpdate`, `ExecuteDelete`, raw SQL, and any other command path. Database credentials,
read-only transactions, or engine-level read-only sessions provide the strongest enforcement where available. Interceptors or
application abstractions can add defense in depth, but must cover every write route and provider behavior.

### Tracking policy

An application may set `UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)` on both profiles to reduce implicit state
management. This is an application choice, not a provider requirement. It does not remove EF Core's change tracker: explicit
`Attach`, `Add`, and `Update` operations remain available. A closer match to CRUD's explicit mutation model favors set-based
operations or explicit SQL over automatic change detection and tracked `SaveChanges` workflows.

### SingleWriter

Setting `Max Pool Size=1` (using the driver's supported connection-string key) caps one physical connection pool. It does not
coordinate other pools or processes, schedule whole write operations, ensure a transaction keeps writer ownership, or prevent
reader traffic from starving writers. Reproducing CRUD's `SingleWriter` behavior requires a shared, writer-aware coordinator
that holds its policy across the full write operation and transaction boundary.

### SingleConnection

EF Core can be configured with an externally created `DbConnection`. To use that as a persistent shared connection, the
application must own and dispose it, keep it open as intended, prevent concurrent use, coordinate readers and transactions,
hold synchronization for each complete logical operation, and recover safely from cancellation or connection failure. Sharing
one `DbContext` is not a substitute; it is not thread-safe. Because the physical connection is already open, StormGate's
open/close interceptor cannot acquire and release an independent permit around each operation. CRUD's `SingleConnection` mode
provides the shared connection and serialization policy together.

### PreventDatabaseUnload

CRUD's `PreventDatabaseUnload` mode owns passive sentinel connections for supported engines while normal operations continue to
use short-lived work connections. An EF application would need to manage sentinel lifetime, startup/shutdown, reconnection,
provider pool capacity, and engine-specific selection. A provider pool minimum size is not a direct substitute for this policy.

### Session setup, transactions, and retries

Session state must be correct on the physical session that executes a command. A `DbContext` lifetime and a physical pooled
connection lifetime are not necessarily the same. An EF application must choose connection/session hooks that run at the right
checkout/reset boundary and test behavior with reused connections. Read-only settings, SQL modes, isolation defaults, and other
session behavior vary by database.

EF Core transactions and execution strategies remain available. Matching CRUD's coordinated policy requires the application to
decide which profile owns a transaction, ensure its connection stays affine to that transaction, classify transient errors,
bound retries, and handle idempotency and uncertain commit outcomes. With StormGate, an admission timeout may be retried if the
configured EF strategy considers it transient; that can turn backpressure into repeated admission attempts. Test that interaction
for the selected provider and strategy.

### Functionality beyond provider plumbing

Even with this infrastructure, an application may still need database detection and capability selection, explicit SQL
containers and gateways, business-key retrieval, upsert policy, audit-field population, UUIDv7 generation, preparation and
parameter-limit policy, compatibility workarounds, tenant orchestration, and operational metrics. Some overlap with EF Core
features exists—for example, EF supports generated values, concurrency tokens, interceptors, and diagnostics—so compare the
specific contract rather than treating those categories as entirely absent from EF Core.

`RetryContext` is not listed as a current capability here because it is not present in the checked-out `pengdows.crud`
implementation. Check the target CRUD release before documenting newer or branch-specific APIs.

## Why independent settings do not compose into an execution coordinator

These policies interact. Routing determines which pool may execute an operation; transaction ownership fixes the connection
that subsequent commands must use; admission governs whether that connection can be acquired; retries must respect both the
transaction boundary and whether repeating a write is safe. SingleConnection changes connection ownership and means a
connection-open interceptor no longer sees each operation. Read-only session state must survive pool reuse. SingleWriter must
cover a complete write and its transaction, not merely connection acquisition.

An application can build those pieces around EF Core, but must define the coordinator, lifetimes, failure behavior, metrics,
and cross-provider tests. Similar outcomes in a constrained setup do not establish equivalent execution policies.

## Repository checks behind this comparison

The EF provider claims above were checked against the EF Core provider entry points, `IAdoNetDialect`, `AdoNetRelationalConnection`,
and the README architecture in this repository. The CRUD and StormGate claims were checked against the local
`pengdows.crud` checkout: its README, `DatabaseContext`, `IDatabaseContextConfiguration`, `DbMode`, and
`pengdows.stormgate.EntityFrameworkCore` documentation and implementation. Product behavior can change between releases;
recheck the specific versions an application deploys.

## Central distinction

**`pengdows.efcore.adonet` fixes unnecessary duplication and correctness problems in EF Core provider implementations.**

**`pengdows.crud` addresses the operational architecture of database access.**

EF Core can be combined with StormGate, context factories, read/write profiles, interceptors, session initialization,
transaction handling, and application synchronization to approximate selected CRUD behaviors. The application must integrate,
own, test, and maintain that infrastructure; it does not appear by configuring this provider foundation.
