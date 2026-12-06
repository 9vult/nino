// SPDX-License-Identifier: MPL-2.0

using Nino.Domain.ValueObjects;

namespace Nino.Core.Features.Queries.Tasks.GetCongaNotificationReminderData;

public sealed record GetCongaNotificationReminderDataQuery(
    UserId AssigneeId,
    IReadOnlyDictionary<EpisodeId, TaskId[]> EpisodeTaskIds
) : IQuery;
