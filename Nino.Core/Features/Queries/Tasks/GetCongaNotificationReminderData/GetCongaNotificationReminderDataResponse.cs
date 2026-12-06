// SPDX-License-Identifier: MPL-2.0

using Nino.Core.Features.Queries.Projects.GetGenericData;
using Nino.Domain.Dtos;
using Nino.Domain.Enums;
using Nino.Domain.ValueObjects;
using Nino.Localization;

namespace Nino.Core.Features.Queries.Tasks.GetCongaNotificationReminderData;

public sealed record GetCongaNotificationReminderDataResponse(
    GetGenericProjectDataResponse ProjectData,
    Alias ProjectNickname,
    MappedIdDto<UserId> Assignee,
    IReadOnlyDictionary<Number, string[]> EpisodeTasks,
    MappedIdDto<ChannelId> NotificationChannel,
    CongaPrefixType PrefixType,
    bool IsSingleEpisodeMovie,
    Locale Locale
);
