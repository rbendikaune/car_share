using Pelitar.CarShare.FleetCapacity.Data;
using Pelitar.CarShare.FleetCapacity.Features;
using Pelitar.CarShare.Infrastructure.Auth;
using Pelitar.CarShare.Infrastructure.Health;
using Pelitar.CarShare.Infrastructure.Hosting;
using Pelitar.CarShare.Infrastructure.Messaging;
using Pelitar.CarShare.Infrastructure.Persistence;
using Pelitar.CarShare.Infrastructure.Telemetry;
using Pelitar.CarShare.SharedKernel;

var builder = WebApplication.CreateBuilder(args);

builder.AddPlatformTelemetry("fleetcapacity");
builder.UseMkcertDevelopmentCertificate();

builder.Services.AddSingleton<IClock>(SystemClock.Instance);
builder.Services.AddPlatformPersistence<FleetCapacityDbContext>(builder.Configuration);
builder.Services.AddPlatformMessaging<FleetCapacityDbContext>(builder.Configuration, x =>
{
    x.AddConsumer<VehicleRegisteredConsumer>();
});
builder.Services.AddPlatformAuth(builder.Configuration);
builder.Services.AddHealthChecks().AddDbReadinessCheck<FleetCapacityDbContext>();

var app = builder.Build();

await app.MigrateAsync<FleetCapacityDbContext>();

app.UsePlatformRequestId();
app.UseAuthentication();
app.UseAuthorization();

app.MapCapacity();
app.MapPlatformHealthChecks();
app.MapGet("/", () => Results.Ok(new { service = "fleetcapacity", status = "ok" }));

app.Run();
