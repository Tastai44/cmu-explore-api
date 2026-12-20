# CMU Explore API: backend plan

Status: **built and deployed.** Phases 0-8 are done (the frontend parts of 6 and 7 are merged into the frontend repo's `main`); the API runs on Render and the frontend is hosted (§13). Possible next steps are in §14. Changes made while building are marked "As built".

The frontend (`project_end_cmu_community`) already talks to its data through one contract, `DataApi` in
`src/data/api.ts`. Today a temporary IndexedDB store in the browser implements it. This repo builds the real server
for that contract. The frontend then gets a new `src/data/http/` implementation and **no UI changes**.

---

## 1. Goals and non-goals

**Goals**
- A .NET 9 HTTP API that covers every method in `DataApi`, with the route already written next to each method in `api.ts`.
- PostgreSQL in Docker for local development, then the same image and migrations in a hosted environment.
- Every rule the browser store only pretended to enforce is enforced on the server:
  - who can see a post
  - only owners can edit or delete
  - only admins can review reports
  - the group host always stays a member
  - cascading deletes
- Supabase stays the sign-in provider. The API only verifies Supabase's tokens and never stores passwords.
- Integration tests against a real Postgres.

**Non-goals for now:** deployment (phase 8), push notifications, email, search engines, and any UI change beyond the
data layer switch.

---

## 2. Stack

I matched your JobTracker repo where possible, so both projects feel the same.

| Concern | Choice | Why |
|---|---|---|
| Runtime | .NET 9 (SDK 9.0.306 is installed), `global.json` pinned | Same as JobTracker |
| Layout | `Domain` / `Application` / `Infrastructure` / `API` + test projects | Same layering as JobTracker |
| Endpoints | ASP.NET Core controllers, one per resource | JobTracker uses controllers |
| Database | PostgreSQL 17 (Docker `postgres:17-alpine`) | Same as JobTracker. Supabase is also Postgres, so it's an easy hosting option later |
| ORM | EF Core 9 + Npgsql, `EFCore.NamingConventions` (snake_case), code-first migrations | Same as JobTracker |
| Validation | FluentValidation | Same as JobTracker |
| Auth | `Microsoft.AspNetCore.Authentication.JwtBearer`, validating Supabase JWTs | Frontend already uses Supabase |
| API docs | OpenAPI + Swagger UI (development only) | Same as JobTracker |
| Live updates | Polling first, then SignalR (phase 7) | The `watch*` methods need push; polling gets us working sooner |
| File storage | Behind an `IFileStorage` interface: local disk volume in dev, S3-compatible storage later | Keeps hosting choices open |
| Tests | xUnit + `WebApplicationFactory` + Testcontainers.PostgreSql | Same as JobTracker |

---

## 3. Repository layout

```
cmu-explore-api/
├─ src/
│  ├─ CmuExplore.Domain/          entities, enums, domain rules (no EF, no ASP.NET)
│  ├─ CmuExplore.Application/     use cases, DTOs that match the frontend interfaces, validators, authorization rules
│  ├─ CmuExplore.Infrastructure/  EF DbContext, migrations, seed, file storage, Supabase token settings
│  └─ CmuExplore.API/             controllers, auth setup, error handling, OpenAPI, SignalR hub (phase 7)
├─ tests/
│  ├─ CmuExplore.Application.Tests/
│  └─ CmuExplore.API.IntegrationTests/  (Testcontainers Postgres)
├─ docker-compose.yml             postgres (+ api) for local use
├─ Dockerfile
├─ .env.example                   every setting listed, no real values
├─ global.json, .editorconfig, .gitignore
├─ CLAUDE.md, README.md
└─ BACKEND_PLAN.md                (this file)
```

---

## 4. Local development with Docker

```sh
docker compose up -d postgres        # just the database, then: dotnet run --project src/CmuExplore.API
docker compose up -d --build         # database + API on http://localhost:8080
```

- **Postgres:** port **5433** on the host. JobTracker already uses 5432, so both can run at once. Data lives in a named volume.
- **Migrations:** run on startup in development (`Database__MigrateOnStartup=true`), or with `dotnet ef database update`.
- **Seed data:** on an empty database in development, the API loads the same data as the frontend's `local/seed.ts`:
  - 4 users, 5 posts, 1 event, 1 group, 2 chats, 1 notification, plus their images
  - same ids (`seed-alice`, `seed-post-1` …), so screenshots and the QA checklist still apply
- **CORS:** allows `http://localhost:5173`, the Vite dev server.
- **Secrets:** local credentials in `docker-compose.yml` are marked dev-only. Real values only come from environment variables, all listed in `.env.example`.

---

## 5. Authentication

**With Supabase configured (the normal path)**
- The frontend sends `Authorization: Bearer <supabase access token>`.
- The API validates it: issuer `https://<project>.supabase.co/auth/v1`, audience `authenticated`. Signing keys come from Supabase's JWKS endpoint, with the legacy HS256 JWT secret as a fallback setting.
- The user id is the token's `sub`.
- `ensureProfile()` moves to the server as `PUT /users/me`. It creates the profile on first sign-in and marks the user active. The API never trusts a `uid` from the request body; it always uses the token.

**Local development without Supabase (decision needed, see §12)**
- **Option A (recommended):** a dev-only token endpoint, `POST /dev/token { email }`.
  - It signs a short-lived token for a seeded account with a local key.
  - It only exists when `ASPNETCORE_ENVIRONMENT=Development`.
  - The frontend's demo auth calls it, so the demo accounts (alice, bob, chai, admin / `password123`) keep working against the real API.
- **Option B:** always use a real (free) Supabase project, even locally. Closer to production, but needs setup and internet before anything works.

**Roles:** `users.role = 'admin'` is checked on the server for every report endpoint. A user can never change their own role through `PATCH /users/{id}`.

**As built (phase 2):**
- One JWT bearer scheme trusts the Supabase issuer (keys from its JWKS endpoint, refreshed when a token names an
  unknown key, plus the legacy HS256 secret if set) and, in Development only, the `cmu-explore-dev` issuer.
- `POST /api/dev/token { email }` signs a 60-minute token for an account that already exists (e.g. a seeded one);
  an unknown email is 404 unless the request also sends `uid` (as built, phase 6): then the token is for that id, so a
  demo account the server doesn't know (a new sign-up, the demo "Google" account) can call `PUT /api/users/me` and get a
  profile, as after a Supabase sign-up. A `uid` already used by another email is 409.
- Every endpoint requires a signed-in user unless marked anonymous (`/health`, `/api/dev/token`, Swagger).
  An anonymous request to a route that does not exist gets 401, not 404, so routes are not revealed to strangers.
- `PUT /api/users/me` returns 201 when it creates the profile and 200 afterwards. Names come from the optional body
  `{ firstName, lastName }`, then Supabase `user_metadata` (`given_name`/`family_name`, then `full_name`/`name`),
  then the email prefix; new profiles get the frontend defaults (faculty "None", photos "default.png").
- The admin policy reads `users.role` from the database on every request; the token's own `role` claim
  (`authenticated`) is ignored.

---

## 6. Data model (PostgreSQL)

Today each record is one JSON document with lists inside it (likes, comments, members, messages…). In Postgres those
lists become proper tables, so the server can check and count them. **The JSON the API returns keeps the exact
shape of the frontend interfaces**, so `src/interface/*` doesn't change.

| Table | Key columns | Replaces |
|---|---|---|
| `users` | `id` (text: Supabase UUID or seed id), `email` (unique), first/last name, username, `role`, faculty, year, about_me, instagram, profile_photo, cover_photo, `is_active`, `created_at` | `User` |
| `friendships` | (`user_id`, `friend_id`), `created_at`. Both directions stored, as today | `User.friendList` |
| `saved_posts` | (`user_id`, `post_id`), `saved_at` | `User.savedPosts` |
| `posts` | `id`, `owner_id`, caption, `hashtag`, `status` (Public/Friend/Private), `photos text[]`, emoji, location, `group_id?`, `post_date date`, `created_at timestamptz` | `Post` |
| `post_likes` | (`post_id`, `user_id`), `created_at` | `Post.likes` |
| `post_comments` | `id`, `post_id`, `author_id`, text, `created_at`, `updated_at?` | `Post.comments` |
| `post_shares` | `id`, `post_id`, `share_by`, `share_to`, `status`, `created_at` | `Post.shareUsers` |
| `post_reports` | `id`, `post_id`, `reporter_id`, reason, `created_at` | `Post.reportPost` |
| `post_participants` | (`post_id`, `user_id`) | `Post.participants` |
| `events` (+ `event_interests`, `event_shares`, `event_reports`, `event_participants`) | same pattern; start/end as `date` + `time` columns (**as built**: the frontend sends `YYYY-MM-DD` and `HH:mm`, so this is lossless and sortable) | `EventPost` |
| `groups` + `group_members` | `id`, name, `host_id`, status, details, cover_photo, `created_at` | `IGroup` |
| `conversations` | `id`, `kind` (direct/group), `group_id?`, `created_at`, `updated_at` | `Message`, `GroupMessage` |
| `conversation_participants` | (`conversation_id`, `user_id`) | `participants` |
| `messages` | `id`, `conversation_id`, `sender_id`, `receiver_id?`, text, emoji, `photos text[]`, `created_at` | `content[]` |
| `notifications` | `id`, **as built: `post_id?` and `event_id?`** (real foreign keys, exactly one set; `contentId` in the JSON is whichever is set), `action_message`, `action_by`, `action_to?`, `status`, **`source_id?`** (the comment/share/like id), `created_at` | `INoti` |
| `notification_recipients` | (`notification_id`, `user_id`), `is_read` | `INoti.receiverId[]` + `isRead` |
| `message_notifications` | unique (`sender_id`, `receiver_id`), conversation, last message, `is_read` | `IMessageNoti` |
| `group_message_notifications` | unique (`sender_id`, `group_id`) + recipients | `IGroupMessageNoti` |
| `files` | `name` (PK), content type, size, `storage_key`, `uploaded_by`, `created_at` | `files` store (built in phase 5, with the seed images) |

Notes:
- **Deletes cascade in the database:**
  - deleting a post removes its likes, comments, shares, reports, notifications and saved entries
  - deleting a group removes its posts, its chat and the chat's notifications
  - this matches what the browser store does by hand today
- **`source_id` on notifications** properly fixes the comment/share issue we fixed with a time-matching heuristic. Deleting a comment deletes exactly the notifications created from it.
- **Read state per recipient:** today one `isRead` flag is shared by everyone a notification went to. Per-recipient rows fix that. The API returns `isRead` for the signed-in user.
- **As built (phase 1):**
  - Timestamp columns are named `created_at_utc` / `updated_at_utc` (UTC `timestamptz`).
  - Deleting a user who still owns content (posts, events, groups, comments, messages, notifications) is refused
    (`ON DELETE RESTRICT`); rows that only link a user (likes, friendships, memberships, recipients …) cascade.
    No route deletes users today.
  - `post_shares.share_to` / `event_shares.share_to` are plain text, not foreign keys: the frontend puts a user id,
    a group id (status "Group") or "" there.
  - `source_id` is a plain indexed column (comments and shares live in different tables). Deleting a comment
    removes its notifications in the same transaction (phase 4), not by a database cascade.
  - Group message notifications keep read state per recipient (`group_message_notification_recipients`).
  - Messages have a `bigint` identity id that keeps `content[]` in order; group-chat messages have no receiver
    (the JSON puts the group id back).
  - A seed post's `date` is its day in Asia/Bangkok time (the seed users are in Chiang Mai).
- **Dates:** the frontend stores some dates as display strings (`createAt` like "18/12/2026, 12:59:27", `date` as `M/D/YYYY`). The database stores real `timestamptz`/`date` values, and the API keeps returning the old fields in their old formats until the frontend moves to ISO everywhere.
  - **As built:** every *timestamp* field (`createAt`, `createdAt`, `dateCreated`, `timestamp`, `savedAt`,
    `updateAt` …) is returned as ISO-8601 UTC with milliseconds, like `toISOString()`. The old locale strings depend
    on each browser's locale, so the server cannot reproduce them; the frontend's `parseDate`/`timeLabel` read ISO.
    Calendar fields keep their formats: a post's `date` is `M/D/YYYY`, event `startDate`/`endDate` are `YYYY-MM-DD`
    and `startTime`/`endTime` are `HH:mm`.

---

## 7. API surface

These are the routes already listed in `api.ts`. All of them require a signed-in user unless marked.

| Area | Routes |
|---|---|
| Users | `GET /users?uids=&excludeUid=&sort=`, `GET/PATCH /users/{id}`, `PUT /users/me`, `POST /users/{id}/friends`, `DELETE /users/{id}/friends/{friendId}`, `PUT/DELETE /users/{id}/saved-posts/{postId}` |
| Posts | `GET /posts?owner=&participant=&groupId=&hashTagTopic=&date=&dateFrom=&dateTo=`, `GET/POST/PATCH/DELETE /posts/{id}`, `POST /posts/{id}/likes`, `DELETE /posts/{id}/likes/{uid}`, `POST /posts/{id}/comments`, `PUT /posts/{id}/comments`, `POST /posts/{id}/shares`, `POST /posts/{id}/reports` |
| Events | `GET /events?owner=&topic=&sort=`, CRUD, `POST /events/{id}/interests`, `/shares`, `/reports` |
| Groups | `GET /groups?member=&hostId=`, CRUD, `POST /groups/{id}/members`, `DELETE /groups/{id}/members/{uid}` |
| Chats | `GET /conversations/direct?participant=`, `POST /conversations/direct/messages`, `GET /groups/{id}/messages`, `POST /groups/{id}/messages`, `POST /groups/{id}/messages/participants` |
| Notifications | `GET /notifications?receiverId=&contentId=`, `POST`, `PATCH /notifications/{id}`, `DELETE /notifications/{id}`, `DELETE /notifications?contentId=` |
| Message notifications | `GET/PUT /message-notifications`, `GET/PUT /group-message-notifications` |
| Files | `POST /files` (multipart), `GET /files` (list of URLs), `GET /files/{name}` (the image; can be public so `<img>` tags work without a token) |
| System | `GET /health` (public), `POST /api/dev/token` (development only) |

Conventions:
- **All resource routes are under `/api`** (as built, like JobTracker): `GET /api/posts`, `PATCH /api/users/{id}` and so on. `/health`, `/swagger` and `/openapi/v1.json` stay at the root. The frontend's `VITE_API_URL` points at `http://localhost:8080/api`.
- JSON is camelCase, matching the frontend interfaces. A missing record returns `404`, which the client maps to `undefined`.
- Errors use RFC 7807 problem details (`{ title, status, detail, errors }`). The frontend already shows "Couldn't … Please try again".
- **`PATCH` takes an allow-list per resource.** Today the generic `update(id, patch)` lets the browser overwrite anything, such as `likes`, `owner` or `userRole`. On the server, each resource accepts only its editable fields, and lists like likes and comments change only through their own sub-routes.
- **Client-supplied ids** (the frontend's `newId()`) are accepted on create if they're well-formed and unused, so existing frontend code keeps working.

**As built (phase 3, reads):**
- Every list in the table has its `GET`, plus one-item reads: `GET /api/users/{id}`, `/api/posts/{id}`,
  `/api/events/{id}`, `/api/groups/{id}`, `/api/conversations/direct/{id}`, `GET /api/conversations/group?participant=&groupId=`
  and `/api/conversations/group/{id}`, `/api/notifications/{id}`, `GET /api/message-notifications?receiverId=` and
  `/{id}`, `GET /api/group-message-notifications?receiverId=&groupId=` and `/{id}`.
- Orders follow `repositories.ts`: posts, events (`sort=created`), groups and notifications newest first; events
  `sort=startDate` latest start first; users by sign-up, or `sort=firstName_desc`; conversations by last message.
  `uids` takes `a,b` or repeated `uids=`. An unknown `sort` or a bad date is a `400` validation problem.
- Optional fields that are empty (`updateAt`, `groupId`, `groupName` …) are left out of the JSON, not sent as `null`.
- Post and event `participants` hold user **or group** ids (the frontend shares to groups), so they have no
  foreign key to users; neither has `notifications.action_to` (renamed from `action_to_id`). Migration
  `ParticipantsMayBeGroups`.
- `reportPost` / `reportEvent` list every report for admins and only the caller's own reports for everyone else.

**As built (phase 4, writes):**
- `PATCH` binds only each resource's editable fields; anything else in the body (`owner`, `likes`, `userRole`,
  `email` …) is ignored, so the frontend's whole-document patches stay harmless. Editable: posts `caption`,
  `hashTagTopic`, `status`, `photoPost`, `emoji`, `location`; events `title`, dates and times, `location`, `topic`,
  `ageRage`, `details`, `status`, `coverPhoto`; groups `groupName`, `status`, `details`, `coverPhoto` and `members`
  (as `api.ts` documents, host only, the host always stays); users `username`, `firstName`, `lastName`, `aboutMe`,
  `faculty`, `instagram`, `year`, `profilePhoto`, `coverPhoto`, `isActive`; notifications `isRead`.
- **New sub-routes** for list changes the UI makes today through whole-document `PATCH` (the Phase 6 HTTP client
  must call these): `DELETE /api/events/{id}/interests/{uid}` (decreaseInterest), `DELETE /api/posts|events/{id}/reports/{reportId}`
  (admin approves or dismisses), `DELETE /api/posts|events/{id}/shares/{shareId}` (ShareContent), plus
  `PATCH`/`DELETE /api/posts/{id}/comments/{commentId}`. `shareUsers` entries carry an extra `id` for this.
  `PUT /api/posts/{id}/comments` (setComments) still works: the server applies the edits and deletions in the list.
- Request bodies: shares `{ shareTo, status, participantUid }`; direct messages `POST /api/conversations/direct/messages`
  `{ receiverId, content: { message, photoMessage, emoji } }` and group messages `{ participants, content }`, both
  answering `{ conversationId }`; `PUT /api/message-notifications` `{ conversationId, receiverId, message }`;
  `PUT /api/group-message-notifications` `{ conversationId, groupId, members, message }`. Any `owner`, `author`,
  `likeBy`, `shareBy`, `senderId` or `actionBy` sent is ignored: it is the caller.
- Creates answer `201` with the resource; sub-routes answer `204` (comments, shares and reports `201` with the
  entry). A client-supplied id is kept when well-formed (else `422`) and unused (else `409`).
- Not built: `POST /users` (`PUT /api/users/me` replaces `users.create`), the generic create/update/remove of
  `messages` and `groupMessages`, and `DELETE` on message badges (the UI uses none of them).
- `EditGroup` renames by patching `groupName` into each group post; that `PATCH` is refused (`403`) for posts the
  host doesn't own and isn't needed: `groupName` is read from the group. Phase 6 should drop that loop.
- `source_id`: `POST /api/notifications` takes an optional `sourceId`; without one, a "commented …" or "shared …"
  notification is linked to the caller's newest comment or share on that content that has none yet. Deleting the
  comment or share deletes its notification.
- Notification recipients that aren't users (a group id from a share to a group) are skipped, so, as in the browser
  store, nobody is notified for them.

**As built (phase 5, files):**
- `POST /api/files` (multipart fields `name` and `file`) answers `204`; `GET /api/files` lists absolute URLs ending in
  `/api/files/{name}` (base from the request, or `Storage__PublicBaseUrl` behind a proxy); `GET /api/files/{name}`
  is public so `<img>` works, with `ETag`/`Last-Modified`, `nosniff` and a sandboxing CSP.
- A `files` table (`name` PK, `content_type`, `size_bytes`, `uploaded_by_id` → users `RESTRICT`, timestamps; migration
  `AddFiles`) records each image; the bytes are in `IFileStorage` (`LocalDiskFileStorage`, a folder on the
  `cmu-explore-files` volume in compose). A cloud implementation is phase 8.
- Accepted: JPEG, PNG, GIF, WebP, HEIC/HEIF up to 10 MB, recognised from the bytes (the declared type is ignored).
  SVG uploads are refused (scripts); the seed SVGs are written by the seeder.
- Names go into URLs unencoded, so they must be URL-safe: letters, digits and `. _ - ( ) ~ +`, starting with a
  letter or digit (`400` otherwise). The frontend names files `post_{uid}{original name without spaces}`: the
  Phase 6 client should drop other characters (non-ASCII names, for example) before uploading.
- Replacing a name is allowed for its uploader or an admin (`403` otherwise), so nobody overwrites another user's
  photo. Seed images have no uploader, so only admins can replace them.
- The seeder writes any missing seed image on every start in Development, so a fresh volume gets them back.

**As built (phase 7):**
- SignalR hub at **`/api/hubs/changes`** (under `/api` like the other routes). Signed-in clients receive
  `changed(tables: string[])` after every successful write, with the frontend's table names (`users`, `posts`,
  `events`, `groups`, `notifications`, `messages`, `groupMessages`, `messageNotifications`,
  `groupMessageNotifications`) plus `files`. No data is sent: clients re-fetch through the API, which applies the
  visibility rules, so a change to a private post only says "posts changed".
- An EF Core `SaveChangesInterceptor` works out the tables from what was saved, including the ones database cascades
  reach (deleting a group also reports `posts`, `notifications`, `users`, `groupMessages`,
  `groupMessageNotifications`). A failed publish is logged and never fails the write.
- Browsers pass the token as `?access_token=` (WebSockets can't send headers); only the hub path reads it. CORS now
  allows credentials because the SignalR browser client sends them by default (no cookies are used).
- **As built (phase 7, frontend):** `src/data/http/liveUpdates.ts` in the frontend (branch `feature/http-data-api`) connects
  with `@microsoft/signalr` 9 and re-runs the watches whose tables changed. It polls every 5 s only while the hub is
  unreachable (60 s safety net while connected) and refreshes after each (re)connect. Checked in a browser: a write by
  another user (curl as Bob) re-fetched only `/posts` about a second later; with the API stopped the page fell back to
  polling, and after restart it reconnected, stopped polling and received pushes again.
- One API instance is assumed; several instances would need a SignalR backplane (Redis or Azure SignalR), noted for Phase 8.

---

## 8. Authorization rules (enforced on the server)

- **Viewing posts:** the `canSeePost` rule moves to the server. You see a post if it's yours, or it's Public, or it's
  Friends-only and you're friends. Group posts follow the group's privacy. `GET /posts` filters with this rule, so private posts never reach the browser.
- **Owners only:** edit and delete posts, events and groups. Only a comment's author can edit or delete it.
- **Group host:** only the host edits the group, adds or removes members, and deletes it. The host can never be removed.
- **Chats:** only participants can read or send in a conversation.
- **Admins:** list reports, approve them (delete the content) or dismiss them.
- **Notifications:** you only read and mark your own, and `actionBy` is always the caller.
- **Profiles:** you edit only your own, and never `role`, `email` or `id`.
- **Privacy:** `GET /users` returns public profile fields. Email is only returned to the user themselves and to admins.

**As built (phase 3, reads):**
- Admins see every post and event (they review reports). Events follow the same rule as posts.
- Group posts: members always see them; others only when the group is public *and* the post's status allows it.
  Groups themselves are listed for everyone (the UI shows private groups with a lock); a private group hides its
  posts and chat.
- Group chats are readable by their participants and by the group's members (the frontend adds members to a
  chat's participants lazily). Direct chats only by their two participants.
- Notifications are readable by their recipients and by the person who acted (the frontend looks those up by
  `contentId` to undo an action). `receiverId` lists every recipient for the actor and only the caller for a
  recipient; `isRead` is the caller's own state.
- Anything the caller may not see is `404`, not `403`, so ids of private content don't leak.

**As built (phase 4, writes):** each rule above has integration tests (`PostWriteTests`, `ResourceWriteTests`).
- Writing to content you can't see is `404`; to content you can see but may not change, `403`.
- Admins may also delete any post or event (approving a report deletes the content); they can't edit profiles.
- A member may leave a group (`DELETE /api/groups/{id}/members/{yourId}`); removing the host is a no-op (`204`).
- Shares go only to yourself, your friends or your groups. The sharer or the content's owner removes a share.
- Only the person who acted (or an admin) deletes a notification; `DELETE /api/notifications?contentId=` removes all
  of them for the content's owner or an admin, and only the caller's own for anyone else.
- Group chat: members send; only the host adds participants (`AddMembers` adds them just before making them members).
- A signed-in caller without a profile (before `PUT /api/users/me`) can't create content (`403`).

---

## 9. Frontend changes (in the frontend repo)

1. `src/data/http/`: implement `DataApi` with `fetch`.
   - Base URL from `VITE_API_URL`; the bearer token from `useAuth()`'s session.
   - `watch*` polls the matching `GET` (every few seconds, and right after this tab writes) until SignalR lands.
2. `src/data/index.ts`: use the HTTP implementation when `VITE_API_URL` is set, otherwise the IndexedDB store. Same pattern as Supabase/demo auth today.
3. `AuthProvider`: `ensureProfile()` calls `PUT /users/me`. Demo auth gets its token from `/dev/token` (if option A).
4. `.env.example`: add `VITE_API_URL`. Update `CODEBASE_MAP.md`.
5. Re-run the Phase 7 QA pass against the real API.

**As built (phase 6, frontend repo, branch `feature/http-data-api`):**
- `src/data/http/` implements `DataApi`; `src/data/index.ts` uses it when `VITE_API_URL` is set (e.g. `http://localhost:8080/api`).
  `initData()` does nothing in that mode.
- The token comes from `AuthService.getAccessToken()` (new): Supabase's session `access_token`, or, with demo auth,
  `POST /api/dev/token {email, uid}` (cached until a minute before expiry). `ensureProfile` is `PUT /api/users/me`.
- `watch*` polls (5 s, while the tab is visible, and right after this tab's own writes); identical watches share one poll.
  Phase 7 then replaced most polling with the SignalR hub (see phase 7 "As built").
- The UI often sends whole documents to `update`. The client sends only the editable fields that changed, and turns list
  changes into sub-route calls: likes/interests, `PUT /posts/{id}/comments`, and removed shares/reports into
  `DELETE …/shares/{id}` / `…/reports/{id}` (the `id` the API returns on each share and report entry; the frontend's
  `ShareUser`, `PostReport` and `EventReport` types gained an optional `id`). EditGroup's loop that copies a new group name
  into posts sends nothing, because the API derives `groupName`.
- Not offered over HTTP (the method rejects): deleting a user, a conversation or a chat notification; the UI doesn't call them.
- Upload names are made URL-safe in the frontend (`removeSpacesBetweenWords`), so they pass `StoredFile.IsValidName`.
- Checked in a browser against the compose API: feed, profile and sidebar load; create post, comment, like, unlike work, and a
  server-side delete shows up on the next poll.

---

## 10. Phases

Each phase ends with build + tests passing, a short report, and a commit message for you to commit.

| Phase | Work | Done when |
|---|---|---|
| **0. Scaffold** | Solution and projects, `global.json`, docker-compose (Postgres), Dockerfile, health check, OpenAPI, CORS, problem-details errors, `.env.example`, README, CLAUDE.md, empty test projects | `docker compose up` gives a healthy API on :8080 and `GET /health` is OK |
| **1. Database** | Entities, DbContext, constraints and cascades, first migration, dev seed matching `seed.ts` | Fresh volume → migrated, seeded database; tests check the cascades |
| **2. Auth** | Supabase JWT validation, `/dev/token` (if A), `PUT /users/me`, current-user service, admin policy | Requests without a token get 401; with a token, the profile is created |
| **3. Reads** | All `GET` routes with filters, sorting and server-side visibility | Each frontend screen's data matches what the browser store returns for the seed |
| **4. Writes** | Create/update/delete, sub-routes (likes, comments, shares, reports, friends, saved, members, messages, notifications), allow-lists, authorization rules, cascades | Integration tests cover every rule in §8 |
| **5. Files** | Upload, list and serve images; local disk in dev; size and type limits (images ≤ 10 MB; HEIC accepted) | Avatars, covers and post photos upload and show |
| **6. Frontend switch** | `src/data/http`, polling `watch*`, auth token, env switch; full QA pass in the frontend | The whole app works against the API with no UI changes |
| **7. Live updates** | SignalR hub sending "table X changed" events; the frontend re-fetches on them instead of polling | Two browsers see each other's posts and messages within a second |
| **8. Deploy** | Hosted Postgres, file storage, hosted API, CI workflow, production settings | Done (§13): API on Render, database and images on Supabase, frontend hosted |

---

## 11. Risks

- **Display-string dates.** Old date fields use locale strings that are hard to parse reliably. Mitigation: parse
  the known formats while seeding, store real timestamps, and switch the frontend to ISO in phase 6.
- **Whole-list comment updates** (`PUT /posts/{id}/comments`). Mitigation: the server only accepts changes to the caller's own comments. Later, add `PATCH/DELETE /posts/{id}/comments/{commentId}` and switch the frontend.
- **Notifications are created by the browser today.** Mitigation: keep `POST /notifications`, but check the caller. A later step can have the server create them as a side effect of likes, comments and shares.
- **`files.listUrls()` returns every image**, and the UI finds images by name. Fine at this size, but it grows with every upload. Later: return image URLs inside each record instead.
- **Polling cost** before SignalR. Fine for a few users locally. SignalR replaces it in phase 7.

---

## 12. Decisions (made)

1. **Repo name and location:** `D:/Personal Projects/cmu-explore-api`.
2. **GitHub remote:** `github.com/Tastai44/cmu-explore-api` (frontend: `github.com/Tastai44/project_end_cmu_community`).
3. **Local sign-in:** option A, the Development-only `/api/dev/token`; production uses Supabase tokens.
4. **Local file storage:** a local disk volume; production uses Supabase Storage through S3 (§13, 8b).

---

## 13. Phase 8 plan: deploy

Goal: the frontend on a public HTTPS URL, signing in with the real Supabase project, talking to the API on a public
HTTPS URL, with data in a hosted PostgreSQL and images in durable storage. Single API instance (SignalR without a
backplane), small free or low-cost tiers.

### 8a. Host-neutral work (done)

- **Maintenance commands** in the API binary (`API/Cli/MaintenanceCommands.cs`): `migrate` (a release / pre-deploy
  step, so production keeps `Database__MigrateOnStartup=false`), and `grant-admin` / `revoke-admin <email>` (production
  has no seed, so this makes the first admin after they sign in once). Domain: `User.SetRole`. Tests: `MaintenanceCommandTests`.
- **Behind a proxy:** `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` (built into ASP.NET Core) makes the API trust
  `X-Forwarded-Proto/For/Host`, so image links are `https://…` and HTTPS redirection doesn't loop. Tests: `ProxySettingsTests`.
- **Production warnings:** a warning at startup when `Cors:AllowedOrigins` only lists localhost. (Missing Supabase or
  database settings already stop the app at startup.)
- **CI:** `.github/workflows/ci.yml` builds with `-warnaserror`, runs all tests (Testcontainers on the runner's Docker)
  and builds the image. It runs once the repo is on GitHub.
- **Docs:** `.env.example` and README list `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, `Logging__Console__FormatterName`,
  the commands and CI.

### Target setup (recommended)

| Part | Recommendation | Alternatives |
|---|---|---|
| Database | **Supabase PostgreSQL** (same project as auth; the API connects through the session pooler on port 5432, `SSL Mode=Require`) | Neon, Azure Database for PostgreSQL, the host's managed Postgres |
| Images | **Supabase Storage** through its S3-compatible endpoint: a new `S3FileStorage : IFileStorage` (AWSSDK.S3), private bucket, the API keeps serving `GET /api/files/{name}` | A persistent disk on the API host (no code change, but tied to one machine), Cloudflare R2, Azure Blob |
| API | **A Docker web service** with WebSockets and HTTPS: Render, Fly.io or Azure Container Apps. The image from CI, `migrate` as the release / pre-deploy command, `/health` as the health check | Any container host |
| Frontend | **Static hosting** (Vercel, Netlify or Cloudflare Pages) with `VITE_API_URL` and the `VITE_SUPABASE_*` values, SPA fallback to `index.html` | Same host as the API |
| CI/CD | GitHub Actions: CI on every push (done); on `main`, push the image to GitHub Container Registry and trigger the host's deploy | The host's own Git integration |

### 8b. Hosting (done)

1. **Done:** the repo is on GitHub (§12.2) and CI runs on every push.
2. **Done (as built):** images can live in Supabase Storage. `Storage:Provider` = `Local` (default) or `S3`;
   `Infrastructure/Storage/S3FileStorage.cs` (AWSSDK.S3 **4.0**: 4.1 pulls System.IO.Hashing 11, which warns on net9.0)
   uses path-style addressing, plain (not aws-chunked) uploads and checksums only when required, which S3-compatible
   services accept. `IFileStorage.WriteAsync` now takes the content type (the bucket may accept only image types).
   Missing S3 settings stop the app at startup. The dev seeder skips, with a warning, sample images the storage refuses
   (the bucket refuses the SVG samples). Tests (`Storage/S3FileStorageTests`) run against SeaweedFS in Testcontainers
   with an access key, because MinIO no longer publishes images; they include a wrong-secret check and an API upload
   and download through the bucket. Compose reads `STORAGE_PROVIDER` and `STORAGE_S3_*` from the gitignored `.env`.
3. **Done (as built): Render.** `render.yaml` (Blueprint): a Docker web service, Singapore, free plan, `autoDeployTrigger:
   checksPass` (Render deploys `main` after GitHub Actions CI passes, so no separate deploy workflow or registry),
   `/health` health check, `PORT=8080`, forwarded headers, JSON logs; secrets are `sync: false` (entered in Render).
   **Deviation:** free instances have no pre-deploy command, so production uses `Database__MigrateOnStartup=true`
   (one instance; paid plans can switch to `preDeployCommand: dotnet CmuExplore.API.dll migrate`), and `grant-admin`
   runs from a local `docker run` against the production database (Render's shell is paid). A local rehearsal of the
   production settings (Production, migrate at startup, Supabase auth and S3) came up healthy, with dev sign-in and Swagger
   absent and CORS allowing the configured origin. Steps: README "Deploying to Render".
   **First Render deploy:** exit status 139. Any unhandled startup exception crashes the Alpine image with a segmentation
   fault, hiding the cause (here, the Supabase connection). Startup migration and the commands now log one hint
   (`StartupFailure.Explain`: wrong password, wrong pooler host/user, unreachable) and exit with code 1. Tests: `StartupFailureTests`.
4. **Done (by you, in Render):** production settings: `ASPNETCORE_ENVIRONMENT=Production`, connection string, `Auth__Supabase__Url`,
   `Cors__AllowedOrigins__0` = the frontend URL, `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`, storage settings, `Logging__Console__FormatterName=json`.
5. **Done (by you):** Supabase dashboard: Site URL and redirect URLs = the frontend URL; Google provider redirect.
6. **Done (by you, 2026-12-20):** the API is deployed on Render and the frontend on static hosting, with `VITE_API_URL`
   pointing at the API. Admins come from `grant-admin <email>` (README "Deploying to Render"); production never seeds.

### Decisions (8b, made)

1. Database host: Supabase PostgreSQL (session pooler, `SSL Mode=Require`).
2. Image storage: Supabase Storage through its S3-compatible endpoint (`Storage:Provider=S3`).
3. API host: Render (Blueprint `render.yaml`, free plan).
4. GitHub remote: see §12.2. CI for the frontend repo is still open (§14).

Creating accounts, projects, secrets and DNS on these services is done by you; Claude writes the code and config.

---

## 14. Possible next steps (not planned)

None of these block the deployed app. They come from §11 and §13.

- Per-comment routes (`PATCH`/`DELETE /posts/{id}/comments/{commentId}`) to replace the whole-list `PUT /posts/{id}/comments`.
- Create notifications on the server as a side effect of likes, comments and shares, instead of `POST /notifications` from the browser.
- Return image URLs inside each record instead of `files.listUrls()` returning every image.
- A CI workflow for the frontend repo.
- If the API ever runs more than one instance: a SignalR backplane, and `migrate` as a pre-deploy command instead of
  migrating at startup (paid Render plans).
