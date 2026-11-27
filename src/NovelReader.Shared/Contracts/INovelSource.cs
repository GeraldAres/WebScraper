namespace NovelReader.Shared.Contracts;

public interface INovelSource
{
    string Name { get; }

    bool CanHandle(Uri url);

    Task<NovelMetadata> GetMetadataAsync(Uri url, CancellationToken ct);

    Task<IReadOnlyList<ChapterRef>> GetChapterListAsync(Uri url, CancellationToken ct);

    Task<ChapterContent> GetChapterAsync(ChapterRef chapter, CancellationToken ct);
}
