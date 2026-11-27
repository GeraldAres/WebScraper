namespace NovelReader.Server.Scraping;

public interface ISourceHttpClient
{
    Task<string> GetStringAsync(Uri url, CancellationToken cancellationToken);
}

public sealed class SourceFetchException : InvalidOperationException
{
    public SourceFetchException(string message) : base(message)
    {
    }
}
