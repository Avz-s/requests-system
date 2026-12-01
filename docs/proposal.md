# Full Stack Assignment – Recommended Solution

Dec 1, 2026 · @Avi

## Recommendation

Submit a small, correct system that proves every claim with a test or a measurement. The brief says over-engineering earns nothing. Plan on about 54 hours (an estimate).

| Area | Choose | Why |
| --- | --- | --- |
| Backend | .NET 10, ASP.NET Core controllers, EF Core 10 | .NET 10 is the current LTS ([support policy](https://dotnet.microsoft.com/en-US/platform/support/policy/dotnet-core)) |
| Database | PostgreSQL in Docker | Trigram indexes support substring search; easy for reviewers to run |
| Frontend | Angular 22, standalone components, signals, RxJS | Current major ([release table](https://endoflife.date/angular)) |
| Cache | HybridCache, in-memory for one instance | Simple, with a clear path to Redis |
| Tests | xUnit, WebApplicationFactory, Testcontainers | Tests run against real PostgreSQL |
| Run | `docker compose up`, GitHub Actions CI | One command for the reviewer |

**Structure:** use `Api`, `Core` (domain, use cases, DTOs) and `Infrastructure` (EF, queries, seeding), plus tests. Skip MediatR, generic repositories, AutoMapper, CQRS frameworks and microservices. Say so in the README. Register `DbContext` and use-case services as scoped, keep I/O async end to end, handle unexpected errors in one global handler, and log update outcomes by request ID.

**Check first:** if you know the reviewers work only in SQL Server, consider using it. Its ordinary indexes cannot seek on `LIKE '%text%'`, and Full-Text Search matches words and prefixes rather than any substring.

## Data, queries and indexes

Every filter, sort, page and count runs in the database through one shared query builder.

**Tables**

- `requests`: `id`, `title`, `organization_name`, `status` and `priority` (smallint), `assigned_to` (nullable), `created_at` and `updated_at` (timestamptz, UTC), `version` (integer).
- `request_status_history`: `id`, `request_id` (foreign key), `previous_status`, `new_status`, `changed_at`, `changed_by`.

**List endpoint:** `GET /api/requests`

- Filters: `status` and `priority` (multi-value), `assignedTo`, `organizationName` (exact), `createdFrom` (inclusive), `createdTo` (exclusive).
- `search`: partial, case-insensitive match on title or organization. Require 3–100 characters and escape `%` and `_`.
- Sort: whitelist `createdAt`, `updatedAt` and `priority`. Add `id` as tie-breaker in the same direction, so pages stay stable.
- Paging: default 25, maximum 100. Invalid values return 400; do not silently clamp them.
- Use `AsNoTracking`, project straight to a DTO and pass the `CancellationToken` to every database call.

**Starting indexes**

| Index | Supports |
| --- | --- |
| `(created_at, id)` | Default sort and date range |
| `(updated_at, id)` | Sort by last update |
| `(priority, id)` | Sort by priority |
| `(status, created_at, id)` | Status filter, newest first |
| `(assigned_to, created_at, id)` | One assignee's requests |
| `(organization_name, created_at, id)` | One organization's requests |
| GIN `gin_trgm_ops` on `title` and on `organization_name` | `ILIKE '%text%'` search |
| history `(request_id, changed_at, id)` | History of one request |

Treat this list as a hypothesis. Keep an index only if the query plan uses it, and note its write cost. The planner may rightly scan the table for very common values or search terms. Test Hebrew search explicitly.

**Aggregations:** `GET /api/requests/aggregations` returns counts by status, open requests by priority and the top 10 assignees by open requests. It accepts the same filters as the list.

**Seed data:** add a `seed --count 100000 --reset` command. Use a fixed random seed and fixed reference date, bulk load with `COPY`, then run `ANALYZE`. Use uneven distributions and some Hebrew names. Generate history that matches each seeded status.

## Updates, bulk and cache

The database enforces concurrency, and single and bulk updates share one code path.

**Endpoints**

- `GET /api/requests/{id}`
- `PATCH /api/requests/{id}/status` with `{ newStatus, expectedVersion }`
- `GET /api/requests/{id}/history`
- `POST /api/requests/bulk-status` with `{ newStatus, items: [{ id, expectedVersion }] }`

**Allowed transitions** (the brief does not define them, so document this as your assumption)

| From | Allowed to |
| --- | --- |
| New | InProgress |
| InProgress | Waiting, Completed |
| Waiting | InProgress |
| Completed | None (final) |

**Single update**

1. Reject malformed input with 400.
2. Load the request. If it is missing, return 404.
3. If its version differs from `expectedVersion`, return 409.
4. If the transition is not allowed, including to the same status, return 422.
5. In one transaction, run `ExecuteUpdateAsync` with `WHERE id = @id AND version = @expected`. Set status, `updated_at` and `version + 1`.
6. If no row changed, return 409. Otherwise insert the history row and commit.
7. After the commit, invalidate the cache.

Step 3 only fails early; step 5 is the real guarantee. If you use EF's concurrency token with `SaveChanges` instead, set its **original value** to the client's `expectedVersion`. Otherwise a stale client can overwrite newer data.

Return errors as `ProblemDetails` with a stable `code`. Take `ChangedBy` from an `X-User-Name` header behind an `ICurrentUser` interface. State that this is not authentication and that production would use token claims.

**Bulk: choose partial success.** One stale item should not block up to 99 valid updates, and the items do not depend on each other.

- Reject the whole request with 400 if it is empty, has over 100 items, repeats an ID or has an invalid status.
- Otherwise return 200 with totals and one result per item: `Updated`, `NotFound`, `Conflict` or `InvalidTransition`. Include the new or current version where one exists.
- Give each item its own transaction, covering both update and history. At most 100 items keeps the round trips acceptable.
- Cancellation or a server failure keeps items already committed. Document that the client must reload. Resending old versions cannot apply an update twice, but returns `Conflict` for those items.

**Cache:** cache only the unfiltered aggregation summary. Dashboards read it often, it scans many rows and it is small. Filtered results have too many key combinations.

- Expire it after 60 seconds, and remove it once after a successful update or bulk batch. Use a non-cancelled token for this removal.
- A read that overlaps a write could cache old totals. The expiry limits this; test and document it rather than claim perfect freshness.
- With several servers, add Redis as the shared layer. Removing a HybridCache entry does not clear other servers' in-memory copies ([Microsoft docs](https://learn.microsoft.com/en-us/aspnet/core/performance/caching/hybrid)). Disable the local copy for this key, or add a backplane such as Redis pub/sub.

## Angular, tests and performance

Show correct behaviour under fast typing, stale data and real data volume.

**Angular**

- Components: `RequestsPage` (container), `FilterBar`, `RequestTable`, `SummaryPanel`, `StatusDialog`, `HistoryDrawer`.
- `RequestsApiService` handles HTTP only. A page-level store holds state and RxJS flows.
- Keep filters, sort and page in the URL. Reset to page 1 when filters change.
- Debounce text search by 300 ms. Apply dropdown changes immediately.
- Use `switchMap` for reads, with `catchError` **inside** the inner request, so one error does not end the stream.
- Do not use `switchMap` for updates, because cancelling the request does not undo a server write. Disable the row while saving.
- On 409, explain what happened, reload the row and let the user decide. Never retry automatically.
- Build loading, empty and error states, with a retry button. A small bulk selection UI is optional but shows the per-item results well.

**Tests** (the minimum is four)

| Test | Type |
| --- | --- |
| Combined filters, sort and stable pagination | Integration |
| Invalid page size, sort field and date range return 400 | Integration |
| Two parallel updates with one version: one 200, one 409, one history row | Integration, concurrency |
| Allowed and forbidden status transitions | Unit |
| Bulk with valid, missing, stale and invalid items | Integration |
| Aggregation cache refreshes after an update | Integration |
| A newer search replaces the older request | Angular unit |

Use a real PostgreSQL container. EF's in-memory provider cannot prove SQL, index or transaction behaviour.

**Performance evidence**

- Measure the filtered, sorted list with text search, and the uncached aggregations.
- Record `EXPLAIN (ANALYZE, BUFFERS)` before and after the key indexes, on all 100,000 rows.
- Add a short k6 run with p50 and p95. State the machine, concurrency and cache state. Report only measured numbers.
- Likely bottlenecks, to confirm by measuring: `COUNT(*)` on every page and large `OFFSET` values.
- Suggested improvements: keyset pagination, a `hasNextPage` flag instead of exact totals, or briefly cached counts.

## Work plan

The 14 tasks total about 54 hours; adjust the estimates to your own pace. § refers to the numbered sections of the brief.

| ID | Task: what to do → output | Brief | Depends on | Hours |
| --- | --- | --- | --- | --- |
| T1 | Analyse scope, transitions and bulk rules → assumptions and task board | §9, §2, §4 | None | 2 |
| T2 | Set up solution, Compose and CI → empty system builds and runs | §10, submission | T1 | 3 |
| T3 | Design model and indexes → migrations | §1, §3 | T2 | 3 |
| T4 | Build repeatable seeder → 100,000 consistent records | Data, §6 | T3 | 3 |
| T5 | Build list, details and aggregations → tested API contract | §1 | T3 | 6 |
| T6 | Build status update, concurrency and audit → update and history endpoints | §2, §3 | T3 | 5 |
| T7 | Build bulk update → per-item results | §4 | T6 | 3 |
| T8 | Add cache and invalidation → cached summary | §7 | T5, T6 | 2 |
| T9 | Add errors, validation and logging → consistent ProblemDetails | §2, §10 | T2 | 2 |
| T10 | Write backend tests alongside features → green CI | §8 | T5–T9 to finish | 5 |
| T11 | Build Angular list, filters and summary → working screen and search test | §5, §8 | T5 | 7 |
| T12 | Build status, conflict and history UI → complete user flows | §5 | T6, T11 | 5 |
| T13 | Measure and tune → performance report | §6 | T4, T5, T6 | 4 |
| T14 | Write docs and test a clean clone → submission-ready repository | §11 | T1–T13 | 4 |

**Order:** T1, T2, T9, T3, T4, T5, T6, T7, T8, T11, T12, T13, T14. T10 runs alongside T5–T9.

**Show it:** create these as GitHub Issues on a Project board before coding. Give each one acceptance criteria and its brief reference. Link commits, record actual against estimated hours, and explain any large gaps.

## Submission and scoring

Submit a Git repository link that the reviewers can open; the brief rejects ZIP files and emailed source code. Check their access, and test a clean clone. A hosted demo is an optional extra.

**README must cover**

- Run, seed and test commands, plus technologies and versions.
- Solution structure, database choice and indexes, including how full in-memory loading is avoided.
- Concurrency, bulk behaviour, cache invalidation and multi-server changes.
- Performance results and links to the work plan.
- Two decisions with alternatives: PostgreSQL vs. SQL Server, and partial success vs. all-or-nothing.
- One known limitation (offset paging) and one improvement (keyset pagination).
- AI use: which parts it helped with, and what you checked or changed yourself. This proposal counts if you use it.

**Where the points are** (weights from the brief)

| Area | Points |
| --- | --- |
| .NET backend | 17 |
| Angular | 15 |
| REST API | 13 |
| Database and performance | 13 |
| Audit and concurrency | 11 |
| Code quality and system thinking | 9 |
| Work planning | 8 |
| Automated tests | 6 |
| Cache | 4 |
| Documentation and submission | 4 |

**Avoid:** client-side filtering or paging, concurrency handled only in the UI, cache without invalidation, shallow task lists and unmeasured performance claims. Do not log names, search text or request titles. Be ready to explain every line, especially the conditional update, the RxJS flow and your index choices.
