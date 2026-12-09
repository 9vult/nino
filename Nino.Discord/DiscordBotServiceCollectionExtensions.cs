// SPDX-License-Identifier: MPL-2.0

using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nino.Core.Events;
using Nino.Discord.Handlers;
using Nino.Discord.Interactions;
using Nino.Discord.Services;
using Nino.Domain.ValueObjects;

namespace Nino.Discord;

public static class DiscordBotServiceCollectionExtensions
{
    public static IServiceCollection AddDiscordBot(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services
            .AddOptionsWithValidateOnStart<DiscordOptions>()
            .BindConfiguration(DiscordOptions.Section)
            .ValidateDataAnnotations();

        services.AddSingleton(
            new DiscordSocketConfig
            {
                GatewayIntents =
                    GatewayIntents.AllUnprivileged
                    ^ GatewayIntents.GuildScheduledEvents
                    ^ GatewayIntents.GuildInvites,
            }
        );

        services.AddSingleton<DiscordSocketClient>();
        services.AddSingleton(p =>
        {
            var interactionService = new InteractionService(
                p.GetRequiredService<DiscordSocketClient>(),
                new InteractionServiceConfig
                {
                    LocalizationManager = new JsonLocalizationManager(
                        Path.Combine(AppContext.BaseDirectory, "I18N", "commands"),
                        "nino"
                    ),
                }
            );

            interactionService.AddTypeConverter<Alias>(new VogenTypeConverter<Alias>());
            interactionService.AddTypeConverter<Abbreviation>(
                new VogenTypeConverter<Abbreviation>()
            );
            interactionService.AddTypeConverter<Number>(new VogenTypeConverter<Number>());

            return interactionService;
        });

        // Services
        services.AddScoped<IInteractionIdentityService, InteractionIdentityService>();
        services.AddScoped<IBotPermissionsService, BotPermissionsService>();

        // Handlers
        services.AddSingleton<InteractionHandler>();
        services.AddScoped<IEventHandler<EpisodeAiredEvent>, EpisodeAiredEventHandler>();
        services.AddScoped<
            IEventHandler<EpisodeAiredEstimateEvent>,
            EpisodeAiredEstimateEventHandler
        >();
        services.AddScoped<IEventHandler<CongaNotificationEvent>, CongaNotificationEventHandler>();
        services.AddScoped<
            IEventHandler<CongaNotificationReminderEvent>,
            CongaNotificationReminderEventHandler
        >();
        services.AddScoped<
            IEventHandler<PartialGroupCreatedFromDiscordEvent>,
            PartialGroupCreatedEventHandler
        >();
        services.AddScoped<
            IEventHandler<PartialUserCreatedFromDiscordEvent>,
            PartialUserCreatedEventHandler
        >();

        // Broadcast event handlers
        services.AddScoped<IEventHandler<EpisodeReleasedEvent>, EpisodeReleasedEventHandler>();
        services.AddScoped<IEventHandler<VolumeReleasedEvent>, VolumeReleasedEventHandler>();
        services.AddScoped<IEventHandler<BatchReleasedEvent>, BatchReleasedEventHandler>();
        services.AddScoped<IEventHandler<CustomReleasedEvent>, CustomReleasedEventHandler>();
        services.AddScoped<
            IEventHandler<EpisodeReleasedObserverEvent>,
            EpisodeReleasedObserverEventHandler
        >();
        services.AddScoped<
            IEventHandler<VolumeReleasedObserverEvent>,
            VolumeReleasedObserverEventHandler
        >();
        services.AddScoped<
            IEventHandler<BatchReleasedObserverEvent>,
            BatchReleasedObserverEventHandler
        >();
        services.AddScoped<
            IEventHandler<CustomReleasedObserverEvent>,
            CustomReleasedObserverEventHandler
        >();
        services.AddScoped<IEventHandler<TaskProgressEvent>, TaskProgressEventHandler>();
        services.AddScoped<
            IEventHandler<TaskProgressObserverEvent>,
            TaskProgressObserverEventHandler
        >();
        services.AddScoped<IEventHandler<BulkTaskProgressEvent>, BulkTaskProgressEventHandler>();
        services.AddScoped<
            IEventHandler<BulkTaskProgressObserverEvent>,
            BulkTaskProgressObserverEventHandler
        >();

        services.AddHostedService<DiscordBotHostedService>();
        return services;
    }
}
