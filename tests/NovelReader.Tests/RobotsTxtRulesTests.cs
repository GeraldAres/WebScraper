using NovelReader.Server.Scraping;

namespace NovelReader.Tests;

public sealed class RobotsTxtRulesTests
{
    [Fact]
    public void Honors_longest_matching_allow_or_disallow()
    {
        var rules = RobotsTxtRules.Parse(
            """
            User-agent: *
            Disallow: /search
            Allow: /ebooks/
            Disallow: /ebooks/offline
            """,
            "WebNovelOfflineReader/0.1");

        Assert.True(rules.IsAllowed("/ebooks/84"));
        Assert.False(rules.IsAllowed("/search/?q=x"));
        Assert.False(rules.IsAllowed("/ebooks/offline"));
    }

    [Fact]
    public void Empty_rules_allow_all()
    {
        Assert.True(new RobotsTxtRules().IsAllowed("/anything"));
    }
}
