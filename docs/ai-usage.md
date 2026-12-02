# AI usage

Tool: Claude Code (Anthropic, model Claude Opus 5.5).
"Manually checked" is recorded only when the author confirms it.

| Date | Task | What the AI did | What the author decided or changed | Manually checked |
|---|---|---|---|---|
| 2026-12-01 | T1 | Read the brief and the proposal; listed ambiguities and gaps in docs/questions.md; asked the questions | Answered all 28 items (e.g. Redis in Compose, five sort fields, selectable date field) | |
| 2026-12-01 | T1 | Drafted docs/plan.md (tasks, file tree, requirement mapping) | Approved the plan; kept three test projects | |
| 2026-12-01 | T2 | Installed the .NET 10 SDK (Windows via winget, WSL via dotnet-install); scaffolded the solution, Angular app, Docker Compose, CI, lint and architecture rules; ran build, format, tests and a clean Compose start | Installed Node 22; chose Docker in WSL and running tests inside WSL | |
| 2026-12-01 | T1/T2 | Made the T1 and T2 commits, pushed to the private GitHub repo, installed GitHub CLI, created Issues T1–T14 with acceptance criteria and dependencies and the Project board, updated CI actions to current majors | Created the repo, logged in to GitHub, approved the steps | |
| 2026-12-01 | T3 | Wrote the global exception handler, ProblemDetails codes, validation exception, request logging middleware and error-handling tests; fixed the route being lost on 500s | Asked to start T3 | |
| 2026-12-01 | T4 | Wrote enums, transition rules and tests, entities, EF configuration, the initial migration, the migrate mode and setup service, and schema tests; diagnosed why trigram indexes were not chosen (GIN pending list) and a Kerberos library warning | Asked to start T4 | |
| 2026-12-01 | T5 | Wrote the deterministic generator, word lists, COPY-based seeder with GIN flush, seed command and tests; checked the index test fails without the flush; ran and recorded the 100,000-row seed in Compose | Asked to start T5 | |
| 2026-12-01 | T5 | Explained the effect of moving the reference date; changed it to 2026-12-01 and re-ran tests and the Compose seed check | Asked for the change | |
| 2026-12-01 | T6 | Wrote the list/details/history API (validator, criteria, query builder, reader, controller), OpenAPI and Swagger UI, unit and integration tests against a known dataset; checked it in Compose on 100,000 rows | Asked to start T6; asked for Swagger in T6 | |
| 2026-12-01 | T7 | Wrote the aggregations and lookup endpoints, split filter and list queries, tests against the known dataset; found and fixed camelCased enum keys in the summary during the Compose check | Asked to start T7 | |
| 2026-12-01 | T8 | Raised Q25 (non-ASCII header values); wrote the status change service, conditional-update store, header user, problem mapping, PATCH endpoint, unit, integration and concurrency tests; fixed lenient percent-decoding found by a test; checked it in Compose | Answered Q25; asked to start T8 | |
| 2026-12-02 | T9 | Wrote the bulk status endpoint on top of the single-change logic, shared test fakes, unit, integration and race tests; checked a test fails with the duplicate check disabled; checked it in Compose; added a status-change section to the README | Asked to start T9 | |
| 2026-12-02 | T10 | Wrote the summary cache (HybridCache + Redis), invalidation after commit, Redis health check, unit and Redis integration tests; the outage test showed removal throws, so stopped and raised Q26; implemented the answer; found stale data after a Redis restart in the Compose check and turned Redis persistence off; checked two sabotaged versions fail the tests | Asked to start T10; answered Q26 | |
