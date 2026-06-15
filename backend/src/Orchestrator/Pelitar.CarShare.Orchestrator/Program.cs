using Pelitar.CarShare.Orchestrator;
using Pelitar.CarShare.Orchestrator.Hubs;
using Pelitar.CarShare.Orchestrator.Services;
using Pelitar.CarShare.Orchestrator.Telemetry;

var builder = WebApplication.CreateBuilder(args);

// Service catalogue + launch profiles for the dev control plane.
builder.Configuration.AddJsonFile("orchestrator.config.json", optional: false, reloadOnChange: true);

// Serve HTTPS with the trusted mkcert dev certificate.
builder.UseMkcertDevelopmentCertificate();

builder.Services.AddSignalR();
builder.Services.AddSingleton<ProcessManager>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControlApi();
app.MapOtlpReceiver();
app.MapHub<DevHub>("/hub/dev");

app.MapGet("/health", () => Results.Ok(new { service = "orchestrator", status = "ok" }));

// Tear down all child services on shutdown.
app.Lifetime.ApplicationStopping.Register(() =>
    app.Services.GetRequiredService<ProcessManager>().StopAllAsync().GetAwaiter().GetResult());

app.Run();
