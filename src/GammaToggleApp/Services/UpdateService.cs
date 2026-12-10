using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GammaToggleApp.Services;

internal sealed class UpdateService
{
    private const string Repository = "maksimuss05-dev/GammaToggleApp";
    internal const string ProjectUrl = $"https://github.com/{Repository}";
    private const string LatestReleaseUrl = $"https://api.github.com/repos/{Repository}/releases/latest";
    private static readonly HttpClient Client = CreateClient();

    internal Version CurrentVersion { get; } = typeof(UpdateService).Assembly.GetName().Version ?? new Version(0, 0, 0);

    internal async Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new HttpRequestException("Репозиторий или опубликованный релиз недоступен.", null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var release = await JsonSerializer.DeserializeAsync<Release>(content, cancellationToken: cancellationToken).ConfigureAwait(false);
        var versionText = release?.Tag?.Trim().TrimStart('v', 'V').Split('+')[0];
        if (!Version.TryParse(versionText, out var version))
        {
            throw new InvalidDataException("Версия релиза GitHub имеет неподдерживаемый формат.");
        }

        var normalized = new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        if (normalized <= CurrentVersion)
        {
            return null;
        }

        var installer = release?.Assets?
            .Where(asset => asset.Name?.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) == true)
            .OrderByDescending(asset => string.Equals(asset.Name, "GammaToggleApp-Setup.msi", StringComparison.OrdinalIgnoreCase))
            .Select(asset => Uri.TryCreate(asset.DownloadUrl, UriKind.Absolute, out var uri) && IsInstallerUri(uri)
                ? new ReleaseInstaller(uri, asset.Digest)
                : null)
            .FirstOrDefault(candidate => candidate is not null);
        return new AvailableUpdate(normalized, installer);
    }

    internal async Task DownloadAndLaunchAsync(ReleaseInstaller installer, CancellationToken cancellationToken)
    {
        if (!IsInstallerUri(installer.Url))
        {
            throw new ArgumentException("Недопустимая ссылка на установщик.", nameof(installer));
        }

        var path = Path.Combine(Path.GetTempPath(), $"GammaToggleApp-{Guid.NewGuid():N}.msi");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var token = timeout.Token;

        using var response = await Client.GetAsync(installer.Url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        try
        {
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true))
            {
                await response.Content.CopyToAsync(file, token).ConfigureAwait(false);
                if (installer.Digest is { } digest && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                {
                    file.Position = 0;
                    var hash = await SHA256.HashDataAsync(file, token).ConfigureAwait(false);
                    if (!Convert.ToHexString(hash).Equals(digest[7..], StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("Контрольная сумма установщика не совпала.");
                    }
                }
            }

            token.ThrowIfCancellationRequested();
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "msiexec.exe"),
                ArgumentList = { "/i", path },
                UseShellExecute = true
            });
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    private static bool IsInstallerUri(Uri? uri) =>
        uri is not null && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort &&
        uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) &&
        uri.AbsolutePath.StartsWith($"/{Repository}/releases/download/", StringComparison.OrdinalIgnoreCase) &&
        uri.AbsolutePath.EndsWith(".msi", StringComparison.OrdinalIgnoreCase);

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("GammaToggleApp");
        return client;
    }

    private sealed record Release(
        [property: JsonPropertyName("tag_name")] string? Tag,
        [property: JsonPropertyName("assets")] Asset[]? Assets);

    private sealed record Asset(
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("browser_download_url")] string? DownloadUrl,
        [property: JsonPropertyName("digest")] string? Digest);
}

internal sealed record AvailableUpdate(Version Version, ReleaseInstaller? Installer);

internal sealed record ReleaseInstaller(Uri Url, string? Digest);
