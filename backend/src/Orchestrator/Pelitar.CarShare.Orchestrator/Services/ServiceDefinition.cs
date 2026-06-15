namespace Pelitar.CarShare.Orchestrator.Services;

/// <summary>One controllable backend service, loaded from orchestrator.config.json.</summary>
public sealed class ServiceDefinition
{
    public required string Name { get; init; }

    /// <summary>Project directory, relative to the repository root.</summary>
    public required string Project { get; init; }

    public string LaunchProfile { get; init; } = "dev";
    public bool Watch { get; init; } = true;
    public string? Url { get; init; }
    public Dictionary<string, string> Env { get; init; } = [];
}

public sealed class OrchestratorConfig
{
    public List<ServiceDefinition> Services { get; init; } = [];
}

public enum ServiceState { Stopped, Starting, Running, Faulted }

public sealed record ServiceStatusDto(string Name, string State, int? Pid, string? Url, bool Watch, DateTimeOffset? StartedAt);

public sealed record LogLineDto(string Service, string Stream, string Text, long TimestampMs);
