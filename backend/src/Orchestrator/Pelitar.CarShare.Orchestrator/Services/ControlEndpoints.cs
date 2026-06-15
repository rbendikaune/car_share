namespace Pelitar.CarShare.Orchestrator.Services;

public static class ControlEndpoints
{
    public static IEndpointRouteBuilder MapControlApi(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/services");

        group.MapGet("/", (ProcessManager pm) => Results.Ok(pm.List()));

        group.MapGet("/{name}/status", (string name, ProcessManager pm)
            => pm.Status(name) is { } status ? Results.Ok(status) : Results.NotFound());

        group.MapGet("/{name}/logs", (string name, ProcessManager pm) => Results.Ok(pm.Logs(name)));

        group.MapPost("/{name}/start", async (string name, ProcessManager pm)
            => await pm.StartAsync(name) ? Results.Ok(pm.Status(name)) : Results.NotFound());

        group.MapPost("/{name}/stop", async (string name, ProcessManager pm)
            => await pm.StopAsync(name) ? Results.Ok(pm.Status(name)) : Results.NotFound());

        group.MapPost("/{name}/restart", async (string name, ProcessManager pm)
            => await pm.RestartAsync(name) ? Results.Ok(pm.Status(name)) : Results.NotFound());

        group.MapPost("/start-all", async (ProcessManager pm) =>
        {
            foreach (var svc in pm.List())
                await pm.StartAsync(svc.Name);
            return Results.Ok(pm.List());
        });

        group.MapPost("/stop-all", async (ProcessManager pm) =>
        {
            await pm.StopAllAsync();
            return Results.Ok(pm.List());
        });

        return app;
    }
}
