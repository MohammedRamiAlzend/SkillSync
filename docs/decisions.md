# SkillSync — Settled Decisions

Settled with Rami on 2026-12-18 (approved all nine). This file is the
discussion record; changes to a decision update this file in the same commit.

1. **Idea** — A skill / micro-service platform. A request's compensation is
   skill exchange, money, or either (changed 2026-12-20, Rami approved all
   six paid-compensation decisions). Providers may show an indicative price
   per offered skill. Offers carry a fixed price when paid, and are compared
   by price and rating. Currency is Syrian pounds by default, US dollars
   allowed. **Payment itself happens outside the platform** (cash, transfer,
   Sham Cash) by agreement between the parties: the platform holds no money
   and offers no financial guarantee, and says so plainly wherever a price
   appears. The agreed amount is documented on the request and visible to
   both parties. Completion requires **both parties to confirm receipt**
   (service received / compensation received); rating stays after completion
   only. Still no e-payment inside the platform.
2. **Roles** — One account is both provider and requester. An admin exists
   for moderation only. No special role for any profession — design is a
   skill like any other.
3. **Profile** — Offered skills (level + description), wanted skills, city,
   portfolio (images + links), public rating and completed-exchange count.
   **Customizable portfolio + CV (added 2026-12-20, Rami approved all six):**
   the provider arranges profile sections (about, skills, works, experience,
   ratings — order + show/hide), picks an accent from the platform palette,
   sets a cover image and a free professional title, with a live preview
   exactly as customers see it before saving. Works carry image, description,
   link and related skills, manual ordering, and pinning of the top 3.
   Experience entries (title, organization, period) feed both the profile
   and the CV. The platform **generates an ATS CV from profile data**
   (one column, standard headings, extractable text, no tables/images)
   downloadable as PDF and editable Word, and the provider may also
   **upload a ready-made PDF CV** (type + 5 MB size checked) with a download
   button on the public profile. Every profile has a **short public link**
   (`/p/<slug>`). **Phone and email stay private** — absent from the public
   profile and the generated CV unless the owner explicitly enables each.
4. **Discovery** — Search/filter by skill, city and rating, plus suggested
   matching: people who offer what you want AND want what you offer score
   highest (two-way exchange).
5. **Requests** — A service request (open, or directed to one provider)
   collects offers. Accepting one offer rejects the rest and moves the
   request to InProgress; then Completed or Cancelled. States are explicit
   and closed requests cannot transition further.
6. **Communication** — Messages between the two parties only after an offer
   is accepted, plus in-platform notifications (offers, messages, completion,
   ratings).
7. **Trust** — Rating/review only after completion, once per direction.
   Report, block, and admin hide/suspend. Arabic/English profanity filtering
   on user-visible text.
8. **Technology** — ASP.NET Clean Architecture (Domain / Application /
   Infrastructure / Api) + React responsive (Arabic RTL / English),
   SYSTEM_LOGS database error logging, named-action permissions in JWT `act`
   claims, Result pattern, tests, CI, rich demo data, real screenshots.
9. **Not now** — In-platform e-payment, contracts/financial escrow, AI matching.
   Matching is rule-based and explainable. (A mobile app arrived 2026-12-20
   via Capacitor from the same web code — see the completion batch below.)

## Security decisions

- Passwords hashed with PBKDF2-SHA256 (210k iterations, per-password salt).
- JWT with expiry (24h default), issuer/audience validation, one `act`
  claim per named action; every protected endpoint requires one action.
- No secrets in the repository. `Jwt:Key` comes from configuration /
  environment (`Jwt__Key`); the Development file carries a clearly labeled
  local-only key so first run works. Demo passwords are documented as
  trial-only.
- Login returns the same error for unknown user and wrong password.
- SYSTEM_LOGS never receives request bodies, passwords or tokens.
- Portfolio links must be `https://`.

## Database

SQLite by default (zero-setup trial), SQL Server by configuration
(`Database:Provider=SqlServer` + connection string). Schema is created on
first Development run (`Database:AutoMigrate`) and demo data seeded when
`Seed:DemoDataEnabled` is on (Development default).

## Tender mechanism (settled by Rami, 2026-12-20)

Open requests work as tenders. The requester may set an offer deadline
(max 90 days); bidding closes automatically after it, while the requester
can still award an existing offer. Offers are sealed: each provider sees
only their own offer, never competitors' prices; the requester sees all,
ranked by price, then provider rating, then promised delivery time. Every
offer carries a delivery time in days and optional terms. Publishing an
open request notifies providers who offer that skill; the requester is
notified of every offer; on award, losing providers are notified that
another offer was chosen.

## Completion batch (settled by Rami, 2026-12-20)

Rami deferred **phone OTP verification and real deployment** («اجل ال otp
والنشر الفعلي وكمل بالباقي») and the **revenue model waits for payment
licensing**. Everything else from the gap list was built:

- **Anti-gaming** — repeated mutual five-star ratings between the same pair
  (2+ each direction within 30 days) are held hidden and flagged for admin
  review; dismissing the flag republishes the rating. Rate limits: 10
  requests/day, 30 offers/day, 100 messages/hour, rejected with a clear
  Arabic reason and the stable `rate_limited` code (HTTP 429).
- **Arabic search** — normalization (diacritics/tatweel stripped, إ/أ/آ→ا,
  ة→ه, ى→ي, ؤ→و, ئ→ي) stored in indexed `SearchText` columns on users and
  skills; every query word must match; skill suggestions while typing
  (`GET /api/skills/suggest`).
- **Richer messaging** — image/PDF attachments (magic-byte check, 5 MB,
  parties-only download) and live SignalR notifications
  (`/hubs/notifications`, JWT via access_token on the hub path); stored
  notifications remain the source of truth.
- **External alerts** — e-mail on new offer/message behind
  `IExternalEmailNotifier`: explicit `Unconfigured` (reports not-sent) by
  default, `DevSimulation` refused outside Development, no real keys in the
  repo. A real provider is wired from configuration at deployment.
- **Public landing** — `GET /api/public/landing` (no auth): real counts,
  featured approved providers, latest open requests, skill categories; no
  contact details or internal ids.
- **Deeper admin** — growth/activity insights (14-day series, completion
  rate, average rating, weekly actives), a content-review queue, and
  rating-abuse flags.
- **New-account content review** — registration starts `PendingReview`:
  profile excluded from discovery/matches, requests created unpublished
  (`IsPendingReview`, no tender notifications), offers blocked with a clear
  reason. Admin approval publishes the account and its waiting requests;
  rejection hides the account.
- **Mobile** — Capacitor Android/iOS from the same React code
  (`app.skillsync.mobile`), pine/brass icons and splash, status-bar wiring;
  runbook in `web/MOBILE-README.md`. Native compilation, release signing,
  store listing and push notifications remain open gates.

## Logo (approved by Rami, 2026-12-20)

The mark is **«مدار التبادل بذيل مدبّب»** (exchange orbit with tapered
tails): two tapered arcs orbit one centre, each led by a round head, so
exchange/sync reads from the rotation itself — no arrows. Pine `#173f35`
and brass `#a97a24`; on dark pine the reversed variant uses paper
`#f5f3ec` and light brass `#c79a3d`. Rami chose it after rejecting the
interlocking-rings, stepped-S and arrow variants; the tapered tail was his
suggestion. Applied to the favicon, topbar and landing ledger
(`LogoMark` in `web/src/components/ui.tsx`), Capacitor Android/iOS icons
and splash at every size, and `web/resources` sources. Source SVG:
`web/public/logo.svg`.

## Google/GitHub sign-in (approved by Rami, 2026-12-21)

OAuth sign-in with Google and GitHub, free at both providers. Rules settled
with Rami: a brand-new OAuth account passes the same content review as a
normal registration (`PendingReview`); a **verified** provider e-mail
matching an existing account links to it (row in `ExternalLogins`) instead
of creating a duplicate; normal username/password registration stays.
Unverified/missing provider e-mail is rejected for linking/creation, so
nobody can claim another person's account. OAuth users get an unusable
random password hash. Flow: `GET /api/auth/external/{provider}/start`
(HMAC-signed state, 10-minute expiry) → provider → `.../callback` →
redirect to the web app with the session JWT in the URL fragment.
Client id/secret come from configuration/environment only
(`OAuth:Google:ClientId` / `OAuth__Google__ClientSecret`, same for GitHub);
absent keys = explicitly Unconfigured and the button is hidden
(`GET /api/auth/external/providers`). `OAuth:DevSimulation=true` simulates
both providers locally and is refused outside Development at startup, like
the e-mail simulation. App registration steps are in the root README.
