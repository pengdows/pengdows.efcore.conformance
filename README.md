# pengdows.efcore.conformance

Independent black-box conformance testing for relational EF Core 10 providers. Tests call documented EF Core APIs and assert observable behavior. They do not inspect generated SQL, provider internals, or provider service registrations.

## Current conformance status (2026-11-18)

This EF Core 10 suite remains incomplete. The upstream inventory contains 18,795 API entries: 17,945 have explicit exclusions and all 850 applicable entries have API-specific selectors, with no unverified overloads or uncovered applicable APIs. Eleven of the 22 broad behavior domains are complete and eleven remain partial. The 2026-11-18 gate is [`manifests/ef10-validation-2026-11-18.json`](manifests/ef10-validation-2026-11-18.json). It links 586 test methods and combines four full provider runs; two additional shadow-property/query-filter tests pass in focused runs on all four providers and await the next full run. See [`manifests/IMPLEMENTATION.md`](manifests/IMPLEMENTATION.md) for remaining work and current results.

| Provider | Cases | Pass | Fail | Unsupported | Skipped/inconclusive |
|---|---:|---:|---:|---:|---:|
| Microsoft EF Core SQLite 10.0.14 | 624 | 592 | 7 | 24 | 1 |
| pengdows ADO.NET SQLite 1.0.0 | 624 | 598 | 0 | 24 | 0 |
| DuckDB.EFCore reference 1.0.7 | 810 | 647 | 100 | 42 | 19 |
| pengdows ADO.NET DuckDB 1.0.0 | 810 | 720 | 29 | 50 | 9 |

Provider pass counts are not a parity verdict. The current DuckDB Release comparison matches all 810 cases after normalizing provider-local native-type probe indices. The candidate passes all 647 of the reference's passing cases, with zero reference-pass gaps and zero candidate-only hard failures; it also has 73 candidate-only passes. There are 31 shared failures, 42 capabilities unsupported on both, and 8 capability differences. The candidate's 29 failures are all also failures or non-passing outcomes on the reference. The matrix lists each provider's passing cases, their intersection, provider-only passes, jointly unsupported cases, capability differences, and failures. See `SharedPassCases`, `CandidateOnlyPassCases`, `ReferenceOnlyPassCases`, `UnsupportedOnBoth`, `CapabilityDifferences`, and `Results` in the comparison JSON. `ReferencePassGaps` and `MeetsOrExceedsReference` state whether the candidate meets the strict baseline. Evidence: `/tmp/pengdows-duckdb-release-comparison-20261118.json`.

Per-test timing is captured around the test method invocation and excludes test construction, setup, cleanup, and teardown. Comparison reports list each matched test's candidate and reference method-body duration and their delta; suite totals are not used as provider performance comparisons. Cases that do not pass on both providers are still listed for capability analysis, but performance comparisons should focus on the shared passing cases.

## Architecture and status

- Establish EF Core 10/net10.0 project boundaries.
- Define the provider configuration and database lifecycle contract.
- Load adapters by assembly and type name without compile-time provider references.
- Discover ADO.NET `DataTypes` metadata without assuming provider-specific columns.
- Generate an assembly-derived public API inventory. Contract rules classify EF-owned and provider service APIs with rationale; tested API families take precedence, and remaining provider-applicable members stay uncovered.
- Include Microsoft's SQLite provider as a reference run, so candidate-only failures can be separated from behavior that reproduces on a reference provider.

The inventory generator captures public members from `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Abstractions`, `Microsoft.EntityFrameworkCore.Relational`, and `Microsoft.EntityFrameworkCore.Design`. It reads disposition rules from `manifests/efcore-10.json` beside the output file; each non-applicable classification includes its reason. Pass the built relational test assembly as a second inventory argument to link `[BehavioralCoverage]` test contracts to API member families. This family-level link does not claim every overload is independently covered. The runner can execute the shared test project and write JSON and JUnit result reports; test logs and TRX details are sanitized for the configured connection string. Strict runs require adapters to declare every known capability as supported or unsupported. A comparison command classifies matching results as passing on both, candidate-only failures, or failures that also occur on the reference provider.

## Black-box rule

Conformance suites (`EF10.Relational`, `MySql.Behavior`) call public EF Core APIs and compare results, database state and exception types. They don't resolve EF services, read generated SQL, or match exception or log text.

- `tests/BannedSymbols.txt` lists the banned APIs. Using one fails the build (RS0030). `tests/BlackBox.props` applies it; every new suite must import it.
- `BlackBoxSuiteTests` in `Completeness.Tests` checks that suites set `CommandText` but never read it.
- One suppression exists, in `ProviderTestRuntime.TranslatedOrRefused`: EF gives a translation refusal no type or code, only a message.
- `GenerateCreateScript` is allowed for creating a schema, not for asserting on its text.

Tests that need EF services or generated text (design-time code generation, `IMigrator` scripts, query tags in command text) are in `tests/pengdows.efcore.conformance.EF10.Services`. Run that project with the same runner and profiles. Its results are not conformance results.

## Ported upstream behaviours

`manifests/upstream-behaviours/<area>.tsv` lists every general behaviour the upstream providers test in that area, and says whether it is `ported`, already covered (`existing`), `provider-specific` or `deferred`, with the reason. A harness check keeps the `ported` rows and the test cases in step.

`query-functions` is the first area: 306 behaviours, 204 ported. Its cases (`ScalarFunctionCases.cs`) follow three rules:

- The same query over the same rows in memory gives the expected result. Functions that only exist in SQL state the expected rows.
- The function sits in a predicate or grouping key. EF evaluates a final projection in memory, which would hide a function the database never computed.
- A predicate must match some rows but not all, so a function that does nothing fails.

A provider that refuses a function is reported as untranslatable. Wrong rows, or any other error, is a failure.

## Run the initial tools

```sh
dotnet run --project src/pengdows.efcore.conformance.Inventory -- ./manifests/efcore-10-api-inventory.json tests/pengdows.efcore.conformance.EF10.Relational/bin/Debug/net10.0/pengdows.efcore.conformance.EF10.Relational.dll
PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING='...' dotnet run --project src/pengdows.efcore.conformance.Runner -- ./My.Adapter.dll My.Adapter.ProviderAdapter
PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING='...' dotnet run --project src/pengdows.efcore.conformance.Runner -- --discover-types ./My.Adapter.dll My.Adapter.ProviderAdapter ./ado-net-types.json ./path/to/test-assembly.dll
PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING='...' dotnet run --project src/pengdows.efcore.conformance.Runner -- --run tests/pengdows.efcore.conformance.EF10.Relational/pengdows.efcore.conformance.EF10.Relational.csproj ./My.Adapter.dll My.Adapter.ProviderAdapter ./conformance-results
```

Connection strings are read from the environment, not command-line arguments. The solution includes the Microsoft SQLite reference adapter and is buildable without the separate pengdows ADO.NET repository:

```sh
dotnet build pengdows.efcore.conformance.slnx
```

## Provider run profiles

The ADO.NET conformance project’s `providers/*.json` pattern is a good fit for keeping per-database run settings out of shared tests. This EF harness uses smaller JSON profiles because provider setup still belongs in a compiled EF adapter: `adapterAssembly` and `adapterType` select that adapter, and `connectionString` can expand `${ENVIRONMENT_VARIABLE}` placeholders. The adapter remains authoritative for EF provider configuration, database initialization, cleanup, and capability declarations. A profile cannot override capabilities or expected results. Adapters may implement `IParameterizedCollectionModeAdapter` to configure EF Core's public relational collection translation mode for shared behavior tests.

Profiles do not start containers or provision remote databases. Point the profile at a database that is already available, using an environment variable for secrets and machine-specific paths. Adapter assembly paths are relative to the profile file unless absolute.

```sh
dotnet build pengdows.efcore.conformance.slnx
export EFCORE_CONFORMANCE_DB_PATH=/tmp/efcore-reference.db
dotnet run --project src/pengdows.efcore.conformance.Runner -- --run-profile \
  profiles/microsoft-sqlite.json \
  tests/pengdows.efcore.conformance.EF10.Relational/pengdows.efcore.conformance.EF10.Relational.csproj \
  /tmp/efcore-reference-report --cleanup-database
```

`profiles/pengdows-sqlite.json` uses the same shape for the candidate adapter. Build that adapter separately when its sibling ADO.NET repository is available. Direct `--run` commands and `PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING` remain supported.

The optional `profiles/pomelo-mysql.json` profile runs the same EF Core 10 test assembly against MySQL 8.4 through Pomelo. Set `EFCORE_CONFORMANCE_MYSQL_HOST`, `EFCORE_CONFORMANCE_MYSQL_PORT`, `EFCORE_CONFORMANCE_MYSQL_DATABASE`, `EFCORE_CONFORMANCE_MYSQL_USER`, and `EFCORE_CONFORMANCE_MYSQL_PASSWORD` before invoking `--run-profile`. Use a dedicated database: database-lifecycle tests delete and recreate it, and `--cleanup-database` deletes it after the run.

The optional `profiles/npgsql-postgresql.json` profile runs the suite against PostgreSQL 17 through Npgsql. Set `EFCORE_CONFORMANCE_POSTGRES_HOST`, `EFCORE_CONFORMANCE_POSTGRES_PORT`, `EFCORE_CONFORMANCE_POSTGRES_DATABASE`, `EFCORE_CONFORMANCE_POSTGRES_USER`, and `EFCORE_CONFORMANCE_POSTGRES_PASSWORD`. The profile database must allow the configured user to create and drop it because lifecycle tests recreate the database.

The following profile pairs exercise the same EF Core 10 behavioral suite against the Pengdows provider and an independent reference provider on the same database engine:

| Database | Candidate profile | Reference profile | Database setup |
|---|---|---|---|
| MySQL 8.4 | `pengdows-mysql.json` | `pomelo-mysql.json` | Create a separate disposable database for each profile. Both use the `EFCORE_CONFORMANCE_MYSQL_*` variables described above. |
| DuckDB | `pengdows-duckdb.json` | `duckdb-efcore.json` | Set `EFCORE_CONFORMANCE_DUCKDB_PATH` to a disposable database file. The two runs reuse that path sequentially; cleanup removes the file. |
| SQL Server 2022 | `pengdows-sqlserver.json` | `microsoft-sqlserver.json` | Set `EFCORE_CONFORMANCE_SQLSERVER_HOST`, `EFCORE_CONFORMANCE_SQLSERVER_PORT`, `EFCORE_CONFORMANCE_SQLSERVER_DATABASE`, `EFCORE_CONFORMANCE_SQLSERVER_USER`, and `EFCORE_CONFORMANCE_SQLSERVER_PASSWORD`. Create an empty disposable database before each run; the configured login needs schema creation and database drop permissions. |

The solution builds the standalone reference adapters. Candidate adapters that link the sibling `pengdows.efcore.adonet` source tree are kept outside the solution, like the SQLite candidate adapter. Build them explicitly when that sibling checkout is present:

```sh
dotnet build adapters/pengdows.efcore.conformance.Adapter.PengdowsMySql/pengdows.efcore.conformance.Adapter.PengdowsMySql.csproj
dotnet build adapters/pengdows.efcore.conformance.Adapter.PengdowsDuckDb/pengdows.efcore.conformance.Adapter.PengdowsDuckDb.csproj
dotnet build adapters/pengdows.efcore.conformance.Adapter.PengdowsSqlServer/pengdows.efcore.conformance.Adapter.PengdowsSqlServer.csproj
```

Use a different disposable database and report directory for each pair member, then compare the reports with the runner's `--compare` command. Capability declarations only select applicable scenarios; candidate and reference adapters use the same shared test assertions.

Run the conformance tests through the runner to produce comparable reports:

```sh
export PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING='Data Source=/tmp/efcore-reference.db'
dotnet run --project src/pengdows.efcore.conformance.Runner -- --run \
  tests/pengdows.efcore.conformance.EF10.Relational/pengdows.efcore.conformance.EF10.Relational.csproj \
  "$PWD/adapters/pengdows.efcore.conformance.Adapter.MicrosoftSqlite/bin/Debug/net10.0/pengdows.efcore.conformance.Adapter.MicrosoftSqlite.dll" \
  pengdows.efcore.conformance.Adapter.MicrosoftSqlite.MicrosoftSqliteAdapter /tmp/efcore-reference-report --cleanup-database
```

Run the same test project against any other adapter using a separate connection string and report directory. Compare the resulting `conformance-results.json` files with `--compare`. `--cleanup-database` is opt-in and calls the adapter's cleanup hook after the run; use it only with a dedicated disposable database.

Direct `dotnet test tests/pengdows.efcore.conformance.EF10.Relational` runs require these environment variables:

- `PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING`
- `PENGDOWS_EFCORE_ADAPTER_ASSEMBLY`
- `PENGDOWS_EFCORE_ADAPTER_TYPE`

Use a dedicated disposable database. Migration and database-lifecycle cases delete and recreate the configured database; the runner’s optional cleanup deletes it after the run. PostgreSQL cleanup verifies through the maintenance database if dropping the active database closes the original connection. An adapter may implement `IAdoNetProviderAdapter` to enable public `DbConnection.GetSchema` type discovery. It may also implement `ISupplementalTypeDiscovery` to report types observed through database catalog metadata when the ADO.NET provider omits `DataTypes`. Native type mapping profiles also require `INativeTypeTableCleanupAdapter`, which removes each isolated table pair after its scenarios. Supplemental discovery is marked `INDEPENDENT` only when it is independent of the EF model. Discovery from tables created by these tests is marked `SELF_DERIVED` and excluded from native-type coverage counts. SQLite does not advertise `DataTypes`; its current-schema type list is self-derived and cannot establish complete database-type coverage.

An adapter can implement `IDatabaseTypeCatalogDiscovery` to report an independent database catalog inventory and compare its names with ADO.NET discovery. The Npgsql adapter reads PostgreSQL’s public `pg_type` and `pg_namespace` catalogs, retaining schema, kind/category, array element, domain base, and composite relation metadata. Its inventory includes system, pseudo, composite, domain, array, and extension types. Scalar-name comparison is scoped to `pg_catalog`; the full catalog snapshot retains other schemas. A live PostgreSQL 17 check observed 469 `pg_catalog` type names against 133 ADO.NET rows: 53 exact matches, 75 normalized alias matches (including PostgreSQL array names and aliases such as `bool`/`boolean` and `int4`/`integer`), 341 catalog names without ADO.NET matches, and five ADO.NET `information_schema` pseudo-domain names without catalog matches. The Pomelo adapter reads MySQL system schemas through `information_schema.COLUMNS`; a live MySQL 8.4 check observed 3,551 catalog columns spanning 23 distinct native type families against 51 ADO.NET `DataTypes` rows. This is an observed catalog-column inventory, not an exhaustive list of every MySQL type accepted by the server. Catalog name differences are discovery evidence, not automatic EF mapping failures; many entries are not scalar EF mapping targets. Catalog comparison remains separate from generated type-fidelity coverage.

The runner does not inspect EF provider internals or generated SQL. For each adapter-declared CLR mapping matched to ADO.NET `DataTypes` discovery, it generates sync and async insertion/readback, update, null, declared decimal-boundary, and scalar parameterized equality-query cases where equality applies. Each mapping runs in an isolated EF model and table namespace, and persistence assertions use fresh EF contexts. Public EF Design tests exercise migration generation, scaffolding, and reverse-engineering model helpers through provider public APIs. The current comparison set includes 478-case SQLite, DuckDB, and SQL Server runs, 738-case MySQL runs, and 1,274-case PostgreSQL runs. Six harness-only discovery and catalog comparison tests are tagged `HarnessUnit` and excluded from provider reports; run them separately with `dotnet test ... --filter Category=HarnessUnit`. Native type mapping tests use independently discovered MySQL and PostgreSQL types; SQLite test-schema discovery is self-derived and excluded from completeness counts.

| Result | pengdows SQLite | Microsoft SQLite | Pomelo MySQL 8.4 | Npgsql PostgreSQL 17 |
|---|---:|---:|---:|---:|
| Cases in latest run | 478 | 478 | 738 | 1,274 |
| Passed | 445 | 445 | 698 | 1,233 |
| Failed | 7 | 7 | 7 | 37 |
| Untranslatable LINQ cases | 3 | 3 | 3 | 3 |
| Unsupported capabilities | 23 | 23 | 30 | 1 |

### Additional same-engine reference comparisons

| Database and reference provider | Pengdows candidate | Reference | Comparison |
|---|---:|---:|---|
| DuckDB — DuckDB.EFCore 1.0.7 | 387 pass, 49 fail, 42 unsupported | 372 pass, 33 fail, 67 unsupported, 6 skipped | 360 pass on both; 12 candidate-only failures; 29 failures reproduced on the reference; 4 reference-only failures |
| MySQL 8.4 — Pomelo EF Core 10.0.0-rtm.3 | 662 pass, 46 fail, 30 unsupported | 698 pass, 10 fail, 30 unsupported | 662 pass on both; 36 candidate-only failures, all in declared native-type fidelity cases; 10 failures reproduced on the reference |
| SQL Server 2022 — Microsoft EF Core 10.0.14 | 449 pass, 29 fail | 447 pass, 31 fail | 447 pass on both; 29 failures reproduced on the reference; 2 reference-only savepoint-release failures; no candidate-only failures after the schema-comment fix |

The DuckDB candidate-only failures cover raw SQL parameter binding, `RAND()` translation, and Serializable transaction isolation. The MySQL candidate-only failures are unsigned numeric, decimal scale/boundary, and Guid native mapping round trips or parameter queries. The SQL Server reference and candidate differ on savepoint release behavior; the Pengdows candidate now persists table and column comments through SQL Server extended properties, and its black-box comment test passes.

After correcting SQLite precision-faceted decimal columns to use exact TEXT storage, the pengdows and Microsoft SQLite outcome sets match. Both runs share seven failures: async negative `ElementAt`, sync and async negative `ElementAtOrDefault`, sync and async unmatched-row `RightJoin`, and sync and async TPT `SaveChanges` affected-entry counts. All four providers also report three `Untranslatable` LINQ cases: `Queryable.Index`, `Take(Range)`, and `ElementAt(Index from-end)`. Negative `ElementAtOrDefault` returns the first row instead of the documented default for an out-of-range index ([Queryable.ElementAtOrDefault](https://learn.microsoft.com/dotnet/api/system.linq.queryable.elementatordefault)). Both SQLite providers report 23 unsupported outcomes, including independent native type discovery and features they explicitly do not support. Failures reproduced on a reference provider are evidence for triage, not proof of an EF Core defect.


Pomelo MySQL passes 698 of 738 cases, including 270 generated native-type scenarios; it has 30 unsupported results, including sixteen primitive-collection cases and four JSON mapping cases its adapter excludes. It also reproduces the seven shared negative `ElementAt`/`ElementAtOrDefault`, `RightJoin`, and TPT save-count failures; three additional LINQ operators are untranslatable. PostgreSQL passes 1,233 of 1,274 cases, including 806 generated native-type scenarios and sync/async JSON complex-type filter/projection and bulk updates. It has 37 failures plus three untranslatable LINQ operators: the seven shared cases, sync/async `Least`/`Greatest` translation, sync/async parameterized `tsquery` equality, and six type rows with failures (`oidvector`, `int2vector`, their array forms, `regconfig`, and `tsquery`). The `regconfig` and `tsquery` mappings round-trip; their parameterized equality queries fail. `point` and `polygon` round-trip tests deliberately omit equality predicates because PostgreSQL does not define `=` for those store types. The migration test declares the `integer` to `bigint` transition explicitly, then verifies a 64-bit value round-trip on both MySQL and PostgreSQL.

The SQLite adapters pass sync/async complex-type JSON filter/projection and `ExecuteUpdate` operations with fresh-context verification. PostgreSQL passes the same JSON bulk updates; MySQL declares JSON mapping unsupported, including complex-type filtering/projection and bulk-update cases. The SQLite adapters pass public `CreateDbCommand` execution, parameterized collection modes, explicit `EF.MultipleParameters(collection)`, `EF.Functions.Random()`, case-insensitive collation queries, `SaveChanges(false)`, and external ADO.NET transaction enlistment on sync and async paths. PostgreSQL additionally passes schema-qualified function queries, sequence create/alter/restart/rename/drop operations, schema creation/removal, and schema comments verified through public catalog metadata. MySQL verifies database collation changes through `information_schema` and schema comments through public catalog metadata. Matching failures on reference providers remain evidence for triage, not automatic EF Core defect classifications.

SQLite precision-faceted decimal columns use TEXT affinity to avoid SQLite converting high-precision values to REAL. Both adapters now pass all synchronous and asynchronous decimal boundary and `[Precision(18, 4)]` round-trip cases. The explicit decimal-to-string value-conversion cases preserve all declared boundary values and work in sync and async predicates on both SQLite adapters. String fidelity also covers empty text, combining marks, non-Latin characters, supplementary Unicode characters, and parameterized equality across providers. The parameterized collection mode matrix covers `Constant`, `Parameter`, and `MultipleParameters` on sync and async paths; all six cases and explicit `EF.MultipleParameters(collection)` calls pass on both SQLite adapters. The seven failures reproduced across all four providers are async `ElementAt(-1)`, sync and async `ElementAtOrDefault(-1)`, sync and async `RightJoin` unmatched rows, and sync and async TPT `SaveChanges` counts. For negative `ElementAtOrDefault`, all four providers return the first row instead of the default required for an out-of-range index. `Untranslatable` is a separate structured outcome for `Queryable.Index`, `Take(Range)`, and `ElementAt(Index from-end)`. Reproduction across providers supports triage but does not by itself prove an EF Core defect. The comparison JSON retains each case and both reasons. Both providers pass the sync and async migration cases, which discover ten public migrations, apply five portable migrations across all providers, and capability-gate index rename, check-constraint, and add-key-constraint operations. MySQL additionally verifies added primary/unique/foreign-key and check constraints, an altered table comment, widening an integer column to round-trip a 64-bit value, cascade and set-null deletion, no-action delete rejection, and rollback to both a prior migration and `Migration.InitialDatabase`. The shared cases exercise table and column changes, indexes, data operations, and raw SQL migrations, then verify rollback and reapplication through fresh contexts. Both SQLite adapters pass sync and async `UseTransaction` cases that enlist EF Core in an externally created ADO.NET transaction, roll it back, and verify that a fresh context cannot read the rolled back row. MySQL passes sync and async ambient `TransactionScope` enlistment cases and verifies committed rows from fresh contexts. Both SQLite adapters verify `ReferentialAction.SetDefault` through a separate public migration and fresh-context readback.

Both SQLite ADO.NET layers omit the `DataTypes` collection, so independent native-type coverage is unavailable there. MySQL Connector reports 51 metadata rows representing 41 native names; the generated runner report records 33 discovered type/mapping rows as `PASS` and 13 as `UNLINKED` (the latter are not declared provider mappings). All 270 sync/async MySQL native-type cases pass, including decimal extrema; all 806 PostgreSQL scenarios include passing `numeric` extrema and scaled `money` boundaries. The remaining native-type failures are six PostgreSQL type rows, including vector mappings and parameter equality for `regconfig` and `tsquery`. Npgsql reports 133 types including arrays, ranges, multiranges, geometric types, full-text types, and provider CLR mappings; 110 discovered type rows pass, six fail, and 17 remain `UNLINKED`. The failures cover `oidvector`, `int2vector`, `oidvector[]`, `int2vector[]`, `regconfig` parameter equality, and `tsquery` parameter equality. The new OID/transaction-ID arrays, range arrays, geometric types, full-text types, `bytea[]`, and their mapped arrays pass round-trip coverage. Unsupported-looking native mappings are isolated so their failures do not cascade into unrelated tests. Per-type status is written to `ado-net-types.json` in each provider run directory. `UNLINKED` means there is no declared mapping profile for that discovered type and does not imply a conformance failure.

The standalone solution includes Microsoft SQLite and SQL Server, DuckDB.EFCore, Pomelo MySQL, and Npgsql PostgreSQL reference adapters. Pengdows candidate adapters are kept outside the solution because they reference the separate `pengdows.efcore.adonet` source tree. DuckDB.EFCore is an independent community reference provider, not a Microsoft provider. The MySQL adapter configures Pomelo for MySQL 8.4 and uses MySqlConnector for public ADO.NET metadata discovery. The PostgreSQL adapter configures Npgsql 10.0.3 and reads index, type, and schema-comment metadata through public PostgreSQL catalogs. MySQL explicitly reports filtered indexes, JSON mapping, primitive collections, `Least`/`Greatest`, `SetDefault`, sequences, and schema-qualified functions as unsupported.

```sh
dotnet build pengdows.efcore.conformance.slnx
export PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING='Data Source=/tmp/efcore-conformance.db'
dotnet run --project src/pengdows.efcore.conformance.Runner -- --run \
  tests/pengdows.efcore.conformance.EF10.Relational/pengdows.efcore.conformance.EF10.Relational.csproj \
  "$PWD/adapters/pengdows.efcore.conformance.Adapter.PengdowsSqlite/bin/Debug/net10.0/pengdows.efcore.conformance.Adapter.PengdowsSqlite.dll" \
  pengdows.efcore.conformance.Adapter.PengdowsSqlite.PengdowsSqliteAdapter /tmp/efcore-candidate-report --cleanup-database
```

Building the pengdows candidate adapter requires a checkout of `pengdows.efcore.adonet` at the sibling path referenced by its project file. The adapter is outside the standalone solution build.

## Current behavioral slice

The EF 10 relational tests exercise synchronous and asynchronous entity adds and range adds through both `DbSet` and `DbContext`, sync and async context disposal, dependency-injection context factory and scoped context creation, `DbSet` and `DbContext` attach/update/remove entry points and range operations, `DbSet.Local`, `DbSet.Entry`, `DbSet.AsQueryable`, `DbSet.AsAsyncEnumerable`, and `DbSet.GetAsyncEnumerator`, duplicate-key write failures with the failed entity exposed through `DbUpdateException.Entries`, query composition and streaming, descending multi-key order and pagination, nullable-key grouping with sums and conditional counts, async array/set/dictionary materializers, async `ForEachAsync`, sync and async query `Load`, `AsTracking` overrides, terminal query operators and their empty/multiple-result behavior, including sync/async `SingleOrDefault` multiple-match and `Single`/`Last` empty-sequence exceptions, negative and out-of-range index cases, and .NET `Index`/`Range` LINQ operators, set operators (`Contains`, `All`, `LongCount`, `Distinct`, `Union`, `Intersect`, and `Except`), inner `Join`, `SelectMany`, parameterized string `StartsWith`, `Contains`, and `EndsWith` predicates, including literal SQL wildcard characters in prefix values, aggregates, EF 10 `LeftJoin` and `RightJoin`, classic `GroupJoin`/`DefaultIfEmpty`, parameterized collection translation in constant, parameter, and multiple-parameter modes through sync and async query paths, single, split, filtered eager-loading, and optional one-to-one and many-to-many relationship queries, explicit collection and reference loading, TPH/TPT/TPC inheritance, complex property persistence, query translation, and sync/async nested updates, primitive collection round-trips, element queries including a parameterized null predicate, nullable elements, in-place mutation persistence, relationships, graph tracking and explicit cascade processing, tracking and direct `EntityEntry.DetectChanges`, sync/async behavior for all `PropertyAccessMode` values, shadow-property querying through `EF.Property` and EF 10 `EF.Constant`/`EF.Parameter`/`EF.MultipleParameters` collection predicate evaluation, escaped wildcard matching with `EF.Functions.Like`, parameterized compiled queries through `EF.CompileQuery` and `EF.CompileAsyncQuery`, sync/async save behavior with automatic change detection disabled, `SaveChanges(false)` persistence followed by `AcceptAllChanges`, context-wide sync/async `QueryTrackingBehavior`, sync/async snapshot and notification change-tracking strategies, `SaveChanges(false)` state retention followed by `AcceptAllChanges`, and changes with snapshot detection disabled, sync/async `WarningBehavior` handling for `Log`, `Ignore`, and `Throw`, `PropertyValues.SetValues` and snapshot helpers, tracker clearing, `DbSet` and `DbContext` range and key operations, current database values for tracked entities, tracked entity reload, property-entry values and modification state, no-tracking identity resolution, sync/async `DbContext` save events, save, relational query and non-query command, materialization, connection, transaction, and savepoint interceptors, concurrency detection, stale-delete conflicts, and sync/async update conflict resolution, transactions and savepoints including facade commit/rollback, explicit Serializable isolation selection, rollback-on-disposal, and explicit savepoint release, external ADO.NET transactions, database facade provider identification, transaction behavior and savepoint configuration, sync/async transaction begin/commit/rollback callbacks, externally enlisted transaction notifications, and savepoint create/rollback/release callbacks, command-timeout and connection-string configuration, external connection replacement and sync/async caller-owned connection survival after context disposal, named query filters, sync/async conditional `ExecuteUpdate` setter delegates, bulk update/delete with unchanged tracked state checked against fresh-context database results, including setting nullable properties to null, interpolated and raw SQL queries and commands (including `ExecuteSql`/`ExecuteSqlAsync`, scalar interpolated `SqlQuery<T>` and raw `SqlQueryRaw<T>`, and `CreateDbCommand` execution), migration discovery/application/state including table rename, raw SQL migration operations, and rollback/reapply, unique index enforcement from `[Index]`, built-in function translation from `[DbFunction]`, `EF.Functions.Random()` result fidelity, and case-insensitive `EF.Functions.Collate` queries on sync and async paths, and capability-gated `EF.Functions.Least`/`Greatest` behavior, nullable function result preservation on sync and async paths, `[PrimaryKey]`/`[Column]`/`[Unicode]` attribute mapping, `[DeleteBehavior(Restrict)]` enforcement plus database cascade and set-null behavior, decimal precision attribute round-trips, database deletion/recreation checks, synchronous and asynchronous database seeding hooks, and pending model change detection, common and additional CLR scalar round-trips, boundary values for signed integer limits, `DateOnly`, `TimeOnly`, `DateTime`, `DateTimeOffset` instant semantics and precision edges, booleans, empty binary values, and converted enums, sync/async store-generated integer keys and database default values, sync/async decimal precision boundaries and decimal-to-string value-conversion boundary round-trips across the CLR decimal range plus predicates, sync/async cancellation handling for query execution and saving, and sync/async nullable scalar insertion, update-to-null, null and non-null column comparison compensation, and fresh-context verification for integer, Boolean, decimal, text, date, time, binary, Guid, duration, `DateTime`, and `DateTimeOffset` values. Public EF Design coverage exercises C# migration code-generator selection, migration and snapshot generation, dry-run scaffold file outputs, and reverse-engineering model helpers against each adapter's annotation code generator and relational type mappings. Mapping attributes `[PrimaryKey]`, `[Column]`, and `[Unicode]` configure keys and columns verified through fresh contexts; `[DeleteBehavior(Restrict)]` is exercised with a dependent row and rejected database-side deletion. Persistence assertions use fresh contexts. The current inventory records 799 overload entries linked to runtime behavioral families, 0 uncovered design-time member families, and 0 entries awaiting classification. It classifies 3,532 entries as EF-owned with no provider contract and 8,357 provider-service or model-configuration entries as not directly applicable, each with a rationale. For the Core, Abstractions, and Relational runtime surface, inventory families have behavioral links or applicability rationales. The Design inventory has no unclassified members; detailed overload interactions and runtime behavioral matrix depth also remain unfinished. The inventory generator reports no unmatched EF Core selectors. Public type declarations, compiler-generated enum backing fields, and inherited `System.Object` overrides carry explicit non-applicability rationales because they are inventory nodes or EF-owned object behavior rather than provider operations.

## Unfinished work

This is an active EF Core 10 conformance slice. The counts below separate inventory classification from executable behavioral coverage.

| Work area | Current state | Work required |
|---|---|---|
| Public API inventory | 18,795 entries across four assemblies; 799 overload entries link to behavioral families; 0 member families are uncovered and 0 entries await classification. Full runs: 478 each on SQLite, 738 on MySQL, 1,274 on PostgreSQL, 478 on DuckDB, and 478 on SQL Server. | Expand scenario matrices, overloads, interactions, and independent sync/async execution. Inventory linkage is not proof that every overload or behavior has run. |
| Classification | 0 entries are `unclassified`; 0 member families are uncovered. | Review the explicit applicability rationales as EF contracts evolve. The remaining design dependency bags, migration file removal, and bundle entry points do not express database-provider behavior. |
| Failure triage | SQLite pair has no candidate-only failures. SQL Server has no candidate-only failures after the migration-comment fix. DuckDB has 12 and MySQL has 36 candidate-only failures; MySQL's candidate-only cases are native-type fidelity scenarios. Seven ordinary failures and three untranslatable LINQ cases are shared across prior SQLite/MySQL/PostgreSQL runs; PostgreSQL also has provider-specific mapping/query failures. | Compare each failure with documented EF contracts and reference-provider behavior; record a justified classification and rerun after fixes. Reference failures are evidence, not automatic EF Core defect classifications. |
| Native database types | MySQL and PostgreSQL provide independent catalog-backed inventories; the runner generates sync/async EF insert, fresh-context readback, update, null, and applicable scalar equality-query tests for declared mappings. Pomelo passes all 270 MySQL-generated scenarios; Pengdows MySQL has 36 candidate-only native-fidelity failures. PostgreSQL has 806 generated scenarios, including passing native `numeric`/`money` decimal boundaries; six type rows fail and 17 are unlinked. SQLite evidence is self-derived. | Add boundary values for non-decimal native type families and richer type-specific query behavior. Expand declared profiles and add independent catalog inventories for additional providers. |
| Provider breadth | Paired execution now includes Pengdows and Microsoft SQLite, Pengdows and Pomelo MySQL 8.4, Pengdows and DuckDB.EFCore, and Pengdows and Microsoft SQL Server 2022; Npgsql PostgreSQL 17 remains a reference run. | Run against more relational providers and server versions. Keep provider capability declarations explicit and preserve the same shared expectations. |
| Contract evolution | EF Core 10.0.14 is the only executable target | Add EF Core 11 as a separate target after establishing its release contract; regenerate its assembly inventory and add version-specific tests only where APIs or behavior differ. |

### Latest additional provider comparisons

These runs use the same EF Core 10 relational suite with independent disposable databases/files. DuckDB's reference implementation is the community `DuckDB.EFCore` provider; SQL Server's is Microsoft's `Microsoft.EntityFrameworkCore.SqlServer`.

| Engine | Candidate | Reference | Both pass | Candidate-only failures | Shared failures | Reference-only failures |
|---|---:|---:|---:|---:|---:|---:|
| DuckDB | 387 pass / 49 fail / 42 unsupported | 372 pass / 33 fail / 67 unsupported / 6 skipped | 360 | 12 | 29 | 4 |
| MySQL 8.4 | 662 pass / 46 fail / 30 unsupported | 698 pass / 10 fail / 30 unsupported | 662 | 36 | 10 | 0 |
| SQL Server 2022 | 449 pass / 26 fail / 3 untranslatable | 447 pass / 28 fail / 3 untranslatable | 447 | 0 | 29 (including 3 untranslatable) | 2 |

DuckDB's candidate-only failures currently concern raw SQL parameter binding, `EF.Functions.Random`, and Serializable isolation. MySQL's candidate-only failures are native-type fidelity scenarios. The SQL Server candidate now has no failures that are unique to it; the two reference-only failures are savepoint-release cases. Reference-only and shared failures are preserved in the machine-readable `--compare` reports; a reference failure is evidence for triage, not proof of an EF defect.

### Completion criteria

The EF Core 10 milestone is complete when all applicable API contracts have behavioral scenarios with sync and async coverage where both exist; discovered native mappings have independently executed fidelity cases; failures are triaged; and reports separate execution outcomes from static test links. The Design API inventory currently has no uncovered or unclassified members, with explicit rationales for APIs that do not express provider behavior. This does not complete the behavioral matrices. Native mapping coverage is an initial subset, not complete database-type coverage: non-decimal boundary cases and many unlinked discovered types remain.

ADO.NET type discovery preserves raw metadata and, when the provider returns CLR `Type` objects, their assembly-qualified identities. The run report summarizes `DataTypes` availability, duplicate names, missing CLR mappings, and unresolved CLR names. Native type coverage is computed only from independent discovery. When discovery is self-derived, `NativeTypeCoverage` is empty. Independent inventories report `PASS` when all generated sync/async cases for a declared mapping pass, `FAIL` for observed failing cases, `PARTIAL` when only some expected cases ran, `NOT_EXECUTED` when linked scenarios did not run, and `UNLINKED` when no provider mapping profile claims the discovered type. These are runtime results, not static annotations.

## Version baseline

EF Core packages are pinned to 10.0.14, the stable version selected for this baseline. The package version is centralized for consistent inventory and test runs.
