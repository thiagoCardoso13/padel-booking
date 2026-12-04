# Padel Booking: plan

C#/.NET backend + React frontend for a padel club: court booking with peak pricing, 10-minute holds, and open matches that fill up to 4 players.

## Why this project

- Fills the .NET gap in the portfolio (Java, Python, Kotlin and TypeScript are covered).
- The domain differs from salon-booking (TypeScript) and space-booking-api (Java): fixed 90-minute slots, per-court pricing, temporary holds with expiry, and open matches (a booking that other players can join).
- Local context: Elche has many padel clubs. Demo club: "Club Padel Elche" with 4 courts.

## Stack (all free)

- Backend: C# 13, .NET 10 (or the latest LTS available), ASP.NET Core minimal APIs, EF Core + Npgsql, FluentValidation, JWT auth, Serilog.
- Frontend: React 19 + TypeScript + Vite, TanStack Query, React Router, plain CSS.
- Database: PostgreSQL (Neon free tier). Local: Docker Compose.
- Tests: xUnit, FluentAssertions, Testcontainers (real Postgres), Vitest + Testing Library, Playwright e2e.
- CI: GitHub Actions (build, test, lint, e2e).
- Deploy: API in Docker on Render (free web service), frontend on Vercel, DB on Neon. Fallback if Render sleeps too much: document the cold start.

## Scope

In:
1. Courts, opening hours, 90-minute slots, peak/off-peak price table.
2. Availability by day and court.
3. Booking with a 10-minute hold (slot reserved, then confirmed or released by a background job).
4. Players: register/login (JWT), my bookings, cancel up to 24 h before.
5. Open matches: a player publishes a match with a level range, up to 4 players join, the match is confirmed when full, released if not full 12 h before.
6. Owner area: day agenda, block a court (maintenance), price table, cancel.
7. Email: console sender in dev, Resend in prod (optional).

Out: online payments (hold only simulates the payment window), multiple clubs, mobile app, ranking/ELO.

## Key decisions to document

- No double booking: PostgreSQL exclusion constraint (btree_gist) on court + time range for active bookings and holds, not only application checks.
- Time: store UTC, club timezone Europe/Madrid, DST tests (2027-03-28, 2027-10-31).
- Holds expire through a hosted BackgroundService; expired holds are also ignored at read time so correctness never depends on the job.
- Open match join is atomic (single UPDATE with player count guard) and tested under concurrency.
- Clean separation: Domain (pure, no EF), Application, Infrastructure, Api. Domain tested without a database.

## Phases

0. **Skeleton.** Install the .NET SDK into ~/dev/tools (not on PATH). Solution with Domain, Application, Infrastructure, Api, Tests. React app in `web/`. /health endpoint, CI green, repo thiagoCardoso13/padel-booking (ask visibility first).
1. **Domain core.** Slots, pricing (peak/off-peak), opening hours, DST, cancellation rule, match fill rules. Pure unit tests.
2. **Persistence.** EF Core migrations, exclusion constraint, Testcontainers contract tests, seed for the demo club.
3. **API.** Availability, hold, confirm, cancel; validation; ProblemDetails errors; OpenAPI.
4. **Auth + players.** Register/login, JWT, my bookings, authorization policies.
5. **Open matches.** Publish, join, leave, auto-confirm, auto-release; concurrency test.
6. **React frontend.** Court grid by day, booking flow with hold countdown, my bookings, open matches board, owner agenda. Component tests.
7. **Background jobs + email.** Hold expiry, match release, reminders.
8. **E2E + deploy.** Playwright, Docker image, Render + Vercel + Neon, health checks.
9. **Final.** README (architecture, trade-offs, limits), demo GIF, portfolio card, LinkedIn Projects entry, post (English, no project/test counts; tell the date before scheduling). CV keeps 4 projects.

## Risks

- Render free tier sleeps: first request is slow. Say it in the README and add a loading state.
- No .NET experience gaps to hide: README states what was learned and what was left out.
