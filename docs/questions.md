# Questions and assumptions

Sources: docs/assignment.pdf (the brief), docs/proposal.md (the proposal).
§ numbers refer to the brief's numbered sections.
Nothing here is decided until "My answer" is filled in and the status is
"Answered". A recommendation is not a decision.

Status values: Open, Answered, Superseded.

## Reading check (brief)

- Extracted with pdftotext; Hebrew text reads correctly. I could not render
  the pages as images (no renderer installed), so I have not seen any
  pictures, logos or formatting that text extraction would miss.
- Known extraction artifacts, all resolved by context: numbers appear
  reversed (`000,100` = 100,000); multi-word English terms appear in reverse
  order (`Server SQL` = SQL Server, `Success Partial` = Partial Success,
  `Update Lost` = Lost Update, `Engineering Over` = Over Engineering).
- The scoring table's two columns are interleaved in the extraction. I
  rebuilt it by row order: Backend 17, REST API 13, Angular 15, Database and
  performance 13, Audit + Concurrency 11, Work planning 8, Code quality 9,
  Cache 4, Tests 6, Documentation and submission 4 (total 100). The
  proposal's table matches.
- The brief has no deadline, time budget, company name or reviewer contact.

## Blocking questions

### Q01 · Database choice
- **Section:** Data model ("בסיס הנתונים לבחירת המועמד/ת"), §1, §6, §11
- **Question:** PostgreSQL, or SQL Server?
- **Why it matters:** Affects migrations, indexes, search, concurrency column,
  seeding and Docker images. The brief names SQL Server first (then MongoDB,
  "or another alternative"), which hints at the reviewers' home ground.
- **Options:**
  A. PostgreSQL: trigram (GIN) index makes `ILIKE '%text%'` searchable;
     small image; free.
  B. SQL Server: likely familiar to reviewers; native `rowversion`; but
     `LIKE '%text%'` cannot use a normal index and Full-Text Search matches
     words/prefixes, not substrings; heavier image (~1.5 GB, x64 only).
- **Recommendation:** A, unless you know the reviewers expect SQL Server.
  Justify it in the README as one of the two technology decisions.
- **Blocking:** Yes
- **My answer:** PostgreSQL.
- **Status:** Answered

### Q02 · Allowed status transitions
- **Section:** §2 ("מעבר סטטוס שאינו מותר")
- **Question:** Which transitions are allowed?
- **Why it matters:** The brief requires rejecting disallowed transitions but
  never defines them. Drives domain logic, error codes, tests and the UI.
- **Options:**
  A. Proposal's matrix: New→InProgress; InProgress→Waiting/Completed;
     Waiting→InProgress; Completed is final.
  B. A wider matrix, e.g. also New→Completed (closed without work) and
     Waiting→Completed; or Completed→InProgress (reopen).
  C. Any change allowed except to the same status.
- **Recommendation:** A, documented as an assumption. Also decide whether
  "same status" is an invalid transition (proposal: yes, 422).
- **Blocking:** Yes
- **My answer:** Option A, the proposal matrix. Changing to the same status is rejected.
- **Status:** Answered

### Q03 · Bulk update behaviour
- **Section:** §4
- **Question:** Partial success or all-or-nothing? And must each item carry
  an expected version?
- **Why it matters:** The brief lets you choose but requires a reason and a
  clear response. Version per item decides whether bulk can cause lost
  updates.
- **Options:**
  A. Partial success, one target status for all items, each item has
     `{ id, expectedVersion }`, one transaction per item, per-item result
     (Updated / NotFound / Conflict / InvalidTransition). (Proposal.)
  B. All-or-nothing in one transaction; any failure rolls back everything
     and returns the list of failing items.
  C. Partial success without versions (last write wins for bulk).
- **Recommendation:** A. C contradicts §2's "avoid lost update".
- **Blocking:** Yes
- **My answer:** Option A: partial success, one target status, { id, expectedVersion } per item, one transaction per item, a result per item.
- **Status:** Answered

### Q04 · Who is the user (ChangedBy)?
- **Section:** §3 (ChangedBy), §2 (multiple concurrent users)
- **Question:** The brief has no authentication. Where does `ChangedBy` come
  from?
- **Why it matters:** Audit is mandatory; adding real auth is a lot of scope
  the brief does not ask for.
- **Options:**
  A. `X-User-Name` header behind `ICurrentUser`; the Angular app lets the
     user pick or type a display name (stored locally). Documented as not
     authentication. (Proposal.)
  B. A fixed demo user ("demo-user").
  C. Real authentication (e.g. JWT with a dev identity provider).
- **Recommendation:** A. Missing or invalid header → 400. Should the name be
  restricted to a seeded list of handlers, or any non-empty string up to
  100 chars? I recommend any string, validated for length.
- **Blocking:** Yes
- **My answer:** Option A: X-User-Name header behind ICurrentUser; missing header returns 400; documented as not authentication. (Free text or a fixed list of names is still open: see Q04a.)
- **Status:** Answered

### Q04a · Allowed values for the user name (follow-up to Q04)
- **Section:** §3 (ChangedBy)
- **Question:** Can the header hold any name, or only names from a seeded list of handlers?
- **Why it matters:** Decides validation, whether ChangedBy matches AssignedTo values, and the Angular control (a text box or a dropdown).
- **Options:** A. Any trimmed string of 1–100 characters. B. One of the seeded handler names.
- **Recommendation:** A.
- **Blocking:** No (needed before T6)
- **My answer:** Option A: any trimmed text, 1–100 characters.
- **Status:** Answered

### Q05 · AssignedTo and OrganizationName as plain text?
- **Section:** Data model ("מזהה/שם מטפל", "שם הארגון/העסק"), §1 filters
- **Question:** Store them as text columns, or as separate Users and
  Organizations tables? Can a request be unassigned?
- **Why it matters:** Changes schema, filters (exact vs partial), dropdown
  sources in Angular, and aggregations.
- **Options:**
  A. Text columns; `AssignedTo` nullable (unassigned); filters match exactly;
     Angular dropdowns load distinct values from small lookup endpoints.
  B. Lookup tables with foreign keys.
- **Recommendation:** A (the brief lists them as fields of the request).
  Add an "unassigned" filter option. Also: the brief says "organizations and
  employers"; I assume no separate type field is needed.
- **Blocking:** Yes
- **My answer:** Option A: text columns, AssignedTo nullable, exact-match filters, lookup endpoints for dropdowns, an "Unassigned" filter, no organization or employer type field.
- **Status:** Answered

### Q06 · Seeding inside Docker Compose
- **Section:** Data ("יש לאפשר יצירה חוזרת של נתוני הבדיקה"), §6; CLAUDE.md
- **Question:** Should `docker compose up --build` seed automatically, or is
  seeding a separate documented command? What does "repeatable" mean?
- **Why it matters:** Reviewer experience, startup time, and whether data
  is identical between runs (performance numbers depend on it).
- **Options:**
  A. `up` migrates and seeds only if the table is empty; a separate
     `docker compose run --rm seed --reset` wipes and reseeds. Fixed random
     seed, so the data is the same every time.
  B. `up` never seeds; only the explicit command does.
  C. Every `up` reseeds.
- **Recommendation:** A. Reset deletes history too. Reference date: fixed or
  "now"? I recommend fixed, so the data is fully reproducible.
- **Blocking:** Yes
- **My answer:** Option A: seed automatically when empty; a separate reset command; fixed random seed and fixed reference date; reset also deletes history.
- **Status:** Answered

### Q07 · Scope: create, edit and delete requests
- **Section:** "המשימה", §1–§5
- **Question:** Are creating, editing (title, priority, assignee) or deleting
  requests out of scope?
- **Why it matters:** The brief lists only find, filter, view, update status
  and view summaries. Extra CRUD adds work the brief does not score.
- **Options:** A. Out of scope (status change only). B. Add create and/or
  reassign.
- **Recommendation:** A, stated in the README.
- **Blocking:** Yes
- **My answer:** Option A: out of scope; only status changes.
- **Status:** Answered

### Q08 · Framework versions
- **Section:** §11 ("טכנולוגיות וגרסאות"); CLAUDE.md stack; proposal
- **Question:** Which exact versions?
- **Why it matters:** The proposal says Angular 22 is the "current major". By
  Angular's six-month cadence, v23 may have shipped around November 2026; I
  have not verified this. .NET 10 is LTS; .NET 11 (STS) may also be out.
- **Options:** A. Latest LTS/stable at the start of T2, checked then.
  B. Keep .NET 10 and Angular 22 as written.
- **Recommendation:** A for Angular (latest stable major); .NET 10 LTS. I
  will verify current versions before T2 and report.
- **Blocking:** Yes (before T2)
- **My answer:** Option B: keep .NET 10 and Angular 22 as written. Checked during T2 (2026-12-01): npm `latest` for @angular/cli is 22.3.0, so Angular 22 is the current major.
- **Status:** Answered

### Q09 · Submission and access
- **Section:** "אופן ההגשה"
- **Question:** Where will the repository live (GitHub public, or private
  with reviewer access)? Is there a deadline or time budget?
- **Why it matters:** The brief leaves the format to you but rejects ZIP and
  email attachments and scores accessibility. CI (GitHub Actions) and the
  work-plan board assume GitHub. The proposal estimates ~54 hours.
- **Options:** A. Public GitHub repo. B. Private GitHub repo shared with
  reviewers' accounts. C. Other host.
- **Recommendation:** A or B on GitHub. Please give the deadline so the plan
  can be cut to fit.
- **Blocking:** Yes (affects plan size)
- **My answer:** Public GitHub repository. No deadline was stated.
- **Status:** Answered

## Non-blocking questions (recommendation used as default only after you approve)

### Q10 · HTTP codes for update errors
- **Section:** §2
- **Question:** Codes for: unknown status value, disallowed transition,
  stale version, missing request?
- **Why it matters:** The brief asks for "appropriate" codes and "clear
  validation". Tests and Angular handling depend on them.
- **Options:** Invalid status value 400; disallowed transition 422 or 409 or
  400; stale version 409; missing 404.
- **Recommendation:** 400 / 422 / 409 / 404, all ProblemDetails with a stable
  `code`. Version check before transition check (proposal), so a stale
  client always gets 409.
- **Blocking:** No
- **My answer:** 400 for an invalid status value, 422 for a disallowed transition, 409 for a stale version, 404 for a missing request. Version is checked before the transition. ProblemDetails with a stable code.
- **Status:** Answered

### Q11 · Date range filter
- **Section:** §1 ("טווח תאריכים")
- **Question:** Range over CreatedAt or UpdatedAt? Date or date-time? Which
  time zone?
- **Why it matters:** "Date range" is unspecified. Israel time vs UTC shifts
  day boundaries.
- **Options:** A. CreatedAt only; `createdFrom` inclusive, `createdTo`
  exclusive; UTC in the API; Angular picks dates in local time and converts.
  B. Allow choosing the date field.
- **Recommendation:** A.
- **Blocking:** No
- **My answer:** Option B: the user chooses CreatedAt or UpdatedAt. Details in Q11a.
- **Status:** Answered

### Q11a · Date range details (follow-up to Q11)
- **Section:** §1
- **Question:** What API shape and defaults should the choosable date field use?
- **Why it matters:** It sets the API contract and needs index support for UpdatedAt ranges.
- **Options:** A. `dateField=createdAt|updatedAt` (default createdAt), `dateFrom` inclusive, `dateTo` exclusive, UTC; dateFrom/dateTo without dateField uses createdAt; dateFrom >= dateTo returns 400. B. Four separate parameters (createdFrom/To, updatedFrom/To) that can be combined.
- **Recommendation:** A.
- **Blocking:** No
- **My answer:** Option A: dateField=createdAt|updatedAt (default createdAt), dateFrom inclusive, dateTo exclusive, UTC, dateFrom >= dateTo returns 400.
- **Status:** Answered

### Q12 · Text search rules
- **Section:** §1 ("חיפוש טקסטואלי")
- **Question:** Substring or word match? Case-insensitive? Minimum length?
- **Why it matters:** The proposal requires 3–100 characters (trigram index
  needs 3). The brief sets no minimum; rejecting 1–2 characters is a UX
  choice.
- **Options:** A. Substring, case-insensitive, over Title OR
  OrganizationName, 3–100 chars, 1–2 chars → 400 (Angular does not send
  them). B. Allow any length and accept a slow scan for short terms.
- **Recommendation:** A, and test Hebrew.
- **Blocking:** No
- **My answer:** Option A: case-insensitive substring over Title OR OrganizationName, 3–100 characters, 1–2 characters return 400, Hebrew tested.
- **Status:** Answered

### Q13 · Sort fields and priority order
- **Section:** §1 ("לפחות שלושה שדות")
- **Question:** Which fields? How does priority sort?
- **Options:** CreatedAt, UpdatedAt, Priority (+ optionally Status, Title).
- **Recommendation:** The three, plus `id` as a tie-breaker. Priority sorts
  by severity (Low < Medium < High), not alphabetically. Default: CreatedAt
  desc.
- **Blocking:** No
- **My answer:** Five fields: CreatedAt, UpdatedAt, Priority, Status, Title. Tie-breaker is id; Priority sorts by severity; default is CreatedAt descending. Status order and Title collation are in Q13a.
- **Status:** Answered

### Q13a · Status order and Title collation (follow-up to Q13)
- **Section:** §1
- **Question:** How should Status and Title sort?
- **Why it matters:** Status is stored as a number, so its order must be chosen on purpose. Title sorting depends on the database collation: under "C" collation, Hebrew sorts after all Latin text and uppercase before lowercase.
- **Options:** Status: A. workflow order (New, InProgress, Waiting, Completed); B. alphabetical by name. Title: A. ICU collation (case-insensitive, natural order for Hebrew and English) on the Title column, with a (title, id) index; B. the database default collation.
- **Recommendation:** Status by workflow order. Title uses an ICU collation with an index, checked with EXPLAIN.
- **Blocking:** No
- **My answer:** Status in workflow order; Title with an ICU collation and a (title, id) index.
- **Status:** Answered

### Q14 · Paging contract
- **Section:** §1 ("Pagination", "הגבלת Page Size")
- **Question:** Offset or keyset? Total count? Invalid values?
- **Recommendation:** Offset paging with total count; default 25, max 100;
  invalid values → 400, not clamped. Document keyset as the improvement.
- **Blocking:** No
- **My answer:** Offset paging with totalCount; default 25, maximum 100; invalid values return 400; keyset paging documented as the improvement.
- **Status:** Answered

### Q15 · Which aggregations, and do they follow filters?
- **Section:** §1 ("לפחות שני Aggregations"), §5, §7
- **Question:** Which summaries? Do they apply the current list filters?
- **Options:** A. Count by status, open by priority, top 10 assignees by
  open; accept the same filters; cache only the unfiltered result.
  B. Unfiltered only (simpler; the cached summary is the whole dashboard).
- **Recommendation:** A. "Open" = not Completed.
- **Blocking:** No
- **My answer:** Option A: count by status, open by priority, top 10 assignees by open requests; they accept the list filters; only the unfiltered result is cached; open means not Completed.
- **Status:** Answered

### Q16 · Version column and Id type
- **Section:** Data model ("RowVersion / Version")
- **Question:** Integer version or database-generated value? Id type?
- **Recommendation:** Integer `version` incremented by the conditional
  update (works the same in PostgreSQL and SQL Server); integer identity
  Id. Version exposed to the client as a number.
- **Blocking:** No
- **My answer:** Integer version incremented by the conditional update; integer identity Id.
- **Status:** Answered

### Q17 · Cache scope and scale-out
- **Section:** §7
- **Question:** Cache what, how long, and implement or only describe
  multi-instance support?
- **Why it matters:** The brief asks for a description of multi-instance
  changes, not an implementation. Adding Redis is extra scope.
- **Recommendation:** HybridCache (in-memory) for the unfiltered summary,
  60 s expiry, invalidated after a successful commit. Describe Redis /
  backplane in the README; do not add Redis to Compose.
- **Blocking:** No
- **My answer:** Add Redis to Docker Compose as well (not just describe it). Details in Q17a.
- **Status:** Answered

### Q17a · How to use Redis (follow-up to Q17)
- **Section:** §7
- **Question:** How should Redis fit into the cache, and what happens if it is down?
- **Why it matters:** HybridCache keeps a local in-memory copy on each server. Removing a key clears Redis and the local copy on that server only, so other servers can serve stale totals until their copy expires. This also adds a dependency (StackExchange.Redis package, Redis image) that needs your approval.
- **Options:** A. HybridCache with Redis as the shared layer; turn off the local copy for the summary key so every server reads Redis; if Redis is down, log a warning and read from the database. B. HybridCache with Redis, keeping a short local copy (e.g. 5 s) and documenting that lag. C. Plain IDistributedCache (Redis) without HybridCache.
- **Recommendation:** A. Integration tests run against a Redis container as well.
- **Blocking:** No (needed before T8)
- **My answer:** Option A: HybridCache with Redis as the shared layer; local copy off for the summary key; fall back to the database with a warning when Redis is down; tests use a Redis container. Dependency approved.
- **Status:** Answered

### Q18 · Performance evidence and k6
- **Section:** §6
- **Question:** Is `EXPLAIN (ANALYZE, BUFFERS)` before/after indexes enough,
  or also a load test (k6)?
- **Why it matters:** The brief needs "at least one" measure. k6 is a new
  tool/dependency.
- **Recommendation:** EXPLAIN plus timings for the list (with search) and
  uncached aggregations. k6 only if time allows, run via Docker.
- **Blocking:** No
- **My answer:** EXPLAIN (ANALYZE, BUFFERS) before and after the indexes, plus timings for the list with search and the uncached aggregations. k6 only if time allows.
- **Status:** Answered

### Q19 · Work plan format for reviewers
- **Section:** §9
- **Question:** GitHub Issues + Project board, or a Markdown plan in the repo
  (or both)?
- **Why it matters:** Worth 8 points; the brief leaves format open. CLAUDE.md
  also requires an internal plan mapping requirements to tasks and tests.
- **Recommendation:** `docs/plan.md` as the source (tasks, deliverables,
  dependencies, estimates, brief mapping, actual hours), mirrored to GitHub
  Issues if the repo is on GitHub.
- **Blocking:** No
- **My answer:** docs/plan.md as the source, mirrored to GitHub Issues on a Project board.
- **Status:** Answered

### Q20 · UI language and direction
- **Section:** §5
- **Question:** English LTR, or Hebrew RTL UI?
- **Why it matters:** Layout, labels and date formats; data includes Hebrew.
- **Recommendation:** English LTR UI, with Hebrew data rendered correctly
  (`dir="auto"` on text cells).
- **Blocking:** No (before T11)
- **My answer:** English LTR UI; Hebrew data shown with dir="auto".
- **Status:** Answered

### Q21 · Bulk UI in Angular
- **Section:** §4, §5
- **Question:** Does Angular need a bulk-update UI?
- **Why it matters:** §5 does not list it; §4 is API-only.
- **Recommendation:** A small multi-select + "change status" action showing
  per-item results, only if time allows. Otherwise API only.
- **Blocking:** No
- **My answer:** Yes: a small bulk UI with multi-select, a target status, and a result per item.
- **Status:** Answered

### Q22 · Angular test runner and UI library
- **Section:** §5, §8
- **Question:** Default Angular test runner? Any component library (e.g.
  Angular Material)?
- **Recommendation:** The Angular CLI's current default runner; plain CSS or
  Angular Material only if you approve the dependency.
- **Blocking:** No
- **My answer:** The Angular 22 CLI default test runner; Angular Material (dependency approved).
- **Status:** Answered

### Q23 · Hosted demo
- **Section:** "אופן ההגשה"
- **Question:** Provide a hosted demo?
- **Recommendation:** No; Docker Compose is enough.
- **Blocking:** No
- **My answer:** No hosted demo; Docker Compose only.
- **Status:** Answered

## Gaps and disagreements: brief vs. proposal

### Q24 · Notes on the proposal (for your review, not decisions)
- **Section:** proposal.md
- **Points:**
  1. Proposal says "Submit a Git repository link"; the brief leaves the
     format open and only rejects ZIP/attachments. Git is our choice (Q09).
  2. Proposal's "Angular 22, current major" may be out of date (Q08).
  3. Transition matrix, 422 code, same-status rejection, 3-character search
     minimum, 400 instead of clamping, single target status in bulk, and
     X-User-Name are proposal assumptions, not brief requirements
     (Q02–Q04, Q10, Q12, Q14).
  4. Proposal does not say how seeding is triggered in Compose, or that
     migrations run automatically; CLAUDE.md requires both (Q06).
  5. Proposal lists aggregation filters but caches only the unfiltered
     result; fine, but say so in the README (Q15).
  6. The brief asks for "a description" of multi-instance cache changes; the
     proposal correctly does not implement Redis (Q17).
  7. CLAUDE.md forbids committing docs/assignment.pdf; the README should
     still link each requirement to its task without the PDF. No conflict,
     just noted.
  8. Proposal's "54 hours" is an estimate with no deadline from the brief
     (Q09).
- **Blocking:** No
- **My answer:** Points noted. Do not update proposal.md; questions.md overrides the proposal where they differ.
- **Status:** Answered

## Found during development

### Q25 · Non-ASCII user names in the X-User-Name header
- **Section:** §3 (ChangedBy); follows Q04 and Q04a
- **Question:** How should a Hebrew (non-ASCII) user name travel in the
  `X-User-Name` header?
- **Why it matters:** HTTP header values are limited to ISO-8859-1. Browsers
  refuse to send Hebrew characters in a header (fetch throws), and the seed
  data has Hebrew handler names. Q04a allows any text, so the format must be
  defined before T8 and T12.
- **Options:**
  A. The client percent-encodes the name as UTF-8 (`encodeURIComponent`);
     the API decodes it. ASCII names look the same; a literal `%` must be
     encoded too (the Angular client always encodes).
  B. Restrict user names to ASCII (changes Q04a).
  C. Send `changedBy` in the request body instead of a header (changes Q04).
- **Recommendation:** A. It keeps Q04 and Q04a, and it is one line on each side.
  Invalid encoding → 400.
- **Blocking:** Yes (T8)
- **My answer:** Option A: the client percent-encodes the name as UTF-8; the API decodes it; invalid encoding returns 400.
- **Status:** Answered

### Q26 · Redis outage: removal fails, and each call waits 5 s
- **Section:** §7; follows Q17a ("if Redis is down, log a warning and read
  from the database")
- **Question:** HybridCache does not fully tolerate a Redis outage. What
  should we add?
- **Why it matters:** Found by the T10 outage test (Redis stopped mid-test):
  1. Reading the summary: HybridCache logs an error and loads it from the
     database. Correct, but only after the Redis client's 5 s timeout.
  2. Storing it: logged, no effect on the response (same 5 s cost).
  3. Removing it after a committed status change: `RemoveAsync` throws, so
     the client gets 500 although the change was saved; a retry then gets
     409. This breaks Q17a.
  The plan says to stop and ask before adding a wrapper.
- **Options:**
  A. In `SummaryCache.RemoveAsync`, catch Redis errors, log a warning and
     carry on (the change is already committed). Also lower the Redis client
     timeouts in the connection string (connect and command 1 s), so an
     outage costs about 1 s per call instead of 5 s. Staleness: if Redis
     comes back still holding an old entry, it can be served until its 60 s
     expiry. Documented.
  B. A, plus a short circuit breaker: after a Redis failure, skip Redis
     for 30 s and go straight to the database. No waiting during an outage,
     but more code and state to explain.
  C. Leave it: a status change returns 500 while Redis is down.
- **Recommendation:** A. Small, keeps every committed change a 200, and the
  remaining cost (about 1 s per summary read during an outage) is bounded
  and documented. B is better under a long outage but adds a component the
  brief does not ask for.
- **Blocking:** Yes (T10)
- **My answer:** Option A: catch Redis errors on removal and log a warning (the change still returns 200); lower the Redis connect and command timeouts to 1 s; document the possible stale entry (up to 60 s) after Redis recovers.
- **Status:** Answered

### Q27 · Bulk selection scope in Angular
- **Section:** §5; follows Q21 (bulk UI with multi-select) and Q03
- **Question:** Can the user select requests across pages and filters, or
  only on the page shown?
- **Why it matters:** Each bulk item carries the version the user saw. A
  selection kept across pages holds versions that may be old, and rows the
  user can no longer see. The API takes at most 100 items; a page holds at
  most 100 rows.
- **Options:**
  A. Current page only: selection is cleared when the page, sort, filters or
     search change, and after a bulk change.
  B. Keep the selection across pages and filters (up to 100), with a
     "n selected" bar and a way to review it.
- **Recommendation:** A. Simple, the user sees every row they change, the
  versions are fresh, and it fits the 100-item limit by construction.
- **Blocking:** Yes (T12)
- **My answer:** Option A: current page only; selection is cleared when the page, sort, filters or search change, and after a bulk change.
- **Status:** Answered

### Q28 · Target statuses offered in the bulk dialog
- **Section:** §4, §5; follows Q02 (allowed transitions) and Q21
- **Question:** The selected rows can be in different statuses. Which target
  statuses does the bulk dialog offer, and what happens to rows that cannot
  move there?
- **Why it matters:** Q21 asks for a result per item; the API answers
  InvalidTransition for rows that cannot move (Q03).
- **Options:**
  A. Offer every status that at least one selected row can move to. Before
     sending, say how many selected rows cannot move there; send them anyway,
     and the result lists them as "not allowed".
  B. Same choices as A, but leave out the rows that cannot move (they are
     not sent and listed as skipped).
  C. Offer only statuses that every selected row can move to.
- **Recommendation:** A. The warning comes first, nothing is hidden, and the
  per-item result matches what the API decided (the server stays the only
  judge of transitions).
- **Blocking:** Yes (T12)
- **My answer:** Option A: offer every status at least one selected row can move to; warn how many cannot move there; send them anyway and show them as "not allowed" in the result.
- **Status:** Answered

### Q29 · Cache the filter lookups too (T13 finding)
- **Section:** §6, §7; changes Q15/Q17 ("only the unfiltered summary is cached")
- **Question:** T13 measured the two lookups (distinct handlers and
  organizations) at about 50 ms each in the database, by full scan; indexes do
  not help. Cache them as well?
- **Why it matters:** The app fetches both each time it opens. The values
  change only when the data does: there is no create or edit (Q07), and a
  status change never changes a name. Only a `seed --reset` with a different
  `--count` could change them.
- **Options:**
  A. Cache both lists in HybridCache (Redis plus the local copy, since nothing
     needs to remove them) for 10 minutes; no invalidation.
  B. Keep them uncached.
  Also measured and documented, not implemented: keyset paging, capped or
  estimated counts, an index on (status, id).
- **Recommendation:** A. Keep offset paging (Q14); document keyset paging and
  capped counts as the next step.
- **Blocking:** No
- **My answer:** As recommended: keep offset paging and only document keyset
  paging and capped counts; cache the lookups (option A).
- **Status:** Answered

### Q30 · Actual hours per task
- **Section:** §9 (estimates are required; actual hours are not)
- **Question:** The plan's task table has an empty "Actual" column. Will you
  give the actual hours, or should the column go?
- **Why it matters:** I cannot know your hours, and I must not invent
  numbers. An empty column looks unfinished.
- **Options:** A. You give hours per task and I fill them in. B. Remove the
  column and keep the estimates only. C. One total only.
- **Recommendation:** A if you tracked them, otherwise B.
- **Blocking:** Yes (T14)
- **My answer:** Option A: I will give the hours per task.
- **Status:** Answered. Hours given on 2026-12-03 for all tasks: T1 4, T2 5, T3 2, T4 2, T5 3, T6 4, T7 3, T8 4, T9 2, T10 3, T11 8, T12 3, T13 2; T14 3 (48 in total).

### Q31 · What the author checked or changed by hand (AI section)
- **Section:** §11 ("which parts used AI, and what was checked or changed
  manually")
- **Question:** docs/ai-usage.md records what the AI did and what you
  decided, but the "Manually checked" column is filled only for T12. What did
  you review, test or change yourself?
- **Why it matters:** §11 requires it, and CLAUDE.md lets me mark something
  as manually checked only when you confirm it.
- **Options:** A. You write a few lines (overall or per task) and I put them
  in the README and the table, word for word or lightly edited. B. I ask you
  task by task. C. Leave the column empty, and the README says only what the
  table shows.
- **Recommendation:** A.
- **Blocking:** Yes (T14)
- **My answer:** I checked all the tasks before approving them. I have not changed anything manually. The only change I was responsible for was in T11, where I used Impeccable and asked you to make changes accordingly.
- **Status:** Answered

### Q32 · Making the repository public
- **Section:** Submission; Q09 (public GitHub repo)
- **Question:** The repository is private today. When and by whom should it
  become public?
- **Why it matters:** Reviewers need access, and going public cannot really
  be undone (clones, caches). I checked the history: docs/assignment.pdf was
  never committed and no secrets are in it. CLAUDE.md, PRODUCT.md,
  docs/proposal.md and docs/questions.md are committed and would be visible.
- **Options:** A. I make it public at the end of T14, after the clean-clone
  check and your review. B. You do it yourself. C. Keep it private and add
  the reviewers as collaborators.
- **Recommendation:** A, after your final review.
- **Blocking:** No (needed only at the end of T14)
- **My answer:** Option B: I will make it public myself.
- **Status:** Answered

### Q33 · Clear 400 for an unknown status name in a JSON body (found in the final check against the brief)
- **Section:** §2 ("a status that is not valid … clear Validation"), §10
- **Question:** `PATCH …/status` with `"newStatus": "Foo"` (or the same in
  bulk) returns 400. But its message is the framework's raw JSON error,
  which names an internal C# type
  (`RequestsSystem.Core.StatusChanges.ChangeStatusRequest`), plus a confusing
  "The body field is required." A numeric value (99) already gets the clear
  message "Required: New, InProgress, Waiting or Completed."
- **Why it matters:** §2 asks for clear validation of an invalid status. The
  raw message is unclear and exposes internal names.
- **Options:**
  A. A tolerant enum reader for request bodies: an unknown name becomes "no
     value", so Core's own check answers it exactly like 99 ("Required: New,
     InProgress, Waiting or Completed."). Small, one place, and single and
     bulk share it.
  B. Rewrite every JSON-conversion error in the automatic 400: drop the
     internal type and the "body field is required" line, and say "Not a
     valid value" for that field. More general, but it cannot list the
     allowed statuses.
  C. Leave it as it is.
- **Recommendation:** A, with tests for single and bulk.
- **Blocking:** Yes (for this fix)
- **My answer:** Option A (after checking where the brief asks for it: §2, "a status that is not valid … clear Validation").
- **Status:** Answered. Done: `LenientNullableEnumConverterFactory` (Api/Json), only for `RequestStatus`; the OpenAPI document is unchanged.
