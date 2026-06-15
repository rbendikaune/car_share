using System.Diagnostics;
using MassTransit;
using OpenTelemetry;

namespace Pelitar.CarShare.Infrastructure.Messaging;

// MassTransit already propagates W3C trace context across the broker. These
// filters additionally carry the correlation/request id in a message header so
// an async effect can always be traced back to the originating button press,
// even across consumers that start fresh spans.

public sealed class RequestIdSendFilter<T> : IFilter<SendContext<T>>
    where T : class
{
    public void Probe(ProbeContext context) => context.CreateFilterScope("requestIdSend");

    public Task Send(SendContext<T> context, IPipe<SendContext<T>> next)
    {
        var requestId = Baggage.GetBaggage(PlatformConstants.RequestIdBaggageKey);
        if (!string.IsNullOrEmpty(requestId))
            context.Headers.Set(PlatformConstants.RequestIdHeader, requestId);
        return next.Send(context);
    }
}

public sealed class RequestIdPublishFilter<T> : IFilter<PublishContext<T>>
    where T : class
{
    public void Probe(ProbeContext context) => context.CreateFilterScope("requestIdPublish");

    public Task Send(PublishContext<T> context, IPipe<PublishContext<T>> next)
    {
        var requestId = Baggage.GetBaggage(PlatformConstants.RequestIdBaggageKey);
        if (!string.IsNullOrEmpty(requestId))
            context.Headers.Set(PlatformConstants.RequestIdHeader, requestId);
        return next.Send(context);
    }
}

public sealed class RequestIdConsumeFilter<T> : IFilter<ConsumeContext<T>>
    where T : class
{
    public void Probe(ProbeContext context) => context.CreateFilterScope("requestIdConsume");

    public Task Send(ConsumeContext<T> context, IPipe<ConsumeContext<T>> next)
    {
        var requestId = context.Headers.Get<string>(PlatformConstants.RequestIdHeader);
        if (!string.IsNullOrEmpty(requestId))
        {
            Baggage.SetBaggage(PlatformConstants.RequestIdBaggageKey, requestId);
            Activity.Current?.SetTag(PlatformConstants.RequestIdTag, requestId);
        }
        return next.Send(context);
    }
}
