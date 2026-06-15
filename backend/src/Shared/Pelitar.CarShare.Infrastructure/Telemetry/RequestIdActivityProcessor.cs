using System.Diagnostics;
using OpenTelemetry;

namespace Pelitar.CarShare.Infrastructure.Telemetry;

/// <summary>
/// Stamps the correlation id from baggage onto every span as it starts, so the
/// request id is queryable on child spans (DB calls, HTTP calls, bus publishes)
/// — not only the root request span.
/// </summary>
public sealed class RequestIdActivityProcessor : BaseProcessor<Activity>
{
    public override void OnStart(Activity data)
    {
        var requestId = Baggage.GetBaggage(PlatformConstants.RequestIdBaggageKey);
        if (!string.IsNullOrEmpty(requestId))
            data.SetTag(PlatformConstants.RequestIdTag, requestId);
    }
}
