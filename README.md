# Requests management system

Home assignment: a system for managing requests from organizations and
employers. ASP.NET Core (.NET 10) API, PostgreSQL, Redis and Angular 22,
all started with Docker Compose.

> Work in progress. The full documentation (design, indexes, concurrency,
> cache, performance, decisions, AI usage) is completed in task T14 of
> [docs/plan.md](docs/plan.md).

## Run

Requires only Docker (with Compose v2).

```bash
docker compose up --build
```

- App: http://localhost:8080
- API: http://localhost:5080 (health: `/health/live`, `/health/ready`)
- API documentation (Swagger UI): http://localhost:5080/swagger
  (OpenAPI document: http://localhost:5080/openapi/v1.json)

On first start the one-off `setup` container applies the database
migrations and loads 100,000 test requests (about 20 seconds); the API
starts after it finishes. Later starts keep the existing data.

Reset the data to the original 100,000 requests (identical every time):

```bash
docker compose run --rm setup seed --reset
```

Optional: copy `.env.example` to `.env` to change ports or credentials.
Stop and remove data: `docker compose down --volumes`.

## Using the app

http://localhost:8080 shows the requests with a summary at the top. Search
(title or organization, at least 3 characters), filters, sorting and paging
all run on the server; the page only ever holds one page of rows. The
current view is kept in the URL, so it can be bookmarked or shared, and the
back button works. Dates are shown and filtered in UTC; both days of the
date range are included. Selecting a count in the summary (a status, Open,
or under "Show details" a priority or handler) filters the table by it;
"Open" means New, In progress or Waiting.

To change a status, select the status of a request in the table (Completed
is final, so it has no button). The first change asks for your name, which is
recorded in the history (it is not a login; change it in the header). If
someone else changed the request first, the dialog says so, shows its current
status and lets you choose again; nothing is retried for you. "History" shows
every change of a request. To change several at once, tick them (current page
only) and choose "Change status…": you get a result for each request.

## Changing status

Status changes need an `X-User-Name` header (the name, percent-encoded as
UTF-8, e.g. `encodeURIComponent(name)`); it is stored as `ChangedBy` in the
history. This is not authentication.

- `PATCH /api/requests/{id}/status` with `{ "newStatus", "expectedVersion" }`:
  200 with the updated request; 404 if it does not exist; 409 if someone
  changed it since you read it (nothing is written; the answer has the current
  version and status); 422 if the transition is not allowed.
- `POST /api/requests/bulk-status` with `{ "newStatus", "items": [{ "id",
  "expectedVersion" }] }`, 1 to 100 distinct ids. Partial success: each item
  is checked and saved on its own, exactly like a single change, so one
  failing item does not block the others. The answer is 200 with totals and
  one outcome per item (`Updated`, `NotFound`, `Conflict`,
  `InvalidTransition`) in the order sent. An invalid body is 400 and changes
  nothing.

Allowed transitions: New → InProgress; InProgress → Waiting or Completed;
Waiting → InProgress. Completed is final.

## Summary cache

`GET /api/requests/aggregations` without filters is the dashboard's first
view: three aggregate queries over every request, while the totals change
only when a status changes. That one answer is cached in Redis for 60
seconds. Filtered summaries are always computed by the database.

- **Fresh after changes:** a status change removes the cached entry after
  its transaction commits (a bulk call removes it once).
- **Several API instances:** the entry lives only in Redis (no in-memory
  copy per instance), so a change on one instance is seen by all of them on
  their next read.
- **Redis down:** the summary is read from the database (about 1 s slower,
  the Redis timeout), status changes still succeed and log a warning, and
  `/health/ready` reports `Degraded` with HTTP 200. Redis keeps no data on
  disk, so it restarts empty.
- **Limits:** if a removal fails while Redis is unreachable from one
  instance only, or after `seed --reset`, totals can be up to 60 seconds old.
- **Filter lookups:** the handler and organization lists
  (`/api/lookups/...`) are also cached, for 10 minutes, with an in-memory
  copy per instance (Q29). Nothing in the app changes a name, so nothing
  removes them. Each list costs a full scan, which took about 50 ms on
  100,000 rows; see [docs/performance.md](docs/performance.md).

## Develop and test

Requires the .NET 10 SDK, Node.js 22 and Docker (integration tests start
PostgreSQL with Testcontainers).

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

## Project documents

- [docs/plan.md](docs/plan.md): work plan, tasks, requirement mapping
- [docs/questions.md](docs/questions.md): questions, decisions and assumptions
- [docs/performance.md](docs/performance.md): measurements on 100,000 rows, indexes, bottlenecks
- [docs/ai-usage.md](docs/ai-usage.md): how AI tools were used
