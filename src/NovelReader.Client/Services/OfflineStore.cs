using Microsoft.JSInterop;
using NovelReader.Client.Data;
using NovelReader.Client.Models;
using System.Text.Json;

namespace NovelReader.Client.Services;

public sealed class OfflineStore : IOfflineStore, IAsyncDisposable
{
    private static readonly JsonSerializerOptions SessionJsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IJSRuntime _js;
    private IJSObjectReference? _module;
    private string? _initializedUserId;

    public OfflineStore(IJSRuntime js)
    {
        _js = js;
    }

    public async Task InitializeAsync()
    {
        var storedSession = await _js.InvokeAsync<string?>("novelReader.account.getSession");
        SupabaseSession? session;
        try
        {
            session = string.IsNullOrWhiteSpace(storedSession)
                ? null
                : JsonSerializer.Deserialize<SupabaseSession>(storedSession, SessionJsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("The saved account session is invalid. Sign in again before opening offline storage.", ex);
        }

        if (session is null || !SupabaseSessionPolicy.IsValid(session)
            || !Guid.TryParse(session.User.Id, out var ownerId))
        {
            throw new InvalidOperationException("Sign in before opening offline library storage.");
        }

        var normalizedUserId = ownerId.ToString();
        if (_initializedUserId == normalizedUserId)
        {
            return;
        }

        _module ??= await _js.InvokeAsync<IJSObjectReference>("import", "./js/offline-db.js");
        await _module.InvokeVoidAsync("init", normalizedUserId);
        _initializedUserId = normalizedUserId;
    }

    public async Task PutNovelAsync(StoredNovel novel)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("putNovel", novel);
    }

    public async Task PutImportedNovelAsync(StoredNovel novel, IReadOnlyList<StoredChapter> chapters)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("putImportedNovel", novel, chapters);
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

    public async Task EnqueueSyncActionAsync(PendingSyncAction action)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("enqueueSyncAction", action);
    }

    public async Task<IReadOnlyList<PendingSyncAction>> GetPendingSyncActionsAsync()
    {
        await EnsureAsync();
        var actions = await _module!.InvokeAsync<PendingSyncAction[]>("getPendingSyncActions");
        return actions ?? [];
    }

    public async Task DeletePendingSyncActionAsync(string id)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("deletePendingSyncAction", id);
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

    public async Task<IReadOnlyList<string>> GetImagePageUrlsAsync(string novelId, string chapterId)
    {
        await EnsureAsync();
        var urls = await _module!.InvokeAsync<string[]>("getImagePageUrls", novelId, chapterId);
        return urls ?? [];
    }

    public async Task RevokeImagePageUrlsAsync(IReadOnlyList<string> urls)
    {
        if (urls.Count == 0)
        {
            return;
        }

        await EnsureAsync();
        await _module!.InvokeVoidAsync("revokeImagePageUrls", urls);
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

    public async Task DeleteNovelAsync(string id)
    {
        await EnsureAsync();
        await _module!.InvokeVoidAsync("deleteNovel", id);
    }

    public async Task<BrowserStorageInfo> GetStorageInfoAsync()
    {
        await EnsureAsync();
        return await _module!.InvokeAsync<BrowserStorageInfo>("getStorageInfo");
    }

    private async Task EnsureAsync()
    {
        await InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }

}

public sealed class BrowserStorageInfo
{
    public long? Usage { get; set; }
    public long? Quota { get; set; }
    public bool Persistent { get; set; }
}
