# Padel Booking

Court booking for a padel club: 90-minute slots, peak pricing, 10-minute holds, and open matches that fill up to four players.

**Status:** work in progress (phase 4, sign-in). See [docs/PLAN.md](docs/PLAN.md).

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

Failures are ProblemDetails with a stable `code` (`SlotTaken`, `HoldExpired`, `TooLateToCancel`, ...). 
**Sign-in.** JWT bearer tokens (HS256, 8 hours). Passwords are hashed with PBKDF2 and a random salt; a wrong password and an unknown email answer identically; sign-in and sign-up are limited to 10 tries a minute per address. A booking always belongs to the signed-in player, and another player's booking looks like a missing one (404). The club owner account can see and cancel any booking. Sign-up never creates owners.

**Configuration.** `Jwt:Key` (at least 32 characters) is required and the app will not start without it. For local development the demo club comes with `lucia@example.com`, `marc@example.com`, `irene@example.com`, `pablo@example.com` and `owner@example.com`, all with the development-only password from `appsettings.Development.json`. A deployment must set its own `Jwt__Key` and, if it seeds the demo, `Database__DemoPassword`.

The .NET tests start a real PostgreSQL in Docker (Testcontainers), so Docker must be running.

```bash
dotnet test
cd web && npm test
```
