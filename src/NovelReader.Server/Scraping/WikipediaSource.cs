using System.Security.Cryptography;
using System.Text;
using AngleSharp.Dom;
using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping;

public sealed class WikipediaSource : INovelSource
{
    private const string SourceName = "wikipedia";
    private const string License = "CC BY-SA 4.0";
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "en.wikipedia.org",
        "www.wikipedia.org"
    };

    private readonly ISourceHttpClient _http;

    public WikipediaSource(ISourceHttpClient http)
    {
        _http = http;
    }

    public string Name => SourceName;

    public bool CanHandle(Uri url) =>
        AllowedHosts.Contains(url.IdnHost)
        && TryGetArticleTitle(url, out _);

    public async Task<NovelMetadata> GetMetadataAsync(Uri url, CancellationToken ct)
    {
        var title = RequireArticleTitle(url);
        var document = await GetArticleAsync(url, ct);
        var content = MediaWikiArticleParser.GetContent(document);
        var displayTitle = MediaWikiArticleParser.GetTitle(document, content, title);
        var canonicalUrl = MakeArticleUrl(url, title).ToString();

        return new NovelMetadata
        {
            SourceName = SourceName,
            SourceId = CreateArticleId(url.IdnHost, title),
            Title = displayTitle,
            SourceUrl = canonicalUrl,
            AttributionTitle = displayTitle,
            AttributionUrl = canonicalUrl,
            AttributionLicense = License
        };
    }

    public async Task<IReadOnlyList<ChapterRef>> GetChapterListAsync(Uri url, CancellationToken ct)
    {
        var title = RequireArticleTitle(url);
        var novelId = CreateArticleId(url.IdnHost, title);
        var document = await GetArticleAsync(url, ct);
        var content = MediaWikiArticleParser.GetContent(document);
        MediaWikiArticleParser.RemoveChrome(content);
        var sections = MediaWikiArticleParser.GetTopLevelSections(content);

        var chapters = new List<ChapterRef>();
        var lead = MediaWikiArticleParser.GetLeadHtml(content);
        if (HasReadableText(lead))
        {
            chapters.Add(CreateChapter(novelId, "lead", "Introduction", url, chapters.Count));
        }

        foreach (var section in sections)
        {
            chapters.Add(CreateChapter(novelId, "section:" + section.Id, section.Title, url, chapters.Count));
        }

        if (chapters.Count == 0)
        {
            chapters.Add(CreateChapter(novelId, "full", "Full text", url, 0));
        }

        return chapters;
    }

    public async Task<ChapterContent> GetChapterAsync(ChapterRef chapter, CancellationToken ct)
    {
        if (!string.Equals(chapter.SourceName, SourceName, StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(chapter.ContentUrl, UriKind.Absolute, out var articleUrl))
        {
            throw new SourceFetchException("Chapter does not belong to a Wikipedia article.");
        }

        EnsureArticleUrl(articleUrl);
        var articleTitle = RequireArticleTitle(articleUrl);
        if (!string.Equals(chapter.NovelId, CreateArticleId(articleUrl.IdnHost, articleTitle), StringComparison.Ordinal))
        {
            throw new SourceFetchException("The chapter URL does not match its Wikipedia article.");
        }

        var document = await GetArticleAsync(articleUrl, ct);
        var content = MediaWikiArticleParser.GetContent(document);
        MediaWikiArticleParser.RemoveChrome(content);
        var html = chapter.ChapterId switch
        {
            "lead" => MediaWikiArticleParser.GetLeadHtml(content),
            "full" => content.InnerHtml,
            _ when chapter.ChapterId.StartsWith("section:", StringComparison.Ordinal)
                => MediaWikiArticleParser.ExtractSection(content, chapter.ChapterId["section:".Length..]),
            _ => ""
        };
        if (string.IsNullOrWhiteSpace(html))
        {
            throw new SourceFetchException("The requested Wikipedia article section was not found.");
        }

        return new ChapterContent
        {
            Chapter = chapter,
            Html = ChapterHtmlSanitizer.Sanitize(html)
        };
    }

    private async Task<IDocument> GetArticleAsync(Uri url, CancellationToken ct)
    {
        EnsureArticleUrl(url);
        return MediaWikiArticleParser.Parse(await _http.GetStringAsync(url, ct));
    }

    private static ChapterRef CreateChapter(string novelId, string chapterId, string title, Uri url, int index) => new()
    {
        SourceName = SourceName,
        NovelId = novelId,
        ChapterId = chapterId,
        Title = title,
        ContentUrl = url.ToString(),
        Index = index
    };

    private static bool HasReadableText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return false;
        }

        return (MediaWikiArticleParser.Parse(html).Body?.TextContent ?? "").Trim().Length > 0;
    }

    private static void EnsureArticleUrl(Uri url)
    {
        if (!AllowedHosts.Contains(url.IdnHost)
            || !url.AbsolutePath.StartsWith("/wiki/", StringComparison.OrdinalIgnoreCase)
            || !TryGetArticleTitle(url, out _))
        {
            throw new SourceFetchException("Wikipedia fetching is limited to article pages under /wiki/.");
        }
    }

    private static bool TryGetArticleTitle(Uri url, out string title)
    {
        const string prefix = "/wiki/";
        if (url.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            title = Uri.UnescapeDataString(url.AbsolutePath[prefix.Length..]).Replace('_', ' ').Trim();
            return title.Length > 0;
        }

        title = "";
        return false;
    }

    private static string RequireArticleTitle(Uri url) =>
        TryGetArticleTitle(url, out var title)
            ? title
            : throw new SourceFetchException("The Wikipedia URL must be an article page under /wiki/.");

    private static Uri MakeArticleUrl(Uri source, string title)
    {
        var escapedTitle = string.Join(
            '/',
            title.Replace('\\', '/').Split('/').Select(segment => Uri.EscapeDataString(segment.Replace(' ', '_'))));
        return new Uri($"https://{source.IdnHost}/wiki/{escapedTitle}");
    }

    private static string CreateArticleId(string host, string title)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{host.ToLowerInvariant()}/{title}"));
        return Convert.ToHexString(bytes);
    }
}
