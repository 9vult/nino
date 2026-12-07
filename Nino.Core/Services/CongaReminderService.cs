// SPDX-License-Identifier: MPL-2.0

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nino.Core.Events;
using Nino.Domain.Entities;
using Task = System.Threading.Tasks.Task;

namespace Nino.Core.Services;

public sealed class CongaReminderService(
    IServiceScopeFactory scopeFactory,
    ILogger<CongaReminderService> logger
) : BackgroundService
{
    private static readonly TimeSpan ThirtyMinutes = TimeSpan.FromMinutes(30);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Conga Reminder Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(ThirtyMinutes, stoppingToken);
            await CheckForTardyTasksAsync();
        }
    }

    private async Task CheckForTardyTasksAsync()
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<NinoDbContext>();
            var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();

            var projects = await db
                .Projects.Include(p => p.Episodes)
                .Where(p => !p.IsArchived && p.CongaRemindersEnabled)
                .ToListAsync();

            List<Task> awaitable = [];
            foreach (var project in projects)
            {
                if (project.CongaParticipants.Nodes.Count == 0)
                    continue;

                project.LastRemindedAt ??=
                    project.Episodes.SelectMany(e => e.Tasks).Max(t => t.LastRemindedAt)
                    ?? DateTimeOffset.UtcNow;

                var goalTime =
                    DateTimeOffset.UtcNow - TimeSpan.FromDays(1) - TimeSpan.FromMinutes(2);
                if (project.LastRemindedAt > goalTime)
                    continue;

                project.LastRemindedAt = DateTimeOffset.UtcNow;

                var tasks = project
                    .Episodes.Where(e => !e.IsDone)
                    .SelectMany(e => GetTardyTasks(project, e))
                    .ToList();

                foreach (var task in tasks)
                    task.LastRemindedAt = DateTimeOffset.UtcNow;

                foreach (var assigneeGroup in tasks.GroupBy(t => t.AssigneeId))
                {
                    var episodeTasks = assigneeGroup
                        .GroupBy(t => t.EpisodeId)
                        .ToDictionary(g => g.Key, g => g.Select(t => t.Id).ToArray());

                    awaitable.Add(
                        eventBus.PublishAsync(
                            new CongaNotificationReminderEvent(
                                ProjectId: project.Id,
                                AssigneeId: assigneeGroup.Key,
                                EpisodeTaskIds: episodeTasks
                            )
                        )
                    );
                }
            }

            awaitable.Add(db.SaveChangesAsync());
            await Task.WhenAll(awaitable);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Conga notification service error: {Message}", ex.Message);
        }
    }

    private static List<Domain.Entities.Task> GetTardyTasks(Project project, Episode episode)
    {
        var taskLookup = episode.Tasks.ToDictionary(t => t.Abbreviation, t => t);
        var graph = project.CongaParticipants;
        var nextTasks = new List<Domain.Entities.Task>();

        foreach (var nextTask in taskLookup.Keys)
        {
            if (!graph.TryGetNode(nextTask, out var taskNode))
                continue;

            var prerequisites = taskNode.Prerequisites;
            if (prerequisites.Count == 0)
                continue;

            // Check if all prereqs are complete and that the task exists
            if (
                !prerequisites.All(p =>
                    !taskLookup.TryGetValue(p.Name, out var pTask) || pTask.IsDone
                )
            )
                continue;

            if (!taskLookup.TryGetValue(nextTask, out var task) || task.IsDone)
                continue;

            // Check if the task is tardy (can't be tardy if you've never been reminded!)
            if (
                !taskLookup.TryGetValue(nextTask, out var candidate)
                || candidate.LastRemindedAt is null
            )
                continue;

            var goalTime =
                DateTimeOffset.UtcNow - project.CongaReminderPeriod + TimeSpan.FromMinutes(2);
            if (candidate.LastRemindedAt < goalTime)
                nextTasks.Add(candidate);
        }
        return nextTasks;
    }
}
