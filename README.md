# Reminder Engine

[![CI](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml/badge.svg)](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml)

A rules-driven reminder service. Users write rules like **"when an item is due in 3 days, email its owner"**, and a background worker evaluates them on a schedule and sends each reminder exactly once, by email or SMS.

Built with ASP.NET Core, EF Core, React + TypeScript, xUnit and GitHub Actions, deployed to Azure.

> **Status:** milestone 3 of 6 (REST API with EF Core on SQL Server). See [Roadmap](#roadmap).

## Why this project

Scheduled notifications look simple and are easy to get wrong: reminders fire twice after a restart, drift around daylight-saving changes, or vanish when the worker was down. This project is a small, well-tested take on that problem, with the decisions written down.

## Design at a glance

- **Rules are data.** A rule is a condition (for example, *N days before a date field*) plus an action (send a templated message on a channel). See [docs/SPEC.md](docs/SPEC.md).
- **Pure evaluator.** `Evaluate(rules, items, now)` has no I/O and no hidden clock, so edge cases are plain unit tests.
- **Idempotent scheduler.** Every reminder has a key `(rule, item, fire date)` backed by a unique index; the row is written before sending, so duplicates are impossible even with two workers.
- **Dry-run and audit log.** Evaluate without sending, and see every decision afterwards.
- **Pluggable notifiers.** Email and Twilio SMS sit behind one `INotifier` interface; tests use a fake.

More detail, including the open questions, is in the [specification](docs/SPEC.md).

## Repository layout

```
src/
  ReminderEngine.Core/        Rule model (Model/) and evaluator (Evaluation/), pure, no I/O
  ReminderEngine.Api/         ASP.NET Core minimal API
    Endpoints/                /api/rules and /api/items
    Validation/               Request checks that produce 400 ValidationProblem responses
    Contracts/                Request and response shapes (JSON)
    Data/                     EF Core DbContext, entities and Migrations/
    ReminderEngine.Api.http   Sample requests for every endpoint
tests/
  ReminderEngine.Core.Tests/  xUnit tests for the core
  ReminderEngine.Api.Tests/   Validator unit tests and API integration tests on real SQL Server
docs/
  SPEC.md                     Specification and design decisions
docker-compose.yml            Local SQL Server for development
.github/workflows/ci.yml      Build and test on every push and pull request
```

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Docker Desktop](https://www.docker.com/products/docker-desktop/) (running). The commands are the same in a terminal on Windows, macOS or Linux; in VS Code use **Terminal > New Terminal** at the repository root.

1. **Start SQL Server** in Docker. It listens on `localhost,1433`, and its data survives restarts in a Docker volume.

   ```bash
   docker compose up -d
   ```

   The first start takes about 20 seconds. You can connect from SSMS or Azure Data Studio with server `localhost,1433`, login `sa`, password `LocalDev_Only_123!` and "Trust server certificate" ticked. That password is for this local container only.

2. **Create the database** by applying the EF Core migrations (the `dotnet-ef` tool version is pinned in `dotnet-tools.json`):

   ```bash
   dotnet tool restore
   dotnet ef database update --project src/ReminderEngine.Api
   ```

3. **Run the API**:

   ```bash
   dotnet run --project src/ReminderEngine.Api --launch-profile http
   ```

   Or press **F5** in VS Code with C# Dev Kit and pick `ReminderEngine.Api` when asked. It listens on <http://localhost:5203>; check <http://localhost:5203/health>.

4. **Try the endpoints.** Open `src/ReminderEngine.Api/ReminderEngine.Api.http` and click **Send Request** above each block (VS Code needs the REST Client extension). Or use Postman or curl with the same requests.

5. **Run the tests**:

   ```bash
   dotnet test
   ```

   Docker must be running: the integration tests start their own throwaway SQL Server container and don't touch your local database. In VS Code the **Testing** panel (flask icon) runs and debugs single tests.

To stop the database, run `docker compose down`. Add `-v` to delete its data as well.

**Using LocalDB or another SQL Server instead of Docker (Windows):** skip step 1, put the connection string in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (stored in your user profile, never committed), then run steps 2 and 3. Both the app and `dotnet ef` read it.

```bash
dotnet user-secrets --project src/ReminderEngine.Api set "ConnectionStrings:ReminderEngine" "Server=(localdb)\MSSQLLocalDB;Database=ReminderEngine;Trusted_Connection=True;TrustServerCertificate=True"
```

**Changing the schema:** edit an entity or `ReminderDbContext`, then run `dotnet ef migrations add <Name> --project src/ReminderEngine.Api --output-dir Data/Migrations` and `dotnet ef database update --project src/ReminderEngine.Api`. A unit test fails if the model changes without a migration.

## Roadmap

- [x] 1. Spec, repo, README skeleton, CI
- [x] 2. Rules core: model and pure evaluator, edge-case tests (date offsets, duplicate firing)
- [x] 3. ASP.NET Core API with EF Core, validation, integration tests
- [ ] 4. Idempotent scheduler, dry-run mode, audit log, notifier interface, sent-messages log
- [ ] 5. Minimal React UI: rule list, create form, send log
- [ ] 6. Azure deployment, demo GIF, README polish

## Design decisions

### Rule evaluator (milestone 2)

The evaluator lives in `src/ReminderEngine.Core` and answers one question: *which reminders are due right now?*

```csharp
var due = new RuleEvaluator().Evaluate(rules, items, now, alreadyFired);
```

**It is a pure function.** It takes the current instant as an argument instead of reading `DateTime.Now`, and it touches no database, network or file. The same inputs always give the same output, so every edge case is a fast, ordinary unit test. The scheduler (milestone 4) will supply `now` from an injected `TimeProvider`.

**Rules are data, conditions are a closed set.** A rule is a `Condition` plus a `ReminderAction` (channel and message template), a time zone, a local send time (09:00 by default) and an enabled flag. The condition types are `DaysBeforeDate`, `DaysAfterDate` (overdue) and `OnFixedDate`. Each maps an item to at most one *local calendar date*. There is no expression language to parse or secure. Invalid rules (negative offsets, unknown channels or time zones) cannot be constructed.

**Dates are calendar days in the rule's time zone.** "3 days before" means three calendar days, so month ends and leap days work by construction (`DateOnly.AddDays`). The fire date plus the send time is converted to a UTC instant in the rule's IANA time zone, which handles daylight saving the way a person expects:

| Case | Behaviour |
|---|---|
| Normal day | 09:00 local, whatever the UTC offset is that day |
| Send time skipped by spring-forward (02:30) | Moves forward by the gap (03:30) |
| Send time repeated by fall-back (01:30) | Uses the first occurrence |

Rules store a zone id, never a fixed offset, because offsets change: the 2026 tz database moves Vancouver to permanent UTC-7 from November 2026. The DST tests therefore use a test-defined zone or Los Angeles, so they don't depend on which tzdata a build machine has.

**An occurrence is due when its instant is in `(now - catch-up window, now]`.** If the worker is down when a reminder becomes due, the next run still sends it, as long as it's within the catch-up window (24 hours by default, configurable). Anything older is treated as missed instead of arriving days late.

**Duplicate firing is prevented by a natural key.** Every occurrence has the key `(RuleId, ItemId, FireDate)`. The evaluator

- returns each key at most once per call, even if the input lists a rule or item twice;
- returns the same key on every run inside the window, so repeated runs are recognisable;
- never returns a key passed in `alreadyFired`.

A test runs the evaluator every minute for two days and checks the reminder is sent exactly once. In milestone 4 the same key gets a unique index in the database, which covers two workers racing. Because the fire date is part of the key, an item whose due date moves gets a new reminder for the new date, which is the intended behaviour.

**Not in this milestone:** message templating, a record of *why* an occurrence was skipped (for the audit log) and persistence. They arrive with the scheduler and notifiers in milestone 4.

### API and database (milestone 3)

**Endpoints.** ASP.NET Core minimal APIs, one file per resource in `Endpoints/`:

| Method | Path | Result |
|---|---|---|
| `GET` | `/api/rules` | 200, all rules, oldest first |
| `GET` | `/api/rules/{id}` | 200, or 404 |
| `POST` | `/api/rules` | 201 with a `Location` header, or 400 |
| `PUT` | `/api/rules/{id}` | 200, 400 or 404. Replaces the whole rule |
| `POST` | `/api/rules/{id}/enable`, `/disable` | 200 or 404. Repeating it is harmless |
| `GET` | `/api/items`, `/api/items/{id}` | 200, or 404 |
| `POST` | `/api/items` | 201 or 400 |
| `GET` | `/health` | 200 |

A rule in JSON:

```json
{
  "name": "Due in 3 days",
  "condition": { "type": "DaysBeforeDate", "field": "DueDate", "days": 3 },
  "action": { "channel": "Email", "template": "Reminder: {title} is due soon." },
  "timeZoneId": "America/Vancouver",
  "sendAt": "09:00:00",
  "isEnabled": true
}
```

Enable and disable are separate actions rather than a field you `PUT`, so the UI can flip a rule without resending it, and the scheduler's audit log (milestone 4) can record them as named events. There is no delete yet, because the spec doesn't call for one and deleting a rule raises questions about its send history that belong to milestone 4.

**Validation.** Requests use strings and nullable values, and a hand-written validator per resource (`Validation/`) checks them before anything touches the database. Every problem comes back at once as a `400` [ValidationProblem](https://www.rfc-editor.org/rfc/rfc9457) keyed by JSON path:

```json
{ "status": 400, "errors": {
    "condition.days": ["Days must be between 0 and 3650."],
    "action.channel": ["Channel must be one of: Email, Sms."] } }
```

If `channel` were a C# enum in the request, a typo would fail JSON binding with a generic "could not read the body" error instead of naming the field. Plain code rather than a validation library keeps the rules visible in one place and easy to unit test. Time zones must be ids the server can resolve (IANA, such as `America/Vancouver`); fixed offsets like `UTC+7` are rejected for the reason given in the evaluator section.

**Tables.** EF Core code-first, SQL Server, one migration (`Data/Migrations/`):

```
Rules                                      Items
  Id              uniqueidentifier  PK       Id          uniqueidentifier  PK
  Name            nvarchar(200)              Title       nvarchar(200)
  IsEnabled       bit               indexed  OwnerName   nvarchar(200)
  TimeZoneId      varchar(64)                OwnerEmail  nvarchar(254)     null
  SendAt          time                       OwnerPhone  varchar(16)       null
  ConditionType   varchar(20)                CreatedUtc  datetimeoffset
  ConditionField  varchar(64)       null
  ConditionDays   int               null     ItemDates
  ConditionDate   date              null       ItemId    uniqueidentifier  PK, FK -> Items (cascade delete)
  Channel         varchar(10)                  Field     varchar(64)       PK
  Template        nvarchar(1000)               Date      date
  CreatedUtc      datetimeoffset
  UpdatedUtc      datetimeoffset
```

- **The condition is flattened into columns**, with `ConditionType` saying which ones apply. The alternatives were a JSON column (flexible, but invisible to constraints and awkward in SSMS) or a table per condition type (joins for three small shapes). Flat columns are easy to read and query, and a `CHECK` constraint (`CK_Rules_ConditionShape`) guarantees each type has exactly its own columns, so even a hand-written `INSERT` can't store a broken rule. Adding a fourth condition type means a migration, which is the right amount of ceremony for a closed set.
- **Enums are stored as text** (`'DaysBeforeDate'`, `'Email'`) with a `CHECK` on channel, so rows read clearly in SSMS and reordering the C# enum can't silently change meaning.
- **Item dates get a child table** because items have named dates (`DueDate`, `IssuedDate`, ...) and rules refer to them by name. The key `(ItemId, Field)` allows one value per name; since SQL Server compares it case-insensitively, the validator rejects names that differ only in case.
- **The owner is stored on the item** for now. A separate contacts table can come later if contacts get shared between items.
- **IDs are GUIDs** generated by EF Core in sequential order, which avoids index fragmentation and lets the API return the id without a second round trip. Timestamps come from an injected `TimeProvider`, so tests control the clock.
- **Entities and Core records are separate.** `RuleEntity` and `ItemEntity` are mutable classes shaped for EF; `ToCore()` turns them into the immutable Core `Rule` and `Item`, so `ReminderEngine.Core` still has no EF or database reference. An integration test saves a rule and an item through the API, loads them, and checks the evaluator produces the expected reminder.

**Tests hit a real SQL Server.** EF Core's in-memory provider and SQLite behave differently from SQL Server (no `CHECK` constraints in the first, different types and collation in both), so integration tests use the real thing:

- [Testcontainers](https://dotnet.testcontainers.org/) starts one SQL Server 2022 container per test run.
- Each test gets its own new database, created by running the real migrations, so tests can't affect each other and the migrations are exercised every run.
- `WebApplicationFactory<Program>` hosts the API in memory, and tests call it over HTTP the way a client would, then check the rows directly with a `DbContext` where it matters.
- The same setup works locally and in GitHub Actions, whose Ubuntu runners already have Docker. No CI-only database service is needed.

The validators also have plain unit tests that run without a database, and a test fails if the EF model has changed without a migration.

**Not in this milestone:** the send log endpoint (`/api/sends`), deleting rules or items, paging, authentication and optimistic concurrency on `PUT`. The scheduler, notifiers and audit log come in milestone 4.

## How I'd scale this

_Written in milestone 6._

## Data

All data in this repository is synthetic and made up for the demo.
