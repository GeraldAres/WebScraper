using System.Security.Cryptography;
using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;
using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping;

public sealed class GenericArticleSource : INovelSource
{
    private readonly ISourceHttpClient _http;
    private readonly IReadOnlyList<GenericArticleSiteOptions> _sites;
    private readonly HashSet<string> _allowedHosts;

    public GenericArticleSource(
        ISourceHttpClient http,
        IOptions<GenericArticleSourceOptions> sourceOptions,
        IOptions<ScrapingOptions> scrapingOptions)
    {
        _http = http;
        _allowedHosts = scrapingOptions.Value.AllowedHosts
            .Select(NormalizeHost)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        _sites = sourceOptions.Value.Sites
            .Where(IsConfigured)
            .Where(site => _allowedHosts.Contains(NormalizeHost(site.Host)))
            .ToList();
    }

    public string Name => "generic";

    public bool CanHandle(Uri url) => TryGetSite(url, out _);

    public async Task<NovelMetadata> GetMetadataAsync(Uri url, CancellationToken ct)
    {
        var site = RequireSite(url);
        var document = Parse(await _http.GetStringAsync(url, ct));
        var title = ReadText(document, site.TitleSelector, "title");
        return new NovelMetadata
        {
            SourceName = Name,
            SourceId = CreateId(url),
            Title = title,
            SourceUrl = url.ToString()
        };
    }

    public async Task<IReadOnlyList<ChapterRef>> GetChapterListAsync(Uri url, CancellationToken ct)
    {
        var site = RequireSite(url);
        var document = Parse(await _http.GetStringAsync(url, ct));
        var list = Query(document, site.ChapterListSelector, "chapter-list");
        var links = list.TagName.Equals("A", StringComparison.OrdinalIgnoreCase)
            ? new[] { list }
            : list.QuerySelectorAll("a").ToArray();

        var chapters = new List<ChapterRef>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var link in links)
        {
            var href = link.GetAttribute("href");
            if (!Uri.TryCreate(url, href, out var chapterUrl)
                || !chapterUrl.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                    && !chapterUrl.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || !chapterUrl.IdnHost.Equals(url.IdnHost, StringComparison.OrdinalIgnoreCase)
                || !seen.Add(chapterUrl.AbsoluteUri))
            {
                continue;
            }

            var index = chapters.Count;
            chapters.Add(new ChapterRef
            {
                SourceName = Name,
                NovelId = CreateId(url),
                ChapterId = CreateId(chapterUrl),
                Title = string.IsNullOrWhiteSpace(link.TextContent) ? $"Chapter {index + 1}" : NormalizeWhitespace(link.TextContent),
                ContentUrl = chapterUrl.ToString(),
                Index = index
            });
        }

        if (chapters.Count == 0)
        {
            throw new SourceFetchException("No same-host chapter links were found using the configured selector.");
        }

        return chapters;
    }

    public async Task<ChapterContent> GetChapterAsync(ChapterRef chapter, CancellationToken ct)
    {
        if (!string.Equals(chapter.SourceName, Name, StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(chapter.ContentUrl, UriKind.Absolute, out var chapterUrl)
            || !TryGetSite(chapterUrl, out var site))
        {
            throw new SourceFetchException("Chapter does not belong to an enabled generic article site.");
        }

        var document = Parse(await _http.GetStringAsync(chapterUrl, ct));
        var content = Query(document, site.ContentSelector, "content");
        return new ChapterContent
        {
            Chapter = chapter,
            Html = ChapterHtmlSanitizer.Sanitize(content.InnerHtml)
        };
    }

    private bool TryGetSite(Uri url, out GenericArticleSiteOptions site)
    {
        site = _sites.FirstOrDefault(candidate =>
            NormalizeHost(candidate.Host).Equals(NormalizeHost(url.IdnHost), StringComparison.OrdinalIgnoreCase))!;
        return site is not null;
    }

    private GenericArticleSiteOptions RequireSite(Uri url) =>
        TryGetSite(url, out var site)
            ? site
            : throw new SourceFetchException("No enabled generic article site is configured for this host.");

    private static bool IsConfigured(GenericArticleSiteOptions site) =>
        !string.IsNullOrWhiteSpace(site.Host)
        && !string.IsNullOrWhiteSpace(site.TitleSelector)
        && !string.IsNullOrWhiteSpace(site.ChapterListSelector)
        && !string.IsNullOrWhiteSpace(site.ContentSelector)
        && site.PermissionNote.Contains("permission", StringComparison.OrdinalIgnoreCase)
        && site.PermissionNote.Contains("personal use", StringComparison.OrdinalIgnoreCase);

    private static IDocument Parse(string html) => new HtmlParser().ParseDocument(html);

    private static string ReadText(IDocument document, string selector, string purpose)
    {
        var element = Query(document, selector, purpose);
        var text = NormalizeWhitespace(element.TextContent);
        if (text.Length == 0)
        {
            throw new SourceFetchException($"The configured {purpose} selector did not contain readable text.");
        }
        return text;
    }

    private static IElement Query(IParentNode document, string selector, string purpose)
    {
        IElement? element;
        try
        {
            element = document.QuerySelector(selector);
        }
        catch (DomException ex)
        {
            throw new SourceFetchException($"The configured {purpose} selector is invalid: {ex.Message}");
        }
        return element ?? throw new SourceFetchException($"The configured {purpose} selector did not match this page.");
    }

    private static string NormalizeHost(string host) => host.Trim().TrimEnd('.').ToLowerInvariant();

    private static string NormalizeWhitespace(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string CreateId(Uri url) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url.AbsoluteUri)));
}
