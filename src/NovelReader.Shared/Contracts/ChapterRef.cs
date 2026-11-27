namespace NovelReader.Shared.Contracts;

public sealed class ChapterRef
{
    public required string SourceName { get; init; }
    public required string NovelId { get; init; }
    public required string ChapterId { get; init; }
    public required string Title { get; init; }
    public string? ContentUrl { get; init; }
    public int Index { get; init; }
}
