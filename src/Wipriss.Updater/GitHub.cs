using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Wipriss.Updater;

internal sealed class UpdateException(UpdateError error) : Exception(error.ToString())
{
    public UpdateError Error { get; } = error;
}

/// <summary>The only two things Wipriss asks GitHub: what the latest release is, and its installer.</summary>
internal sealed class GitHub(HttpClient http, string apiBase, Func<Release, string> address)
{
    private const int MaxAnswer = 1 << 20;
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

    public static GitHub Create()
    {
        var http = new HttpClient(new SocketsHttpHandler { ConnectTimeout = Wait, MaxAutomaticRedirections = 5 }) { Timeout = Timeout.InfiniteTimeSpan };
        // GitHub wants a name; no version, no system, nothing about the user.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Wipriss");
#if DEBUG
        // Checks of the whole update on this computer only. Not compiled into a release.
        if (Environment.GetEnvironmentVariable("WIPRISS_UPDATE_TEST") is { } test && test.StartsWith("http://127.0.0.1:", StringComparison.Ordinal))
            return new GitHub(http, test, r => $"{test}/{r.FileName}");
#endif
        return new GitHub(http, "https://api.github.com", r => r.Url);
    }

    /// <summary>The latest full release, or null when there is none yet.</summary>
    public async Task<Release?> LatestAsync(CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(Wait);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{apiBase}/repos/{Release.Repository}/releases/latest");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) throw new UpdateException(UpdateError.Limited);
            if (!response.IsSuccessStatusCode) throw new UpdateException(UpdateError.Network);

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            var buffer = new byte[MaxAnswer + 1];
            int total = 0, read;
            while (total < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(total), timeout.Token).ConfigureAwait(false)) > 0)
                total += read;
            if (total > MaxAnswer) throw new UpdateException(UpdateError.BadAnswer);
            return Release.Parse(Encoding.UTF8.GetString(buffer, 0, total)) ?? throw new UpdateException(UpdateError.BadAnswer);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException || (ex is OperationCanceledException && !cancel.IsCancellationRequested))
        {
            throw new UpdateException(UpdateError.Network);
        }
    }

    /// <summary>
    /// Downloads the installer and returns it open for reading, so nobody can swap the file between the check and
    /// the start. The hash is taken from that same open file.
    /// </summary>
    public async Task<FileStream> DownloadAsync(Release release, string path, Action<int> progress, CancellationToken cancel)
    {
        FileStream? check = null;
        try
        {
            await FetchAsync(release, path, progress, cancel).ConfigureAwait(false);
            check = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            string hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(check, cancel).ConfigureAwait(false));
            if (check.Length != release.Size || hash != release.Sha256) throw new UpdateException(UpdateError.Damaged);
            return check;
        }
        catch (Exception ex)
        {
            check?.Dispose();
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw ex switch
            {
                // A connection dropped halfway is an IOException too.
                HttpRequestException or HttpIOException => new UpdateException(UpdateError.Network),
                IOException or UnauthorizedAccessException when !cancel.IsCancellationRequested => new UpdateException(UpdateError.Disk),
                UpdateException known => known,
                _ when cancel.IsCancellationRequested => new OperationCanceledException(cancel),
                _ => new UpdateException(UpdateError.BadAnswer),
            };
        }
    }

    private async Task FetchAsync(Release release, string path, Action<int> progress, CancellationToken cancel)
    {
        using var response = await http.GetAsync(address(release), HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode || !IsTrusted(response.RequestMessage?.RequestUri)) throw new UpdateException(UpdateError.Network);
        if (response.Content.Headers.ContentLength is long length && length != release.Size) throw new UpdateException(UpdateError.Damaged);

        await using var input = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, FileOptions.Asynchronous);
        var buffer = new byte[1 << 16];
        long written = 0;
        int lastPercent = -1;
        while (true)
        {
            // A connection that stays silent for a minute is dead.
            using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            silence.CancelAfter(TimeSpan.FromMinutes(1));
            int read;
            try { read = await input.ReadAsync(buffer, silence.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw new UpdateException(UpdateError.Network); }
            if (read == 0) break;
            written += read;
            // Never write more than the file may be: a wrong or hostile answer stops here.
            if (written > release.Size) throw new UpdateException(UpdateError.Damaged);
            await output.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
            int percent = (int)(written * 100 / release.Size);
            if (percent != lastPercent) progress(lastPercent = percent);
        }
        if (written != release.Size) throw new UpdateException(UpdateError.Network);
    }

    /// <summary>Where GitHub may send the download to: itself or its file servers, always HTTPS.</summary>
    internal static bool IsTrusted(Uri? uri)
    {
        if (uri is null) return false;
#if DEBUG
        if (uri is { Scheme: "http", Host: "127.0.0.1" }) return true;
#endif
        return uri.Scheme == Uri.UriSchemeHttps
            && (uri.Host == "github.com" || uri.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal));
    }
}
