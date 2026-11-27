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
        using (await limiter.AcquireAsync("www.gutenberg.org", CancellationToken.None))
        {
        }
        using (await limiter.AcquireAsync("www.gutenberg.org", CancellationToken.None))
        {
        }
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed >= TimeSpan.FromMilliseconds(35), $"Elapsed {elapsed.TotalMilliseconds}ms");
    }

    [Fact]
    public async Task Holds_the_same_host_gate_for_the_request_lifetime()
    {
        var limiter = new HostRateLimiter(Options.Create(new ScrapingOptions
        {
            PerHostDelayMs = 20,
            JitterMs = 0,
            MaxConcurrencyPerHost = 1
        }));

        var firstLease = await limiter.AcquireAsync("gutenberg.org", CancellationToken.None);
        var secondAcquisition = limiter.AcquireAsync("gutenberg.org", CancellationToken.None);
        await Task.Delay(30);

        Assert.False(secondAcquisition.IsCompleted);
        firstLease.Dispose();
        using var secondLease = await secondAcquisition;
    }

    [Fact]
    public async Task Allows_different_hosts_to_run_in_parallel()
    {
        var limiter = new HostRateLimiter(Options.Create(new ScrapingOptions
        {
            PerHostDelayMs = 40,
            JitterMs = 0,
            MaxConcurrencyPerHost = 1
        }));

        var started = DateTime.UtcNow;
        using var first = await limiter.AcquireAsync("gutenberg.org", CancellationToken.None);
        using var second = await limiter.AcquireAsync("wikimedia.org", CancellationToken.None);

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromMilliseconds(35));
    }
}
