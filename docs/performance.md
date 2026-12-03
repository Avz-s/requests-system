# Performance on 100,000 requests

Task T13. Brief §6: at least two API operations measured on 100,000 rows with a
query plan or a metric; which indexes exist and why; one bottleneck and one
improvement. Every number below comes from one run of
[performance/measure.sh](performance/measure.sh) on 2026-12-02, except the
cached lookup timings, which were taken after improvement 3 was implemented. The
raw output is in [performance/raw/](performance/raw/). Nothing here is an
estimate.

## How it was measured

- **Data:** the seed (`seed --reset`): 100,000 requests and 289,234 history rows.
  Table `requests` is 13 MB, and its indexes take 59 MB
  ([raw/sizes.txt](performance/raw/sizes.txt)).
- **SQL:** the exact statements EF Core sends. I captured them from PostgreSQL's
  log (`log_min_duration_statement = 0`, switched on for a few calls and then
  reset) and wrote the parameter values into the SQL.
- **Plans:** each query ran under `EXPLAIN (ANALYZE, BUFFERS)`: one warm-up run,
  then five. The tables show the median `Execution Time`. "Without indexes" means
  every secondary index of `requests` and `request_status_history` was dropped
  inside a transaction that was then rolled back. The primary keys stayed. The
  data was in memory (`shared hit`) in both cases, so the comparison is about
  plans, not disk reads.
- **HTTP:** `curl` timed each call against the API container (port 5080, no
  nginx): three warm-up calls, then 30. Times are from the client side and
  include JSON serialization and the local network.
- **Machine:**
  - Intel Core i7-8550U (4 cores, 8 threads, 1.8 GHz), a 2017 laptop CPU.
  - Docker Engine 29.10 in WSL 2 (Ubuntu 22.04), which has 8 CPUs and 7.7 GiB.
  - PostgreSQL 18.7 with its default settings (`shared_buffers` 128 MB,
    `work_mem` 4 MB), and Redis 8.
  - Everything ran on the same machine.
- **Caveats:**
  - `EXPLAIN ANALYZE` adds timing overhead to each row it processes. That is
    why the three summary queries add up to more than the HTTP call that runs
    all three.
  - A single run on one laptop shows the shape of the costs, not production
    numbers.
  - k6 was not run (Q18: optional).

## Indexes and why each exists

All of them are in `RequestEntityConfiguration` and `StatusHistoryEntityConfiguration`,
created by the initial migration.

| Index | Serves | Used by (measured below) |
|---|---|---|
| `ix_requests_created_at_id` (created_at, id) | Default sort (newest first); created-date range | Default list, deep offset, keyset |
| `ix_requests_updated_at_id` (updated_at, id) | Sort and range on updated date | Sort by updated |
| `ix_requests_priority_id` (priority, id) | Sort by priority | Sort by priority |
| `ix_requests_title_id` (title, id), ICU collation | Sort by title | Search + status, sorted by title |
| `ix_requests_status_created_at_id` (status, created_at, id) | Status filter, newest first | Sort by status (partly) |
| `ix_requests_assigned_to_created_at_id` | Assignee filter, newest first | Assignee filter |
| `ix_requests_organization_name_created_at_id` | Organization filter (+ date range), newest first | Organization filter, filtered summary |
| `ix_requests_title_trgm` (GIN, pg_trgm) | `ILIKE '%text%'` on title | Every search |
| `ix_requests_organization_name_trgm` (GIN, pg_trgm) | `ILIKE '%text%'` on organization | Every search (the OR needs both sides indexed, or it falls back to a full scan) |
| `ix_request_status_history_request_id_changed_at_id` | History of one request, in order | History |

The id at the end of each sort index matches the API's tie-breaker (`ORDER BY x, id`),
so the index returns rows already in final order and `LIMIT` stops after 25.

**Unused indexes:** none. Each index above was chosen by at least one of the
measured queries, so I dropped none. Their cost is real, though:

- **Size:** 59 MB of indexes on a 13 MB table.
- **Slower status changes:** one status change took 2.34 ms with the indexes
  and 0.55 ms without, at the database level. Changing `status` and
  `updated_at` rewrites the entries in every index on those columns. At the
  HTTP level a status change took 13.1 ms in total, so the indexes are a small
  part of it.

## Results: query plans with and without indexes

Median `Execution Time` in ms, from
[raw/explain-summary.txt](performance/raw/explain-summary.txt). Full plans:
[with](performance/raw/explain-with-indexes.txt),
[without](performance/raw/explain-without-indexes.txt).

| Query (as the API runs it) | With indexes | Without | Plan with indexes |
|---|---:|---:|---|
| List, default sort, page 1: rows | 0.34 | 26.9 | Index Scan Backward on created_at_id, stops at 25 rows (28 buffers) |
| List, default: `COUNT(*)` | 21.5 | 23.4 | Seq Scan: no index helps an unfiltered count |
| Search "payroll" + 2 statuses, sort title: count | 16.8 | 193.0 | BitmapOr of both trigram indexes, 3,943 candidates |
| Search "payroll" + 2 statuses, sort title: rows | 16.7 | 191.0 | Walks title_id in order, filters until 25 match |
| Broad search "for" (33,549 matches): count | 100.9 | 324.2 | Trigram bitmap, then rechecks 33,549 rows |
| Broad search "for": rows | 0.92 | 317.8 | Walks created_at_id; matches are common, so 25 come quickly |
| Organization filter: count | 1.36 | 16.9 | Index-only range on organization_created_at_id |
| Organization filter: rows | 0.31 | 17.0 | Same index, already newest first |
| Assignee filter: rows | 0.37 | 19.8 | assigned_to_created_at_id |
| Sort by updated: rows | 0.31 | 29.4 | updated_at_id |
| Sort by priority: rows | 0.10 | 32.3 | priority_id |
| Sort by status: rows | 24.9 | 27.9 | Incremental sort over status_created_at_id (no (status, id) index) |
| Page 2000, `OFFSET 49975` | 44.6 | 101.2 | Reads and discards 49,975 index rows |
| Page 4000, `OFFSET 99975` | 84.8 | 123.8 | Reads and discards 99,975 index rows |
| Same page as 2000, keyset `WHERE (created_at, id) < cursor` | 0.33 | 25.5 | Index range starts at the cursor, reads 25 rows |
| Summary, by status (unfiltered) | 43.8 | 43.9 | Seq Scan + HashAggregate |
| Summary, open by priority (unfiltered) | 36.5 | 36.1 | Seq Scan + HashAggregate |
| Summary, top 10 assignees (unfiltered) | 39.5 | 41.7 | Seq Scan + HashAggregate + top-N sort |
| Summary by status, organization + 6-month range | 3.14 | 19.3 | Bitmap on organization_created_at_id (751 rows) |
| History of one request | 0.13 | 28.0 | history request_id_changed_at_id |
| Lookup: distinct assignees | 50.1 | 50.2 | Seq Scan + HashAggregate (40 values) |
| Lookup: distinct organizations | 51.1 | 51.5 | Seq Scan + HashAggregate (300 values) |
| Status change: `UPDATE … WHERE id AND version` | 2.34 | 0.55 | Primary key; the extra time is index maintenance |

Example: the default list page, with and without its index.

```
-- with ix_requests_created_at_id
Limit  (actual time=0.117..0.293 rows=25)
  Buffers: shared hit=28
  ->  Index Scan Backward using ix_requests_created_at_id on requests r  (actual rows=25)
Execution Time: 0.337 ms

-- without
Limit  (actual time=22.416..26.748 rows=25)
  Buffers: shared hit=1713
  ->  Gather Merge
        ->  Sort  Sort Key: created_at DESC, id DESC  Sort Method: top-N heapsort
              ->  Parallel Seq Scan on requests r  (actual rows=50000 loops=2)
Execution Time: 26.903 ms
```

## Results: HTTP timings

From [raw/http.txt](performance/raw/http.txt), 30 calls each. The two "after Q29"
rows come from a second run after the lookups were cached
([raw/http-lookups-cached.txt](performance/raw/http-lookups-cached.txt)).

| Call | Median ms | p95 ms |
|---|---:|---:|
| `GET /api/requests` (page 1, default sort) | 13.5 | 20.1 |
| `GET /api/requests?search=payroll&status=New&status=InProgress&sortBy=title` | 34.3 | 37.7 |
| `GET /api/requests?search=for` (33,549 matches) | 92.3 | 95.8 |
| `GET /api/requests?organizationName=…` | 6.3 | 8.6 |
| `GET /api/requests?sortBy=status` | 31.5 | 54.0 |
| `GET /api/requests?page=2000` | 48.3 | 56.7 |
| `GET /api/requests?page=4000` (last page) | 82.0 | 95.8 |
| `GET /api/requests/aggregations` (unfiltered, from Redis) | 3.6 | 4.2 |
| `GET /api/requests/aggregations` (unfiltered, Redis emptied before each call) | 92.9 | 119.4 |
| `GET /api/requests/aggregations?status=New` (filtered, never cached) | 37.8 | 42.1 |
| `GET /api/requests/aggregations?organizationName=…&dateFrom=…&dateTo=…` | 11.3 | 14.0 |
| `GET /api/requests/54321/history` | 4.0 | 4.5 |
| `GET /api/lookups/organizations`, before Q29 (no cache) | 41.1 | 79.4 |
| `GET /api/lookups/organizations`, after Q29 (cached) | 4.2 | 5.6 |
| `GET /api/lookups/assignees`, before Q29 (no cache) | 40.6 | 71.3 |
| `GET /api/lookups/assignees`, after Q29 (cached) | 3.3 | 5.4 |
| `PATCH /api/requests/1/status` (incl. history row and cache removal) | 13.1 | 16.3 |

## How the full table is never loaded

- **Lists:**
  - Every list call is two SQL statements: `COUNT(*)` with the filters, then
    the filtered, sorted page with `LIMIT 25 OFFSET n`.
  - The plans above show the `Limit` node inside PostgreSQL. With the indexes,
    the default page reads 28 buffers, not the table.
  - At most `pageSize` (≤ 100) rows leave the database.
- **Summary:** `GROUP BY` returns 4 + 4 + 10 rows. The counting happens in the
  database.
- **Lookups:** `SELECT DISTINCT` returns 40 or 300 strings.

## Bottlenecks

1. **`COUNT(*)` on every list call.**
   - With no filter it is a full scan: 21.5 ms, and no index helps.
   - With a broad search it is worse: "for" matches 33,549 rows, so the count
     takes 100.9 ms, while fetching the page itself takes 0.92 ms. The count
     is most of the 92.3 ms HTTP time.
   - Short search terms (3 letters is the minimum, Q12) are the worst case for
     trigram indexes. Common trigrams match many rows, and each match is
     rechecked.
2. **Deep `OFFSET`.**
   - The cost grows with the page number: 0.34 ms for page 1, 44.6 ms for
     page 2000 and 84.8 ms for page 4000. PostgreSQL reads every skipped row.
   - The UI can reach these pages through "last page" and the page jump.
3. **Unfiltered aggregations.**
   - Three full scans, 92.9 ms over HTTP when nothing is cached. Indexes do
     not help, because every row counts.
   - This is the reason for the cache (Q17): with a hit in Redis the call
     takes 3.6 ms.
   - Filtered summaries are not cached. They are fast when the filter is
     selective (11.3 ms for one organization) and slower when it is broad
     (37.8 ms for status=New).
4. **Lookups.** Distinct assignees and organizations take about 50 ms in the
   database (about 41 ms over HTTP) and the app fetches both each time it opens. My plan
   (§3, item 7) expected an index scan. In fact PostgreSQL chose a sequential
   scan with HashAggregate, and the indexes made no difference (50.1 vs
   50.2 ms). **Fixed by improvement 3 (Q29):** the lists are now cached, and a
   call takes 4.2 ms (organizations) and 3.3 ms (assignees) over HTTP.
5. **Sort by status** has no matching index: 24.9 ms instead of under 1 ms.
   The planner uses status_created_at_id and reads 20,088 rows (the 20,087 New
   requests and one more) to sort them by id and find the first 25.

## Improvements

Decision (Q29): keep offset paging, implement improvement 3, and leave 1, 2
and 4 as documented next steps.

| # | Change | Expected effect, from the measurements | Cost |
|---|---|---|---|
| 1 | **Keyset paging** for next/previous: `WHERE (created_at, id) < (cursor)` | Page 2000 measured at 0.33 ms instead of 44.6 ms; constant for any depth | API contract changes (cursor instead of page number); no "jump to page n"; one cursor shape per sort field |
| 2 | **Stop counting exactly**: count at most e.g. 10,001 rows (`SELECT count(*) FROM (… LIMIT 10001)`) and show "10,000+", or use the planner estimate for unfiltered lists | Removes most of the 21.5 ms (unfiltered) and 100.9 ms (broad search) count cost | The UI shows an approximate total; the last page is unknown |
| 3 | **Cache the lookups. Done (Q29):** `LookupCache`, HybridCache (Redis + local copy), 10 minutes, nothing removes them, since status changes do not change names | Measured after the change: 41.1 → 4.2 ms and 40.6 → 3.3 ms (HTTP median) | Names changed by a future write path, or by a reseed with different data, appear up to 10 minutes late |
| 4 | **Index (status, id)** for sort by status | Should make it a 25-row index scan like the other sorts (not measured) | Another index to maintain on every status change |

Why offset paging stays: the brief asks for paging with a total, and Q14 chose
offset. With 25 rows per page, the slow deep pages are reached only on purpose
(last page, page jump), and their median here is under 100 ms (82.0 ms for the
last page). Keyset
paging and capped counts are the next step if the data grows.

## Reproduce

```bash
docker compose up --build -d
bash docs/performance/measure.sh          # writes docs/performance/raw/
docker compose run --rm setup seed --reset   # the script changes request 1; this restores the seed
```
