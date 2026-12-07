using NovelReader.Client.Models;

namespace NovelReader.Client.Services;

public static class SyncConflictPolicy
{
    public static bool ShouldPushLocal(DateTimeOffset localUpdatedAt, DateTimeOffset cloudUpdatedAt) =>
        localUpdatedAt > cloudUpdatedAt;
}

public static class SupabaseSessionPolicy
{
    public static bool IsValid(SupabaseSession session) =>
        !string.IsNullOrWhiteSpace(session.AccessToken)
        && !string.IsNullOrWhiteSpace(session.RefreshToken)
        && session.User is not null
        && Guid.TryParse(session.User.Id, out _);

    public static bool NeedsRefresh(SupabaseSession session, DateTimeOffset now) =>
        session.ExpiresAt <= now.AddSeconds(60).ToUnixTimeSeconds();
}

public static class SupabaseUserScope
{
    public static string NormalizeUserId(string userId)
    {
        if (!Guid.TryParse(userId, out var parsed))
        {
            throw new InvalidOperationException("The signed-in Supabase session has no valid user ID.");
        }
        return parsed.ToString();
    }

    public static string UserFilter(string userId) =>
        $"user_id=eq.{Uri.EscapeDataString(NormalizeUserId(userId))}";

    public static bool OwnsRecord(string sessionUserId, string rowUserId) =>
        Guid.TryParse(sessionUserId, out var sessionId)
        && Guid.TryParse(rowUserId, out var rowId)
        && sessionId == rowId;
}
