using NovelReader.Server.Scraping;

namespace NovelReader.Tests;

public sealed class ChapterHtmlSanitizerTests
{
    [Fact]
    public void Drops_scripts_images_and_attributes()
    {
        var html = ChapterHtmlSanitizer.Sanitize(
            """<p onclick="alert(1)">Hello <script>alert(1)</script><img src="x"><a href="https://x">x</a></p>""");

        Assert.Contains("<p>", html);
        Assert.Contains("Hello", html);
        Assert.DoesNotContain("script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<a", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("x", html);
    }

    [Fact]
    public void Promotes_b_and_i_to_strong_and_em()
    {
        var html = ChapterHtmlSanitizer.Sanitize("<p><b>Bold</b> <i>Italic</i></p>");
        Assert.Contains("<strong>Bold</strong>", html);
        Assert.Contains("<em>Italic</em>", html);
    }
}
