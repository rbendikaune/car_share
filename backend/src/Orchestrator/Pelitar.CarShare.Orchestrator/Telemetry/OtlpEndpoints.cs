using Google.Protobuf;
using Microsoft.AspNetCore.SignalR;
using OpenTelemetry.Proto.Collector.Logs.V1;
using OpenTelemetry.Proto.Collector.Metrics.V1;
using OpenTelemetry.Proto.Collector.Trace.V1;
using OpenTelemetry.Proto.Metrics.V1;
using Pelitar.CarShare.Orchestrator.Hubs;

namespace Pelitar.CarShare.Orchestrator.Telemetry;

/// <summary>
/// Minimal OTLP/HTTP (protobuf) receiver. Services export traces, logs and
/// metrics here in dev; each signal is projected to a small DTO and pushed to
/// the dashboard over SignalR. This is what lets a developer watch "button press
/// → cascade of spans across services" live, without Jaeger/Grafana.
/// </summary>
public static class OtlpEndpoints
{
    private const string ProtobufContentType = "application/x-protobuf";

    public static IEndpointRouteBuilder MapOtlpReceiver(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/traces", async (HttpRequest request, IHubContext<DevHub> hub) =>
        {
            var bytes = await ReadBodyAsync(request);
            var payload = ExportTraceServiceRequest.Parser.ParseFrom(bytes);

            foreach (var resourceSpans in payload.ResourceSpans)
            {
                var service = OtlpConvert.ServiceName(resourceSpans.Resource);
                foreach (var scopeSpans in resourceSpans.ScopeSpans)
                foreach (var span in scopeSpans.Spans)
                {
                    var attributes = OtlpConvert.ToDictionary(span.Attributes);
                    attributes.TryGetValue(OtlpConvert.RequestIdKey, out var requestId);
                    requestId ??= OtlpConvert.Attribute(resourceSpans.Resource?.Attributes, OtlpConvert.RequestIdKey);

                    var dto = new SpanDto(
                        TraceId: OtlpConvert.Hex(span.TraceId),
                        SpanId: OtlpConvert.Hex(span.SpanId),
                        ParentSpanId: span.ParentSpanId.IsEmpty ? null : OtlpConvert.Hex(span.ParentSpanId),
                        Service: service,
                        Name: span.Name,
                        Kind: span.Kind.ToString(),
                        StartMs: OtlpConvert.NanosToMs(span.StartTimeUnixNano),
                        DurationMs: OtlpConvert.NanosToMs(span.EndTimeUnixNano - span.StartTimeUnixNano),
                        RequestId: requestId,
                        StatusCode: span.Status?.Code.ToString(),
                        Attributes: attributes);

                    await hub.Clients.All.SendAsync("span", dto);
                }
            }

            return ProtobufOk(new ExportTraceServiceResponse());
        });

        app.MapPost("/v1/logs", async (HttpRequest request, IHubContext<DevHub> hub) =>
        {
            var bytes = await ReadBodyAsync(request);
            var payload = ExportLogsServiceRequest.Parser.ParseFrom(bytes);

            foreach (var resourceLogs in payload.ResourceLogs)
            {
                var service = OtlpConvert.ServiceName(resourceLogs.Resource);
                foreach (var scopeLogs in resourceLogs.ScopeLogs)
                foreach (var record in scopeLogs.LogRecords)
                {
                    var attributes = OtlpConvert.ToDictionary(record.Attributes);
                    attributes.TryGetValue(OtlpConvert.RequestIdKey, out var requestId);

                    var dto = new OtelLogDto(
                        Service: service,
                        Severity: record.SeverityText.Length > 0 ? record.SeverityText : record.SeverityNumber.ToString(),
                        Body: OtlpConvert.Stringify(record.Body),
                        TraceId: record.TraceId.IsEmpty ? null : OtlpConvert.Hex(record.TraceId),
                        RequestId: requestId,
                        TimeMs: OtlpConvert.NanosToMs(record.TimeUnixNano),
                        Attributes: attributes);

                    await hub.Clients.All.SendAsync("otelLog", dto);
                }
            }

            return ProtobufOk(new ExportLogsServiceResponse());
        });

        app.MapPost("/v1/metrics", async (HttpRequest request, IHubContext<DevHub> hub) =>
        {
            var bytes = await ReadBodyAsync(request);
            var payload = ExportMetricsServiceRequest.Parser.ParseFrom(bytes);

            foreach (var resourceMetrics in payload.ResourceMetrics)
            {
                var service = OtlpConvert.ServiceName(resourceMetrics.Resource);
                foreach (var scopeMetrics in resourceMetrics.ScopeMetrics)
                foreach (var metric in scopeMetrics.Metrics)
                {
                    var (type, value, timeMs) = Summarize(metric);
                    await hub.Clients.All.SendAsync("metric", new MetricDto(service, metric.Name, type, value, timeMs));
                }
            }

            return ProtobufOk(new ExportMetricsServiceResponse());
        });

        return app;
    }

    private static (string Type, double? Value, double TimeMs) Summarize(Metric metric)
    {
        switch (metric.DataCase)
        {
            case Metric.DataOneofCase.Sum:
                var sum = metric.Sum.DataPoints.LastOrDefault();
                return ("sum", sum is null ? null : DataPointValue(sum), sum is null ? 0 : OtlpConvert.NanosToMs(sum.TimeUnixNano));
            case Metric.DataOneofCase.Gauge:
                var gauge = metric.Gauge.DataPoints.LastOrDefault();
                return ("gauge", gauge is null ? null : DataPointValue(gauge), gauge is null ? 0 : OtlpConvert.NanosToMs(gauge.TimeUnixNano));
            case Metric.DataOneofCase.Histogram:
                var hist = metric.Histogram.DataPoints.LastOrDefault();
                return ("histogram", hist?.Sum, hist is null ? 0 : OtlpConvert.NanosToMs(hist.TimeUnixNano));
            default:
                return (metric.DataCase.ToString().ToLowerInvariant(), null, 0);
        }
    }

    private static double DataPointValue(NumberDataPoint point) => point.ValueCase switch
    {
        NumberDataPoint.ValueOneofCase.AsDouble => point.AsDouble,
        NumberDataPoint.ValueOneofCase.AsInt => point.AsInt,
        _ => 0,
    };

    private static async Task<byte[]> ReadBodyAsync(HttpRequest request)
    {
        using var ms = new MemoryStream();
        await request.Body.CopyToAsync(ms);
        return ms.ToArray();
    }

    private static IResult ProtobufOk(Google.Protobuf.IMessage response)
        => Results.Bytes(response.ToByteArray(), ProtobufContentType);
}
