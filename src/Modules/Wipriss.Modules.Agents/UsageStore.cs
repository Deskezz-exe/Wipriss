using System.IO;
using System.Text.Json.Serialization;
using Wipriss.Core;
using Wipriss.Core.Storage;

namespace Wipriss.Modules.Agents;

/// <summary>The last usage limits Claude Code reported, and when: shown while Claude Code is closed.</summary>
public sealed class SavedLimits
{
    public double? FiveHour { get; set; }
    public long FiveHourResets { get; set; }
    public double? Week { get; set; }
    public long WeekResets { get; set; }
    public DateTime At { get; set; }
}

[JsonSerializable(typeof(SavedLimits))]
internal sealed partial class LimitsJson : JsonSerializerContext;

/// <summary>Keeps the last limits in the Wipriss folder (encrypted like the rest), written only when they change.</summary>
public static class UsageStore
{
    private static readonly string FilePath = Path.Combine(AppPaths.DataDir, "limits.dat");

    public static SavedLimits? Load()
    {
        try { return SecureStore.ReadJson(FilePath, LimitsJson.Default.SavedLimits); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { ErrorLog.Write(ex); return null; }
    }

    public static void Save(SavedLimits limits)
    {
        try { SecureStore.WriteJson(FilePath, limits, LimitsJson.Default.SavedLimits); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { ErrorLog.Write(ex); }
    }

    /// <summary>
    /// What a window says now. Once its reset time has passed, the saved share no longer holds: the window started
    /// again, so it reads as unknown until Claude Code reports it.
    /// </summary>
    public static (double? Used, DateTime? Resets) Window(double? used, long resets, DateTime nowUtc)
    {
        if (used is null) return (null, null);
        if (resets <= 0) return (used, null);
        var at = DateTimeOffset.FromUnixTimeSeconds(resets).UtcDateTime;
        return at <= nowUtc ? (null, at) : (used, at);
    }
}
