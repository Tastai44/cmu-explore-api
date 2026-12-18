# CMU Explore API

The backend for **CMU Explore**, a student social network. It is an ASP.NET Core (.NET 9) HTTP API backed by
PostgreSQL. It implements the frontend's `DataApi` contract (`src/data/api.ts` in the `project_end_cmu_community`
repo), so the frontend can switch from its temporary in-browser store to this API without UI changes.

The plan, the data model, the routes and the build phases are in [BACKEND_PLAN.md](BACKEND_PLAN.md).

> **Status: phases 0-7.** The frontend (branch `feature/http-data-api`) talks to it when `VITE_API_URL` is set and gets live updates over SignalR. The API migrates and seeds PostgreSQL in development, validates Supabase tokens,
> has a dev-only sign-in for the demo accounts, serves every read and write route with its authorization rules, and
> stores images (local folder or Docker volume) and pushes "table changed" events over SignalR.

## Requirements

- .NET SDK 9.0.306 (pinned in `global.json`; later 9.0.3xx feature bands also work)
- Docker Desktop (for PostgreSQL, the compose stack and the integration tests)

## Run it

**Everything in Docker** (database + API):

```sh
docker compose up -d --build
curl http://localhost:8080/health     # -> Healthy
```

- API: http://localhost:8080 (resource routes under `/api`; Swagger UI at http://localhost:8080/swagger)
- PostgreSQL: `localhost:5433`, database/user `cmu_explore`, password `cmu_explore_dev` (dev-only)

**API from source, database in Docker** (for debugging):

```sh
docker compose up -d postgres
dotnet run --project src/CmuExplore.API   # http://localhost:5080, Swagger UI at /swagger
```

`dotnet run` uses the `Development` environment and the dev-only connection string in
`src/CmuExplore.API/appsettings.Development.json`.

**Stop:**

```sh
docker compose down        # keeps the database volume
docker compose down -v     # also deletes the database and image volumes (the next start migrates and seeds again)
```

## Database

- **Migrations** run on startup when `Database__MigrateOnStartup=true` (Development and the compose stack).
  Elsewhere, apply them with `dotnet ef database update` (run `dotnet tool restore` first; see CLAUDE.md for the
  full commands).
- **Seed data:** when `Database__SeedOnStartup=true` and the database has no users, the API loads the frontend's
  sample data (`src/data/local/seed.ts`) with the same ids: 4 users (`seed-alice`, `seed-bob`, `seed-chai`,
  `seed-admin`), 5 posts, 1 event, 1 group, a direct chat, a group chat and 1 notification. The seed never runs in
  Production. The sample images come with file storage in phase 5.
- The schema is in `src/CmuExplore.Infrastructure/Persistence`; BACKEND_PLAN.md §6 describes it. Deletes cascade in
  the database (a post takes its likes, comments, shares, reports, saves and notifications with it; a group takes its
  posts, members, chat and chat notifications).

## Build and test

```sh
dotnet build
dotnet test     # the integration tests start their own PostgreSQL container, so Docker must be running
```

## Endpoints

| Route | Auth | What |
|---|---|---|
| `GET /health` | public | `200 Healthy` when the API is up and PostgreSQL answers, `503 Unhealthy` otherwise |
| `GET /swagger`, `GET /openapi/v1.json` | public | Swagger UI and the OpenAPI document, **Development only** |
| `POST /api/dev/token` `{ email, uid? }` | public | **Development only.** A 60-minute bearer token for an existing account (e.g. `alice@example.com`); for an unknown email, `uid` names the new account (then `PUT /api/users/me` creates it) |
| `PUT /api/users/me` `{ firstName?, lastName? }` | token | Creates the caller's profile on first sign-in (201) or returns it (200); marks them active |

Read routes (all need a token; the caller only gets what they may see, see BACKEND_PLAN.md §8):

| Route | Filters |
|---|---|
| `GET /api/users`, `/api/users/{id}` | `uids` (comma-separated or repeated), `excludeUid`, `sort=firstName_desc` |
| `GET /api/posts`, `/api/posts/{id}` | `owner`, `participant`, `groupId`, `hashTagTopic`, `date`, `dateFrom`, `dateTo` (M/D/YYYY) |
| `GET /api/events`, `/api/events/{id}` | `owner`, `topic`, `sort=created` or `startDate` |
| `GET /api/groups`, `/api/groups/{id}`, `/api/groups/{id}/messages` | `member`, `hostId` |
| `GET /api/conversations/direct`, `/direct/{id}` | `participant` |
| `GET /api/conversations/group`, `/group/{id}` | `participant`, `groupId` |
| `GET /api/notifications`, `/{id}` | `receiverId`, `contentId` |
| `GET /api/message-notifications`, `/{id}` | `receiverId` |
| `GET /api/group-message-notifications`, `/{id}` | `receiverId`, `groupId` |

Write routes (the caller comes from the token; BACKEND_PLAN.md §8 lists who may do what):

| Resource | Routes |
|---|---|
| Users | `PATCH /api/users/{id}` (yourself), `POST /api/users/{id}/friends` `{ friendId }`, `DELETE /api/users/{id}/friends/{friendId}`, `PUT`/`DELETE /api/users/{id}/saved-posts/{postId}` |
| Posts | `POST /api/posts`, `PATCH`/`DELETE /api/posts/{id}`, `POST /likes`, `DELETE /likes/{uid}`, `POST`/`PUT /comments`, `PATCH`/`DELETE /comments/{commentId}`, `POST /shares`, `DELETE /shares/{shareId}`, `POST /reports`, `DELETE /reports/{reportId}` (admin) |
| Events | `POST /api/events`, `PATCH`/`DELETE /api/events/{id}`, `POST /interests`, `DELETE /interests/{uid}`, `POST /shares`, `DELETE /shares/{shareId}`, `POST /reports`, `DELETE /reports/{reportId}` (admin) |
| Groups | `POST /api/groups`, `PATCH`/`DELETE /api/groups/{id}` (host), `POST /members` `{ uids }`, `DELETE /members/{uid}`, `POST /messages`, `POST /messages/participants` |
| Chats | `POST /api/conversations/direct/messages` `{ receiverId, content }` |
| Notifications | `POST /api/notifications`, `PATCH`/`DELETE /api/notifications/{id}`, `DELETE /api/notifications?contentId=`, `PUT /api/message-notifications`, `PATCH /api/message-notifications/{id}`, `PUT /api/group-message-notifications`, `PATCH /api/group-message-notifications/{id}` |

Files (kept in a folder, or in Supabase Storage / any S3 bucket with `Storage__Provider=S3`): `POST /api/files` (multipart `name` + `file`; JPEG, PNG, GIF, WebP or HEIC up to 10 MB; replace only your own),
`GET /api/files` (the image URLs) and `GET /api/files/{name}` (**public**, so `<img>` works).

Live updates: a SignalR hub at `/api/hubs/changes` (token in the `Authorization` header or `?access_token=`) sends
`changed(tables)` after every write, e.g. `["posts"]`; clients re-fetch those tables. Routes are under
`/api`; see BACKEND_PLAN.md §7.

## Configuration

Every setting is listed in [.env.example](.env.example). Real values come only from environment variables;
nothing secret is committed. The only credentials in the repo are the local dev-only Postgres password and dev token key in
`docker-compose.yml` and `appsettings.Development.json`.

| Setting | Default | Purpose |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` (image), `Development` (compose, `dotnet run`) | Development turns on Swagger UI |
| `ConnectionStrings__CmuExploreDb` | dev-only local value | PostgreSQL connection string |
| `Cors__AllowedOrigins__0` (`__1` …) | `http://localhost:5173` | Browser origins allowed to call the API |
| `Database__MigrateOnStartup` | `false` (`true` in Development and compose) | Apply pending migrations at startup |
| `Database__SeedOnStartup` | `false` (`true` in Development and compose) | Load the sample data into an empty database (ignored in Production) |
| `Auth__Supabase__Url` | none (required outside Development) | Supabase project URL; tokens are checked against its issuer and JWKS (RS256 or ES256 keys) |
| `SUPABASE_URL` (compose only) | empty | Fills `Auth__Supabase__Url` for the compose stack; set it in a gitignored `.env` |
| `Auth__Supabase__JwtSecret` | empty | Legacy HS256 JWT secret, for projects that still use it |
| `Auth__Supabase__Audience` | `authenticated` | Expected token audience |
| `Auth__DevToken__SigningKey` | dev-only value (Development only) | Signs `/api/dev/token` tokens; ignored elsewhere |
| `Auth__DevToken__LifetimeMinutes` | `60` | Dev token lifetime |
| `Storage__LocalPath` | `data/files` (`/app/data/files` in compose) | Folder for uploaded images; relative to the content root |
| `Storage__PublicBaseUrl` | empty (from the request) | Base URL for image links in `GET /api/files`, when behind a proxy |
| `Storage__Provider` | `Local` | `Local` (folder) or `S3` (an S3-compatible bucket such as Supabase Storage) |
| `Storage__S3__ServiceUrl`, `__Region`, `__Bucket` | none (required with `S3`) | The bucket's endpoint, region and name (Supabase: Storage > Settings > S3 Connection) |
| `Storage__S3__AccessKeyId`, `__SecretAccessKey` | none (required with `S3`) | S3 access key (a secret) |
| `STORAGE_PROVIDER`, `STORAGE_S3_*` (compose only) | `Local`, empty | Fill the `Storage__*` settings for the compose stack; set them in the gitignored `.env` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `false` | Behind a TLS-terminating proxy (every PaaS host): trust `X-Forwarded-Proto/For`, so image links are `https://` and HTTPS redirection works |
| `Logging__Console__FormatterName` | `simple` | `json` for one JSON log line per entry (log collectors) |

## Errors

Every error response is RFC 7807 problem details (`application/problem+json`) with `status`, `title`, `traceId`
and, where useful, `detail`. Exception details are never sent to the client.

## Layout

```
src/
  CmuExplore.Domain/          entities and domain rules (no EF, no ASP.NET)
  CmuExplore.Application/     use cases, DTOs matching the frontend interfaces, authorization rules
  CmuExplore.Infrastructure/  EF Core DbContext, migrations, seed, file storage
  CmuExplore.API/             controllers, error handling, CORS, OpenAPI, health check
tests/
  CmuExplore.Domain.Tests/            entity rules
  CmuExplore.Application.Tests/       use-case unit tests
  CmuExplore.API.IntegrationTests/    WebApplicationFactory + Testcontainers PostgreSQL (migrations, seed, cascades)
```

## Signing in locally

Without Supabase, get a token for a demo account (Development only) and send it as a bearer token:

```sh
curl -X POST http://localhost:8080/api/dev/token -H "Content-Type: application/json" -d '{"email":"alice@example.com"}'
curl -X PUT http://localhost:8080/api/users/me -H "Authorization: Bearer <accessToken>"
```

Demo accounts: `alice@example.com`, `bob@example.com`, `chai@example.com`, `admin@example.com` (admin). In Swagger UI,
paste the token into **Authorize**. With `Auth__Supabase__Url` set, real Supabase access tokens work too.

## Maintenance commands

The API binary also runs one-off commands with the same settings, then exits (no web server):

```sh
dotnet run --project src/CmuExplore.API -- migrate            # apply pending migrations
docker compose run --rm --no-deps api grant-admin alice@example.com
docker run --rm --env-file prod.env <image> migrate           # a release / pre-deploy step in production
docker run --rm --env-file prod.env <image> grant-admin you@cmu.ac.th
```

`migrate` applies pending migrations. `grant-admin <email>` / `revoke-admin <email>` change an existing profile's role
(the person must have signed in once). A production database has no seed, so `grant-admin` makes its first admin.

## CI

`.github/workflows/ci.yml` restores, builds with warnings as errors, runs every test (Testcontainers uses the runner's
Docker) and builds the image, on pushes to `main` and on pull requests. It starts running once the repo is pushed to GitHub.
Deployment: see "Deploying to Render" below and BACKEND_PLAN.md §13.

## Deploying to Render

`render.yaml` is a Render Blueprint: one Docker web service (`cmu-explore-api`, Singapore, free plan) that deploys `main`
after CI passes, with `/health` as its health check. Secrets are entered in Render, never committed.

1. **Push** `main` to GitHub (CI must exist there for "deploy after checks pass").
2. **Supabase:** in the dashboard, click **Connect** and copy the **Session pooler** details (port 5432). Write them as
   `Host=aws-0-<region>.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<ref>;Password=<db password>;SSL Mode=Require`.
3. **Render:** sign in with GitHub, then **New > Blueprint** and pick this repo. Fill in the values Render asks for:

   | Variable | Value |
   |---|---|
   | `ConnectionStrings__CmuExploreDb` | the connection string from step 2 |
   | `Auth__Supabase__Url` | `https://<ref>.supabase.co` |
   | `Cors__AllowedOrigins__0` | the deployed frontend's origin (`http://localhost:5173` until it exists) |
   | `Storage__S3__ServiceUrl`, `Storage__S3__Region` | Supabase: Storage > Settings > S3 Connection |
   | `Storage__S3__AccessKeyId`, `Storage__S3__SecretAccessKey` | a Supabase S3 access key (create a separate one for production) |

4. **First deploy:** Render builds the image and starts it; the API applies the migrations to the empty Supabase
   database at startup. Check `https://cmu-explore-api.onrender.com/health` → `Healthy` (the URL is on the service page).
5. **First admin:** sign in once through the deployed frontend, then run the command from your machine against the
   production database (Render's shell is a paid feature):
   ```sh
   docker run --rm -e ASPNETCORE_ENVIRONMENT=Production -e Auth__Supabase__Url=https://<ref>.supabase.co \
     -e ConnectionStrings__CmuExploreDb="<connection string>" cmu-explore-api:local grant-admin you@example.com
   ```
6. **Frontend:** build it with `VITE_API_URL=https://cmu-explore-api.onrender.com/api` (plus the `VITE_SUPABASE_*` values),
   set `Cors__AllowedOrigins__0` to its URL, and add that URL to Supabase's Site URL / Redirect URLs.

Free plan notes: the service sleeps after 15 minutes without traffic (the next request waits about a minute, and live
updates reconnect after it); there is no pre-deploy step, so `Database__MigrateOnStartup=true`. On a paid plan, set it to
`false` and add `preDeployCommand: dotnet CmuExplore.API.dll migrate` in `render.yaml`. Production logs say once
"Failed to determine the https port" and warn about Data Protection keys: both are harmless (Render handles HTTPS; the
API uses no cookies).
