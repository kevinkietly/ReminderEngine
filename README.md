# Reminder Engine

[![CI](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml/badge.svg)](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml)

A rules-driven reminder service. Users write rules like **"when an item is due in 3 days, email its owner"**, and a background worker evaluates them on a schedule and sends each reminder exactly once, by email or SMS.

Built with ASP.NET Core, EF Core, React + TypeScript, xUnit and GitHub Actions, deployed to Azure.

> **Status:** milestone 5 of 6 (React UI: rules, items, sent-messages log). See [Roadmap](#roadmap).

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
    Endpoints/                /api/rules, /api/items, /api/sends and /api/audit
    Scheduling/               Background worker and one scheduler run (claim, send, retry)
    Notifications/            INotifier and its log, SMTP (MailKit) and Twilio implementations
    Validation/               Request checks that produce 400 ValidationProblem responses
    Contracts/                Request and response shapes (JSON)
    Data/                     EF Core DbContext, entities and Migrations/
    ReminderEngine.Api.http   Sample requests for every endpoint
tests/
  ReminderEngine.Core.Tests/  xUnit tests for the core
  ReminderEngine.Api.Tests/   Validator unit tests and API integration tests on real SQL Server
web/                          React + TypeScript UI (Vite)
  src/api/                    Typed API client, contract types and the useApi hook
  src/pages/                  Rules, Items and Sent messages pages and their forms, with tests
docs/
  SPEC.md                     Specification and design decisions
docker-compose.yml            Local SQL Server and Mailpit (fake inbox) for development
.github/workflows/ci.yml      Build and test on every push and pull request
```

## Run it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Docker Desktop](https://www.docker.com/products/docker-desktop/) (running), and for the web UI [Node.js 24 LTS](https://nodejs.org/) (the macOS installer from nodejs.org is the simplest; `node -v` should print v24 or later). The commands are the same in a terminal on Windows, macOS or Linux; in VS Code use **Terminal > New Terminal** at the repository root.

1. **Start SQL Server and Mailpit** in Docker. SQL Server listens on `localhost,1433`, and its data survives restarts in a Docker volume. [Mailpit](https://mailpit.axllent.org/) is a fake inbox: in Development the API sends its email there, and you read it at <http://localhost:8025>. Nothing leaves your machine.

   ```bash
   docker compose up -d
   ```

   The first start takes about 20 seconds (longer on an Apple Silicon Mac, where SQL Server runs under Rosetta). You can connect from SSMS or Azure Data Studio with server `localhost,1433`, login `sa`, password `LocalDev_Only_123!` and "Trust server certificate" ticked. That password is for this local container only.

2. **Create the database** by applying the EF Core migrations (the `dotnet-ef` tool version is pinned in `dotnet-tools.json`):

   ```bash
   dotnet tool restore
   dotnet ef database update --project src/ReminderEngine.Api
   ```

3. **Run the API**:

   ```bash
   dotnet run --project src/ReminderEngine.Api --launch-profile http
   ```

   Or press **F5** in VS Code with C# Dev Kit and pick `ReminderEngine.Api` when asked. It listens on <http://localhost:5203>; check <http://localhost:5203/health>. The background scheduler starts with it and runs once a minute; the terminal shows a line each time a run sends something.

4. **Try the endpoints.** Open `src/ReminderEngine.Api/ReminderEngine.Api.http` and click **Send Request** above each block (VS Code needs the REST Client extension). Or use Postman or curl with the same requests.

5. **Watch the scheduler send a reminder.** In the `.http` file, scroll to "Scheduler demo" and send the two requests there: a rule that fires on an item's due date, and an item due today. Within a minute:

   - the email appears in Mailpit at <http://localhost:8025>;
   - `GET /api/sends` lists it with status `Sent` (the **Sent messages** page in the web UI, step 6, shows the same log);
   - `GET /api/audit` shows the decisions: `SendClaimed`, `SendSucceeded`, `RunCompleted`.

   Restart the API (stop it with **Ctrl+C**, run it again) and check `/api/sends`: still one row, and no second email. That's the idempotency described [below](#scheduler-and-idempotency-milestone-4).

   **Dry run:** start the API with `-- --Scheduler:DryRun=true` on the end of the `dotnet run` command. Due reminders are recorded with status `DryRun` and nothing is sent.

6. **Open the web UI.** Leave the API running and open a second terminal (in VS Code, the **+** in the terminal panel):

   ```bash
   cd web
   npm install      # first time only, and after package.json changes
   npm run dev
   ```

   Open <http://localhost:5173>. You get three pages: **Rules**, **Items** and **Sent messages**, with **New rule** and **New item** buttons. The dev server forwards every `/api` request to the API on port 5203, so both must be running; if the API is stopped, the pages say they can't reach it. Edits to files under `web/src` show in the browser as soon as you save.

   Try it: create a rule with an empty name and days set to `-2` to see the API's validation messages next to each field. Then create a rule for "0 days before DueDate" with a send time a minute or two from now, add an item (with an email) whose DueDate is today, and watch **Sent messages** (press **Refresh**) after the next scheduler run. Every enabled rule is checked against every item, so one rule can send several messages.

7. **Run the tests**:

   ```bash
   dotnet test
   ```

   Docker must be running: the integration tests start their own throwaway SQL Server and Mailpit containers and don't touch your local database. In VS Code the **Testing** panel (flask icon) runs and debugs single tests.

   The web UI has its own tests, which need neither Docker nor the API:

   ```bash
   cd web
   npm test             # run once
   npm run test:watch   # rerun on every save
   npm run typecheck && npm run lint && npm run build   # what CI also checks
   ```

To stop the database and Mailpit, run `docker compose down`. Add `-v` to delete the data as well.

**Starting over with an empty database:** stop the API (**Ctrl+C**), then run these from the repository root and start the API again:

```bash
docker compose down -v     # removes the SQL Server and Mailpit containers and their data
docker compose up -d       # fresh, empty containers (give SQL Server about 20 seconds)
dotnet ef database update --project src/ReminderEngine.Api   # recreate the tables
```

**Sending real SMS with a Twilio trial account (optional).** SMS only goes to the log unless you turn Twilio on. Keep the credentials in user secrets, which live in your user profile and are never committed:

```bash
dotnet user-secrets --project src/ReminderEngine.Api set "Notifications:Sms" "Twilio"
dotnet user-secrets --project src/ReminderEngine.Api set "Notifications:Twilio:AccountSid" "<your Account SID>"
dotnet user-secrets --project src/ReminderEngine.Api set "Notifications:Twilio:AuthToken" "<your Auth Token>"
dotnet user-secrets --project src/ReminderEngine.Api set "Notifications:Twilio:FromNumber" "<your Twilio number, like +15555550199>"
```

A trial account can only text numbers you have verified in the Twilio console; anything else comes back as Twilio error 21608 and the send is marked `Failed`. To go back to the log, run `dotnet user-secrets --project src/ReminderEngine.Api remove "Notifications:Sms"`.

**Using LocalDB or another SQL Server instead of Docker (Windows):** skip step 1, put the connection string in [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (stored in your user profile, never committed), then run steps 2 and 3. Both the app and `dotnet ef` read it.

```bash
dotnet user-secrets --project src/ReminderEngine.Api set "ConnectionStrings:ReminderEngine" "Server=(localdb)\MSSQLLocalDB;Database=ReminderEngine;Trusted_Connection=True;TrustServerCertificate=True"
```

**Changing the schema:** edit an entity or `ReminderDbContext`, then run `dotnet ef migrations add <Name> --project src/ReminderEngine.Api --output-dir Data/Migrations` and `dotnet ef database update --project src/ReminderEngine.Api`. A unit test fails if the model changes without a migration.

## Roadmap

- [x] 1. Spec, repo, README skeleton, CI
- [x] 2. Rules core: model and pure evaluator, edge-case tests (date offsets, duplicate firing)
- [x] 3. ASP.NET Core API with EF Core, validation, integration tests
- [x] 4. Idempotent scheduler, dry-run mode, audit log, notifier interface, sent-messages log
- [x] 5. Minimal React UI: rule list, create form, send log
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
| `DELETE` | `/api/rules/{id}` | 204 or 404. Soft delete (milestone 5, see below). Repeating it is harmless |
| `GET` | `/api/items`, `/api/items/{id}` | 200, or 404 |
| `POST` | `/api/items` | 201 or 400 |
| `DELETE` | `/api/items/{id}` | 204 or 404. Soft delete |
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

Enable and disable are separate actions rather than a field you `PUT`, so the UI can flip a rule without resending it, and the scheduler's audit log (milestone 4) can record them as named events. Delete came later, in milestone 5, once the send history existed to decide what deleting should do to it (see "Deleting rules and items").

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

### Scheduler and idempotency (milestone 4)

**The problem.** The scheduler wakes up every minute and asks the evaluator "what's due?". The evaluator happily answers the same question the same way every minute for 24 hours (the catch-up window), and the app can restart, a run can overlap the next, or two copies of the app can run side by side (for example during a deployment, or with two App Service instances). Without care, every one of those sends the reminder again. *Idempotent* means doing it twice has the same effect as doing it once: here, however many runs or workers see a reminder, the owner gets one message.

**The approach: claim before you send.** Every reminder has a natural key, `(RuleId, ItemId, FireDate)`, and the `Sends` table has a unique index on it (`UX_Sends_Occurrence`). A run handles each due reminder like this:

```
1. INSERT a row into Sends with Status = Claimed       ← the claim
     duplicate-key error?  → someone else owns it: audit DuplicateSkipped, move on
2. Call the notifier (email or SMS)
3. UPDATE the row: Sent, WillRetry or Failed            ← the outcome
```

The database is the referee. Two workers can race to the same reminder, but SQL Server only lets one `INSERT` for a key succeed, so exactly one of them goes on to send. No locks are held while talking to the email or SMS provider, there's no leader election, and a restarted worker needs no memory: the table *is* the memory. The claim row and its audit entry are written in one transaction.

Before claiming, a run also reads the keys already in `Sends` and passes them to the evaluator, so it doesn't attempt thousands of doomed inserts every minute. That's an optimisation only: the read can be stale by the time it's used, and the unique index is what makes it correct.

**Retries use the same idea in a different form.** A transient failure (timeout, SMTP 4xx, Twilio 429 or 5xx) sets the row to `WillRetry`. Next run, a worker claims the retry with a conditional update, a compare-and-swap:

```sql
UPDATE Sends SET Status = 'Claimed', Attempts = Attempts + 1, ClaimedBy = @me
WHERE Id = @id AND Status = 'WillRetry' AND Attempts = @attemptsISaw
```

"1 row affected" means this worker won; "0 rows" means another worker got there first. After `MaxAttempts` (3 by default) or on a permanent error (bad address, unverified trial number) the row becomes `Failed` and stays that way.

**The trade-off: at most once, not at least once.** If the process dies between step 1 and step 3, the row stays `Claimed` and nobody resends it, because nobody can tell whether the message went out. The alternative (resend anything stuck in `Claimed` after a timeout) risks a duplicate SMS. For reminders, one visible gap in the send log is better than a double message, so this design picks at-most-once and makes the gap visible. *Exactly once* end to end would need the provider to de-duplicate on a key we send. Plain SMTP has no such thing, so the design doesn't count on it.

**Alternatives considered.**

| Option | Why not (here) |
|---|---|
| Check, then send (`SELECT` "already sent?" then send) | Two workers can both check before either writes. This is the race the claim closes. |
| An in-memory set of sent keys | Lost on restart, and not shared between instances. |
| A distributed lock or a single "leader" worker | More moving parts (lock expiry, a lock service) to protect something one unique index already protects. |
| Row locks (`SELECT ... WITH (UPDLOCK, READPAST)`) to pick work from a queue table | A good fit for a job queue at scale; for a key that's unique by nature, the insert itself is a simpler lock. |
| A message queue with de-duplication | Worth it at large scale (see milestone 6), overkill for one database. |

**How the tests prove it** (`tests/ReminderEngine.Api.Tests/Scheduling/`), all against real SQL Server:

- `UniqueIndex_RejectsASecondRowForTheSameOccurrence`: the database guarantee on its own, with two `DbContext`s.
- `Race_WorkerWithStaleView_LosesTheInsertAndSkips`: makes the race happen on purpose. An EF Core interceptor pauses worker B just before its `INSERT`, worker A runs a full cycle and sends, then B continues with its stale view. B hits the unique index, skips, and the message count is one.
- `RetryRace_OnlyOneWorkerWinsTheConditionalUpdate`: the same trick for the retry `UPDATE`.
- `FiveConcurrentWorkers_SendEachOfTwentyRemindersExactlyOnce`: five workers, three rounds, 20 items: 20 messages.
- `Restart_NewWorkerInstance_DoesNotResend`, `RunningAgain_...`, and a run every ten minutes for two days that sends exactly once.
- Retry, max-attempts, permanent-failure, dry-run and no-address cases in `DryRunAndRetryTests` and `IdempotencyTests`.

**Tables added.**

```
Sends  (the send log and the idempotency record)        AuditEntries  (append-only)
  Id                uniqueidentifier  PK                   Id        bigint identity  PK
  RuleId, ItemId    uniqueidentifier  FK, ┐ unique         AtUtc     datetimeoffset   indexed
  FireDate          date                  ┘ UX_Sends_      Event     varchar(40)      SendClaimed, SendSucceeded, ...
  DueAtUtc          datetimeoffset          Occurrence     RuleId, ItemId, SendId     null
  Channel           varchar(10)                            WorkerId  nvarchar(100)    null for API actions
  Recipient         nvarchar(254)     null                 Details   nvarchar(1000)
  Subject, Body     nvarchar          rendered message
  Status            varchar(20)       CHECK: Claimed, Sent, WillRetry, Failed, DryRun, NoAddress
  Attempts          int
  ClaimedBy         nvarchar(100)     which worker
  LastError         nvarchar(1000)    null
  ProviderMessageId varchar(100)      null (Twilio SID, email Message-ID)
  CreatedUtc, UpdatedUtc, SentUtc
```

**Dry run.** With `Scheduler:DryRun = true` a run evaluates and claims as usual but writes `DryRun` rows instead of calling a notifier, and skips retries. Dry-run rows hold the key, so turning dry run off later doesn't suddenly send reminders that were "dry-sent" earlier; only reminders that become due afterwards go out. That's deliberate: switching modes never produces a burst of old messages.

**Audit log.** `AuditEntries` records every scheduler decision (claimed, sent, will retry, retry claimed, failed, duplicate skipped, dry run, no address), a run summary, and rule enable/disable from the API. Runs that find nothing to do write nothing, so a quiet system doesn't log 1,440 rows a day. `GET /api/audit` reads it, newest first.

**No address.** If a rule texts an owner who has no phone number, the evaluator reports it and the run records a `NoAddress` row. That claims the key too, so the gap shows up once in the send log instead of silently, or once a minute.

**Notifiers.** One interface, picked per channel from configuration:

```csharp
public interface INotifier
{
    Channel Channel { get; }
    Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken);
}
```

| Channel | Default | Real option | Notes |
|---|---|---|---|
| Email | `LogNotifier` (Development: SMTP to Mailpit) | `SmtpEmailNotifier` (MailKit) | SMTP 4xx = transient, 5xx = permanent |
| SMS | `LogNotifier` | `TwilioSmsNotifier` | Plain `HttpClient` to Twilio's REST API, no SDK, so tests can check the exact request |

`SendResult` says whether a failure is transient, which is what drives retries. A notifier that throws is treated as transient. Real providers are only registered when configured, and their settings are validated at startup, so a missing Twilio token fails fast instead of on the first reminder. Credentials go in user secrets or environment variables, never in `appsettings*.json`.

**Templates.** Messages fill `{title}`, `{owner}` and `{fireDate}` (case-insensitive); unknown placeholders are left as written, so a typo shows in the message rather than failing the send.

**The worker.** `SchedulerService` is a `BackgroundService` with a `PeriodicTimer`: one run at startup, then every `Scheduler:Interval` (1 minute). Each run gets its own DI scope and `DbContext`. A failed run is logged and audited, and the next tick tries again. Tests switch the timer off and call `ReminderScheduler.RunOnceAsync()` directly with a fake clock, so they control time and can run several "workers" side by side.

| Setting | Default | |
|---|---|---|
| `Scheduler:Enabled` | `true` | Turn the background worker off |
| `Scheduler:Interval` | `00:01:00` | Time between runs |
| `Scheduler:DryRun` | `false` | Record, don't send |
| `Scheduler:CatchUpWindow` | `1.00:00:00` | How late a missed reminder (or retry) may still go out |
| `Scheduler:MaxAttempts` | `3` | Delivery attempts per reminder |
| `Notifications:Email` / `Sms` | `Log` | `Smtp` / `Twilio` for real delivery |
| `Notifications:Smtp:CheckCertificateRevocation` | `true` | Set `false` if TLS fails with "incomplete certificate revocation check" (seen on macOS); the certificate itself is still validated |

**Not in this milestone:** resending rows stuck in `Claimed` (by design, above), backoff between retries (a retry waits for the next run), paging beyond `limit`, and authentication.

### Web UI (milestone 5)

The UI in `web/` is a small React + TypeScript app built with [Vite](https://vite.dev/). It is deliberately minimal: three list pages and two forms, two runtime dependencies (React and React Router) and plain CSS.

| Page | API call | What it shows |
|---|---|---|
| **Rules** (`/rules`) | `GET /api/rules` | Each rule with its condition in words ("3 days before DueDate"), channel, send time and zone, enabled or not |
| **New rule** (`/rules/new`) | `POST /api/rules` | A form whose condition inputs change with the type; the API's validation messages appear under each field |
| **Items** (`/items`) | `GET /api/items` | Each item with its owner's name, email and phone, and its named dates |
| **New item** (`/items/new`) | `POST /api/items` | Title, owner, and any number of named dates ("DueDate", "StartDate") that rules count from |
| **Sent messages** (`/sends`) | `GET /api/sends?limit=100` | The send log: status badge, item, rule, recipient, message, due and sent times, and the error for failed sends |

**The API is the single source of truth for validation.** The form does no checking of its own (`noValidate`), so the rules live in one place, `RuleValidator`, and can't drift between C# and TypeScript. A 400 response is a `ValidationProblem` whose `errors` are keyed by JSON path (`condition.days`, `timeZoneId`). Each form input uses that same path as its `id`, so mapping an error to its input is a dictionary lookup. Keys that belong to no single input, such as `condition`, go in the summary at the top. The item form makes two checks of its own, because the API can't: two date rows with the same name would collapse into one key of the JSON `dates` object, and an empty date can't be read as a date at all (the API would reject the whole body without naming the row). Each message is tied to its input with `aria-describedby`, so a screen reader reads it too. The cost is a round trip before the user sees an error, which is fine for a form submitted once.

**One typed API client.** `src/api/types.ts` mirrors the C# records in `Contracts/`, and `src/api/client.ts` is the only code that calls `fetch`. Any non-2xx response becomes an `ApiError` carrying the status and field errors, and a network failure becomes a readable "Could not reach the API" message. The types are written by hand. With three endpoints that's quicker to read than a generator; with more, I'd generate them from the API's OpenAPI document so a contract change fails the build.

**No data library yet.** Each page loads once through a ten-line `useApi` hook that returns `loading`, `error` or `ok`, plus a **Refresh** button. React Query or SWR would add caching, background refetching and request de-duplication, which three pages that each load one list don't need. The hook ignores a response that arrives after you leave the page, so a slow request can't overwrite newer state.

**One origin in development.** Vite's dev server proxies `/api` to `http://localhost:5203`, so the browser only talks to `localhost:5173` and the API needs no CORS policy. How the UI is served in production (static files from the API, or a separate static site) is decided with the Azure deployment in milestone 6.

**Times.** Rule send times are shown as stored, in the rule's own zone (09:00 America/Vancouver). Send-log instants come from the API in UTC and are shown in the viewer's local time, as the page says. The time zone input suggests IANA names from the browser (`Intl.supportedValuesOf`) and defaults to the browser's own zone.

**Deleting rules and items (soft delete).** `DELETE /api/rules/{id}` and `/api/items/{id}` set a `DeletedUtc` column instead of removing the row. An EF Core global query filter (`HasQueryFilter(r => r.DeletedUtc == null)`) hides deleted rows from every query, so the lists, `GET`/`PUT`/enable by id (now 404) and the scheduler all skip them without each query remembering to. Only the send log opts out with `IgnoreQueryFilters()`, so it still shows who and what each past message was for. The alternative, a hard delete that cascades to the `Sends` rows, would erase the audit trail and the idempotency record, which is why the foreign keys from `Sends` stay `Restrict`. In the same transaction, a delete marks that rule's or item's `WillRetry` sends as `Failed` ("Not retried: the rule was deleted."), so a retry can't send a reminder for something just deleted. A send another worker has already claimed still finishes. Deletes are audited (`RuleDeleted`, `ItemDeleted`), and deleting twice is a no-op success, like enable/disable. In the UI, Delete asks "Delete? Yes / No" in place instead of opening a browser dialog. Nothing can be undeleted yet; that would be a `POST /restore` endpoint that clears `DeletedUtc`.

**Tests.** Vitest and Testing Library run in a simulated browser (jsdom) with `fetch` replaced by a fake that returns synthetic JSON, so they need neither the API nor Docker. They check what a user sees: rules render in words, an empty list offers a link to create one, the forms send the right body (each condition type; an item's dates, without empty email or phone) and shows server errors under the right inputs, and the send log labels each status, and Delete only calls the API after the second click. Queries go by label and role (`getByLabelText('Days')`), which also checks that the form is accessible. CI runs a separate `web` job for the type check, lint ([oxlint](https://oxc.rs/docs/guide/usage/linter)), tests and production build.

**Not in this milestone:** editing, enabling or disabling rules from the UI (the API supports the last two), editing items, restoring deleted rules or items, the audit log page, paging, and sign-in.

## How I'd scale this

_Written in milestone 6._

## Data

All data in this repository is synthetic and made up for the demo.
