# Requests management system (home assignment)

A system for managing requests from organizations and employers.
It is a hiring assessment: simple, correct and explainable beats complex.

## Sources of truth (highest first)
1. docs/assignment.pdf: the requirements (Hebrew)
2. docs/questions.md: my answers and approved assumptions
3. docs/proposal.md: a proposed design, open to challenge

If they conflict, tell me. An answer cannot silently override a requirement.

## Stack (proposed until I approve the plan)
- .NET 10, ASP.NET Core controllers, EF Core 10
- PostgreSQL
- Angular 22: standalone components, signals, RxJS
- xUnit, WebApplicationFactory, Testcontainers
- Docker Compose, GitHub Actions

## Running the solution (my requirement, already decided)
- The whole solution runs with Docker Compose: PostgreSQL, API and Angular
- From a clean clone, `docker compose up --build` is enough to start it;
  the host needs only Docker, not the .NET SDK or Node.js
- Database migrations run without manual steps
- Seeding 100,000 records runs through Docker Compose too, is documented
  and can be repeated
- Services wait for their dependencies using health checks
- Verify from a clean state before calling this done

## Gates before development
- Until I write "APPROVED TO PLAN": the only file you may create or edit
  is docs/questions.md
- After that, plan only. No application code or project files until I
  approve the plan
- The plan includes a folder and file tree with each file's responsibility
- Map every requirement to a task and to a test or other proof

## Questions
- docs/questions.md holds, per item: ID, brief section, question, why it
  matters, options, recommendation, blocking (yes/no), my answer, status
- Ask blocking questions first, a few at a time, then check for follow-ups
- Check the file before starting each task
- Don't code while a blocking question is open
- If a new ambiguity affects behavior or design: stop, add it, ask me
- Never treat a recommendation or the proposal as my decision

## Architecture rules
- Filtering, search, sorting, paging and aggregation run in the database
- Never load all requests into memory or send them all to the client
- The database write enforces optimistic concurrency
- A status change and its history row share one transaction
- Invalidate the cache only after a successful commit
- Return DTOs, never database entities
- Pass CancellationToken through I/O calls; async all the way
- One global error handler; return ProblemDetails
- No MediatR, generic repository, AutoMapper or CQRS framework
- No interface or layer without a concrete reason

## Code organization
- Backend projects: Api, Core, Infrastructure, Tests
- Dependencies: Api -> Core and Infrastructure; Infrastructure -> Core;
  Core references neither, and does not use EF Core
- One public C# type per file; file name matches type name
- Controllers handle HTTP only: no business logic or DbContext queries
- Single and bulk status updates share the same update logic
- Angular: group by feature; separate components, API services, state
  and models
- Components never call HttpClient directly
- Split by responsibility, not just line count; avoid tiny pointless files

## Automatic checks (set up in T2, extend as code appears)
- Warnings as errors; .editorconfig
- dotnet format --verify-no-changes
- Architecture tests for forbidden dependencies
- ESLint: max-lines warning at 250; block HttpClient in component files
- CI runs build, format, lint and tests

## Testing
- Integration tests use real PostgreSQL, not the EF in-memory provider
- Concurrency test: two competing updates give exactly one success,
  one 409 and one history row
- Write tests with the feature, not at the end

## Security and logging
- No secrets in Git; provide .env.example
- Don't log names, search text, request titles or connection strings

## Workflow
- Follow the approved task plan, one task at a time
- Stop after each task for my review
- Ask before adding a dependency or changing the design
- A task is done only when build and relevant tests pass and
  docs are updated. Report anything you could not run
- Never invent test results or performance numbers
- Record AI usage in docs/ai-usage.md. Mark something as manually
  checked only when I confirm it
- Commit or push only after I approve
- Never commit docs/assignment.pdf unless I say I may share it

## Commands
Add the real commands here once they exist and have been run:
- Run the system: `docker compose up --build` (run in WSL Ubuntu-22.04,
  where Docker lives); app http://localhost:8080, API http://localhost:5080
- Seed 100,000 records: automatic on `docker compose up` when the table is
  empty (`setup` runs `seed --if-empty`); reset to the identical data with
  `docker compose run --rm setup seed --reset`
- Backend build and tests: `dotnet build RequestsSystem.slnx`;
  `dotnet format RequestsSystem.slnx --verify-no-changes`;
  `dotnet test --solution RequestsSystem.slnx` (integration tests need
  Docker, so run tests in WSL with the SDK in `~/.dotnet`)
- New EF migration: `dotnet tool restore`, then `dotnet ef migrations add
  <Name> --project src/Infrastructure --output-dir Persistence/Migrations`
  (Compose `setup` applies migrations automatically)
- Angular build, lint and tests (in `src/web`): `npx ng lint`;
  `npx ng test --watch=false`; `npx ng build`; dev server `npx ng serve`
  (proxies /api to the API on :5080, e.g. the Compose API)
