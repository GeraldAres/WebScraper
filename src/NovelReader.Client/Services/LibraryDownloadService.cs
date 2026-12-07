using NovelReader.Client.Data;
using NovelReader.Client.Downloads;
using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Services;

public sealed class LibraryDownloadService : IDownloadService
{
    private readonly OfflineStore _store;
    private readonly ChapterDownloadClient _client;
    private readonly DownloadJobRunner _runner;

    public LibraryDownloadService(OfflineStore store, ChapterDownloadClient client, DownloadJobRunner runner)
    {
        _store = store;
        _client = client;
        _runner = runner;
    }

    public async Task<DownloadJobResult> DownloadAsync(
        ResolveNovelResponse novel,
        IReadOnlyList<ChapterRef> chapters,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken)
    {
        await _store.InitializeAsync();
        var novelId = StoredNovel.MakeId(novel.Metadata.SourceName, novel.Metadata.SourceId);
        var existing = await _store.GetNovelAsync(novelId);
        var stored = StoredNovel.FromResolved(novel, existing?.DownloadedCount ?? 0);
        if (existing is not null)
        {
            stored.AddedUtc = existing.AddedUtc;
            stored.DownloadedCount = existing.DownloadedCount;
            stored.LastReadIndex = existing.LastReadIndex;
            stored.CloudId = existing.CloudId;
            stored.CloudOwnerId = existing.CloudOwnerId;
            stored.UpdatedUtc = existing.UpdatedUtc;
            stored.ProgressUpdatedUtc = existing.ProgressUpdatedUtc;
        }

        await _store.PutNovelAsync(stored);

        var job = new StoredJob
        {
            Id = Guid.NewGuid().ToString("N"),
            NovelId = novelId,
            Status = "running",
            Total = chapters.Count,
            StartedUtc = DateTimeOffset.UtcNow
        };
        await _store.PutJobAsync(job);

        var result = await _runner.RunAsync(
            chapters,
            _client.FetchAsync,
            async (content, ct) =>
            {
                await _store.PutChapterAsync(new StoredChapter
                {
                    NovelId = novelId,
                    ChapterId = content.Chapter.ChapterId,
                    Title = content.Chapter.Title,
                    Index = content.Chapter.Index,
                    Html = content.Html
                });
            },
            progress,
            cancellationToken);

        var savedChapters = await _store.GetChaptersForNovelAsync(novelId);
        stored.DownloadedCount = savedChapters.Count;
        stored.UpdatedUtc = DateTimeOffset.UtcNow;
        await _store.PutNovelAsync(stored);

        job.Status = "completed";
        job.Completed = result.Completed;
        job.Failed = result.Skipped.Count;
        job.Skipped = result.Skipped.Select(s => new SkippedChapter
        {
            ChapterId = s.Chapter.ChapterId,
            Title = s.Chapter.Title,
            Error = s.Error
        }).ToList();
        job.FinishedUtc = DateTimeOffset.UtcNow;
        await _store.PutJobAsync(job);

        return result;
    }
}
