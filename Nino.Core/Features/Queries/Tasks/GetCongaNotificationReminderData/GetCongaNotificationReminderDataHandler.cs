// SPDX-License-Identifier: MPL-2.0

using Microsoft.EntityFrameworkCore;
using Nino.Core.Features.Queries.Projects.GetGenericData;
using Nino.Domain.Dtos;
using Nino.Domain.Enums;
using Nino.Domain.ValueObjects;
using static Nino.Core.Features.Result<Nino.Core.Features.Queries.Tasks.GetCongaNotificationReminderData.GetCongaNotificationReminderDataResponse>;

namespace Nino.Core.Features.Queries.Tasks.GetCongaNotificationReminderData;

public sealed class GetCongaNotificationReminderDataHandler(ReadOnlyNinoDbContext db)
    : IQueryHandler<
        GetCongaNotificationReminderDataQuery,
        Result<GetCongaNotificationReminderDataResponse>
    >
{
    /// <inheritdoc />
    public async Task<Result<GetCongaNotificationReminderDataResponse>> HandleAsync(
        GetCongaNotificationReminderDataQuery query
    )
    {
        var episodeIds = query.EpisodeTaskIds.Keys.ToList();
        var taskIds = query.EpisodeTaskIds.Values.SelectMany(ids => ids).Distinct().ToList();

        var tasks = await db
            .Tasks.AsNoTrackingWithIdentityResolution()
            .Include(t => t.Episode)
            .Include(t => t.Project)
                .ThenInclude(project => project.Episodes)
            .Include(t => t.Project)
                .ThenInclude(p => p.Group)
            .Where(t => taskIds.Contains(t.Id))
            .ToListAsync();

        if (tasks.Count == 0)
            return Fail(ResultStatus.Error);

        var project = tasks[0].Project;
        var assignee = tasks[0].Assignee;

        var episodeTasks = tasks
            .GroupBy(t => t.Episode.Number)
            .ToDictionary(g => g.Key, g => g.OrderBy(t => t.Weight).Select(t => t.Name).ToArray());

        var result = new GetCongaNotificationReminderDataResponse(
            new GetGenericProjectDataResponse(
                project.Id,
                MappedIdDto<UserId>.From(project.Owner),
                project.Title,
                project.Type,
                project.AniListId,
                project.PosterUrl,
                project.AniListUrl,
                project.IsPrivate,
                project.AniListOffset
            ),
            project.Nickname,
            MappedIdDto<UserId>.From(assignee),
            episodeTasks,
            MappedIdDto<ChannelId>.From(project.ProjectChannel),
            project.Group.Configuration.CongaPrefixType,
            project is { Type: ProjectType.Movie, Episodes.Count: 1 },
            project.Group.Configuration.Locale
        );

        return Success(result);
    }
}
