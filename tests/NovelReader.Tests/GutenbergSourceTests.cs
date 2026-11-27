using NovelReader.Server.Scraping.Gutenberg;
using NovelReader.Shared.Contracts;
using NovelReader.Tests.Support;

namespace NovelReader.Tests;

public sealed class GutenbergSourceTests
{
    [Fact]
    public async Task Resolves_metadata_and_chapters_from_fixtures()
    {
        var http = CreateHttp();
        var source = new GutenbergSource(http);
        var url = new Uri("https://www.gutenberg.org/ebooks/84");

        Assert.True(source.CanHandle(url));
        var meta = await source.GetMetadataAsync(url, CancellationToken.None);
        var chapters = await source.GetChapterListAsync(url, CancellationToken.None);

        Assert.Equal("84", meta.SourceId);
        Assert.Equal(3, chapters.Count);
        Assert.Contains(http.Requests, u => u.AbsolutePath == "/ebooks/84");
        Assert.Contains(http.Requests, u => u.AbsoluteUri.Contains("84.html.images", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Falls_back_to_plain_text_when_html_is_missing()
    {
        var http = new MapSourceHttpClient(new Dictionary<string, string>
        {
            ["https://www.gutenberg.org/ebooks/84.txt.utf-8"] = FixtureFile.Read("gutenberg-84.txt")
        });
        var source = new GutenbergSource(http);
        var chapters = await source.GetChapterListAsync(new Uri("https://www.gutenberg.org/ebooks/84"), CancellationToken.None);
        Assert.Equal(3, chapters.Count);
    }

    [Fact]
    public async Task Returns_sanitized_html_for_a_single_chapter()
    {
        var source = new GutenbergSource(CreateHttp());
        var content = await source.GetChapterAsync(new ChapterRef
        {
            SourceName = "gutenberg",
            NovelId = "84",
            ChapterId = "2",
            Title = "Chapter 1",
            ContentUrl = "https://www.gutenberg.org/ebooks/84.html.images",
            Index = 1
        }, CancellationToken.None);

        Assert.Contains("Genevese", content.Html);
        Assert.DoesNotContain("<script", content.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", content.Html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<strong>", content.Html);
    }

    [Fact]
    public void Ignores_non_gutenberg_urls()
    {
        var source = new GutenbergSource(CreateHttp());
        Assert.False(source.CanHandle(new Uri("https://en.wikisource.org/wiki/Frankenstein")));
    }

    private static MapSourceHttpClient CreateHttp() =>
        new(new Dictionary<string, string>
        {
            ["https://www.gutenberg.org/ebooks/84"] = FixtureFile.Read("gutenberg-ebook-84.html"),
            ["https://www.gutenberg.org/ebooks/84.html.images"] = FixtureFile.Read("gutenberg-84.html")
        });
}
