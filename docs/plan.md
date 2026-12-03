# Work plan

Status: **Approved on 2026-12-01 and carried out.** Each task below has its
own status line; questions found during the work are Q25–Q32.

Inputs: docs/assignment.pdf (brief, § = its numbered sections),
docs/questions.md (decisions Q01–Q24 at planning time; Q25–Q32 added
during the work), CLAUDE.md (rules).
Where this plan and the proposal differ, questions.md wins (Q24).

## 1. Summary

A request-management system: ASP.NET Core API (.NET 10) on PostgreSQL with
Redis for one cached summary, and an Angular 22 client. Everything runs with
`docker compose up --build`. 14 tasks, about 65 hours (estimate). Tests are
written inside each feature task, not in a separate task.

## 2. Decisions the plan relies on (from questions.md)

| Topic | Decision | Ref |
|---|---|---|
| Database | PostgreSQL | Q01 |
| Transitions | New→InProgress; InProgress→Waiting/Completed; Waiting→InProgress; Completed final; same status rejected | Q02 |
| Bulk | Partial success, one target status, `{id, expectedVersion}` per item, one transaction per item | Q03 |
| User | `X-User-Name` header behind `ICurrentUser`, 1–100 chars, missing → 400; not authentication | Q04, Q04a |
| Model | `AssignedTo` (nullable) and `OrganizationName` are text; exact filters; "Unassigned" filter | Q05 |
| Seeding | Auto when empty; reset command; fixed random seed and fixed reference date; reset clears history | Q06 |
| Scope | Status changes only; no create/edit/delete | Q07 |
| Versions | .NET 10, Angular 22 | Q08 |
| Submission | Public GitHub repo | Q09 |
| Error codes | 400 invalid input / 404 missing / 409 stale version / 422 disallowed transition; ProblemDetails with `code` | Q10 |
| Date filter | `dateField=createdAt\|updatedAt`, `dateFrom` inclusive, `dateTo` exclusive, UTC | Q11, Q11a |
| Search | Case-insensitive substring over Title OR OrganizationName, 3–100 chars | Q12 |
| Sort | createdAt, updatedAt, priority, status, title; asc/desc; `id` tie-breaker; status by workflow order; title by ICU collation | Q13, Q13a |
| Paging | Offset, `totalCount`, default 25, max 100, invalid → 400 | Q14 |
| Aggregations | By status, open by priority, top 10 assignees by open; filterable; only unfiltered is cached | Q15 |
| Concurrency column | Integer `version`; integer identity `id` | Q16 |
| Cache | HybridCache + Redis (L2), local copy off for the summary key, 60 s expiry, DB fallback if Redis down | Q17, Q17a |
| Lookups cache | Handler and organization lists cached 10 min (Redis + local copy), never removed | Q29 |
| Performance | EXPLAIN (ANALYZE, BUFFERS) before/after indexes + timings; k6 optional | Q18 |
| Work plan | This file, mirrored to GitHub Issues + Project board | Q19 |
| UI | English LTR, `dir="auto"` on data; Angular Material; small bulk UI; CLI default test runner | Q20–Q22 |
| Demo | None | Q23 |

## 3. Plan-level design choices (approve with the plan)

These are not in questions.md; they are implementation choices that follow
from it. Tell me if any needs to become a question.

1. **One-shot `setup` container** (same image as the API, different command)
   runs migrations, then seeds if empty. The API starts only after it exits
   successfully. This avoids migrations racing when the API scales out.
   Reset: `docker compose run --rm setup seed --reset`.
2. **The API project has three modes**: `serve` (default), `migrate`, `seed
   [--reset] [--count N] [--if-empty]`. CLAUDE.md allows only four backend
   projects, so there is no separate tool project.
3. **nginx serves the Angular build and proxies `/api`** to the API. No CORS
   setup, one URL for the reviewer: http://localhost:8080.
4. **Core holds domain rules, DTOs and use-case services, and declares two
   narrow interfaces** that Infrastructure implements: `IRequestReader`
   (list, details, history, aggregations, lookups) and `IRequestStatusStore`
   (read current state; conditional update + history row in one
   transaction). Reason: Core must not reference EF Core (CLAUDE.md). These
   are use-case specific, not a generic repository.
5. **Single and bulk share `StatusChangeService.ChangeOneAsync`**. Bulk calls
   it per item, then clears the cache once if anything changed.
6. **Update algorithm**: read `(status, version)` → 404 if missing → 409 if
   version differs → 422 if transition not allowed → in one transaction,
   `UPDATE … SET status, updated_at, version = version + 1 WHERE id = @id AND
   version = @expected` then insert history → 0 rows means 409 → commit →
   clear cache with `CancellationToken.None`. Under READ COMMITTED, the
   losing concurrent UPDATE waits, re-checks `version` after the winner
   commits, matches 0 rows and returns 409.
7. **Lookups**: `GET /api/lookups/assignees` and `/organizations` return
   distinct values. (T13 measured a sequential scan, not the index scan expected here: about 50 ms; see performance.md.) The seed uses about 40
   assignees and 300 organizations; Angular uses an autocomplete for
   organizations and a select for assignees.
8. **Seed data**: 100,000 requests over 2 years before a fixed reference date
   (2026-12-01 UTC), uneven distributions, about 20% Hebrew titles and
   organization names, ~10% unassigned. History rows follow allowed
   transitions up to each request's current status. Loaded with Npgsql
   binary `COPY`, then `ANALYZE`.
9. **Title collation**: deterministic ICU collation (`und-x-icu`) on
   `title`, so `ILIKE` and trigram indexes still work. Upper and lower case
   sort next to each other.
10. **Time** comes from `TimeProvider`, so tests can fix it.
11. **Running tests needs the .NET SDK, Node.js and Docker** (Testcontainers).
    Running the system needs only Docker. CI runs everything.

## 4. Dependencies to approve

| Package / image | Where | Why |
|---|---|---|
| Npgsql.EntityFrameworkCore.PostgreSQL | Infrastructure | EF Core provider |
| Microsoft.EntityFrameworkCore.Design | Api (dev only) | Create migrations |
| Microsoft.Extensions.Caching.Hybrid | Core / Api | HybridCache (Q17) |
| Microsoft.Extensions.Caching.StackExchangeRedis | Api | Redis L2 (Q17a) |
| xunit, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk | Tests | Test framework |
| Microsoft.AspNetCore.Mvc.Testing | Tests | WebApplicationFactory |
| Testcontainers.PostgreSql, Testcontainers.Redis | Tests | Real DB and Redis in tests |
| NetArchTest.Rules | Tests | Architecture tests (forbidden references) |
| Microsoft.AspNetCore.OpenApi | Api | OpenAPI document (added to T6 on 2026-12-01) |
| Swashbuckle.AspNetCore.SwaggerUI | Api | Swagger UI page over that document (T6) |
| @angular/material, @angular/cdk | web | UI components (Q22) |
| angular-eslint, eslint | web (dev) | Lint rules from CLAUDE.md |
| postgres:18, redis:8, nginx (alpine), .NET 10 SDK/runtime, node 22 images | Docker | Runtime; exact tags pinned in T2 |

No FluentValidation, MediatR, AutoMapper, Polly or snake-case package.
Column names are set explicitly in EF configuration.

## 5. Folder and file tree

`*` = test file. Paths are relative to the repo root.

```
.
├── README.md                     Run/seed/test commands, design, decisions, limits, AI use
├── .env.example                  Postgres/Redis credentials and ports, no real secrets
├── .gitignore                    Excludes .env, build output, docs/assignment.pdf
├── .editorconfig                 C# and TS formatting and analyzer severities
├── docker-compose.yml            db, redis, setup, api, web; health checks; depends_on conditions
├── Directory.Build.props         net10.0, nullable, TreatWarningsAsErrors, analyzers
├── RequestsSystem.slnx           Solution with the four backend projects
├── .github/workflows/ci.yml      Build, format check, lint, backend and Angular tests
├── docs/
│   ├── assignment.pdf            Brief (never committed)
│   ├── questions.md              Questions and decisions
│   ├── plan.md                   This plan; actual hours added per task
│   ├── proposal.md               Original proposal (kept as input)
│   ├── performance.md            EXPLAIN output, timings, indexes, bottlenecks
│   └── ai-usage.md               AI usage log; manual checks only when confirmed
├── src/
│   ├── Api/
│   │   ├── Api.csproj
│   │   ├── Dockerfile            Multi-stage build; used by api and setup services
│   │   ├── Program.cs            Mode switch (serve/migrate/seed), DI wiring, pipeline
│   │   ├── appsettings.json      Non-secret defaults; logging levels
│   │   ├── Controllers/
│   │   │   ├── RequestsController.cs   List, details, history, status update, bulk
│   │   │   ├── AggregationsController.cs  GET /api/requests/aggregations
│   │   │   └── LookupsController.cs    Assignee and organization lists
│   │   ├── Errors/
│   │   │   ├── GlobalExceptionHandler.cs  IExceptionHandler → ProblemDetails (500, 400 from ValidationException)
│   │   │   └── ProblemResults.cs       Maps update outcomes to 404/409/422 ProblemDetails with `code`
│   │   ├── Users/
│   │   │   ├── ICurrentUser.cs         Who is acting (Q04)
│   │   │   └── HeaderCurrentUser.cs    Reads and validates X-User-Name
│   │   ├── Health/
│   │   │   └── HealthChecksSetup.cs    /health/live and /health/ready (DB + Redis)
│   │   └── Commands/
│   │       ├── MigrateCommand.cs       Applies EF migrations
│   │       └── SeedCommand.cs          Parses seed arguments, calls the seeder
│   ├── Core/
│   │   ├── Core.csproj           No EF Core reference
│   │   ├── Domain/
│   │   │   ├── RequestStatus.cs        Enum, values in workflow order
│   │   │   ├── RequestPriority.cs      Enum Low=1, Medium=2, High=3
│   │   │   └── StatusTransitions.cs    Allowed-transition table and check
│   │   ├── Requests/
│   │   │   ├── RequestListQuery.cs     Filter, search, sort, paging parameters
│   │   │   ├── RequestListQueryValidator.cs  All list/aggregation parameter rules
│   │   │   ├── RequestSortField.cs     Whitelisted sort fields
│   │   │   ├── RequestDateField.cs     createdAt / updatedAt
│   │   │   ├── RequestListItemDto.cs   Row returned by the list
│   │   │   ├── RequestDetailsDto.cs    Single request
│   │   │   ├── PagedResult.cs          Items, page, pageSize, totalCount
│   │   │   ├── StatusHistoryEntryDto.cs  History row
│   │   │   ├── RequestQueryService.cs  Validates, calls IRequestReader, uses cache for unfiltered summary
│   │   │   └── IRequestReader.cs       Read side implemented in Infrastructure
│   │   ├── Aggregations/
│   │   │   └── RequestSummaryDto.cs    By status, open by priority, top assignees
│   │   ├── StatusChanges/
│   │   │   ├── ChangeStatusCommand.cs  id, expectedVersion, newStatus, changedBy
│   │   │   ├── StatusChangeOutcome.cs  Updated / NotFound / Conflict / InvalidTransition + versions
│   │   │   ├── BulkStatusCommand.cs    newStatus + items
│   │   │   ├── BulkStatusResultDto.cs  Totals and per-item results
│   │   │   ├── BulkStatusValidator.cs  1–100 items, no duplicates, valid status
│   │   │   ├── StatusChangeService.cs  Shared single/bulk logic, cache invalidation after commit
│   │   │   └── IRequestStatusStore.cs  Current state + conditional update with history
│   │   ├── Caching/
│   │   │   └── SummaryCache.cs         Key, expiry, flags; get-or-create and remove
│   │   └── Validation/
│   │       └── ValidationException.cs  Field errors → 400
│   ├── Infrastructure/
│   │   ├── Infrastructure.csproj
│   │   ├── Persistence/
│   │   │   ├── RequestsDbContext.cs
│   │   │   ├── RequestEntity.cs        Table `requests`
│   │   │   ├── StatusHistoryEntity.cs  Table `request_status_history`
│   │   │   ├── RequestEntityConfiguration.cs   Columns, collation, indexes
│   │   │   ├── StatusHistoryEntityConfiguration.cs
│   │   │   └── Migrations/             Generated; pg_trgm extension, ICU collation, indexes
│   │   ├── Queries/
│   │   │   ├── RequestReader.cs        IRequestReader: list, details, history, aggregations, lookups
│   │   │   └── RequestQueryBuilder.cs  Shared filters/search/sort for list and aggregations
│   │   ├── StatusChanges/
│   │   │   └── RequestStatusStore.cs   ExecuteUpdate WHERE version, history insert, one transaction
│   │   ├── Seeding/
│   │   │   ├── RequestSeeder.cs        Reset/if-empty, binary COPY, ANALYZE
│   │   │   └── SeedDataGenerator.cs    Deterministic requests and matching history
│   │   └── DependencyInjection.cs      AddInfrastructure(): DbContext, reader, store, seeder
│   └── web/                      Angular 22 app
│       ├── Dockerfile            Build with node, serve with nginx
│       ├── nginx.conf            SPA fallback, /api proxy, health endpoint
│       ├── eslint.config.js      max-lines 250 (warn); no HttpClient import in *.component.ts
│       └── src/app/
│           ├── app.config.ts, app.routes.ts, app.ts   Bootstrap, providers, routes
│           ├── core/
│           │   ├── user-name.service.ts        Stores the chosen name (localStorage)
│           │   ├── user-name.interceptor.ts    Adds X-User-Name
│           │   ├── user-name-dialog.component.ts  Ask for the name once
│           │   └── problem-details.ts          Parse API errors (code, title, errors)
│           └── features/requests/
│               ├── models/                     request.ts, request-query.ts, summary.ts, bulk.ts, history.ts
│               ├── api/requests-api.service.ts  HTTP only
│               ├── state/requests-store.ts      Signals + RxJS: URL ⇄ query, debounce, switchMap, reloads
│               ├── state/requests-store.spec.ts *
│               └── components/
│                   ├── requests-page/          Container: wires store to children
│                   ├── filter-bar/             Search, status, priority, assignee, org, date field/range
│                   ├── request-table/          Sortable table, paginator, row selection, loading/empty/error
│                   ├── summary-panel/          Aggregations
│                   ├── status-dialog/          Change status; 409 message, reload, user decides
│                   ├── history-drawer/         History of one request
│                   └── bulk-status-dialog/     Target status + per-item results
└── tests/
    ├── Core.Tests/               *  StatusTransitions, validators (unit)
    ├── Api.IntegrationTests/     *  WebApplicationFactory + Testcontainers (Postgres, Redis)
    │   ├── TestAppFactory.cs         Starts containers, migrates, seeds a small known dataset
    │   ├── RequestListTests.cs       *
    │   ├── RequestListValidationTests.cs *
    │   ├── StatusUpdateTests.cs      *
    │   ├── ConcurrencyTests.cs       *
    │   ├── BulkStatusTests.cs        *
    │   ├── SummaryCacheTests.cs      *
    │   └── ErrorHandlingTests.cs     *
    └── Architecture.Tests/       *  Forbidden project/package references
```

CLAUDE.md names four backend projects (Api, Core, Infrastructure, Tests). I
split Tests into three test projects so unit tests run without Docker.
**If you want one Tests project, say so**; then the folders become
namespaces inside it.

Each Angular component folder holds `.ts`, `.html`, `.scss` and, where
listed in §8, a `.spec.ts`.

## 6. Tasks

Estimates are mine and may be wrong; actual hours are filled in as tasks
finish. "Proof" lists the tests or checks that close the task.

| ID | Task → deliverable | Brief | Depends on | Est. h | Actual |
|---|---|---|---|---|---|
| T1 | Analyse brief, decisions, plan → questions.md, plan.md, ai-usage.md, GitHub Issues | §9 | — | 3 | 4 |
| T2 | Skeleton, Compose, CI, checks → empty system builds, runs and passes checks | §10, §11, submission | T1 | 6 | 5 |
| T3 | Errors, validation, logging baseline → ProblemDetails everywhere | §2, §10 | T2 | 2 | 2 |
| T4 | Data model, migrations, indexes → schema applied by `setup` | §1, §3, §6 | T2 | 3 | 2 |
| T5 | Seeder → 100,000 reproducible requests with history | Data, §6 | T4 | 4 | 3 |
| T6 | List + details + history read API → tested contract | §1, §3 | T3, T4 | 6 | 4 |
| T7 | Aggregations + lookups → tested endpoints | §1 | T6 | 3 | 3 |
| T8 | Single status update + concurrency + audit | §2, §3 | T3, T4 | 6 | 4 |
| T9 | Bulk status update | §4 | T8 | 3 | 2 |
| T10 | Summary cache with Redis + invalidation | §7 | T7, T8 | 4 | 3 |
| T11 | Angular list, filters, search, sort, paging, summary | §5 | T7 | 10 | 8 |
| T12 | Angular status change, 409, history, bulk | §5 | T9, T11 | 7 | 3 |
| T13 | Measure and tune → docs/performance.md | §6 | T5, T7, T8 | 4 | 2 |
| T14 | Docs, clean-clone check, submission | §11, submission | all | 4 | 3 |
| | **Total** | | | **65** | **48** |

**On GitHub:** [Project board](https://github.com/users/Avz-s/projects/1)
(status, estimate and actual hours per task). Each task is an Issue with
acceptance criteria and "blocked by" links for the dependencies above:
[T1 #13](https://github.com/Avz-s/requests-system/issues/13) ·
[T2 #1](https://github.com/Avz-s/requests-system/issues/1) ·
[T3 #2](https://github.com/Avz-s/requests-system/issues/2) ·
[T4 #3](https://github.com/Avz-s/requests-system/issues/3) ·
[T5 #4](https://github.com/Avz-s/requests-system/issues/4) ·
[T6 #5](https://github.com/Avz-s/requests-system/issues/5) ·
[T7 #6](https://github.com/Avz-s/requests-system/issues/6) ·
[T8 #7](https://github.com/Avz-s/requests-system/issues/7) ·
[T9 #8](https://github.com/Avz-s/requests-system/issues/8) ·
[T10 #9](https://github.com/Avz-s/requests-system/issues/9) ·
[T11 #10](https://github.com/Avz-s/requests-system/issues/10) ·
[T12 #11](https://github.com/Avz-s/requests-system/issues/11) ·
[T13 #12](https://github.com/Avz-s/requests-system/issues/12) ·
[T14 #14](https://github.com/Avz-s/requests-system/issues/14).
Issue numbers do not match task IDs because T1 and T14 were created last.

Order: T1 → T2 → T3 → T4 → T5 → T6 → T7 → T8 → T9 → T10 → T11 → T12 → T13
→ T14. T11 can start once T7's API contract is fixed. I stop after each task
for your review (CLAUDE.md).

### T1 · Analysis and plan
- Done so far: questions.md. This task finishes with your approval of this
  plan, creating docs/ai-usage.md, and (after you approve publishing)
  creating GitHub Issues and a Project board mirroring §6.
- Proof: approved plan; issue links listed here.

### T2 · Skeleton, Compose, CI, checks

**Status: done (2026-12-01), reviewed and closed.** Verified: Windows
build (0 warnings), `dotnet format --verify-no-changes`, 5 backend tests in
WSL (3 architecture, 2 integration on PostgreSQL 18), Angular lint / test /
production build, lint rule blocks HttpClient outside API services, a
clean-state `docker compose up --build --wait` with all four services
healthy, and the smoke checks from the CI `compose` job. First CI run on GitHub passed all three jobs
(run 46678825994).

Deviations from the original T2 description:
- `setup` service moves to T4 (there are no migrations to run yet).
- `Core.Tests` is created in T4: a test project with zero tests fails the
  run (exit code 8), and a placeholder test would prove nothing.
- Readiness checks the database only; the Redis check is added in T10.
- xunit v3 runs on Microsoft.Testing.Platform (`global.json`), so
  `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` were dropped.
- Package versions are the 10.0.x line (11.x targets .NET 11).
- Added files not in §5: `global.json`, `Directory.Packages.props` (central
  versions), `.gitattributes` (LF), `.dockerignore` files,
  `Api/Health/DatabaseHealthCheck.cs`, `Infrastructure/DependencyInjection.cs`
  (planned, now holds the NpgsqlDataSource), `README.md` stub.
- Proof uses `/health/ready` on the API and a 404 ProblemDetails through
  the nginx `/api` proxy, instead of an Angular page calling the API.

Original description:
- Solution with Api, Core, Infrastructure and test projects; Angular app.
- Directory.Build.props (warnings as errors, nullable), .editorconfig.
- Dockerfiles; docker-compose.yml: `db` (pg_isready), `redis` (redis-cli
  ping), `setup` (one-shot), `api` (/health/ready), `web` (nginx); depends_on
  with `service_healthy` / `service_completed_successfully`.
- .env.example; .gitignore excludes .env and docs/assignment.pdf.
- ESLint rules; architecture tests (Core does not reference EF Core,
  Infrastructure, Api; Infrastructure does not reference Api).
- CI: dotnet build, `dotnet format --verify-no-changes`, unit +
  architecture + integration tests, `ng lint`, `ng test`, `ng build`.
- Proof: `docker compose up --build` from a clean clone shows an empty
  Angular page calling /api/health; CI green; architecture tests pass.

### T3 · Errors, validation, logging

**Status: done (2026-12-01), reviewed.** Verified: Windows
build (0 warnings), format check, 9 backend tests in WSL (3 architecture,
6 integration: 5 error-handling + 1 health).

What was built:
- `Core/Validation/ValidationException.cs`: field → messages.
- `Api/Errors/GlobalExceptionHandler.cs`: ValidationException → 400
  with `errors`; anything else → 500 "An unexpected error occurred." with
  no message, type or stack trace. Logs once (the framework middleware
  stays quiet for handled exceptions; a test checks this).
- `Api/Errors/ProblemDetailsSetup.cs` + `ErrorCodes.cs`: every ProblemDetails
  (handler, automatic model-binding 400, routing 404/405) gets `code` and
  `traceId`. T8 sets specific codes (e.g. version conflict) explicitly.
- `Api/Logging/RequestLoggingMiddleware.cs` (not in §5's tree): one line
  per request with method, **route template**, status and duration; never
  the raw path or query string. Framework request logs stay at Warning
  because they print the full URL. Npgsql's error detail (row values) stays
  off by default.

Tests (`ErrorHandlingTests`): 500 shape without internals and logged once;
400 from ValidationException with field errors; 400 from model binding with
`code`; 404 with `code`; logs contain the route template but never a query
value. Test-only endpoints live in the test project (`TestSupport/`). The
integration tests now share one PostgreSQL container per run (xunit
assembly fixture).

Not covered: client-aborted requests. ASP.NET Core already ends those
with 499 and a Debug log, so no custom code was added.

Original description:
- GlobalExceptionHandler, ValidationException → 400 with field errors;
  unknown → 500 without internals; `code` extension on every problem.
- Logging rule: log request ids, outcomes, counts and durations; never
  names, search text, titles or connection strings.
- Proof: ErrorHandlingTests (400 shape, 500 shape without stack trace).

### T4 · Data model, migrations, indexes
- Tables per Q05/Q16; `pg_trgm` extension; ICU collation on title.
- Starting indexes (kept only if EXPLAIN in T13 shows them used):
  `(created_at, id)`, `(updated_at, id)`, `(priority, id)`, `(status,
  created_at, id)`, `(assigned_to, created_at, id)`, `(organization_name,
  created_at, id)`, `(title, id)`, GIN trigram on `title` and
  `organization_name`, history `(request_id, changed_at, id)`.
- `setup` runs migrations automatically.
- Proof: migration applies on an empty DB in Compose and in tests.

**Status: done (2026-12-01), reviewed.** Verified: Windows
build (0 warnings), format check, 36 backend tests in WSL (19 Core unit,
3 architecture, 14 integration), clean-state `docker compose up --build
--wait`: `setup` exits 0 after applying the migration, then api/web become
healthy; a second `setup` run applies nothing.

What was built:
- Core: `RequestStatus` (workflow order 1–4), `RequestPriority` (1–3), and
  `StatusTransitions` with unit tests for all 16 pairs. **Moved here from
  T8** because the T5 seeder needs the rules to build valid history.
- Infrastructure: entities, configurations, `RequestsDbContext`, migration
  `InitialSchema`, `DesignTimeDbContextFactory` (migrations need no running
  API). Lengths: title and organization 200, assignee/changed_by 100. Check
  constraints on status, priority, version; history FK is Restrict.
- Api: `migrate` mode (`Commands/MigrateCommand.cs`); Compose `setup`
  service; API `depends_on: setup: service_completed_successfully`.
- `Microsoft.EntityFrameworkCore.Design` sits in Infrastructure (where the
  migrations are), not Api. `dotnet-ef` 10.0.15 is a local tool
  (`dotnet-tools.json`; `dotnet tool restore`).
- Compose connection strings set `GSS Encryption Mode=Disable`: Npgsql
  otherwise tries Kerberos and the Alpine image logs a missing-library error.

Findings:
- The trigram indexes work with the ICU title collation, for Hebrew and for
  case-insensitive Latin (SchemaTests prove the planner uses them).
- **Rows inserted after a GIN index is built wait in its pending list, and
  the planner then prefers a full scan; ANALYZE does not flush it.** The T5
  seeder must flush it (`gin_clean_pending_list` or VACUUM) after loading.
- On a brand-new database EF logs one failed SELECT on
  `__EFMigrationsHistory` before creating it. Expected; documented in
  MigrateCommand.

### T5 · Seeder
- Per §3.8. `--if-empty` used by `setup`; `--reset` truncates both tables.
- After COPY: flush the GIN pending lists, then ANALYZE (finding from T4).

**Status: done (2026-12-01), reviewed.** Verified: Windows
build (0 warnings), format check, 58 backend tests in WSL, and a clean
`docker compose up --build`.

Measured on this machine (WSL2, Docker 29.10):
- `up --build` from a clean state: exit 0 after 70 s (includes builds).
- `setup` seeded 100,000 requests and 289,234 history rows in 17.1 s.
- Status: New 20,087 · InProgress 30,076 · Waiting 14,705 · Completed
  35,132; unassigned 9,894; Hebrew titles 20,121.
- Created 2024-12-01 to 2026-11-30 23:57 UTC; 1,005 requests in the last
  7 days before the reference date.
- Second start: seeding skipped. `seed --reset` after changing a row: 17.4 s,
  and the md5 of all request rows was identical before and after
  (`9929c694…`).
- Search for a rare term on 100,000 rows uses `ix_requests_title_trgm`.

What was built:
- `Infrastructure/Seeding/`: `SeedVocabulary` (English and Hebrew word
  lists, 40 handlers), `SeedDataGenerator` (fixed seed 20260101, reference
  date 2026-12-01 UTC, Zipf-skewed organizations and handlers, history
  following `StatusTransitions`, whole-second timestamps), `RequestSeeder`
  (one transaction: optional TRUNCATE, binary COPY with explicit ids, move the
  identity sequence; then flush every GIN pending list and ANALYZE),
  `SeedData`, `SeedOutcome`.
- `Api/Commands/SeedCommand.cs`: `seed [--count N] [--reset | --if-empty]`;
  applies migrations first; invalid arguments exit with code 2.
- Compose `setup` now runs `seed --if-empty`.

Tests: generator determinism, valid history chains (order, transitions,
version, UpdatedAt), distributions, column limits; argument parsing; seeder
against its own database (counts, identity continues, skip when not empty,
reset reproduces the same checksum, trigram index used right after seeding).
The last test was checked by temporarily removing the flush: it then fails
with a sequential scan.

Notes:
- The generator builds all rows in memory before COPY (about 100,000 +
  290,000 small objects). This is the one-off seeding tool, not a request
  path; the "never load all requests" rule applies to the API.
- The data ends on the fixed date 2026-12-01 (changed from 2026-01-01 at
  review, so "recent" date filters return data in the demo). It stays fixed,
  not "now", so the data is identical on every run (Q06). It must not be later
  than the real date when the system runs, or a real status change could look
  older than the seeded history.
- A reset while the API runs locks the tables for a few seconds. The cached
  summary (T10) may show old totals for up to its expiry after a reset.
- Proof: integration test seeds a small count twice with the same seed and
  gets identical rows; every history chain follows StatusTransitions and ends
  at the current status. Manual: count = 100,000 after `compose up`
  (command and output recorded).

### T6 · List, details, history API
- `GET /api/requests` with Q11–Q14 parameters; `GET /api/requests/{id}`;
  `GET /api/requests/{id}/history`. `AsNoTracking`, projection to DTOs,
  CancellationToken passed through, LIKE wildcards escaped.
- OpenAPI + Swagger UI (requested 2026-12-01): document at
  `/openapi/v1.json`, UI at `/swagger` on the API (http://localhost:5080/swagger).
  Enabled by an `OpenApi:Enabled` setting that Compose turns on; enums shown
  as strings; ProblemDetails responses (400/404/409/422) declared per
  endpoint. T8–T9 add their endpoints to it.
- Proof (Swagger): integration test that `/openapi/v1.json` returns 200 and
  lists the request endpoints; manual check of the UI in Compose.
- Proof: RequestListTests (combined filters, each sort field both
  directions, stable paging with ties, Hebrew search, unassigned filter,
  updatedAt range); RequestListValidationTests (page size 0/101, unknown
  sort, dateFrom >= dateTo, 2-char search, bad enum → 400); 404 on details.

**Status: done (2026-12-01), reviewed.** Verified: Windows
build (0 warnings), format check, 128 backend tests in WSL, and a Compose
run on 100,000 rows through nginx (list, filters, Hebrew search, date range,
details, history, 404, 400) plus `/openapi/v1.json` and `/swagger` on port
5080. Response times from that run are single cold requests, not
measurements; T13 measures.

API contract (`GET /api/requests`):
`status` and `priority` (repeatable), `assignedTo` (exact), `unassigned=true`,
`organizationName` (exact), `dateField=createdAt|updatedAt`, `dateFrom`
(inclusive), `dateTo` (exclusive), `search` (3–100 chars), `sortBy=createdAt|
updatedAt|priority|status|title`, `sortDir=asc|desc` (default createdAt
desc), `page` (1–1,000,000), `pageSize` (1–100, default 25). Response:
`{ items, page, pageSize, totalCount, totalPages }`. Enums are names.

What was built:
- Core: `RequestListQuery` (raw query string) → `RequestListQueryValidator`
  → `RequestListCriteria` (validated; the only input SQL sees). Dates
  without an offset are read as UTC; blank text means "not set"; all errors
  are reported together under the parameter names.
- Core: `RequestDto` (one DTO for list and details, instead of the two in
  §5, because the fields are identical), `PagedResult<T>`,
  `StatusHistoryEntryDto`, `IRequestReader`, `RequestQueryService`.
- Infrastructure: `RequestQueryBuilder` (filters, escaped ILIKE search,
  sort + id tie-breaker; T7 reuses the filters) and `RequestReader` (count,
  then OFFSET/LIMIT page projected to DTOs; skips the page query when the
  page is past the end; history checks existence only when empty).
- Api: `RequestsController` (HTTP only), `OpenApi/OpenApiSetup.cs`
  (`OpenApi:Enabled`, on in Compose), JSON enums as names and camelCase error
  keys for both MVC and ProblemDetails output.
- New dependencies, as approved: Microsoft.AspNetCore.OpenApi 10.0.15,
  Swashbuckle.AspNetCore.SwaggerUI 10.3.1.

Tests: the shared test database now holds 2,000 generated rows and tests
compute expected results in memory from the same data (combined filters,
updatedAt range, unassigned/assignee, search in English, Hebrew and
organization names, literal wildcards, every sort field both ways, title
order vs the database collation, paging through ties, page past the end);
HTTP 400 for 13 invalid inputs; details, history, 404s; OpenAPI and Swagger.
Core.Tests cover every validator rule. Tests that write data (T8+) must use
their own rows or database.

### T7 · Aggregations and lookups
- `GET /api/requests/aggregations` (same filters), lookups.
- Proof: tests compare results with counts computed from the known test
  dataset, filtered and unfiltered.

**Status: done (2026-12-01), reviewed.** Verified: Windows
build (0 warnings), format check, 136 backend tests in WSL, and a Compose
run on 100,000 rows: the unfiltered summary equals the T5 counts (New
20,087 · InProgress 30,076 · Waiting 14,705 · Completed 35,132); filters,
Hebrew search and 400 work; 40 handlers, 300 organizations.

API contract:
- `GET /api/requests/aggregations` takes the list's filters and search (no
  sorting or paging) and returns `{ total, byStatus: [{status, count}],
  openByPriority: [{priority, count}], topAssigneesByOpen: [{assignedTo,
  openCount}] }`. Every status (workflow order) and priority (Low → High)
  is listed, with 0 when empty. Open = not Completed. Top 10, ties by name.
- `GET /api/lookups/assignees` and `/api/lookups/organizations`: distinct
  values, sorted, for the filter dropdowns.

What was built:
- Core: `RequestFilterQuery` (filters + search) split out of
  `RequestListQuery` (which adds sort and paging), so Swagger shows only
  filters on the aggregations; the validator has `Validate` and
  `ValidateFilters` sharing one set of filter rules. `Aggregations/`:
  `RequestSummaryDto`, `StatusCountDto`, `PriorityCountDto`,
  `AssigneeCountDto`.
- Infrastructure: `RequestReader.GetSummaryAsync` (three GROUP BY queries
  over the same `RequestQueryBuilder.ApplyFilters` as the list), lookups
  with SELECT DISTINCT.
- Api: `AggregationsController`, `LookupsController`.

Found during the Compose check: the first version returned dictionaries,
and the camelCase key policy (added in T6 for error keys) turned
`InProgress` into `inProgress`, unlike every other enum in the API. Changed
to lists of `{status, count}`; a test now checks the raw JSON.

Tests: unfiltered and filtered summaries against in-memory counts (top 10
compared by counts so ties cannot make it flaky), zero results, 400, JSON
shape and order; lookups as distinct sets; OpenAPI lists the new paths and
the aggregations show filters but not paging.

### T8 · Single status update, concurrency, audit
- `PATCH /api/requests/{id}/status` `{ newStatus, expectedVersion }`,
  algorithm §3.6, `ICurrentUser`.
- Proof: Core.Tests for every transition pair (allowed and rejected);
  StatusUpdateTests (200 with new version and UpdatedAt; 404; 409 stale;
  422 disallowed; 400 missing header or bad status; history row written);
  ConcurrencyTests: two parallel updates with the same version → exactly one
  200, one 409, one new history row, version +1.

**Status: done (2026-12-01), reviewed.** Verified: Windows
build (0 warnings), format check, 171 backend tests in WSL; the 3
concurrency tests passed 5 more runs in a row; Compose run through nginx
(200, 409, 422, 400, Hebrew name stored in history, OpenAPI shows the PATCH
and the header, logs carry no names).

API contract: `PATCH /api/requests/{id}/status`, body `{ newStatus,
expectedVersion }`, header `X-User-Name` (percent-encoded UTF-8, Q25).
- 200: the updated request (new version, updatedAt equal to the stored value).
- 400 `validation_failed`: missing/invalid header, newStatus or
  expectedVersion (keys `X-User-Name`, `newStatus`, `expectedVersion`).
- 404 `not_found`.
- 409 `version_conflict` with `currentStatus`, `currentVersion`,
  `allowedTargets`; nothing written.
- 422 `invalid_transition` (also for the same status) with the same fields.

What was built:
- Core `StatusChanges/`: `ChangeStatusRequest` (body; nullable so missing
  fields are errors), `ChangeStatusCommand`, `StatusChangeOutcome` +
  `StatusChangeOutcomeKind` (also the per-item result for T9),
  `IRequestStatusStore`, `StatusChangeService` (validate → exists → version
  → transition → conditional write; `ApplyAsync` is what T9 reuses; times
  trimmed to microseconds; `TimeProvider` injected).
- Infrastructure `RequestStatusStore`: one transaction with
  `ExecuteUpdate ... WHERE id = @id AND version = @expected` (status,
  updated_at, version + 1), then the history insert; 0 rows → null; the
  commit uses `CancellationToken.None` once both writes succeeded.
- Api: `Users/ICurrentUser` + `HeaderCurrentUser` (strict percent-decoding,
  1–100 characters, read only by write endpoints), `Errors/ProblemResults`
  (outcome → 200/404/409/422), new error codes, PATCH action, outcome log
  with request id only. `TimeProvider.System` registered.
- New question Q25 (non-ASCII names in a header) asked and answered before
  the header code was written.

Found by the tests: `Uri.UnescapeDataString` keeps invalid UTF-8 such as
`%FF%FE` as literal text, so a garbled name was accepted (409 instead of
400). Replaced with a strict decoder.

Tests:
- Core.Tests `StatusChangeServiceTests` (fakes): each outcome, the order of
  checks (version before transition), lost race → Conflict, validation
  before any read.
- `StatusUpdateTests` (each test on its own database via
  `TestSupport/WritableApp`): success with response = stored row and one
  history row; Hebrew name; 409; 422 ×3 with allowedTargets; 404; 400 ×10
  with nothing written; no user name in logs; a failing history insert rolls
  back the update; the store refuses a stale version on its own.
- `ConcurrencyTests`: 10 races of two clients (one 200, one 409, one history
  row, winner's status stored), 10 clients on one request (one 200, nine 409,
  one history row), and two writers at the store level that both skip the
  early check (one succeeds).
- Note: the PATCH action declares the header as a parameter only so OpenAPI
  documents it; `ICurrentUser` does the decoding and validation.

### T9 · Bulk status update
- `POST /api/requests/bulk-status`; rules from Q03; per-item results with
  current/new version.
- Proof: BulkStatusTests (mixed valid, missing, stale, disallowed in one call
  with correct totals and history only for updated items; empty / 101 items /
  duplicate ids → 400).

**Status: done (2026-12-02), reviewed.** Verified: Windows build
(0 warnings), format check, 189 backend tests in WSL; BulkStatusTests passed
5 more runs in a row; disabling the duplicate-id check made one unit and one
integration test fail (then restored); Compose run through nginx on 100,000
rows (mixed call → 1/1/1/1 with 200, repeat → first item now a conflict,
duplicate ids and missing header → 400, Hebrew name in history, OpenAPI
lists the path, logs carry counts only).

API contract: `POST /api/requests/bulk-status`, body `{ newStatus, items:
[{ id, expectedVersion }] }`, header `X-User-Name` (as in T8).
- 200 whenever the body is valid, even if no item changed (partial success,
  Q03; 200 rather than 207 Multi-Status, confirmed by you in review): `{ total, updated, notFound, conflicts, invalidTransitions, items }`.
  `items` keeps the order sent; each is `{ requestId, kind, request,
  allowedTargets }` where `kind` is Updated / NotFound / Conflict /
  InvalidTransition and `request` is the request as it is now (after the
  change, or the current state that blocked it; null for NotFound).
- 400 `validation_failed`, nothing read or written: missing/invalid header
  or newStatus; 0 or more than 100 items; a repeated id (`items`); a missing
  or invalid id or expectedVersion (`items[i].id`, `items[i].expectedVersion`).

What was built:
- Core `StatusChanges/`: `BulkStatusRequest`, `BulkStatusItem` (nullable
  fields so a missing one is a 400), `BulkStatusResultDto` (totals + the
  existing `StatusChangeOutcome` per item). `StatusChangeService` gained
  `ChangeStatusBulkAsync`: validate the whole body, then call the same
  private `ApplyAsync` as the single change for each item, in order. Each
  item therefore gets the same checks and its own transaction; one failure
  does not stop or undo the others. Validation helpers are now shared by
  single and bulk.
- Api: `POST bulk-status` action (HTTP only) and a log line with counts.
- Deviation from the file tree: no `BulkStatusCommand` or
  `BulkStatusValidator`; the service takes the body and the user name, and
  validates like the single change does. Fewer files, same rules.
  Confirmed by you in review.
- Items run one after another, not in parallel: a scope has one DbContext,
  and 100 short updates are fast. If the client cancels midway, items already
  committed stay committed (each is its own transaction, per Q03).

Tests:
- Core.Tests `BulkStatusChangeTests`: five mixed items (final status,
  allowed, missing, stale, lost race) give outcomes in order, correct totals,
  and only two writes; 12 invalid bodies → ValidationException with no read
  or write; exactly 100 items accepted. The fakes moved to `Fakes/` and are
  shared with `StatusChangeServiceTests`.
- `BulkStatusTests`: mixed call (Hebrew name stored, one history row, others
  unchanged, wire format, counts logged without the name); 100 items all
  updated; 10 invalid inputs → 400 with the right field and nothing written;
  bulk racing a single PATCH on the same request 10 times → exactly one
  winner and one history row each time.
- `OpenApiTests` now also checks the status and bulk paths.

### T10 · Summary cache with Redis
- SummaryCache via HybridCache: 60 s expiry, local copy off for this key,
  removal after a successful commit (single, or once per bulk batch).
- Proof: SummaryCacheTests: (a) summary changes after an update; (b) two API
  instances sharing one Redis: update on instance A, instance B returns fresh
  totals; (c) Redis stopped → summary still served from the DB, warning
  logged. If HybridCache does not tolerate a Redis outage on its own, I will
  stop and ask before adding any wrapper.

**Status: done (2026-12-02), reviewed.** Verified: Windows build
(0 warnings), format check, 210 backend tests in WSL; SummaryCacheTests
passed 5 more runs in a row; turning the local copy back on failed 3 tests,
and skipping the removal after a single change failed 4 (both restored);
Compose check on 100,000 rows (numbers below).

Stopped once, as planned: the outage test showed HybridCache serves the
summary from the database when Redis is down, but `RemoveAsync` throws, so a
committed change returned 500, and each Redis call waited 5 s. Asked Q26;
answer: catch removal errors with a warning, 1 s Redis timeouts.

What was built:
- Core `Caching/SummaryCache`: key `summary:unfiltered:v1`, 60 s expiry,
  `DisableLocalCache` (every instance reads Redis). `RemoveAsync` never
  throws and is not cancellable; a failure is a warning (Q26).
  Core now references `Microsoft.Extensions.Caching.Hybrid` (approved for
  Core in §4).
- `RequestListCriteria.HasNoFilters`; `RequestQueryService` caches only the
  unfiltered summary (blank text filters count as none).
- `StatusChangeService` removes the entry after a committed change: once per
  single change, once per bulk call if any item changed (in a `finally`, so a
  bulk call stopped midway still removes it for the items already saved).
- Api `Caching/CachingSetup`: HybridCache + Redis (`ConnectionStrings:Redis`,
  key prefix `Redis:InstanceName`, default `requests:`), connect and command
  timeouts 1 s, `AbortOnConnectFail = false`. `Health/RedisHealthCheck` in
  `/health/ready` as Degraded: 200 with body "Degraded" while Redis is down,
  so the instance stays in service.
- Compose: API gets the Redis connection string; Redis runs with persistence
  off (found in the Compose check: a restarted Redis reloaded the old entry
  from its snapshot and served totals that missed a change made during the
  outage, until expiry). As a pure cache it now restarts empty.

Known limits (documented in the README):
- HybridCache logs its own Redis read/write failures at Error level, not
  Warning; only the removal warning is ours.
- If Redis is unreachable for one instance but not for others (a network
  split), a missed removal can leave a stale entry for up to 60 s.
- `seed --reset` does not touch the cache: totals can be old for up to 60 s.

Compose check (WSL2 on this machine, one run each, not a benchmark):
- Summary: first read 1.15–1.94 s (database), cached 7–19 ms; filtered
  (never cached) 0.19–0.39 s. Redis key TTL 58 s right after caching.
- PATCH → key removed (exists = 0) → next read shows the new count.
- Redis stopped: summary 200 in 1.3–1.9 s with correct counts; PATCH 200 in
  1.87 s; warning logged; `/health/ready` 200 "Degraded".
- Redis started again: first summary fresh (matched the database).

Tests:
- Core.Tests `SummaryCacheRulesTests` (FakeHybridCache): unfiltered loaded
  once with 60 s and DisableLocalCache; 8 filtered cases never cached; one
  removal per successful single change, none for 404/409/422/lost race; one
  per bulk call; none for a bulk call with no change; removal after a
  cancelled bulk call; a failing removal does not fail the change.
- `SummaryCacheTests` (real Redis): (a) entry in Redis with TTL ≤ 60 s, a
  SQL change is not seen until a PATCH removes the entry, filtered summary
  is live; (b) two API hosts on one Redis: B caches, A reads B's entry, A
  changes a status, B's next read is fresh; (c) own Redis container stopped
  mid-test: summary from the database, PATCH 200, ready = Degraded, warning
  logged.
- Test hosts now get a Redis container (shared, with a key prefix per
  database).

### T11 · Angular list, filters, summary
- Store with signals; URL query params as source of truth; search debounced
  300 ms, other filters immediate; `switchMap` with `catchError` inside;
  page reset on filter change; loading/empty/error with retry; summary panel.
- Proof: specs: newer search cancels the older request; debounce; error
  does not end the stream; filter change resets page. Lint passes (no
  HttpClient in components).

**Status: done (2026-12-02), reviewed.** Verified: `ng lint` clean
(including template accessibility rules), 17 Angular tests, production build
(initial 307 kB, the page itself a 524 kB lazy chunk; within budget); Compose
on 100,000 rows: nginx serves the app and a deep link with query parameters,
and every API call the UI makes returns 200 through nginx (list with repeated
status, priority, paging and sorting; Hebrew search, 3,328 matches; unassigned
+ updatedAt range; summary unfiltered and filtered; both lookups).
**Not verified by me:** how the page looks and behaves in a browser. I have
no browser here; the walkthrough is yours (and recorded only after you
confirm it).

What was built (`src/web/src/app`):
- `features/requests/models/`: `request.ts` (types, status labels),
  `summary.ts`, `request-query.ts` (query type; URL ⇄ query parsing that
  falls back to defaults for invalid values; only non-default values go to
  the URL and the API).
- `api/requests-api.service.ts`: the only file using HttpClient (list,
  summary, lookups).
- `state/requests-store.ts`: URL query parameters are the source of truth
  (back button, reload and shared links work); search waits for a 300 ms
  pause, and 1–2 characters are ignored (Q12) with a hint; other filters
  apply at once; any filter, search or sort change goes to page 1;
  `switchMap` + `catchError` inside; previous data stays visible (dimmed)
  while the next page loads; the summary reloads only when filters change;
  `reload()` for retry (and for T12 after changes).
- Components: `requests-page` (container, provides the store), `filter-bar`
  (search, status, priority, handler incl. "Unassigned", organization
  autocomplete over the lookup list, date field and From/To pickers, clear),
  `request-table` (Material table, server-side sort and paginator 25/50/100,
  loading / empty / error with retry / past-the-end page), `summary-panel`
  (the three summaries, "for the current filters" or "of all requests").
- `core/problem-details.ts`: one readable message from an API error.
- Material theme with the system font (nothing loaded from the internet);
  `dir="auto"` on titles, organizations and names (Q20); dates shown in UTC.
- Dev only: `proxy.conf.json` so `ng serve` reaches the API on :5080.

Choices inside the decided rules:
- The "To" date picker shows the last included day; the store sends the
  next day as the exclusive `dateTo` (Q11a). Both pickers are labelled UTC.
- Organization filter: autocomplete from the lookup list; the filter
  applies when a name is chosen (exact match, Q05) and clears when the box
  is emptied.

Deviations from the file tree: component files use the Angular 22 naming
(`request-table.ts`, not `request-table.component.ts`). The user-name
service, interceptor and dialog move to T12: only status changes need them.

Tests:
- `requests-store.spec.ts` (9): URL → calls; debounce (one call after the
  pause); a newer search cancels the older call and a late answer is
  ignored; 1–2 characters ignored, empty clears; error state, then the next
  change still loads; retry; page 1 after filter, sort and search; summary
  not reloaded on sort or paging; clear keeps sort and page size.
- `request-table.spec.ts` (5): loading (progress bar, dimmed rows,
  aria-busy), rows (Hebrew with `dir="auto"`, UTC dates, "Unassigned"),
  empty with clear, error with retry, header click asks the server to sort.
- `requests-api.service.spec.ts` (2): only non-default parameters, repeated
  keys for lists; the unfiltered summary is sent without parameters (the
  cached case).

**Design review round (2026-12-02, during T11 review).** You saw the page
and reported the missing filter labels (Material hides them at density -2;
the filter bar now uses -1). Then, at your request, `PRODUCT.md` (product
context for design work) and an Impeccable design critique of the page: 27/40,
29 findings (saved in `.impeccable/critique/`). You chose to fix all 29, and
approved the clickable summary, the compact summary strip and the quieter
header. Changes:
- Correctness: the Organization field says when typed text is not applied
  and applies an exact name (any case) on Enter or leaving the field; "Clear
  filters" also empties text that was never applied; a typed date that does
  not parse keeps the filter and says so; the paginator never shows a range
  past the total and uses thousands separators; a failed reload keeps the
  last rows (dimmed) under the error; failed lookups are reported; 5xx
  errors get a plain message; a URL with values the page cannot apply (e.g.
  `search=ab`) is rewritten with `replaceUrl`; each new result is announced
  to screen readers.
- Layout: one compact summary strip (Total, Open, each status) that keeps its
  size while loading; details (open by priority, top handlers) behind "Show
  details", remembered per browser; every count filters the table when
  selected. One date-range field ("Between (UTC)", both days included) kept
  with its Created/Updated choice; the filters fit one row at 1440 px and wrap
  as whole groups; on a phone they fold behind a "Filters (n)" button. The
  page scrolls (no inner scroll box): the header row sticks to the top and the
  paginator, with a "Page n of N" box, to the bottom. A result line above the
  table ("6,961 requests, newest created first") leaves room for the T12
  bulk bar. Quiet header (room for the T12 user name).
- Detail: Hebrew keeps the column's left edge (`dir="auto"` on an inner span);
  long organizations and handler names are cut with "…" and a tooltip;
  status shown as name plus a coloured dot (four distinct colours); High
  priority in bold; sortable headers show a faint arrow at rest; the empty
  state names the search and can clear only the search; one error pattern
  for the summary and the table.
- Checked by screenshots of the Compose app (1440, 1280 and 390 px wide;
  default, filtered, empty and past-the-end views). Tests now 31: store +4
  (error keeps the last page; URL rewrite; clear and clear search; failed
  lookup), table +4 (rows kept under an error; empty state with the search;
  page jump; paginator label), `summary-panel.spec.ts` (3), `filter-bar.spec.ts`
  (3). Build: initial 311 kB, the page chunk 556 kB.

### T12 · Angular status, conflict, history, bulk
- Status dialog shows only allowed targets; row disabled while saving; on
  409 explain, reload the row, let the user decide; never auto-retry.
  History drawer. Bulk dialog with per-item results; summary reloads after
  changes.
- Proof: specs for 409 handling and bulk result display; manual walkthrough
  in Compose (recorded only after you confirm it).

**Status: done (2026-12-02), reviewed.** New decisions before coding:
Q27 (bulk selection on the current page only, cleared on any query change
and after a bulk change) and Q28 (offer every status at least one selected
row can move to; warn how many cannot; send them anyway; the result shows
them as not allowed). Verified: `ng lint` clean; 44 Angular tests; build
(initial 410 kB, page chunk 399 kB, within budget); screenshots of the Compose
app at 1440 and 1280 px (all ten columns fit); through nginx on 100,000 rows:
PATCH 200, the same PATCH with the old version 409 with `version_conflict`,
`currentStatus` and `currentVersion`, the Hebrew name stored in the history,
bulk of 3 New + 1 Completed → 200 with 3 Updated and 1 InvalidTransition,
PATCH without a name 400 (data reset with `seed --reset` afterwards).
Browser walkthrough by me with the Playwright MCP (Compose, 100,000 rows):
status change with the name prompt (Hebrew name; confirmation; list and
summary reloaded); a 409 forced from two tabs (the dialog explained it,
showed the new status and its one allowed move, nothing retried; closing
reloaded the table); history panel (newest first, who and when); bulk of 2
Waiting + 2 Completed to In progress (warning "2 of 4 cannot move", result
"2 of 4 updated. 2 not allowed" with a line per request; closing cleared the
selection and reloaded). It found two bugs, both fixed and rechecked in the
browser: the name field's label was hidden in dialogs (density -2; dialogs now
use -1 like the filter bar), and nginx sent `index.html` without
`Cache-Control`, so the browser kept an old copy after a rebuild and loaded old
styles (now `no-cache` for `index.html`; hashed bundles unchanged). Data reset
afterwards. You confirmed your own walkthrough of these flows (2026-12-02).

What was built (`src/web/src/app`):
- `core/user-name/`: `user-name.service.ts` (the name, kept in
  localStorage; `require()` asks once), `user-name-dialog.ts` ("not a
  login"), `user-name.interceptor.ts` (adds `X-User-Name`, percent-encoded
  UTF-8 per Q25, to non-GET API calls). The header shows the name with
  "Change name". The dialog code and MatDialog load on first use, which keeps
  the first download within budget.
- `models/status-change.ts`: allowed transitions mirrored from Q02 (the API
  still decides), history, outcome and bulk types.
- API service: `get`, `history`, `changeStatus` (PATCH), `bulkStatus`.
- `status-dialog`: offers only the allowed moves; saves with the version the
  row showed; on 409 it says someone else changed the request, reloads it
  (GET), shows the new status and choices, and waits for the user (never
  retries); 422 likewise; 404 says it no longer exists; closing after any of
  these reloads the table. Saving is disabled while a call runs.
- `history-drawer`: a panel on the right, newest change first, with who and
  when (UTC), empty and error-with-retry states.
- `bulk-status-dialog`: Q28 choices and warning; sends every selected row
  with its version; shows totals and one line per request ("Updated to …",
  "someone else changed it first (now …)", "Not allowed from …", "no longer
  exists").
- Table: a checkbox column (select all on the page), the status of an open
  request is the button that opens the change dialog (Completed is plain
  text: final), a History button per row, and a "n selected on this page ·
  Change status… · Clear selection" bar above the table. Selected rows are
  tinted.
- Store: `selectedIds` / `selectedRows` (rows taken from the current list, so
  the versions are the latest loaded), cleared on query change (Q27).
- Page: opens the dialogs; after a change it reloads the list and the summary
  and shows a short confirmation.

Tests (+13, now 44): `status-dialog.spec.ts` (4: allowed moves and the
version sent; 409 → explain, reload, choose again, no auto retry; 422 then
close reports the row as stale; cancelling the name sends nothing),
`bulk-status-dialog.spec.ts` (2: choices and warning; items with versions and
the per-item result), `history-drawer.spec.ts` (2), `user-name.interceptor.spec.ts`
(2: Hebrew name encoded on changes, not on reads; no name, no header), store
+1 (selection on the page, cleared on paging), table +1 (selection bar;
Completed has no status button), API service +1 (PATCH and bulk bodies). A
sabotage check (no reload after a conflict) made 2 dialog tests fail.

### T13 · Performance
- On 100,000 rows: list with search + filter + sort, and uncached
  aggregations. EXPLAIN (ANALYZE, BUFFERS) without and with the key indexes;
  timings; drop unused indexes; name bottlenecks (COUNT(*), deep OFFSET,
  short search terms) and improvements (keyset, cached counts).
- Proof: docs/performance.md with raw output, machine description, and only
  measured numbers.

**Status: done (2026-12-02), awaiting review.** One decision after the
measurements: Q29 (cache the lookups).

- **Script:** `docs/performance/measure.sh` reproduces every number. It runs
  23 queries (the SQL captured from PostgreSQL's log of what EF sends)
  under `EXPLAIN (ANALYZE, BUFFERS)`, with and without the secondary
  indexes. "Without" drops them inside a rolled-back transaction. It also
  times 15 HTTP calls. Raw output is in `docs/performance/raw/`.
- **Run:** started from `seed --reset`, and the seed was reset again after
  the run, because the PATCH timing changes request 1.
- **Indexes:** each secondary index was used by at least one measured
  query, so none was dropped and there is no migration. The cost is
  recorded: 59 MB of indexes on a 13 MB table, and an UPDATE takes 2.34 ms
  with the indexes against 0.55 ms without.
- **Bottlenecks measured:**
  - COUNT(*) on every list call;
  - deep OFFSET (page 4000: 84.8 ms, against 0.33 ms for keyset at
    page 2000);
  - the unfiltered aggregations (92.9 ms uncached, 3.6 ms from Redis);
  - the lookups (a sequential scan, about 50 ms; plan §3 item 7 expected
    an index scan and now carries a note);
  - sort by status (no matching index).
- **Improvements:** four are described in performance.md. Q29: offset
  paging stays, keyset paging and capped counts are documented as the next
  step, and the lookups are now cached.
  - **Code:** `LookupCache` (HybridCache, 10 minutes, with the local copy,
    nothing removes it), used by `RequestQueryService`.
  - **Tests:** `LookupCacheRulesTests` (each lookup is loaded once, with
    these options) and `LookupCacheTests` (a Redis entry with its TTL, read
    by a second instance). Removing the cache made both fail.
  - **Results:** backend tests 212/212, build, format. In Compose the
    lookups went from 41.1 to 4.2 ms and from 40.6 to 3.3 ms (HTTP median).
- **Not done:** k6 (optional under Q18).

### T14 · Docs and submission
- README per §11 (incl. two decisions with alternatives: PostgreSQL vs SQL
  Server, partial vs all-or-nothing; one limitation: offset paging; one
  improvement: keyset), AI usage, CLAUDE.md "Commands" filled in.
- Clean-clone test: fresh clone, `docker compose up --build`, seed reset,
  smoke check of each endpoint and the UI.
- Proof: clean-clone log; CI green on the public repo. Push only with your
  approval.

**Status: done (2026-12-03), awaiting review.** Decisions before writing:
Q30 (you give the actual hours), Q31 (what you checked: every task before
approval, no code changed by hand) and Q32 (you make the repo public).

- **README:** rewritten to cover each item of §11: running, using the app
  and the API, technologies and versions, structure, the database and its
  indexes, concurrency and bulk update, the cache and its invalidation, two
  decisions with their alternatives, one limitation and one improvement, the
  work plan, the tests and AI usage. Each figure in it comes from
  docs/performance.md.
- **docs/ai-usage.md:** the "Manually checked" column is filled as you
  confirmed (Q31).
- **Clean-clone check** (docs/clean-clone.log): a fresh clone of commit
  c0a939f (the same as origin/main), with a new Compose project and fresh
  volumes.
  - `docker compose build --no-cache` took 169 s.
  - `up --wait` took 42 s, including the migration, the seed (100,000
    requests in 17.5 s) and the health checks.
  - 27 endpoint checks passed: health, Swagger and OpenAPI, the list,
    details, history, aggregations and lookups; PATCH 200, 400, 404, 409 and
    422; bulk partial success and 400 for 101 items; the nginx fallback.
  - `seed --reset` gave the same counts again.
  - In a browser (Playwright): the filtered list and summary, and a status
    change through the name prompt and the dialog.
  - The clone came from the local repo, not GitHub, because the repo is
    private and WSL has no GitHub login. The code is identical, since HEAD
    equals origin/main; the commits since then change docs only.
- **Hours (Q30):** filled in for all tasks in the table above and on the board
  (48 in total).
- **Final check against the brief (2026-12-03):** every section, §1–§11
  and the submission notes, was checked against the code, the tests and
  the docs. Invalid inputs were also sent to the running API and its logs
  read. One gap was found, an unclear 400 for an unknown status name
  (§2), and fixed by Q33.
  - Tests added: single change (8 invalid values, and names in any case)
    and bulk.
  - With the fix removed, all 8 new failure cases failed.
  - Backend tests: 222/222. Build and format pass, and the OpenAPI
    document is unchanged.
- **Open:** making the repo public (Q32,
  yours). After that, CI on the public repo.

## 7. Requirement → task → proof

| # | Requirement (brief) | Task | Proof |
|---|---|---|---|
| R1 | Request fields incl. Version/RowVersion | T4 | Migration; T8 tests use version |
| R2 | ≥100,000 records, re-creatable | T5 | Seeder determinism test; count after compose |
| R3 | REST API in .NET, no full load to client (§1) | T6 | List tests; query only via IQueryable to SQL; README |
| R4 | Server-side paging, page-size limit, validation (§1) | T6 | RequestListTests, RequestListValidationTests |
| R5 | Combined filters: Status, Priority, OrganizationName, AssignedTo, date range (§1) | T6 | RequestListTests (combined case) |
| R6 | Text search on Title and OrganizationName (§1) | T6 | RequestListTests incl. Hebrew |
| R7 | Sort by ≥3 fields asc/desc (§1) | T6 | RequestListTests per field and direction |
| R8 | ≥2 aggregations (§1) | T7 | Aggregation tests |
| R9 | CancellationToken in I/O (§1) | T6–T10 | Code review; signatures; analyzer CA2016 as error |
| R10 | DTOs, not entities (§1) | T6–T9 | Architecture test: Api does not expose Infrastructure types |
| R11 | Document how full loading is avoided and how indexes help (§1) | T13, T14 | README + performance.md |
| R12 | 404 for missing request (§2) | T8 | StatusUpdateTests |
| R13 | Clear validation for bad status / disallowed transition (§2) | T8 | Core.Tests + StatusUpdateTests (400, 422) |
| R14 | Optimistic concurrency, one wins, other gets conflict (§2) | T8 | ConcurrencyTests |
| R15 | UpdatedAt and Version updated consistently; no lost update (§2) | T8 | StatusUpdateTests, ConcurrencyTests |
| R16 | Audit: RequestId, Previous/NewStatus, ChangedAt, ChangedBy (§3) | T4, T8 | History row asserted in tests |
| R17 | History endpoint (§3) | T6 | History test |
| R18 | Bulk up to 100, defined behaviour for missing/conflict (§4) | T9 | BulkStatusTests; README |
| R19 | Angular: server-side search/filter/sort/paging (§5) | T11 | Store specs; network calls in manual walkthrough |
| R20 | Debounce; cancel/replace older requests (§5) | T11 | Store specs |
| R21 | Loading, empty, error states (§5) | T11 | Component specs |
| R22 | Status update and 409 handling (§5) | T12 | Dialog/store specs |
| R23 | Show aggregations; view history (§5) | T11, T12 | Specs; walkthrough |
| R24 | Components vs services separation (§5) | T2, T11 | ESLint rule; folder structure |
| R25 | ≥2 API operations measured on 100k rows with plan/metric (§6) | T13 | performance.md |
| R26 | Indexes listed with reasons; bottleneck + improvement (§6) | T13 | performance.md, README |
| R27 | No full load before filtering/paging (§6) | T6, T7 | Same as R3; EXPLAIN shows LIMIT in SQL |
| R28 | Cache one summary with expiration (§7) | T10 | SummaryCacheTests |
| R29 | Invalidation to avoid stale data (§7) | T10 | SummaryCacheTests (a), (b) |
| R30 | Reason for cached data; multi-instance notes (§7) | T10, T14 | README; test (b) |
| R31 | ≥4 meaningful tests incl. integration, validation, concurrency (§8) | T5–T12 | CI test report |
| R32 | Work plan: tasks, deliverables, order, dependencies, estimates, traceability, non-code tasks (§9) | T1 | This file + GitHub Issues |
| R33 | Code quality: structure, DI lifetimes, async, global errors, validation, safe logging, no over-engineering (§10) | T2, T3 | Analyzers, format check, architecture tests, review |
| R34 | Documentation items (§11) | T14 | README checklist |
| R35 | AI usage documented (§11, AI section) | T1–T14 | docs/ai-usage.md, README |
| R36 | Submission accessible, complete, runnable; no ZIP | T2, T14 | Public repo; clean-clone log |
| C1 | CLAUDE.md: compose-only run, auto migrations, seed via compose, health checks | T2, T4, T5 | Clean-clone log |
| C2 | CLAUDE.md: concurrency test = one 200, one 409, one history row | T8 | ConcurrencyTests |
| C3 | CLAUDE.md: cache cleared only after commit | T10 | SummaryCacheTests; code path in StatusChangeService |

## 8. Risks

- HybridCache behaviour when Redis is down is unverified (T10 will test it).
- ICU collation plus trigram index on the same column: to be confirmed in T4
  with EXPLAIN.
- COUNT(*) on every list request may dominate list timings. T13 measured it: 21.5 ms unfiltered and 100.9 ms for a broad search, against under 1 ms for the page itself (docs/performance.md).
- Angular 22 / .NET 10 package versions: pinned in T2 and reported.
