// SPDX-License-Identifier: MPL-2.0

using System.Text;
using Discord.WebSocket;
using NaturalSort.Extension;
using Nino.Core.Events;
using Nino.Core.Features.Queries.Tasks.GetCongaNotificationReminderData;
using Nino.Domain.Enums;
using Nino.Localization;

namespace Nino.Discord.Handlers;

public sealed class CongaNotificationReminderEventHandler(
    DiscordSocketClient client,
    GetCongaNotificationReminderDataHandler getCongaNotifHandler,
    ILogger<CongaNotificationReminderEventHandler> logger
) : IEventHandler<CongaNotificationReminderEvent>
{
    /// <inheritdoc />
    public async Task HandleAsync(CongaNotificationReminderEvent @event)
    {
        var (_, assigneeId, episodeTaskIds) = @event;

        var queryResult = await getCongaNotifHandler.HandleAsync(
            new GetCongaNotificationReminderDataQuery(assigneeId, episodeTaskIds)
        );
        if (!queryResult.IsSuccess)
            return;

        var data = queryResult.Value;

        if (data.NotificationChannel.DiscordId is null)
            return;

        if (
            await client.GetChannelAsync(data.NotificationChannel.DiscordId.Value)
            is not SocketTextChannel channel
        )
        {
            logger.LogWarning(
                "Discord channel {Channel} was not found",
                data.NotificationChannel.DiscordId.Value
            );
            return;
        }

        var locale = data.Locale.ToDiscordLocale();
        var userMention = $"<@{data.Assignee.DiscordId}>";

        List<Task> msgTasks = [];
        var orderedEpisodes = data.EpisodeTasks.OrderBy(
            kvp => kvp.Key.Value,
            StringComparer.OrdinalIgnoreCase.WithNaturalSort()
        );
        foreach (var chunk in orderedEpisodes.Chunk(13))
        {
            var content = new StringBuilder();
            foreach (var (number, taskNames) in chunk)
            {
                content.Append(
                    data.PrefixType switch
                    {
                        CongaPrefixType.Nickname => $"[{data.ProjectNickname}] ",
                        CongaPrefixType.Title => $"[{data.ProjectData.ProjectTitle}] ",
                        _ => string.Empty,
                    }
                );

                var locKey = (data.IsSingleEpisodeMovie, taskNames.Length > 1) switch
                {
                    (false, false) => "conga.notification.reminder",
                    (false, true) => "conga.notification.reminder.multiple",
                    (true, false) => "conga.notification.sem.reminder",
                    (true, true) => "conga.notification.sem.reminder.multiple",
                };

                switch (data.IsSingleEpisodeMovie, taskNames.Length > 1)
                {
                    case (false, false):
                        content.AppendLine(T(locKey, locale, userMention, number, taskNames[0]));
                        break;
                    case (false, true):
                        content.AppendLine(T(locKey, locale, userMention, number));
                        content.Append("> ");
                        content.AppendLine(string.Join(", ", taskNames.Select(n => $"**{n}**")));
                        break;
                    case (true, false):
                        content.AppendLine(T(locKey, locale, userMention, taskNames[0]));
                        break;
                    case (true, true):
                        content.AppendLine(T(locKey, locale, userMention));
                        content.Append("> ");
                        content.AppendLine(string.Join(", ", taskNames.Select(n => $"**{n}**")));
                        break;
                }
            }

            try
            {
                msgTasks.Add(channel.SendMessageAsync(content.ToString()));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send conga notification to {ChannelId}", channel.Id);
            }
        }

        await Task.WhenAll(msgTasks);

        logger.LogInformation(
            "Published conga notification for {ProjectTitle} ({EpisodeCount} episodes, {TaskCount} tasks to {Channel} for {UserId}",
            data.ProjectData.ProjectTitle,
            episodeTaskIds.Count,
            episodeTaskIds.SelectMany(kvp => kvp.Value).Count(),
            channel.Id,
            assigneeId
        );
    }
}
