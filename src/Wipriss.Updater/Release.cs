using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Wipriss.Updater;

/// <summary>A published release with an installer Wipriss may offer.</summary>
internal sealed record Release(Version Version, string Tag, long Size, string Sha256, string[] Notes)
{
    public const string Repository = "Deskezz-exe/Wipriss";
    public const long MinSize = 1 << 20, MaxSize = 500L << 20;

    private static readonly Regex VersionPattern = new(@"\Av?([0-9]{1,5})\.([0-9]{1,5})\.([0-9]{1,5})\z", RegexOptions.CultureInvariant);
    private static readonly Regex DigestPattern = new(@"\Asha256:([0-9a-f]{64})\z", RegexOptions.CultureInvariant);

    public string FileName => InstallerName(Version);

    /// <summary>Built here from fixed parts; the address inside GitHub's answer is never followed.</summary>
    public string Url => $"https://github.com/{Repository}/releases/download/{Tag}/{FileName}";

    public static string InstallerName(Version version) => $"Wipriss-Setup-{version.ToString(3)}.exe";

    /// <summary>"v1.2.3" or "1.2.3"; null for anything else (a pre-release tag, a typo).</summary>
    public static Version? ParseVersion(string? text)
    {
        if (text is null || VersionPattern.Match(text) is not { Success: true } match) return null;
        int Part(int i) => int.Parse(match.Groups[i].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture);
        return new Version(Part(1), Part(2), Part(3));
    }

    /// <summary>Reads GitHub's "latest release" answer. Null when it is not a full release with our installer and its SHA-256.</summary>
    public static Release? Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || IsTrue(root, "draft") || IsTrue(root, "prerelease")) return null;

            string? tag = Text(root, "tag_name");
            if (ParseVersion(tag) is not { } version) return null;
            string name = InstallerName(version);
            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) return null;

            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object || Text(asset, "name") != name || Text(asset, "state") != "uploaded") continue;
                if (!asset.TryGetProperty("size", out var sizeValue) || !sizeValue.TryGetInt64(out long size)
                    || size is < MinSize or > MaxSize) return null;
                // Without GitHub's own hash of the uploaded file there is nothing to check the download against.
                if (DigestPattern.Match(Text(asset, "digest") ?? "") is not { Success: true } digest) return null;
                return new Release(version, tag!, size, digest.Groups[1].Value, ReleaseNotes.Plain(Text(root, "body")));
            }
            return null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { return null; }
    }

    private static bool IsTrue(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>Turns the release text (Markdown) into a few plain lines. Nothing in it ever becomes a link or a command.</summary>
internal static class ReleaseNotes
{
    public const int MaxLines = 8, MaxLength = 160;

    private static readonly Regex Link = new(@"!?\[([^\]]*)\]\([^)]*\)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static string[] Plain(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return [];
        var lines = new List<string>();
        foreach (var raw in markdown.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("---", StringComparison.Ordinal)) break; // below the rule: how to check the file
            if (line.Length == 0 || line[0] == '#') continue;
            line = Link.Replace(line, "$1").TrimStart('-', '*', '•', '>', ' ').Replace("**", "").Replace("`", "");
            line = string.Concat(line.Where(c => !char.IsControl(c))).Trim();
            if (line.Length == 0) continue;
            if (line.Length > MaxLength) line = line[..(MaxLength - 1)].TrimEnd() + "…";
            lines.Add(line);
            if (lines.Count == MaxLines) break;
        }
        return [.. lines];
    }
}
