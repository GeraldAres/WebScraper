using NovelReader.Client.Models;

namespace NovelReader.Client.Data;

public sealed class StoredChapter
{
    public required string NovelId { get; set; }
    public required string ChapterId { get; set; }
    public required string Title { get; set; }
    public int Index { get; set; }
    public required string Html { get; set; }
    public int ImagePageCount { get; set; }

    public static StoredChapter FromCloud(CloudChapter chapter, string localNovelId) => new()
    {
        NovelId = localNovelId,
        ChapterId = string.IsNullOrWhiteSpace(chapter.SourceChapterId)
            ? chapter.ChapterIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : chapter.SourceChapterId,
        Title = chapter.Title,
        Index = chapter.ChapterIndex,
        Html = chapter.Content
    };
}
