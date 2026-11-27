using Microsoft.JSInterop;
using NovelReader.Client.Data;

namespace NovelReader.Client.Services;

public sealed class OfflineStore : IAsyncDisposable
{
    private readonly IJSRuntime _js;
    private IJSObjectReference? _module;
    private bool _initialized;

    public OfflineStore(IJSRuntime js)
    {
        _js = js;
    }

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _module = await _js.InvokeAsync<IJSObjectReference>("import", "./js/offline-db.js");
        await _module.InvokeVoidAsync("init");
        _initialized = true;
    }

    public async Task PutNovelAsync(StoredNovel novel)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("putNovel", novel);
    }

    public async Task<StoredNovel?> GetNovelAsync(string id)
    {
        await EnsureAsync();
        return await _module!.InvokeAsync<StoredNovel?>("getNovel", id);
    }

    public async Task<IReadOnlyList<StoredNovel>> GetAllNovelsAsync()
    {
        await EnsureAsync();
        var novels = await _module!.InvokeAsync<StoredNovel[]>("getAllNovels");
        return novels ?? [];
    }

    public async Task PutChapterAsync(StoredChapter chapter)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("putChapter", chapter);
    }

    public async Task<StoredChapter?> GetChapterAsync(string novelId, string chapterId)
    {
        await EnsureAsync();
        return await _module!.InvokeAsync<StoredChapter?>("getChapter", novelId, chapterId);
    }

    public async Task<IReadOnlyList<StoredChapter>> GetChaptersForNovelAsync(string novelId)
    {
        await EnsureAsync();
        var chapters = await _module!.InvokeAsync<StoredChapter[]>("getChaptersForNovel", novelId);
        return chapters ?? [];
    }

    public async Task PutJobAsync(StoredJob job)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("putJob", job);
    }

    public async Task<IReadOnlyList<StoredJob>> GetAllJobsAsync()
    {
        await EnsureAsync();
        var jobs = await _module!.InvokeAsync<StoredJob[]>("getAllJobs");
        return jobs ?? [];
    }

    public async Task<IReadOnlyList<StoredJob>> GetJobsForNovelAsync(string novelId)
    {
        await EnsureAsync();
        var jobs = await _module!.InvokeAsync<StoredJob[]>("getJobsForNovel", novelId);
        return jobs ?? [];
    }

    private async Task EnsureAsync()
    {
        if (!_initialized)
        {
            await InitializeAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}
