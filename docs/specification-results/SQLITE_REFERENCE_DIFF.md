# SQLite: pengdows against Microsoft's SQLite provider on the same specification suite

Measured 2026-11-26 on the working tree, EF Core 10.0.11 specification bases, filter `FullyQualifiedName~SqliteTest` (31,319 cases).

- pengdows run: `PENGDOWS_SQLITE_REFERENCE` unset. 30,062 passed, 3 failed, 1,254 skipped.
- Microsoft reference run: `PENGDOWS_SQLITE_REFERENCE=microsoft`, the same generated classes and overrides, but only
  `Microsoft.EntityFrameworkCore.Sqlite` 10.0.11 configured (no pengdows options, dialect, interceptors or test services).
  25,541 passed, 5,190 failed, 588 skipped (measured before the fixes below; the reference is unchanged by them).

The reference is not Microsoft's own functional suite. Its overrides are pengdows-tuned, so a Microsoft failure is not proof
of anything by itself. The usable signal is a test that Microsoft passes and pengdows does not pass, or a test pengdows
skips that Microsoft passes.

## Per-test comparison (pengdows outcome | Microsoft outcome)

| pengdows | Microsoft | Count | Meaning |
|---|---|---:|---|
| pass | pass | 25,524 | agreement |
| pass | fail | 4,538 | pengdows-tuned overrides or pengdows-specific behaviour; not a gap |
| skip | fail | 650 | skipped and failing on the reference too; skip not contradicted |
| skip | skip | 588 | skipped on both |
| **skip** | **pass** | **16** | **possible gap: a set operation over a correlated JSON array (see below)** |
| **fail** | **pass** | **1** | **real gap: Guid converted to bytes, as a JSON collection** |
| fail | fail | 2 | `LazyLoadProxy*.Can_serialize_proxies_to_JSON`, identical message on both sides |

## Fixed in this pass (were real gaps or skips that Microsoft passes)

1. **TimeOnly JSON** (`SqliteJsonSpecialReaderWriters.cs`): the writer now always writes seven fractional digits, as EF's
   expectations do (`"00:00:00.0000000"`). The local override that had rewritten those expectations to match the old writer is
   removed. Fixes the collection and nullable collection cases.
2. **Byte arrays in SQLite JSON** (`SqliteDbFunctionsExtensions.cs`): element decoding read base64, but the writer writes hex. The
   decoder now reads hex. Fixes `NonSharedPrimitiveCollectionsQuerySqliteTest.Array_of_byte_array`.
3. **Outer references in derived tables** (`Query/AdoNetQueryTranslationPostprocessor.cs`, new `ISqlDialect.CorrelatedDerivedTablesOutsideSetOperations`):
   the dialect declared that SQLite refuses every outer reference in a derived table. Measured on SQLite 3.46.1:
   - A correlated derived table in a scalar subquery works.
   - A derived table in the outer `FROM` that reads a sibling table (a lateral join) is refused: `no such column`.
   - Inside a set operation, a correlated derived table is evaluated once, not per outer row, and returns wrong counts.

   So SQLite now writes the first shape, and still refuses the second and third. This removed 194 of the 210 refusals; the
   GearsOfWar family (`Where_subquery_distinct_last_boolean` and similar) now passes.

## Remaining

### Real gap

- `JsonTypesSqliteTest.Can_read_write_collection_of_Guid_converted_to_bytes_JSON_values`: element values reach the JSON writer
  as `Guid`, not `byte[]`. An attempt in `Storage/AdoNetTypeMappingSource.cs` (use the element converter's provider type) changed
  the writer but not the value, and was reverted. The fix belongs where EF applies the element converter before JSON writing.

### Possible gap: 16 cases

Set operations over a correlated JSON array, for example `Column_collection_Where_Union`,
`Parameter_collection_in_subquery_Union_column_collection`, `Column_collection_Except_inline_collection` and
`ComplexJsonSetOperations*`. Our SQL writer wraps each JSON array in a derived table (`ArrayElements`:
`(SELECT ... FROM json_each(...))`). SQLite evaluates a correlated derived table inside a set operation once, so the
results are wrong, and the translator refuses the query.

Microsoft's SQL reads the JSON array directly in the set-operation arm, `FROM json_each("p"."Ints") AS "i"`, and SQLite
evaluates that correctly. Closing these 16 needs a SQLite `ArrayElements` form that is a table-valued function, with its columns
exposed without a subquery. The MaterializationInterception cases were not checked individually.

### Shared with the reference

- `LazyLoadProxy*.Can_serialize_proxies_to_JSON` fails on both sides with the same message: a `Writer` navigation serialized
  before `FirstName`, and a decimal scale of `1.0` against `1.00`. Not a pengdows-only gap under this harness. It has not been
  checked against Microsoft's own functional test setup.

## Corrected claim

`UPSTREAM_FEATURE_MATRIX.md` said that both providers reject lateral and correlated derived-table shapes on SQLite. That
is true only for the lateral (sibling) case and the set-operation case. A correlated derived table in a scalar subquery is
accepted by both, and now by pengdows.

## Reproduce

```bash
dotnet test test/pengdows.efcore.adonet.Specification.Tests --filter "FullyQualifiedName~SqliteTest" --logger "trx;LogFileName=pengdows.trx"
PENGDOWS_SQLITE_REFERENCE=microsoft dotnet test test/pengdows.efcore.adonet.Specification.Tests --filter "FullyQualifiedName~SqliteTest" --logger "trx;LogFileName=microsoft.trx"
```

Compare outcomes per `testName` in the two TRX files. `Microsoft.EntityFrameworkCore.Sqlite` is referenced with
`ExcludeAssets="compile"`, because its `UseSqlite` extensions clash with pengdows's at compile time, and it is reached by reflection in
`Hosts/Hosts.cs`.
