using System.Diagnostics;

namespace Pelitar.CarShare.Infrastructure;

/// <summary>
/// Cross-cutting names shared by every service so a single request id and trace
/// context flow identically over HTTP and over the message bus.
/// </summary>
public static class PlatformConstants
{
    /// <summary>ActivitySource for manually-created spans (business operations).</summary>
    public const string ActivitySourceName = "Pelitar.CarShare";

    /// <summary>HTTP + message header carrying the correlation id.</summary>
    public const string RequestIdHeader = "X-Request-Id";

    /// <summary>OpenTelemetry baggage key (propagates over HTTP via the Baggage propagator).</summary>
    public const string RequestIdBaggageKey = "request.id";

    /// <summary>Span/log attribute name for the correlation id.</summary>
    public const string RequestIdTag = "request.id";

    /// <summary>Shared source for business spans. Add it to the tracer via AddSource(ActivitySourceName).</summary>
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName);
}
