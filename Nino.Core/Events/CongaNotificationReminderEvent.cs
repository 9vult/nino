// SPDX-License-Identifier: MPL-2.0

using Nino.Domain.ValueObjects;

namespace Nino.Core.Events;

public sealed record CongaNotificationReminderEvent(
    ProjectId ProjectId,
    UserId AssigneeId,
    IReadOnlyDictionary<EpisodeId, TaskId[]> EpisodeTaskIds
) : IEvent;
