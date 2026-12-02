namespace NovelReader.Client.Models;

public sealed class LocalImportResult
{
    public string Title { get; set; } = "";
    public string? Author { get; set; }
    public string? CoverUrl { get; set; }
    public bool IsImageImport { get; set; }
    public string? ImageImportToken { get; set; }
    public List<LocalImportChapter> Chapters { get; set; } = [];
}

public sealed class LocalImportChapter
{
    public string Title { get; set; } = "";
    public string Html { get; set; } = "";
    public int ImagePageCount { get; set; }
}
