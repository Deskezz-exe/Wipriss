using System.Text.Json.Serialization;

namespace Wipriss.Updater;

// What Wipriss.Updater.exe answers, one JSON object per line on stdout. This file is compiled into Wipriss too.
//   check              → Latest | Available | Error
//   install <version>  → Progress…, Ready (then it waits for the line "go" on stdin), Started | Error
// Closing stdin before "go" throws the download away.

internal enum UpdateReplyKind { None, Latest, Available, Progress, Ready, Started, Error }

internal enum UpdateError
{
    None,
    BadRequest,
    /// <summary>No connection, or GitHub did not answer.</summary>
    Network,
    /// <summary>GitHub asks to try later (too many questions from this address).</summary>
    Limited,
    /// <summary>The answer or the release is not what Wipriss expects.</summary>
    BadAnswer,
    /// <summary>Size or SHA-256 did not match: the file was deleted and never started.</summary>
    Damaged,
    Disk,
    /// <summary>Windows refused to start the installer.</summary>
    NotStarted,
}

internal sealed class UpdateReply
{
    public UpdateReplyKind Kind { get; set; }
    public string? Version { get; set; }
    public long Size { get; set; }
    /// <summary>What is new, as plain lines.</summary>
    public string[]? Notes { get; set; }
    public int Percent { get; set; }
    public UpdateError Error { get; set; }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(UpdateReply))]
internal sealed partial class UpdateJson : JsonSerializerContext;
