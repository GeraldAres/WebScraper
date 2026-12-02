namespace NovelReader.Server.Configuration;

public sealed class ScrapingOptions
{
    public const string SectionName = "Scraping";

    public string UserAgent { get; set; } =
        "WebNovelOfflineReader/0.1 (educational; public-domain sources; contact: local-dev)";

    public int PerHostDelayMs { get; set; } = 1500;

    public int JitterMs { get; set; } = 250;

    public int MaxConcurrencyPerHost { get; set; } = 1;

    public int RobotsTimeoutMs { get; set; } = 5000;

    public int MaxRedirects { get; set; } = 5;

    public string[] AllowedHosts { get; set; } =
    [
        "gutenberg.org",
        "www.gutenberg.org",
        "en.wikisource.org",
        "www.wikisource.org"
    ];
}
