using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.JSInterop;
using Microsoft.Extensions.Logging.Abstractions;
using NovelReader.Client.Data;
using NovelReader.Client.Models;
using NovelReader.Client.Services;
using NovelReader.Shared.Contracts;

namespace NovelReader.Tests;

public sealed class SupabaseClientTests
{
    [Fact]
    public void SyncConflictPolicyUsesLatestTimestamp()
    {
        var cloudTime = DateTimeOffset.Parse("2026-01-01T10:00:00Z");

        Assert.True(SyncConflictPolicy.ShouldPushLocal(cloudTime.AddTicks(1), cloudTime));
        Assert.False(SyncConflictPolicy.ShouldPushLocal(cloudTime, cloudTime));
        Assert.False(SyncConflictPolicy.ShouldPushLocal(cloudTime.AddTicks(-1), cloudTime));
    }

    [Fact]
    public void SessionPolicyRefreshesBeforeExpiry()
    {
        var now = DateTimeOffset.Parse("2026-01-01T10:00:00Z");
        var expiring = new SupabaseSession { ExpiresAt = now.AddSeconds(30).ToUnixTimeSeconds() };
        var active = new SupabaseSession { ExpiresAt = now.AddMinutes(5).ToUnixTimeSeconds() };
        expiring.AccessToken = "access";
        expiring.RefreshToken = "refresh";
        expiring.User.Id = Guid.NewGuid().ToString();

        Assert.True(SupabaseSessionPolicy.IsValid(expiring));
        Assert.True(SupabaseSessionPolicy.NeedsRefresh(expiring, now));
        Assert.False(SupabaseSessionPolicy.NeedsRefresh(active, now));
    }

    [Fact]
    public void UserScopeRejectsInvalidIdsAndMatchesOnlyTheSessionOwner()
    {
        var owner = Guid.NewGuid();

        Assert.Equal($"user_id=eq.{owner}", SupabaseUserScope.UserFilter(owner.ToString()));
        Assert.True(SupabaseUserScope.OwnsRecord(owner.ToString(), owner.ToString()));
        Assert.False(SupabaseUserScope.OwnsRecord(owner.ToString(), Guid.NewGuid().ToString()));
        Assert.Throws<InvalidOperationException>(() => SupabaseUserScope.UserFilter("not-a-user-id"));
    }

    [Fact]
    public void SupabaseUserMetadataAcceptsMixedJsonTypes()
    {
        var user = JsonSerializer.Deserialize<SupabaseUser>(
            """{"id":"user-id","user_metadata":{"display_name":"A Reader","email_verified":true}}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(user);
        Assert.Equal("A Reader", user.DisplayName);
    }

    [Fact]
    public void AuthRoutePolicyAllowsOnlyAccountPagesAndRejectsExternalReturnUrls()
    {
        Assert.True(AuthRoutePolicy.IsPublicPath(""));
        Assert.True(AuthRoutePolicy.IsPublicPath("signup?returnUrl=%2Fadd"));
        Assert.False(AuthRoutePolicy.IsPublicPath("library"));
        Assert.False(AuthRoutePolicy.IsPublicPath("settings"));
        Assert.Equal("/reader/novel/1", AuthRoutePolicy.GetSafeReturnUrl("reader/novel/1"));
        Assert.Null(AuthRoutePolicy.GetSafeReturnUrl("//attacker.example"));
        Assert.Null(AuthRoutePolicy.GetSafeReturnUrl("https://attacker.example"));
    }

    [Fact]
    public async Task SignInPersistsSessionAndCloudReadsAreScopedToAuthenticatedUser()
    {
        var userId = Guid.NewGuid();
        var handler = new SupabaseHandler(userId);
        var js = new SessionJsRuntime();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://app.test/") };
        var auth = new AuthService(http, js, NullLogger<AuthService>.Instance);

        await auth.InitializeAsync();
        await auth.SignInAsync("reader@example.test", "correct-horse");

        Assert.True(auth.IsSignedIn);
        Assert.Equal("reader@example.test", auth.Email);
        Assert.NotNull(js.StoredSession);

        var cloud = new SupabaseRestCloudLibraryService(auth);
        var novels = await cloud.GetNovelsAsync();
        var request = Assert.Single(handler.Requests, item => item.RequestUri?.AbsolutePath == "/rest/v1/novels");

        Assert.Empty(novels);
        Assert.Contains($"user_id=eq.{userId}", request.RequestUri!.Query);
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal("access-token", request.Headers.Authorization?.Parameter);
        Assert.Equal("public-anon-key", request.Headers.GetValues("apikey").Single());
        Assert.DoesNotContain("service_role", request.Headers.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SignUpSendsDisplayNameAndUpdatesOnlyTheSignedInProfile()
    {
        var userId = Guid.NewGuid();
        var handler = new SupabaseHandler(userId);
        var js = new SessionJsRuntime();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://app.test/") };
        var auth = new AuthService(http, js, NullLogger<AuthService>.Instance);

        await auth.InitializeAsync();
        await auth.SignUpAsync("reader@example.test", "correct-horse", "A Reader");

        var signup = Assert.Single(handler.Requests, item => item.RequestUri?.AbsolutePath == "/auth/v1/signup");
        using var signupJson = JsonDocument.Parse(handler.RequestBodies[signup]);
        Assert.Equal("A Reader", signupJson.RootElement.GetProperty("data").GetProperty("display_name").GetString());
        var profile = Assert.Single(handler.Requests, item => item.RequestUri?.AbsolutePath == "/rest/v1/profiles");
        Assert.Equal("Bearer", profile.Headers.Authorization?.Scheme);
        Assert.Equal("access-token", profile.Headers.Authorization?.Parameter);
        Assert.Equal("public-anon-key", profile.Headers.GetValues("apikey").Single());
        Assert.Contains(userId.ToString(), handler.RequestBodies[profile]);
        Assert.Contains("reader@example.test", handler.RequestBodies[profile]);
        Assert.Contains("A Reader", handler.RequestBodies[profile]);
    }

    [Fact]
    public async Task CloudNovelSaveUsesUuidOwnerAndBatchesChaptersAfterParent()
    {
        var userId = Guid.NewGuid();
        var handler = new SupabaseHandler(userId);
        var js = new SessionJsRuntime();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://app.test/") };
        var auth = new AuthService(http, js, NullLogger<AuthService>.Instance);
        await auth.InitializeAsync();
        await auth.SignInAsync("reader@example.test", "correct-horse");

        var chapterRefs = Enumerable.Range(0, 30)
            .Select(index => new ChapterRef
            {
                SourceName = "demo",
                NovelId = "lantern",
                ChapterId = index.ToString(),
                Title = $"Chapter {index + 1}",
                Index = index
            })
            .ToList();
        var novel = new StoredNovel
        {
            Id = "demo:lantern",
            SourceName = "demo",
            SourceId = "lantern",
            Title = "Lantern",
            SourceUrl = "https://demo.local/novels/lantern",
            AddedUtc = DateTimeOffset.UtcNow,
            Chapters = chapterRefs
        };
        var savedChapters = chapterRefs.Select(chapter => new StoredChapter
        {
            NovelId = novel.Id,
            ChapterId = chapter.ChapterId,
            Title = chapter.Title,
            Index = chapter.Index,
            Html = $"<p>{chapter.Title}</p>"
        }).ToList();

        var cloud = new SupabaseRestCloudLibraryService(auth);
        var savedNovel = await cloud.UpsertNovelAsync(novel);
        novel.CloudId = savedNovel.Id;
        await cloud.UpsertChaptersAsync(novel, savedChapters);

        Assert.True(Guid.TryParse(savedNovel.Id, out _));
        var requests = handler.Requests.Where(request =>
            request.RequestUri?.AbsolutePath is "/rest/v1/novels" or "/rest/v1/chapters").ToList();
        Assert.Equal("/rest/v1/novels", requests[0].RequestUri!.AbsolutePath);
        Assert.Equal(4, requests.Count);
        Assert.All(requests, request =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("access-token", request.Headers.Authorization?.Parameter);
            Assert.Equal("public-anon-key", request.Headers.GetValues("apikey").Single());
        });

        using var novelPayload = JsonDocument.Parse(handler.RequestBodies[requests[0]]);
        var novelRow = novelPayload.RootElement[0];
        Assert.Equal(savedNovel.Id, novelRow.GetProperty("id").GetString());
        Assert.Equal(userId.ToString(), novelRow.GetProperty("user_id").GetString());

        var chapterCount = 0;
        foreach (var request in requests.Skip(1))
        {
            using var batch = JsonDocument.Parse(handler.RequestBodies[request]);
            Assert.Equal(10, batch.RootElement.GetArrayLength());
            foreach (var row in batch.RootElement.EnumerateArray())
            {
                Assert.Equal(savedNovel.Id, row.GetProperty("novel_id").GetString());
                Assert.Equal(userId.ToString(), row.GetProperty("user_id").GetString());
                chapterCount++;
            }
        }
        Assert.Equal(30, chapterCount);
    }

    [Fact]
    public async Task BookmarkInsertOmitsEmptyIdAndSetsAuthenticatedOwner()
    {
        var userId = Guid.NewGuid();
        var novelId = Guid.NewGuid().ToString();
        var handler = new SupabaseHandler(userId);
        var js = new SessionJsRuntime();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://app.test/") };
        var auth = new AuthService(http, js, NullLogger<AuthService>.Instance);
        await auth.InitializeAsync();
        await auth.SignInAsync("reader@example.test", "correct-horse");

        var bookmark = await new SupabaseRestCloudLibraryService(auth)
            .AddBookmarkAsync(novelId, 2, "A useful note");

        var request = Assert.Single(handler.Requests, item =>
            item.RequestUri?.AbsolutePath == "/rest/v1/bookmarks"
            && item.Method == HttpMethod.Post);
        using var payload = JsonDocument.Parse(handler.RequestBodies[request]);
        var row = Assert.Single(payload.RootElement.EnumerateArray());
        Assert.False(row.TryGetProperty("id", out _));
        Assert.Equal(userId.ToString(), row.GetProperty("user_id").GetString());
        Assert.Equal(novelId, row.GetProperty("novel_id").GetString());
        Assert.Equal(2, row.GetProperty("chapter_index").GetInt32());
        Assert.Equal("A useful note", row.GetProperty("note").GetString());
        Assert.True(Guid.TryParse(bookmark.Id, out _));
        Assert.Equal("access-token", request.Headers.Authorization?.Parameter);
    }

    [Fact]
    public async Task ExpiredSessionIsRetainedWhenOfflineRefreshCannotReachSupabase()
    {
        var userId = Guid.NewGuid();
        var session = new SupabaseSession
        {
            AccessToken = "expired-access-token",
            RefreshToken = "saved-refresh-token",
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds(),
            User = new SupabaseUser { Id = userId.ToString(), Email = "reader@example.test" }
        };
        var js = new SessionJsRuntime
        {
            StoredSession = JsonSerializer.Serialize(session),
            StoredConfig = """{"url":"https://project.supabase.co","anonKey":"public-anon-key"}"""
        };
        using var http = new HttpClient(new OfflineHandler()) { BaseAddress = new Uri("https://app.test/") };
        var auth = new AuthService(http, js, NullLogger<AuthService>.Instance);

        await auth.InitializeAsync();

        Assert.True(auth.IsConfigured);
        Assert.True(auth.IsSignedIn);
        Assert.NotNull(js.StoredSession);
    }

    private sealed class SupabaseHandler : HttpMessageHandler
    {
        private readonly Guid _userId;

        public SupabaseHandler(Guid userId) => _userId = userId;

        public List<HttpRequestMessage> Requests { get; } = [];
        public Dictionary<HttpRequestMessage, string> RequestBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            RequestBodies[request] = request.Content is null
                ? ""
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var path = request.RequestUri?.AbsolutePath;
            var response = path switch
            {
                "/api/config" => JsonResponse("{\"url\":\"https://project.supabase.co\",\"anonKey\":\"public-anon-key\"}"),
                "/auth/v1/token" => JsonResponse($"{{\"access_token\":\"access-token\",\"refresh_token\":\"refresh-token\",\"expires_in\":3600,\"user\":{{\"id\":\"{_userId}\",\"email\":\"reader@example.test\"}}}}"),
                "/auth/v1/signup" => JsonResponse($"{{\"access_token\":\"access-token\",\"refresh_token\":\"refresh-token\",\"expires_in\":3600,\"user\":{{\"id\":\"{_userId}\",\"email\":\"reader@example.test\",\"user_metadata\":{{\"display_name\":\"A Reader\"}}}}}}"),
                "/rest/v1/novels" when request.Method == HttpMethod.Post => new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent(RequestBodies[request], Encoding.UTF8, "application/json")
                },
                "/rest/v1/bookmarks" when request.Method == HttpMethod.Post => BookmarkResponse(RequestBodies[request]),
                "/rest/v1/novels" => JsonResponse("[]"),
                _ => new HttpResponseMessage(HttpStatusCode.NoContent)
            };
            return response;
        }

        private static HttpResponseMessage BookmarkResponse(string body)
        {
            var rows = JsonNode.Parse(body)!.AsArray();
            rows[0]!.AsObject()["id"] = Guid.NewGuid().ToString();
            return JsonResponse(rows.ToJsonString());
        }

        private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed class SessionJsRuntime : IJSRuntime
    {
        public string? StoredSession { get; set; }
        public string? StoredConfig { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "novelReader.account.setSession" && args?.FirstOrDefault() is string serialized)
            {
                StoredSession = serialized;
            }
            if (identifier == "novelReader.account.getSession")
            {
                return ValueTask.FromResult((TValue)(object?)StoredSession!);
            }
            if (identifier == "novelReader.account.getConfig")
            {
                return ValueTask.FromResult((TValue)(object?)StoredConfig!);
            }
            if (identifier == "novelReader.account.clearSession")
            {
                StoredSession = null;
            }
            return ValueTask.FromResult(default(TValue)!);
        }
    }

    private sealed class OfflineHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("Offline"));
    }
}
