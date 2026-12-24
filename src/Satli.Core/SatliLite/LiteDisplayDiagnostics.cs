using System.Text.Json.Nodes;

namespace Satli.Core.SatliLite;

public sealed record LiteDisplayDiagnostics(Guid Session, bool FrontendAttached, LiteDisplayCounters? Counters);

public sealed record LiteDisplayCounters(bool ActivityHook, bool NotificationHook, int ActivityMaps,
    int ActivityReads, int ActivityChanged, int CacheReads, int CacheChanged, int Notifications,
    int NotificationsChanged, int Errors)
{
    internal static LiteDisplayCounters? Parse(JsonObject? data)
    {
        if (data is null) return null;
        int Count(string key) => data[key] is JsonValue value && value.TryGetValue<int>(out var count)
            && count >= 0 ? count : -1;

        if (data["activity_hook"] is not JsonValue activity || !activity.TryGetValue<bool>(out var activityHook)
            || data["notification_hook"] is not JsonValue notification || !notification.TryGetValue<bool>(out var notificationHook))
            return null;

        var result = new LiteDisplayCounters(activityHook, notificationHook, Count("activity_maps"),
            Count("activity_reads"), Count("activity_changed"), Count("cache_reads"), Count("cache_changed"),
            Count("notifications"), Count("notifications_changed"), Count("errors"));
        return result.ActivityMaps >= 0 && result.Errors >= 0
            && result.ActivityReads >= result.ActivityChanged && result.ActivityChanged >= 0
            && result.CacheReads >= result.CacheChanged && result.CacheChanged >= 0
            && result.Notifications >= result.NotificationsChanged && result.NotificationsChanged >= 0
            ? result : null;
    }
}
