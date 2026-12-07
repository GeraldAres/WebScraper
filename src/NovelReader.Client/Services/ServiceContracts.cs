using NovelReader.Client.Data;
using NovelReader.Client.Downloads;
using NovelReader.Client.Models;
using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Services;

public interface IAuthService
{
    bool IsConfigured { get; }
    bool IsSignedIn { get; }
    string? Email { get; }
    string? DisplayName { get; }
    event Action? Changed;
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SignUpAsync(string email, string password, string displayName, CancellationToken cancellationToken = default);
    Task SignInAsync(string email, string password, CancellationToken cancellationToken = default);
    Task SignOutAsync(CancellationToken cancellationToken = default);
}

public interface IOfflineStore
{
    Task InitializeAsync();
    Task<IReadOnlyList<StoredNovel>> GetAllNovelsAsync();
    Task<StoredNovel?> GetNovelAsync(string id);
    Task<IReadOnlyList<StoredChapter>> GetChaptersForNovelAsync(string novelId);
    Task PutNovelAsync(StoredNovel novel);
    Task PutImportedNovelAsync(StoredNovel novel, IReadOnlyList<StoredChapter> chapters);
    Task PutChapterAsync(StoredChapter chapter);
    Task<IReadOnlyList<string>> GetImagePageUrlsAsync(string novelId, string chapterId);
    Task RevokeImagePageUrlsAsync(IReadOnlyList<string> urls);
    Task<IReadOnlyList<StoredJob>> GetJobsForNovelAsync(string novelId);
    Task PutJobAsync(StoredJob job);
    Task<BrowserStorageInfo> GetStorageInfoAsync();
    Task DeleteNovelAsync(string id);
    Task EnqueueSyncActionAsync(PendingSyncAction action);
    Task<IReadOnlyList<PendingSyncAction>> GetPendingSyncActionsAsync();
    Task DeletePendingSyncActionAsync(string id);
}

public sealed class PendingSyncAction
{
    public required string Id { get; set; }
    public required string Kind { get; set; }
    public required string CloudId { get; set; }
    public string? OwnerId { get; set; }
    public string? NovelCloudId { get; set; }
    public int? ChapterIndex { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedUtc { get; set; }
}

public interface ICloudLibraryService
{
    Task<IReadOnlyList<CloudNovel>> GetNovelsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CloudChapter>> GetChaptersAsync(string novelId, CancellationToken cancellationToken = default);
    Task<CloudNovel> UpsertNovelAsync(StoredNovel novel, CancellationToken cancellationToken = default);
    Task UpsertChaptersAsync(StoredNovel novel, IReadOnlyList<StoredChapter> savedChapters, CancellationToken cancellationToken = default);
    Task UpdateNovelAsync(string cloudId, string title, string? author, CancellationToken cancellationToken = default);
    Task DeleteNovelAsync(string cloudId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CloudProgress>> GetProgressAsync(CancellationToken cancellationToken = default);
    Task UpsertProgressAsync(string cloudId, int chapterIndex, double scrollPosition, DateTimeOffset updatedAt, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CloudBookmark>> GetBookmarksAsync(string cloudId, CancellationToken cancellationToken = default);
    Task<CloudBookmark> AddBookmarkAsync(string cloudId, int chapterIndex, string note, CancellationToken cancellationToken = default);
    Task UpdateBookmarkAsync(string bookmarkId, string note, CancellationToken cancellationToken = default);
    Task DeleteBookmarkAsync(string bookmarkId, CancellationToken cancellationToken = default);
}

public interface ISyncService
{
    string Status { get; }
    string? ErrorMessage { get; }
    event Action? Changed;
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SyncAsync(CancellationToken cancellationToken = default);
    Task DeleteNovelAsync(StoredNovel novel, CancellationToken cancellationToken = default);
    Task UpdateNovelAsync(StoredNovel novel, CancellationToken cancellationToken = default);
}

public interface IDownloadService
{
    Task<DownloadJobResult> DownloadAsync(
        ResolveNovelResponse novel,
        IReadOnlyList<ChapterRef> chapters,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken);
}

public interface IThemeService
{
    ThemePreference Preference { get; }
    event Action? Changed;
    Task InitializeAsync();
    Task SetAsync(ThemePreference preference);
}

public interface IToastService
{
    string? Message { get; }
    event Action? Changed;
    void Show(string message);
    void Clear();
}
