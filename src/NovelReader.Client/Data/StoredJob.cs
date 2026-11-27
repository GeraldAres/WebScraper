namespace NovelReader.Client.Data;

public sealed class StoredJob
{
    public required string Id { get; set; }
    public required string NovelId { get; set; }
    public required string Status { get; set; }
    public int Total { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public List<SkippedChapter> Skipped { get; set; } = [];
    public DateTimeOffset StartedUtc { get; set; }
    public DateTimeOffset? FinishedUtc { get; set; }
}

public sealed class SkippedChapter
{
    public required string ChapterId { get; set; }
    public required string Title { get; set; }
    public string? Error { get; set; }
}
