using NovelReader.Server.Scraping;
using NovelReader.Shared.Contracts;
using NovelReader.Tests.Support;

namespace NovelReader.Tests;

public sealed class WikipediaSourceTests
{
    [Fact]
    public async Task Reads_wikipedia_article_sections_and_attribution_from_article_html()
    {
        var http = new FixtureWikipediaHttpClient();
        var source = new WikipediaSource(http);
        var url = new Uri("https://en.wikipedia.org/wiki/Sample_Article");

        Assert.True(source.CanHandle(url));
        var metadata = await source.GetMetadataAsync(url, CancellationToken.None);
        var chapters = await source.GetChapterListAsync(url, CancellationToken.None);

        Assert.Equal("Sample Article", metadata.Title);
        Assert.Equal("Sample Article", metadata.AttributionTitle);
        Assert.Equal("https://en.wikipedia.org/wiki/Sample_Article", metadata.AttributionUrl);
        Assert.Equal("CC BY-SA 4.0", metadata.AttributionLicense);
        Assert.Equal(["lead", "section:History", "section:Legacy"], chapters.Select(chapter => chapter.ChapterId));
        Assert.All(http.Requests, request => Assert.StartsWith("/wiki/", request.AbsolutePath));
        Assert.DoesNotContain(http.Requests, request => request.AbsolutePath.StartsWith("/w/", StringComparison.Ordinal));

        var history = await source.GetChapterAsync(chapters[1], CancellationToken.None);
        Assert.Contains("History section content", history.Html);
        Assert.Contains("Nested section content", history.Html);
        Assert.DoesNotContain("Reference material", history.Html);
        Assert.DoesNotContain("Navigation box", history.Html);
        Assert.DoesNotContain("[1]", history.Html);
        Assert.DoesNotContain("edit", history.Html);
    }

    [Fact]
    public void Handles_only_allowlisted_wikipedia_article_pages()
    {
        var source = new WikipediaSource(new FixtureWikipediaHttpClient());

        Assert.True(source.CanHandle(new Uri("https://www.wikipedia.org/wiki/Sample_Article")));
        Assert.False(source.CanHandle(new Uri("https://en.wikipedia.org/w/api.php?action=parse")));
        Assert.False(source.CanHandle(new Uri("https://en.wiktionary.org/wiki/Sample_Article")));
    }

    private sealed class FixtureWikipediaHttpClient : ISourceHttpClient
    {
        public List<Uri> Requests { get; } = [];

        public Task<string> GetStringAsync(Uri url, CancellationToken cancellationToken)
        {
            Requests.Add(url);
            return Task.FromResult(FixtureFile.Read("wikipedia-article.html"));
        }
    }
}
