using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using OpenTelemetry;

namespace Pelitar.CarShare.Infrastructure.Telemetry;

/// <summary>
/// Establishes the correlation/request id for every inbound HTTP request.
/// Precedence: an id already present in OpenTelemetry baggage (propagated from
/// an upstream caller) → inbound <c>X-Request-Id</c> header → a freshly minted id.
/// The chosen id is written to baggage (so it flows downstream over HTTP and the
/// bus), tagged on the current span, added to the log scope, and echoed back on
/// the response. This is the single thread that lets the orchestrator tie a
/// button press to every effect it triggers.
/// </summary>
public sealed class RequestIdMiddleware(RequestDelegate next, ILogger<RequestIdMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var requestId = Baggage.GetBaggage(PlatformConstants.RequestIdBaggageKey);

        if (string.IsNullOrEmpty(requestId)
            && context.Request.Headers.TryGetValue(PlatformConstants.RequestIdHeader, out var header))
        {
            requestId = header.ToString();
        }

        if (string.IsNullOrEmpty(requestId))
            requestId = Guid.NewGuid().ToString("N");

        Baggage.SetBaggage(PlatformConstants.RequestIdBaggageKey, requestId);
        Activity.Current?.SetTag(PlatformConstants.RequestIdTag, requestId);

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[PlatformConstants.RequestIdHeader] = requestId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { [PlatformConstants.RequestIdTag] = requestId }))
        {
            await next(context);
        }
    }
}
