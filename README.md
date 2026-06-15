# Pelitar Car Share — platform

Microservices backend + frontends for the car-sharing platform described in
[`handoff.md`](./handoff.md). This repository currently contains the **foundation**:
shared platform libraries, the auth server, two domain services, the public BFF,
a dev orchestrator, the web frontend, and the local infrastructure.

## Architecture

```
                       ┌──────────────────────────┐
  Nuxt web app  ─────▶ │  BFF  (Pelitar.CarShare.Web) │ ─┬─▶ Fleet         (7002)
  (3000, NuxtUI)       │  OIDC cookie session,        │  ├─▶ FleetCapacity (7003)
  mobile app  ─bearer▶ │  token relay (7000)          │  └─▶ … (future contexts)
                       └──────────────┬───────────────┘
                                      │ OIDC / JWT (JWKS)
                                      ▼
                            Identity + OpenIddict (7001)

  Async: Fleet ──VehicleRegistered──▶ RabbitMQ ──▶ FleetCapacity (FleetGrowth ledger entry)
  Telemetry: every service ──OTLP/http──▶ Orchestrator dev receiver (5100) ──SignalR──▶ dashboard
```

- **Auth** — ASP.NET Core Identity + **OpenIddict** (authorization code + PKCE, refresh tokens) issues
  JWT access tokens. The BFF holds the web session and **relays** the access token downstream; the
  mobile app uses bearer tokens directly. Resource servers validate via JWKS.
- **Messaging** — MassTransit + RabbitMQ with the EF Core **outbox** (guaranteed publish) and consumer
  **inbox** (dedup), wired once in `Pelitar.CarShare.Infrastructure`.
- **Telemetry** — OpenTelemetry traces/metrics/logs. A single **`request.id`** + W3C trace context flow
  through every HTTP hop **and** every bus message, so an effect can be traced back to the button press
  that caused it. In dev, all signals stream to the orchestrator (no Jaeger/Grafana needed).
- **Data** — PostgreSQL/TimescaleDB, **database-per-service** (`identity`, `fleet`, `fleetcapacity`).

## Layout

| Path | What |
|---|---|
| `backend/src/Shared/*` | SharedKernel (DDD primitives), Contracts (integration events), Infrastructure (the reusable platform) |
| `backend/src/Services/Identity` | Auth server (Identity + OpenIddict) |
| `backend/src/Services/Fleet` | Vehicles/hubs/categories; publishes `VehicleRegistered` |
| `backend/src/Services/FleetCapacity` | Double-entry capacity ledger (`capacity_entries`); consumes `VehicleRegistered` |
| `backend/src/Bff/Pelitar.CarShare.Web` | The BFF (public API for the frontends) |
| `backend/src/Orchestrator` | Dev-only control plane + OTLP receiver + bundled dashboard |
| `frontend/` | Nuxt 4 + NuxtUI web app |
| `docker-compose.yml` | Postgres (Timescale HA), Redis, RabbitMQ — data in `./local/<svc>` |
| `init-certs.ps1` / `.sh` | mkcert dev certificate → `./local/certificates` |

## Prerequisites

.NET 10 SDK · Node 20+ · Docker · [mkcert](https://github.com/FiloSottile/mkcert) ·
`dotnet tool install --global dotnet-ef`

## Getting started

```bash
# 1. Dev TLS certificate (installs the local CA — needed so services trust each other over HTTPS)
pwsh ./init-certs.ps1            # or: ./init-certs.sh

# 2. Infrastructure (Postgres/Timescale, Redis, RabbitMQ)
cp .env.example .env
docker compose up -d

# 3. Backend — run everything through the dev orchestrator
cd backend/src/Orchestrator/Pelitar.CarShare.Orchestrator
dotnet run                       # builds the dashboard, opens https://localhost:7100
#   → click "Start all" to launch every service with `dotnet watch`
#   → watch live logs + the request-id trace timeline

# 4. Frontend
cd frontend
npm install
npm run dev                      # https://localhost:3000
```

Each service also runs standalone: `dotnet run --launch-profile dev` from its project folder
(applies EF migrations on startup). Databases are created by `docker/init-db.sql`.

### Dev ports

| Service | URL |
|---|---|
| BFF | https://localhost:7000 |
| Identity | https://localhost:7001 |
| Fleet | https://localhost:7002 |
| FleetCapacity | https://localhost:7003 |
| Orchestrator (OTLP receiver `http://localhost:5100`) | https://localhost:7100 |
| Frontend | https://localhost:3000 |

Dev seed login: `admin@pelitar.local` / `Passw0rd!`.

## End-to-end: trace a button press

1. Open the frontend, **Sign in** (redirects through the BFF → Identity).
2. **Register a vehicle**, then **Load overview** — the BFF fans out to Fleet + FleetCapacity
   (token relayed). Registering a vehicle publishes `VehicleRegistered`; FleetCapacity consumes it
   and posts a `FleetGrowth` ledger entry (DR Available / CR TotalFleet), so the vehicle then shows
   up as available capacity.
3. In the **orchestrator dashboard**, find the trace grouped by its `request.id`: BFF → HTTP → Fleet
   → published message → FleetCapacity consumer, with timings — one thread from the click to every effect.

## Adding a new bounded context

Copy a service project, reference `Infrastructure` + `SharedKernel` + `Contracts`, then in `Program.cs`:
`AddPlatformTelemetry` · `AddPlatformPersistence<TContext>` · `AddPlatformMessaging<TContext>` ·
`AddPlatformAuth` · `MapPlatformHealthChecks` · `UsePlatformRequestId`. Add it to
`orchestrator.config.json` and a database to `docker/init-db.sql`.

## Deferred (see `handoff.md`)

Booking, Pricing, Payment, Telematics, Damage & Inspection, Notifications, Leasing; the full ledger
query library and sagas; read-model projections; the mobile app; Kubernetes/Helm.
