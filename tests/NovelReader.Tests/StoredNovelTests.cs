using NovelReader.Client.Data;
using NovelReader.Client.Models;
using NovelReader.Shared.Contracts;

namespace NovelReader.Tests;

public sealed class StoredNovelTests
{
    [Fact]
    public void Cloud_chapter_mapping_preserves_source_id_instead_of_using_index()
    {
        var stored = StoredChapter.FromCloud(new CloudChapter
        {
            NovelId = Guid.NewGuid().ToString(),
            ChapterIndex = 12,
            SourceChapterId = "chapter-thirteen",
            Title = "A chapter",
            Content = "<p>Body</p>"
        }, "demo:lantern");

        Assert.Equal("demo:lantern", stored.NovelId);
        Assert.Equal("chapter-thirteen", stored.ChapterId);
        Assert.Equal(12, stored.Index);
        Assert.Equal("<p>Body</p>", stored.Html);
    }

    [Fact]
    public void Cloud_chapter_mapping_falls_back_to_index_when_source_id_is_missing()
    {
        var stored = StoredChapter.FromCloud(new CloudChapter
        {
            NovelId = Guid.NewGuid().ToString(),
            ChapterIndex = 3,
            SourceChapterId = "",
            Title = "A chapter",
            Content = "<p>Body</p>"
        }, "demo:lantern");

        Assert.Equal("3", stored.ChapterId);
    }

    [Fact]
    public void Reading_progress_tracks_last_read_chapter_not_download_count()
    {
        var novel = new StoredNovel
        {
            Id = "gutenberg:84",
            SourceName = "gutenberg",
            SourceId = "84",
            Title = "Frankenstein",
            SourceUrl = "https://www.gutenberg.org/ebooks/84",
            ChapterCount = 4,
            DownloadedCount = 4,
            LastReadIndex = 1
        };

        Assert.Equal(0.5, novel.Progress);
    }

    [Fact]
    public void New_novel_has_zero_reading_progress_even_if_chapters_are_saved()
    {
        var novel = new StoredNovel
        {
            Id = "gutenberg:84",
            SourceName = "gutenberg",
            SourceId = "84",
            Title = "Frankenstein",
            SourceUrl = "https://www.gutenberg.org/ebooks/84",
            ChapterCount = 4,
            DownloadedCount = 4
        };

        Assert.Equal(0, novel.Progress);
    }

    [Fact]
    public void Preserves_article_attribution_when_converting_resolved_novels_to_storage()
    {
        var resolved = new ResolveNovelResponse
        {
            Metadata = new NovelMetadata
            {
                SourceName = "wikipedia",
                SourceId = "article-id",
                Title = "Sample Article",
                SourceUrl = "https://en.wikipedia.org/wiki/Sample_Article",
                AttributionTitle = "Sample Article",
                AttributionUrl = "https://en.wikipedia.org/wiki/Sample_Article",
                AttributionLicense = "CC BY-SA 4.0"
            },
            Chapters = []
        };

        var stored = StoredNovel.FromResolved(resolved, 1);
        var reloaded = stored.ToResolved();

        Assert.Equal("Sample Article", reloaded.Metadata.AttributionTitle);
        Assert.Equal("https://en.wikipedia.org/wiki/Sample_Article", reloaded.Metadata.AttributionUrl);
        Assert.Equal("CC BY-SA 4.0", reloaded.Metadata.AttributionLicense);
    }
}
