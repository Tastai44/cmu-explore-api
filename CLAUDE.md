# CLAUDE.md

**Read `BACKEND_PLAN.md` first.** It is the agreed plan: stack, layout, auth, data model (§6), routes (§7),
authorization rules (§8) and phases (§10). Follow it; if something in it looks wrong, say so before changing course.
Build one phase at a time (BACKEND_PLAN.md §10): each ends with build + tests passing and its own commit.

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
dotnet run --project src/CmuExplore.API      # http://localhost:5080 (Development: migrates, seeds, Swagger at /swagger)
docker compose up -d --build                 # database + API on http://localhost:8080
curl http://localhost:8080/health            # -> Healthy
docker compose down                          # stop (add -v to delete the database and image volumes and reseed)
dotnet run --project src/CmuExplore.API -- migrate               # also: grant-admin <email>, revoke-admin <email> (API/Cli)

# Migrations (dotnet tool restore once). The app runs in Development so it finds the dev connection string.
dotnet ef migrations add <Name> --project src/CmuExplore.Infrastructure --startup-project src/CmuExplore.API --output-dir Persistence/Migrations -- --environment Development
dotnet ef database update --project src/CmuExplore.Infrastructure --startup-project src/CmuExplore.API -- --environment Development
```
Postgres for this repo is on host port **5433**; JobTracker's uses 5432. Leave other projects' containers alone.

## Architecture rules
- **The API mirrors the frontend's `DataApi` contract.** Every method in `api.ts` maps to the route written next
  to it, **under `/api`** (`/api/posts`, `/api/users/{id}/friends` …), and behaves like `local/repositories.ts`
  (filters, sort order, cascades, host rules). `/health`, `/swagger` and `/openapi/v1.json` stay at the root.
  When a route or behaviour has to differ, note it in BACKEND_PLAN.md ("As built") and tell the user.
- **The JSON keeps the frontend interface shapes** (`src/interface/*`): camelCase, the same field names (including
  odd ones like `createAt`, `ageRage`, `updateAt`), the same id fields (`uid`, `id`, `eventId`, `gId`,
  `conversationId`, `notiId`) and the same date formats. Database tables are normalised; DTOs reshape them.
- **Authorization is always checked on the server.** Never trust a user id, owner, role or `actionBy` from the
  request body or query: take the caller from the token. Each rule in BACKEND_PLAN.md §8 needs an integration test.
- `PATCH` accepts an allow-list of editable fields per resource. Lists (likes, comments, members …) change only
  through their sub-routes.
- Layers: `Domain` (entities with private setters and factory methods, no EF, no ASP.NET) ← `Application` (use
  cases, DTOs, validators, authorization rules) ← `Infrastructure` (EF Core, Npgsql, seed, storage) ← `API`
  (controllers, auth, error handling). Controllers stay thin.
- **Data model:** `src/CmuExplore.Infrastructure/Persistence` (configurations, migrations, `Seed/DevelopmentSeeder.cs`).
  Deletes cascade in the database; content owned by a user is `ON DELETE RESTRICT`. Change the model only with a
  migration (`MigrationTests` fails if the model and migrations differ). The seed mirrors the frontend's `seed.ts`:
  keep the ids in step with it.
- Ids are strings (`EntityId`): Supabase UUIDs, seed ids, or 20-hex-character ids like the frontend's `newId()`.
- **Auth:** `src/CmuExplore.API/Authentication`. The caller is `ICurrentUser` (token `sub`); admin checks use the
  `Admin` policy, which reads `users.role` from the database. Every endpoint needs a token unless `[AllowAnonymous]`.
  In tests, `factory.CreateClientFor(userId)` sends a Supabase-style token (`TestTokens`); seed users work as callers.
- **JSON dates:** timestamps are ISO-8601 UTC (`ApiFormats.Timestamp`); post `date` is M/D/YYYY, event dates
  YYYY-MM-DD and times HH:mm (`ApiFormats`).
- Errors are RFC 7807 problem details. Throw `NotFoundException` (404), `ForbiddenException` (403) or
  `ConflictException` (409) from `Application/Common/Exceptions`; `GlobalExceptionHandler` maps them. A missing
  record is 404 (the client maps it to `undefined`).
- Endpoints are ASP.NET Core controllers, one per resource, in `src/CmuExplore.API/Controllers`.
- **Files:** `Application/Files` (`IFileService`, `IFileStorage`, image sniffing), `Infrastructure/Storage` (local disk, or an
  S3 bucket such as Supabase Storage with `Storage:Provider=S3`).
  `GET /api/files/{name}` is the only anonymous resource route. File names must stay URL-safe (`StoredFile.IsValidName`).
- **Live updates:** `ChangePublishingInterceptor` (Infrastructure) maps saved entities to the frontend's table names and
  publishes them through `IChangePublisher` (`API/Realtime`, SignalR hub `/api/hubs/changes`). A new entity type needs
  a line in its `TablesFor` switch, including the tables its database cascades reach.
- **Deploy (phase 8, BACKEND_PLAN.md §13):** Render Blueprint `render.yaml` (free plan: migrations at startup, since free
  instances have no pre-deploy step; paid: `migrate` as the pre-deploy command). Production never seeds; admins come from
  `grant-admin`. Behind a proxy set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. CI is `.github/workflows/ci.yml`.
- Swagger UI and the OpenAPI document exist in Development only. `/api/dev/token` (phase 2) exists in Development
  only. The seed never runs in Production.

## Conventions
- **Secrets come only from environment variables.** Never commit real credentials, keys or connection strings.
  The only credentials in the repo are the local Postgres password and the dev token signing key in `docker-compose.yml` and
  `appsettings.Development.json`, and they must stay marked dev-only.
- **Every setting is listed in `.env.example`** (and in README's configuration table). Add it there in the same
  change that introduces the setting.
- Package versions follow JobTracker (`D:/Personal Projects/JobTracker`): EF Core / ASP.NET 9.0.10, Npgsql EF 9.0.4,
  xUnit 2.9.2, Testcontainers 4.7.0. Keep versions consistent across projects.
- File-scoped namespaces, primary constructors, `sealed` classes by default, nullable enabled (see `.editorconfig`).
- Integration tests run against real PostgreSQL via `PostgresApiFactory` (migrated and seeded); don't replace it
  with an in-memory provider. Tests that add data use `TestData` builders with unique ids and leave seed rows alone.
- Finish each phase with build + tests passing (0 warnings), a report, and a commit.
