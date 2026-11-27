using System.Text;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace NovelReader.Server.Scraping;

public static class ChapterHtmlSanitizer
{
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        "P", "H1", "H2", "H3", "H4", "EM", "STRONG", "BR", "BLOCKQUOTE", "HR", "UL", "OL", "LI"
    };

    private static readonly HashSet<string> DropWithChildren = new(StringComparer.OrdinalIgnoreCase)
    {
        "SCRIPT", "STYLE", "NOSCRIPT", "IFRAME", "OBJECT", "EMBED", "LINK", "META", "SVG"
    };

    public static string Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return "<p></p>";
        }

        var parser = new HtmlParser();
        var document = parser.ParseDocument($"<html><body>{html}</body></html>");
        var body = document.Body;
        if (body is null)
        {
            return "<p></p>";
        }

        SanitizeNode(body);
        return body.InnerHtml.Trim();
    }

    public static string FromPlainText(string text)
    {
        var builder = new StringBuilder();
        foreach (var block in text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = block.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            builder.Append("<p>");
            builder.Append(WebUtilityEncode(trimmed).Replace("\n", "<br>"));
            builder.Append("</p>");
        }

        return Sanitize(builder.ToString());
    }

    private static void SanitizeNode(INode node)
    {
        if (node is not IElement element)
        {
            return;
        }

        var children = element.Children.ToList();
        foreach (var child in children)
        {
            SanitizeNode(child);
        }

        if (element.TagName is "BODY" or "HTML")
        {
            return;
        }

        if (DropWithChildren.Contains(element.TagName))
        {
            element.Remove();
            return;
        }

        if (element.TagName is "B")
        {
            ReplaceTag(element, "strong");
            return;
        }

        if (element.TagName is "I")
        {
            ReplaceTag(element, "em");
            return;
        }

        if (!Allowed.Contains(element.TagName))
        {
            element.OuterHtml = element.InnerHtml;
            return;
        }

        var names = element.Attributes.Select(a => a.Name).ToList();
        foreach (var name in names)
        {
            element.RemoveAttribute(name);
        }
    }

    private static void ReplaceTag(IElement element, string tag)
    {
        var names = element.Attributes.Select(a => a.Name).ToList();
        foreach (var name in names)
        {
            element.RemoveAttribute(name);
        }

        element.OuterHtml = $"<{tag}>{element.InnerHtml}</{tag}>";
    }

    private static string WebUtilityEncode(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
