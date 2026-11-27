using NovelReader.Server.Scraping;

namespace NovelReader.Tests.Support;

internal sealed class MapSourceHttpClient : ISourceHttpClient
{
    public MapSourceHttpClient(Dictionary<string, string> pages)
    {
        Pages = pages;
    }

    public Dictionary<string, string> Pages { get; }

    public List<Uri> Requests { get; } = [];

    public Task<string> GetStringAsync(Uri url, CancellationToken cancellationToken)
    {
        Requests.Add(url);
        if (!Pages.TryGetValue(url.ToString(), out var body))
        {
            throw new SourceFetchException("The requested page was not found.");
        }

        return Task.FromResult(body);
    }
}
