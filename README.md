# Reminder Engine

[![CI](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml/badge.svg)](https://github.com/kevinkietly/ReminderEngine/actions/workflows/ci.yml)

A rules-driven reminder service. Users write rules like **"when an item is due in 3 days, email its owner"**, and a background worker evaluates them on a schedule and sends each reminder exactly once, by email or SMS.

Built with ASP.NET Core, EF Core, React + TypeScript, xUnit and GitHub Actions, deployed to Azure.

> **Status:** milestone 1 of 6 (spec, solution skeleton, CI). See [Roadmap](#roadmap).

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
  ReminderEngine.Core/        Rule model and evaluator (pure, no I/O)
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
- [ ] 2. Rules core: model and pure evaluator, edge-case tests (date offsets, duplicate firing)
- [ ] 3. ASP.NET Core API with EF Core, validation, integration tests
- [ ] 4. Idempotent scheduler, dry-run mode, audit log, notifier interface, sent-messages log
- [ ] 5. Minimal React UI: rule list, create form, send log
- [ ] 6. Azure deployment, demo GIF, README polish

## Design decisions

_Filled in as each milestone lands._

## How I'd scale this

_Written in milestone 6._

## Data

All data in this repository is synthetic and made up for the demo.
