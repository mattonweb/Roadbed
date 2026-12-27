# Changelog

## Unreleased

Nothing yet.

## 1.2.3 (2026-12-26)

### Fixed

- Roadbed.Logging 1.2.2 referenced System.Diagnostics.DiagnosticSource 11.0.0.0 through OpenTelemetry 1.22.0, which
  net10.0 applications cannot load. OpenTelemetry and OpenTelemetry.Extensions.Hosting are back at 1.20.1, the highest
  stable release that brings no .NET 11 assembly onto net10.0.

### Added

- A unit test that fails when any Roadbed library references a `System.*` or `Microsoft.*` assembly above major
  version 10, and when the set of built libraries differs from the listed 20.

Consumers that vendor the Roadbed DLLs declare Roadbed's runtime dependencies themselves and must reference at least:
Dapper 2.1.100, OpenTelemetry and OpenTelemetry.Extensions.Hosting 1.20.1, Microsoft.Extensions.* 10.0.16,
Microsoft.Data.Sqlite 10.0.16, System.Security.Cryptography.Xml 10.0.16 and Npgsql 10.0.4, for the libraries they use.
Quartz, MySqlConnector and CsvHelper stay at 3.22.6, 2.6.2 and 33.1.0. On net10.0, do not take OpenTelemetry 1.21.0 or
later: it brings the .NET 11 DiagnosticSource package with it.

## 1.2.2 (2026-12-19)

Do not consume; see 1.2.3.

### Changed

- Dapper 2.1.89 to 2.1.100 (Roadbed.Data.Dapper, Roadbed.Data.MySql, Roadbed.Data.Postgresql, Roadbed.Data.Sqlite).
- OpenTelemetry and OpenTelemetry.Extensions.Hosting 1.20.0 to 1.22.0 (Roadbed.Logging).
- Microsoft.Extensions.* (Configuration, DependencyInjection, Logging, Logging.Abstractions, Hosting.Abstractions, Http),
  Microsoft.Data.Sqlite and System.Security.Cryptography.Xml 10.0.13 to 10.0.16.
- Npgsql 10.0.3 to 10.0.4 (Roadbed.Data.Postgresql).
- Microsoft.VisualStudio.Threading.Analyzers 18.12.1 to 18.13.4 (Roadbed.Net, build-time only).
- Test projects only: MSTest 4.5.1 to 4.5.3, Microsoft.Extensions.Logging.Configuration and .Console 10.0.13 to
  10.0.16, Microsoft.Extensions.Diagnostics.Testing and Microsoft.Extensions.TimeProvider.Testing 10.11.0 to 10.11.1.

No library's contract or behavior changes. Consumers that vendor the Roadbed DLLs declare Roadbed's runtime
dependencies themselves and must now reference at least: Dapper 2.1.100, OpenTelemetry and
OpenTelemetry.Extensions.Hosting 1.22.0, Microsoft.Extensions.* 10.0.16, Microsoft.Data.Sqlite 10.0.16,
System.Security.Cryptography.Xml 10.0.16 and Npgsql 10.0.4, for the libraries they use. Quartz, MySqlConnector and
CsvHelper stay at 3.22.6, 2.6.2 and 33.1.0.

## 1.2.1 (2026-12-14)

### Fixed

- Roadbed.Logging now stores the exception's full text (`ToString()`: type, message, inner
  exceptions and stack) in the `exception` column instead of the message alone, capped at 16,000
  characters with a truncation marker so it fits the `TEXT` column. No schema change.

## 1.2.0 (2026-11-10)

### Added

- Add Roadbed.Security.Pin, a new library that lets two applications
  sharing one configuration prove it to each other with a short numeric
  PIN, without a token service. `PinService.Generate()` returns the PIN
  for the current UTC window and `PinService.Validate(int)` /
  `Validate(string)` check one; the calculation is TOTP (RFC 6238) with
  HMAC-SHA256 and the RFC 4226 truncation. `SecurityPinOptions` holds
  the shared values: `SecretKeyWithPatternSupport` (the secret, which may
  carry `{YO}` `{MO}` `{DO}` `{HO}` placeholders filled from the UTC
  start of the window plus `OffsetYear` / `OffsetMonth` / `OffsetDay` /
  `OffsetHour`), `WindowInSeconds` (600), `PinLength` (6, from 4 to 9)
  and `AcceptAdjacentWindows` (true: the previous and next window are
  accepted too). Every default is public, so a host overrides them.
  `InstallSecurityPin` registers `PinService` as a singleton from the
  host's registered `SecurityPinOptions`, or the defaults when there are
  none, and `TimeProvider.System` when no clock is registered. No
  existing library changes.

## 1.1.0 (2026-11-07)

The first numbered release: every library before it reported `1.0.0` plus a commit suffix. From here the set's
version lives in `src/Directory.Build.props` and moves in the pull request that changes a library.

### Fixed

- `LoggingActivityRepository.FindStaleAsync` no longer throws
  `System.Data.DataException: ... Object must implement IConvertible`
  when a MySQL-hosted Roadbed.Logging sweep runs the startup stale-reap.
  The bug surfaced after the UUIDv7 column widen: with
  `GuidFormat=Char36` on the connection string MySqlConnector
  materializes the CHAR(36) `id` column as `System.Guid`, and Dapper
  could not downcast a Guid back into the `QueryAsync<string>` the
  read declared. The read now uses a private typed POCO with an
  `object?` `Id` property and projects each row to a canonical
  lowercase 8-4-4-4-12 string via a runtime-type switch, so it works
  uniformly against MySQL (Guid materialization) and SQLite (string
  materialization). The public `IReadOnlyList<string>` contract is
  preserved and the format `FindStale -> Reap` round-trips through
  `id IN @ActivityIds` byte-for-byte.

### Added

- Add job checkpoints to Roadbed.Logging: durable "where did I leave
  off" state for scheduled jobs that survives a restart, even on Quartz's
  in-memory store. A job opts in by implementing the new
  `ILoggingCheckpointedJob` (identity only: `Name`, already provided by
  `BaseSchedulingJob<T>`, plus `JobGroup => this.Schedule.GroupName`) and
  calls `ReadCheckpointAsync`, `MarkCheckpointRunStartedAsync` and
  `TryAdvanceCheckpointAsync` (extension methods in
  `LoggingCheckpointedJobExtensions`) from `ExecuteAsync`. Jobs that do not
  implement the interface are unaffected. New public types:
  `ILoggingCheckpointedJob`, `LoggingCheckpointedJobExtensions`,
  `ILoggingJobCheckpointService`, `LoggingJobCheckpointService`,
  `LoggingJobCheckpoint`, `LoggingJobCheckpointPosition`. State lives in a
  new `job_checkpoint` table keyed by `(application, environment,
  job_group, job_name, checkpoint_key)`; application and environment come
  from `LoggingOptions`, and a checkpoint call throws when either is blank.
  The advance is a compare-and-set on a `version` column and returns
  whether it won; reads and writes throw on any database failure (a
  missing row reads as `null`); both writes throw inside an ambient
  `TransactionScope`. The table is control state: never partitioned,
  never pruned. New DDL `Assets/Tables/job_checkpoint/install_mysql.txt`
  and `install_sqlite.txt`, plus the migration
  `Assets/Tables/upgrade_2026-10_job_checkpoint_mysql.txt` for existing
  logging databases (grants: `SELECT, INSERT, UPDATE`, no `DELETE`).
  `LoggingModule.Register` registers the repository and service. No
  change to `activity`, `activity_input`, `log_entries`,
  Roadbed.Scheduling, Roadbed.Common or the two provider packages. The
  `code-roadbed-csharp` skill's logging and scheduling references now say
  when and how to use a checkpoint.
- Refactor Roadbed.Messaging off the Cysharp `Ulid` package onto the
  BCL-native `Guid.CreateVersion7()` (.NET 9+). The five id-generation
  sites in `BaseMessagingMessage` and `MessagingPublisher` now mint
  UUIDv7s via `Guid.CreateVersion7().ToString()` (canonical lowercase
  hyphenated 8-4-4-4-12 form); the constructors that accept an
  explicit identifier parameter are unchanged. The `Ulid 1.4.1`
  PackageReference is removed from `Roadbed.Messaging.csproj`.
  Identifier wire format widens from 26 to 36 characters; chronological
  sortability is preserved because UUIDv7's first 48 bits are a
  big-endian millisecond timestamp. XML doc remarks, the README's
  benefits section + JSON samples + property tables + Requirements
  line, and the `code-roadbed-csharp` skill's messaging reference now
  name UUIDv7. Tests in `src/Roadbed.Test.Unit/Messaging/` converted
  to `Guid.CreateVersion7()` / `Guid.TryParse(...)`, including the
  `MessagingPublisher` Identifier length assertion (26 → 36). Last
  `Ulid` usage anywhere in Roadbed.
- Add `DapperDateOnlyHandler` and `DapperNullableDateOnlyHandler` for
  SQLite TEXT / MariaDB DATE round-trip of `DateOnly` properties.
  Consumers must register both via `SqlMapper.AddTypeHandler` (same
  pattern as the existing DateTime handlers).
- Widen Roadbed.Logging activity-id columns from `CHAR(26)` to
  `CHAR(36)` so the schema accepts a 36-character UUIDv7
  (`Guid.CreateVersion7()`). Six columns updated across the three
  install MySQL DDL assets — `activity.id` / `parent_activity_id` /
  `root_activity_id`, `activity_input.activity_id` /
  `input_activity_id`, `log_entries.activity_id`. `ascii_bin` collation
  is preserved: UUIDv7's first 48 bits are a big-endian millisecond
  timestamp, so the hex string still sorts chronologically. SQLite
  assets already type these as `TEXT` (no width cap) — only the
  inline collation comment was updated. A consolidated MySQL upgrade
  script (`Assets/Tables/upgrade_2026-06_uuidv7_widen_mysql.txt`)
  widens the six columns in place via `ALTER ... MODIFY`. Public C#
  surface is unchanged — activity ids are already `string` end-to-end
  and Roadbed never generates them — but the XML doc comments and
  README example now name UUIDv7 instead of ULID.
- Inject `System.TimeProvider` into the in-process clock paths that
  stamp framework timestamps and time retry / backoff waits.
  `LoggingActivityService`, `LoggingActivityRepository`, and
  `LogWriterHostedService` now stamp `created_on` /
  `last_modified_on` / flush-interval timing via the injected
  `TimeProvider`; `NetHttpClient` virtualizes its retry backoff
  through `Task.Delay(TimeSpan, TimeProvider, CancellationToken)`.
  Every Roadbed installer registers `TimeProvider.System` as a
  `TryAddSingleton`, so production behavior is identical and consumer
  tests can supply a `FakeTimeProvider` to drive every framework
  timestamp and every backoff wait from one virtual clock. Non-breaking;
  the parameterless `NetHttpClient` constructor and the
  `LoggingActivityService` `ServiceLocator` fallback both default to
  `TimeProvider.System`.

### Breaking

- **Replaced Newtonsoft.Json with System.Text.Json across every Roadbed
  project.** The framework now reads and writes JSON through the shared
  `Roadbed.RoadbedJson.Options` (`System.Text.Json.JsonSerializerOptions`).
  The serialization contract changes:
  - **Attribute swap.** DTOs that bind to Roadbed-deserialized JSON
    (e.g. response types passed to
    `NetHttpClient.MakeHttpRequestAsync<T>`, messaging envelopes) must
    declare names with
    **`[System.Text.Json.Serialization.JsonPropertyName]`**.
    Newtonsoft's `[JsonProperty]` is silently ignored — DTOs that still
    use it will produce default/null values instead of a compile error.
  - **Case-insensitive reads.** `PropertyNameCaseInsensitive = true` is
    set globally to match Newtonsoft's prior behavior. Without it, STJ's
    case-sensitive default is the most common silent break.
  - **Lenient number reads.** `NumberHandling.AllowReadingFromString` is
    set globally so upstream APIs that emit numbers as JSON strings
    continue to bind. Trailing commas and JSON comments are tolerated on
    reads.
  - **Null-output shape.** `DefaultIgnoreCondition.WhenWritingNull` is
    set globally to preserve the null-omission shape Roadbed DTOs
    previously declared per-property with `NullValueHandling.Ignore`.
    `null` properties are not emitted in the framework's serialized
    output.
  - **`Newtonsoft.Json` PackageReference removed** from every Roadbed
    project. Consumers who pulled it transitively must add their own
    reference if they still need it for their own code.

### Migration

- DTOs you pass to `NetHttpClient.MakeHttpRequestAsync<T>` or to the
  messaging entities must annotate their JSON-bound properties with
  `[System.Text.Json.Serialization.JsonPropertyName("…")]`.
- If you previously deserialized Roadbed JSON with Newtonsoft on the
  consumer side, switch to `System.Text.Json` and pass
  `Roadbed.RoadbedJson.Options` to ensure the same lenient-read +
  null-omission behavior.
