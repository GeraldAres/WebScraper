using System.Collections.Concurrent;
using System.Net;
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
        await _rateLimiter.WaitAsync(url.IdnHost, cancellationToken);

        var client = _httpClientFactory.CreateClient("scraping");
        using var response = await client.GetAsync(robotsUrl, cancellationToken);
        RobotsTxtRules rules;
        if (response.StatusCode == HttpStatusCode.NotFound || response.StatusCode == HttpStatusCode.Gone)
        {
            rules = new RobotsTxtRules();
        }
        else if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("robots.txt for {Origin} returned {Status}; allowing with empty rules", origin, (int)response.StatusCode);
            rules = new RobotsTxtRules();
        }
        else
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            rules = RobotsTxtRules.Parse(text, _options.UserAgent);
        }

        _cache.TryAdd(origin, rules);
        return rules;
    }
}
