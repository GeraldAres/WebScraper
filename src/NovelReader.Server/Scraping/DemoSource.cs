using System.Collections.Concurrent;
using System.Text.Json;
using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Scraping;

public sealed class DemoSource : INovelSource
{
    public const string DemoHost = "demo.local";
    private const string SourceName = "demo";
    private static readonly IReadOnlyDictionary<string, DemoNovel> Novels = LoadFixtures();

    private readonly HostRateLimiter _rateLimiter;
    private readonly ConcurrentDictionary<string, int> _attempts = new(StringComparer.Ordinal);

    public DemoSource(HostRateLimiter rateLimiter)
    {
        _rateLimiter = rateLimiter;
    }

    public string Name => SourceName;

    public bool CanHandle(Uri url) =>
        string.Equals(url.IdnHost, DemoHost, StringComparison.OrdinalIgnoreCase)
        && TryGetNovelId(url, out _);

    public async Task<NovelMetadata> GetMetadataAsync(Uri url, CancellationToken ct)
    {
        using var lease = await _rateLimiter.AcquireAsync(DemoHost, ct);
        var novel = GetNovel(RequireNovelId(url));
        return new NovelMetadata
        {
            SourceName = SourceName,
            SourceId = novel.Id,
            Title = novel.Title,
            Author = novel.Author,
            SourceUrl = BuildNovelUrl(novel.Id).ToString()
        };
    }

    public async Task<IReadOnlyList<ChapterRef>> GetChapterListAsync(Uri url, CancellationToken ct)
    {
        using var lease = await _rateLimiter.AcquireAsync(DemoHost, ct);
        var novel = GetNovel(RequireNovelId(url));
        return novel.Chapters.Select((chapter, index) => new ChapterRef
        {
            SourceName = SourceName,
            NovelId = novel.Id,
            ChapterId = chapter.Id,
            Title = chapter.Title,
            Index = index
        }).ToList();
    }

    public async Task<ChapterContent> GetChapterAsync(ChapterRef chapter, CancellationToken ct)
    {
        using var lease = await _rateLimiter.AcquireAsync(DemoHost, ct);
        if (!string.Equals(chapter.SourceName, SourceName, StringComparison.OrdinalIgnoreCase))
        {
            throw new SourceFetchException("Chapter does not belong to the development demo source.");
        }

        var novel = GetNovel(chapter.NovelId);
        var sourceChapter = novel.Chapters.FirstOrDefault(item => item.Id == chapter.ChapterId)
            ?? throw new SourceFetchException("The requested demo chapter does not exist.");
        var attemptKey = $"{novel.Id}:{sourceChapter.Id}";
        var attempt = _attempts.AddOrUpdate(attemptKey, 1, (_, count) => count + 1);
        if (attempt <= sourceChapter.FailFirstAttempts)
        {
            throw new SourceFetchException($"Demo failure on attempt {attempt} for {sourceChapter.Title}.");
        }

        return new ChapterContent
        {
            Chapter = chapter,
            Html = ChapterHtmlSanitizer.Sanitize(sourceChapter.Html)
        };
    }

    private static DemoNovel GetNovel(string id) =>
        Novels.TryGetValue(id, out var novel)
            ? novel
            : throw new SourceFetchException("The requested demo novel does not exist.");

    private static string RequireNovelId(Uri url) =>
        TryGetNovelId(url, out var id)
            ? id
            : throw new SourceFetchException("The demo URL must use /novels/{id}.");

    private static bool TryGetNovelId(Uri url, out string id)
    {
        const string prefix = "/novels/";
        var segments = url.AbsolutePath.TrimEnd('/').Split('/');
        if (url.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && segments.Length == 3
            && Uri.UnescapeDataString(segments[2]) is { Length: > 0 } candidate)
        {
            id = candidate;
            return true;
        }

        id = "";
        return false;
    }

    private static Uri BuildNovelUrl(string id) => new($"https://{DemoHost}/novels/{Uri.EscapeDataString(id)}");

    private static IReadOnlyDictionary<string, DemoNovel> LoadFixtures()
    {
        var assembly = typeof(DemoSource).Assembly;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var result = new Dictionary<string, DemoNovel>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in new[] { "lantern", "orchard" })
        {
            var resourceName = $"NovelReader.Server.Fixtures.Demo.{id}.json";
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Missing embedded demo fixture: {resourceName}");
            var novel = JsonSerializer.Deserialize<DemoNovel>(stream, options)
                ?? throw new InvalidOperationException($"Invalid embedded demo fixture: {resourceName}");
            if (novel.Id != id || novel.Chapters.Count != 30)
            {
                throw new InvalidOperationException($"Demo fixture {resourceName} must contain exactly 30 chapters.");
            }
            result.Add(novel.Id, novel);
        }

        return result;
    }

    private sealed class DemoNovel
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public required string Author { get; init; }
        public required List<DemoChapter> Chapters { get; init; }
    }

    private sealed class DemoChapter
    {
        public required string Id { get; init; }
        public required string Title { get; init; }
        public required string Html { get; init; }
        public int FailFirstAttempts { get; init; }
    }
}
