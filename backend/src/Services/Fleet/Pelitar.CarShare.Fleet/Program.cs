using Pelitar.CarShare.Fleet.Data;
using Pelitar.CarShare.Fleet.Features.Vehicles;
using Pelitar.CarShare.Infrastructure.Auth;
using Pelitar.CarShare.Infrastructure.Health;
using Pelitar.CarShare.Infrastructure.Hosting;
using Pelitar.CarShare.Infrastructure.Messaging;
using Pelitar.CarShare.Infrastructure.Persistence;
using Pelitar.CarShare.Infrastructure.Telemetry;
using Pelitar.CarShare.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

builder.AddPlatformTelemetry("fleet");
builder.UseMkcertDevelopmentCertificate();

builder.Services.AddSingleton<IClock>(SystemClock.Instance);
builder.Services.AddPlatformPersistence<FleetDbContext>(builder.Configuration);
builder.Services.AddPlatformMessaging<FleetDbContext>(builder.Configuration);
builder.Services.AddPlatformAuth(builder.Configuration);
builder.Services.AddHealthChecks().AddDbReadinessCheck<FleetDbContext>();

var app = builder.Build();

await app.MigrateAsync<FleetDbContext>();

app.UsePlatformRequestId();
app.UseAuthentication();
app.UseAuthorization();

app.MapVehicles();
app.MapPlatformHealthChecks();
app.MapGet("/", () => Results.Ok(new { service = "fleet", status = "ok" }));

app.Run();
