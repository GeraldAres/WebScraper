namespace NovelReader.Server.Scraping;

public interface IRobotsTxtChecker
{
    Task EnsureAllowedAsync(Uri url, CancellationToken cancellationToken);
}

public sealed class RobotsDisallowedException : InvalidOperationException
{
    public RobotsDisallowedException(string message) : base(message)
    {
    }
}
