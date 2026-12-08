# MySQL behaviour suite (black box)

Observable MySQL behaviour through EF Core's public API only: values written, read back, filtered and compared. Tests do not
inspect SQL, reference a provider assembly, or depend on provider internals, so the same assertions run against every MySQL
adapter. A test records what a user sees; where engines legitimately differ, the assertion states the expected MySQL result.

This suite is for provider-owned MySQL behaviour that the shared EF10 suite does not cover. It is run with the MySQL profiles,
not the whole matrix: it does not add a capability that every adapter would have to declare.

## Run

```sh
export PENGDOWS_EFCORE_CONFORMANCE_CONNECTION_STRING=...   # set by --run-profile from the profile
dotnet run --project src/pengdows.efcore.conformance.Runner -- --run-profile profiles/pengdows-mysql.json \
  tests/pengdows.efcore.conformance.MySql.Behavior/pengdows.efcore.conformance.MySql.Behavior.csproj /path/to/report --cleanup-database
dotnet run --project src/pengdows.efcore.conformance.Runner -- --run-profile profiles/pomelo-kit-mysql.json \
  tests/pengdows.efcore.conformance.MySql.Behavior/pengdows.efcore.conformance.MySql.Behavior.csproj /path/to/report2 --cleanup-database
dotnet run --project src/pengdows.efcore.conformance.Runner -- --compare /path/to/report/conformance-results.json \
  /path/to/report2/conformance-results.json /path/to/compare.json
```

Set `EFCORE_CONFORMANCE_MYSQL_HOST`, `_PORT`, `_DATABASE`, `_USER` and `_PASSWORD` first. Use a disposable database: the runner's
cleanup drops it.

## Current cases

52 cases in 7 files. Query and function cases use an in-memory oracle where EF can evaluate the call in memory;
expected values are typed only where it cannot (`EF.Functions.Like`, string overloads, server-version rules).

### MySqlBehaviourTests (8)

- `Guid_keys_written_in_sequence_sort_as_text_in_the_order_they_were_written`
- `A_constant_with_crlf_and_lf_matches_the_stored_text`
- `Decimal_with_precision_18_4_round_trips_exactly`
- `A_datetime_keeps_its_value_to_the_microsecond`
- `A_string_of_100_000_characters_round_trips`
- `A_bool_filter_selects_only_the_true_rows`
- `Null_and_the_empty_string_stay_distinct`
- `String_equality_ignores_case_under_the_default_collation`

### MySqlCorrelatedQueryBehaviourTests (2)

- `A_correlated_take_inside_select_many_needs_lateral_support_and_fails_without_it`
- `A_correlated_take_inside_select_many_agrees_with_in_memory_evaluation`

### MySqlFunctionBehaviourTests (13)

- `Bool_predicates_agree_with_in_memory_evaluation`
- `Nullable_bool_predicates_agree_with_in_memory_evaluation`
- `DateTimeOffset_hour_and_millisecond_components_agree_with_in_memory_evaluation`
- `DateOnly_parts_agree_with_in_memory_evaluation`
- `Padding_agrees_with_in_memory_evaluation`
- `String_concat_and_remove_agree_with_in_memory_evaluation`
- `Guid_equality_matches_the_stored_guid`
- `Like_with_wildcards_and_an_escape_character_matches_the_documented_meaning`
- `Math_log_with_a_base_agrees_with_in_memory_evaluation`
- `A_batch_mixing_explicit_and_generated_keys_saves_every_row`
- `An_update_that_matches_no_row_reports_zero_and_changes_nothing`
- `Group_by_a_date_part_then_filter_on_the_key_agrees_with_in_memory_evaluation`
- `Where_on_a_removed_prefix_counts_the_matching_rows`

### MySqlModelBehaviourTests (7)

- `A_converted_enum_round_trips_and_filters_by_its_value`
- `A_null_converted_enum_is_stored_as_null`
- `An_unset_property_with_a_database_default_takes_the_default`
- `Nested_skip_and_take_agree_with_in_memory_evaluation`
- `DateOnly_to_date_time_with_a_time_agrees_with_in_memory_evaluation`
- `DateTimeOffset_DateTime_component_agrees_with_in_memory_evaluation`
- `String_concat_over_an_array_and_string_join_agree_with_in_memory_evaluation`

### MySqlNavigationBehaviourTests (3)

- `Include_loads_the_same_children_as_the_saved_graph`
- `Explicit_collection_loading_fills_the_children_of_one_owner`
- `A_projected_child_count_agrees_with_the_in_memory_graph`

### MySqlQueryBehaviourTests (17)

- `Contains_treats_percent_and_underscore_as_literal_characters`
- `A_parameter_with_backslashes_and_quotes_is_stored_and_matched_exactly`
- `String_functions_agree_with_in_memory_evaluation`
- `Null_aware_comparisons_agree_with_in_memory_evaluation`
- `Coalesce_on_a_nullable_column_agrees_with_in_memory_evaluation`
- `Math_abs_on_decimal_agrees_with_in_memory_evaluation`
- `Math_ceiling_on_decimal_agrees_with_in_memory_evaluation`
- `Math_floor_on_decimal_agrees_with_in_memory_evaluation`
- `Math_round_on_decimal_uses_to_even_midpoints_as_in_memory`
- `Math_truncate_on_decimal_agrees_with_in_memory_evaluation`
- `Date_parts_agree_with_in_memory_evaluation`
- `Group_by_with_having_agrees_with_in_memory_evaluation`
- `Aggregates_over_decimal_agree_with_in_memory_evaluation`
- `Skip_and_take_over_an_ordered_query_agree_with_in_memory_evaluation`
- `Contains_over_a_list_agrees_with_in_memory_evaluation`
- `Bulk_update_changes_only_the_matching_rows`
- `Bulk_delete_removes_only_the_matching_rows_and_reports_the_count`

### MySqlTypesAndConcurrencyBehaviourTests (2)

- `Every_common_clr_type_round_trips_exactly`
- `A_stale_write_to_a_concurrency_token_throws_and_changes_nothing`

### Results (same cases, four runs)

| Server | pengdows ADO.NET MySQL | Pomelo EF Core 10 port (pomelo-kit 1217f926) |
|---|---|---|
| MySQL 8.4.13 | 50 of 52; fails `Math.Round` midpoints, `string.Remove` in a filter | 49 of 52; fails `Math.Round` midpoints, `Math.Ceiling`, `Math.Floor` |
| MySQL 5.7.44 | 47 of 52; fails `Math.Log` with a base (`CAST … AS DOUBLE`), correlated Take (raw syntax error, not `InvalidOperationException`), `Math.Round`, GroupBy on a date part (`HAVING` alias unknown to 5.7), `string.Remove` in a filter | 47 of 52; fails `Math.Log`, correlated Take, `Math.Round`, `Math.Ceiling`, `Math.Floor` |

Findings, for both providers unless noted:
- `Math.Round(-2.5m)`: in memory `-2` (to-even, C# default); on the server `-3` (`ROUND`, half away from zero). The test is kept failing.
- `Math.Ceiling` and `Math.Floor` on the Pomelo port return an integer where decimal is expected (`InvalidCastException`); pengdows is correct.
- `CAST(... AS DOUBLE)` is rejected by MySQL 5.7 (added in 8.0.17); `Math.Log` with a base fails there on both.
- The correlated Take emits `LATERAL` without a server-version gate. Below 8.0.14 the server rejects it, and EF should instead raise `InvalidOperationException` during translation. pengdows (on 5.7) surfaces the driver error instead. This is a provider bug to fix test-first in the pengdows core repo.
- pengdows only: `string.Remove` in a filter is not translated (Pomelo translates it).
- pengdows only, 5.7: a `GROUP BY` on a date part followed by a key filter generates `HAVING` referencing a derived-table alias that 5.7 does not resolve.
- The `HavingBehavior` upstream tests send raw SQL to the server to pin a MySQL bug. They are server-internal and are not written as cases.
- A string-valued `HasDefaultValue` is rejected on MySQL 5.7 (the DDL puts the default in parentheses). The model uses an integer default so the suite can run on 5.7. This is a 5.7 support issue for both providers.

## Control

Run against Microsoft's SQLite adapter (`profiles/microsoft-sqlite.json`), the suite fails the two tests that expect MySQL
behaviour SQLite does not have (sequential Guid keys, case-insensitive equality) and passes the other six. That confirms those two
tests are sensitive to the difference they are named for.

## Not yet covered

`manifests/pomelo-own-test-map.tsv` classifies every Pomelo-owned test (709). Its `blackbox` rows carry `covered:`, `partial:`
or `deferred:` in the note column. Current state: 68 covered, 4 partial, 9 deferred.

Deferred: the nullable and batch variants of the all-types round trip, and the type-mapper translation tests (need a wider
model); generated rowversion and time columns; `DateTimeOffset.LocalDateTime` (needs the server time zone tables); temporary
store-generated values made permanent. Partial: the MySQL 5.7 constant-string bug itself, RowNumber (window functions are
version-gated below 8.0), and the concatenated form of the date-part HAVING query.

Provider-API behaviour (MySQL-specific DbFunctions such as DateDiff, Hex and Unhex, ConvertTimeZone; upsert, locking,
charset/collation, full-text, SRID, JSON, the string-comparison option) needs an adapter hook for provider-only calls and is not
in this suite.
