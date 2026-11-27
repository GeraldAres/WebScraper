using System.Net.Http.Json;
using NovelReader.Shared.Contracts;

namespace NovelReader.Client.Services;

public sealed class ChapterDownloadClient
{
    private readonly HttpClient _http;

    public ChapterDownloadClient(HttpClient http)
    {
        _http = http;
    }

    public async Task<ChapterContent> FetchAsync(ChapterRef chapter, CancellationToken cancellationToken)
    {
        using var response = await _http.PostAsJsonAsync(
            "api/chapters/fetch",
            new FetchChapterRequest
            {
                SourceName = chapter.SourceName,
                Chapter = chapter
            },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var problem = await response.Content.ReadFromJsonAsync<ApiProblem>(cancellationToken);
            throw new InvalidOperationException(problem?.Detail ?? problem?.Title ?? "Chapter download failed.");
        }

        var content = await response.Content.ReadFromJsonAsync<ChapterContent>(cancellationToken);
        return content ?? throw new InvalidOperationException("The server returned an empty chapter.");
    }
}
