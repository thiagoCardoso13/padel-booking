# Padel Booking

Court booking for a padel club: 90-minute slots, peak pricing, 10-minute holds, and open matches that fill up to four players.

**Status:** work in progress (phase 3, booking API). See [docs/PLAN.md](docs/PLAN.md).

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
| GET | `/courts` | The club's courts |
| GET | `/availability?date=2027-02-17` | Slots, prices and free/taken per court for one day |
| POST | `/bookings` | Hold a slot for 10 minutes |
| POST | `/bookings/{id}/confirm` | Confirm a hold before it lapses |
| POST | `/bookings/{id}/cancel` | Release a hold, or cancel a confirmed booking up to 24 h before |
| GET | `/bookings/{id}` | One booking |

Failures are ProblemDetails with a stable `code` (`SlotTaken`, `HoldExpired`, `TooLateToCancel`, ...). Sign-in comes in the next phase; until then the player id is sent in the body.

The .NET tests start a real PostgreSQL in Docker (Testcontainers), so Docker must be running.

```bash
dotnet test
cd web && npm test
```
