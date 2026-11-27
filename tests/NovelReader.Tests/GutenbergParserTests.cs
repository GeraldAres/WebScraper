using NovelReader.Server.Scraping.Gutenberg;
using NovelReader.Tests.Support;

namespace NovelReader.Tests;

public sealed class GutenbergParserTests
{
    [Fact]
    public void Extracts_book_id_from_common_url_shapes()
    {
        Assert.True(GutenbergParser.TryGetBookId(new Uri("https://www.gutenberg.org/ebooks/84"), out var id));
        Assert.Equal("84", id);
        Assert.True(GutenbergParser.TryGetBookId(new Uri("https://www.gutenberg.org/files/84/84-h/84-h.htm"), out id));
        Assert.Equal("84", id);
    }

    [Fact]
    public void Parses_metadata_from_ebook_page_fixture()
    {
        var html = FixtureFile.Read("gutenberg-ebook-84.html");
        var meta = GutenbergParser.ParseMetadata(html, new Uri("https://www.gutenberg.org/ebooks/84"), "84");
        Assert.Equal("Frankenstein; Or, The Modern Prometheus", meta.Title);
        Assert.Contains("Shelley", meta.Author);
        Assert.Equal("https://www.gutenberg.org/cache/epub/84/pg84.cover.medium.jpg", meta.CoverUrl);
        Assert.Equal("gutenberg", meta.SourceName);
    }

    [Fact]
    public void Splits_html_chapters_and_strips_license()
    {
        var html = FixtureFile.Read("gutenberg-84.html");
        var chapters = GutenbergParser.ParseChapters(html, "84", "https://www.gutenberg.org/ebooks/84.html.images");
        Assert.Equal(3, chapters.Count);
        Assert.Equal("Letter 1", chapters[0].Title);
        Assert.Equal("Chapter 1", chapters[1].Title);
        Assert.Equal("Chapter 2", chapters[2].Title);
        Assert.DoesNotContain("PROJECT GUTENBERG", string.Join('\n', chapters.Select(c => c.Html)), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Genevese", chapters[1].Html);
    }

    [Fact]
    public void Splits_plain_text_chapters_and_strips_license()
    {
        var text = FixtureFile.Read("gutenberg-84.txt");
        var chapters = GutenbergParser.ParseChapters(text, "84", "https://www.gutenberg.org/ebooks/84.txt.utf-8");
        Assert.Equal(3, chapters.Count);
        Assert.Equal("Letter 1", chapters[0].Title);
        Assert.DoesNotContain("Full license", chapters[^1].Html, StringComparison.OrdinalIgnoreCase);
    }
}
