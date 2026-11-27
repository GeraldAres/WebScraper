using System.Net;
using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Server.Security;

namespace NovelReader.Server.Scraping;

public sealed class PoliteSourceHttpClient : ISourceHttpClient
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly UrlSafetyGuard _guard;
    private readonly IRobotsTxtChecker _robots;
    private readonly HostRateLimiter _rateLimiter;
    private readonly ScrapingOptions _options;
    private readonly ILogger<PoliteSourceHttpClient> _logger;

    public PoliteSourceHttpClient(
        IHttpClientFactory httpClientFactory,
        UrlSafetyGuard guard,
        IRobotsTxtChecker robots,
        HostRateLimiter rateLimiter,
        IOptions<ScrapingOptions> options,
        ILogger<PoliteSourceHttpClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _guard = guard;
        _robots = robots;
        _rateLimiter = rateLimiter;
        _options = options.Value;
        _logger = logger;
    }

    public Task<string> GetStringAsync(Uri url, CancellationToken cancellationToken) =>
        GetStringAsync(url, 0, cancellationToken);

    private async Task<string> GetStringAsync(Uri url, int redirectCount, CancellationToken cancellationToken)
    {
        url = _guard.EnsureAllowedUrl(url);
        await EnsureDnsSafeAsync(url, cancellationToken);
        await _robots.EnsureAllowedAsync(url, cancellationToken);
        using var hostLease = await _rateLimiter.AcquireAsync(url.IdnHost, cancellationToken);

        var client = _httpClientFactory.CreateClient("scraping");
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await client.SendAsync(request, cancellationToken);

        if ((int)response.StatusCode is >= 300 and < 400)
        {
            var location = response.Headers.Location;
            if (location is null)
            {
                throw new SourceFetchException("Redirect was missing a Location header.");
            }

            if (redirectCount >= _options.MaxRedirects)
            {
                throw new SourceFetchException("Too many redirects.");
            }

            var next = location.IsAbsoluteUri ? location : new Uri(url, location);
            _logger.LogInformation("Following redirect {From} -> {To}", url, next);
            return await GetStringAsync(next, redirectCount + 1, cancellationToken);
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new SourceFetchException("The requested page was not found.");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new SourceFetchException($"The source returned HTTP {(int)response.StatusCode}.");
        }

        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private async Task EnsureDnsSafeAsync(Uri url, CancellationToken cancellationToken)
    {
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(url.IdnHost, cancellationToken);
            _guard.EnsureResolvedAddressesArePublic(addresses);
        }
        catch (UrlNotAllowedException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new UrlNotAllowedException($"The host could not be resolved safely: {ex.Message}");
        }
    }
}
