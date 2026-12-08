# MySQL parity record, 2026-12-08

Scope: pengdows.efcore.adonet on MySQL 8.4 through MySqlConnector only. The MySql.Data lane is out of scope by decision (see project memory). Pomelo (MySqlConnector-based) is the MySQL reference; Oracle's EF provider depends on MySql.Data and is not used for parity.

## Result

pengdows relational suite (`profiles/pengdows-mysql.json`, MySQL 8.4.11):

- 861 total: 801 passed, 1 failed, 2 untranslatable, 32 unsupported, 25 skipped, 0 undeclared, 0 errors.

The runner now reports `failed` (Fail only) and `untranslatable` separately. Earlier ledgers counted untranslatable outcomes as failures.

## Documented differences

| Case | pengdows MySQL | Pomelo (MySqlConnector) | Microsoft SQLite (reference) | Status |
|---|---|---|---|---|
| `AsyncEnumeration_ObservesCancellationAfterReturningAnItemAndContextRemainsUsable` | Fail: no `OperationCanceledException` after cancel | Fail (same) | Pass | Documented difference, matches Pomelo. Driver-level cause not confirmed (see below). |
| `BigInteger` server predicate, sync and async | Untranslatable | Fail | Untranslatable | Matches the EF reference. EF Core does not translate `BigInteger` comparisons. |

Cancellation outcome by adapter, from direct runs: pengdows MySQL, Pomelo, and pengdows PostgreSQL fail; SQLite, pengdows SQL Server, and Microsoft SQL Server pass. The cause is not confirmed as MySqlConnector and Npgsql buffering rows, which would explain the pattern but is a hypothesis.

## Corrections to earlier claims

- Microsoft's SQLite provider does not pass the `BigInteger` predicate cases; it reports them untranslatable. The earlier statement that it did was wrong.
- The MySQL 8.4 schema failures are now skipped under the existing `schemas` capability (MySQL declares it unsupported) instead of failing on the dialect's `Throw` default.
- The `DateTimeOffset` offset check is a separate capability, `datetimeoffset-offset-roundtrip`. MySQL and PostgreSQL declare it unsupported; PostgreSQL rejects non-UTC writes outright.

## Not covered by this record

- MariaDB and SingleStore parity.
- Full strict runs for the non-MySQL adapters after the `stored: true` change in `FeatureSchema.cs`. SQLite (full) and the SQL Server and PostgreSQL temporal tests were re-run; the full SQL Server and PostgreSQL suites were not.
