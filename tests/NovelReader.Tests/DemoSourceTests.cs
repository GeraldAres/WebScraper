using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Server.Scraping;
using NovelReader.Shared.Contracts;

namespace NovelReader.Tests;

public sealed class DemoSourceTests
{
    [Theory]
    [InlineData("lantern")]
    [InlineData("orchard")]
    public async Task Resolves_each_fixture_novel_with_thirty_chapters(string novelId)
    {
        var source = CreateSource();
        var url = new Uri($"https://demo.local/novels/{novelId}");

        Assert.True(source.CanHandle(url));
        var metadata = await source.GetMetadataAsync(url, CancellationToken.None);
        var chapters = await source.GetChapterListAsync(url, CancellationToken.None);

        Assert.Equal(novelId, metadata.SourceId);
        Assert.Equal(30, chapters.Count);
    }

    [Fact]
    public async Task Fixture_failures_exercise_retry_and_retry_skipped_paths()
    {
        var source = CreateSource();
        var chapters = await source.GetChapterListAsync(
            new Uri("https://demo.local/novels/lantern"),
            CancellationToken.None);
        var retryChapter = chapters.Single(chapter => chapter.ChapterId == "4");
        var skippedChapter = chapters.Single(chapter => chapter.ChapterId == "14");

        await Assert.ThrowsAsync<SourceFetchException>(() => source.GetChapterAsync(retryChapter, CancellationToken.None));
        var retried = await source.GetChapterAsync(retryChapter, CancellationToken.None);
        Assert.Contains("succeeds on retry", retried.Html);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await Assert.ThrowsAsync<SourceFetchException>(() => source.GetChapterAsync(skippedChapter, CancellationToken.None));
        }

        var retriedSkipped = await source.GetChapterAsync(skippedChapter, CancellationToken.None);
        Assert.Contains("retry-skipped", retriedSkipped.Html);
    }

    private static DemoSource CreateSource() => new(new HostRateLimiter(Options.Create(new ScrapingOptions
    {
        PerHostDelayMs = 0,
        JitterMs = 0
    })));
}
