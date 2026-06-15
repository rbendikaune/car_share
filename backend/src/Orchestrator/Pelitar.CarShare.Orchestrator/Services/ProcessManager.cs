using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;
using Pelitar.CarShare.Orchestrator.Hubs;

namespace Pelitar.CarShare.Orchestrator.Services;

/// <summary>
/// Dev control plane: launches each backend service with `dotnet watch run`,
/// captures stdout/stderr, and streams everything to connected SignalR clients.
/// </summary>
public sealed class ProcessManager
{
    private const int LogBufferPerService = 500;

    private readonly ConcurrentDictionary<string, ManagedService> _services = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _repoRoot;
    private readonly IHubContext<DevHub> _hub;
    private readonly ILogger<ProcessManager> _logger;

    public ProcessManager(IConfiguration configuration, IHubContext<DevHub> hub, ILogger<ProcessManager> logger, IHostEnvironment env)
    {
        _hub = hub;
        _logger = logger;
        _repoRoot = FindRepoRoot(env.ContentRootPath)
            ?? throw new InvalidOperationException("Could not locate the repository root (no parent 'backend' directory found).");

        var config = new OrchestratorConfig();
        configuration.GetSection("Orchestrator").Bind(config);
        foreach (var def in config.Services)
            _services[def.Name] = new ManagedService(def);
    }

    public IReadOnlyList<ServiceStatusDto> List() => _services.Values.Select(s => s.ToStatus()).ToList();

    public ServiceStatusDto? Status(string name) => _services.TryGetValue(name, out var s) ? s.ToStatus() : null;

    public IReadOnlyList<LogLineDto> Logs(string name)
        => _services.TryGetValue(name, out var s) ? s.Snapshot() : [];

    public async Task<bool> StartAsync(string name)
    {
        if (!_services.TryGetValue(name, out var svc)) return false;

        lock (svc.Gate)
        {
            if (svc.Process is { HasExited: false })
                return true;

            var projectDir = Path.GetFullPath(Path.Combine(_repoRoot, svc.Definition.Project));
            var arguments = svc.Definition.Watch
                ? $"watch run --launch-profile {svc.Definition.LaunchProfile} --non-interactive"
                : $"run --launch-profile {svc.Definition.LaunchProfile}";

            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = arguments,
                WorkingDirectory = projectDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.Environment["DOTNET_WATCH_RESTART_ON_RUDE_EDIT"] = "1";
            foreach (var (key, value) in svc.Definition.Env)
                startInfo.Environment[key] = value;

            var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => Publish(svc, "out", e.Data);
            process.ErrorDataReceived += (_, e) => Publish(svc, "err", e.Data);
            process.Exited += (_, _) =>
            {
                svc.State = ServiceState.Stopped;
                _ = BroadcastStatusAsync(svc);
            };

            svc.State = ServiceState.Starting;
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            svc.Process = process;
            svc.StartedAt = DateTimeOffset.UtcNow;
            svc.State = ServiceState.Running;
        }

        await BroadcastStatusAsync(svc);
        return true;
    }

    public async Task<bool> StopAsync(string name)
    {
        if (!_services.TryGetValue(name, out var svc)) return false;

        lock (svc.Gate)
        {
            if (svc.Process is { HasExited: false } process)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (Exception ex) { _logger.LogWarning(ex, "Failed to stop {Service}.", name); }
            }
            svc.Process = null;
            svc.State = ServiceState.Stopped;
        }

        await BroadcastStatusAsync(svc);
        return true;
    }

    public async Task<bool> RestartAsync(string name)
    {
        await StopAsync(name);
        await Task.Delay(500);
        return await StartAsync(name);
    }

    public async Task StopAllAsync()
    {
        foreach (var name in _services.Keys)
            await StopAsync(name);
    }

    private void Publish(ManagedService svc, string stream, string? text)
    {
        if (text is null) return;
        var line = new LogLineDto(svc.Definition.Name, stream, text, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        svc.Append(line);
        _ = _hub.Clients.All.SendAsync("processLog", line);
    }

    private Task BroadcastStatusAsync(ManagedService svc)
        => _hub.Clients.All.SendAsync("serviceStatus", svc.ToStatus());

    private static string? FindRepoRoot(string startPath)
    {
        var dir = new DirectoryInfo(startPath);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "backend"))
                && File.Exists(Path.Combine(dir.FullName, "backend", "Pelitar.CarShare.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return null;
    }

    private sealed class ManagedService(ServiceDefinition definition)
    {
        public ServiceDefinition Definition { get; } = definition;
        public object Gate { get; } = new();
        public Process? Process { get; set; }
        public ServiceState State { get; set; } = ServiceState.Stopped;
        public DateTimeOffset? StartedAt { get; set; }

        private readonly Queue<LogLineDto> _buffer = new();

        public void Append(LogLineDto line)
        {
            lock (_buffer)
            {
                _buffer.Enqueue(line);
                while (_buffer.Count > LogBufferPerService) _buffer.Dequeue();
            }
        }

        public IReadOnlyList<LogLineDto> Snapshot()
        {
            lock (_buffer) return _buffer.ToList();
        }

        public ServiceStatusDto ToStatus()
        {
            var pid = Process is { HasExited: false } p ? p.Id : (int?)null;
            return new ServiceStatusDto(Definition.Name, State.ToString(), pid, Definition.Url, Definition.Watch, StartedAt);
        }
    }
}
