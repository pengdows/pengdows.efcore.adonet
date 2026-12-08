# Repository Review Overlay

Base policy: [`../../REVIEW_POLICY.md`](../../REVIEW_POLICY.md). This overlay adds EF Core ADO.NET provider rules. It does not
remove or downgrade any base P0 requirement. Follow the base five-ring findings and verdict format.

## Ring 1 — Holub: shared behavior, contracts, and correctness

- Prefer one shared EF-facing behavior and API across providers. If two or more providers need the same implementation, put it
  in the provider-neutral core unless a documented database, driver, SQL, lifecycle, or capability boundary prevents that.
- Do not force a lowest-common-denominator design. Express real differences through dialect syntax, capability flags, or a
  narrow extension point. Before adding provider-specific code, explain why the core cannot express the behavior.
- EF's public contract takes precedence, then the shared ADO.NET contract, then database-specific behavior. An upstream
  provider quirk is not automatically this library's contract.
- For SQL/dialect changes, assess quoting, parameter markers, upsert semantics, transaction/isolation behavior, and generated
  values. Equivalent behaviors should have equivalent observable results, affected rows, and exception behavior unless the
  engine contract requires a difference.
- If behavior changes, verify that metrics still report the truth.
- A provider feature's documentation or PR description includes a six-provider capability matrix when relevant: MySQL,
  PostgreSQL, SQL Server, flatfile, SQLite, and DuckDB. State expected behavior, unsupported-feature reasons, and whether each
  difference comes from the engine, driver, or adapter.

## Ring 2 — Schneier: ADO.NET, SQL, and resource boundaries

- Never mock provider behavior. Connections, commands, readers, transactions, parameters, factories, data sources, and their
  failures must use approved provider test infrastructure (`pengdows.crud.fakeDb` where appropriate) or a real provider. Add
  missing behavior to the test infrastructure instead of hiding it behind a mock. Mock this library's own interfaces or
  loggers only when that does not conceal provider behavior.
- No string interpolation for SQL values. Custom SQL identifiers must use the repository's identifier-quoting helper.
- Public APIs must not expose raw provider connections, commands, readers, transactions, data sources, or related interfaces
  unexpectedly. Intentional input boundaries must be documented and lifetime-safe.
- Preserve EF `TransactionScope` compatibility wherever EF and the driver support ambient transactions. Do not prohibit or
  break ambient transactions; test both ambient and explicit paths where relevant while preserving deterministic ownership.
- Any catch that is empty or only contains a comment must state the expected exception and why swallowing it is correct;
  otherwise narrow, log, or rethrow.

## Ring 3 — Abrash: provider hot paths

- Require benchmark evidence for performance claims and for changes to known hot paths such as pooling, command/container
  execution, type mapping, or dialect translation. Follow the base policy's warmup, isolation, noise-floor, machine, and
  runtime requirements.

## Ring 4 — Carmack: canonical cross-provider tests

- Every behavior change includes a regression test. Database-facing, SQL-generating, transaction, pooling, or dialect changes
  also need real-engine integration coverage for affected providers.
- Before importing or adding a test, search local and upstream suites for the same setup, operation, expected result, and
  failure mode. Keep one canonical shared test when behavior is equivalent. SQL spelling alone does not justify a duplicate.
- Tests adapted from EF Core or another provider suite are behavior references. Fit them to shared fixtures and abstractions;
  record the source suite, duplicate search, final provider matrix, and omitted cases in the PR description.
- Test names describe observable behavior, not upstream provider classes, private helpers, or source-file organization.
- Classify each imported or newly unified behavior as shared unchanged, shared with capability skips, shared with
  provider-specific expectations, provider-only, or an upstream/driver/engine gap with a documented workaround or issue.
  Identify the providers that actually execute the test. Keep it active everywhere supported and attribute real engine
  limitations as `[SKIP:<Product>]`.
- When multiple public providers exist for a product, compare their behavior and use a compatible implementation or a better
  independent one. Never copy implementation or test code from Oracle's GPL-licensed MySQL provider. Oracle code may be read
  only as a behavior reference; implement independently.
- Borrowed code from compatible sources keeps its copyright notice and includes a pinned attribution identifying source and
  license. Reimplementations cite behavior references without implying copied code.
- Changes that centralize behavior or tests include core unit coverage, affected-provider integration coverage, explicit
  capability skips, and updated metrics/result ledgers/baselines when classifications or reported coverage change.
- SQL, DDL, transaction, isolation, connection-ownership, and capability changes include database impact notes identifying
  affected engine families, expected differences, and integration evidence or the test still required.

## Ring 5 — Martin: public API and repository conventions

- Keep public API closed by default. Every new public or protected member is declared in `PublicAPI.Shipped.txt` or
  `PublicAPI.Unshipped.txt` and has a one-line rationale in `PublicAPI.Reasons.txt`; document broader rationale in
  `docs/PUBLIC_API.md` when appropriate.
- A new member on a shipped public interface has a default implementation; do not add an abstract member to a shipped
  interface. Check compatibility with the last shipped API before release and record decisions for any reported change.
- One statement per line, including control flow. Braces are required for every control-flow block. Do not put `else` after
  `return`, `break`, `continue`, or `throw`. Parenthesize mixed boolean expressions to make intent explicit.
- Comments should explain a known workaround, constraint, or non-obvious invariant, not restate code or history. Use the
  surrounding C# style and keep provider-specific behavior in provider projects and shared behavior in core.

## Enforcement

- Machine-enforced public API checks are configured through `Directory.Build.props` and the projects' `PublicAPI.*.txt`
  baselines; rationale is recorded in `PublicAPI.Reasons.txt`. Run the relevant build/API checks when changing public surface.
- Other overlay rules are review requirements unless a specific analyzer or test is identified by the project. Do not imply
  they are machine-enforced when they are not.
