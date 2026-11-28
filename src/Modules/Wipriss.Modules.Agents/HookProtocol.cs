using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Wipriss.Modules.Agents;

/// <summary>What an agent's hook tells the island.</summary>
public enum HookKind { Waiting, Done, Other, Limits }

/// <summary>
/// The subscription's usage limits as Claude Code reports them to its status line: the share used (0–100) of the
/// 5-hour window and of the week, and when each resets (Unix seconds). A window Claude Code did not report is null.
/// </summary>
public sealed record UsageLimits(double? FiveHour, long FiveHourResets, double? Week, long WeekResets)
{
    public bool IsEmpty => FiveHour is null && Week is null;
}

/// <summary>One event from Claude Code or Codex, as the hook passes it on.</summary>
/// <param name="Agent">"claude" or "codex".</param>
/// <param name="Session">The agent's session id (may be empty).</param>
/// <param name="Transcript">Claude Code's transcript file, if it said.</param>
/// <param name="Project">Last folder name of the working directory, if any.</param>
/// <param name="Limits">Only with <see cref="HookKind.Limits"/>.</param>
public sealed record HookMessage(string Agent, HookKind Kind, string Session, string Transcript, string Project, UsageLimits? Limits = null);

/// <summary>
/// The tiny protocol between <c>Wipriss.AgentHook.exe</c> and the Agents module: one JSON line over a named pipe
/// that only this Windows user can open. Shared by both sides (linked into the hook's project).
/// Everything here is untrusted text: it is only shown, never run or used as a path to write.
/// </summary>
public static class HookProtocol
{
    public const int MaxMessageBytes = 8 * 1024;
    private const int MaxField = 400;

    public static string PipeName => $"Wipriss.Agents.{Process.GetCurrentProcess().SessionId}";

    /// <summary>
    /// Claude Code passes a JSON object on stdin. Notification with "permission_prompt" (or a question to answer)
    /// means it waits for you; "idle_prompt" only means it is done and idle.
    /// </summary>
    public static HookMessage? FromClaude(string json)
    {
        try
        {
            // Some shells put a byte-order mark in front of piped text.
            using var doc = JsonDocument.Parse(json.TrimStart('﻿', ' ', '\r', '\n', '\t'));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string evt = Str(root, "hook_event_name");
            string type = Str(root, "notification_type");
            string message = Str(root, "message");
            var kind = evt switch
            {
                "Notification" when type is "permission_prompt" or "elicitation_dialog" => HookKind.Waiting,
                "Notification" when type.Length == 0 && message.Contains("permission", StringComparison.OrdinalIgnoreCase) => HookKind.Waiting,
                "Notification" when type == "idle_prompt" => HookKind.Done,
                "Stop" => HookKind.Done,
                _ => HookKind.Other,
            };
            return new HookMessage("claude", kind, Str(root, "session_id"), Str(root, "transcript_path"), ProjectOf(Str(root, "cwd")));
        }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// Codex runs the <c>notify</c> program with a JSON object as its last argument. Today it sends
    /// "agent-turn-complete"; anything about an approval counts as waiting.
    /// </summary>
    public static HookMessage? FromCodex(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json.TrimStart('﻿', ' ', '\r', '\n', '\t'));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string type = Str(root, "type");
            var kind = type == "agent-turn-complete" ? HookKind.Done
                : type.Contains("approval", StringComparison.OrdinalIgnoreCase) ? HookKind.Waiting
                : HookKind.Other;
            string session = Str(root, "thread-id");
            if (session.Length == 0) session = Str(root, "session-id");
            return new HookMessage("codex", kind, session, "", ProjectOf(Str(root, "cwd")));
        }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// Claude Code runs its status line command with a JSON object on stdin; for subscribers it holds
    /// <c>rate_limits.five_hour</c> and <c>rate_limits.seven_day</c> (<c>used_percentage</c>, <c>resets_at</c>).
    /// Null when there are no limits in it (an API key, or before the first answer).
    /// </summary>
    public static UsageLimits? LimitsFromStatusLine(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json.TrimStart('﻿', ' ', '\r', '\n', '\t'));
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("rate_limits", out var limits) || limits.ValueKind != JsonValueKind.Object)
                return null;
            var (five, fiveReset) = Window(limits, "five_hour");
            var (week, weekReset) = Window(limits, "seven_day");
            var result = new UsageLimits(five, fiveReset, week, weekReset);
            return result.IsEmpty ? null : result;
        }
        catch (JsonException) { return null; }
    }

    private static (double? Used, long Resets) Window(JsonElement limits, string name)
    {
        if (!limits.TryGetProperty(name, out var w) || w.ValueKind != JsonValueKind.Object
            || !w.TryGetProperty("used_percentage", out var used) || used.ValueKind != JsonValueKind.Number)
            return (null, 0);
        double pct = Math.Clamp(used.GetDouble(), 0, 100);
        long resets = w.TryGetProperty("resets_at", out var r) && r.ValueKind == JsonValueKind.Number && r.TryGetInt64(out long at) ? at : 0;
        return (pct, resets);
    }

    /// <summary>The line Claude Code shows under its prompt: "5 ч: 34% · неделя: 12%".</summary>
    public static string StatusText(UsageLimits? limits)
    {
        if (limits is null) return "";
        var parts = new List<string>();
        if (limits.FiveHour is { } five) parts.Add($"5 ч: {Math.Round(five).ToString(CultureInfo.InvariantCulture)}%");
        if (limits.Week is { } week) parts.Add($"неделя: {Math.Round(week).ToString(CultureInfo.InvariantCulture)}%");
        return string.Join(" · ", parts);
    }

    public static string Write(HookMessage m)
    {
        var fields = new Dictionary<string, string>
        {
            ["agent"] = m.Agent,
            ["kind"] = m.Kind.ToString(),
            ["session"] = m.Session,
            ["transcript"] = m.Transcript,
            ["project"] = m.Project,
        };
        if (m.Limits is { } l)
        {
            if (l.FiveHour is { } five) fields["five"] = five.ToString("R", CultureInfo.InvariantCulture);
            fields["fiveResets"] = l.FiveHourResets.ToString(CultureInfo.InvariantCulture);
            if (l.Week is { } week) fields["week"] = week.ToString("R", CultureInfo.InvariantCulture);
            fields["weekResets"] = l.WeekResets.ToString(CultureInfo.InvariantCulture);
        }
        return JsonSerializer.Serialize(fields);
    }

    public static HookMessage? Read(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string agent = Str(root, "agent");
            if (agent is not ("claude" or "codex")) return null;
            if (!Enum.TryParse<HookKind>(Str(root, "kind"), out var kind)) return null;
            UsageLimits? limits = null;
            if (kind == HookKind.Limits)
            {
                limits = new UsageLimits(Number(root, "five"), (long)(Number(root, "fiveResets") ?? 0),
                    Number(root, "week"), (long)(Number(root, "weekResets") ?? 0));
                if (limits.IsEmpty) return null;
            }
            return new HookMessage(agent, kind, Str(root, "session"), Str(root, "transcript"), Str(root, "project"), limits);
        }
        catch (JsonException) { return null; }
    }

    private static double? Number(JsonElement e, string name) =>
        double.TryParse(Str(e, name), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v)
            ? Math.Clamp(v, 0, name.EndsWith("Resets", StringComparison.Ordinal) ? 1e11 : 100) : null;

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? Clip(v.GetString() ?? "") : "";

    private static string Clip(string s) => s.Length > MaxField ? s[..MaxField] : s;

    private static string ProjectOf(string cwd)
    {
        cwd = cwd.TrimEnd('\\', '/');
        int cut = Math.Max(cwd.LastIndexOf('\\'), cwd.LastIndexOf('/'));
        string name = cut >= 0 ? cwd[(cut + 1)..] : cwd;
        return name.Length > 60 ? name[..60] : name;
    }
}
