using Microsoft.AspNetCore.SignalR;
using Pelitar.CarShare.Orchestrator.Services;

namespace Pelitar.CarShare.Orchestrator.Hubs;

/// <summary>
/// Streams process logs, service status, and received OTLP telemetry (traces,
/// logs, metrics) to the dev dashboard. Server → client events:
/// processLog, serviceStatus, span, otelLog, metric.
/// </summary>
public sealed class DevHub(ProcessManager processManager) : Hub
{
    // Send current state when a client connects.
    public override async Task OnConnectedAsync()
    {
        foreach (var status in processManager.List())
            await Clients.Caller.SendAsync("serviceStatus", status);
        await base.OnConnectedAsync();
    }

    public IReadOnlyList<ServiceStatusDto> GetServices() => processManager.List();

    public IReadOnlyList<LogLineDto> GetLogs(string service) => processManager.Logs(service);
}
