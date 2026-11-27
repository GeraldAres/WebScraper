using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Downloads;

public sealed class DownloadJobRunner
{
    public const int MaxAttempts = 3;

    public static TimeSpan BackoffDelay(int failedAttemptCount)
    {
        var exponent = Math.Max(0, failedAttemptCount - 1);
        return TimeSpan.FromMilliseconds(500 * Math.Pow(2, exponent));
    }

    public static string? ValidateRange(int start, int end, int chapterCount)
    {
        if (chapterCount <= 0)
        {
            return "This novel has no chapters.";
        }

        if (start < 1 || end < 1)
        {
            return "Chapter numbers must be 1 or greater.";
        }

        if (start > end)
        {
            return "Range start must be less than or equal to range end.";
        }

        if (end > chapterCount)
        {
            return $"Range end cannot exceed {chapterCount}.";
        }

        return null;
    }

    public static IReadOnlyList<ChapterRef> Slice(IReadOnlyList<ChapterRef> chapters, int start, int end)
    {
        var error = ValidateRange(start, end, chapters.Count);
        if (error is not null)
        {
            throw new ArgumentException(error);
        }

        return chapters.Skip(start - 1).Take(end - start + 1).ToList();
    }

    public async Task<DownloadJobResult> RunAsync(
        IReadOnlyList<ChapterRef> chapters,
        Func<ChapterRef, CancellationToken, Task<ChapterContent>> fetch,
        Func<ChapterContent, CancellationToken, Task> save,
        IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        var skipped = new List<SkippedChapterInfo>();
        var completed = 0;

        for (var i = 0; i < chapters.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var chapter = chapters[i];
            progress?.Report(new DownloadProgress(i + 1, chapters.Count, completed, skipped.Count, chapter.Title, false));

            Exception? lastError = null;
            var saved = false;
            for (var attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    var content = await fetch(chapter, cancellationToken);
                    await save(content, cancellationToken);
                    saved = true;
                    completed++;
                    break;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lastError = ex;
                    if (attempt < MaxAttempts)
                    {
                        await Task.Delay(BackoffDelay(attempt), cancellationToken);
                    }
                }
            }

            if (!saved)
            {
                skipped.Add(new SkippedChapterInfo(chapter, lastError?.Message ?? "Download failed."));
            }

            progress?.Report(new DownloadProgress(i + 1, chapters.Count, completed, skipped.Count, chapter.Title, true));
        }

        return new DownloadJobResult(completed, skipped);
    }
}

public sealed record DownloadProgress(
    int Current,
    int Total,
    int Completed,
    int Skipped,
    string ChapterTitle,
    bool ChapterFinished);

public sealed record DownloadJobResult(int Completed, IReadOnlyList<SkippedChapterInfo> Skipped);

public sealed record SkippedChapterInfo(ChapterRef Chapter, string Error);
