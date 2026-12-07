# Requests management system

Home assignment: a system for managing requests from organizations and
employers. ASP.NET Core (.NET 10) API, PostgreSQL, Redis and Angular 22, all
started with one Docker Compose command.

**Contents:** [Run](#run) · [Using the app](#using-the-app) ·
[Technologies](#technologies-and-versions) · [Structure](#structure) ·
[Database and indexes](#database-and-indexes) ·
[Concurrency and bulk update](#concurrency-and-bulk-update) ·
[Cache](#cache-and-invalidation) · [Decisions](#two-technology-decisions) ·
[Limitation and improvement](#a-known-limitation-and-an-improvement) ·
[Work plan](#work-plan) · [Tests](#tests) · [AI usage](#ai-usage) ·
[Develop](#develop-and-test)

## Run

Requires only Docker (with Compose v2). The .NET SDK and Node.js are not
needed on the host.

```bash
git clone https://github.com/Avz-s/requests-system.git
cd requests-system
docker compose up --build
```

- **App:** http://localhost:8080
- **API:** http://localhost:5080. Health checks are at `/health/live` and
  `/health/ready`.
- **API documentation:** Swagger UI at http://localhost:5080/swagger. The
  OpenAPI document is at http://localhost:5080/openapi/v1.json.

**First start:**
- A one-off `setup` container applies the database migrations. It then loads
  100,000 test requests and their status history, which took about 17 s on a
  2017 laptop.
- The API starts only after `setup` succeeds. The web container waits for the
  API's health check.
- Later starts keep the existing data.

**Reset the data** to the original 100,000 requests (identical every time:
fixed random seed and fixed reference date):

```bash
docker compose run --rm setup seed --reset
```

**Optional:** copy `.env.example` to `.env` to change ports or credentials.
To stop and delete the data: `docker compose down --volumes`.

## Using the app

http://localhost:8080 shows the requests table with a summary above it.

**Finding requests:**
- Search, filters, sorting and paging all run on the server. The page only
  ever holds one page of rows.
- Search looks in the title and the organization name, and needs at least 3
  characters.
- The current view is kept in the URL, so it can be bookmarked or shared, and
  the back button works.
- Dates are shown and filtered in UTC. Both days of the date range are
  included.
- Selecting a count in the summary filters the table by it: a status, Open,
  or, under "Show details", a priority or a handler. "Open" means New, In
  progress or Waiting.

**Changing status:**
- Select the status of a request in the table. Completed is final, so it has
  no button.
- The first change asks for your name, which is recorded in the history. It
  is not a login, and you can change it in the header.
- If someone else changed the request first, the dialog says so, shows its
  current status and lets you choose again. Nothing is retried for you.
- "History" shows every change of a request.
- To change several requests at once, tick them (current page only) and
  choose "Change status…". You get a result for each request.

### API in short

| Endpoint | Purpose |
|---|---|
| `GET /api/requests` | List: `search`, `status`, `priority`, `organizationName`, `assignedTo` or `unassigned`, `dateField` with `dateFrom`/`dateTo`, `sortBy`, `sortDir`, `page`, `pageSize` (max 100) |
| `GET /api/requests/{id}` | One request |
| `GET /api/requests/{id}/history` | Its status changes, oldest first |
| `GET /api/requests/aggregations` | Counts by status, open by priority, top 10 handlers; takes the same filters as the list |
| `GET /api/lookups/assignees`, `/organizations` | Values for the filter dropdowns |
| `PATCH /api/requests/{id}/status` | Change one status |
| `POST /api/requests/bulk-status` | Change up to 100 |

**Errors** are ProblemDetails (RFC 9457) with a `code`:

| Status | Meaning |
|---|---|
| 400 | Invalid input, with a message per field |
| 404 | The request does not exist |
| 409 | Version conflict |
| 422 | Transition not allowed |

Status changes need an `X-User-Name` header: the name, percent-encoded as
UTF-8 (`encodeURIComponent(name)`), stored as `ChangedBy`. It is not
authentication (Q04, Q25).

**Allowed transitions:** New → InProgress; InProgress → Waiting or Completed;
Waiting → InProgress. Completed is final, and changing to the same status is
rejected (Q02).

## Technologies and versions

| Area | What | Version |
|---|---|---|
| Backend | .NET SDK / ASP.NET Core (controllers) | 10 (`global.json`: 10.0.100, latest feature band) |
| Data access | EF Core with Npgsql | 10 (Npgsql provider 10.0.4) |
| Database | PostgreSQL (`pg_trgm`, ICU collation) | 18 (image `postgres:18`) |
| Cache | HybridCache with Redis as the shared layer | Microsoft.Extensions.Caching.Hybrid 10.11.1; `redis:8-alpine` |
| API docs | Microsoft.AspNetCore.OpenApi + Swagger UI | 10.0.15 / Swashbuckle 10.3.1 |
| Frontend | Angular (standalone components, signals, RxJS), Angular Material | 22.3; RxJS 7.8; TypeScript 6.0 |
| Web server | nginx serves the Angular build and proxies `/api` | `nginx:1.28-alpine` |
| Tests | xUnit v3, WebApplicationFactory, Testcontainers, NetArchTest; Vitest | xUnit 4.0.3, Testcontainers 4.17.0; Vitest 5 |
| Quality | warnings as errors, `.editorconfig`, `dotnet format`, ESLint (angular-eslint 22.8) | |
| Run / CI | Docker Compose, GitHub Actions | |

## Structure

```
docker-compose.yml        db, redis, setup (migrate + seed), api, web
src/
  Core/                   domain and use cases; no EF Core, no ASP.NET
    Domain/               RequestStatus, RequestPriority, StatusTransitions
    Requests/             list/detail/history use cases, criteria, validation, DTOs, IRequestReader
    Aggregations/         summary DTOs
    StatusChanges/        StatusChangeService (single + bulk), IRequestStatusStore, outcomes
    Caching/              SummaryCache, LookupCache (over HybridCache)
    Validation/           ValidationException (becomes 400)
  Infrastructure/         EF Core and PostgreSQL
    Persistence/          DbContext, entity configurations (indexes), migrations
    Queries/              RequestReader, RequestQueryBuilder (filters and sort as SQL)
    StatusChanges/        RequestStatusStore: conditional UPDATE + history row in one transaction
    Seeding/              deterministic generator, binary COPY loader
  Api/                    HTTP only
    Controllers/          requests, aggregations, lookups
    Errors/               global exception handler, ProblemDetails, error codes
    Commands/             `migrate` and `seed` modes used by the setup container
    Caching/ Health/ Logging/ OpenApi/ Users/   setup, health checks, request log, X-User-Name
  web/                    Angular app
    src/app/core/         user name (service, dialog, interceptor), ProblemDetails helper
    src/app/features/requests/
      api/                RequestsApiService: the only place that uses HttpClient
      state/              RequestsStore: URL-driven query, debounce, switchMap, selection
      models/             types and status rules
      components/         page, filter bar, table, summary, status, bulk and history dialogs
tests/
  Core.Tests/             unit tests: transitions, validation, status change and cache rules
  Api.IntegrationTests/   real PostgreSQL and Redis (Testcontainers) through the HTTP API
  Architecture.Tests/     forbidden dependencies (Core has no EF Core; controllers see no Infrastructure)
docs/                     plan, questions and decisions, performance, AI usage
```

### How the server divides the work

Each project has one job. An arrow means "depends on" (references):

- **Api → Core and Infrastructure.** Api calls Core's services, and only
  wires up Infrastructure at startup.
- **Infrastructure → Core.** It implements the two interfaces that Core
  declares.
- **Core depends on neither.** The architecture tests fail the build if
  that changes.

```mermaid
flowchart TB
    client(["Angular app or any HTTP client"])

    subgraph Api["Api: HTTP only"]
        a1["Controllers<br/>requests, aggregations, lookups<br/>no rules, no database access"]
        a2["Global error handler<br/>every error becomes ProblemDetails"]
        a3["Request logging<br/>route template only, never the URL"]
        a4["X-User-Name header → ICurrentUser"]
        a5["Startup: DI, HybridCache with Redis,<br/>health checks, OpenAPI<br/>migrate and seed commands"]
    end

    subgraph Core["Core: rules and use cases (no EF Core, no ASP.NET)"]
        c1["RequestQueryService<br/>validates queries; list, details,<br/>history, summary, lookups"]
        c2["StatusChangeService<br/>single and bulk share one path:<br/>version check, allowed transitions, outcomes"]
        c3["Domain<br/>RequestStatus, RequestPriority, StatusTransitions"]
        c4["SummaryCache, LookupCache<br/>over HybridCache"]
        c5["DTOs and two narrow interfaces<br/>IRequestReader, IRequestStatusStore"]
    end

    subgraph Infrastructure["Infrastructure: EF Core and PostgreSQL"]
        i1["RequestReader, RequestQueryBuilder<br/>filters, search, sort, paging and GROUP BY<br/>all translated to SQL"]
        i2["RequestStatusStore<br/>conditional UPDATE + history row<br/>in one transaction"]
        i3["DbContext, entity configurations,<br/>indexes, migrations"]
        i4["Seeder<br/>fixed seed, binary COPY"]
    end

    pg[("PostgreSQL")]
    redis[("Redis")]

    client -- "HTTP / JSON" --> Api
    Api -- "calls the services" --> Core
    Api -- "registers it at startup,<br/>runs migrate and seed" --> Infrastructure
    Infrastructure -- "implements IRequestReader<br/>and IRequestStatusStore" --> Core
    Infrastructure --> pg
    c4 -. "through HybridCache,<br/>configured in Api" .-> redis
```

There is no MediatR, generic repository, AutoMapper or CQRS framework. A
controller calls a Core service directly, and Core reaches the database only
through its two interfaces.

### One status change through the layers

`PATCH /api/requests/{id}/status` shows the split at work. Api turns HTTP into
a command and the outcome back into a status code. Core decides. The
Infrastructure store makes the database enforce the version.

```mermaid
sequenceDiagram
    autonumber
    participant UI as Angular app
    participant C as Api · RequestsController
    participant S as Core · StatusChangeService
    participant R as Infrastructure · RequestReader
    participant St as Infrastructure · RequestStatusStore
    participant DB as PostgreSQL
    participant SC as Core · SummaryCache (Redis)

    UI->>C: PATCH /api/requests/42/status<br/>newStatus Waiting, expectedVersion 3, X-User-Name
    C->>S: ChangeStatusAsync(command)
    Note over S: Invalid input: ValidationException,<br/>turned into 400 by the global handler
    S->>R: GetAsync(42)
    R->>DB: SELECT the request
    DB-->>R: status InProgress, version 3
    R-->>S: current request
    Note over S: Missing: NotFound (404)<br/>Version is not 3: Conflict (409)<br/>Move not allowed: InvalidTransition (422)
    S->>St: TryApplyAsync(42, expected version 3, ...)
    St->>DB: BEGIN, then UPDATE ... WHERE id = 42 AND version = 3
    alt 1 row updated
        St->>DB: INSERT the history row, then COMMIT
        St-->>S: new version 4
        S->>SC: RemoveAsync(), only after the commit
        S-->>C: Updated
        C-->>UI: 200 with the updated request
    else 0 rows: another change committed first
        St->>DB: ROLLBACK (nothing written)
        St-->>S: no version
        S->>R: GetAsync(42) again, for the current state
        S-->>C: Conflict
        C-->>UI: 409 with currentStatus, currentVersion, allowedTargets
    end
```

A bulk change runs the same steps from step 3 onwards for each item, each in
its own transaction, and clears the cache once at the end.

### What runs in Docker Compose

```mermaid
flowchart LR
    browser(["Browser"]) -- "localhost:8080" --> web
    web["web<br/>nginx: serves the Angular build,<br/>proxies /api to api"] -- "/api/..." --> api
    api["api<br/>ASP.NET Core<br/>also on localhost:5080<br/>(Swagger, health)"]
    api --> db[("db<br/>PostgreSQL 18<br/>data in a volume")]
    api --> redis[("redis<br/>Redis 8<br/>cache only, nothing on disk")]
    setup["setup: runs once<br/>same image as api<br/>migrate, then seed if empty"] --> db
```

**Start order**, enforced with health checks: `db` is healthy, then `setup`
finishes successfully, then `api` starts and becomes healthy (it also waits
for `redis`), then `web` starts. A broken database or failed migration stops
the start instead of serving errors.

## Database and indexes

**Why PostgreSQL:** see [Two technology decisions](#two-technology-decisions).

**Tables:**
- `requests`:
  - `id` (identity), `title`, `organization_name`, `status`, `priority`,
    `assigned_to` (nullable), `created_at`, `updated_at`;
  - `version`, an integer for optimistic concurrency (Q16).
- `request_status_history`: `request_id`, `previous_status`, `new_status`,
  `changed_at`, `changed_by`.

The full list of indexes, with the reason for each and the query that uses
it, is in [docs/performance.md](docs/performance.md#indexes-and-why-each-exists).
In short:

- **Sorting and paging:** `(created_at, id)`, `(updated_at, id)`,
  `(priority, id)` and `(title, id)`. The `id` matches the tie-breaker the API
  always adds, so the index returns rows in final order and `LIMIT` stops
  after one page.
- **Equality filters:** `(status | assigned_to | organization_name,
  created_at, id)`. Each filters and returns the newest first in one index
  range, and also serves an organization plus date range.
- **Substring search:** `ILIKE '%text%'` on the title or the organization
  uses two trigram GIN indexes (`pg_trgm`).
- **History:** `(request_id, changed_at, id)`.

**How loading the whole table is avoided:**
- Every query is built as `IQueryable` and runs once in PostgreSQL: filters,
  `COUNT(*)`, `ORDER BY`, `LIMIT/OFFSET` and the projection to a DTO.
- Only one page (at most 100 rows) leaves the database. Aggregations return
  only counts, and the lookups only distinct names.
- The client never gets more than one page.

**Measured** on the 100,000 rows (with → without the indexes):
- default list page: 0.34 ms → 26.9 ms;
- counting a search with a status filter: 16.8 ms → 193 ms;
- history of one request: 0.13 ms → 28.0 ms.

All plans, timings and the machine are in
[docs/performance.md](docs/performance.md). The script
`docs/performance/measure.sh` repeats them.

## Concurrency and bulk update

**One status change** (`StatusChangeService`):

1. Validate the input (400): the target status, `expectedVersion` ≥ 1, and the
   user name.
2. Read the request's current status and version. Missing → 404.
3. Compare versions. If the expected version is not the current one → 409,
   and nothing is written.
4. Check the transition. Not allowed → 422.
5. In one transaction:
   - run `UPDATE requests SET status, updated_at, version = version + 1
     WHERE id = @id AND version = @expected`;
   - insert the history row;
   - commit.

   If the UPDATE matches 0 rows, someone changed the request after step 2.
   The transaction rolls back and the answer is 409.
6. After the commit, remove the cached summary.

**Why two clients cannot both win:** under READ COMMITTED, the second UPDATE
on the same row waits for the first to commit. It then re-checks
`version = @expected`, matches nothing and returns 409. So `UpdatedAt`,
`Version` and the history always move together, and there is no lost update.

An integration test sends two competing changes with the same version. It
gets exactly one 200, one 409 and one history row.

**The 409 response** carries `currentStatus`, `currentVersion` and
`allowedTargets`. The Angular dialog explains what happened, shows the new
status and lets the user choose again. It never retries on its own.

**Bulk update** (`POST /api/requests/bulk-status`): one target status, and up
to 100 items `{ id, expectedVersion }` (Q03).
- **Validation first:** the whole body is validated before anything is
  written. Missing fields, more than 100 items or a duplicate id give a 400,
  and nothing changes.
- **Same logic as a single change:** each item then runs through the same
  `ChangeOne` logic, in the order sent and in its own transaction. Single and
  bulk share the code.
- **Partial success:** one item's failure does not undo or block the others.
- **The response** is 200, with totals (`updated`, `notFound`, `conflicts`,
  `invalidTransitions`) and one outcome per item: `Updated` (with the new
  version), `NotFound`, `Conflict` (with the current state) or
  `InvalidTransition`.
- **Cache:** the summary is removed once, after the committed items.

## Cache and invalidation

**What is cached:**
- **The unfiltered summary** (`GET /api/requests/aggregations` without
  filters). It is the dashboard's first view and costs three aggregate scans
  over every request: 92.9 ms when not cached, against 3.6 ms from Redis
  (measured). The totals change only when a status changes. It is kept in
  Redis for 60 seconds (Q15, Q17, Q17a).
- **Filtered summaries** are not cached. They always come from the database.
- **The filter lookups** (handler and organization lists) are cached for 10
  minutes, with an in-memory copy per instance (Q29). Nothing in the app
  changes a name, so nothing removes them. Caching took them from about
  41 ms to 4 ms.

**When the summary is removed:**
- A status change removes the entry only after its transaction has
  committed. A bulk call removes it once.
- A change that fails, conflicts or is not allowed keeps it.
- If the removal itself fails (Redis unreachable), the change still succeeds
  and a warning is logged. The entry then expires within 60 seconds.

**Several API instances:**
- The summary lives only in Redis: its in-memory copy is turned off. So a
  change on one instance is seen by every instance on its next read. A test
  runs two API hosts against one Redis to check this.
- With more instances, nothing else needs to change. The cached data is
  shared, and the database's conditional UPDATE keeps concurrency correct
  across instances.
- With heavier traffic, a Redis replica or managed Redis would replace the
  single container.

**Redis down:**
- The summary is read from the database, about 1 s slower because of the
  Redis timeout.
- Status changes still succeed.
- `/health/ready` reports `Degraded` with HTTP 200.
- Redis keeps no data on disk, so it restarts empty.

## Two technology decisions

**1. PostgreSQL rather than SQL Server (Q01)**
- **Chosen:** PostgreSQL.
  - **Search:** the brief asks for text search inside the title and the
    organization. In PostgreSQL a trigram GIN index (`pg_trgm`) makes
    `ILIKE '%text%'` use an index, in Hebrew and English alike. Measured on
    100,000 rows: counting the matches for "payroll" with a status filter
    took 193 ms without the indexes and 16.8 ms with them.
  - **Docker:** the image is small, free, and runs on x64 and ARM, which
    suits "only Docker on the host".
  - **Sorting:** an ICU collation on `title` sorts upper and lower case next
    to each other, for Hebrew and English, and still works with `ILIKE` and
    the trigram index.
- **Considered: SQL Server.**
  - It is the brief's first suggestion, likely familiar to the reviewers,
    and has a built-in `rowversion` for concurrency.
  - But `LIKE '%text%'` cannot use a normal index, and Full-Text Search
    matches words and prefixes, not substrings.
  - The image is about 1.5 GB and x64 only.
- **Considered: MongoDB.** Rejected: the data is relational (requests and
  their history), and the brief's audit needs a status change and its history
  row in one transaction.

**2. Bulk update: partial success rather than all-or-nothing (Q03)**
- **Chosen:** partial success. Each item has its own expected version and
  its own transaction, and the result lists every item.
  - **Why:** in a bulk change by a user, some rows will often have been
    changed by someone else in the meantime. Partial success saves what can
    be saved and tells exactly what was not, and why.
  - **Shared code:** each item uses the same code as a single change.
  - **Tidy failures:** a conflict stays local to its item.
- **Considered: all-or-nothing in one transaction.** It is simpler to
  explain, but one stale row out of 100 would block the other 99. The user
  would have to reload, reselect and retry. It would also hold locks on up to
  100 rows for the whole call.
- **Considered: bulk without versions** (last write wins). Rejected: it would
  bring back the lost updates that §2 forbids.

**Other decisions** with their options are in
[docs/questions.md](docs/questions.md), Q01–Q32. Examples: an integer
`version` column, offset paging, HybridCache with Redis, the `X-User-Name`
header, and the allowed transitions.

## A known limitation and an improvement

**Limitation: offset paging with an exact count.**
- Every list call runs `COUNT(*)` with the filters, then `LIMIT/OFFSET`.
- **Deep pages:** PostgreSQL reads and discards every skipped row. On
  100,000 rows the database took 0.34 ms for page 1, 44.6 ms for page 2000
  and 84.8 ms for page 4000.
- **The count:** an unfiltered count is a full scan, 21.5 ms. A broad search
  such as "for" (33,549 matches) takes 100.9 ms for the count, against
  0.92 ms for the page itself.
- **Why it stays:** this is fine at 100,000 rows. Offset paging was chosen
  for page numbers, a total and "jump to page" (Q14).

**Improvement: keyset paging and a capped count.**
- **Keyset paging:** the page after a row is
  `WHERE (created_at, id) < (@lastCreatedAt, @lastId) ORDER BY created_at
  DESC, id DESC LIMIT 25`. It uses the same index and costs the same at any
  depth: page 2000 measured 0.33 ms instead of 44.6 ms.
- **Capped count:** show "10,000+" instead of an exact total
  (`SELECT count(*) FROM (… LIMIT 10001)`). This removes most of the count
  cost.
- **Trade-offs:** page numbers become next/previous, and the exact last page
  is unknown. Details are in
  [docs/performance.md](docs/performance.md#improvements).

Other things left out on purpose: authentication (the user is a name in a
header), creating and editing requests (Q07), and a hosted demo (Q23).

## Work plan

[docs/plan.md](docs/plan.md) translates the brief into 14 tasks. For each it
gives the deliverable, the brief section, dependencies, the estimate and the
proof. It also maps every requirement (R1–R36) to a task and a test or other
proof.

Not every task is code:
- T1: analysis and plan;
- T4: data model and indexes;
- T13: performance;
- T14: documentation.

Each task is also a GitHub Issue on the
[project board](https://github.com/users/Avz-s/projects/1).

Questions and decisions came before the code that depended on them. They are
recorded in [docs/questions.md](docs/questions.md), with the options and the
answer for each.

## Tests

| Project | What it covers |
|---|---|
| `Core.Tests` | Transition matrix, input validation, single and bulk status change outcomes, cache rules (removed only after a commit, never for a failed change, loaded once) |
| `Api.IntegrationTests` | Through HTTP on real PostgreSQL and Redis (Testcontainers): list filters, search (incl. Hebrew), every sort and paging, validation errors (400), details and history, aggregations, status change (200/404/409/422/400), the race (exactly one 200, one 409 and one history row), bulk partial success, cache in Redis and across two instances, Redis down, seeding determinism, error handling |
| `Architecture.Tests` | Core does not reference EF Core, Npgsql, ASP.NET, Infrastructure or Api; Infrastructure does not reference Api; controllers use no EF Core or Infrastructure types, so they can only return Core DTOs |
| Angular (Vitest) | API service, store (debounce, cancelling older calls, URL state, errors), filter bar, table, summary, status dialog (409: explain, reload, choose again), bulk dialog, history panel, user-name interceptor |

**CI** (GitHub Actions) runs on every push:
- the .NET build with warnings as errors, the format check and all tests;
- Angular lint, tests and the production build;
- `docker compose up --wait` with a smoke test.

## AI usage

I used Claude Code (Anthropic) throughout. The log, task by task, is in
[docs/ai-usage.md](docs/ai-usage.md).

**What the AI did:**
- Analysed the brief and the proposal, and wrote the questions with options
  and recommendations.
- Wrote the plan.
- Wrote all the code, tests, Docker and CI setup and documentation.
- Ran the builds, tests and measurements.
- Checked some tests by breaking the code on purpose and confirming that
  they fail.

**What I did:**
- Answered every question and made each decision (docs/questions.md).
- Approved the plan.
- Reviewed and checked every task before approving it.
- Walked through the status-change, conflict, history and bulk flows in the
  browser (T12).
- Asked for the UI design round in T11: I ran the Impeccable design review
  and had the AI apply its findings.

I changed no code by hand.

## Develop and test

Requires the .NET 10 SDK, Node.js 22 and Docker. The integration tests start
PostgreSQL and Redis with Testcontainers.

```bash
dotnet build RequestsSystem.slnx
dotnet format RequestsSystem.slnx --verify-no-changes
dotnet test --solution RequestsSystem.slnx

cd src/web
npm ci
npx ng lint
npx ng test --watch=false
npx ng build
npx ng serve   # dev server on :4200; /api goes to the API on :5080
```

New EF migration: `dotnet tool restore`, then
`dotnet ef migrations add <Name> --project src/Infrastructure --output-dir Persistence/Migrations`.
The `setup` container applies migrations automatically.

## Project documents

- [docs/solution-overview.md](docs/solution-overview.md): a guided tour: how each part of the brief and each user flow is covered, and by which tasks
- [docs/plan.md](docs/plan.md): work plan, tasks, estimates, requirement mapping
- [docs/questions.md](docs/questions.md): questions, options and decisions (Q01–Q32)
- [docs/performance.md](docs/performance.md): measurements on 100,000 rows, indexes, bottlenecks
- [docs/ai-usage.md](docs/ai-usage.md): how AI tools were used, task by task
- [docs/clean-clone.log](docs/clean-clone.log): fresh clone, no-cache build, start, endpoint smoke test, seed reset
- [docs/proposal.md](docs/proposal.md): the initial design proposal the plan started from
- [PRODUCT.md](PRODUCT.md): who the UI is for and its design principles
