# CLAUDE.md — Pelitar Car Share

Guidance for working in this repo. Domain/architecture spec lives in `handoff.md`;
end-user setup in `README.md`. This file captures conventions and non-obvious context.

## What this is

A .NET 10 microservices platform for a car-sharing service. The repo currently holds the
**foundation** (not all 10 bounded contexts). Built: shared platform libs, auth server,
Fleet, FleetCapacity, the public BFF, a dev orchestrator, the Nuxt frontend, and local infra.

**Deferred** (see `handoff.md`): Booking, Pricing, Payment, Telematics, Damage & Inspection,
Notifications, Leasing; the full capacity-ledger query library and sagas; read-model
projections; the mobile app; Kubernetes/Helm.

## Stack

.NET 10 · ASP.NET Core Identity + **OpenIddict 7** (auth) · **MassTransit 8 + RabbitMQ**
(outbox/inbox) · **EF Core 10 + Npgsql**, PostgreSQL/TimescaleDB · **OpenTelemetry** (OTLP) ·
**Nuxt 4.4.8 + NuxtUI 4** frontend · Vite (orchestrator dashboard) · mkcert dev certs · Docker Compose.

> Note: the brief said "Nuxt 4.4.1"; that version doesn't exist on npm — using latest 4.4.8 + NuxtUI v4.

## Layout

```
backend/
  Pelitar.CarShare.slnx            # .slnx solution
  Directory.Build.props            # net10.0, nullable, implicit usings (all projects)
  Directory.Packages.props         # central package management (versions here, NOT in csproj)
  src/Shared/
    Pelitar.CarShare.SharedKernel  # Entity, AggregateRoot, ValueObject, Money, Result, DomainEvent, IClock
    Pelitar.CarShare.Contracts     # integration events (versioned bus contracts)
    Pelitar.CarShare.Infrastructure# THE platform layer — see below
  src/Services/{Identity,Fleet,FleetCapacity}/...
  src/Bff/Pelitar.CarShare.Web     # the BFF (public API for the frontends)
  src/Orchestrator/Pelitar.CarShare.Orchestrator  # dev-only; bundled Vite UI in ClientApp -> wwwroot
frontend/                          # Nuxt 4 app (app/ dir convention)
docker-compose.yml + .override.yml # postgres(timescale-ha), redis, rabbitmq -> ./local/<svc>
docker/init-db.sql                 # creates identity/fleet/fleetcapacity DBs
init-certs.ps1 / .sh               # mkcert -> ./local/certificates
local/                             # gitignored: all container data + dev certs
```

## Platform conventions (Pelitar.CarShare.Infrastructure)

Every service's `Program.cs` composes these extensions — wire cross-cutting concerns here, not per service:

- `builder.AddPlatformTelemetry("<service>")` — OTel traces/metrics/logs, OTLP exporter (env-driven),
  W3C tracecontext + **baggage** propagation, `request.id` enricher.
- `builder.UseMkcertDevelopmentCertificate()` — Kestrel HTTPS from `./local/certificates` (auto-discovered
  by walking up from content root; PFX round-trip required on Windows).
- `services.AddPlatformPersistence<TContext>(config)` — Npgsql + **snake_case** + retry; conn string
  `ConnectionStrings:Postgres`.
- `services.AddPlatformMessaging<TContext>(config, x => x.AddConsumer<...>())` — MassTransit + RabbitMQ,
  EF outbox (UseBusOutbox) + consumer inbox, request-id propagation filters, retry.
- `services.AddPlatformAuth(config)` — JWT bearer resource server (`Authentication:Authority`,
  optional `Authentication:Audience`). `services.AddTokenRelay()` + `.AddHttpMessageHandler<TokenRelayHandler>()`
  forwards the caller's access token downstream.
- `services.AddHealthChecks().AddDbReadinessCheck<TContext>()` + `app.MapPlatformHealthChecks()`
  → `/health/live`, `/health/ready`.
- `app.UsePlatformRequestId()` — establishes/propagates `X-Request-Id`.

Domain `DbContext`s derive from `PlatformDbContext` (adds outbox/inbox tables). Each service owns its
own database (**database-per-service**). Each has an `IDesignTimeDbContextFactory` so `dotnet ef` works
without the web host. Migrations applied at startup via `app.MigrateAsync<TContext>()`.

### The request.id thread (core goal)

A single `request.id` (correlation id) + W3C trace context flows through **every HTTP hop and every bus
message**, so any effect traces back to the originating action. HTTP: baggage propagator. Bus:
`RequestId{Send,Publish,Consume}Filter` copy it into/out of message headers. It's a span tag and a log
scope. In dev all signals stream to the orchestrator's OTLP receiver → SignalR dashboard.

## Auth model

- **Identity** = OpenIddict authorization server. Authorization Code + PKCE + refresh tokens (web & app),
  client-credentials for service-to-service. Access tokens are **plain JWT** (`DisableAccessTokenEncryption`)
  so resource servers validate via JWKS. Seeded dev clients: `web-bff` (confidential) and `mobile-app` (public).
- **BFF** holds the web OIDC cookie session and **relays** the access token to Fleet/FleetCapacity. Dual
  auth scheme ("smart" policy): cookie for the SPA, bearer for the mobile app.
- **Fleet/FleetCapacity** are resource servers (validate relayed JWTs).
- Dev seed user: `admin@pelitar.local` / `Passw0rd!`.

## Dev workflow

```bash
pwsh ./init-certs.ps1          # once — mkcert -install is INTERACTIVE (system trust prompt)
cp .env.example .env && docker compose up -d
# Backend: run the orchestrator, then "Start all" (launches each service via `dotnet watch`)
cd backend/src/Orchestrator/Pelitar.CarShare.Orchestrator && dotnet run
cd frontend && npm install && npm run dev
```

Each service also runs standalone: `dotnet run --launch-profile dev` (the only launch profile; sets ports + OTLP env).

### Ports

bff 7000 · identity 7001 · fleet 7002 · fleetcapacity 7003 · orchestrator 7100
(OTLP receiver `http://localhost:5100`) · frontend 3000. Postgres 5432, Redis 6379, RabbitMQ 5672/15672.

### Build notes

- Central Package Management: add versions to `Directory.Packages.props`, reference (no version) in csproj.
- `dotnet build` of the orchestrator also runs `npm install`/`vite build` for the dashboard. Use
  `-p:SkipClientBuild=true` for fast .NET-only builds.
- EF: `dotnet tool install --global dotnet-ef`; add `~/.dotnet/tools` to PATH. Migrations live in each
  service's `Data/Migrations`.

## Gotchas / decisions (learned the hard way)

- **Processes:** `dotnet run`/`dotnet watch` launch the **apphost `Pelitar.CarShare.<name>.exe`**, not
  `dotnet.exe`. To kill leftovers: `Get-Process Pelitar.CarShare.* | Stop-Process -Force`. Stale apphosts
  holding ports are the usual "failed to start" cause.
- **mkcert `-install` is interactive** (Windows trust prompt) — leave it to the user. Without the CA
  installed, service-to-service HTTPS (BFF→Identity JWKS) fails TLS trust.
- **Orchestrator does NOT reference Infrastructure** (keeps the dev tool lean — no EF/MassTransit/OTel).
  It has its own copy of the mkcert loader (`DevCertificate.cs`) — duplicated ~20 lines on purpose.
- **OpenIddict userinfo** controller action needs
  `[Authorize(AuthenticationSchemes = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)]` or `User`
  is the wrong (cookie) principal → `insufficient_access` (ID2025) → BFF login fails.
- **Identity/OpenIddict tables stay PascalCase** (they set names explicitly, overriding snake_case);
  our domain tables (`vehicles`, `capacity_entries`) are snake_case.
- **Windows + PEM cert:** Kestrel can't use a PEM directly — round-trip via
  `X509CertificateLoader.LoadPkcs12(pem.Export(Pfx))`.
- VS Code C# Dev Kit build host can lock project dirs; `dotnet build-server shutdown` + stopping the
  `BuildHost` process frees them.

## Adding a bounded context

Copy a service project; reference Infrastructure + SharedKernel + Contracts; in `Program.cs` compose the
platform extensions above. Derive its `DbContext` from `PlatformDbContext`, add a design-time factory and
initial migration, add the DB to `docker/init-db.sql`, and register the service in
`backend/src/Orchestrator/.../orchestrator.config.json`.
