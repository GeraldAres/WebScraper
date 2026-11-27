using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Server.Scraping;

namespace NovelReader.Tests;

public sealed class HostRateLimiterTests
{
    [Fact]
    public async Task Serializes_requests_to_the_same_host()
    {
        var limiter = new HostRateLimiter(Options.Create(new ScrapingOptions
        {
            PerHostDelayMs = 40,
            JitterMs = 0,
            MaxConcurrencyPerHost = 1
        }));

        var started = DateTime.UtcNow;
        await limiter.WaitAsync("www.gutenberg.org", CancellationToken.None);
        await limiter.WaitAsync("www.gutenberg.org", CancellationToken.None);
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed >= TimeSpan.FromMilliseconds(35), $"Elapsed {elapsed.TotalMilliseconds}ms");
    }
}
