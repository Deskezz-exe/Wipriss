using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Wipriss.Updater;

internal static class Program
{
    private const string FolderPrefix = "Wipriss-update-";
    private static readonly Lock OutputLock = new();
    private static StreamWriter _output = StreamWriter.Null;

    private static async Task<int> Main(string[] args)
    {
        _output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        try
        {
            switch (args)
            {
                case ["check"]:
                    await CheckAsync().ConfigureAwait(false);
                    return 0;
                case ["install", var text] when Release.ParseVersion(text) is { } version:
                    await InstallAsync(version).ConfigureAwait(false);
                    return 0;
                default:
                    Fail(UpdateError.BadRequest);
                    return 1;
            }
        }
        catch (UpdateException ex) { Fail(ex.Error); }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Fail(UpdateError.Disk); }
        return 1;
    }

    private static Version Current
    {
        get
        {
            var version = typeof(Program).Assembly.GetName().Version!;
            return new Version(version.Major, version.Minor, version.Build);
        }
    }

    private static async Task CheckAsync()
    {
        DeleteOldDownloads();
        var release = await GitHub.Create().LatestAsync(CancellationToken.None).ConfigureAwait(false);
        if (release is null || release.Version <= Current) Reply(new UpdateReply { Kind = UpdateReplyKind.Latest });
        else Reply(new UpdateReply { Kind = UpdateReplyKind.Available, Version = release.Version.ToString(3), Size = release.Size, Notes = release.Notes });
    }

    private static async Task InstallAsync(Version wanted)
    {
        // Wipriss closing stdin (cancel, exit, crash) stops everything.
        using var stop = new CancellationTokenSource();
        var go = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listener = new Thread(() =>
        {
            using var input = new StreamReader(Console.OpenStandardInput());
            while (input.ReadLine() is { } line)
            {
                if (line.Trim() != "go") continue;
                go.TrySetResult();
                return;
            }
            go.TrySetCanceled();
            try { stop.Cancel(); }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true };
        listener.Start();

        var github = GitHub.Create();
        // Asked again rather than taken from the caller: only what GitHub lists now, and never an older version.
        var release = await github.LatestAsync(stop.Token).ConfigureAwait(false);
        if (release is null || release.Version != wanted || release.Version <= Current) throw new UpdateException(UpdateError.BadAnswer);

        string folder = Directory.CreateTempSubdirectory(FolderPrefix).FullName;
        bool started = false;
        try
        {
            string path = Path.Combine(folder, release.FileName);
            using var file = await github.DownloadAsync(release, path,
                percent => Reply(new UpdateReply { Kind = UpdateReplyKind.Progress, Percent = percent }), stop.Token).ConfigureAwait(false);
            Reply(new UpdateReply { Kind = UpdateReplyKind.Ready, Version = release.Version.ToString(3) });
            await go.Task.ConfigureAwait(false);

            var start = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                WorkingDirectory = Environment.SystemDirectory,
                ArgumentList = { "/SILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", "/UPDATE=1" },
            };
            try { started = Process.Start(start) is not null; }
            catch (Win32Exception) { }
            if (!started) throw new UpdateException(UpdateError.NotStarted);
            Reply(new UpdateReply { Kind = UpdateReplyKind.Started });
        }
        finally
        {
            // A started installer runs from here; the folder goes away at a later check.
            if (!started) TryDeleteFolder(folder);
        }
    }

    private static void DeleteOldDownloads()
    {
        try
        {
            foreach (var folder in new DirectoryInfo(Path.GetTempPath()).EnumerateDirectories(FolderPrefix + "*"))
                if (folder.LinkTarget is null && folder.CreationTimeUtc < DateTime.UtcNow.AddHours(-1)) TryDeleteFolder(folder.FullName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>The folder holds one installer and nothing else; anything unexpected in it stays.</summary>
    private static void TryDeleteFolder(string folder)
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "Wipriss-Setup-*.exe")) File.Delete(file);
            Directory.Delete(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private static void Fail(UpdateError error) => Reply(new UpdateReply { Kind = UpdateReplyKind.Error, Error = error });

    private static void Reply(UpdateReply reply)
    {
        lock (OutputLock)
        {
            try { _output.WriteLine(JsonSerializer.Serialize(reply, UpdateJson.Default.UpdateReply)); }
            catch (IOException) { } // Wipriss is gone; stdin closes too and stops the work
        }
    }
}
