using System.Net;
using System.Text;
using Microsoft.JSInterop;
using Microsoft.Extensions.Logging.Abstractions;
using NovelReader.Client.Models;
using NovelReader.Client.Services;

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

    private sealed class SupabaseHandler : HttpMessageHandler
    {
        private readonly Guid _userId;

        public SupabaseHandler(Guid userId) => _userId = userId;

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var path = request.RequestUri?.AbsolutePath;
            var response = path switch
            {
                "/api/config" => JsonResponse("{\"url\":\"https://project.supabase.co\",\"anonKey\":\"public-anon-key\"}"),
                "/auth/v1/token" => JsonResponse($"{{\"access_token\":\"access-token\",\"refresh_token\":\"refresh-token\",\"expires_in\":3600,\"user\":{{\"id\":\"{_userId}\",\"email\":\"reader@example.test\"}}}}"),
                "/rest/v1/novels" => JsonResponse("[]"),
                _ => new HttpResponseMessage(HttpStatusCode.NoContent)
            };
            return Task.FromResult(response);
        }

        private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed class SessionJsRuntime : IJSRuntime
    {
        public string? StoredSession { get; private set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            if (identifier == "novelReader.account.setSession" && args?.FirstOrDefault() is string serialized)
            {
                StoredSession = serialized;
            }
            if (identifier == "novelReader.account.clearSession")
            {
                StoredSession = null;
            }
            return ValueTask.FromResult(default(TValue)!);
        }
    }
}
