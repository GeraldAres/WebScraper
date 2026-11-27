namespace NovelReader.Shared.Contracts;

public sealed class ChapterContent
{
    public required ChapterRef Chapter { get; init; }
    public required string Html { get; init; }
}
