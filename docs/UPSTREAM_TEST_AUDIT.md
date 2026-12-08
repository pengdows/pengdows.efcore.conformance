# Upstream test audit: what the reimplemented providers test, and what we should test

Audit of the test suites of the providers pengdows reimplements, against the shared EF Core 10 conformance suite and the pengdows
adonet provider tests. Counts are test attributes (`[Fact]`, `[Theory]`, `[SkippableFact]`) in the checkouts available locally on
2026-10-30. Topic counts are files whose name or body mentions the topic, so they are rough: use them to rank, not to measure.

## Sources and size

| Provider | Source | Local checkout | Test attributes |
|---|---|---|---:|
| Pomelo MySQL (EF Core, MySQL 8.4) | `Pomelo.EntityFrameworkCore.MySql/test` | yes | 873 |
| Oracle MySQL EF Core (`MySql.EntityFrameworkCore`) | `oracle-upstream/EFCore/tests` | yes | 153 (plus `MySQL.Data` 1,497, which is the ADO.NET driver, not EF) |
| Npgsql EF Core (PostgreSQL) | `npgsql-efcore-upstream/test` | yes | 1,766 |
| skuirrels DuckDB EF provider | `efcore/DuckDB.EFCoreProvider/test` | yes | 4,887 |
| Microsoft SQL Server EF Core | EF Core functional and specification tests | **no** (only the compiled `Microsoft.EntityFrameworkCore.Relational.Specification.Tests` package in the NuGet cache) | not counted |
| Microsoft SQLite EF Core | as above | **no** | not counted |
| pengdows conformance (EF10 relational) | `tests/pengdows.efcore.conformance.EF10.Relational` | yes | 446 |
| pengdows adonet providers | `pengdows.efcore.adonet/test` | yes | 873 |

The Microsoft suites are the shared specification that Microsoft's own providers run. Obtaining their source is the first step for
auditing those two providers.

## What the upstream suites are made of

The big upstream suites are mostly EF Core's shared functional tests, run per provider, plus provider-specific translation and
scaffolding tests. Areas to compare against upstream and remaining gaps:

- **Query translation families** (Npgsql, skuirrels): arithmetic, bitwise, comparison, DateTime, DateOnly, DateTimeOffset, duration,
  math, BigInteger, byte array, enum, and character conversion. We now have direct sync/async probes for decimal math, integer bitwise operators, `Math.Abs`/`Math.Sqrt` with negative input, DateTimeOffset/TimeSpan parameter predicates, BigInteger top-level and server projections, BigInteger server predicates, enum predicates, byte-array equality, DateTime.AddDays projections, and string-indexer character projections. BigInteger server projection, math, AddDays, and character projection pass on all four providers; the BigInteger server predicate fails translation on all four.
- **Shared query shapes** (all four): the Northwind, Gears of War, and Conference Planner query suites, with many-to-many, navigations,
  query splitting, set operators and complex navigations. We have `QueryTests`, `QuerySetOperatorTests` and a few navigation tests.
- **Scaffolding and reverse engineering** (Pomelo: 67 files mention it; skuirrels: `DuckDBCatalogScaffolding`, `DuckDBCodeGeneratorTest`,
  `DuckDBDatabaseModelFactoryTest`; Oracle: `MySQLDatabaseModelFactoryTest`, `MySQLCodeGeneratorTest`). Ours exercises scaffolding helpers
  and migration generation. The Pengdows SQLite reverse-engineering test now compiles the generated context and entity files,
  reads a row seeded through ADO.NET, writes another row through the generated EF model, and verifies that write through ADO.NET.
  Other providers still lack reverse-engineering service adapters, so that provider-specific path is skipped for them.
- **Compiled models** (Pomelo: 63 files; skuirrels and Npgsql have `CompiledModel` tests). Ours compiles and initializes generated compiled-model source, verifies generated entity metadata, and persists/queries data through a fresh context using the generated model on all four providers.
- **Shadow properties and keyless or view mappings** (Pomelo 22 and 6, skuirrels 14 and 22). Ours has `ToView`/`ToQuery` coverage
  plus sync/async shadow-property persistence tests that inspect metadata, set and modify the shadow value through `EntityEntry`,
  reload it through EF, and verify it through ADO.NET. New sync/async query probes compose `EF.Property` shadow predicates with
  named query filters and no-tracking results; both pass on all four providers.
- **Table and entity splitting** (all three have 15 to 17 files). Ours now directly verifies entity splitting and two entity types sharing
  one table with sync and async fresh-context round trips.
- **Full-text and fuzzy string matching** (Pomelo and Npgsql). Ours has some coverage of string functions; the search functions are not
  tested as such.
- **Batching**: SaveChanges insert, update and delete commands have sync/async command-count checks at `MaxBatchSize(2)` on adapters
  exposing batch-size configuration. `ExecuteUpdate` and `ExecuteDelete` each issue one set-based statement, so their batching threshold
  is not applicable; remaining upstream batching comparisons should focus on multi-command bulk APIs if the provider exposes them.
- **Connection and execution strategy**: Npgsql's `ExistingConnectionTest` and `ExecutionStrategyTest`, Oracle's `ConnectionTests`.
  The adonet repo has retry and execution-strategy tests, but the conformance suite does not.
- **DataBinding**: one or two files upstream, eight in ours by name, so this is already covered.

Areas where we are at or above upstream: `Find` (ours 55 files by name, upstream 23 to 68), keyless and view mapping, concurrency
detection, savepoints and transactions, and interception.

## Priorities

**P1: cover the shared functional surface every provider runs.** These are the largest gaps and affect every user.
1. Fix server-side BigInteger predicate translation, then add remaining math edge cases; DateTime.AddDays projection and string-indexer character projection pass sync and async on all four providers. Integer bitwise, DateTimeOffset/TimeSpan parameter, BigInteger client-projection, enum predicate, and byte-array equality probes also run sync and async.
2. Scaffolding and reverse engineering: the generated entity model/code round trip now passes on Pengdows SQLite; add reverse-engineering
   service adapters and run it against the reference providers where their design-time services are available.
3. Shared query shapes: many-to-many, complex navigations, query splitting.

**P2: provider-specific behaviour that users hit.**
5. Shadow-property persistence and query-filter composition now pass on all four providers; compare remaining upstream navigation and keyless/view interactions.
6. Table and entity splitting are directly verified. Optional one-to-one dependent removal now passes sync/async on all four providers with a fresh-context principal check; expand relationship update/delete edge cases.
7. SaveChanges insert, update and delete batching boundaries have sync and async probes at max batch size 2 on both SQLite adapters. `ExecuteUpdate`/`ExecuteDelete` are covered as single set-based statements.
8. Full-text and fuzzy string search, on the providers that have them.

**P3: infrastructure and edge cases.**
9. Execution strategy and existing-connection behaviour, from the adonet tests, promoted into the conformance suite.
10. DefaultValues and generated defaults.

## How this maps to the completeness axis

Each item above is a group of upstream test cases, not a single API. When we add a scenario, link it to the manifest entries it
covers (`BehavioralCoverage`), so the completeness output counts it. The 2026-11-18 full-provider gate is saved at
`manifests/ef10-validation-2026-11-18.json`. It links all 850 applicable EF10 APIs to API-specific selectors, with zero uncovered
API entries, zero unclassified APIs, zero unverified overloads, and zero untested behavior contracts. The latest full suites ran 624 cases
per SQLite provider, and 808 for each DuckDB provider after matching decimal alias probe facets. Results were Microsoft SQLite 592 pass / 7 fail /
2 untranslatable / 24 unsupported / 1 skipped; Pengdows SQLite 598 pass / 0 fail / 2 untranslatable / 24 unsupported; reference
DuckDB 661 pass / 109 fail / 2 untranslatable / 21 unsupported / 17 skipped; and Pengdows DuckDB 716 pass / 34 fail /
2 untranslatable / 51 unsupported / 7 skipped. The normalized pairwise comparison matches all 808 cases: Pengdows passes 637 of
the reference's 661 passing cases, leaving 24 gaps (19 declared unsupported and 5 failing). Eleven of 22
broad behavior domains remain marked partial because provider outcomes include
failures or declared unsupported features. This is provider conformance work, not missing API-selector or untested-contract
coverage.

On 2026-11-18, after adding the generated-model round trip and shadow-property persistence/query-filter cases, the focused
reverse-engineering round trip passed on Pengdows SQLite, and all four shadow-property cases passed on every provider. The full
results above include both additions. The gate still shows 11 of 22 broad behavior domains as partial because provider outcomes
include failures and unsupported features.

Current DuckDB candidate fixes make integer division truncate toward zero, preserve decimal precision for `dec`/`numeric` aliases,
and return the LINQ default for negative `ElementAtOrDefault` indices on both candidate providers. Remaining DuckDB candidate
failures include BigInteger predicate translation/mapping, migration operations rejected by DuckDB, NUL string truncation,
comment metadata, TIME WITH TIME ZONE mapping, and delete ordering/cascade behavior. Provider-specific unsupported cases include
savepoints, foreign-key cascade, migration operations, batch-size configuration, and other adapter-declared features. The saved
validation JSON contains the per-contract outcome aggregates. Detailed runner artifacts are temporary under `/tmp` and should be
regenerated when deeper failure triage is needed.

## Not yet audited

- Microsoft SQL Server and SQLite functional suites: source not available locally.
- Oracle's `EntityFramework` (EF6) tests: out of scope, since pengdows targets EF Core.
