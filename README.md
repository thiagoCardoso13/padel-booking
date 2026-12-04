# Padel Booking

Court booking for a padel club: 90-minute slots, peak pricing, 10-minute holds, and open matches that fill up to four players.

**Live demo:** https://padel-booking-dusky.vercel.app (create a free account to try it; the API runs on a free instance, so the first request after a quiet period can take about a minute). API description: https://padel-booking-api-tkt2.onrender.com/openapi/v1.json

![Demo: hold a court, confirm it, publish an open match](docs/demo.gif)

**Status:** complete. Plan and phases in [docs/PLAN.md](docs/PLAN.md).

## What is hard here

- **Two people, one slot.** A PostgreSQL exclusion constraint (`btree_gist`) makes overlapping bookings on a court impossible, whatever the application does. A lock per court serializes writers, because concurrent inserts into an exclusion constraint can deadlock (found by a stress test, fixed, and kept as a test).
- **Holds without a job.** A 10-minute hold blocks a slot only until it lapses; reads and writes treat a lapsed hold as free, so nothing depends on a scheduler being on time.
- **Open matches.** Up to four players, a level range, and an automatic release 12 hours before the start if the match is not full. Taking the last seat is safe under a race (optimistic concurrency, retry, then the rules decide).
- **Mail that is never lost or false.** An outbox table stores each message in the same transaction as the change that caused it; a worker sends it later with retries.
- **Time zones.** Slots follow club time (Madrid), including the daylight-saving nights.

## Trade-offs

- The token lives in `sessionStorage` (see the web app notes below); an httpOnly cookie is the next step for a real product.
- Prices and opening hours are in code; the owner cannot edit them or block a court from the UI.
- Mail goes to the log by default; the Resend sender is tested against a fake HTTP server only.
- Free-tier hosting: the API sleeps when idle.

## Stack

C# / .NET 10 (ASP.NET Core minimal APIs), PostgreSQL, React + TypeScript (Vite).

## Run

```bash
docker compose up -d db
dotnet run --project src/Padel.Api        # http://localhost:5080, migrates and seeds the demo club on start
cd web && npm install && npm run dev
```

API description: `GET http://localhost:5080/openapi/v1.json`.

| Method | Path | What it does |
| --- | --- | --- |
| POST | `/auth/register` | Create a player account, returns a token |
| POST | `/auth/login` | Sign in, returns a token (8 h) |
| GET | `/me` | The signed-in player |
| GET | `/me/bookings` | My bookings, newest first |
| GET | `/courts` | The club's courts |
| GET | `/availability?date=2027-02-17` | Slots, prices and free/taken per court for one day |
| POST | `/bookings` | Hold a slot for 10 minutes (signed in) |
| POST | `/bookings/{id}/confirm` | Confirm a hold before it lapses |
| POST | `/bookings/{id}/cancel` | Release a hold, or cancel a confirmed booking up to 24 h before |
| GET | `/bookings/{id}` | One booking |
| POST | `/bookings/{id}/match` | Publish an open match on my confirmed booking (level range) |
| GET | `/matches?level=4.5` | Open matches that have not started; optional level filter |
| GET | `/matches/{id}` | One match with its players |
| POST | `/matches/{id}/join` | Take a seat (my level must be inside the range) |
| POST | `/matches/{id}/leave` | Give the seat back (not the organizer) |
| POST | `/matches/{id}/cancel` | The organizer withdraws the match; the booking stays |
| GET | `/me/matches` | Matches I am in |
| GET | `/owner/agenda?date=2027-02-17` | Everything holding a court that day (owner only) |

Failures are ProblemDetails with a stable `code` (`SlotTaken`, `HoldExpired`, `TooLateToCancel`, ...). 
**Open matches.** A player publishes a match on a confirmed booking and sets a level range (1.0 to 7.0). Up to four play; the match is *Full* at four and goes back to *Open* if someone leaves. If it is not full 12 hours before the start, it is *Released* and its court booking is cancelled so the court is free again. Cancelling the booking cancels the match. Taking a seat is safe under a race: two people grabbing the last seat cannot both get it (the database refuses the second save, the match is read again, and the rules decide). The release is also applied whenever availability, a hold, or a match is read, so the court never stays stuck if a background job is late.

**Sign-in.** JWT bearer tokens (HS256, 8 hours). Passwords are hashed with PBKDF2 and a random salt; a wrong password and an unknown email answer identically; sign-in and sign-up are limited to 10 tries a minute per address. A booking always belongs to the signed-in player, and another player's booking looks like a missing one (404). The club owner account can see the day's agenda and cancel any booking at any time (the 24-hour notice applies to players only). Sign-up never creates owners.

**Configuration.** `Jwt:Key` (at least 32 characters) is required and the app will not start without it. For local development the demo club comes with `lucia@example.com`, `marc@example.com`, `irene@example.com`, `pablo@example.com` and `owner@example.com`, all with the development-only password from `appsettings.Development.json`. A deployment must set its own `Jwt__Key` and, if it seeds the demo, `Database__DemoPassword`.

**Background work and email.** A hosted worker repeats one round every minute (`Worker:Enabled`, `Worker:IntervalSeconds`): release matches that are not full 12 hours before the start, mark lapsed holds as expired in storage, queue a reminder 24 hours before each booking, and send waiting mail. Messages go through an outbox table: a message is stored in the same transaction as the change that caused it (a match filled, released or cancelled), so it is never lost and never sent for something that did not happen. A failed send is retried on the next round, up to five times, and one bad send does not hold up the others. Reminders have a unique key per person and booking, so repeating a round never doubles them. Reads still release due matches and ignore lapsed holds, so the worker being late or down never leaves a court stuck. Mail goes to the log by default; set `Mail__Provider=Resend`, `Mail__ApiKey` and `Mail__From` (a verified sender) to send for real. The worker uses the injected clock, so tests move time instead of waiting.

A booking made less than a day before it starts gets its reminder on the next round, right after it is confirmed.

**Web app.** Pick a day, see each court's slots with peak prices, hold one (a 10-minute countdown runs on the booking page), confirm or release it, publish a match on it, or join someone else's from the matches board (filtered by your level). The owner has a day agenda with a two-step cancel. The token is kept in `sessionStorage`: it disappears when the tab closes and is never sent to other sites, but a script injected into the page could read it. An httpOnly cookie would avoid that and is the usual next step for a real product; here the app has no user-supplied HTML, so the simpler option was chosen. If the server rejects the token (expired, or the key changed), the app signs out. Dev: Vite proxies `/api` to the API on port 5080; a deployed build sets `VITE_API_URL` and the API allows that origin through `Cors__AllowedOrigins`.

Not built: the owner cannot block a court or edit the price table from the UI (prices live in code).

**End-to-end tests.** `e2e/` drives a real Chromium (Playwright) against PostgreSQL, the API from its Docker image and the production build of the web app: sign in and out, hold-confirm-cancel, two players racing for one slot, joining and leaving a match, the owner freeing a court, and closed pages. Run them with:

```bash
docker compose --profile full up -d --build
cd e2e && npm install && npx playwright install chromium && npx playwright test
```

Deploying (Neon + Render + Vercel, all free): see [docs/DEPLOY.md](docs/DEPLOY.md).

The .NET tests start a real PostgreSQL in Docker (Testcontainers), so Docker must be running.

```bash
dotnet test
cd web && npm test
```
