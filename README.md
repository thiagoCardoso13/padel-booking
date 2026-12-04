# Padel Booking

Court booking for a padel club: 90-minute slots, peak pricing, 10-minute holds, and open matches that fill up to four players.

**Status:** work in progress (phase 0, skeleton). See [docs/PLAN.md](docs/PLAN.md).

## Stack

C# / .NET 10 (ASP.NET Core minimal APIs), PostgreSQL, React + TypeScript (Vite).

## Run

```bash
dotnet run --project src/Padel.Api --urls http://localhost:5080
cd web && npm install && npm run dev
```

```bash
dotnet test
cd web && npm test
```
