namespace NovelReader.Shared.Contracts;

public sealed class NovelMetadata
{
    public required string SourceName { get; init; }
    public required string SourceId { get; init; }
    public required string Title { get; init; }
    public string? Author { get; init; }
    public string? CoverUrl { get; init; }
    public required string SourceUrl { get; init; }
    public string? Language { get; init; }
    public string? AttributionTitle { get; init; }
    public string? AttributionUrl { get; init; }
    public string? AttributionLicense { get; init; }
}
