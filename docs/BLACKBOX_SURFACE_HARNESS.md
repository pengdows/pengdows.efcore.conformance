# Black-box surface harness
For the provider conformance plan, verdict contract, EF 10 cases, and calibration gates, see [EF Core provider conformance plan](EFCORE_CONFORMANCE_PLAN.md).

Purpose: test every public EF Core 10 API that a relational provider can observe, using only public calls and observable output.
This follows the completion criteria in `README.md` and `llms.txt`: every applicable API family has behavioural scenarios, sync and
async where both exist, with overload, boundary, failure and composition cases, and reports separate pass, fail, unsupported,
infrastructure error and uncovered work.

## Rules

- A case is an input and an observable output. Assertions compare results, rows, schema visible through the database, thrown
  exception types, and EF's documented return values. No generated SQL, no internal types, no service registrations.
- A case has one of two oracles. **Declared**: EF documents the answer, so the case asserts it. **Differential**: EF defines no
  single answer, so the case records the output on every provider and a divergence is a finding.
- Sync and async variants run independently. An overload runs as its own case.
- The build enforces these rules; see "Black-box rule" in `README.md`.

## Scope

The unit is a public member from `manifests/efcore-10-api-inventory.json`, including each overload. Dispositions are reviewed, not
trusted: a member is excluded only when no public call can produce observable output (for example a type declaration, an enum
member, a constant, or an obsolete error). Members that are EF-owned but callable, such as model metadata reads on a built model,
are cases.

## Phases

0. **Enumerate.** For every member, record its family, its overloads, its sync/async pair, and the driver it needs (model build,
   query, context, database facade, change tracker, migrations, scaffolding). Output: a case list with a count per family.
1. **Value catalogue.** One generator of inputs per parameter type (int, string, Guid, DateTime and friends, enumerations, the
   entity types of a fixture model). Inputs cover boundaries and null.
2. **Drivers.** One driver per family that performs the EF operation that exercises the member and returns its observable output.
3. **Oracles.** Declared expectations where EF documents them; differential comparison elsewhere.
4. **Report.** Per case: pass, fail, unsupported, infrastructure error, or not run, with the reason. Completeness counts come from
   `--completeness`; correctness comes from `--compare` over the same case IDs; speed is recorded per case.

## Scope rule (2026-10-31)

Only the external surface a user of EF Core calls is in scope. Types in `.Internal.` namespaces, EF utility types, and provider-facing
service interfaces (for example `ITypeMappingSource`) are excluded, because testing them black-box would mean implementing or
reaching into EF's internals. Each exclusion carries its reason in the case list.

## Current verified state (2026-11-11)

The SQLite and candidate DuckDB reports are under `/tmp/ef10-vlatest15-*`. The refreshed skuirrels reference report and combined gate are under `/tmp/ef10-next-duckdb-skuirrels-matrix` and `/tmp/ef10-followup-gate-four.json`; they are local run artifacts, not
committed snapshots.

| Provider | Cases | Pass | Fail | Unsupported | Errors | Skipped/inconclusive |
|---|---:|---:|---:|---:|---:|---:|
| Microsoft EF Core SQLite 10.0.14 | 608 | 578 | 5 | 24 | 0 | 1 |
| pengdows.efcore.adonet SQLite 1.0.0 | 608 | 584 | 0 | 24 | 0 | 0 |
| DuckDB.EFCore reference 1.0.7 | 1,186 | 911 | 216 | 42 | 0 | 17 |
| pengdows ADO.NET DuckDB 1.0.0 | 1,186 | 1,024 | 104 | 51 | 0 | 7 |

The gate accounts for 18,795 upstream API entries: 17,945 explicit exclusions and 850 applicable APIs. All applicable APIs have
API-specific selectors; no overloads are unverified, no applicable API entries are uncovered, and all applicable API rows have provider
outcomes. It links 405 API behavior contracts and attributes 570 test methods. Eleven of 22 broad behavior domains are complete and
eleven remain partial. Both the report-classifier and defective-provider positive controls pass. Selector linkage establishes
traceability; it does not establish full behavioral coverage.

The struct complex collection scenario is now a negative model-validation test for EF10's documented unsupported shape; a class-based
JSON complex collection remains covered for metadata. Pengdows SQLite has zero failing cases. Microsoft SQLite findings include
negative `ElementAt` semantics and `RightJoin`. SQLite `Least`/`Greatest` are declared unsupported.
DuckDB findings include BigInteger and scalar alias mappings, decimal and temporal type fidelity, negative `ElementAtOrDefault`,
`RightJoin`, and migration default-value behavior. These are provider findings, not missing API attribution.

The DuckDB native type inventories have 83 candidate entries (58 pass, 13 fail, 11 unlinked) and 121 independent reference entries
(63 pass, 36 fail, 22 unlinked). The newly covered `TIME_NS` mapping fails six round-trip/update/query cases and passes two parameter cases on both DuckDB implementations. Remaining unlinked entries are structured or pseudo types. The failed mappings include
BigInteger, decimal aliases, temporal aliases, and scalar aliases.

The migration suite now applies generated migration scripts synchronously and asynchronously across all four providers and checks
schema and migration history. All four adapters declare idempotent script generation unsupported, and sync/async tests verify the
declared refusal. Both classifier and defective-provider controls pass in the latest gate. The suite remains **incomplete** while the
eleven partial behavior domains and provider findings are unresolved. The per-provider contract details are available by running:

```sh
dotnet run --project src/pengdows.efcore.conformance.Runner -- --contract-gate \
  manifests/efcore-10-api-inventory.json \
  tests/pengdows.efcore.conformance.EF10.Relational/bin/Debug/net10.0/pengdows.efcore.conformance.EF10.Relational.dll \
  manifests/implementation-ledger.json /tmp/ef10-contract-audit.json \
  /path/to/microsoft-sqlite/conformance-results.json \
  /path/to/pengdows-sqlite/conformance-results.json \
  /path/to/duckdb-reference/conformance-results.json \
  /path/to/duckdb-candidate/conformance-results.json
```

`--contract-gate` inventories method attributes and provider result cases; family-level API references stay visibly unverified. Provider
capabilities are only UNSUPPORTED where the database engine itself lacks the behavior. Provider implementation gaps remain FAIL results.
The DuckDB exception for `foreign-key-cascade` is based on DuckDB's documented foreign-key limitation; its native type catalog and
collation/comment support are obtained through DuckDB's public catalog/API.

## Remaining work

1. Close the partial domains `EF10-MODEL-01`, `MODEL-02`, `QUERY-01`, `QUERY-03`, `PERSIST-02`, `PERSIST-03`, `TX-01`, `MIG-01`,
   `MIG-02`, `TYPE-01`, and `TYPE-02`, including remaining model, query, persistence, transaction, migration, and type boundaries.
2. Review the 850 API-specific selector assertions against the intended overload, boundary, failure, and sync/async behavior.
3. Reconcile the remaining 11 candidate and 22 reference unlinked native types; add probes or a reviewed rationale where no scalar
   mapping is applicable.
4. Triage provider failures, fix provider defects where in scope, and rerun the four suites and gate after each tranche.

No item may be removed from the inventory because its implementation is difficult. Record a specific exclusion rationale only when the
public API has no observable provider behavior.
