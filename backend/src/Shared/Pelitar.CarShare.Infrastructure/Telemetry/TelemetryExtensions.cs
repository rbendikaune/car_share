using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Pelitar.CarShare.Infrastructure.Telemetry;

public static class TelemetryExtensions
{
    /// <summary>
    /// Wires OpenTelemetry traces + metrics + logs with the OTLP exporter. The
    /// exporter endpoint/protocol come from the standard OTEL_EXPORTER_OTLP_*
    /// environment variables (pointed at the dev orchestrator's receiver).
    /// Propagation uses W3C trace-context + baggage so the request id travels
    /// across every HTTP hop automatically.
    /// </summary>
    public static TBuilder AddPlatformTelemetry<TBuilder>(this TBuilder builder, string serviceName)
        where TBuilder : IHostApplicationBuilder
    {
        Sdk.SetDefaultTextMapPropagator(new CompositeTextMapPropagator(
        [
            new TraceContextPropagator(),
            new BaggagePropagator(),
        ]));

        var resource = ResourceBuilder.CreateDefault()
            .AddService(serviceName: serviceName, serviceVersion: ThisAssemblyVersion(), serviceInstanceId: Environment.MachineName);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName, serviceVersion: ThisAssemblyVersion(), serviceInstanceId: Environment.MachineName))
            .WithTracing(tracing => tracing
                .AddSource(PlatformConstants.ActivitySourceName)
                .AddSource("MassTransit")
                .SetSampler(new AlwaysOnSampler())
                .AddAspNetCoreInstrumentation(o => o.RecordException = true)
                .AddHttpClientInstrumentation()
                .AddSource("Npgsql")
                .AddProcessor(new RequestIdActivityProcessor())
                .AddOtlpExporter())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddOtlpExporter());

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.SetResourceBuilder(resource);
            logging.IncludeScopes = true;
            logging.IncludeFormattedMessage = true;
            logging.ParseStateValues = true;
            logging.AddOtlpExporter();
        });

        return builder;
    }

    private static string ThisAssemblyVersion()
        => typeof(TelemetryExtensions).Assembly.GetName().Version?.ToString() ?? "1.0.0";
}
