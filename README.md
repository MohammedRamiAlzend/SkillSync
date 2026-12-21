<p align="center"><img src="web/public/logo.svg" alt="SkillSync logo — exchange orbit" width="110" /></p>

# SkillSync

**Offer a skill, request a skill — by exchange or for an agreed amount.**

SkillSync is a skill and micro-service platform: design a logo in exchange
for a website, teach math for a documented amount in Syrian pounds or
dollars. Paid work is agreed and recorded on the request, but the money
itself moves outside the platform — SkillSync holds no funds and offers no
financial guarantee. Every agreement happens directly between the two
parties; the platform handles discovery,
matching, requests, offers, messaging, ratings and moderation.

![Discover](screenshots/02-discover.png)

## What it does

- **One account, both sides** — every user is a provider *and* a requester.
- **Rich profiles** — offered skills (level + description), wanted skills,
  city, portfolio with images/links, public rating, completed exchanges.
- **Customizable portfolio + ATS CV** — providers arrange profile sections
  (order + show/hide), pick an accent colour and cover, set a professional
  title, pin their top 3 works, link works to skills, and add experience —
  with a live preview as customers see it. The platform generates an
  ATS-friendly CV from profile data (PDF + editable Word), accepts an
  uploaded PDF CV, and gives every profile a short public link (`/p/<slug>`).
  Phone and email stay private unless the owner enables showing them.
- **Discovery** — search and filter by skill, city and rating, with
  Arabic-normalized text search (diacritics, ة/ه, إ/ا variants all match)
  and skill suggestions while typing.
- **Suggested matching** — people who offer what you want *and* want what
  you offer rank first: the two-way exchange is the heart of SkillSync.

  ![Suggested matches](screenshots/03-matches.png)

- **Requests & offers (tender)** — open a request (or direct it to one
  provider) with an optional offer deadline after which bidding closes;
  offers are sealed (each provider sees only their own), carry a price or
  exchange terms plus delivery time and terms, and reach the requester
  ranked by price, rating and delivery time. Matching providers are
  notified on publish, the requester on every offer, and losers on award.
  Accept one (the rest are rejected), complete or cancel
  with explicit states.
- **Exchange or paid** — compensation per request: skill exchange, money
  (SYP or USD), or either. Providers show indicative skill prices, paid
  offers carry a fixed price, the agreed amount is documented on the
  request, and completion needs both parties to confirm receipt. Payment
  itself is outside the platform, at the parties' responsibility.
- **Messaging after acceptance** — the thread unlocks only once an offer is
  accepted, with image/PDF attachments (magic-byte type check, 5 MB),
  live SignalR notifications, and external e-mail alerts behind a provider
  abstraction (Unconfigured by default, DevSimulation in Development).
- **Trust & anti-gaming** — ratings only after completion (once per
  direction); repeated mutual five-star ratings between the same pair are
  held hidden and flagged for admin review. Rate limits on requests,
  offers and messages reject with a clear reason. Reports, blocks, admin
  hide/suspend, Arabic/English profanity filtering.
- **New-account review** — a new account's content (profile, requests) is
  not published until an admin approves it; approving publishes its
  waiting requests.
- **Public landing page** — visitors see real platform counts, featured
  providers and the latest open requests before registering.
- **Admin moderation** — growth/activity insights (14-day chart, completion
  rate), content-review queue, rating-abuse flags, reports, user
  moderation, skill catalog, and the SYSTEM_LOGS error log.
- **Mobile app** — Android/iOS via Capacitor from the same web code, with
  platform icons and splash (see [web/MOBILE-README.md](web/MOBILE-README.md)).
- **Arabic RTL / English** responsive UI for mobile, tablet and laptop.

![Open requests](screenshots/04-open-requests.png)

## Architecture

Clean Architecture, dependencies pointing inward only:

```
src/
  SkillSync.Domain          entities, state machine, Result pattern (no dependencies)
  SkillSync.Application     services, DTOs, named-action permissions, ports
  SkillSync.Infrastructure  EF Core (SQLite/SQL Server), PBKDF2, JWT, demo seeder
  SkillSync.Api             controllers, RequireAction filter, SYSTEM_LOGS middleware
tests/SkillSync.Tests       xUnit over EF Core InMemory with the real seeder
web/                        React + TypeScript (Vite), Arabic RTL / English
docs/decisions.md           the nine settled product decisions
```

Key patterns:

- **Result pattern** — services return `Result<T>` with stable error codes;
  controllers map them to HTTP status codes.
- **Named-action permissions** — roles are bundles of actions
  (`requests.create`, `admin.viewLogs`, …) carried as JWT `act` claims;
  every protected endpoint requires exactly one action.
- **SYSTEM_LOGS** — every unhandled exception and 5xx is written to a
  database table (never request bodies, passwords or tokens).
- **Security** — PBKDF2-SHA256 password hashing, JWT with expiry and
  issuer/audience validation, no secrets in the repo, identical login error
  for unknown user / wrong password, `https://`-only portfolio links.

## Run it

Prerequisites: .NET 10 SDK, Node 22.

```bash
# API — http://localhost:5080 (Scalar UI at /scalar/v1 in Development)
cd src/SkillSync.Api
dotnet run

# Web — http://localhost:5173 (proxies /api to the API)
cd web
npm install
npm run dev
```

First Development run creates the SQLite schema and seeds rich demo data
(24 skills, 12 users + admin, requests in every state, messages, ratings).

### Demo accounts (trial only)

| Account | Password | Notes |
|---|---|---|
| `layla.design` | `SkillSync@2026` | Logo/UI designer, Damascus |
| `omar.dev` | `SkillSync@2026` | Web developer — two-way match with Layla |
| `sara.tutor` | `SkillSync@2026` | Math/physics tutor, Aleppo |
| `admin` | `Admin@2026` | Moderation panel + SYSTEM_LOGS |

All demo users share the password `SkillSync@2026`. These are documented
trial credentials — never use them in production.

## Configuration

| Setting | Default | Notes |
|---|---|---|
| `Database:Provider` | `Sqlite` | `SqlServer` switches provider |
| `ConnectionStrings:SkillSync` | `Data Source=skillsync.db` | |
| `Jwt:Key` | — (required) | Set via environment `Jwt__Key`, 32+ chars. Development file has a labeled local-only key |
| `Jwt:ExpiryHours` | `24` | |
| `Database:AutoMigrate` | `false` (`true` in Development) | Creates schema on startup |
| `Seed:DemoDataEnabled` | `false` (`true` in Development) | Idempotent demo seed |
| `Cors:AllowedOrigins` | localhost:5173/3000 | |
| `Email:Provider` | `Unconfigured` | `DevSimulation` in Development only; real provider at deployment |
| `OAuth:Google:ClientId` / `:ClientSecret` | — | Google sign-in; set via environment `OAuth__Google__ClientId` etc. Absent = button hidden |
| `OAuth:GitHub:ClientId` / `:ClientSecret` | — | GitHub sign-in; same pattern |
| `OAuth:FrontendBaseUrl` | `http://localhost:5173` | Where the OAuth callback returns the browser |
| `OAuth:DevSimulation` | `false` (`true` in Development) | Simulates both providers locally; refused outside Development |

## Tests

```bash
dotnet test tests/SkillSync.Tests
```

36 tests cover the seeder, auth, permissions, discovery filters, two-way
matching, the full request → offer → accept → message → complete → rate
flow, blocks, profanity filtering, moderation, the state machine, and
Google/GitHub sign-in (new account → content review, verified-e-mail
linking without duplicates, unverified-e-mail rejection).
CI (GitHub Actions) builds and tests backend + frontend on every push/PR.

### Google/GitHub sign-in setup (free)

Both providers are free; you only register the app and copy two values
into environment variables — never into the repo.

**Google** — [Google Cloud Console](https://console.cloud.google.com/apis/credentials)
→ Create credentials → OAuth client ID → Web application. Authorized
redirect URI: `https://YOUR-API-HOST/api/auth/external/google/callback`
(locally `http://localhost:5080/api/auth/external/google/callback`).
Then set `OAuth__Google__ClientId` and `OAuth__Google__ClientSecret`.

**GitHub** — Settings → Developer settings → OAuth Apps → New OAuth App.
Authorization callback URL:
`https://YOUR-API-HOST/api/auth/external/github/callback`
(locally `http://localhost:5080/api/auth/external/github/callback`).
Then set `OAuth__GitHub__ClientId` and `OAuth__GitHub__ClientSecret`.

Also set `OAuth__FrontendBaseUrl` to the deployed web origin. Until keys
exist the buttons stay hidden; in Development a simulation stands in so
the flow can be tried end to end. New OAuth accounts pass the same
content review as normal registrations, and a verified provider e-mail
matching an existing account links to it instead of duplicating.

## Not in launch scope

In-platform e-payment, contracts/financial escrow, AI matching (matching is
rule-based and explainable). **Phone OTP verification and real deployment
are deferred by Rami's decision (2026-12-20)**; a revenue model waits for
payment licensing. See [docs/decisions.md](docs/decisions.md).

## Screenshots

| Home | Profile | Mobile |
|---|---|---|
| ![Home](screenshots/01-home.png) | ![Profile](screenshots/07-profile.png) | ![Mobile](screenshots/08-mobile.png) |
