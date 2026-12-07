# Reminder Engine

[![CI](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml/badge.svg)](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml)

A rules-driven reminder service. Users write rules like **"when an item is due in 3 days, email its owner"**, and a background worker evaluates them on a schedule and sends each reminder exactly once, by email or SMS.

Built with ASP.NET Core, EF Core, React + TypeScript, xUnit and GitHub Actions, deployed to Azure.

> **Status:** milestone 2 of 6 (rule model and pure evaluator). See [Roadmap](#roadmap).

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
  ReminderEngine.Api/         ASP.NET Core API and background scheduler
tests/
  ReminderEngine.Core.Tests/  xUnit tests for the core
docs/
  SPEC.md                     Specification and design decisions
.github/workflows/ci.yml      Build and test on every push and pull request
```

## Getting started

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet restore
dotnet build
dotnet test
dotnet run --project src/ReminderEngine.Api   # then open http://localhost:5xxx/health
```

## Roadmap

- [x] 1. Spec, repo, README skeleton, CI
- [x] 2. Rules core: model and pure evaluator, edge-case tests (date offsets, duplicate firing)
- [ ] 3. ASP.NET Core API with EF Core, validation, integration tests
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

## How I'd scale this

_Written in milestone 6._

## Data

All data in this repository is synthetic and made up for the demo.
