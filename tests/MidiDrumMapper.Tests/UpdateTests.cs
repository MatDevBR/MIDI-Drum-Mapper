using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MidiDrumMapper.Core;
using MidiDrumMapper.Core.Updates;
using Xunit;

namespace MidiDrumMapper.Tests;

/// <summary>Versions, the list of releases, trust and downloads. GitHub is always simulated: no test uses the network.</summary>
public sealed class UpdateTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mdm-update-").FullName;
    private static readonly SemVer Installed = V("0.2.0");
    private static readonly ECDsa Key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private static readonly string PublicKey = Convert.ToBase64String(Key.ExportSubjectPublicKeyInfo());

    public void Dispose() => Directory.Delete(_folder, true);

    private static SemVer V(string text) => SemVer.Parse(text)!;

    // ---------- versions ----------

    [Theory]
    [InlineData("0.2.0", "0.2.1")]
    [InlineData("0.9.0", "0.10.0")] // as numbers, not text
    [InlineData("0.99.99", "1.0.0")]
    [InlineData("1.0.0-beta.1", "1.0.0")]
    [InlineData("1.0.0-beta.2", "1.0.0-beta.10")]
    [InlineData("1.0.0-alpha", "1.0.0-alpha.1")]
    [InlineData("1.0.0-1", "1.0.0-alpha")]
    [InlineData("v0.2.0", "0.3.0+abc")]
    public void OrdersVersions(string lower, string higher)
    {
        Assert.True(V(lower).CompareTo(V(higher)) < 0);
        Assert.True(V(higher).CompareTo(V(lower)) > 0);
    }

    [Fact]
    public void BuildDataAndTheTagPrefixDontCount() => Assert.Equal(0, V("v0.2.0").CompareTo(V("0.2.0+4f2a")));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.2")]
    [InlineData("0.2.0.1")]
    [InlineData("01.2.0")]
    [InlineData("latest")]
    [InlineData("0.2.0/../../x")]
    [InlineData("0.2.0\n")]
    [InlineData("99999999999.0.0")]
    public void RefusesOtherText(string? text) => Assert.Null(SemVer.Parse(text));

    // ---------- releases ----------

    private static object Asset(string name, long size = 10, string state = "uploaded") => new { name, size, state };

    private static object Rel(string tag, bool prerelease = false, bool draft = false, string body = "", object[]? assets = null)
    {
        string v = tag.TrimStart('v');
        return new
        {
            tag_name = tag, prerelease, draft, body,
            assets = assets ?? [Asset($"MIDI-Drum-Mapper-{v}-setup-win-x64.exe", 11), Asset($"MIDI-Drum-Mapper-{v}-portable-win-x64.zip", 12), Asset("SHA256SUMS.txt"), Asset("SHA256SUMS.txt.sig")],
        };
    }

    private static Release? Newest(PackageKind? kind, params object[] releases) => ReleaseFeed.Newest(JsonSerializer.Serialize(releases), Installed, kind);

    [Fact]
    public void PicksTheHighestVersionInAnyOrder() =>
        Assert.Equal("0.10.0", Newest(PackageKind.Installer, Rel("v0.3.0"), Rel("v0.10.0"), Rel("v0.9.0"))!.Version.ToString());

    [Fact]
    public void NothingNewWhenUpToDateOrAhead()
    {
        Assert.Null(Newest(PackageKind.Installer));
        Assert.Null(Newest(PackageKind.Installer, Rel("v0.2.0"), Rel("v0.1.0")));
    }

    [Fact]
    public void IgnoresPreReleasesAndDrafts()
    {
        Assert.Null(Newest(PackageKind.Installer, Rel("v0.3.0", prerelease: true), Rel("v0.4.0", draft: true), Rel("v0.5.0-beta.1")));
        Assert.Equal("0.2.1", Newest(PackageKind.Installer, Rel("v0.3.0", prerelease: true), Rel("v0.2.1"))!.Version.ToString());
    }

    [Fact]
    public void EachCopyGetsItsOwnPackage()
    {
        var setup = Newest(PackageKind.Installer, Rel("v0.3.0"))!;
        var portable = Newest(PackageKind.Portable, Rel("v0.3.0"))!;
        Assert.Equal(("MIDI-Drum-Mapper-0.3.0-setup-win-x64.exe", 11L), (setup.Package, setup.Size));
        Assert.Equal(("MIDI-Drum-Mapper-0.3.0-portable-win-x64.zip", 12L), (portable.Package, portable.Size));
        Assert.Null(Newest(null, Rel("v0.3.0"))!.Package); // a developer build only hears about it
    }

    [Theory]
    [InlineData("MIDI-Drum-Mapper-0.3.0-setup-win-x64.exe")]
    [InlineData("SHA256SUMS.txt")]
    [InlineData("SHA256SUMS.txt.sig")]
    public void SkipsAReleaseWithoutOneOfItsFiles(string missing)
    {
        string[] all = ["MIDI-Drum-Mapper-0.3.0-setup-win-x64.exe", "SHA256SUMS.txt", "SHA256SUMS.txt.sig"];
        Assert.Equal("0.2.1", Newest(PackageKind.Installer, Rel("v0.3.0", assets: all.Where(n => n != missing).Select(n => Asset(n)).ToArray()), Rel("v0.2.1"))!.Version.ToString());
        Assert.Null(Newest(PackageKind.Installer, Rel("v0.3.0", assets: all.Select(n => Asset(n, state: n == missing ? "starter" : "uploaded")).ToArray())));
    }

    [Fact]
    public void NotesComeInTheAppsLanguageAsPlainText()
    {
        const string body = "### New\r\n\r\n- **Pro Drums** in [Rock Band](https://x.example)\r\n<br>\r\n\r\n\r\n---\r\nhow to install\r\n\r\n## Português\r\n\r\n### Novo\r\n\r\n* `Pro Drums`\r\n\r\n---\r\nhashes";
        Assert.Equal("New\n\n• Pro Drums in Rock Band", ReleaseFeed.Notes(body, Lang.English));
        Assert.Equal("Novo\n\n• Pro Drums", ReleaseFeed.Notes(body, Lang.Brazilian));
        Assert.Equal("Only English", ReleaseFeed.Notes("Only English", Lang.Brazilian));
        Assert.Equal("", ReleaseFeed.Notes("", Lang.English));
    }

    // ---------- trust ----------

    private static string Sign(byte[] data, ECDsa? key = null) => Convert.ToBase64String((key ?? Key).SignData(data, HashAlgorithmName.SHA256));

    [Fact]
    public void OnlyTheProjectsKeyIsTrusted()
    {
        byte[] sums = "abc"u8.ToArray();
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.True(UpdateTrust.IsSigned(sums, Sign(sums) + "\n", PublicKey));
        Assert.False(UpdateTrust.IsSigned("abd"u8.ToArray(), Sign(sums), PublicKey));
        Assert.False(UpdateTrust.IsSigned(sums, Sign(sums, other), PublicKey));
        Assert.False(UpdateTrust.IsSigned(sums, "", PublicKey));
        Assert.False(UpdateTrust.IsSigned(sums, "not base64!", PublicKey));
        Assert.False(UpdateTrust.IsSigned(sums, Sign(sums), "")); // built without a key: nothing is trusted
    }

    [Fact]
    public void AHashIsReadOnlyWhenItIsThereOnce()
    {
        string a = new('a', 64), b = new('b', 64);
        Assert.Equal(a, UpdateTrust.HashOf($"{b}  other.exe\n{a}  app.exe\n", "app.exe"));
        Assert.Null(UpdateTrust.HashOf($"{b}  other.exe\n", "app.exe"));
        Assert.Null(UpdateTrust.HashOf($"{a}  app.exe\n{b}  app.exe\n", "app.exe"));
        Assert.Null(UpdateTrust.HashOf("abc  app.exe\n", "app.exe"));
    }

    // ---------- network ----------

    private sealed class Web(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public readonly List<string> Asked = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Asked.Add(request.RequestUri!.ToString());
            return Task.FromResult(answer(request));
        }
    }

    /// <summary>A body that gives its bytes and then ends, breaks or goes silent.</summary>
    private sealed class Body(byte[] data, Func<CancellationToken, Task<int>> after) : Stream
    {
        private int _at;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken stop = default)
        {
            if (_at == data.Length) return await after(stop);
            int n = Math.Min(Math.Min(buffer.Length, 1000), data.Length - _at);
            data.AsSpan(_at, n).CopyTo(buffer.Span);
            _at += n;
            return n;
        }
        public override Task<int> ReadAsync(byte[] b, int offset, int count, CancellationToken stop) => ReadAsync(b.AsMemory(offset, count), stop).AsTask();
        public override int Read(byte[] b, int offset, int count) => throw new NotSupportedException();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _at; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin s) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }

    private static HttpResponseMessage Ok(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };
    private static HttpResponseMessage Moved(string to) => new(HttpStatusCode.Found) { Headers = { Location = new Uri(to) } };
    private static UpdateClient Client(HttpMessageHandler web, TimeSpan? patience = null) => new(web, UpdateSource.GitHub, PublicKey, Installed, patience);

    private static readonly byte[] Package = Enumerable.Range(0, 50_000).Select(i => (byte)(i * 7)).ToArray();
    private const string Name = "MIDI-Drum-Mapper-0.3.0-setup-win-x64.exe";
    private static readonly Release Next = new(V("0.3.0"), "v0.3.0", Name, Package.Length, "");
    private static byte[] Sums(byte[] package, string name = Name) => Encoding.UTF8.GetBytes($"{Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant()}  {name}\n");

    /// <summary>A release as GitHub serves it: every file through a redirect.</summary>
    private static Web GitHub(byte[]? sums = null, string? signature = null, Func<HttpResponseMessage>? package = null)
    {
        sums ??= Sums(Package);
        return new Web(r => r.RequestUri!.Host == "github.com" ? Moved("https://release-assets.githubusercontent.com" + r.RequestUri.AbsolutePath)
            : r.RequestUri.AbsolutePath.Split('/')[^1] switch
            {
                "SHA256SUMS.txt" => Ok(sums),
                "SHA256SUMS.txt.sig" => Ok(Encoding.ASCII.GetBytes(signature ?? Sign(sums))),
                _ => package?.Invoke() ?? Ok(Package),
            });
    }

    private UpdateError Fails(Web web, Release? release = null, TimeSpan? patience = null)
    {
        using var client = Client(web, patience);
        var error = Assert.Throws<UpdateException>(() => client.Download(release ?? Next, _folder, _ => { }, default)).Error;
        Assert.Empty(Directory.GetFiles(_folder)); // nothing usable, nothing left behind
        return error;
    }

    [Fact]
    public void DownloadsASignedPackage()
    {
        var web = GitHub();
        long last = 0;
        using var client = Client(web);
        var (path, hash) = client.Download(Next, _folder, n => { Assert.True(n > last); last = n; }, default);
        Assert.Equal(Path.Combine(_folder, Name), path);
        Assert.Equal(Package, File.ReadAllBytes(path));
        Assert.Equal(Package.Length, last);
        Assert.Equal([path], Directory.GetFiles(_folder));
        Assert.Contains($"https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/download/v0.3.0/{Name}", web.Asked);
    }

    [Fact]
    public void RefusesAWrongHash() => Assert.Equal(UpdateError.Damaged, Fails(GitHub(package: () => Ok(Package.Select(b => (byte)~b).ToArray()))));

    [Fact]
    public void RefusesAPackageBiggerThanAnnounced() => Assert.Equal(UpdateError.Damaged, Fails(GitHub(package: () => Ok([.. Package, 1]))));

    [Fact]
    public void RefusesAnUnsignedListBeforeDownloadingThePackage()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        foreach (string signature in new[] { "", Sign("something else"u8.ToArray()), Sign(Sums(Package), other) })
        {
            var web = GitHub(signature: signature);
            Assert.Equal(UpdateError.NotOfficial, Fails(web));
            Assert.DoesNotContain(web.Asked, u => u.EndsWith(Name));
        }
    }

    [Fact]
    public void RefusesAnOldSignedReleaseUnderANewNumber() =>
        Assert.Equal(UpdateError.NotOfficial, Fails(GitHub(sums: Sums(Package, "MIDI-Drum-Mapper-0.1.0-setup-win-x64.exe"))));

    [Fact]
    public void AnInterruptedDownloadLeavesNothing()
    {
        HttpResponseMessage Half(Func<CancellationToken, Task<int>> after) => new(HttpStatusCode.OK) { Content = new StreamContent(new Body(Package[..20_000], after)) };
        Assert.Equal(UpdateError.Interrupted, Fails(GitHub(package: () => Half(_ => Task.FromResult(0))))); // ends early
        Assert.Equal(UpdateError.Interrupted, Fails(GitHub(package: () => Half(_ => throw new IOException("connection reset")))));
        Assert.Equal(UpdateError.Interrupted, Fails(GitHub(package: () => Half(async stop => { await Task.Delay(-1, stop); return 0; })), patience: TimeSpan.FromMilliseconds(200))); // goes silent
    }

    [Fact]
    public void ACancelledDownloadLeavesNothing()
    {
        using var stop = new CancellationTokenSource();
        using var client = Client(GitHub());
        Assert.ThrowsAny<OperationCanceledException>(() => client.Download(Next, _folder, n => { if (n > 0) stop.Cancel(); }, stop.Token));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Theory]
    [InlineData("https://example.com/file")]
    [InlineData("http://github.com/file")]
    [InlineData("https://github.com.example.com/file")]
    [InlineData("https://evilgithubusercontent.com/file")]
    [InlineData("https://user@github.com/file")]
    [InlineData("https://github.com:8443/file")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    public void NeverLeavesTheProjectsAddresses(string to)
    {
        var web = new Web(_ => Moved(to));
        Assert.Equal(UpdateError.NotOfficial, Fails(web));
        Assert.Single(web.Asked); // the other address was never contacted
    }

    [Fact]
    public void ARedirectLoopEnds() => Assert.Equal(UpdateError.NotOfficial, Fails(new Web(r => Moved(r.RequestUri!.ToString()))));

    private static UpdateException CheckFails(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        using var client = Client(new Web(answer));
        return Assert.Throws<UpdateException>(() => client.Check(Installed, PackageKind.Installer, default));
    }

    [Fact]
    public void ChecksTheProjectsReleasesWithoutCredentials()
    {
        var web = new Web(r =>
        {
            Assert.Null(r.Headers.Authorization);
            Assert.Equal("MIDI-Drum-Mapper/0.2.0", r.Headers.UserAgent.ToString());
            return Ok(JsonSerializer.SerializeToUtf8Bytes(new[] { Rel("v0.3.0") }));
        });
        using var client = Client(web);
        Assert.Equal("0.3.0", client.Check(Installed, PackageKind.Portable, default)!.Version.ToString());
        Assert.StartsWith("https://api.github.com/repos/MatDevBR/MIDI-Drum-Mapper/releases", Assert.Single(web.Asked));
    }

    [Fact]
    public void ReportsNoConnectionAndServerTrouble()
    {
        Assert.Equal(UpdateError.Offline, CheckFails(_ => throw new HttpRequestException("no such host")).Error);
        Assert.Equal(UpdateError.ServerBusy, CheckFails(_ => new(HttpStatusCode.InternalServerError)).Error);
        Assert.Equal(UpdateError.ServerBusy, CheckFails(_ => new(HttpStatusCode.NotFound)).Error);
        Assert.Equal(UpdateError.ServerBusy, CheckFails(_ => Ok("<html>"u8.ToArray())).Error);
        Assert.Equal(UpdateError.ServerBusy, CheckFails(_ => Ok("{}"u8.ToArray())).Error);
    }

    [Fact]
    public void KnowsWhenGitHubsLimitEnds()
    {
        var limited = CheckFails(_ => new(HttpStatusCode.Forbidden)
        {
            Headers = { { "x-ratelimit-remaining", "0" }, { "x-ratelimit-reset", DateTimeOffset.UtcNow.AddMinutes(20).ToUnixTimeSeconds().ToString() } },
        });
        Assert.Equal(UpdateError.ServerBusy, limited.Error);
        Assert.InRange(limited.RetryAfter!.Value.TotalMinutes, 19, 20);
        Assert.Equal(TimeSpan.FromSeconds(90), CheckFails(_ => new(HttpStatusCode.TooManyRequests) { Headers = { { "Retry-After", "90" } } }).RetryAfter);
    }
}
