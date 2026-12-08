# MySQL provider ledger, 2026-12-06

Four EF Core 10 MySQL providers run through the same conformance profiles on MySQL 8.4 and 5.7. Counts are the runner's own `Results:` lines (raw run output under the scratch ledger folder, `ledger.json` beside this file).

- **pengdows**: `profiles/pengdows-mysql.json`, the sibling `pengdows.efcore.adonet` source, with detection on by default.
- **Pomelo (upstream)**: `profiles/pomelo-mysql.json`, Pomelo.EntityFrameworkCore.MySql 10.0.0-rtm.3, built locally.
- **Pomelo-kit**: `profiles/pomelo-kit-mysql.json`, the port in `~/prj/pomelo-kit`.
- **Oracle**: `profiles/oracle-mysql.json`, MySql.EntityFrameworkCore 10.0.12.

Both Pomelo adapters now detect the server version (`ServerVersion.AutoDetect`). Before this run they hard-coded 8.4. Oracle detects its own version.

## Black-box behaviour suite (`tests/pengdows.efcore.conformance.MySql.Behavior`, 52 cases)

| Provider | 8.4 | 5.7 |
|---|---|---|
| pengdows | 52 pass | 51 pass, 1 fail |
| Pomelo (upstream) | 49 pass, 3 fail | 49 pass, 3 fail |
| Pomelo-kit | 49 pass, 3 fail | 49 pass, 3 fail |
| Oracle | 41 pass, 11 fail | 1 pass, 51 fail |

Failures:
- **pengdows, 5.7:** `Group_by_a_date_part_then_filter_on_the_key` (`Unknown column 'b0.Key' in 'having clause'`). Known; in the shared generator.
- **Pomelo and Pomelo-kit:** `Math.Floor` and `Math.Ceiling` on decimal return Int64 (cast error); decimal `Math.Round` rounds midpoints away from zero.
- **Oracle, 8.4:** `DateOnly` reads fail with `DateTime` cast (6 cases, incl. nested skip/take, nullable bool predicates, date-part group, DateTimeOffset components, DateOnly parts, every CLR type round trip); decimal `Round` midpoint; `Math.Log` with a base throws on a nullable value; `Remove` does not translate; a backslash parameter does not round-trip; Guid keys do not sort in insert order.
- **Oracle, 5.7:** almost everything fails: its generated SQL uses an alias form MySQL 5.7 rejects (`AS \`b\``). Oracle does not check the server version.

## Relational EF10 suite (`tests/pengdows.efcore.conformance.EF10.Relational`, 860 cases)

| Provider | 8.4 | 5.7 | Comparable? |
|---|---|---|---|
| pengdows | 799 pass, 9 fail, 32 unsupported, 20 skipped | 773 pass, 35 fail, 32 unsupported, 20 skipped | yes |
| Pomelo (upstream) | 26 pass, 89 fail, 499 error | same | no: model does not initialize |
| Pomelo-kit | 25 pass, 51 fail, 432 error | same | no: model does not initialize |
| Oracle | 55 pass, 141 fail, 608 error | same | no: model does not initialize |

The upstream providers cannot build the shared relational model, so their relational rows measure setup failure, not query behaviour:
- Pomelo and Pomelo-kit reject EF Core 7's `ToJson()` mapping in the shared model ("EF Core 7.0 JSON support isn't currently implemented").
- Oracle rejects the model with `Relational:DefaultMappings` and a null store type for a JSON column.

Their `json-mapping` capability is declared unsupported, but the fixture still builds the whole model, so the declaration doesn't prevent the failure. Gating the model by capability would be the fix; it is not done.

## Capability declarations

Strict mode requires every known capability to be declared. Pomelo and Oracle lacked two declarations (`isolation-serializable`, `idempotent-migration-scripts`). These were added: `isolation-serializable` supported, `idempotent-migration-scripts` unsupported (not verified for these providers). Oracle also declares `parameterized-collection-modes` unsupported. Pomelo-kit declares every known feature supported, so it is not gated.

## Earlier blackbox mapping

The Pomelo test map (`manifests/pomelo-own-test-map.tsv`) classifies 81 black-box tests: 68 covered, 4 partial, 9 deferred. That map was not regenerated for this run.

## Caveats

- Oracle's connection string now uses `SslMode=Disabled`, MySql.Data's spelling. Its earlier run had no SSL option and failed on 5.7 at the TLS handshake.
- A run was interrupted once and restarted; the table reflects the restarted sweep plus the Oracle reruns.
- One run per cell. No repeat runs, so timing-sensitive cases are not separated from flakes.
