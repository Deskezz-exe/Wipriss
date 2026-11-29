using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Wipriss.App.Update;
using Wipriss.Updater;

namespace Wipriss.Tests;

public class UpdaterTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static string Answer(string tag = "v1.2.3", string? name = null, string? digest = "sha256:" + Hash, long size = 5_000_000,
        string state = "uploaded", bool draft = false, bool prerelease = false, string body = "- Новое")
    {
        name ??= $"Wipriss-Setup-{tag.TrimStart('v')}.exe";
        string digestText = digest is null ? "null" : $"\"{digest}\"";
        return $$"""
            {"tag_name":"{{tag}}","draft":{{(draft ? "true" : "false")}},"prerelease":{{(prerelease ? "true" : "false")}},"body":"{{body}}",
             "assets":[{"name":"SHA256SUMS.txt","state":"uploaded","size":90,"digest":null},
                       {"name":"{{name}}","state":"{{state}}","size":{{size}},"digest":{{digestText}},"browser_download_url":"https://evil.example/x.exe"}]}
            """;
    }

    [Fact]
    public void ReadsAFullRelease()
    {
        var release = Release.Parse(Answer());
        Assert.NotNull(release);
        Assert.Equal(new Version(1, 2, 3), release.Version);
        Assert.Equal(Hash, release.Sha256);
        Assert.Equal(5_000_000, release.Size);
        Assert.Equal(["Новое"], release.Notes);
        // Never the address from the answer.
        Assert.Equal("https://github.com/Deskezz-exe/Wipriss/releases/download/v1.2.3/Wipriss-Setup-1.2.3.exe", release.Url);
    }

    [Fact]
    public void RefusesAnythingElse()
    {
        Assert.Null(Release.Parse(Answer(draft: true)));
        Assert.Null(Release.Parse(Answer(prerelease: true)));
        Assert.Null(Release.Parse(Answer(tag: "v1.2.3-beta")));
        Assert.Null(Release.Parse(Answer(tag: "../../v1.2.3")));
        Assert.Null(Release.Parse(Answer(name: "Wipriss-Setup-9.9.9.exe")));
        Assert.Null(Release.Parse(Answer(state: "starter")));
        Assert.Null(Release.Parse(Answer(digest: null)));
        Assert.Null(Release.Parse(Answer(digest: "sha256:123")));
        Assert.Null(Release.Parse(Answer(digest: "md5:" + Hash)));
        Assert.Null(Release.Parse(Answer(size: 10)));
        Assert.Null(Release.Parse(Answer(size: 1L << 40)));
        Assert.Null(Release.Parse("[]"));
        Assert.Null(Release.Parse("not json"));
        Assert.Null(Release.Parse("{}"));
    }

    [Theory]
    [InlineData("v0.1.0", "0.1.0")]
    [InlineData("10.20.30", "10.20.30")]
    [InlineData("v1.2", null)]
    [InlineData("v1.2.3.4", null)]
    [InlineData("v1.2.3 ", null)]
    [InlineData("v1.2.3\n", null)]
    [InlineData("v1.2.999999", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParsesVersions(string? text, string? expected) =>
        Assert.Equal(expected, Release.ParseVersion(text)?.ToString(3));

    [Fact]
    public void NotesBecomePlainLines()
    {
        var notes = ReleaseNotes.Plain("## 0.2.0\r\n\r\n- **Жирное** и `код`\r\n* [Ссылка](https://example.com) внутри\r\n---\r\nSHA-256: abc");
        Assert.Equal(["Жирное и код", "Ссылка внутри"], notes);

        Assert.Empty(ReleaseNotes.Plain(null));
        Assert.Equal(ReleaseNotes.MaxLines, ReleaseNotes.Plain(string.Join('\n', Enumerable.Repeat("- строка", 50))).Length);
        Assert.Equal(ReleaseNotes.MaxLength, ReleaseNotes.Plain(new string('a', 5000))[0].Length);
    }

    [Theory]
    [InlineData("https://github.com/Deskezz-exe/Wipriss/x", true)]
    [InlineData("https://release-assets.githubusercontent.com/x", true)]
    [InlineData("http://github.com/x", false)]
    [InlineData("https://github.com.evil.example/x", false)]
    [InlineData("https://evilgithubusercontent.com/x", false)]
    public void TrustsOnlyGitHub(string address, bool trusted) => Assert.Equal(trusted, GitHub.IsTrusted(new Uri(address)));

    // ---- Download ----

    private sealed class Server(byte[] body, HttpStatusCode code = HttpStatusCode.OK, string? finalAddress = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            if (finalAddress is not null) request.RequestUri = new Uri(finalAddress); // as after a redirect
            return Task.FromResult(new HttpResponseMessage(code) { Content = new ByteArrayContent(body), RequestMessage = request });
        }
    }

    private static Release For(byte[] body, string? hash = null, long? size = null) =>
        new(new Version(1, 2, 3), "v1.2.3", size ?? body.Length, hash ?? Convert.ToHexStringLower(SHA256.HashData(body)), []);

    private static async Task<(UpdateError Error, bool FileLeft)> Download(Release release, HttpMessageHandler server)
    {
        string path = Path.Combine(Path.GetTempPath(), $"wipriss-test-{Guid.NewGuid():N}.exe");
        try
        {
            var github = new GitHub(new HttpClient(server), "https://api.github.com", r => r.Url);
            using var file = await github.DownloadAsync(release, path, _ => { }, CancellationToken.None);
            return (UpdateError.None, File.Exists(path));
        }
        catch (UpdateException ex) { return (ex.Error, File.Exists(path)); }
        finally { File.Delete(path); }
    }

    private static readonly byte[] Body = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("installer ", 20_000)));

    [Fact]
    public async Task GoodDownloadIsKept() => Assert.Equal((UpdateError.None, true), await Download(For(Body), new Server(Body)));

    [Fact]
    public async Task WrongHashIsDeleted() =>
        Assert.Equal((UpdateError.Damaged, false), await Download(For(Body, hash: Hash), new Server(Body)));

    [Fact]
    public async Task WrongSizeIsDeleted()
    {
        Assert.Equal((UpdateError.Damaged, false), await Download(For(Body, size: Body.Length - 1), new Server(Body)));
        Assert.Equal((UpdateError.Damaged, false), await Download(For(Body, size: Body.Length + 1), new Server(Body)));
    }

    [Fact]
    public async Task OtherServerIsRefused() =>
        Assert.Equal((UpdateError.Network, false), await Download(For(Body), new Server(Body, finalAddress: "https://evil.example/x.exe")));

    [Fact]
    public async Task ErrorPageIsRefused() =>
        Assert.Equal((UpdateError.Network, false), await Download(For(Body), new Server(Body, HttpStatusCode.NotFound)));

    private static async Task<UpdateError> Latest(HttpMessageHandler server)
    {
        try
        {
            await new GitHub(new HttpClient(server), "https://api.github.com", r => r.Url).LatestAsync(CancellationToken.None);
            return UpdateError.None;
        }
        catch (UpdateException ex) { return ex.Error; }
    }

    [Fact]
    public async Task AnswersOfGitHub()
    {
        Assert.Equal(UpdateError.None, await Latest(new Server(Encoding.UTF8.GetBytes(Answer()))));
        Assert.Equal(UpdateError.None, await Latest(new Server([], HttpStatusCode.NotFound))); // no release yet
        Assert.Equal(UpdateError.Limited, await Latest(new Server([], HttpStatusCode.Forbidden)));
        Assert.Equal(UpdateError.Network, await Latest(new Server([], HttpStatusCode.BadGateway)));
        Assert.Equal(UpdateError.BadAnswer, await Latest(new Server(Encoding.UTF8.GetBytes("<html>"))));
        Assert.Equal(UpdateError.BadAnswer, await Latest(new Server(new byte[2 << 20])));
    }

    // ---- Schedule ----

    [Fact]
    public void ChecksSoonAfterAStartButNotTwiceInARow()
    {
        var now = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(UpdateSchedule.StartDelay, UpdateSchedule.AtStart(null, now));
        Assert.Equal(UpdateSchedule.StartDelay, UpdateSchedule.AtStart(now.AddDays(-2), now));
        Assert.Equal(UpdateSchedule.StartDelay, UpdateSchedule.AtStart(now.AddHours(5), now)); // the clock was moved back
        Assert.Equal(TimeSpan.FromHours(3), UpdateSchedule.AtStart(now.AddHours(-1), now));
        Assert.Equal(UpdateSchedule.Day, UpdateSchedule.AfterCheck(answered: true));
        Assert.Equal(UpdateSchedule.Retry, UpdateSchedule.AfterCheck(answered: false));
    }
}
