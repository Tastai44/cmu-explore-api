# CLAUDE.md

**Read `BACKEND_PLAN.md` first.** It is the agreed plan: stack, layout, auth, data model (§6), routes (§7),
authorization rules (§8) and phases (§10). Follow it; if something in it looks wrong, say so before changing course.
Build one phase at a time and don't start the next phase until the user has reviewed the current one.

The frontend lives in `D:/Personal Projects/project_end_cmu_community` (read it, never edit it from here):
- `src/data/api.ts`: the `DataApi` contract, with the REST route next to each method
- `src/interface/*`: the JSON shapes the API must return
- `src/data/local/repositories.ts`: the current behaviour (filters, sorting, cascades, group host rules)
- `src/data/local/seed.ts`: the seed data, with the ids the server must reuse
- `CODEBASE_MAP.md` §4 (data layer) and §5 (data model)

## Commands
```sh
dotnet build                                 # must finish with 0 warnings
dotnet test                                  # needs Docker (Testcontainers PostgreSQL)
docker compose up -d postgres                # database only, on localhost:5433
dotnet run --project src/CmuExplore.API      # http://localhost:5080 (Development, Swagger at /swagger)
docker compose up -d --build                 # database + API on http://localhost:8080
curl http://localhost:8080/health            # -> Healthy
docker compose down                          # stop (add -v to delete the database volume)
```
Postgres for this repo is on host port **5433**; JobTracker's uses 5432. Leave other projects' containers alone.

## Architecture rules
- **The API mirrors the frontend's `DataApi` contract.** Every method in `api.ts` maps to the route written next
  to it, with no `/api` prefix, and behaves like `local/repositories.ts` (filters, sort order, cascades, host rules).
  When a route or behaviour has to differ, note it in BACKEND_PLAN.md and tell the user.
- **The JSON keeps the frontend interface shapes** (`src/interface/*`): camelCase, the same field names (including
  odd ones like `createAt`, `ageRage`, `updateAt`), the same id fields (`uid`, `id`, `eventId`, `gId`,
  `conversationId`, `notiId`) and the same date formats. Database tables are normalised; DTOs reshape them.
- **Authorization is always checked on the server.** Never trust a user id, owner, role or `actionBy` from the
  request body or query: take the caller from the token. Each rule in BACKEND_PLAN.md §8 needs an integration test.
- `PATCH` accepts an allow-list of editable fields per resource. Lists (likes, comments, members …) change only
  through their sub-routes.
- Layers: `Domain` (no EF, no ASP.NET) ← `Application` (use cases, DTOs, validators, authorization rules) ←
  `Infrastructure` (EF Core, Npgsql, storage) ← `API` (controllers, auth, error handling). Controllers stay thin.
- Errors are RFC 7807 problem details. Throw `NotFoundException` (404), `ForbiddenException` (403) or
  `ConflictException` (409) from `Application/Common/Exceptions`; `GlobalExceptionHandler` maps them. A missing
  record is 404 (the client maps it to `undefined`).
- Endpoints are ASP.NET Core controllers, one per resource, in `src/CmuExplore.API/Controllers`.
- Swagger UI and the OpenAPI document exist in Development only. `/dev/token` (phase 2) exists in Development only.

## Conventions
- **Secrets come only from environment variables.** Never commit real credentials, keys or connection strings.
  The only credentials in the repo are the local Postgres ones in `docker-compose.yml` and
  `appsettings.Development.json`, and they must stay marked dev-only.
- **Every setting is listed in `.env.example`** (and in README's configuration table). Add it there in the same
  change that introduces the setting.
- Package versions follow JobTracker (`D:/Personal Projects/JobTracker`): EF Core / ASP.NET 9.0.10, Npgsql EF 9.0.4,
  xUnit 2.9.2, Testcontainers 4.7.0. Keep versions consistent across projects.
- File-scoped namespaces, primary constructors, `sealed` classes by default, nullable enabled (see `.editorconfig`).
- Integration tests run against real PostgreSQL via `PostgresApiFactory`; don't replace it with an in-memory provider.
- Don't commit or push; the user commits. Finish each phase with a report and a suggested commit message.
