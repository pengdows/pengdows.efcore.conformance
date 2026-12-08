# EF Core 10 feature catalog and conformance coverage

Purpose: list every user-facing EF Core feature, the source area that implements it, whether a relational adapter can exercise it,
and what the conformance suite currently covers. The goal is feature coverage, not conversion of upstream tests. Upstream tests
(Microsoft, Npgsql, Pomelo, skuirrels) are references for expected behavior only.

Scope: all EF Core 10 features. Applicability says which harness can test a feature:

- **R**: relational, testable by any adapter through the EF10.Relational suite.
- **P**: provider-specific. Testable only by the adapters whose provider has the feature (SQL Server, PostgreSQL, MySQL, SQLite, DuckDB).
- **N**: non-relational (Cosmos, InMemory). Not testable by SQL adapters. Listed for completeness.
- **T**: tooling and design-time (migrations code generation, scaffolding, dotnet-ef). Testable only through the design-time APIs.

Source areas refer to folders under `~/prj/pengdows/efcore/src` (the pengdows fork of dotnet/efcore; upstream commit `c0f183ba1b`).

Coverage status:

- **Covered**: at least one conformance test class targets the feature directly, and the gate lists it as complete.
- **Partial**: tests exist, but the gate marks the domain partial, or known cases are missing.
- **Missing**: no conformance test references the feature (checked by keyword search of `tests/pengdows.efcore.conformance.EF10.Relational`).

Status below comes from test class names and keyword searches, not from reading every test. Each row should be verified before it is
marked complete.

## 1. Model configuration

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-MODEL-01 | Attribute configuration (`[Table]`, `[Column]`, `[Key]`, `[Index]`, `[Precision]`, `[Comment]`, `[DeleteBehavior]`) | `EFCore/Metadata`, `EFCore.Relational/Metadata` | R | Covered | `ModelAttributeTests`, `IndexAttributeTests`, `PrecisionAttributeTests`, `CommentAttributeTests`, `DeleteBehaviorAttributeTests` |
| F-MODEL-02 | Fluent configuration (`ModelBuilder`, `Entity<T>()`, `Property()`) | `EFCore/Metadata/Builders` | R | Covered | `ModelBuilderOverloadTests`, `FluentColumnConfigurationTests` |
| F-MODEL-03 | `IEntityTypeConfiguration<T>` and `ApplyConfigurations` | `EFCore/IEntityTypeConfiguration.cs` | R | Partial | `EntityTypeConfigurationAttributeTests` covers the attribute. `ApplyConfigurations` has no hit |
| F-MODEL-04 | `ModelConfigurationBuilder` (convention-level configuration) | `EFCore/ModelConfigurationBuilder.cs` | R | Covered | `ModelConfigurationBuilderTests`: a `ConfigureConventions` rule on a dedicated CLR type round-trips, and the stored value is the converted string |
| F-MODEL-05 | Property access modes and backing fields | `EFCore/PropertyAccessMode.cs` | R | Covered | `PropertyAccessModeTests`, `BackingFieldAttributeTests` |
| F-MODEL-06 | Shadow properties | `EFCore/Metadata` | R | Covered | `ShadowPropertyTests` |
| F-MODEL-07 | Keyless entity types | `EFCore.Relational/Metadata` | R | Partial | Keyless references exist; not a dedicated suite |
| F-MODEL-08 | Views (`ToView`) | `EFCore.Relational/Metadata` | R | Covered | `ViewMappingTests`: keyless entity mapped with `ToView` returns only rows the view selects (sync and async) |
| F-MODEL-09 | Table-valued functions as queries (`ToQuery`) | `EFCore.Relational/Metadata` | R | Partial | `SqlQueryMappingTests`: keyless entity mapped with `ToSqlQuery` composes with LINQ. Table-valued functions are not tested: SQLite has none, so they need a capability |
| F-MODEL-10 | Table splitting | `EFCore.Relational/Metadata` | R | Partial | `TableEntitySplittingTests` (MODEL-02 partial) |
| F-MODEL-11 | Entity splitting | `EFCore.Relational/Metadata` | R | Partial | `TableEntitySplittingTests` |
| F-MODEL-12 | Global query filters | `EFCore/Query`, `ModelBuilder.HasQueryFilter` | R | Partial | `QueryFilterTests`, `IgnoreQueryFilters` used. No `HasQueryFilter` hit |
| F-MODEL-13 | Model-level comments | `EFCore.Relational/Metadata` | R | Covered | `CommentAttributeTests` |
| F-MODEL-14 | Collations | `EFCore.Relational/Metadata` | R | Covered | `CollationTests`, `DatabaseCollationMigrationTests` |
| F-MODEL-15 | Check constraints | `EFCore.Relational/Metadata` | R | Partial | Check constraints appear in `BlackboxModelPropertyTests` and `Ef10ProbeMigration` only. No dedicated suite |
| F-MODEL-16 | Filtered (partial) indexes | `EFCore.Relational/Metadata` | P | Covered | `FilteredIndexTests` |
| F-MODEL-17 | Index direction and sort order | `EFCore.Relational/Metadata` | R | Covered | `IndexDirectionTests` |
| F-MODEL-18 | Computed columns (`HasComputedColumnSql`) | `EFCore.Relational/Metadata` | R | Covered | `ComputedColumnTests`: database computes the value on insert and update, read back (sync and async) |
| F-MODEL-19 | Default values (`HasDefaultValue`, `HasDefaultValueSql`) | `EFCore.Relational/Metadata` | R | Covered | `GeneratedValuesTests`, `SetDefaultMigrationTests`, `OwnedAttributeTests` (`HasDefaultValue`) |
| F-MODEL-20 | Model validation errors and warnings | `EFCore/Infrastructure`, `EFCore.Relational/Infrastructure` | R | Covered | `WarningBehaviorTests`, `ProviderConfigurationTests` |

## 2. Relationships and inheritance

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-REL-01 | One-to-one, one-to-many, many-to-many | `EFCore/Metadata/Conventions` | R | Partial | `RelationshipTests` (MODEL-02 partial) |
| F-REL-02 | Skip navigations and join entities | `EFCore/Metadata` | R | Covered | `SkipNavigationTests`: many-to-many loads both sides, filters through the join, and removing a link deletes only that join row |
| F-REL-03 | Owned entity types | `EFCore/Metadata` | R | Covered | `OwnedAttributeTests` |
| F-REL-04 | Complex types | `EFCore/Metadata` | R | Covered | `ComplexTypeTests` |
| F-REL-05 | Delete behaviors (cascade, set null, restrict, no action, set default) | `EFCore.Relational/Metadata` | R | Covered | `DeleteBehaviorClientTests`, `DeleteBehaviorValueTests`, `SetDefaultMigrationTests` |
| F-REL-06 | Table-per-hierarchy (TPH) | `EFCore/Metadata` | R | Partial | `InheritanceTests` (TPH). Discriminator covered as `HasDiscriminator` |
| F-REL-07 | Table-per-type (TPT) | `EFCore/Metadata` | R | Partial | `InheritanceTests` |
| F-REL-08 | Table-per-concrete-type (TPC) | `EFCore/Metadata` | R | Partial | `InheritanceTests` |
| F-REL-09 | Keyless / view-backed relationships | `EFCore.Relational/Metadata` | R | Missing | Not tested |
| F-REL-10 | Composite foreign and primary keys | `EFCore/Metadata` | R | Covered | `CompositeKeyTests`: composite keys support `FindAsync`, navigation through a composite foreign key, and rejection of a pair with no matching principal |
| F-REL-11 | Alternate keys | `EFCore/Metadata` | R | Covered | `AlternateKeyTests`: duplicate alternate key rejected (sync and async), foreign key to an alternate key, unknown principal code rejected |

## 3. Querying

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-QRY-01 | LINQ translation: filters, projections, ordering, paging | `EFCore.Relational/Query` | R | Covered | `QueryTests` (QUERY-01 partial, 121 tests) |
| F-QRY-02 | Joins and grouping | `EFCore.Relational/Query` | R | Partial | `QueryTests`; `GroupBy` used in 2 files |
| F-QRY-03 | Set operators (union, except, intersect, concat) | `EFCore.Relational/Query` | R | Covered | `QuerySetOperatorTests` |
| F-QRY-04 | Terminal operators (`First`, `Single`, `Any`, `Count`, `Max`) | `EFCore.Relational/Query` | R | Covered | `QueryTerminalOperatorTests` |
| F-QRY-05 | Eager loading (`Include`, `ThenInclude`) | `EFCore/Query` | R | Covered | `AutoIncludeTests`, `RelationshipTests`, `ChangeTrackerGraphTests`, `TableEntitySplittingTests` (`Include`) |
| F-QRY-06 | Split queries (`AsSplitQuery`) | `EFCore/Query` | R | Covered | `SplitQueryTests`: `AsSplitQuery` and `AsSingleQuery` return the same graph; every collection loads (sync and async) |
| F-QRY-07 | Auto-include | `EFCore/Query` | R | Covered | `AutoIncludeTests` |
| F-QRY-08 | Lazy loading via proxies | `EFCore.Proxies` | R | Partial | One reference only. Proxies are a separate package (see F-PROXY-01) |
| F-QRY-09 | Compiled queries (`EF.CompileQuery`, async) | `EFCore/EF.CompileQuery.cs` | R | Covered | `CompiledQueryTests`, `CompiledQueryOverloadTests` |
| F-QRY-10 | Raw SQL queries (`FromSql`, `FromSqlRaw`, `SqlQuery`) | `EFCore.Relational/Query` | R | Covered | `RawSqlTests` (FromSql used once; `ExecuteSql` in 15 files) |
| F-QRY-11 | Scalar and database functions (`DbFunction`, `EF.Functions`) | `EFCore/Query`, `EFCore.Relational/Query` | R | Covered | `DbFunctionTests`, `DatabaseFunctionTests` |
| F-QRY-12 | Query tags (`TagWith`) | `EFCore/Query` | R | Covered | `QueryTagTests`: tagged query returns the same rows, and the tag reaches the command text (interceptor) |
| F-QRY-13 | Ordering by parameter and null ordering semantics | `EFCore.Relational/Query` | R | Partial | Not a dedicated suite |
| F-QRY-14 | Tracking and no-tracking queries | `EFCore/ChangeTracking` | R | Covered | `ChangeTrackingStrategyTests`, `StateManagementTests` |
| F-QRY-15 | Parameterized collection modes (`EF.MultipleParameters`, constant, parameter) | `EFCore.Relational/Query` | R | Covered | `ParameterizedCollectionModeTests` |
| F-QRY-16 | Primitive collections (`List<T>` columns) | `EFCore.Relational/Query` | P | Covered | `PrimitiveCollectionTests` |
| F-QRY-17 | `ElementAt`, `Index`, `Range` | `EFCore.Relational/Query` | R | Partial | Recorded as untranslatable on all providers (`Queryable.Index`, `Take(Range)`) |
| F-QRY-18 | Row-value comparison and `EF.Constant` | `EFCore.Relational/Query` | R | Partial | Not a dedicated suite |

## 4. Persistence and change tracking

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-PER-01 | Insert, update, delete via `SaveChanges` | `EFCore/Update`, `EFCore.Relational/Update` | R | Covered | `PersistenceTests`, `StateManagementTests` |
| F-PER-02 | Command batching and `MaxBatchSize` | `EFCore.Relational/Update` | R | Covered | `BatchSizeTests` |
| F-PER-03 | `ExecuteUpdate` and `ExecuteDelete` | `EFCore/Query`, `EFCore.Relational/Update` | R | Covered | `BulkOperationTests` (`ExecuteUpdate` in 4 files, `ExecuteDelete` in 1) |
| F-PER-04 | Bulk insert and bulk update | Provider bulk loaders | P | Covered | `BulkOperationTests` (SQL Server and PostgreSQL provider surfaces) |
| F-PER-05 | Concurrency tokens (`IsConcurrencyToken`, `DbUpdateConcurrencyException`) | `EFCore.Relational/Update` | R | Covered | `ConcurrencyTests` |
| F-PER-06 | Row versions (`IsRowVersion`, `rowversion`) | `EFCore/ValueGeneration`, `EFCore.Relational/ValueGeneration` | P | Missing | No hit for `IsRowVersion`. SQL Server row versions covered only in adonet |
| F-PER-07 | Generated values (identity, sequences, HiLo, Guid, computed) | `EFCore/ValueGeneration` | R | Partial | `GeneratedValuesTests`, `SequenceMigrationTests`. No `HiLo` hit |
| F-PER-08 | Value converters and value comparers | `EFCore/Storage`, `EFCore.Relational/Storage` | R | Partial | `HasConversion`/`ValueConverter` appear in `TypeFidelityTests`, `ModelBuilderOverloadTests`, `PostgreSqlArrayTests`. No dedicated converter or comparer suite |
| F-PER-09 | Change tracker API (`Entry`, `Local`, `Attach`, `Reload`, `Find`) | `EFCore/ChangeTracking` | R | Covered | `Entry`, `Find`, `Attach`, `Reload` across `StateManagementTests`, `PersistenceTests`, `ShadowPropertyTests`; `Local` only in `DbSetApiTests` |
| F-PER-10 | Change tracker events and interceptors | `EFCore/Diagnostics`, `EFCore.Relational/Diagnostics` | R | Covered | `SaveChangesEventTests`, `InterceptionTests` |
| F-PER-11 | Change tracking strategies (snapshot, changed-only, notification) | `EFCore/ChangeTracking` | R | Covered | `ChangeTrackingStrategyMatrixTests` |
| F-PER-12 | Detached-entity and graph update | `EFCore/ChangeTracking` | R | Partial | `ChangeTrackerGraphTests` |
| F-PER-13 | Seeding (`HasData`) | `EFCore/Metadata` | R | Covered | `DatabaseSeedingTests` |
| F-PER-14 | Temporary values and fixup | `EFCore/ChangeTracking` | R | Covered | `TemporaryValueTests`: `IsTemporary` before and after save; dependent rows reference the stored key |
| F-PER-15 | Upsert and merge | Not an EF Core public API | — | Not applicable | Excluded from scope |

## 5. Transactions, connections and execution

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-TX-01 | Explicit transactions (`BeginTransaction`, commit, rollback) | `EFCore/Storage`, `EFCore.Relational/Storage` | R | Covered | `TransactionTests` |
| F-TX-02 | Savepoints | `EFCore.Relational/Storage` | R | Covered | `SavepointTests` |
| F-TX-03 | Ambient transactions (`TransactionScope`) | `EFCore.Relational/Storage` | R | Covered | `AmbientTransactionTests` |
| F-TX-04 | External ADO.NET transaction enlistment (`UseTransaction`) | `EFCore.Relational/Storage` | R | Covered | `TransactionTests` (UseTransaction cases) |
| F-TX-05 | Auto transactions (`AutoTransactionBehavior`) | `EFCore/Infrastructure` | R | Covered | `DatabaseFacadeTests` |
| F-TX-06 | Execution strategies and retry (`CreateExecutionStrategy`, `EnableRetryOnFailure`) | `EFCore/Storage/ExecutionStrategy` | R | Partial | `ExecutionStrategyTests`: `ExecuteInTransaction` commit and rollback, `Execute`. Retry on transient failure is not tested: it needs a transient-failure capability |
| F-TX-07 | External connections (`SetDbConnection`, `Database.GetDbConnection`) | `EFCore/Storage` | R | Covered | `DatabaseFacadeTests` |
| F-TX-08 | Connection and command interceptors | `EFCore.Relational/Diagnostics` | R | Covered | `InterceptionTests` |
| F-TX-09 | Concurrency detector and async cancellation | `EFCore/Infrastructure` | R | Covered | `AsyncCancellationTests` |

## 6. Schema, migrations and design time

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-MIG-01 | Migration creation and application (`Migrate`, `EnsureCreated`) | `EFCore.Relational/Migrations` | R | Covered | `MigrationsTests`, `DatabaseLifecycleTests` |
| F-MIG-02 | Migration history and rollback | `EFCore.Relational/Migrations` | R | Covered | `MigrationFailureBoundaryTests` |
| F-MIG-03 | Idempotent migration scripts | `EFCore.Relational/Migrations` | R | Covered | `MigrationsTests` (idempotent script refusal on all providers) |
| F-MIG-04 | Migration SQL generation for alter, rename, drop | `EFCore.Relational/Migrations` | R | Partial | `MigrationsTests`, `SequenceMigrationTests` |
| F-MIG-05 | Sequences | `EFCore.Relational/Metadata` | R | Covered | `SequenceMigrationTests` |
| F-MIG-06 | Design-time migration code generation | `EFCore.Design`, `EFCore.Relational/Design` | T | Covered | `DesignTimeMigrationCodeGenerationTests` |
| F-MIG-07 | Reverse engineering and scaffolding (`Scaffold-DbContext`) | `EFCore.Relational/Scaffolding`, `EFCore.Design` | T | Partial | `Scaffold` in 1 file; reverse-engineering service adapters are not wired for the other providers |
| F-MIG-08 | Compiled models | `EFCore/Infrastructure` | R | Covered | `CompiledModelTests` |
| F-MIG-09 | Database creation and deletion, existence checks | `EFCore.Relational/Storage` | R | Partial | `DatabaseLifecycleTests` cover create and delete. `DatabaseCreatorTests` exists only in the adonet repo |

## 7. Types

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-TYPE-01 | Built-in CLR type mapping (numerics, strings, dates, Guid, binary) | `EFCore.Relational/Storage` | R | Partial | `TypeFidelityTests` (TYPE-01 partial) |
| F-TYPE-02 | Decimal precision and scale boundaries | `EFCore.Relational/Storage` | R | Partial | `PrecisionAttributeTests`, `TypeFidelityTests` |
| F-TYPE-03 | Enums (stored as string or number) | `EFCore/Storage` | R | Partial | `Enum` appears in 21 files incidentally. No dedicated enum suite |
| F-TYPE-04 | `DateOnly`, `TimeOnly`, `DateTimeOffset` | `EFCore.Relational/Storage` | R | Covered | `TemporalTypeTests`: `DateOnly`, `TimeOnly` and `DateTimeOffset` round-trip, including the offset and a `DateOnly` predicate |
| F-TYPE-05 | JSON columns and JSON mapping | `EFCore.Relational/Query`, `EFCore/Storage/Json` | P | Covered | `JsonMappingTests` |
| F-TYPE-06 | Spatial types (NetTopologySuite) | `EFCore.SqlServer.NTS`, `EFCore.Sqlite.NTS` | P | Missing | No hit for `NetTopology` or spatial types. Covered only in adonet spatial tests |
| F-TYPE-07 | Hierarchy ID | `EFCore.SqlServer.HierarchyId` | P | Missing | No hit |
| F-TYPE-08 | Full-text search | `EFCore.SqlServer` (`FullTextChangeTracking`), `EFCore.Relational` | P | Missing | No hit |
| F-TYPE-09 | Vector and array types | `EFCore.Relational/Storage` | P | Partial | `PostgreSqlArrayTests`, `Vector` in 1 file |
| F-TYPE-10 | Temporal (system-versioned) tables | `EFCore.SqlServer/Metadata` | P | Partial | `Temporal` in 3 files; no dedicated suite |
| F-TYPE-11 | Interval and infinity values | Npgsql-specific surface | P | Covered | `PostgreSqlIntervalTests`, `PostgreSqlInfinityTests` |
| F-TYPE-12 | Stored procedure mapping (insert, update, delete) | `EFCore.Relational/Metadata`, `EFCore.SqlServer` | P | Missing | No hit for `StoredProcedure` |

## 8. Observability and infrastructure

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-OBS-01 | Logging categories and event ids | `EFCore/Diagnostics` | R | Covered | `WarningBehaviorTests` |
| F-OBS-02 | Diagnostic event data | `EFCore/Diagnostics` | R | Partial | `InterceptionTests` |
| F-OBS-03 | DbContext factory and pooling | `EFCore/Infrastructure` | R | Covered | `DbContextFactoryTests` |
| F-OBS-04 | Dependency injection registration | `EFCore/Infrastructure` | R | Covered | `ContextLifecycleTests` |
| F-OBS-05 | Model caching and runtime initialization | `EFCore/Infrastructure` | R | Partial | `CompiledModelTests` |

## 9. Proxies, non-relational and out-of-scope providers

| ID | Feature | Source area | Applies | Status | Conformance evidence / gap |
|---|---|---|---|---|---|
| F-PROXY-01 | Lazy-loading proxies | `EFCore.Proxies` | R | Partial | See F-QRY-08 |
| F-NR-01 | Cosmos DB provider | `EFCore.Cosmos` | N | Not applicable | Cannot run against SQL adapters |
| F-NR-02 | InMemory provider | `EFCore.InMemory` | N | Not applicable | Not a relational provider |
| F-NR-03 | Tooling (`dotnet-ef`, `EFCore.Tools`) | `EFCore.Tools`, `dotnet-ef` | T | Not applicable | Command-line tools, not library behavior |

## Summary (verify before relying on)

Rows: 103 features (F-MODEL 20, F-REL 11, F-QRY 18, F-PER 15, F-TX 9, F-MIG 9, F-TYPE 12, F-OBS 5, F-PROXY 1, F-NR 3).

- Applicable to the relational harness (R, P or T): 100 features (R 85, P 12, T 3).
- Covered: 62 (52 after step 1 verification, plus 10 from the new tests below).
- Partial: 31 (includes F-TX-06, which has tests but not retry coverage, and F-MODEL-09, which has no table-valued function test).
- Missing: 6.
- Not applicable: 4 (F-PER-15 is not an EF API; F-NR-01 to 03 are Cosmos, InMemory and tooling).

Largest missing groups:

1. Execution strategies and retry (F-TX-06). Relevant to every provider with retry-on-failure.
2. Spatial, HierarchyId and full-text (F-TYPE-06 to 08). Provider-specific, need adapter capability declarations.
3. Views, table-valued function queries, computed columns and query tags (F-MODEL-08, 09, 18; F-QRY-12). Core relational features with no coverage.
4. Stored procedure mapping (F-TYPE-12).
5. Row versions and HiLo generation (F-PER-06, F-PER-07).

## Next steps

1. Verify each row against the test source. The status column is from name and keyword matching.
2. Replace the approximate counts with a per-feature test list, generated from `[BehavioralCoverage]` tags.
3. Write tests for the Missing rows first, in the order above.
4. Mark each feature complete only when every applicable adapter passes it or declares it unsupported with a reason.

## Verification log

- Step 1 (2026-11-26): every Covered row was checked against the test classes it cites. Each cited class exists in
  `tests/pengdows.efcore.conformance.EF10.Relational`, except `DatabaseCreatorTests`, which exists only in the adonet repo.
  Four rows were downgraded or corrected: F-MODEL-15 (check constraints) and F-PER-08 (value converters) to Partial, F-TYPE-03
  (enums) and F-MIG-09 (database creation) to Partial. Several rows had no cited class and now name the files that exercise them.
- Limit: this checked which test classes cover each feature, not each test's assertions. A row is Covered when a dedicated class
  exists and the feature keyword appears in it. A per-test read is still needed before a row can be marked complete.
- Step 2 (2026-11-26): six Missing features gained tests (`AlternateKeyTests`, `ComputedColumnTests`, `QueryTagTests`,
  `ViewMappingTests`, `TemporaryValueTests`, `ExecutionStrategyTests`). Their shared tables live in `FeatureSchema.cs` and are
  part of the shared `ConformanceDbContext` model. Per-class contexts would not get their tables: EnsureCreated creates nothing
  once the shared database has any table. Results: Microsoft SQLite 613 pass, 5 fail, 2 untranslatable (the baseline failures;
  the 15 new cases pass). pengdows SQLite candidate: all 15 new cases pass; 618 pass overall, 2 fail.
- Not yet done: these new contract IDs are not in `manifests/efcore-10.json`. Several members they call (`TagWith`,
  `HasAlternateKey`, `ToView`, `CreateExecutionStrategy`, `HasComputedColumnSql`) are dispositioned as not applicable in the
  2026-11-18 gate, so the gate does not yet count these tests. The disposition rules need revisiting.
- Step 3 (2026-11-26): F-MODEL-04 (`ModelConfigurationBuilder`) is Covered; F-MODEL-09 (`ToQuery`) is Partial, covered
  through `ToSqlQuery`. Results: Microsoft SQLite 617 pass, 7 fail (baseline); pengdows SQLite 622 pass, 2 fail. Both new
  classes pass on both providers. The first raw-SQL scalar attempt failed because EF composes scalar `SqlQuery` results and
  expects the column alias `Value`.
- Remaining Missing: F-REL-09 (keyless and view-backed relationships), F-PER-06 (row versions, provider), F-TYPE-06 (spatial),
  F-TYPE-07 (HierarchyId), F-TYPE-08 (full-text), F-TYPE-12 (stored procedures).
- Step 4 (2026-11-26): F-REL-02 (skip navigations), F-QRY-06 (split queries) and F-TYPE-04 (date and time types) are
  Covered, with `SkipNavigationTests`, `SplitQueryTests` and `TemporalTypeTests`. Results: Microsoft SQLite 623 pass, 7 fail
  (the 5 baseline failures and 2 untranslatable cases); pengdows SQLite 628 pass, 0 failing, 2 untranslatable. All six new cases
  pass on both providers.
- Step 5 (2026-11-26): F-REL-10 (composite keys and foreign keys) is Covered via `CompositeKeyTests`. Results: Microsoft SQLite
  625 pass, 7 fail (baseline); pengdows SQLite 630 pass, 0 failing, 2 untranslatable. Both new cases pass on both providers.

