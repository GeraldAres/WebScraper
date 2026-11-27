using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping;

public sealed class NovelSourceResolver
{
    private readonly IReadOnlyList<INovelSource> _sources;

    public NovelSourceResolver(IEnumerable<INovelSource> sources)
    {
        _sources = sources.ToList();
    }

    public INovelSource Resolve(Uri url)
    {
        var source = _sources.FirstOrDefault(s => s.CanHandle(url));
        if (source is null)
        {
            throw new UnsupportedSourceException("No enabled source can handle this URL.");
        }

        return source;
    }

    public INovelSource ResolveByName(string name)
    {
        var source = _sources.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (source is null)
        {
            throw new UnsupportedSourceException($"Unknown source '{name}'.");
        }

        return source;
    }
}

public sealed class UnsupportedSourceException : InvalidOperationException
{
    public UnsupportedSourceException(string message) : base(message)
    {
    }
}
