using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping.Gutenberg;

public sealed class GutenbergSource : INovelSource
{
    private readonly ISourceHttpClient _http;

    public GutenbergSource(ISourceHttpClient http)
    {
        _http = http;
    }

    public string Name => GutenbergParser.SourceName;

    public bool CanHandle(Uri url) =>
        url.IdnHost.EndsWith("gutenberg.org", StringComparison.OrdinalIgnoreCase)
        && GutenbergParser.TryGetBookId(url, out _);

    public async Task<NovelMetadata> GetMetadataAsync(Uri url, CancellationToken ct)
    {
        var id = RequireId(url);
        var bookUrl = GutenbergParser.CanonicalBookUri(id);
        var html = await _http.GetStringAsync(bookUrl, ct);
        return GutenbergParser.ParseMetadata(html, bookUrl, id);
    }

    public async Task<IReadOnlyList<ChapterRef>> GetChapterListAsync(Uri url, CancellationToken ct)
    {
        var chapters = await LoadChaptersAsync(url, ct);
        return chapters.Select(c => c.Ref!).ToList();
    }

    public async Task<ChapterContent> GetChapterAsync(ChapterRef chapter, CancellationToken ct)
    {
        if (!string.Equals(chapter.SourceName, Name, StringComparison.OrdinalIgnoreCase))
        {
            throw new SourceFetchException("Chapter does not belong to Project Gutenberg.");
        }

        var url = chapter.ContentUrl is { Length: > 0 } content
            ? new Uri(content)
            : GutenbergParser.HtmlContentUri(chapter.NovelId);

        var chapters = await ParseFromContentAsync(chapter.NovelId, url, ct);
        var match = chapters.FirstOrDefault(c => c.Ref!.ChapterId == chapter.ChapterId)
            ?? chapters.ElementAtOrDefault(chapter.Index);

        if (match is null)
        {
            throw new SourceFetchException("That chapter was not found.");
        }

        return new ChapterContent
        {
            Chapter = match.Ref!,
            Html = ChapterHtmlSanitizer.Sanitize(match.Html)
        };
    }

    private async Task<IReadOnlyList<ParsedChapter>> LoadChaptersAsync(Uri url, CancellationToken ct)
    {
        var id = RequireId(url);
        return await ParseFromContentAsync(id, GutenbergParser.HtmlContentUri(id), ct);
    }

    private async Task<IReadOnlyList<ParsedChapter>> ParseFromContentAsync(string id, Uri preferred, CancellationToken ct)
    {
        string content;
        Uri used;
        try
        {
            content = await _http.GetStringAsync(preferred, ct);
            used = preferred;
        }
        catch (SourceFetchException) when (!preferred.AbsoluteUri.EndsWith(".txt.utf-8", StringComparison.OrdinalIgnoreCase))
        {
            used = GutenbergParser.TextContentUri(id);
            content = await _http.GetStringAsync(used, ct);
        }

        var parsed = GutenbergParser.ParseChapters(content, id, used.ToString());
        if (parsed.Count == 0)
        {
            throw new SourceFetchException("No chapters could be extracted from the book.");
        }

        return parsed;
    }

    private static string RequireId(Uri url)
    {
        if (!GutenbergParser.TryGetBookId(url, out var id))
        {
            throw new SourceFetchException("The Gutenberg URL does not include a book id.");
        }

        return id;
    }
}
