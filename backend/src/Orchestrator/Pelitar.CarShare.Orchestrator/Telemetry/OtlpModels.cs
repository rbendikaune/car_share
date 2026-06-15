namespace Pelitar.CarShare.Orchestrator.Telemetry;

// Lightweight projections of OTLP signals broadcast to the dev dashboard. The
// RequestId field is the thread that ties a span/log back to the originating
// button press across HTTP and the bus.

public sealed record SpanDto(
    string TraceId, string SpanId, string? ParentSpanId, string Service, string Name,
    string Kind, double StartMs, double DurationMs, string? RequestId, string? StatusCode,
    Dictionary<string, string> Attributes);

public sealed record OtelLogDto(
    string Service, string Severity, string Body, string? TraceId, string? RequestId,
    double TimeMs, Dictionary<string, string> Attributes);

public sealed record MetricDto(string Service, string Name, string Type, double? Value, double TimeMs);
