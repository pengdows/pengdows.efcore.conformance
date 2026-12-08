# EF Core 10 conformance implementation ledger

The machine-readable source ledger is [`implementation-ledger.json`](implementation-ledger.json). The versioned contract source is
[`CONFORMANCE.md`](CONFORMANCE.md).

## Current gate

**INCOMPLETE.** The refreshed 2026-11-18 gate inventories 18,795 upstream API entries, 17,945 explicit exclusions, and 850 applicable APIs.
All applicable APIs have API-specific selectors; there are no unverified overloads, unclassified APIs, uncovered applicable APIs,
or applicable API rows without provider outcomes. The gate links 405 API behavior contracts and attributes 586 test methods across
22 broad behavior domains. Eleven domains are marked complete and eleven remain partial. Both defect-detection controls pass.
Selector linkage establishes traceability; it does not establish that all behavior boundaries have been tested.

## Latest provider runs

| Provider | Cases | Pass | Fail | Unsupported | Errors | Skipped/inconclusive |
|---|---:|---:|---:|---:|---:|---:|
| Microsoft EF Core SQLite 10.0.14 | 624 | 592 | 7 | 24 | 0 | 1 |
| pengdows.efcore.adonet SQLite 1.0.0 | 624 | 598 | 0 | 24 | 0 | 0 |
| DuckDB.EFCore reference 1.0.7 | 808 | 661 | 109 | 21 | 0 | 17 |
| pengdows.efcore.adonet DuckDB 1.0.0 | 808 | 716 | 34 | 51 | 0 | 7 |

The current gate is `ef10-validation-2026-11-18.json`, generated from full reports in `/tmp/ef10-ms-v5`, `/tmp/ef10-pg-v6`, `/tmp/ef10-ref-v5`, and `/tmp/ef10-cand-v8`. It links 586 attributed test methods and has no uncovered applicable APIs, but 11 broad behavior domains remain partial. The two new shadow-property/query-filter tests are included in each full run and pass on all four providers. DuckDB totals are aligned at 808 after matching the candidate's decimal alias probe facets to the reference profile.

The normalized DuckDB `--compare` result matches all 808 case identities. The reference passes 661; Pengdows passes 637 of those, leaving 24 reference-pass gaps (19 declared unsupported, 5 failing). `MeetsOrExceedsReference` is false. This is the provider parity measure; raw total pass counts are not comparable when case sets differ.

The latest migration-script tests generate and apply ordinary migration scripts synchronously and asynchronously on all four providers.
All four providers declare idempotent script generation unsupported, and the sync/async tests verify that it refuses the request.
The candidate SQLite migration script exposed an invalid transaction-start statement; the ADO.NET dialect now emits SQLite's
`BEGIN TRANSACTION;`. DuckDB's candidate dialect now terminates its `START TRANSACTION;` statement as well.

The struct complex collection case is now a negative model-validation test for EF10's documented unsupported shape; a class-based JSON
complex collection still covers the supported metadata path. This removed the former struct round-trip failures on all providers.
Pengdows SQLite now has zero failing cases. Microsoft SQLite findings include negative `ElementAt` behavior and `RightJoin`.
SQLite `Least`/`Greatest` are declared unsupported. The current
DuckDB findings include unsupported/incorrect BigInteger and scalar alias mappings, decimal and temporal type fidelity, negative
`ElementAtOrDefault`, `RightJoin`, and migration default-value behavior. These are provider findings, not coverage omissions.

DuckDB native type inventories now report:

| Inventory | Types | Pass | Fail | Unlinked |
|---|---:|---:|---:|---:|
| Candidate ADO.NET | 83 | 58 | 13 | 11 |
| Independent reference | 121 | 63 | 36 | 22 |

The remaining unlinked types are mainly structured/pseudo types. The failing mappings include BigInteger, decimal aliases, temporal aliases,
and scalar aliases. Each still needs a probe, a provider fix, or a reviewed rationale when no scalar mapping is applicable.

## Resume point

1. Close the eleven partial domains: `EF10-MODEL-01`, `MODEL-02`, `QUERY-01`, `QUERY-03`, `PERSIST-02`, `PERSIST-03`, `TX-01`,
   `MIG-01`, `MIG-02`, `TYPE-01`, and `TYPE-02`. Current gaps include model/table splitting, relationship behavior,
   query edge cases, DuckDB persistence and transaction outcomes, migration failures and design-time generation, and type boundary coverage.
2. Review API-specific selector assertions against their intended overload, boundary, failure, and sync/async contracts; do not equate
   selector counts with completed behavioral coverage.
3. Reconcile all independently discovered database types, especially the remaining 11 candidate and 22 reference unlinked types, and
   add or justify schema, binding, null, precision/scale/length, and lossless round-trip cases.
4. Rerun the four provider suites and `--contract-gate` after each tranche. The latest report artifacts are under `/tmp/ef10-ms-v4`,
   `/tmp/ef10-pg-v5`, `/tmp/ef10-ref-v4`, and `/tmp/ef10-cand-v6`; the combined gate is `manifests/ef10-validation-2026-11-18.json`.

The suite remains incomplete until the eleven partial behavior domains are resolved and provider findings are triaged. It currently has
zero uncovered applicable API entries, and both the report-classifier and defective-provider positive controls pass.
