using NovelReader.Client.Downloads;
using NovelReader.Shared.Contracts;

namespace NovelReader.Tests;

public sealed class DownloadJobRunnerTests
{
    [Fact]
    public void Validates_and_slices_one_based_ranges()
    {
        var chapters = CreateChapters(5);
        Assert.Equal("Range start must be less than or equal to range end.", DownloadJobRunner.ValidateRange(3, 1, 5));
        Assert.Equal("Range end cannot exceed 5.", DownloadJobRunner.ValidateRange(1, 9, 5));
        var slice = DownloadJobRunner.Slice(chapters, 2, 4);
        Assert.Equal(["2", "3", "4"], slice.Select(c => c.ChapterId).ToArray());
    }

    [Fact]
    public void Backoff_grows_exponentially()
    {
        Assert.Equal(500, DownloadJobRunner.BackoffDelay(1).TotalMilliseconds);
        Assert.Equal(1000, DownloadJobRunner.BackoffDelay(2).TotalMilliseconds);
        Assert.Equal(2000, DownloadJobRunner.BackoffDelay(3).TotalMilliseconds);
    }

    [Fact]
    public async Task Retries_then_saves_a_chapter()
    {
        var attempts = 0;
        var runner = new DownloadJobRunner();
        var saved = new List<string>();
        var result = await runner.RunAsync(
            CreateChapters(1),
            (chapter, _) =>
            {
                attempts++;
                if (attempts < 3)
                {
                    throw new InvalidOperationException("temporary");
                }

                return Task.FromResult(Content(chapter));
            },
            (content, _) =>
            {
                saved.Add(content.Chapter.ChapterId);
                return Task.CompletedTask;
            },
            progress: null,
            CancellationToken.None);

        Assert.Equal(3, attempts);
        Assert.Equal(1, result.Completed);
        Assert.Empty(result.Skipped);
        Assert.Equal(["1"], saved);
    }

    [Fact]
    public async Task Skips_after_three_failures_and_continues()
    {
        var runner = new DownloadJobRunner();
        var result = await runner.RunAsync(
            CreateChapters(2),
            (chapter, _) => chapter.ChapterId == "1"
                ? throw new InvalidOperationException("boom")
                : Task.FromResult(Content(chapter)),
            (_, _) => Task.CompletedTask,
            progress: null,
            CancellationToken.None);

        Assert.Equal(1, result.Completed);
        Assert.Single(result.Skipped);
        Assert.Equal("1", result.Skipped[0].Chapter.ChapterId);
    }

    [Fact]
    public async Task Retry_skipped_reruns_the_skipped_chapter()
    {
        var runner = new DownloadJobRunner();
        var attempts = 0;

        var first = await runner.RunAsync(
            CreateChapters(1),
            (_, _) =>
            {
                attempts++;
                throw new InvalidOperationException("temporary");
            },
            (_, _) => Task.CompletedTask,
            progress: null,
            CancellationToken.None);

        Assert.Single(first.Skipped);
        Assert.Equal(3, attempts);

        attempts = 0;
        var retry = await runner.RunAsync(
            first.Skipped.Select(s => s.Chapter).ToList(),
            (chapter, _) =>
            {
                attempts++;
                return Task.FromResult(Content(chapter));
            },
            (_, _) => Task.CompletedTask,
            progress: null,
            CancellationToken.None);

        Assert.Equal(1, retry.Completed);
        Assert.Empty(retry.Skipped);
        Assert.Equal(1, attempts);
    }

    private static List<ChapterRef> CreateChapters(int count) =>
        Enumerable.Range(1, count).Select(i => new ChapterRef
        {
            SourceName = "gutenberg",
            NovelId = "84",
            ChapterId = i.ToString(),
            Title = $"Chapter {i}",
            Index = i - 1
        }).ToList();

    private static ChapterContent Content(ChapterRef chapter) => new()
    {
        Chapter = chapter,
        Html = "<p>ok</p>"
    };
}
