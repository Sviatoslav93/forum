using Forum.BuildingBlocks.Application;
using Forum.BuildingBlocks.Messaging.Consumers;
using Forum.BuildingBlocks.Messaging.Inbox;
using Forum.BuildingBlocks.Messaging.Outbox;
using Forum.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Forum.BuildingBlocks.Messaging;

/// <summary>Lists the integration events a service consumes, and registers their consumers.</summary>
public sealed class MessagingBuilder
{
    private readonly IServiceCollection _services;
    private readonly ConsumerRegistry _registry;

    internal MessagingBuilder(IServiceCollection services, ConsumerRegistry registry)
    {
        _services = services;
        _registry = registry;
    }

    public MessagingBuilder Consume<TEvent, TConsumer>()
        where TEvent : IIntegrationEvent
        where TConsumer : class, IIntegrationEventConsumer<TEvent>
    {
        _registry.Add<TEvent, TConsumer>();
        _services.AddScoped<IIntegrationEventConsumer<TEvent>, TConsumer>();
        return this;
    }
}

public static class MessagingSetup
{
    /// <summary>The Aspire resource name of the broker, and so the name of its connection string.</summary>
    public const string ConnectionStringName = "messaging";

    /// <summary>
    /// Connects the service to the broker: the outbox interceptor and relay for what it publishes, and the
    /// consumer host and dispatcher for what it consumes. <paramref name="service"/> names its queue. The
    /// service's DbContext must add <see cref="OutboxInterceptor"/> and call <see cref="ApplyMessaging"/>.
    /// </summary>
    public static MessagingBuilder AddMessaging<TDbContext>(this IHostApplicationBuilder builder, string service)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(service);

        builder.AddRabbitMQClient(ConnectionStringName);

        var registry = new ConsumerRegistry(service);
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(registry);
        builder.Services.TryAddSingleton<OutboxInterceptor>();
        builder.Services.AddScoped<IntegrationEventDispatcher<TDbContext>>();
        builder.Services.AddHostedService<OutboxRelay<TDbContext>>();
        builder.Services.AddHostedService<RabbitMqConsumerHost<TDbContext>>();
        return new MessagingBuilder(builder.Services, registry);
    }

    /// <summary>
    /// Registers the service's DbContext on PostgreSQL (connection string <paramref name="connectionStringName"/>)
    /// with <see cref="OutboxInterceptor"/>, and <typeparamref name="TMapper"/>, which picks the domain events
    /// that leave the service. Retries on transient failures are on, so an explicit transaction must run inside
    /// <c>Database.CreateExecutionStrategy()</c>.
    /// </summary>
    public static IHostApplicationBuilder AddOutboxDbContext<TDbContext, TMapper>(
        this IHostApplicationBuilder builder,
        string connectionStringName
    )
        where TDbContext : DbContext
        where TMapper : class, IIntegrationEventMapper
    {
        ArgumentNullException.ThrowIfNull(builder);

        var connectionString = builder.Configuration.GetConnectionString(connectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{connectionStringName}' not found.");

        builder.Services.AddDbContext<TDbContext>(
            (services, options) =>
                options
                    .UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure().ExcludeRelayPollsFromTraces())
                    .AddInterceptors(services.GetRequiredService<OutboxInterceptor>())
        );
        builder.Services.TryAddSingleton<OutboxInterceptor>();
        builder.Services.AddSingleton<IIntegrationEventMapper, TMapper>();
        return builder;
    }

    /// <summary>
    /// Takes the relay and the consumer host out, for tests that run without a broker. Events are then
    /// delivered through <see cref="IntegrationEventDispatcher{TDbContext}"/> directly.
    /// </summary>
    public static IServiceCollection RemoveMessagingHostedServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.RemoveAll<IHostedService>(descriptor =>
            descriptor.ImplementationType is { IsGenericType: true } type
            && (
                type.GetGenericTypeDefinition() == typeof(OutboxRelay<>)
                || type.GetGenericTypeDefinition() == typeof(RabbitMqConsumerHost<>)
            )
        );
        return services;
    }

    /// <summary>Maps the outbox and inbox tables into the service's model.</summary>
    public static ModelBuilder ApplyMessaging(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        return modelBuilder
            .ApplyConfiguration(new OutboxMessageConfiguration())
            .ApplyConfiguration(new InboxMessageConfiguration());
    }

    private static void RemoveAll<TService>(this IServiceCollection services, Func<ServiceDescriptor, bool> predicate)
    {
        foreach (var descriptor in services.Where(d => d.ServiceType == typeof(TService) && predicate(d)).ToList())
        {
            services.Remove(descriptor);
        }
    }
}
