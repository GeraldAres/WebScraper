using NovelReader.Client.Data;
using NovelReader.Shared.Contracts;

namespace NovelReader.Tests;

public sealed class StoredNovelTests
{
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
