# Reminder Engine: Specification

Status: draft for milestone 1. Sections marked **Open** need a decision before the milestone that uses them.

## 1. Problem

People and small teams track things that have dates attached: a certificate that expires, an invoice that falls due, a follow-up call. Each one needs a nudge at the right time, and nobody wants to hand-write a cron job per case.

The Reminder Engine lets a user describe those nudges as rules of the form:

> **When** *[condition]*, **do** *[action]*.

For example: "When an item's due date is 3 days away, email its owner." A background worker evaluates every active rule on a schedule and sends the reminders.

## 2. Goals

- Users create, list, enable and disable rules through an API and a small web UI.
- A scheduled worker evaluates rules and sends each reminder **exactly once** per occurrence, even if the worker restarts or runs twice.
- Notifications go out by email or SMS (Twilio trial account), behind one notifier interface.
- A **dry-run** mode evaluates rules and records what *would* be sent without sending anything.
- Every evaluation decision and every send attempt is written to an **audit log**.
- The design is testable: the rule evaluator is a pure function with no I/O.

## 3. Non-goals

- Multi-tenant accounts, roles or SSO. The demo runs as a single user.
- A general-purpose rules language or expression parser. Conditions come from a fixed set of types.
- Delivery guarantees beyond "at most once per occurrence, retried on transient failure".
- Real personal data. All data in this repository is synthetic.

## 4. Concepts

| Concept | Meaning |
|---|---|
| **Item** | A synthetic record that rules watch, such as "Renew test certificate" with a `DueDate` and an `Owner` contact. |
| **Rule** | A condition plus an action, with a name, an enabled flag and a time zone. |
| **Condition** | When the rule should fire for an item. Initial types: *days before a date field*, *days after a date field* (overdue), *on a fixed date*. |
| **Action** | What to do when it fires: send a templated message on a channel (`Email` or `Sms`) to the item's owner. |
| **Occurrence** | One (rule, item, fire date) combination. This is the unit of idempotency. |
| **Evaluation run** | One pass of the scheduler over all enabled rules at a given instant. |
| **Send log** | The record of each notification sent, or that would have been sent in dry-run. Shown on the demo's "sent messages" page. |

## 5. How it works

```
          ┌──────────────┐       ┌─────────────────────┐
 React UI │  ASP.NET API │──────▶│  Database (EF Core) │◀─────┐
 ────────▶│  rules CRUD  │       │  rules, items,      │      │
          └──────────────┘       │  occurrences, audit │      │
                                 └─────────────────────┘      │
                                                              │
          ┌────────────────────────────────────────────┐      │
          │ Scheduler (hosted background service)      │──────┘
          │  1. load enabled rules + items             │
          │  2. Evaluator.Evaluate(rules, items, now)  │  pure, no I/O
          │  3. skip occurrences already recorded      │  idempotency
          │  4. INotifier.Send(...) or dry-run record  │
          │  5. write occurrence + audit entries       │
          └────────────────────────────────────────────┘
```

### 5.1 Evaluator (milestone 2)

`Evaluate(rules, items, now) -> IReadOnlyList<Occurrence>` is pure: given the same inputs it always returns the same occurrences, and it reads no clock, database or network. That makes the tricky cases cheap to unit test:

- Date offsets across month ends, leap days and daylight-saving changes (evaluated in the rule's time zone, stored in UTC).
- A rule that would fire for a date that has already passed when the worker was down: catch up within a bounded window, but never fire twice.
- Disabled rules and items without the referenced date produce no occurrences.

### 5.2 Idempotency (milestone 4)

Each occurrence has a natural key `(RuleId, ItemId, FireDate)` with a unique index in the database. The scheduler inserts the occurrence row *before* sending, so a second run (or a second worker instance) hits the unique constraint and skips it. Send status (`Pending`, `Sent`, `Failed`, `DryRun`) is updated afterwards.

As built in milestone 4: the table is `Sends` and the statuses are `Claimed`, `Sent`, `WillRetry`, `Failed`, `DryRun` and `NoAddress`. Transient failures are retried on later runs (up to 3 attempts), each retry claimed with a conditional `UPDATE` so only one worker wins it. A crash between claiming and sending leaves the row `Claimed` and it is not resent (at most once). The README's "Scheduler and idempotency" section explains the design and trade-offs.

### 5.3 Notifiers (milestone 4)

```csharp
public interface INotifier
{
    Channel Channel { get; }
    Task<SendResult> SendAsync(Notification message, CancellationToken ct);
}
```

Implementations: a console/log notifier for local runs and tests, an SMTP or provider email notifier, and a Twilio SMS notifier using a trial account and verified test numbers only.

## 6. API sketch (milestone 3)

| Method | Path | Purpose |
|---|---|---|
| `GET` | `/api/rules` | List rules |
| `POST` | `/api/rules` | Create a rule (validated) |
| `GET` | `/api/rules/{id}` | Get one rule |
| `PUT` | `/api/rules/{id}` | Update a rule |
| `POST` | `/api/rules/{id}/enable` / `disable` | Toggle a rule |
| `DELETE` | `/api/rules/{id}` | Soft-delete a rule *(milestone 5)* |
| `GET` | `/api/items` / `POST` `/api/items` | Manage synthetic items |
| `DELETE` | `/api/items/{id}` | Soft-delete an item *(milestone 5)* |
| `GET` | `/api/sends` | Send log, newest first, `?limit=` up to 500 *(milestone 4)* |
| `GET` | `/api/audit` | Audit log, newest first, `?limit=` up to 500 *(milestone 4)* |
| `GET` | `/health` | Liveness (exists from milestone 1) |

Validation rejects unknown condition types, negative offsets, invalid time zones and unknown channels with `400 ProblemDetails`.

As built in milestone 3: items also have `GET /api/items/{id}`; unknown ids return `404`. Delete was added in milestone 5 as a soft delete that keeps send history (decided 2026-12-07). The README's "API and database" section explains the table layout.

## 7. Technology

| Area | Choice |
|---|---|
| Runtime | .NET 10 (LTS), ASP.NET Core minimal APIs |
| Persistence | EF Core with migrations on SQL Server (decided, see 9.1) |
| Background work | `BackgroundService` with a `PeriodicTimer` |
| Tests | xUnit; integration tests with `WebApplicationFactory` and Testcontainers (SQL Server in Docker) |
| Front end | React + TypeScript (Vite) |
| CI | GitHub Actions: restore, build, test on every push and pull request |
| Hosting | Azure App Service (Linux, F1) serving the API, scheduler and UI, plus Azure SQL Database (serverless free offer); Bicep in `infra/`, deployed from GitHub Actions with OIDC (milestone 6) |

## 8. Milestones

1. **Spec, repo, README skeleton, CI.** *(this milestone)*
2. Rules core: model and pure evaluator, xUnit edge-case tests (date offsets, duplicate firing).
3. ASP.NET Core API with EF Core, validation and integration tests.
4. Idempotent scheduler, dry-run mode, audit log, notifier interface, "sent messages" log.
5. Minimal React UI: rule list, create form, send log.
6. Azure deployment, demo GIF, README polish including "how I'd scale this".

Each milestone lands as small commits with passing tests, and nothing from a later milestone is built early.

## 9. Open questions

### 9.1 Database (decided: SQL Server)

**Decision (2026-12-07): SQL Server.** It matches existing T-SQL and SSMS experience, Azure SQL has a free offer, and it runs locally and in CI in Docker. The options considered:

- **SQL Server** *(leaning)*: matches existing T-SQL and SSMS experience; Azure SQL has a free offer; runs locally in Docker. Integration tests can use Testcontainers.
- **PostgreSQL**: lighter local setup, cheap on Azure Flexible Server, very common in job postings for .NET startups.

EF Core keeps the choice mostly isolated to one provider package and the migrations.

### 9.2 Other

- Email provider for the demo: **decided (milestone 4)**, SMTP via MailKit; locally to a Mailpit container. The public Azure demo uses the log notifier (decided in milestone 6): it has no sign-in, so real email would make it an open relay.
- Scheduler interval: **decided**, every minute, configurable (`Scheduler:Interval`).
- Catch-up window after downtime: **decided**, 24 hours, configurable (`Scheduler:CatchUpWindow`).
