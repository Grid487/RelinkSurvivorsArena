using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace ChaosSurvivors;

/// <summary>
/// Update indicator, on by default (CheckForUpdates). Reads a tiny public manifest once per launch when enabled,
/// sends only a <c>User-Agent</c> header, never retries, and stays completely silent on any failure.
/// </summary>
internal sealed class UpdateChecker : IDisposable
{
    public const string DefaultManifestUrl = "https://gist.githubusercontent.com/Grid487/b45186277b3578cab36b462e3fc78d07/raw/version.json";
    public const string DefaultNexusPageUrl = "https://www.nexusmods.com/granbluefantasyrelink/mods/932";

    private const int RequestTimeoutSeconds = 4;
    private readonly CancellationTokenSource _cts = new();
    private HttpClient? _http;
    private string? _availableUpdateVersion, _availableUpdatePage;
    private int _started;
    private int _disposed;

    public string CurrentVersion { get; }
    public string? AvailableUpdateVersion => Volatile.Read(ref _availableUpdateVersion);
    /// <summary>The Nexus Mods page the manifest names for the update, falling back to <see cref="DefaultNexusPageUrl"/> when omitted or invalid.</summary>
    public string? AvailableUpdatePage => Volatile.Read(ref _availableUpdatePage);

    public UpdateChecker(string currentVersion, string? manifestUrl, bool enabled, Action<string>? log = null)
    {
        CurrentVersion = string.IsNullOrWhiteSpace(currentVersion) ? "0.0.0" : currentVersion.Trim();
        StartAsyncCheck(CurrentVersion, manifestUrl, enabled, log);
    }

    /// <summary>
    /// Starts at most one background manifest check when <paramref name="enabled"/> is true and
    /// <paramref name="manifestUrl"/> is a valid HTTPS URI. Never throws.
    /// </summary>
    public void StartAsyncCheck(string currentVersion, string? manifestUrl, bool enabled, Action<string>? log = null)
    {
        if (!enabled || Volatile.Read(ref _disposed) != 0) return;
        if (!TryValidateManifestUrl(manifestUrl, out var uri)) return;
        if (Interlocked.CompareExchange(ref _started, 1, 0) != 0) return;

        var version = string.IsNullOrWhiteSpace(currentVersion) ? CurrentVersion : currentVersion.Trim();
        try
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(RequestTimeoutSeconds), MaxResponseContentBufferSize = 64 * 1024 };
            http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"ChaosSurvivors/{version}");
            if (Volatile.Read(ref _disposed) != 0)
            {
                http.Dispose();
                return;
            }
            _http = http;
            _ = Task.Run(() => RunCheckAsync(http, uri, version, log, _cts.Token));
        }
        catch
        {
            // Optional update checks must never affect startup.
        }
    }

    private async Task RunCheckAsync(HttpClient http, Uri uri, string currentVersion, Action<string>? log, CancellationToken token)
    {
        try
        {
            using var response = await http.GetAsync(uri, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return;
            var payload = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            if (!TryParseManifestVersion(payload, out var remoteVersion)) return;
            if (!IsNewerVersion(remoteVersion, currentVersion)) return;
            Volatile.Write(ref _availableUpdatePage, ResolveUpdatePage(payload));
            Volatile.Write(ref _availableUpdateVersion, remoteVersion);
            try { log?.Invoke($"Update available: v{remoteVersion} (installed v{currentVersion})."); }
            catch { /* Logging failures must never surface. */ }
        }
        catch
        {
            // Offline, timeout, 404, malformed payload or disposal: stay silent.
        }
    }

    private static bool TryValidateManifestUrl(string? manifestUrl, out Uri uri)
    {
        uri = null!;
        if (string.IsNullOrWhiteSpace(manifestUrl)) return false;
        if (!Uri.TryCreate(manifestUrl.Trim(), UriKind.Absolute, out var parsed)) return false;
        if (!string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrEmpty(parsed.Host)) return false;
        uri = parsed;
        return true;
    }

    /// <summary>
    /// Accepts a JSON object (<c>version</c>, <c>latestVersion</c> or <c>tag_name</c>, case-insensitive)
    /// or plain single-line text such as <c>1.0.1</c> / <c>v1.0.1</c>. Outputs the trimmed version
    /// without a leading <c>v</c>/<c>V</c>. Pure and synchronous for offline unit checks.
    /// </summary>
    public static bool TryParseManifestVersion(string payload, out string version)
    {
        version = string.Empty;
        if (string.IsNullOrWhiteSpace(payload)) return false;
        var trimmed = payload.Trim();

        if (trimmed.StartsWith('{'))
        {
            try
            {
                using var document = JsonDocument.Parse(trimmed);
                if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
                foreach (var propertyName in new[] { "version", "latestVersion", "tag_name" })
                {
                    if (TryGetStringProperty(document.RootElement, propertyName, out var raw) &&
                        TryParseVersionToken(raw, out var normalized, out _))
                    {
                        version = normalized;
                        return true;
                    }
                }
                return false;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        return TryParseVersionToken(trimmed, out version, out _);
    }

    /// <summary>Returns the manifest's validated Nexus Mods <c>url</c>, or <see cref="DefaultNexusPageUrl"/> when omitted or invalid.</summary>
    public static string ResolveUpdatePage(string payload) =>
        TryParseManifestPage(payload, out var page) ? page : DefaultNexusPageUrl;

    /// <summary>Reads the manifest's <c>url</c>. Only pages <see cref="IsNexusPage"/> allows are returned.</summary>
    public static bool TryParseManifestPage(string payload, out string page)
    {
        page = string.Empty;
        if (string.IsNullOrWhiteSpace(payload)) return false;
        try
        {
            using var document = JsonDocument.Parse(payload.Trim());
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !TryGetStringProperty(document.RootElement, "url", out var raw) || !IsNexusPage(raw)) return false;
            page = new Uri(raw.Trim()).AbsoluteUri;
            return true;
        }
        catch (JsonException) { return false; }
    }

    /// <summary>
    /// The address comes from the internet and is handed to Windows to open, so only a plain https page on nexusmods.com counts.
    /// </summary>
    public static bool IsNexusPage(string? address) =>
        Uri.TryCreate(address?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        (uri.Host.Equals("nexusmods.com", StringComparison.OrdinalIgnoreCase) ||
         uri.Host.EndsWith(".nexusmods.com", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Compares numeric major/minor/patch parts; a release outranks its prerelease, and two prereleases
    /// compare ordinal case-insensitively. Malformed versions and equal/older candidates return false.
    /// </summary>
    public static bool IsNewerVersion(string candidate, string current)
    {
        if (!TryParseVersionToken(candidate, out _, out var cand) ||
            !TryParseVersionToken(current, out _, out var cur))
            return false;

        if (cand.Major != cur.Major) return cand.Major > cur.Major;
        if (cand.Minor != cur.Minor) return cand.Minor > cur.Minor;
        if (cand.Patch != cur.Patch) return cand.Patch > cur.Patch;

        bool candPre = !string.IsNullOrEmpty(cand.Prerelease);
        bool curPre = !string.IsNullOrEmpty(cur.Prerelease);
        if (!candPre && !curPre) return false;
        if (!candPre) return true;
        if (!curPre) return false;
        return string.Compare(cand.Prerelease, cur.Prerelease, StringComparison.OrdinalIgnoreCase) > 0;
    }

    private readonly record struct ParsedVersion(int Major, int Minor, int Patch, string? Prerelease);

    private static bool TryParseVersionToken(string? input, out string normalized, out ParsedVersion parsed)
    {
        normalized = string.Empty;
        parsed = default;
        if (string.IsNullOrWhiteSpace(input)) return false;

        var token = input.Trim();
        if (token.Length > 0 && (token[0] == 'v' || token[0] == 'V'))
            token = token[1..];
        if (token.Length == 0) return false;

        string core = token;
        string? prerelease = null;
        int dash = token.IndexOf('-');
        if (dash >= 0)
        {
            core = token[..dash];
            prerelease = token[(dash + 1)..];
            if (prerelease.Length == 0) return false;
            bool lastWasDot = true;
            foreach (char ch in prerelease)
            {
                if (ch == '.')
                {
                    if (lastWasDot) return false;
                    lastWasDot = true;
                }
                else if (char.IsAsciiLetterOrDigit(ch) || ch == '-')
                {
                    lastWasDot = false;
                }
                else
                {
                    return false;
                }
            }
            if (lastWasDot) return false;
        }

        var parts = core.Split('.');
        if (parts.Length is < 2 or > 3) return false;
        if (!TryParseNumericPart(parts[0], out int major) || !TryParseNumericPart(parts[1], out int minor)) return false;
        int patch = 0;
        if (parts.Length == 3 && !TryParseNumericPart(parts[2], out patch)) return false;

        normalized = token;
        parsed = new ParsedVersion(major, minor, patch, prerelease);
        return true;
    }

    private static bool TryParseNumericPart(string text, out int value)
    {
        value = 0;
        if (text.Length == 0) return false;
        foreach (char ch in text)
            if (ch is < '0' or > '9') return false;
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryGetStringProperty(JsonElement element, string name, out string value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                value = property.Value.GetString() ?? string.Empty;
                return true;
            }
            break;
        }
        value = string.Empty;
        return false;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _cts.Cancel(); } catch { }
        try { _http?.Dispose(); } catch { }
        try { _cts.Dispose(); } catch { }
    }
}
