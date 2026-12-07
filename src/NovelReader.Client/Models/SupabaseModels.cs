using System.Text.Json;
using System.Text.Json.Serialization;

namespace NovelReader.Client.Models;

public sealed class SupabaseConfig
{
    public string? Url { get; set; }
    public string? AnonKey { get; set; }
    public bool IsConfigured => Uri.TryCreate(Url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrWhiteSpace(AnonKey);
}

public sealed class SupabaseSession
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = "";

    [JsonPropertyName("refresh_token")]
    public string RefreshToken { get; set; } = "";

    [JsonPropertyName("expires_at")]
    public long ExpiresAt { get; set; }

    [JsonPropertyName("user")]
    public SupabaseUser User { get; set; } = new();
}

public sealed class SupabaseUser
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("user_metadata")]
    public Dictionary<string, JsonElement>? UserMetadata { get; set; }

    public string? DisplayName =>
        UserMetadata is not null
        && UserMetadata.TryGetValue("display_name", out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

public sealed class CloudNovel
{
    public string Id { get; set; } = "";
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Author { get; set; }
    [JsonPropertyName("cover_url")]
    public string? CoverUrl { get; set; }
    [JsonPropertyName("source_name")]
    public string SourceName { get; set; } = "";
    [JsonPropertyName("source_id")]
    public string SourceId { get; set; } = "";
    [JsonPropertyName("source_url")]
    public string SourceUrl { get; set; } = "";
    [JsonPropertyName("is_local_import")]
    public bool IsLocalImport { get; set; }
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
    [JsonPropertyName("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CloudChapter
{
    [JsonPropertyName("novel_id")]
    public string NovelId { get; set; } = "";
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = "";
    [JsonPropertyName("chapter_index")]
    public int ChapterIndex { get; set; }
    [JsonPropertyName("source_name")]
    public string SourceName { get; set; } = "";
    [JsonPropertyName("source_novel_id")]
    public string SourceNovelId { get; set; } = "";
    [JsonPropertyName("source_chapter_id")]
    public string SourceChapterId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CloudProgress
{
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = "";
    [JsonPropertyName("novel_id")]
    public string NovelId { get; set; } = "";
    [JsonPropertyName("chapter_index")]
    public int ChapterIndex { get; set; }
    [JsonPropertyName("scroll_position")]
    public double ScrollPosition { get; set; }
    [JsonPropertyName("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CloudBookmark
{
    public string Id { get; set; } = "";
    [JsonPropertyName("user_id")]
    public string UserId { get; set; } = "";
    [JsonPropertyName("novel_id")]
    public string NovelId { get; set; } = "";
    [JsonPropertyName("chapter_index")]
    public int ChapterIndex { get; set; }
    public string Note { get; set; } = "";
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; set; }
}
