using Microsoft.JSInterop;
using System.Text.Json;
using NovelReader.Client.Data;
using NovelReader.Client.Models;
using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Services;

public sealed class CloudSyncService : ISyncService, IDisposable
{
    private readonly AuthService _auth;
    private readonly ICloudLibraryService _cloud;
    private readonly IOfflineStore _offline;
    private readonly NetworkStatusService _network;
    private readonly ILogger<CloudSyncService> _logger;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private bool _initialized;

    public CloudSyncService(
        AuthService auth,
        ICloudLibraryService cloud,
        IOfflineStore offline,
        NetworkStatusService network,
        ILogger<CloudSyncService> logger)
    {
        _auth = auth;
        _cloud = cloud;
        _offline = offline;
        _network = network;
        _logger = logger;
    }

    public string Status { get; private set; } = "offline";
    public string? ErrorMessage { get; private set; }
    public event Action? Changed;

    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (!_initialized)
        {
            _auth.Changed += OnStateChanged;
            _network.Changed += OnStateChanged;
            _initialized = true;
        }
        return SyncAsync(cancellationToken);
    }

    public async Task SyncAsync(CancellationToken cancellationToken = default)
    {
        if (!_auth.IsConfigured || !_auth.IsSignedIn)
        {
            SetStatus(_network.IsOnline ? "signed-out" : "offline", null);
            return;
        }
        if (!_network.IsOnline)
        {
            SetStatus("offline", null);
            return;
        }

        await _syncLock.WaitAsync(cancellationToken);
        try
        {
            SetStatus("syncing", null);
            await _auth.EnsureFreshSessionAsync(cancellationToken);
            if (!_auth.IsSignedIn)
            {
                SetStatus("signed-out", null);
                return;
            }
            await FlushPendingActionsAsync(cancellationToken);
            await MergeLibrariesAsync(cancellationToken);
            await MergeProgressAsync(cancellationToken);
            SetStatus("synced", null);
        }
        catch (OperationCanceledException)
        {
            SetStatus(_network.IsOnline ? "error" : "offline", "Sync was interrupted. Try again when you are ready.");
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or JSException or JsonException)
        {
            _logger.LogWarning(ex, "Cloud library sync failed.");
            SetStatus("error", ex.Message);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task DeleteNovelAsync(StoredNovel novel, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(novel.CloudId) && Guid.TryParse(novel.CloudId, out _))
        {
            var action = new PendingSyncAction
            {
                Id = Guid.NewGuid().ToString("N"),
                Kind = "delete-novel",
                CloudId = novel.CloudId,
                OwnerId = novel.CloudOwnerId,
                CreatedUtc = DateTimeOffset.UtcNow
            };
            await _offline.EnqueueSyncActionAsync(action);
        }

        await _offline.DeleteNovelAsync(novel.Id);
        await SyncAsync(cancellationToken);
    }

    public async Task UpdateNovelAsync(StoredNovel novel, CancellationToken cancellationToken = default)
    {
        novel.UpdatedUtc = DateTimeOffset.UtcNow;
        await _offline.PutNovelAsync(novel);
        await SyncAsync(cancellationToken);
    }

    private async Task FlushPendingActionsAsync(CancellationToken cancellationToken)
    {
        var actions = await _offline.GetPendingSyncActionsAsync();
        foreach (var action in actions.Where(item =>
                     item.OwnerId?.Equals(_auth.UserId, StringComparison.OrdinalIgnoreCase) == true)
                 .OrderBy(item => item.CreatedUtc))
        {
            switch (action.Kind)
            {
                case "delete-novel":
                    await _cloud.DeleteNovelAsync(action.CloudId, cancellationToken);
                    break;
                case "add-bookmark":
                    if (action.NovelCloudId is null || action.ChapterIndex is null)
                    {
                        throw new InvalidOperationException("A queued bookmark is missing its novel or chapter.");
                    }
                    await _cloud.AddBookmarkAsync(action.NovelCloudId, action.ChapterIndex.Value, action.Note ?? "", cancellationToken);
                    break;
                case "update-bookmark":
                    await _cloud.UpdateBookmarkAsync(action.CloudId, action.Note ?? "", cancellationToken);
                    break;
                case "delete-bookmark":
                    await _cloud.DeleteBookmarkAsync(action.CloudId, cancellationToken);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown queued cloud operation: {action.Kind}.");
            }
            await _offline.DeletePendingSyncActionAsync(action.Id);
        }
    }

    private async Task MergeLibrariesAsync(CancellationToken cancellationToken)
    {
        var cloudNovels = (await _cloud.GetNovelsAsync(cancellationToken)).ToList();
        var localNovels = (await _offline.GetAllNovelsAsync())
            .Where(item => string.IsNullOrWhiteSpace(item.CloudOwnerId)
                || item.CloudOwnerId.Equals(_auth.UserId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var local in localNovels)
        {
            var localChapters = await _offline.GetChaptersForNovelAsync(local.Id);
            if (local.IsLocalImport && localChapters.Any(chapter => chapter.ImagePageCount > 0))
            {
                _logger.LogInformation("Keeping image archive {NovelId} in IndexedDB because cloud rows store text chapters only.", local.Id);
                continue;
            }

            var cloud = cloudNovels.FirstOrDefault(item =>
                !string.IsNullOrWhiteSpace(local.CloudId)
                    ? item.Id.Equals(local.CloudId, StringComparison.OrdinalIgnoreCase)
                    : item.SourceName.Equals(local.SourceName, StringComparison.OrdinalIgnoreCase)
                      && item.SourceId.Equals(local.SourceId, StringComparison.Ordinal));

            if (cloud is not null)
            {
                local.CloudId = cloud.Id;
                local.CloudOwnerId = cloud.UserId;
            }

            var localUpdated = local.UpdatedUtc ?? local.AddedUtc;
            if (cloud is null || SyncConflictPolicy.ShouldPushLocal(localUpdated, cloud.UpdatedAt))
            {
                cloud = await _cloud.UpsertNovelAsync(local, cancellationToken);
                local.CloudId = cloud.Id;
                local.CloudOwnerId = _auth.UserId;
                local.UpdatedUtc = cloud.UpdatedAt;
                await _offline.PutNovelAsync(local);
                await _cloud.UpsertChaptersAsync(local, localChapters, cancellationToken);
            }
        }

        cloudNovels = (await _cloud.GetNovelsAsync(cancellationToken)).ToList();
        foreach (var cloudNovel in cloudNovels)
        {
            var local = localNovels.FirstOrDefault(item =>
                item.CloudId?.Equals(cloudNovel.Id, StringComparison.OrdinalIgnoreCase) == true)
                ?? localNovels.FirstOrDefault(item =>
                    item.SourceName.Equals(cloudNovel.SourceName, StringComparison.OrdinalIgnoreCase)
                    && item.SourceId.Equals(cloudNovel.SourceId, StringComparison.Ordinal));
            if (local is null)
            {
                local = CreateLocalNovel(cloudNovel);
                localNovels.Add(local);
            }

            var cloudChapters = await _cloud.GetChaptersAsync(cloudNovel.Id, cancellationToken);
            if (cloudNovel.UpdatedAt >= (local.UpdatedUtc ?? local.AddedUtc))
            {
                ApplyCloudMetadata(local, cloudNovel, cloudChapters);
            }
            else
            {
                local.CloudId = cloudNovel.Id;
                local.Chapters = cloudChapters.Select(ToChapterRef).ToList();
            }

            await _offline.PutNovelAsync(local);
            foreach (var chapter in cloudChapters.Where(item => !string.IsNullOrEmpty(item.Content)))
            {
                await _offline.PutChapterAsync(StoredChapter.FromCloud(chapter, local.Id));
            }
            local.DownloadedCount = (await _offline.GetChaptersForNovelAsync(local.Id)).Count;
            await _offline.PutNovelAsync(local);
        }
    }

    private async Task MergeProgressAsync(CancellationToken cancellationToken)
    {
        var cloudRows = await _cloud.GetProgressAsync(cancellationToken);
        var localNovels = (await _offline.GetAllNovelsAsync())
            .Where(item => string.IsNullOrWhiteSpace(item.CloudOwnerId)
                || item.CloudOwnerId.Equals(_auth.UserId, StringComparison.OrdinalIgnoreCase));
        var cloudByNovel = cloudRows.ToDictionary(item => item.NovelId, StringComparer.OrdinalIgnoreCase);

        foreach (var novel in localNovels.Where(item => !string.IsNullOrWhiteSpace(item.CloudId)))
        {
            cloudByNovel.TryGetValue(novel.CloudId!, out var cloud);
            var localTime = novel.ProgressUpdatedUtc ?? novel.UpdatedUtc ?? novel.AddedUtc;
            if (novel.LastReadIndex >= 0 && (cloud is null || localTime > cloud.UpdatedAt))
            {
                await _cloud.UpsertProgressAsync(novel.CloudId!, novel.LastReadIndex, novel.ProgressScrollPosition, localTime, cancellationToken);
            }
            else if (cloud is not null && cloud.UpdatedAt > localTime)
            {
                novel.LastReadIndex = cloud.ChapterIndex;
                novel.ProgressScrollPosition = cloud.ScrollPosition;
                novel.ProgressUpdatedUtc = cloud.UpdatedAt;
                await _offline.PutNovelAsync(novel);
            }
        }
    }

    private static StoredNovel CreateLocalNovel(CloudNovel cloud) => new()
    {
        Id = StoredNovel.MakeId(cloud.SourceName, cloud.SourceId),
        CloudId = cloud.Id,
        CloudOwnerId = cloud.UserId,
        SourceName = cloud.SourceName,
        SourceId = cloud.SourceId,
        SourceUrl = cloud.SourceUrl,
        Title = cloud.Title,
        Author = cloud.Author,
        CoverUrl = cloud.CoverUrl,
        IsLocalImport = cloud.IsLocalImport,
        AddedUtc = cloud.CreatedAt,
        UpdatedUtc = cloud.UpdatedAt
    };

    private static void ApplyCloudMetadata(StoredNovel local, CloudNovel cloud, IReadOnlyList<CloudChapter> chapters)
    {
        local.CloudId = cloud.Id;
        local.CloudOwnerId = cloud.UserId;
        local.SourceName = cloud.SourceName;
        local.SourceId = cloud.SourceId;
        local.SourceUrl = cloud.SourceUrl;
        local.Title = cloud.Title;
        local.Author = cloud.Author;
        local.CoverUrl = cloud.CoverUrl;
        local.IsLocalImport = cloud.IsLocalImport;
        local.AddedUtc = cloud.CreatedAt;
        local.UpdatedUtc = cloud.UpdatedAt;
        local.Chapters = chapters.Select(ToChapterRef).ToList();
        local.ChapterCount = local.Chapters.Count;
    }

    private static ChapterRef ToChapterRef(CloudChapter chapter) => new()
    {
        SourceName = string.IsNullOrWhiteSpace(chapter.SourceName) ? "local" : chapter.SourceName,
        NovelId = string.IsNullOrWhiteSpace(chapter.SourceNovelId) ? chapter.NovelId : chapter.SourceNovelId,
        ChapterId = string.IsNullOrWhiteSpace(chapter.SourceChapterId)
            ? chapter.ChapterIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : chapter.SourceChapterId,
        Title = chapter.Title,
        Index = chapter.ChapterIndex
    };

    private void OnStateChanged()
    {
        _ = SyncAsync();
    }

    private void SetStatus(string status, string? error)
    {
        Status = status;
        ErrorMessage = error;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        _auth.Changed -= OnStateChanged;
        _network.Changed -= OnStateChanged;
        _syncLock.Dispose();
    }
}
