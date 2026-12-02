namespace NovelReader.Client.Data;

public sealed class StoredChapter
{
    public required string NovelId { get; set; }
    public required string ChapterId { get; set; }
    public required string Title { get; set; }
    public int Index { get; set; }
    public required string Html { get; set; }
    public int ImagePageCount { get; set; }
}
