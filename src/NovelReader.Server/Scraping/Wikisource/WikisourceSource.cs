using System.Web;
using AngleSharp.Dom;
using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping.Wikisource;

public sealed class WikisourceSource : INovelSource
{
    private const string SourceName = "wikisource";
    private readonly ISourceHttpClient _http;

    public WikisourceSource(ISourceHttpClient http)
    {
        _http = http;
    }

    public string Name => SourceName;

    public bool CanHandle(Uri url) =>
        url.IdnHost.EndsWith(".wikisource.org", StringComparison.OrdinalIgnoreCase)
        && TryGetPageTitle(url, out _);

    public async Task<NovelMetadata> GetMetadataAsync(Uri url, CancellationToken ct)
    {
        var title = RequirePageTitle(url);
        var document = await GetPageAsync(url, ct);
        var content = MediaWikiArticleParser.GetContent(document);
        var displayTitle = MediaWikiArticleParser.GetTitle(document, content, title);
        var cover = content.QuerySelector(".infobox img, .ws-summary img, img.cover")?.GetAttribute("src")
            ?? document.QuerySelector("meta[property='og:image']")?.GetAttribute("content");

        return new NovelMetadata
        {
            SourceName = SourceName,
            SourceId = title,
            Title = displayTitle,
            Author = FindInfoboxValue(content, ["author", "author(s)", "written by", "writer"]),
            CoverUrl = MakeAbsolute(url, cover),
            SourceUrl = MakePageUri(url, title).ToString()
        };
    }

    public async Task<IReadOnlyList<ChapterRef>> GetChapterListAsync(Uri url, CancellationToken ct)
    {
        var title = RequirePageTitle(url);
        var document = await GetPageAsync(url, ct);
        var content = MediaWikiArticleParser.GetContent(document);
        var subpages = ReadLinkedSubpages(content, title, url);
        if (subpages.Count > 0)
        {
            return subpages.Select((page, index) => new ChapterRef
            {
                SourceName = SourceName,
                NovelId = title,
                ChapterId = page.Title,
                Title = ChapterTitle(page.Title, title),
                ContentUrl = page.Url.ToString(),
                Index = index
            }).ToList();
        }

        MediaWikiArticleParser.RemoveChrome(content, removeTableOfContents: false);
        var sections = ReadTocSections(document, content);
        if (sections.Count > 0)
        {
            return sections.Select((section, index) => new ChapterRef
            {
                SourceName = SourceName,
                NovelId = title,
                ChapterId = "section:" + section.Id,
                Title = section.Title,
                ContentUrl = url.ToString(),
                Index = index
            }).ToList();
        }

        return
        [
            new ChapterRef
            {
                SourceName = SourceName,
                NovelId = title,
                ChapterId = title,
                Title = "Full text",
                ContentUrl = url.ToString(),
                Index = 0
            }
        ];
    }

    public async Task<ChapterContent> GetChapterAsync(ChapterRef chapter, CancellationToken ct)
    {
        if (!string.Equals(chapter.SourceName, SourceName, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(chapter.NovelId)
            || string.IsNullOrWhiteSpace(chapter.ChapterId))
        {
            throw new SourceFetchException("Chapter does not belong to this Wikisource work.");
        }

        var pageUrl = GetChapterPageUrl(chapter);
        var document = await GetPageAsync(pageUrl, ct);
        var content = MediaWikiArticleParser.GetContent(document);
        MediaWikiArticleParser.RemoveChrome(content);

        var html = chapter.ChapterId.StartsWith("section:", StringComparison.Ordinal)
            ? MediaWikiArticleParser.ExtractSection(content, chapter.ChapterId["section:".Length..])
            : content.InnerHtml;
        if (string.IsNullOrWhiteSpace(html))
        {
            throw new SourceFetchException("The Wikisource page did not contain readable content.");
        }

        return new ChapterContent { Chapter = chapter, Html = ChapterHtmlSanitizer.Sanitize(html) };
    }

    private async Task<IDocument> GetPageAsync(Uri url, CancellationToken ct)
    {
        EnsureArticlePageUrl(url);
        var html = await _http.GetStringAsync(url, ct);
        return MediaWikiArticleParser.Parse(html);
    }

    private static IReadOnlyList<(string Title, Uri Url)> ReadLinkedSubpages(
        IElement content,
        string workTitle,
        Uri sourceUrl)
    {
        return content.QuerySelectorAll("a[href]")
            .Select(anchor => (Anchor: anchor, Href: anchor.GetAttribute("href")))
            .Where(item => !string.IsNullOrWhiteSpace(item.Href))
            .Select(item => (item.Anchor, Url: ResolveArticleLink(sourceUrl, item.Href!)))
            .Where(item => item.Url is not null)
            .Select(item => (item.Anchor, Url: item.Url!))
            .Select(item => (Title: TryGetPageTitle(item.Url, out var title) ? title : "", item.Url, item.Anchor))
            .Where(item => item.Title.StartsWith(workTitle + "/", StringComparison.Ordinal))
            .GroupBy(item => item.Title, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
            .Select(item => (item.Title, item.Url))
            .ToList();
    }

    private static IReadOnlyList<MediaWikiSection> ReadTocSections(IDocument document, IElement content)
    {
        var tocIds = document.QuerySelectorAll("#toc a[href^='#'], .toc a[href^='#']")
            .Select(anchor => anchor.GetAttribute("href")?[1..])
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => Uri.UnescapeDataString(id!))
            .ToHashSet(StringComparer.Ordinal);

        var sections = MediaWikiArticleParser.GetTopLevelSections(content);

        if (tocIds.Count == 0)
        {
            return sections;
        }

        var listedSections = sections.Where(section => tocIds.Contains(section.Id)).ToList();
        return listedSections.Count > 0 ? listedSections : sections;
    }

    private static string? FindInfoboxValue(IElement root, IReadOnlyList<string> labels)
    {
        foreach (var row in root.QuerySelectorAll(".infobox tr"))
        {
            var label = MediaWikiArticleParser.NormalizeTitle(row.QuerySelector("th")?.TextContent ?? "").ToLowerInvariant();
            if (labels.Contains(label))
            {
                var value = row.QuerySelector("td")?.TextContent;
                return string.IsNullOrWhiteSpace(value) ? null : MediaWikiArticleParser.NormalizeTitle(value);
            }
        }

        return null;
    }

    private static Uri GetChapterPageUrl(ChapterRef chapter)
    {
        if (Uri.TryCreate(chapter.ContentUrl, UriKind.Absolute, out var contentUrl))
        {
            EnsureArticlePageUrl(contentUrl);
            if (!TryGetPageTitle(contentUrl, out var pageTitle)
                || (!chapter.ChapterId.StartsWith("section:", StringComparison.Ordinal)
                    && !string.Equals(pageTitle, chapter.ChapterId, StringComparison.Ordinal)))
            {
                throw new SourceFetchException("The chapter URL does not match its Wikisource chapter.");
            }

            return contentUrl;
        }

        if (chapter.ChapterId.StartsWith("section:", StringComparison.Ordinal)
            || (chapter.ChapterId != chapter.NovelId
                && !chapter.ChapterId.StartsWith(chapter.NovelId + "/", StringComparison.Ordinal)))
        {
            throw new SourceFetchException("Chapter does not belong to this Wikisource work.");
        }

        return MakePageUri(new Uri("https://en.wikisource.org/"), chapter.ChapterId);
    }

    private static Uri? ResolveArticleLink(Uri sourceUrl, string href)
    {
        if (!Uri.TryCreate(sourceUrl, href, out var url)
            || !string.Equals(url.IdnHost, sourceUrl.IdnHost, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return TryGetPageTitle(url, out _) ? url : null;
    }

    private static void EnsureArticlePageUrl(Uri url)
    {
        if (!url.IdnHost.EndsWith(".wikisource.org", StringComparison.OrdinalIgnoreCase)
            || !url.AbsolutePath.StartsWith("/wiki/", StringComparison.OrdinalIgnoreCase)
            || !TryGetPageTitle(url, out _))
        {
            throw new SourceFetchException("Wikisource fetching is limited to article pages under /wiki/.");
        }
    }

    private static bool TryGetPageTitle(Uri url, out string title)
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

    private static string RequirePageTitle(Uri url) =>
        TryGetPageTitle(url, out var title)
            ? title
            : throw new SourceFetchException("The Wikisource URL must be an article page under /wiki/.");

    private static Uri MakePageUri(Uri source, string title)
    {
        var escapedTitle = string.Join(
            '/',
            title.Replace('\\', '/').Split('/').Select(segment => Uri.EscapeDataString(segment.Replace(' ', '_'))));
        return new Uri($"{source.Scheme}://{source.IdnHost}/wiki/{escapedTitle}");
    }

    private static string? MakeAbsolute(Uri source, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (value.StartsWith("//", StringComparison.Ordinal))
        {
            return $"{source.Scheme}:{value}";
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var absolute)
            ? absolute.ToString()
            : Uri.TryCreate(source, value, out var relative) ? relative.ToString() : null;
    }

    private static string ChapterTitle(string pageTitle, string workTitle) =>
        pageTitle.Equals(workTitle, StringComparison.Ordinal)
            ? "Full text"
            : MediaWikiArticleParser.NormalizeTitle(pageTitle[(workTitle.Length + 1)..].Replace('_', ' '));
}
