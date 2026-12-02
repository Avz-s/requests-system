#!/usr/bin/env bash
# Measures the API's main queries on the seeded data (docs/performance.md).
#
# Run from the repository root while `docker compose up` is running:
#   bash docs/performance/measure.sh
# Needs bash, curl and Docker. Writes raw output to docs/performance/raw/.
#
# 1. EXPLAIN (ANALYZE, BUFFERS) of each query, with all indexes and then without the
#    secondary ones. "Without" drops them inside a transaction that is rolled back,
#    so nothing changes on disk. One warm-up run, then five; the median is reported.
# 2. HTTP timings (curl time_total) of each endpoint on the API container (port 5080):
#    three warm-up calls, then 30; median and p95. Since Q29 the lookups are cached, so
#    their lines here time the cached path; the database cost is in the EXPLAIN part.
#
# Side effect: step 2 changes the status of request 1 thirty times (InProgress <->
# Waiting), which adds 30 history rows and raises its version. Restore the seed with
#   docker compose run --rm setup seed --reset
set -euo pipefail

OUT=docs/performance/raw
API=http://localhost:5080/api
RUNS=5
HTTP_RUNS=30
mkdir -p "$OUT"

psql_db() { docker compose exec -T db psql -U "${POSTGRES_USER:-requests}" -d "${POSTGRES_DB:-requests}" -X -q -P pager=off "$@"; }

# The SQL is what EF Core sends (taken from PostgreSQL's statement log), with the
# parameters written in. Name | SQL.
COLS="r.id, r.title, r.organization_name, r.status, r.priority, r.assigned_to, r.created_at, r.updated_at, r.version"
SEARCH_PAYROLL="(r.title ILIKE '%payroll%' ESCAPE '\\' OR r.organization_name ILIKE '%payroll%' ESCAPE '\\')"
SEARCH_FOR="(r.title ILIKE '%for%' ESCAPE '\\' OR r.organization_name ILIKE '%for%' ESCAPE '\\')"
ORG_DATES="r.organization_name = 'Negev Foods Inc' AND r.created_at >= '2026-01-01 00:00:00+00' AND r.created_at < '2026-07-01 00:00:00+00'"
QUERIES=(
  "list_default_count|SELECT count(*)::int FROM requests AS r"
  "list_default_page|SELECT $COLS FROM requests AS r ORDER BY r.created_at DESC, r.id DESC LIMIT 25 OFFSET 0"
  "list_search_status_count|SELECT count(*)::int FROM requests AS r WHERE r.status = ANY ('{1,2}') AND $SEARCH_PAYROLL"
  "list_search_status_page|SELECT $COLS FROM requests AS r WHERE r.status = ANY ('{1,2}') AND $SEARCH_PAYROLL ORDER BY r.title, r.id LIMIT 25 OFFSET 0"
  "list_broad_search_count|SELECT count(*)::int FROM requests AS r WHERE $SEARCH_FOR"
  "list_broad_search_page|SELECT $COLS FROM requests AS r WHERE $SEARCH_FOR ORDER BY r.created_at DESC, r.id DESC LIMIT 25 OFFSET 0"
  "list_organization_count|SELECT count(*)::int FROM requests AS r WHERE r.organization_name = 'Negev Foods Inc'"
  "list_organization_page|SELECT $COLS FROM requests AS r WHERE r.organization_name = 'Negev Foods Inc' ORDER BY r.created_at DESC, r.id DESC LIMIT 25 OFFSET 0"
  "list_assignee_page|SELECT $COLS FROM requests AS r WHERE r.assigned_to = 'Yossi Mizrahi' ORDER BY r.created_at DESC, r.id DESC LIMIT 25 OFFSET 0"
  "list_sort_updated_page|SELECT $COLS FROM requests AS r ORDER BY r.updated_at DESC, r.id DESC LIMIT 25 OFFSET 0"
  "list_sort_priority_page|SELECT $COLS FROM requests AS r ORDER BY r.priority DESC, r.id DESC LIMIT 25 OFFSET 0"
  "list_sort_status_page|SELECT $COLS FROM requests AS r ORDER BY r.status, r.id LIMIT 25 OFFSET 0"
  "list_offset_50k|SELECT $COLS FROM requests AS r ORDER BY r.created_at DESC, r.id DESC LIMIT 25 OFFSET 49975"
  "list_offset_100k|SELECT $COLS FROM requests AS r ORDER BY r.created_at DESC, r.id DESC LIMIT 25 OFFSET 99975"
  "list_keyset_50k|SELECT $COLS FROM requests AS r WHERE (r.created_at, r.id) < (:'cursor_at'::timestamptz, :cursor_id) ORDER BY r.created_at DESC, r.id DESC LIMIT 25"
  "summary_by_status|SELECT r.status, count(*)::int FROM requests AS r GROUP BY r.status"
  "summary_open_by_priority|SELECT r.priority, count(*)::int FROM requests AS r WHERE r.status <> 4 GROUP BY r.priority"
  "summary_top_assignees|SELECT r.assigned_to, count(*)::int FROM requests AS r WHERE r.status <> 4 AND r.assigned_to IS NOT NULL GROUP BY r.assigned_to ORDER BY count(*)::int DESC, r.assigned_to LIMIT 10"
  "summary_org_dates_by_status|SELECT r.status, count(*)::int FROM requests AS r WHERE $ORG_DATES GROUP BY r.status"
  "history_one_request|SELECT h.id, h.previous_status, h.new_status, h.changed_at, h.changed_by FROM request_status_history AS h WHERE h.request_id = 54321 ORDER BY h.changed_at, h.id"
  "lookup_assignees|SELECT DISTINCT r.assigned_to FROM requests AS r WHERE r.assigned_to IS NOT NULL ORDER BY r.assigned_to"
  "lookup_organizations|SELECT DISTINCT r.organization_name FROM requests AS r ORDER BY r.organization_name"
  "status_update_row|UPDATE requests SET status = 2, updated_at = now(), version = version + 1 WHERE id = 54321 AND version = (SELECT version FROM requests WHERE id = 54321)"
)

# Keyset cursor: the last row of page 2000 in the default sort, i.e. the row before OFFSET 49975 + 25.
read -r CURSOR_AT CURSOR_ID < <(psql_db -At -F ' ' -c \
  "SELECT to_char(created_at AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS.US\"Z\"'), id FROM requests ORDER BY created_at DESC, id DESC OFFSET 49999 LIMIT 1")
DROP_SECONDARY=$(psql_db -At -c "SELECT string_agg('DROP INDEX ' || i.indexrelid::regclass::text, '; ') || ';'
  FROM pg_index i JOIN pg_class c ON c.oid = i.indrelid
  WHERE c.relname IN ('requests', 'request_status_history') AND NOT i.indisprimary")

explain_all() {
  local mode=$1 drop=$2 file="$OUT/explain-$1-indexes.txt"
  {
    echo "# EXPLAIN (ANALYZE, BUFFERS), $mode secondary indexes. $(date -u +%Y-%m-%dT%H:%M:%SZ)"
    echo "# Each query: 1 warm-up + $RUNS runs; the plan shown is the last run; median of Execution Time."
    echo "# Keyset cursor: ($CURSOR_AT, $CURSOR_ID)"
  } > "$file"
  for entry in "${QUERIES[@]}"; do
    local name=${entry%%|*} sql=${entry#*|} times=() plan=""
    for i in $(seq 0 "$RUNS"); do
      plan=$( { echo "\\set cursor_at '$CURSOR_AT'"; echo "\\set cursor_id $CURSOR_ID"
                echo "BEGIN;"; echo "$drop"; echo "EXPLAIN (ANALYZE, BUFFERS) $sql;"; echo "ROLLBACK;"; } | psql_db)
      [ "$i" -gt 0 ] && times+=("$(echo "$plan" | sed -n 's/.*Execution Time: \([0-9.]*\) ms/\1/p')")
    done
    local median
    median=$(printf '%s\n' "${times[@]}" | sort -n | sed -n "$(( (RUNS + 1) / 2 ))p")
    printf '%-30s %-8s median %8s ms   runs: %s\n' "$name" "$mode" "$median" "${times[*]}" | tee -a "$OUT/explain-summary.txt"
    { echo; echo "## $name  (median $median ms; runs: ${times[*]})"; echo "$sql;"; echo "$plan"; } >> "$file"
  done
}

http_stats() { sort -n | awk '{a[NR]=$1} END {printf "median %6.1f ms   p95 %6.1f ms   min %6.1f ms   max %6.1f ms\n",
  a[int((NR+1)/2)]*1000, a[int(NR*0.95+0.999)]*1000, a[1]*1000, a[NR]*1000}'; }

http_get() {
  local name=$1 url=$2 code
  for _ in 1 2 3; do curl -s -o /dev/null "$url"; done
  code=$(curl -s -o /dev/null -w '%{http_code}' "$url")
  printf '%-40s %s   ' "$name" "$code"
  for _ in $(seq "$HTTP_RUNS"); do curl -s -o /dev/null -w '%{time_total}\n' "$url"; done | http_stats
}

http_all() {
  echo "# HTTP timings (curl time_total, $HTTP_RUNS calls after 3 warm-ups). $(date -u +%Y-%m-%dT%H:%M:%SZ)"
  http_get "GET list, default (page 1)"            "$API/requests?page=1&pageSize=25"
  http_get "GET list, search+status, sort title"   "$API/requests?search=payroll&status=New&status=InProgress&sortBy=title&sortDir=asc&page=1&pageSize=25"
  http_get "GET list, broad search 'for'"          "$API/requests?search=for&page=1&pageSize=25"
  http_get "GET list, organization filter"         "$API/requests?organizationName=Negev%20Foods%20Inc&page=1&pageSize=25"
  http_get "GET list, sort status"                 "$API/requests?sortBy=status&sortDir=asc&page=1&pageSize=25"
  http_get "GET list, page 2000 (offset 49975)"    "$API/requests?page=2000&pageSize=25"
  http_get "GET list, page 4000 (offset 99975)"    "$API/requests?page=4000&pageSize=25"
  http_get "GET aggregations, unfiltered (cached)" "$API/requests/aggregations"
  http_get "GET aggregations, status=New"          "$API/requests/aggregations?status=New"
  http_get "GET aggregations, org + date range"    "$API/requests/aggregations?organizationName=Negev%20Foods%20Inc&dateFrom=2026-01-01&dateTo=2026-07-01"
  http_get "GET history of one request"            "$API/requests/54321/history"
  http_get "GET lookups/organizations"             "$API/lookups/organizations"
  http_get "GET lookups/assignees"                 "$API/lookups/assignees"

  # The unfiltered summary is cached; empty Redis before each call to time the database path.
  printf '%-40s %s   ' "GET aggregations, unfiltered, cache empty" "200"
  for i in $(seq $((HTTP_RUNS + 3))); do
    docker compose exec -T redis redis-cli FLUSHALL > /dev/null
    t=$(curl -s -o /dev/null -w '%{time_total}' "$API/requests/aggregations")
    [ "$i" -gt 3 ] && echo "$t"
  done | http_stats

  # Status change: alternate InProgress <-> Waiting on request 1, tracking its version.
  local id=1 body version status next result
  body=$(curl -s "$API/requests/$id")
  version=$(echo "$body" | sed -n 's/.*"version":\([0-9]*\).*/\1/p')
  status=$(echo "$body" | sed -n 's/.*"status":"\([A-Za-z]*\)".*/\1/p')
  case $status in InProgress|Waiting) ;; *) echo "request $id is $status; status change not timed"; return ;; esac
  printf '%-40s %s   ' "PATCH status of request $id" "200"
  for _ in $(seq "$HTTP_RUNS"); do
    if [ "$status" = InProgress ]; then next=Waiting; else next=InProgress; fi
    result=$(curl -s -o /dev/null -w '%{http_code} %{time_total}' -X PATCH \
      -H 'Content-Type: application/json' -H 'X-User-Name: perf-check' \
      -d "{\"newStatus\":\"$next\",\"expectedVersion\":$version}" "$API/requests/$id/status")
    [ "${result%% *}" = 200 ] || { echo "unexpected response: $result" >&2; exit 1; }
    echo "${result#* }"; version=$((version + 1)); status=$next
  done | http_stats
}

: > "$OUT/explain-summary.txt"
explain_all with ""
explain_all without "$DROP_SECONDARY"
http_all | tee "$OUT/http.txt"
{
  echo "# Sizes after the run"
  psql_db -c "SELECT c.relname AS table_name, i.indexrelid::regclass AS index_name, pg_size_pretty(pg_relation_size(i.indexrelid)) AS size
    FROM pg_index i JOIN pg_class c ON c.oid = i.indrelid
    WHERE c.relname IN ('requests', 'request_status_history') ORDER BY 1, pg_relation_size(i.indexrelid) DESC" \
    -c "SELECT relname AS table_name, pg_size_pretty(pg_relation_size(oid)) AS heap, pg_size_pretty(pg_indexes_size(oid)) AS indexes, reltuples::bigint AS estimated_rows
    FROM pg_class WHERE relname IN ('requests', 'request_status_history')" \
    -c "SELECT version()" -c "SHOW shared_buffers" -c "SHOW work_mem"
} > "$OUT/sizes.txt"
echo "Done. Raw output in $OUT/"
