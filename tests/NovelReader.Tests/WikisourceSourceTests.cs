using NovelReader.Server.Scraping;
using NovelReader.Server.Scraping.Wikisource;
using NovelReader.Shared.Contracts;
using NovelReader.Tests.Support;

namespace NovelReader.Tests;

public sealed class WikisourceSourceTests
{
    [Fact]
    public async Task Reads_metadata_and_subpage_chapters_from_saved_html()
    {
        var http = new FixtureWikisourceHttpClient();
        var source = new WikisourceSource(http);
        var url = new Uri("https://en.wikisource.org/wiki/Sample_Work");

        Assert.True(source.CanHandle(url));
        var metadata = await source.GetMetadataAsync(url, CancellationToken.None);
        var chapters = await source.GetChapterListAsync(url, CancellationToken.None);

        Assert.Equal("Sample Work", metadata.SourceId);
        Assert.Equal("Example Author", metadata.Author);
        Assert.Equal("https://upload.wikimedia.org/example.jpg", metadata.CoverUrl);
        Assert.Equal(["Sample Work/Chapter 1", "Sample Work/Chapter 2"], chapters.Select(c => c.ChapterId));
        Assert.All(http.Requests, request => Assert.StartsWith("/wiki/", request.AbsolutePath));
        Assert.DoesNotContain(http.Requests, request => request.AbsolutePath.StartsWith("/w/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Uses_toc_sections_when_the_article_has_no_subpage_links()
    {
        var http = new FixtureWikisourceHttpClient();
        var source = new WikisourceSource(http);
        var url = new Uri("https://en.wikisource.org/wiki/Sample_Recipe");

        var chapters = await source.GetChapterListAsync(url, CancellationToken.None);

        Assert.Equal(["section:First_part", "section:Second_part"], chapters.Select(chapter => chapter.ChapterId));
        Assert.Equal(["First part", "Second part"], chapters.Select(chapter => chapter.Title));

        var section = await source.GetChapterAsync(chapters[0], CancellationToken.None);
        Assert.Contains("First part content", section.Html);
        Assert.DoesNotContain("Second part content", section.Html);
    }

    [Fact]
    public async Task Sanitizes_subpage_navigation_references_and_active_markup()
    {
        var source = new WikisourceSource(new FixtureWikisourceHttpClient());
        var content = await source.GetChapterAsync(new ChapterRef
        {
            SourceName = "wikisource",
            NovelId = "Sample Work",
            ChapterId = "Sample Work/Chapter 1",
            Title = "Chapter 1",
            ContentUrl = "https://en.wikisource.org/wiki/Sample_Work/Chapter_1",
            Index = 0
        }, CancellationToken.None);

        Assert.Contains("Chapter text", content.Html);
        Assert.Contains("<strong>emphasis</strong>", content.Html);
        Assert.DoesNotContain("Navigation", content.Html);
        Assert.DoesNotContain("References", content.Html);
        Assert.DoesNotContain("<script", content.Html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("action=edit", content.Html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Does_not_handle_non_wikisource_or_disallowed_endpoint_urls()
    {
        var source = new WikisourceSource(new FixtureWikisourceHttpClient());

        Assert.False(source.CanHandle(new Uri("https://en.wikipedia.org/wiki/Sample_Work")));
        Assert.False(source.CanHandle(new Uri("https://en.wikisource.org/wiki/")));
        Assert.False(source.CanHandle(new Uri("https://en.wikisource.org/w/index.php?title=Sample_Work")));
    }

    private sealed class FixtureWikisourceHttpClient : ISourceHttpClient
    {
        public List<Uri> Requests { get; } = [];

        public Task<string> GetStringAsync(Uri url, CancellationToken cancellationToken)
        {
            Requests.Add(url);
            var title = Uri.UnescapeDataString(url.AbsolutePath["/wiki/".Length..]).Replace('_', ' ');
            var fixtureName = title switch
            {
                "Sample Work" => "wikisource-index.html",
                "Sample Work/Chapter 1" => "wikisource-chapter.html",
                "Sample Recipe" => "wikisource-sections.html",
                _ => throw new InvalidOperationException($"Unexpected fixture URL: {url}")
            };
            return Task.FromResult(FixtureFile.Read(fixtureName));
        }
    }
}
