using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Services;

public sealed class ResolvedNovelCache
{
    public ResolveNovelResponse? Current { get; private set; }

    public void Set(ResolveNovelResponse response) => Current = response;

    public ResolveNovelResponse? Get(string sourceName, string sourceId) =>
        Current is not null
        && string.Equals(Current.Metadata.SourceName, sourceName, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Current.Metadata.SourceId, sourceId, StringComparison.OrdinalIgnoreCase)
            ? Current
            : null;
}
