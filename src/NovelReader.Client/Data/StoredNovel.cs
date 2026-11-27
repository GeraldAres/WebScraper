using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Data;

public sealed class StoredNovel
{
    public required string Id { get; set; }
    public required string SourceName { get; set; }
    public required string SourceId { get; set; }
    public required string Title { get; set; }
    public string? Author { get; set; }
    public string? CoverUrl { get; set; }
    public required string SourceUrl { get; set; }
    public string? Language { get; set; }
    public int ChapterCount { get; set; }
    public int DownloadedCount { get; set; }
    public DateTimeOffset AddedUtc { get; set; }
    public List<ChapterRef> Chapters { get; set; } = [];

    public static string MakeId(string sourceName, string sourceId) => $"{sourceName}:{sourceId}";

    public double Progress => ChapterCount <= 0 ? 0 : (double)DownloadedCount / ChapterCount;

    public ResolveNovelResponse ToResolved() => new()
    {
        Metadata = new NovelMetadata
        {
            SourceName = SourceName,
            SourceId = SourceId,
            Title = Title,
            Author = Author,
            CoverUrl = CoverUrl,
            SourceUrl = SourceUrl,
            Language = Language
        },
        Chapters = Chapters
    };

    public static StoredNovel FromResolved(ResolveNovelResponse resolved, int downloadedCount)
    {
        var meta = resolved.Metadata;
        return new StoredNovel
        {
            Id = MakeId(meta.SourceName, meta.SourceId),
            SourceName = meta.SourceName,
            SourceId = meta.SourceId,
            Title = meta.Title,
            Author = meta.Author,
            CoverUrl = meta.CoverUrl,
            SourceUrl = meta.SourceUrl,
            Language = meta.Language,
            ChapterCount = resolved.Chapters.Count,
            DownloadedCount = downloadedCount,
            AddedUtc = DateTimeOffset.UtcNow,
            Chapters = resolved.Chapters.ToList()
        };
    }
}
