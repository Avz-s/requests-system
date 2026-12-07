# How this solution covers the assignment

This is a guided tour of the project, written for someone who wants to
understand the whole thing without reading every file. It answers two
questions:

1. **Did we do everything the assignment asks for?** Part 1 walks through the
   brief section by section and points to the task that delivered each part.
2. **Can a user actually do what the brief describes?** Part 2 follows the
   people who use the system, from opening the page to changing a status
   while a colleague changes the same request.

The task numbers (T1–T14) are the tasks in [plan.md](plan.md). Q-numbers
(Q01–Q33) are decisions recorded in [questions.md](questions.md), each with
the options we weighed. The other documents go deeper:
- [README.md](../README.md): how to run the system, the design, the decisions;
- [performance.md](performance.md): measurements on 100,000 rows;
- [ai-usage.md](ai-usage.md): how AI was used, task by task.

## The short version

The assignment describes a system where several people work through a large
pile of requests from organizations at the same time. They search, filter,
open a request, change its status and keep an eye on the totals.

We built that as four pieces, all started with one command
(`docker compose up --build`):

- **PostgreSQL** holds the 100,000 requests and every status change ever made.
- **An ASP.NET Core API (.NET 10)** does all the real work: searching,
  filtering, sorting, paging, counting and changing statuses safely.
- **Redis** remembers the dashboard totals, so the most common view does not
  count 100,000 rows every time.
- **An Angular app** gives people a screen to do all of this. It never holds
  more than one page of requests.

Three diagrams in the README's [Structure](../README.md#structure) section show how
the server divides the work between Api, Core and Infrastructure, one status
change travelling through them, and the containers Docker Compose runs.

The two ideas that run through everything:

- **The database does the heavy lifting.** Nothing ever loads the whole table
  into memory, on the server or in the browser.
- **Concurrency is enforced where it cannot be bypassed: in the database
  write itself.** The screen helps people understand what happened, but it is
  not what keeps the data correct.

## How the work was split

Before writing any code, we read the brief, wrote down every ambiguity as a
question and agreed on the answers (T1). Then the work went in this order,
each task building on the ones before it:

| Task | What it delivered | Hours (est. / actual) |
|---|---|---|
| T1 | Analysis, questions and answers, the work plan, GitHub issues and board | 3 / 4 |
| T2 | An empty but complete skeleton: projects, Docker Compose, CI, lint and architecture rules | 6 / 5 |
| T3 | One way to report errors (ProblemDetails), validation, safe logging | 2 / 2 |
| T4 | The data model, the migration and the indexes | 3 / 2 |
| T5 | The seeder: 100,000 requests with history, identical every time | 4 / 3 |
| T6 | Reading data: list with search, filters, sort and paging; details; history; Swagger | 6 / 4 |
| T7 | Aggregations (the summary) and the lookup lists for the filters | 3 / 3 |
| T8 | Changing one status: validation, optimistic concurrency and the audit history | 6 / 4 |
| T9 | Changing many statuses at once (bulk) | 3 / 2 |
| T10 | The summary cache in Redis, and clearing it after changes | 4 / 3 |
| T11 | The Angular page: search, filters, sorting, paging, summary, loading/empty/error states | 10 / 8 |
| T12 | The Angular status change, conflict handling, history panel and bulk dialog | 7 / 3 |
| T13 | Performance measurements on 100,000 rows, and caching the lookups | 4 / 2 |
| T14 | Documentation, a check from a clean clone, and a final check against the brief | 4 / 3 |
| | **Total** | **65 / 48** |

Tests were written inside each task, not saved for the end. By the finish
there were 222 backend tests and 44 Angular tests, and CI ran all of them
on every push.

---

## Part 1: The assignment, section by section

For each section: what the brief asks, what we did, which tasks did it, and
how you can check it yourself.

### The request and the test data

**The brief asks for:**
- a request with an id, title, organization, status, priority, handler,
  created and updated dates, and a version field to detect competing updates;
- at least 100,000 records, which can be created again;
- a database of our choice.

**What we did:**
- The `requests` table has exactly those fields. The version is a plain
  integer that goes up by one on every change (Q16).
- We chose PostgreSQL over SQL Server (Q01), mainly because searching
  *inside* text (`ILIKE '%payroll%'`) can use an index there.
- The seeder writes 100,000 requests plus their status history:
  - spread over two years, with uneven, realistic distributions;
  - about 20% Hebrew titles and organization names, and about 10% of
    requests unassigned;
  - with a fixed random seed and a fixed reference date, so every reset
    gives byte-for-byte the same data.
- It runs automatically the first time the system starts, in about 17
  seconds. `docker compose run --rm setup seed --reset` brings the original
  data back.

**Tasks:** T4 (model, migration), T5 (seeder).

**Check it:** start the system and look at the summary: Total 100,000.
`RequestSeederTests` proves the data is the same on every run, and the
clean-clone log shows a reset giving identical counts.

### §1 Reading data

**The brief asks for:**
- server-side paging, and combined filters (status, priority, organization,
  handler, date range);
- text search on the title and the organization, and sorting by at least
  three fields in both directions;
- at least two aggregations, a page-size limit, and validated parameters;
- a CancellationToken on I/O, and DTOs rather than database entities;
- an explanation of how we avoid loading everything into memory and how the
  indexes help.

**What we did:**
- **One endpoint for the list:** `GET /api/requests` takes every filter at
  once.
  - The date range can be on the created or the updated date, and both days
    count (Q11, Q11a).
  - Search is a case-insensitive "contains" on the title or the organization,
    at least 3 characters (Q12). It works for Hebrew too.
  - It sorts by created, updated, priority, status or title, in either
    direction (Q13).
- **The whole query runs in PostgreSQL:** the filters, the count, the sort,
  `LIMIT/OFFSET` and the conversion to a DTO. Only one page (25 by default,
  100 at most) leaves the database. An extra `id` in every sort keeps pages
  stable, so no row is skipped or shown twice.
- **The summary** (`GET /api/requests/aggregations`) gives three
  aggregations: counts by status, open requests by priority, and the top 10
  handlers by open requests (Q15). It accepts the same filters as the list.
  The database does the counting and returns 18 small rows.
- **Bad input** gets a clear 400 that names the field and the reason: page
  size 1000, page 0, a two-letter search, an unknown sort field, or a date
  range that ends before it starts.
- **CancellationToken** is passed all the way down. A build rule (CA2016 as
  an error) makes forgetting it fail the build.
- **Only DTOs leave the API.** The architecture tests stop controllers from
  even seeing the database types.
- **The explanation** is in the README ("Database and indexes") and in
  performance.md, with measured plans.

**Tasks:** T6 (list, details, history), T7 (summary, lookups), T3
(validation and errors), T2 (the build and architecture rules), T4 (the
indexes).

**Check it:**
- `RequestListTests` covers every filter combined, every sort in both
  directions, Hebrew search, and paging through ties.
- `RequestListValidationTests` covers the 400s.
- `AggregationsTests` and `DependencyRulesTests`.

### §2 Status change and concurrency

**The brief asks for:**
- a proper code for a request that does not exist;
- clear validation for an invalid status or a transition that is not
  allowed;
- optimistic concurrency, where only one of two competing updates succeeds
  and the other gets a conflict;
- UpdatedAt and Version updated consistently, and no lost updates.

**What we did:**
- **The endpoint:** `PATCH /api/requests/{id}/status` takes the new status
  and the version the user last saw.
- **The answers:**
  - a missing request gets 404;
  - an unknown status, such as `"Foo"` or `99`, gets 400 with the list of
    valid ones (Q33);
  - a move the workflow does not allow gets 422 (Q02, Q10). The allowed
    moves are New → In progress → Waiting or Completed, and Waiting back to
    In progress. Completed is final.
- **The heart of it is one SQL statement:**
  `UPDATE … SET status, updated_at, version = version + 1 WHERE id = @id AND version = @expected`.
  - If two people send the same version at the same moment, PostgreSQL makes
    the second one wait for the first to commit.
  - The second one then finds that the version no longer matches and
    changes nothing, so it gets 409.
  - Neither the UI nor a check earlier in the code can be bypassed to get
    around this, because it is the write itself.
- **The 409 answer** carries the request's current status and version, and
  the moves allowed from there. The client can explain what happened
  without guessing.
- **The update and its history row share one transaction.** Either both are
  saved or neither, so UpdatedAt, Version and the history always agree.

**Tasks:** T8, building on T3 (error format) and T4 (version column).

**Check it:**
- `ConcurrencyTests` sends two competing changes and asserts exactly one 200,
  one 409 and one history row.
- `StatusUpdateTests` covers 200, 400, 404, 409, 422, and that a failed
  change writes nothing.
- `StatusChangeServiceTests` checks the rules without a database.

### §3 History

**The brief asks for:** an audit row for every status change (request,
previous status, new status, when, by whom), and an endpoint to view it.

**What we did:**
- Every successful change writes a row to `request_status_history`, inside
  the same transaction as the change.
- "By whom" is the name the user gives. It travels in an `X-User-Name`
  header, percent-encoded so Hebrew names arrive intact (Q04, Q25). This
  identifies who made a change; it is not authentication, which the brief
  does not ask for.
- `GET /api/requests/{id}/history` returns the changes in order. It uses an
  index on (request, time), so it takes 0.13 ms.

**Tasks:** T4 (table), T6 (endpoint), T8 (writing the rows).

**Check it:** the status-change tests assert the history row, including a
Hebrew name stored correctly.

### §4 Bulk update

**The brief asks for:**
- an endpoint that changes the status of up to 100 requests in one call;
- defined and documented behaviour when some requests are missing or lose a
  concurrency race;
- all-or-nothing or partial success, our choice, with a reason and a clear
  answer.

**What we did:**
- **Partial success (Q03).** `POST /api/requests/bulk-status` takes one
  target status and a list of `{ id, expectedVersion }`.
- **Validation first.** The whole body is checked before anything is
  written. More than 100 items, a repeated id or a missing field gives a 400,
  and nothing changes.
- **Then each item on its own.** Each item goes through *exactly the same
  code* as a single change, in its own transaction.
- **The answer is 200** with totals and one line per item: Updated,
  NotFound, Conflict (with the current state) or InvalidTransition.
- **Why partial success:** in real use, a few of the 100 rows will often
  have been changed by someone else in the meantime. Partial success saves
  what it can and says exactly what it could not, and why. All-or-nothing
  would make 99 good changes wait for one stale row, and it would hold locks
  on 100 rows for the whole call. The README sets out both options.

**Tasks:** T9 (on top of T8).

**Check it:** `BulkStatusTests`, including a bulk call racing a single
change for the same request: exactly one wins.

### §5 Angular

**The brief asks for:**
- search, filters, sorting and paging done on the server;
- a debounce on the search, and cancelling or replacing older calls;
- loading, empty and error states;
- status changes with 409 handling;
- the aggregations, and the change history;
- components separated from services.

**What we did:** Part 2 walks through all of this as user flows. In short:
- **The page state lives in the URL.** A store turns it into server calls,
  with a 300 ms debounce on typing and `switchMap`, so an older answer can
  never overwrite a newer one.
- **Each state has a clear look:** a progress bar while loading, an empty
  state that says why it is empty, and an error banner with a Retry button.
- **The status dialog handles 409 properly:** it explains, reloads and lets
  the user choose again.
- **Only one file talks to HttpClient** (the API service). An ESLint rule
  blocks it anywhere else.

**Tasks:** T11 (list, filters, summary, states), T12 (status, conflict,
history, bulk), T2 (the lint rules).

**Check it:** 44 Angular tests, for example "cancels the older search when a
newer one starts" and the status dialog's 409 tests.

### §6 Performance

**The brief asks for:**
- at least two main API operations measured on the 100,000 rows, with a
  query plan or another metric;
- the indexes we added and why;
- a possible bottleneck and an improvement;
- no full load before filtering or paging.

**What we did:**
- **What we measured:** 23 queries under `EXPLAIN (ANALYZE, BUFFERS)`, each
  with and without the indexes, plus HTTP timings for 15 calls. Everything
  is in performance.md, and `docs/performance/measure.sh` repeats it.
- **What the indexes do** (with → without):
  - the default list page: 0.34 ms → 26.9 ms;
  - a search with a status filter: 16.8 ms → 193 ms;
  - the history of one request: 0.13 ms → 28.0 ms.
- **What they cost:** a status change takes 2.34 ms with the indexes against
  0.55 ms without. We wrote that down too.
- **Bottlenecks we named:**
  - the exact `COUNT(*)` on every list call;
  - deep pages with `OFFSET` (page 4000 takes 84.8 ms);
  - the unfiltered summary without the cache;
  - the lookup lists;
  - sorting by status.
- **What we changed:** we cached the lookup lists, which took them from
  about 41 ms to 4 ms (Q29).
- **What we only documented:** keyset paging measured 0.33 ms at a depth
  where offset paging takes 44.6 ms. It and a capped count are the next step
  if the data grows (Q14, Q29).

**Tasks:** T13, on top of the indexes from T4.

### §7 Cache

**The brief asks for:**
- a cache for at least one summary or another justified read;
- an expiration;
- invalidation, so data is not stale after an update;
- a reason for the choice;
- a description of what changes with several server instances.

**What we did:**
- **The cached value:** the unfiltered summary. It is the first thing
  everyone sees, it costs three full scans (92.9 ms), and it only changes
  when a status changes. From Redis it takes 3.6 ms.
- **Expiration and invalidation:** it lives for 60 seconds. A status change
  removes it, but only *after* the change has committed, never before and
  never for a failed change.
- **Several instances:** the entry lives only in Redis, with no copy kept
  inside each server (Q17a). So with several API instances, a change on one
  is seen by all of them at their next read.
- **If Redis goes down,** the API reads from the database, status changes
  still succeed, and the health check says "Degraded" (Q26).
- **Later addition:** the lookup lists, cached for 10 minutes (Q29).

**Tasks:** T10 (summary cache), T13 (lookups).

**Check it:**
- `SummaryCacheTests` runs two API hosts against one Redis, and also a Redis
  outage.
- `SummaryCacheRulesTests` proves the order: the commit first, then the
  removal.

### §8 Automated tests

**The brief asks for:** at least 4 meaningful tests, including an
integration test, a valid read or update, invalid input, and a concurrency
conflict.

**What we did:** 222 backend tests and 44 Angular tests.
- **Integration tests** use real PostgreSQL and Redis in containers
  (Testcontainers), not an in-memory fake. They go through the HTTP API the
  way a client would.
- **Each of the brief's four required kinds** is covered many times over.
  The concurrency test sends two competing changes and expects exactly one
  success, one 409 and one history row.
- **We broke the code on purpose** several times (for example, removing the
  cache, or the reload after a conflict) to check that the right tests fail.

**Tasks:** every task from T3 on. CI runs them all on every push (T2).

### §9 Work planning

**The brief asks for:**
- requirements split into clear work units, each with what is needed and
  what it produces;
- an order and dependencies, and an estimate per task;
- a clear link between the brief and the tasks;
- tasks that are not just code.

**What we did:**
- [plan.md](plan.md) has 14 tasks, each with:
  - its deliverable, its section of the brief and its dependencies;
  - an estimate, and the actual hours;
  - the proof that closes it.
- Its section 7 maps every requirement (R1–R36, plus three rules of our own
  for running and testing) to a task and a proof.
- Several tasks are not code at all: analysis (T1), data model and indexes
  (T4), performance (T13), documentation and the clean-clone check (T14).
- The same tasks are GitHub Issues on a project board, with their
  dependencies.

**Task:** T1 (and kept up to date in every task).

### §10 Code quality

**The brief asks for:**
- clear structure and readable code, and clear DTOs and mapping;
- correct dependency injection lifetimes, and correct async code;
- global error handling, and consistent validation;
- logging without sensitive data;
- no over-engineering.

**What we did:**
- **Structure:** four backend projects with fixed dependencies:
  - Core holds the rules and knows nothing about the database;
  - Infrastructure does the EF Core and PostgreSQL work;
  - Api handles only HTTP;
  - plus the tests.

  Architecture tests enforce these dependencies, and the README has a diagram
  of who does what. Controllers have no logic
  and no database access.
- **Lifetimes:**
  - the database context and the services are per request;
  - the caches, the connection pool and the clock are shared.
- **Async:** all the way down, with a CancellationToken.
- **Errors:** one global handler turns everything into ProblemDetails, with
  a stable `code` and a `traceId`.
- **Validation:** every 400 has the same shape.
- **Logging:** one line per request with the route *template*, never the
  real URL. So names, search text, titles and connection strings never reach
  the logs. A test checks this.
- **No over-engineering:**
  - no MediatR, no generic repository, no AutoMapper, no CQRS framework;
  - two narrow interfaces, each with a reason to exist;
  - warnings fail the build, and formatting is checked in CI.

**Tasks:** T2 and T3 set this up. Every later task kept to it.

### §11 Documentation

**The brief asks for:**
- run instructions, technologies and versions, and the structure;
- the database and indexes, concurrency and bulk, and the cache;
- two decisions with their alternatives;
- one limitation and one improvement;
- how AI was used and what was checked by hand.

**What we did:**
- The README covers each of these in turn. The two decisions are PostgreSQL
  vs SQL Server, and partial success vs all-or-nothing. The limitation is
  offset paging with an exact count; the improvement is keyset paging with a
  capped count.
- [ai-usage.md](ai-usage.md) logs the AI's part task by task. Every task was
  reviewed by the author before approval, and the author changed no code by
  hand (Q31).

**Task:** T14.

### Submission

**The brief asks for:** something reviewers can fully examine and run, with
no ZIP files.

**What we did:**
- **A public GitHub repository** (Q09): the code, the plan, the decisions
  and the documents in one place.
- **One command to start everything** from a clean clone. The host needs
  only Docker.
- **A clean-clone check in T14:** a fresh clone, a build with no cache, the
  start, 27 endpoint checks, a seed reset and a status change in a browser.
  It is recorded in [clean-clone.log](clean-clone.log).

---

## Part 2: The user flows

The brief describes its users in one sentence: several people working at
the same time on a large number of requests. They can **find** requests,
**filter** them, **view** them, **update their status** and **see summary
data**. Here is each of those as a person would experience it, with what
happens behind the scenes and the tasks that made it work.

### Flow 1: Opening the app

Dana opens http://localhost:8080.
- **What she sees:** the newest 25 requests, a summary strip with the totals
  (Total, Open, and a count per status), and a page counter.
- **Behind the scenes:**
  - The Angular app asks the API for page 1 and for the summary, in
    parallel.
  - The list query reads 25 rows through the `(created_at, id)` index:
    28 buffer reads, not the table.
  - The summary comes from Redis if anyone has loaded it in the last 60
    seconds and nothing has changed since.
- **Tasks:** T6, T7, T10, T11.

### Flow 2: Finding a request

Dana types "payroll" into the search box.
- **While she types:** nothing is sent. The app waits for a 300 ms pause, so
  "p-a-y-r-o-l-l" is one call, not seven.
- **If she keeps typing** after a call has started, the old call is
  cancelled and only the latest answer is shown.
- **One or two letters are ignored.** Search needs three, and the page tells
  her so.
- **On the server,** two trigram indexes find "payroll" anywhere in the
  title or the organization name, in English or Hebrew.
- **Tasks:** T6 (search in SQL, Q12), T4 (trigram indexes), T11 (debounce,
  cancelling).
- **Tests:** "waits for a pause in typing before searching", "cancels the
  older search when a newer one starts", and the Hebrew search tests.

### Flow 3: Narrowing down

Dana only wants open, high-priority requests for one organization, created
in March.
- **Combined filters:** she picks the status, the priority, the
  organization (with autocomplete) and a date range. Every filter is sent
  together, and the server combines them in one query.
- **The summary follows the filters.** It now counts only what she is
  looking at, so the totals always match the table.
- **Shortcut:** clicking a number in the summary, such as the Waiting count,
  filters the table by it.
- **Sharable views:** the view lives in the URL. She can bookmark it, send
  it to a colleague, or press Back to return to the previous view.
- **When nothing matches,** the page says so, names the search if there is
  one, and offers to clear the filters.
- **Tasks:** T6, T7, T11.

### Flow 4: Sorting and moving through the pages

Dana sorts by priority, then goes to page 3, then changes the page size to
50.
- Each click is one call. The server sorts and pages, using an index for
  each sort field.
- Changing a filter or the sort sends her back to page 1, so she never lands
  on an empty page 40.
- She can also type a page number to jump straight to it.
- **Tasks:** T6, T11.

### Flow 5: Looking at a request's history

Dana wants to know who moved request #84613 to "Waiting".
- She clicks History. A side panel shows every change, newest first: from
  which status to which, when (UTC), and by whom.
- **Tasks:** T6 (endpoint), T8 (rows written on every change), T12 (panel).

### Flow 6: Changing a status

Dana clicks the status of a "New" request.
- **The first time,** the app asks for her name, explaining that it is
  recorded in the history and is not a login. It is remembered, and she can
  change it in the header.
- **The dialog** offers only the moves the workflow allows. From "New" that
  is "In progress"; a Completed request has no button at all.
- **She saves.** The app sends the new status *and the version she saw*.
- **The server** updates the row, bumps the version and writes the history
  row in one transaction, then clears the cached totals.
- **She sees** "Request #91540 is now In progress", and the table and the
  summary refresh.
- **Tasks:** T8 (API), T10 (cache cleared after the commit), T12 (dialog,
  name prompt).

### Flow 7: When a colleague got there first

This is the flow that matters most to the brief. Dana and Yossi both open
request #91540 while it is "In progress". Yossi marks it "Waiting" and saves.
A few seconds later Dana, who still sees "In progress", tries to mark it
"Completed".
- **On the server:** Dana's request carries the old version. The conditional
  UPDATE matches no row, so nothing is written, and she gets a 409 with the
  request's current state.
- **On her screen:** the dialog does *not* retry and does not silently
  overwrite. It says: "Someone else changed this request while you had it
  open. It is now Waiting. Nothing was saved; choose again." It reloads the
  request and shows the moves allowed from "Waiting".
- **If they click at exactly the same moment,** the database decides.
  PostgreSQL makes one write wait for the other, and only one succeeds.
  Tests prove this with real parallel requests.
- **Tasks:** T8 (enforcement), T12 (the dialog's handling).
- **Tests:** `ConcurrencyTests` (one 200, one 409, one history row), and the
  status dialog's 409 tests in Angular.

### Flow 8: Changing many requests at once

Dana ticks 20 requests on the page and chooses "Change status…".
- **The dialog** offers every status that at least one of them can move to.
  It warns her how many cannot move there (Q28).
- **She sends.** Every request travels with its version. The server handles
  each one separately, with the same rules as a single change.
- **The result** comes back line by line: "Updated to In progress", "Not
  changed: someone else changed it first (now Waiting)", "Not allowed from
  Completed", "Not changed: it no longer exists".
- **Selection scope:** it covers the current page only, and is cleared when
  the page, the filters or the sort change, or after a bulk change (Q27).
  That way she has seen every row she changes, and the versions are fresh.
- **Tasks:** T9 (API), T12 (selection and dialog).

### Flow 9: Keeping an eye on the numbers

A team lead keeps the page open to watch the totals.
- **The unfiltered summary comes from Redis** in a few milliseconds.
- **After a change,** the next read is fresh, because the change removed
  the cached entry after it committed. This holds even when there are
  several API servers.
- **"Show details"** adds the open requests by priority and the top 10
  handlers.
- **Tasks:** T7, T10, T11.

### Flow 10: When something goes wrong

- **The server is slow:** a progress bar shows, and the old rows stay
  visible but dimmed, so the page does not jump.
- **A call fails:** a banner explains the problem in plain words and offers
  Retry. If there was data before, it stays under the banner, so a failed
  refresh does not look like "no requests".
- **Redis is down:** nothing visible breaks. The summary comes from the
  database, about a second slower, and status changes still work.
- **Bad input reaches the API directly,** for example from Swagger: every
  error is a ProblemDetails answer that says which field is wrong and why.
- **Tasks:** T3, T10, T11.
