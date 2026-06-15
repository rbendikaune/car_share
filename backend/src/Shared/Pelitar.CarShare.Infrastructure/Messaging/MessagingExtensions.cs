using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pelitar.CarShare.Infrastructure.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// Wires MassTransit + RabbitMQ with the EF Core transactional outbox (bus
    /// outbox) and consumer inbox on <typeparamref name="TDbContext"/>, the
    /// request-id propagation filters, and sensible retry defaults. Consumers
    /// and sagas are registered via the <paramref name="configure"/> callback.
    /// RabbitMQ settings are read from the "RabbitMq" config section.
    /// </summary>
    public static IServiceCollection AddPlatformMessaging<TDbContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<IBusRegistrationConfigurator>? configure = null)
        where TDbContext : DbContext
    {
        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();

            x.AddEntityFrameworkOutbox<TDbContext>(o =>
            {
                o.UsePostgres();
                o.UseBusOutbox();
                o.DuplicateDetectionWindow = TimeSpan.FromMinutes(30);
            });

            configure?.Invoke(x);

            x.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(
                    configuration["RabbitMq:Host"] ?? "localhost",
                    configuration["RabbitMq:VirtualHost"] ?? "/",
                    h =>
                    {
                        h.Username(configuration["RabbitMq:Username"] ?? "guest");
                        h.Password(configuration["RabbitMq:Password"] ?? "guest");
                    });

                cfg.UseSendFilter(typeof(RequestIdSendFilter<>), context);
                cfg.UsePublishFilter(typeof(RequestIdPublishFilter<>), context);
                cfg.UseConsumeFilter(typeof(RequestIdConsumeFilter<>), context);

                cfg.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(2)));

                cfg.ConfigureEndpoints(context);
            });
        });

        return services;
    }
}
