using Microsoft.AspNetCore.Builder;

namespace Pelitar.CarShare.Infrastructure.Telemetry;

public static class RequestIdMiddlewareExtensions
{
    /// <summary>
    /// Adds the correlation/request-id middleware. Place this early in the
    /// pipeline (after routing/auth instrumentation, before endpoints) so the
    /// id is established for the whole request.
    /// </summary>
    public static IApplicationBuilder UsePlatformRequestId(this IApplicationBuilder app)
        => app.UseMiddleware<RequestIdMiddleware>();
}
