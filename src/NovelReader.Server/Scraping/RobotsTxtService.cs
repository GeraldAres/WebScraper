using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Server.Security;

namespace NovelReader.Server.Scraping;

public sealed class RobotsTxtService : IRobotsTxtChecker
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly UrlSafetyGuard _guard;
    private readonly HostRateLimiter _rateLimiter;
    private readonly ScrapingOptions _options;
    private readonly ILogger<RobotsTxtService> _logger;
    private readonly ConcurrentDictionary<string, RobotsTxtRules> _cache = new(StringComparer.OrdinalIgnoreCase);

    public RobotsTxtService(
        IHttpClientFactory httpClientFactory,
        UrlSafetyGuard guard,
        HostRateLimiter rateLimiter,
        IOptions<ScrapingOptions> options,
        ILogger<RobotsTxtService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _guard = guard;
        _rateLimiter = rateLimiter;
        _options = options.Value;
        _logger = logger;
    }

    public async Task EnsureAllowedAsync(Uri url, CancellationToken cancellationToken)
    {
        var rules = await GetRulesAsync(url, cancellationToken);
        var path = url.PathAndQuery;
        if (!rules.IsAllowed(path))
        {
            throw new RobotsDisallowedException($"robots.txt disallows fetching {path}.");
        }
    }

    private async Task<RobotsTxtRules> GetRulesAsync(Uri url, CancellationToken cancellationToken)
    {
        var origin = $"{url.Scheme}://{url.IdnHost}";
        if (_cache.TryGetValue(origin, out var cached))
        {
            return cached;
        }

        var robotsUrl = new Uri($"{origin}/robots.txt");
        _guard.EnsureAllowedUrl(robotsUrl);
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
            throw new RobotsDisallowedException($"robots.txt could not be resolved safely for {origin}: {ex.Message}");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMilliseconds(Math.Max(1000, _options.RobotsTimeoutMs)));

        try
        {
            using var hostLease = await _rateLimiter.AcquireAsync(url.IdnHost, timeout.Token);
            var client = _httpClientFactory.CreateClient("scraping");
            using var response = await client.GetAsync(robotsUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                var emptyRules = new RobotsTxtRules();
                _cache.TryAdd(origin, emptyRules);
                return emptyRules;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "robots.txt for {Origin} returned {Status}; blocking conservatively",
                    origin,
                    (int)response.StatusCode);
                throw new RobotsDisallowedException(
                    $"robots.txt returned HTTP {(int)response.StatusCode}; fetching is blocked conservatively.");
            }

            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            var rules = RobotsTxtRules.Parse(text, _options.UserAgent);
            _cache.TryAdd(origin, rules);
            return rules;
        }
        catch (RobotsDisallowedException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RobotsDisallowedException($"robots.txt timed out for {origin}; fetching is blocked conservatively.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "robots.txt request to {Origin} was unreachable; blocking conservatively", origin);
            throw new RobotsDisallowedException($"robots.txt is unreachable for {origin}; fetching is blocked conservatively.");
        }
        catch (SocketException ex)
        {
            _logger.LogWarning(ex, "robots.txt request to {Origin} failed; blocking conservatively", origin);
            throw new RobotsDisallowedException($"robots.txt is unreachable for {origin}; fetching is blocked conservatively.");
        }
    }
}
