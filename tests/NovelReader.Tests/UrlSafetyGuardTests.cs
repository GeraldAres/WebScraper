using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Server.Security;

namespace NovelReader.Tests;

public sealed class UrlSafetyGuardTests
{
    private readonly UrlSafetyGuard _guard = new(Options.Create(new ScrapingOptions()));

    [Fact]
    public void Allows_gutenberg_https_book_url()
    {
        var uri = _guard.EnsureAllowedUrl("https://www.gutenberg.org/ebooks/84");
        Assert.Equal("www.gutenberg.org", uri.IdnHost);
    }

    [Fact]
    public void Rejects_hosts_outside_allowlist()
    {
        Assert.Throws<UrlNotAllowedException>(() => _guard.EnsureAllowedUrl("https://example.com/ebooks/84"));
    }

    [Theory]
    [InlineData("http://127.0.0.1/ebooks/84")]
    [InlineData("http://localhost/ebooks/84")]
    [InlineData("http://192.168.1.10/ebooks/84")]
    [InlineData("http://10.0.0.5/ebooks/84")]
    [InlineData("http://[::1]/ebooks/84")]
    public void Rejects_loopback_and_private_targets(string url)
    {
        Assert.Throws<UrlNotAllowedException>(() => _guard.EnsureAllowedUrl(url));
    }

    [Fact]
    public void Rejects_embedded_credentials()
    {
        Assert.Throws<UrlNotAllowedException>(() =>
            _guard.EnsureAllowedUrl("https://user:pass@www.gutenberg.org/ebooks/84"));
    }

    [Fact]
    public void Detects_blocked_literal_addresses()
    {
        Assert.True(UrlSafetyGuard.IsBlockedAddress(System.Net.IPAddress.Parse("169.254.1.1")));
        Assert.True(UrlSafetyGuard.IsBlockedAddress(System.Net.IPAddress.Parse("172.16.0.1")));
        Assert.True(UrlSafetyGuard.IsBlockedAddress(System.Net.IPAddress.Parse("100.64.0.1")));
        Assert.False(UrlSafetyGuard.IsBlockedAddress(System.Net.IPAddress.Parse("8.8.8.8")));
    }
}
