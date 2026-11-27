namespace NovelReader.Shared.Contracts;

public sealed class ResolveNovelResponse
{
    public required NovelMetadata Metadata { get; init; }
    public required IReadOnlyList<ChapterRef> Chapters { get; init; }
}
