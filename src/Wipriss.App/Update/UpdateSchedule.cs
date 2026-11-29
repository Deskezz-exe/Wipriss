namespace Wipriss.App.Update;

/// <summary>When to look for a new version: soon after a start, then once a day. One one-shot timer, no polling.</summary>
internal static class UpdateSchedule
{
    /// <summary>After Windows starts: not in the first busy minutes.</summary>
    public static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan Day = TimeSpan.FromHours(24);
    /// <summary>Several restarts in a row ask only once.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromHours(4);
    /// <summary>No connection: try again later.</summary>
    public static readonly TimeSpan Retry = TimeSpan.FromHours(2);
    /// <summary>"Позже" leaves the user alone for this long.</summary>
    public static readonly TimeSpan Later = TimeSpan.FromDays(3);

    public static TimeSpan AtStart(DateTimeOffset? last, DateTimeOffset now)
    {
        if (last is not { } checkedAt || checkedAt > now) return StartDelay;
        var wait = MinGap - (now - checkedAt);
        return wait > StartDelay ? wait : StartDelay;
    }

    public static TimeSpan AfterCheck(bool answered) => answered ? Day : Retry;
}
