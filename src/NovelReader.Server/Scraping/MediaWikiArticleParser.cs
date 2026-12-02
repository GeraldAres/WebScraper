using System.Text;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace NovelReader.Server.Scraping;

public sealed record MediaWikiSection(string Id, string Title);

public static class MediaWikiArticleParser
{
    public static IDocument Parse(string html) => new HtmlParser().ParseDocument(html);

    public static IElement GetContent(IDocument document) =>
        document.QuerySelector("#mw-content-text .mw-parser-output")
        ?? document.QuerySelector("#mw-content-text")
        ?? document.Body
        ?? throw new SourceFetchException("The article page did not contain readable content.");

    public static string GetTitle(IDocument document, IElement content, string fallback) =>
        NormalizeTitle(document.QuerySelector("#firstHeading")?.TextContent
            ?? content.QuerySelector("h1")?.TextContent
            ?? document.Title
            ?? fallback);

    public static IReadOnlyList<MediaWikiSection> GetTopLevelSections(IElement content)
    {
        var headings = content.QuerySelectorAll("h2").ToList();
        if (headings.Count == 0)
        {
            headings = content.QuerySelectorAll("h3").ToList();
        }

        return headings
            .Select(heading =>
            {
                var headline = heading.QuerySelector(".mw-headline");
                return new MediaWikiSection(
                    headline?.GetAttribute("id") ?? heading.GetAttribute("id") ?? "",
                    NormalizeTitle(headline?.TextContent ?? heading.TextContent));
            })
            .Where(section => section.Id.Length > 0 && section.Title.Length > 0)
            .ToList();
    }

    public static string ExtractSection(IElement content, string sectionId)
    {
        var target = content.QuerySelectorAll("h2, h3")
            .FirstOrDefault(heading =>
                string.Equals(heading.GetAttribute("id"), sectionId, StringComparison.Ordinal)
                || string.Equals(heading.QuerySelector(".mw-headline")?.GetAttribute("id"), sectionId, StringComparison.Ordinal));
        if (target is null)
        {
            return "";
        }

        var start = target.ParentElement?.ClassList.Contains("mw-heading") == true
            ? target.ParentElement
            : target;
        var builder = new StringBuilder(start.OuterHtml);
        var next = start.NextElementSibling;
        while (next is not null && !IsSectionBoundary(next, target.TagName))
        {
            builder.Append(next.OuterHtml);
            next = next.NextElementSibling;
        }

        return builder.ToString();
    }

    public static string GetLeadHtml(IElement content)
    {
        var builder = new StringBuilder();
        foreach (var child in content.Children)
        {
            if (ContainsHeading(child, "H2"))
            {
                break;
            }
            builder.Append(child.OuterHtml);
        }
        return builder.ToString();
    }

    public static void RemoveChrome(IElement root, bool removeTableOfContents = true)
    {
        var selectors =
            ".mw-editsection, .metadata, .navbox, .thumb, .reflist, .references, .reference, " +
            ".mw-cite-backlink, .noprint, .ws-noexport, .ws-header, .ws-footer, " +
            ".mw-references-wrap, .printfooter, .catlinks, sup.reference, " +
            ".shortdescription, .infobox, .sistersitebox, .portal, .ambox, " +
            "figure, .gallery, script, style";
        if (removeTableOfContents)
        {
            selectors += ", .toc, table.toc";
        }

        foreach (var element in root.QuerySelectorAll(selectors).ToList())
        {
            element.Remove();
        }
    }

    public static string NormalizeTitle(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim();

    private static bool IsSectionBoundary(IElement element, string sectionLevel)
    {
        var heading = element.TagName is "H2" or "H3"
            ? element
            : element.QuerySelector("h2, h3");
        if (heading is null)
        {
            return false;
        }

        return sectionLevel == "H2" ? heading.TagName == "H2" : true;
    }

    private static bool ContainsHeading(IElement element, string level) =>
        element.TagName == level || element.QuerySelector(level.ToLowerInvariant()) is not null;
}
