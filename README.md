# FindFix

**FindFix helps students on the FUTA campus (Akure, Nigeria) find trusted people to fix things.**
A student who needs a repair — a phone screen, a leaking tap, a faulty laptop, a tailor, a
haircut — searches FindFix, picks a technician, and sends a job request. The two agree the
details in a private message thread attached to that job, the technician does the work, and the
customer leaves a star review afterwards. Technicians build a profile (services, area,
experience, certificates, photo) so customers can judge them before hiring.

The app is intentionally **FUTA-only**: there is one location ("FUTA Campus") and every gate,
hostel, faculty, landmark and nearby lodge area is a selectable area, so nobody has to type a
free-text location that can't be matched.

> **In one sentence:** FindFix is a campus marketplace where customers request jobs, technicians
> accept and complete them, both sides message per job, and reviews build technician reputation —
> with an admin console to run the catalogue.

---

## Table of contents

1. [What the app does](#what-the-app-does)
2. [Tech stack](#tech-stack)
3. [Project layout](#project-layout)
4. [Run it locally](#run-it-locally)
   - [Prerequisites](#prerequisites)
   - [Setup (5 steps)](#setup-5-steps)
   - [Email in development](#email-in-development)
   - [Try the full flow](#try-the-full-flow)
5. [Deploy it](#deploy-it)
   - [Option A — Vercel (recommended)](#option-a--vercel-recommended)
   - [Option B — Docker Compose (any server)](#option-b--docker-compose-any-server)
   - [Option C — `dotnet publish` on a server](#option-c--dotnet-publish-on-a-server)
   - [Configuration reference](#configuration-reference)
6. [Tests](#tests)
7. [Known limitations](#known-limitations)
8. [Roadmap](#roadmap)

---

## What the app does

### Customers (anyone can also act as a technician — one account can do both)

- Browse and search technicians even without an account; hiring needs one.
- Search by service, area, technician name, and minimum rating; filter the full list by
  service group, with paging.
- View a technician's profile: services, area, experience, certificates, reviews and replies.
- Send a job request with a description, area, and an optional fault photo.
- Track every request on **My requests** (filter by status, paged), message the technician,
  cancel a pending request with an optional reason, and see why a technician declined.
- Leave a review on a completed job, and edit it later.

### Technicians

- Complete a profile: services, area, experience, description, qualifications with certificate
  files, phone number, and photo.
- Accept, decline (with a reason the customer sees), start, and complete jobs.
- Toggle availability to hide from search while busy.
- Message the customer on the job thread.
- Reply publicly to reviews, and report a review that is unfair or abusive.
- See their rating, review count, and a 5-to-1 star breakdown.

### Admin

- Dashboard of technicians and customers with job/review counts computed in SQL (not in memory).
- Inspect uploaded certificates before verifying a technician.
- Handle review complaints: see reported reviews, dismiss or remove them.
- Manage the catalogue: add, rename, recategorise, hide/restore services; manage areas the
  same way.

### Shared

- Live job updates over SignalR, with optional browser notifications per account.
- A settings page for the notification preference.
- Role-aware home page and section menus.
- Friendly access-denied, not-found, and error pages (no raw stack traces in Production).

---

## Tech stack

| Piece | Choice |
|---|---|
| Language / framework | C# / ASP.NET Core MVC (.NET 10) |
| Database | MySQL 8 via Entity Framework Core (Microting provider) |
| Auth | ASP.NET Identity — email confirmation required, account lockout, single-use password-reset links |
| Realtime | SignalR (live job/thread updates to open tabs) |
| Frontend | Razor views, Bootstrap 5, one custom CSS theme (`wwwroot/css/theme.css`), vanilla JS |
| Email | SMTP via MailKit (implicit TLS on 465, STARTTLS on 587) |
| Tests | xUnit (`FindFix.Tests`) for the pure business rules |
| Deployment | Vercel container function (`Dockerfile.vercel`), or Docker Compose (`Dockerfile` + MySQL) |

---

## Project layout

```
FindFix/                 the web app
  Controllers/           Account, Admin, Customer, Technician, Settings, JobMessages, Home
  Hubs/                  NotificationHub (SignalR)
  Models/                Customer, Technician, JobRequest, JobMessage, Review, Service, Location…
  Models/ViewModels/     one view model per screen
  Services/              AppEmailSender, ImageServer, UploadStorage, NotificationService,
                         JobService, RatingService, seeders (locations/services)
  Data/                  AppDbContext (EF Core model + indexes)
  Migrations/            EF Core migrations (schema history)
  Views/                 Razor pages per controller
  wwwroot/               css/, js/, lib/ (Bootstrap, jQuery, SignalR client)
FindFix.Tests/           xUnit tests for the pure logic
Dockerfile.vercel        Vercel deployment image
Dockerfile               generic production image (used by Compose)
docker-compose.yml       app + MySQL 8 with persistent volumes
.env.example             every secret the deployment needs (copy to .env)
```

---

## Run it locally

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) — check with `dotnet --version`
- **MySQL 8** running locally (or use the Docker Compose database — see below)

### Setup (5 steps)

1. **Clone and enter the repo**

   ```
   git clone https://github.com/muste-tech/FindFix.git
   cd FindFix
   ```

2. **Create an empty MySQL database**

   ```sql
   CREATE DATABASE findfix_db;
   ```

3. **Give the app your database connection string — without putting the password in source code.**
   Use [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets):

   ```
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=findfix_db;User=root;Password=YOUR_PASSWORD;"
   ```

   `appsettings.json` ships with the placeholder `REPLACE_WITH_USER_SECRET`, and the app
   **refuses to start** until a real value is supplied — that is deliberate, so a password can
   never be committed by accident.

4. **Create the tables**

   ```
   dotnet ef database update
   ```

5. **Run it and open the printed HTTPS URL** (usually `https://localhost:7242`):

   ```
   dotnet run
   ```

On startup the app creates the roles (`Customer`, `Technician`, `Admin`), seeds the FUTA
location list (one state plus 147 campus/Akure areas) and the service catalogue (80 services
in 8 categories). Both seeders are idempotent — safe to run every boot; they only add what is
missing. In Development the app does **not** auto-apply migrations, which is why step 4 exists.

> **No local MySQL?** Run just the database with Docker and point the connection string at it:
> `docker run --name findfix-db -e MYSQL_ROOT_PASSWORD=secret -e MYSQL_DATABASE=findfix_db -p 3306:3306 -d mysql:8.0`,
> then use `Password=secret` in step 3.

### Email in development

Real mail is **off** in development (`Email:Enabled=false` in `appsettings.Development.json`).
Instead of sending, the app logs the confirmation/reset links and shows them on screen, so
signup is never a dead end locally.

For real mail (any deployment), set the secrets and enable it:

```
dotnet user-secrets set "Email:Host" "smtp.gmail.com"
dotnet user-secrets set "Email:Port" "465"
dotnet user-secrets set "Email:From" "noreply@yourdomain.com"
dotnet user-secrets set "Email:Username" "noreply@yourdomain.com"
dotnet user-secrets set "Email:Password" "your-app-password"
dotnet user-secrets set "Email:Enabled" "true"
```

Port 465 uses implicit TLS, 587 uses STARTTLS, anything else is auto-detected. The sender has
a 10-second timeout so a blocked mail server can never hang a page request. A Production
deployment with no mail host logs a clear startup error — because new accounts cannot confirm
their email (and therefore cannot log in) without one.

### Try the full flow

1. Sign up as a technician. In development the confirmation link appears on the log-in page —
   open it, then complete the technician profile.
2. Sign up as a customer the same way and confirm the account.
3. Search for the technician, open the profile, send a request.
4. As the technician: accept the job, message the customer, start it, then mark it complete.
5. As the customer: reply in the message thread and leave a review.
6. As the technician: reply to the review.

Browser notifications need an HTTPS origin, which `dotnet run` provides on localhost.

---

## Deploy it

Two things are external to every host below, by design:

- **MySQL 8** — no host in this README provides it for you. Point
  `ConnectionStrings__DefaultConnection` at a managed MySQL (PlanetScale, Aiven, Railway, a
  VPS…) or the included Compose service.
- **SMTP email** — required in Production, or new users can't confirm their account.

In Production the app applies EF migrations itself on boot
(`Database:ApplyMigrations=true` is the default outside Development) and exposes a
`/health` endpoint that returns 200 only when the database answers.

### Option A — Vercel (recommended)

FindFix runs on Vercel as a containerised ASP.NET Core function via `Dockerfile.vercel`
(Vercel's documented .NET path:
<https://vercel.com/kb/guide/dot-net-asp-net-on-vercel-with-docker>). Vercel builds the image,
routes all traffic to it, and autoscales it (including to zero when idle). No `vercel.json`
is needed.

**Before you deploy, know these Vercel limits:**

- The container filesystem is **ephemeral** — uploaded photos/certificates written to disk are
  lost when the instance is recycled. Use durable object storage (Vercel Blob, S3, …) for
  uploads before relying on them; `Storage:Root` only helps on hosts with a persistent volume.
- Request bodies are capped at **~4.5 MB** — larger uploads fail with 413 before reaching the app.
- There is no always-on process: SignalR reaches open tabs only, and background work does not
  run between requests.

**Steps:**

1. Push this repo to GitHub (already done if you got here from the clone URL).
2. In the Vercel dashboard: **Add New → Project**, import the repo. Leave the root directory as
   the repo root so `Dockerfile.vercel` is detected (framework preset: *Other/Container*).
3. In **Settings → Environment Variables**, set `PORT=8080` for Production. The app binds
   `0.0.0.0:$PORT`; port 80 is privileged for the container's non-root user, so always pin 8080.
4. Add the Production secrets:
   - `ConnectionStrings__DefaultConnection` — your managed MySQL 8 connection string
   - `Email__Enabled=true`, `Email__Host`, `Email__Port`, `Email__From`, `Email__Username`,
     `Email__Password`
5. **Deploy.** Every push/branch gets its own preview deployment URL.

### Option B — Docker Compose (any server)

For a VPS or your own machine. Includes MySQL 8 and persistent volumes for the database,
uploads, and data-protection keys:

```
cp .env.example .env      # fill in MYSQL_PASSWORD, MYSQL_ROOT_PASSWORD and the EMAIL_* values
docker compose up -d --build
```

The app is published on `http://localhost:8080` (change `APP_PORT` in `.env`). Put your own
reverse proxy/TLS in front of it for a public domain. Logs: `docker compose logs -f app`.
Stop: `docker compose down` (add `-v` to also wipe the database/uploads volumes).

### Option C — `dotnet publish` on a server

For a bare server with MySQL already installed:

```
dotnet publish FindFix/FindFix.csproj -c Release -o /opt/findfix
# set the env vars below (systemd Environment=, EnvironmentFile=, or your shell),
# then run:
dotnet /opt/findfix/FindFix.dll
```

In Production the app binds `0.0.0.0:$PORT` when `PORT` is set, otherwise the URLs from
`ASPNETCORE_URLS` (e.g. `http://+:8080`). Behind a reverse proxy, terminate TLS there — the
app trusts `X-Forwarded-*` headers, so email links are generated with your public HTTPS URL.

### Configuration reference

All secrets/config come from environment variables (the `__` form) or user secrets locally.
`appsettings.json` intentionally contains only safe placeholders.

| Variable | Required in Production | What it is |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | **Yes** | MySQL 8 connection string, e.g. `Server=…;Port=3306;Database=findfix_db;User=…;Password=…;` |
| `PORT` | On Vercel/containers | Port Kestrel binds on `0.0.0.0` (use `8080`) |
| `Email__Enabled` | **Yes** (`true`) | Turns real SMTP sending on |
| `Email__Host` / `Email__Port` | **Yes** | SMTP server; port 465 (implicit TLS) or 587 (STARTTLS) |
| `Email__From` / `Email__Username` / `Email__Password` | **Yes** | Sender identity + credentials |
| `Storage__Root` | If you want durable uploads on a volume host | Folder under which `uploads/` is created; unset = `wwwroot/uploads` |
| `Storage__KeysPath` | Recommended | Persists data-protection keys so restarts don't sign everyone out (shared across instances) |
| `Database__ApplyMigrations` | No (default `true` outside Development) | Set `false` to manage migrations yourself, e.g. in CI with `dotnet ef database update` |

Health check: `GET /health` returns `200 Healthy` only when the database answers — use it for
load-balancer/Docker/Vercel probes.

---

## Tests

```
dotnet test
```

The test project covers the logic that is easy to get wrong: job-status transitions and
7-day expiry, weighted rating maths, local-time formatting, relative date wording, and upload
(magic-byte) validation.

---

## Known limitations

- **No closed-app push.** SignalR reaches open tabs only. Alerts for a closed browser need a
  web-push service.
- **Ephemeral uploads on serverless hosts** (Vercel): photos/certificates need object storage
  to survive instance recycling — see Option A.
- **Areas are partly free text on profiles.** The saved area is matched with "contains", so a
  technician who saved an area that has since been renamed can still be found by a nearby keyword.
- **Location covers Akure, not just campus.** The list includes Akure landmarks because students
  travel between them.
- **One instance at a time** (Compose included) unless you configure a shared session cache and
  shared upload storage. Data-protection keys can be shared via `Storage__KeysPath`.

---

## Roadmap

- Web push notifications
- A WhatsApp contact link, then an assistant that suggests a service from a description
- Map view of the job location while work is in progress
