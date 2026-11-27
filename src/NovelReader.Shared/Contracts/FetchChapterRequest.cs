using System.ComponentModel.DataAnnotations;

namespace NovelReader.Shared.Contracts;

public sealed class FetchChapterRequest
{
    [Required]
    public string SourceName { get; set; } = "";

    [Required]
    public ChapterRef? Chapter { get; set; }
}
