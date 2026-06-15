using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace Pelitar.CarShare.Infrastructure.Auth;

/// <summary>
/// Delegating handler that lifts the caller's access token onto outbound
/// HttpClient calls so the token (and, with the Baggage propagator, the request
/// id) flows through service-to-service hops. Resolution order: the BFF's saved
/// "access_token" (cookie session) → the inbound Authorization bearer header.
/// </summary>
public sealed class TokenRelayHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var context = httpContextAccessor.HttpContext;
        if (context is not null && request.Headers.Authorization is null)
        {
            string? token = await context.GetTokenAsync("access_token");

            if (string.IsNullOrEmpty(token))
            {
                var authorization = context.Request.Headers.Authorization.ToString();
                if (authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                    token = authorization["Bearer ".Length..].Trim();
            }

            if (!string.IsNullOrEmpty(token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}
