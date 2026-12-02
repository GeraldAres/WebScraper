using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Server.Scraping;
using NovelReader.Shared.Contracts;
using NovelReader.Tests.Support;

namespace NovelReader.Tests;

public sealed class GenericArticleSourceTests
{
    [Fact]
    public async Task Uses_configured_selectors_and_sanitizes_same_host_chapters()
    {
        var http = new MapSourceHttpClient(new Dictionary<string, string>
        {
            ["https://reader.example/book"] = FixtureFile.Read("generic-book.html"),
            ["https://reader.example/chapter/1"] = FixtureFile.Read("generic-chapter.html")
        });
        var source = CreateSource(http, "reader.example");
        var url = new Uri("https://reader.example/book");

        Assert.True(source.CanHandle(url));
        var metadata = await source.GetMetadataAsync(url, CancellationToken.None);
        var chapters = await source.GetChapterListAsync(url, CancellationToken.None);
        var content = await source.GetChapterAsync(chapters[0], CancellationToken.None);

        Assert.Equal("Fixture Book", metadata.Title);
        var chapter = Assert.Single(chapters);
        Assert.Equal("First Chapter", chapter.Title);
        Assert.Contains("Readable chapter text", content.Html);
        Assert.DoesNotContain("onclick", content.Html);
        Assert.DoesNotContain("unsafe()", content.Html);
        Assert.DoesNotContain("<img", content.Html);
    }

    [Fact]
    public async Task Requires_a_configured_allowed_host_and_rejects_foreign_chapter_urls()
    {
        var http = new MapSourceHttpClient(new Dictionary<string, string>());
        var disabled = CreateSource(http, siteHost: null);
        Assert.False(disabled.CanHandle(new Uri("https://reader.example/book")));

        var missingPermission = CreateSource(http, "reader.example", permissionNote: "");
        Assert.False(missingPermission.CanHandle(new Uri("https://reader.example/book")));

        var notAllowlisted = CreateSource(http, "reader.example", allowedHosts: ["other.example"]);
        Assert.False(notAllowlisted.CanHandle(new Uri("https://reader.example/book")));

        var source = CreateSource(http, "reader.example");
        await Assert.ThrowsAsync<SourceFetchException>(() => source.GetChapterAsync(new ChapterRef
        {
            SourceName = "generic",
            NovelId = "book",
            ChapterId = "chapter",
            Title = "Foreign",
            ContentUrl = "https://outside.example/chapter",
            Index = 0
        }, CancellationToken.None));
        Assert.Empty(http.Requests);
    }

    private static GenericArticleSource CreateSource(
        MapSourceHttpClient http,
        string? siteHost,
        string[]? allowedHosts = null,
        string permissionNote = "Written permission for automated personal use is on file.")
    {
        var sites = siteHost is null
            ? []
            : new List<GenericArticleSiteOptions>
            {
                new()
                {
                    Host = siteHost,
                    TitleSelector = ".book-title",
                    ChapterListSelector = ".chapters",
                    ContentSelector = "main.article",
                    PermissionNote = permissionNote
                }
            };
        return new GenericArticleSource(
            http,
            Options.Create(new GenericArticleSourceOptions { Sites = sites }),
            Options.Create(new ScrapingOptions { AllowedHosts = allowedHosts ?? ["reader.example"] }));
    }
}
