using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping.Gutenberg;

public static partial class GutenbergParser
{
    public const string SourceName = "gutenberg";

    [GeneratedRegex(@"ebooks/(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex EbookIdRegex();

    [GeneratedRegex(@"files/(\d+)/", RegexOptions.IgnoreCase)]
    private static partial Regex FilesIdRegex();

    [GeneratedRegex(@"cache/epub/(\d+)/", RegexOptions.IgnoreCase)]
    private static partial Regex CacheIdRegex();

    [GeneratedRegex(@"\A\s*(chapter|chap\.|letter|book|part|canto)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChapterHeadingRegex();

    [GeneratedRegex(@"\*+\s*START OF (THE |THIS )PROJECT GUTENBERG", RegexOptions.IgnoreCase)]
    private static partial Regex LicenseStartRegex();

    [GeneratedRegex(@"\*+\s*END OF (THE |THIS )PROJECT GUTENBERG", RegexOptions.IgnoreCase)]
    private static partial Regex LicenseEndRegex();

    public static bool TryGetBookId(Uri url, out string id)
    {
        var text = url.AbsoluteUri;
        var match = EbookIdRegex().Match(text);
        if (!match.Success)
        {
            match = FilesIdRegex().Match(text);
        }

        if (!match.Success)
        {
            match = CacheIdRegex().Match(text);
        }

        if (!match.Success)
        {
            id = "";
            return false;
        }

        id = match.Groups[1].Value;
        return true;
    }

    public static Uri CanonicalBookUri(string id) =>
        new($"https://www.gutenberg.org/ebooks/{id}");

    public static Uri HtmlContentUri(string id) =>
        new($"https://www.gutenberg.org/ebooks/{id}.html.images");

    public static Uri TextContentUri(string id) =>
        new($"https://www.gutenberg.org/ebooks/{id}.txt.utf-8");

    public static NovelMetadata ParseMetadata(string bookPageHtml, Uri sourceUrl, string bookId)
    {
        var document = new HtmlParser().ParseDocument(bookPageHtml);
        var title = document.QuerySelector("meta[property='og:title']")?.GetAttribute("content")
            ?? document.QuerySelector("[itemprop='headline']")?.TextContent
            ?? document.QuerySelector("h1")?.TextContent
            ?? document.Title
            ?? $"Gutenberg book {bookId}";

        title = NormalizeSpace(title);
        title = title.Replace(" - Free Ebook", "", StringComparison.OrdinalIgnoreCase).Trim();

        var author = document.QuerySelector("[itemprop='creator']")?.TextContent
            ?? document.QuerySelector("a[rel='marcrel:aut']")?.TextContent;
        author = string.IsNullOrWhiteSpace(author) ? null : NormalizeSpace(author);

        var cover = document.QuerySelector("img.cover-art")?.GetAttribute("src")
            ?? document.QuerySelector("meta[property='og:image']")?.GetAttribute("content")
            ?? document.QuerySelector("img[alt*='cover' i]")?.GetAttribute("src");
        var coverUrl = ToAbsolute(sourceUrl, cover);

        var language = document.QuerySelector("[itemprop='inLanguage']")?.GetAttribute("content")
            ?? document.QuerySelector("html")?.GetAttribute("lang");

        return new NovelMetadata
        {
            SourceName = SourceName,
            SourceId = bookId,
            Title = title,
            Author = author,
            CoverUrl = coverUrl,
            SourceUrl = CanonicalBookUri(bookId).ToString(),
            Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim()
        };
    }

    public static IReadOnlyList<ParsedChapter> ParseChapters(string content, string bookId, string contentUrl)
    {
        var stripped = StripLicense(content);
        if (LooksLikeHtml(stripped))
        {
            return ParseHtmlChapters(stripped, bookId, contentUrl);
        }

        return ParseTextChapters(stripped, bookId, contentUrl);
    }

    public static string StripLicense(string content)
    {
        var start = LicenseStartRegex().Match(content);
        if (start.Success)
        {
            var after = content.IndexOf('\n', start.Index);
            content = after >= 0 ? content[(after + 1)..] : content[(start.Index + start.Length)..];
        }

        var end = LicenseEndRegex().Match(content);
        if (end.Success)
        {
            content = content[..end.Index];
        }

        return content.Trim();
    }

    private static IReadOnlyList<ParsedChapter> ParseHtmlChapters(string html, string bookId, string contentUrl)
    {
        var document = new HtmlParser().ParseDocument(html);
        var root = document.Body ?? document.DocumentElement;
        if (root is null)
        {
            return [SingleChapter(bookId, contentUrl, html)];
        }

        var headings = root.QuerySelectorAll("h1, h2, h3, h4")
            .Where(h => IsChapterHeading(h.TextContent))
            .ToList();

        if (headings.Count == 0)
        {
            var inner = root.InnerHtml;
            return [SingleChapter(bookId, contentUrl, inner)];
        }

        var chapters = new List<ParsedChapter>();
        for (var i = 0; i < headings.Count; i++)
        {
            var heading = headings[i];
            var title = NormalizeSpace(heading.TextContent);
            var chunks = new List<string> { heading.OuterHtml };
            var cursor = heading.NextSibling;
            var stop = i + 1 < headings.Count ? headings[i + 1] : null;
            while (cursor is not null && cursor != stop)
            {
                chunks.Add(cursor is IElement element
                    ? element.OuterHtml
                    : WebUtility.HtmlEncode(cursor.TextContent ?? ""));
                cursor = cursor.NextSibling;
            }

            chapters.Add(new ParsedChapter(title, string.Concat(chunks)));
        }

        return ToIndexed(chapters, bookId, contentUrl);
    }

    private static IReadOnlyList<ParsedChapter> ParseTextChapters(string text, string bookId, string contentUrl)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var starts = new List<int>();
        for (var i = 0; i < lines.Length; i++)
        {
            if (IsChapterHeading(lines[i]))
            {
                starts.Add(i);
            }
        }

        if (starts.Count == 0)
        {
            return [SingleChapter(bookId, contentUrl, ChapterHtmlSanitizer.FromPlainText(text))];
        }

        var chapters = new List<ParsedChapter>();
        for (var i = 0; i < starts.Count; i++)
        {
            var from = starts[i];
            var to = i + 1 < starts.Count ? starts[i + 1] : lines.Length;
            var title = NormalizeSpace(lines[from]);
            var body = string.Join('\n', lines[(from + 1)..to]);
            var html = $"<h2>{WebUtility.HtmlEncode(title)}</h2>{ChapterHtmlSanitizer.FromPlainText(body)}";
            chapters.Add(new ParsedChapter(title, html));
        }

        return ToIndexed(chapters, bookId, contentUrl);
    }

    private static ParsedChapter[] ToIndexed(List<ParsedChapter> chapters, string bookId, string contentUrl)
    {
        return chapters.Select((c, index) => c with
        {
            Ref = new ChapterRef
            {
                SourceName = SourceName,
                NovelId = bookId,
                ChapterId = (index + 1).ToString(),
                Title = c.Title,
                ContentUrl = contentUrl,
                Index = index
            }
        }).ToArray();
    }

    private static ParsedChapter SingleChapter(string bookId, string contentUrl, string html) =>
        new("Full text", html)
        {
            Ref = new ChapterRef
            {
                SourceName = SourceName,
                NovelId = bookId,
                ChapterId = "1",
                Title = "Full text",
                ContentUrl = contentUrl,
                Index = 0
            }
        };

    private static bool IsChapterHeading(string? text)
    {
        var value = NormalizeSpace(text ?? "");
        if (value.Length is 0 or > 80)
        {
            return false;
        }

        return ChapterHeadingRegex().IsMatch(value);
    }

    private static bool LooksLikeHtml(string content) =>
        content.Contains("<html", StringComparison.OrdinalIgnoreCase)
        || content.Contains("<p>", StringComparison.OrdinalIgnoreCase)
        || content.Contains("<h1", StringComparison.OrdinalIgnoreCase)
        || content.Contains("<h2", StringComparison.OrdinalIgnoreCase);

    private static string? ToAbsolute(Uri page, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var abs))
        {
            return abs.ToString();
        }

        return Uri.TryCreate(page, value, out var rel) ? rel.ToString() : null;
    }

    private static string NormalizeSpace(string value) =>
        Regex.Replace(value, @"\s+", " ").Trim();
}

public sealed record ParsedChapter(string Title, string Html)
{
    public ChapterRef? Ref { get; init; }
}
