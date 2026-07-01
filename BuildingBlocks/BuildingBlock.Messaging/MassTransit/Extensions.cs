
using System.Text.Json;
using System.Text.Json.Serialization;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace BuildingBlock.Messaging.MassTransit
{
    public static class Extensions
    {
        public static IServiceCollection AddMessageBroker(this IServiceCollection services, IConfiguration configuration, Assembly? assembly = null)
        {
            services.AddMassTransit(config =>
            {
                config.SetKebabCaseEndpointNameFormatter();

                config.AddConfigureEndpointsCallback((_, _, receiveConfigurator) =>
                {
                    receiveConfigurator.UseMessageRetry(r => r.Interval(3, TimeSpan.FromSeconds(5)));
                    receiveConfigurator.UseDelayedRedelivery(r =>
                    {
                        r.Intervals(
                            TimeSpan.FromMinutes(1),
                            TimeSpan.FromMinutes(5),
                            TimeSpan.FromMinutes(15));
                    });
                });

                if (assembly is not null)
                {
                    config.AddConsumers(assembly);
                }

                config.UsingRabbitMq((ctx, cfg) =>
                {
                    var brokerUriString = configuration.GetConnectionString("messagebroker")
                                          ?? configuration["MessageBroker:Host"]
                                          ?? throw new InvalidOperationException(
                                              "RabbitMQ URI missing: set ConnectionStrings:messagebroker (Aspire) or MessageBroker:Host.");

                    if (!Uri.TryCreate(brokerUriString, UriKind.Absolute, out var rabbitUri))
                        throw new InvalidOperationException($"Invalid RabbitMQ URI: {brokerUriString}");

                    cfg.Host(rabbitUri, host =>
                    {
                        if (string.IsNullOrEmpty(rabbitUri.UserInfo))
                        {
                            var user = configuration["MessageBroker:Username"];
                            var pass = configuration["MessageBroker:Password"];
                            if (!string.IsNullOrEmpty(user))
                                host.Username(user);
                            if (!string.IsNullOrEmpty(pass))
                                host.Password(pass);
                        }
                    });

                    cfg.ConfigureJsonSerializerOptions(options =>
                    {
                        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                        options.WriteIndented = false;
                        return options;
                    });

                    cfg.ConfigureEndpoints(ctx);
                });
            });
            return services;
        }
    }
}
