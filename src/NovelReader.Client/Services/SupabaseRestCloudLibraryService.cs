using System.Net.Http.Json;
using System.Text.Json;
using NovelReader.Client.Data;
using NovelReader.Client.Models;

namespace NovelReader.Client.Services;

public sealed class SupabaseRestCloudLibraryService : ICloudLibraryService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly AuthService _auth;

    public SupabaseRestCloudLibraryService(AuthService auth)
    {
        _auth = auth;
    }

    public async Task<IReadOnlyList<CloudNovel>> GetNovelsAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Get, $"rest/v1/novels?select=*&{SupabaseUserScope.UserFilter(userId)}&order=updated_at.desc");
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<CloudNovel>>(JsonOptions, cancellationToken) ?? [];
    }

    public async Task<IReadOnlyList<CloudChapter>> GetChaptersAsync(string novelId, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Get, $"rest/v1/chapters?select=*&novel_id=eq.{Escape(novelId)}&{SupabaseUserScope.UserFilter(userId)}&order=chapter_index.asc");
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<CloudChapter>>(JsonOptions, cancellationToken) ?? [];
    }

    public async Task<CloudNovel> UpsertNovelAsync(StoredNovel novel, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var cloudId = Guid.TryParse(novel.CloudId, out var existingId) ? existingId : Guid.NewGuid();
        var payload = new CloudNovel
        {
            Id = cloudId.ToString(),
            UserId = userId,
            Title = novel.Title,
            Author = novel.Author,
            CoverUrl = novel.CoverUrl,
            SourceName = novel.SourceName,
            SourceId = novel.SourceId,
            SourceUrl = novel.SourceUrl,
            IsLocalImport = novel.IsLocalImport,
            CreatedAt = novel.AddedUtc,
            UpdatedAt = novel.UpdatedUtc ?? DateTimeOffset.UtcNow
        };
        novel.CloudOwnerId = userId;
        using var request = CreateRequest(HttpMethod.Post, "rest/v1/novels?on_conflict=id");
        request.Headers.Add("Prefer", "resolution=merge-duplicates,return=representation");
        request.Content = JsonContent.Create(new[] { payload }, options: JsonOptions);
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
        var rows = await response.Content.ReadFromJsonAsync<List<CloudNovel>>(JsonOptions, cancellationToken);
        return rows?.FirstOrDefault() ?? payload;
    }

    public async Task UpsertChaptersAsync(
        StoredNovel novel,
        IReadOnlyList<StoredChapter> savedChapters,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(novel.CloudId, out var cloudId))
        {
            throw new InvalidOperationException("Save the novel to your cloud library before syncing chapters.");
        }

        var userId = RequireUserId();
        var savedByIndex = savedChapters.ToDictionary(chapter => chapter.Index);
        var rows = novel.Chapters
            .Select(chapter => new CloudChapter
            {
                NovelId = cloudId.ToString(),
                UserId = userId,
                ChapterIndex = chapter.Index,
                SourceName = chapter.SourceName,
                SourceNovelId = chapter.NovelId,
                SourceChapterId = chapter.ChapterId,
                Title = chapter.Title,
                Content = savedByIndex.TryGetValue(chapter.Index, out var saved) ? saved.Html : ""
            })
            .ToArray();
        if (rows.Length == 0)
        {
            return;
        }

        foreach (var batch in rows.Chunk(10))
        {
            using var request = CreateRequest(HttpMethod.Post, "rest/v1/chapters?on_conflict=novel_id,chapter_index");
            request.Headers.Add("Prefer", "resolution=merge-duplicates,return=minimal");
            request.Content = JsonContent.Create(batch, options: JsonOptions);
            using var response = await _auth.SendAsync(request, cancellationToken);
            await AuthService.EnsureSuccessAsync(response, cancellationToken);
        }
    }

    public async Task UpdateNovelAsync(string cloudId, string title, string? author, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Patch, $"rest/v1/novels?id=eq.{Escape(cloudId)}&{SupabaseUserScope.UserFilter(userId)}");
        request.Content = JsonContent.Create(new { title, author, updated_at = DateTimeOffset.UtcNow }, options: JsonOptions);
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DeleteNovelAsync(string cloudId, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Delete, $"rest/v1/novels?id=eq.{Escape(cloudId)}&{SupabaseUserScope.UserFilter(userId)}");
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<CloudProgress>> GetProgressAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Get, $"rest/v1/reading_progress?select=*&{SupabaseUserScope.UserFilter(userId)}");
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<CloudProgress>>(JsonOptions, cancellationToken) ?? [];
    }

    public async Task UpsertProgressAsync(string cloudId, int chapterIndex, double scrollPosition, DateTimeOffset updatedAt, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Post, "rest/v1/reading_progress?on_conflict=user_id,novel_id");
        request.Headers.Add("Prefer", "resolution=merge-duplicates,return=minimal");
        request.Content = JsonContent.Create(new[]
        {
            new CloudProgress
            {
                UserId = userId,
                NovelId = cloudId,
                ChapterIndex = Math.Max(0, chapterIndex),
                ScrollPosition = Math.Max(0, scrollPosition),
                UpdatedAt = updatedAt
            }
        }, options: JsonOptions);
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<IReadOnlyList<CloudBookmark>> GetBookmarksAsync(string cloudId, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Get, $"rest/v1/bookmarks?select=*&novel_id=eq.{Escape(cloudId)}&{SupabaseUserScope.UserFilter(userId)}&order=created_at.desc");
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<CloudBookmark>>(JsonOptions, cancellationToken) ?? [];
    }

    public async Task<CloudBookmark> AddBookmarkAsync(string cloudId, int chapterIndex, string note, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Post, "rest/v1/bookmarks");
        request.Headers.Add("Prefer", "return=representation");
        request.Content = JsonContent.Create(new[]
        {
            new CloudBookmark
            {
                UserId = userId,
                NovelId = cloudId,
                ChapterIndex = chapterIndex,
                Note = note
            }
        }, options: JsonOptions);
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
        var rows = await response.Content.ReadFromJsonAsync<List<CloudBookmark>>(JsonOptions, cancellationToken);
        return rows?.FirstOrDefault() ?? throw new InvalidOperationException("The bookmark was not saved.");
    }

    public async Task UpdateBookmarkAsync(string bookmarkId, string note, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Patch, $"rest/v1/bookmarks?id=eq.{Escape(bookmarkId)}&{SupabaseUserScope.UserFilter(userId)}");
        request.Content = JsonContent.Create(new { note }, options: JsonOptions);
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task DeleteBookmarkAsync(string bookmarkId, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        using var request = CreateRequest(HttpMethod.Delete, $"rest/v1/bookmarks?id=eq.{Escape(bookmarkId)}&{SupabaseUserScope.UserFilter(userId)}");
        using var response = await _auth.SendAsync(request, cancellationToken);
        await AuthService.EnsureSuccessAsync(response, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        _auth.EnsureAuthenticated();
        return _auth.CreateRequest(method, path, authenticated: true);
    }

    private string RequireUserId()
    {
        _auth.EnsureAuthenticated();
        return SupabaseUserScope.NormalizeUserId(_auth.UserId!);
    }

    private static string Escape(string value) => Uri.EscapeDataString(value);
}
