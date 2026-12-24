using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MidiDrumMapper.Core.Updates;

/// <summary>Why an update stopped. The window has one plain sentence for each.</summary>
public enum UpdateError { Offline, ServerBusy, Interrupted, Damaged, NotOfficial, NoAccess, NoRoom, AnotherCopy, NotInstalled }

/// <summary>retryAfter: when the server said to come back, if it did.</summary>
public sealed class UpdateException(UpdateError error, Exception? inner = null, TimeSpan? retryAfter = null) : Exception(error.ToString(), inner)
{
    public UpdateError Error { get; } = error;
    public TimeSpan? RetryAfter { get; } = retryAfter;

    /// <summary>For a file or folder that couldn't be written.</summary>
    public static UpdateException Disk(Exception ex) =>
        new((ex.HResult & 0xFFFF) is 112 or 39 ? UpdateError.NoRoom : UpdateError.NoAccess, ex); // ERROR_DISK_FULL, ERROR_HANDLE_DISK_FULL
}

/// <summary>Where releases come from. Only the project's own addresses, always https; Test is for loopback servers in test builds.</summary>
public sealed record UpdateSource(Uri Releases, Uri Downloads, bool Test = false)
{
    public static UpdateSource GitHub { get; } = new(
        new("https://api.github.com/repos/MatDevBR/MIDI-Drum-Mapper/releases?per_page=30"),
        new("https://github.com/MatDevBR/MIDI-Drum-Mapper/releases/download/"));

    /// <summary>GitHub sends downloads on to *.githubusercontent.com. Any other place is refused.</summary>
    public bool Allows(Uri uri) => uri.IsAbsoluteUri && uri.UserInfo == "" && (Test
        ? uri.IsLoopback
        : uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
          && (uri.Host is "github.com" or "api.github.com" || uri.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal)));
}

/// <summary>
/// Asks for the newest release and downloads its package. Blocks: runs on the updater's own low-priority thread, never on
/// the MIDI or window threads. Sends nothing but the request itself (the app's version is in the User-Agent, which GitHub
/// requires). Failures are UpdateException; a cancelled token is OperationCanceledException.
/// </summary>
public sealed class UpdateClient : IDisposable
{
    private const long PackageLimit = 500L << 20;
    private readonly HttpClient _http;
    private readonly UpdateSource _source;
    private readonly string _publicKey;
    private readonly TimeSpan _patience;

    /// <summary>handler must not follow redirects by itself: each step is checked here. patience: silence that counts as a lost connection.</summary>
    public UpdateClient(HttpMessageHandler handler, UpdateSource source, string publicKey, SemVer installed, TimeSpan? patience = null)
    {
        _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"MIDI-Drum-Mapper/{installed}");
        (_source, _publicKey, _patience) = (source, publicKey, patience ?? TimeSpan.FromSeconds(30));
    }

    public static HttpMessageHandler Handler() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(15) };

    public Release? Check(SemVer installed, PackageKind? kind, CancellationToken stop)
    {
        try { return ReleaseFeed.Newest(Encoding.UTF8.GetString(Small(_source.Releases, 8 << 20, stop)), installed, kind); }
        catch (JsonException ex) { throw new UpdateException(UpdateError.ServerBusy, ex); }
    }

    /// <summary>
    /// Downloads and checks the package; returns its path in folder and its hash, to check again before it runs. The file has its real name only after the signed
    /// hash matched: until then it is a .part, deleted on any failure. progress: bytes so far.
    /// </summary>
    public (string Path, string Sha256) Download(Release release, string folder, Action<long> progress, CancellationToken stop)
    {
        string name = release.Package ?? throw new ArgumentException("this copy can't update itself", nameof(release));
        if (release.Size > PackageLimit) throw new UpdateException(UpdateError.Damaged);
        byte[] sums = Small(File(release, ReleaseFeed.Sums), 64 << 10, stop);
        string signature = Encoding.ASCII.GetString(Small(File(release, ReleaseFeed.Signature), 4 << 10, stop));
        if (!UpdateTrust.IsSigned(sums, signature, _publicKey) || UpdateTrust.HashOf(Encoding.UTF8.GetString(sums), name) is not { } expected)
            throw new UpdateException(UpdateError.NotOfficial);

        string path = Path.Combine(folder, name), part = path + ".part";
        try
        {
            string actual;
            using (var file = Disk(() => { Directory.CreateDirectory(folder); return new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None); }))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                long total = 0;
                Get(File(release, name), stop, (buffer, count) =>
                {
                    total += count;
                    if (total > release.Size) throw new UpdateException(UpdateError.Damaged);
                    hash.AppendData(buffer, 0, count);
                    Disk(() => { file.Write(buffer, 0, count); return 0; });
                    progress(total);
                });
                if (total < release.Size) throw new UpdateException(UpdateError.Interrupted);
                Disk(() => { file.Flush(flushToDisk: true); return 0; });
                actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            }
            if (actual != expected) throw new UpdateException(UpdateError.Damaged);
            stop.ThrowIfCancellationRequested();
            Disk(() => { System.IO.File.Move(part, path, overwrite: true); return 0; });
            return (path, actual);
        }
        catch
        {
            try { System.IO.File.Delete(part); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* the next start clears the folder */ }
            throw;
        }
    }

    private Uri File(Release release, string name) => new(_source.Downloads, $"{release.Tag}/{name}");

    private byte[] Small(Uri uri, int limit, CancellationToken stop)
    {
        var body = new MemoryStream();
        Get(uri, stop, (buffer, count) =>
        {
            if (body.Length + count > limit) throw new UpdateException(UpdateError.ServerBusy);
            body.Write(buffer, 0, count);
        });
        return body.ToArray();
    }

    /// <summary>GET with every redirect checked; hands the body over in pieces, on this thread.</summary>
    private void Get(Uri uri, CancellationToken stop, Action<byte[], int> piece)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(stop);
        bool started = false;
        try
        {
            for (int hop = 0; ; hop++)
            {
                if (hop > 5 || !_source.Allows(uri)) throw new UpdateException(UpdateError.NotOfficial);
                idle.CancelAfter(_patience);
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                using var response = _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, idle.Token).GetAwaiter().GetResult();
                if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } to) { uri = new Uri(uri, to); continue; }
                if (response.StatusCode != HttpStatusCode.OK) throw new UpdateException(UpdateError.ServerBusy, retryAfter: RetryAfter(response));
                started = true;
                using var body = response.Content.ReadAsStreamAsync(idle.Token).GetAwaiter().GetResult();
                var buffer = new byte[128 << 10];
                while (true)
                {
                    idle.CancelAfter(_patience);
                    int count = body.ReadAsync(buffer, 0, buffer.Length, idle.Token).GetAwaiter().GetResult();
                    if (count == 0) return;
                    piece(buffer, count);
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException && !stop.IsCancellationRequested)
        {
            throw new UpdateException(started ? UpdateError.Interrupted : UpdateError.Offline, ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) // cancelled: the connection broke because of it
        {
            throw new OperationCanceledException(null, ex, stop);
        }
    }

    /// <summary>GitHub's limit per address: Retry-After, else x-ratelimit-reset when nothing is left.</summary>
    private static TimeSpan? RetryAfter(HttpResponseMessage r)
    {
        string? Header(string name) => r.Headers.TryGetValues(name, out var v) ? v.FirstOrDefault() : null;
        if (r.Headers.RetryAfter is { } after) return after.Delta ?? after.Date - DateTimeOffset.UtcNow;
        return Header("x-ratelimit-remaining") == "0" && long.TryParse(Header("x-ratelimit-reset"), out long at) && at is > 0 and < 253402300800
            ? DateTimeOffset.FromUnixTimeSeconds(at) - DateTimeOffset.UtcNow : null;
    }

    /// <summary>File errors, told apart from network ones (both are IOException).</summary>
    private static T Disk<T>(Func<T> action)
    {
        try { return action(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw UpdateException.Disk(ex);
        }
    }

    public void Dispose() => _http.Dispose();
}
