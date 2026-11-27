using System.ComponentModel.DataAnnotations;

namespace NovelReader.Shared.Contracts;

public sealed class ResolveNovelRequest
{
    [Required]
    [Url]
    public string Url { get; set; } = "";
}
