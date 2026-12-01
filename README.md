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
```

## Project documents

- [docs/plan.md](docs/plan.md): work plan, tasks, requirement mapping
- [docs/questions.md](docs/questions.md): questions, decisions and assumptions
- [docs/ai-usage.md](docs/ai-usage.md): how AI tools were used
