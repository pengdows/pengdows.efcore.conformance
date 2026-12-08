# Black-box behaviour suite across engines, 2026-12-06

The 52-case behaviour suite (`tests/pengdows.efcore.conformance.MySql.Behavior`) ran on every engine's profile. Counts are the runner's `Results:` lines; the machine-readable copy is `mysql-ledger-2026-12-06-engines.json`. The MySQL rows match `mysql-ledger-2026-12-06.md`.

| Provider | Engine | Pass / 52 | Fail |
|---|---|---|---|
| pengdows ADO.NET | MySQL 8.4 | 52 | 0 |
| pengdows ADO.NET | MySQL 5.7 | 51 | 1 |
| Pomelo (upstream) | MySQL 8.4 | 49 | 3 |
| Pomelo (upstream) | MySQL 5.7 | 49 | 3 |
| Pomelo-kit | MySQL 8.4 | 49 | 3 |
| Pomelo-kit | MySQL 5.7 | 49 | 3 |
| Oracle | MySQL 8.4 | 41 | 11 |
| Oracle | MySQL 5.7 | 1 | 51 |
| pengdows ADO.NET | SQLite | 46 | 6 |
| Microsoft EF SQLite | SQLite | 47 | 5 |
| pengdows ADO.NET | DuckDB | 47 | 5 |
| DuckDB.EFCore | DuckDB | 46 | 6 |
| pengdows ADO.NET | SQL Server 2022 | 47 | 5 |
| Microsoft EF SQL Server | SQL Server 2022 | 1 | 51 |

## Suite-caused failures (not provider defects)

These come from assumptions in the MySQL-written suite, so they say nothing about the provider:

- **`VERSION()` probe:** the lateral-support tests call `VERSION()` to decide whether LATERAL is expected. SQLite and SQL Server have no such function, so those cases error on every provider there. On DuckDB, LATERAL is supported, so the "refuses without it" case expects an exception that never comes.
- **Explicit keys into identity columns:** the batch and explicit-key cases assume MySQL's auto-increment accepts explicit values. SQL Server's identity columns reject them, which fails Microsoft's EF SQL Server reference on 49 cases.
- **Default collation:** the case-insensitive equality case assumes MySQL's default collation. SQLite, DuckDB and SQL Server compare case-sensitively by default.
- **Guid ordering:** the sequential-Guid case expects an ordering that only a MySQL text sort gives. Every non-MySQL provider fails it, including pengdows.

The model's `datetime(6)` column type was MySQL syntax and failed on SQL Server. It now uses each provider's default mapping, and MySQL results are unchanged after that edit.

## Real differences to look at

- **Remove in filters** does not translate on SQLite, DuckDB or Oracle. pengdows fixed this for MySQL in the shared translator, but SQLite and DuckDB still fail it, so the fix is not yet sufficient or those engines use a different path. Not yet investigated.
- **Round on decimal midpoints** rounds away from zero on DuckDB, SQLite, SQL Server and Oracle, and on Pomelo. pengdows's MySQL fix does not cover those engines.
- **Log with a base** fails on SQL Server with an invalid floating-point operation.
- **DateTimeOffset hour and millisecond components** fail on DuckDB.EFCore (the reference), not on pengdows.

## Caveats

- One run per cell.
- The Microsoft SQL Server and Oracle 5.7 rows reflect their suite assumptions and their own SQL, not a complete check of those providers.
