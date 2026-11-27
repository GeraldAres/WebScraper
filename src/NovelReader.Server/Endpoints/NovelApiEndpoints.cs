using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using NovelReader.Server.Scraping;
using NovelReader.Server.Security;
using NovelReader.Shared.Contracts;

namespace NovelReader.Server.Endpoints;

public static class NovelApiEndpoints
{
    public static IEndpointRouteBuilder MapNovelApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").DisableAntiforgery();
        api.MapPost("/novels/resolve", ResolveAsync);
        api.MapPost("/chapters/fetch", FetchAsync);
        return app;
    }

    private static async Task<Results<Ok<ResolveNovelResponse>, ProblemHttpResult>> ResolveAsync(
        ResolveNovelRequest request,
        UrlSafetyGuard guard,
        NovelSourceResolver resolver,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("NovelApi");
        if (string.IsNullOrWhiteSpace(request.Url))
        {
            return TypedProblem(StatusCodes.Status400BadRequest, "Invalid URL", "A url is required.");
        }

        try
        {
            var uri = guard.EnsureAllowedUrl(request.Url);
            var source = resolver.Resolve(uri);
            logger.LogInformation("Resolving {Url} with source {Source}", uri, source.Name);
            var metadata = await source.GetMetadataAsync(uri, cancellationToken);
            var chapters = await source.GetChapterListAsync(uri, cancellationToken);
            return TypedResults.Ok(new ResolveNovelResponse
            {
                Metadata = metadata,
                Chapters = chapters
            });
        }
        catch (Exception ex)
        {
            return MapException(ex, logger);
        }
    }

    private static async Task<Results<Ok<ChapterContent>, ProblemHttpResult>> FetchAsync(
        FetchChapterRequest request,
        NovelSourceResolver resolver,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("NovelApi");
        if (string.IsNullOrWhiteSpace(request.SourceName) || request.Chapter is null)
        {
            return TypedProblem(StatusCodes.Status400BadRequest, "Invalid chapter request", "sourceName and chapter are required.");
        }

        try
        {
            var source = resolver.ResolveByName(request.SourceName);
            logger.LogInformation(
                "Fetching chapter {Chapter} of {Novel} from {Source}",
                request.Chapter.ChapterId,
                request.Chapter.NovelId,
                source.Name);
            var content = await source.GetChapterAsync(request.Chapter, cancellationToken);
            return TypedResults.Ok(content);
        }
        catch (Exception ex)
        {
            return MapException(ex, logger);
        }
    }

    private static ProblemHttpResult MapException(Exception ex, ILogger logger)
    {
        switch (ex)
        {
            case UrlNotAllowedException:
                logger.LogWarning(ex, "Rejected URL");
                return TypedProblem(StatusCodes.Status400BadRequest, "URL not allowed", ex.Message);
            case UnsupportedSourceException:
                logger.LogWarning(ex, "Unsupported source");
                return TypedProblem(StatusCodes.Status400BadRequest, "Source unsupported", ex.Message);
            case RobotsDisallowedException:
                logger.LogInformation(ex, "robots.txt blocked a fetch");
                return TypedProblem(StatusCodes.Status403Forbidden, "Blocked by robots.txt", ex.Message);
            case SourceFetchException:
                logger.LogWarning(ex, "Source fetch failed");
                var status = ex.Message.Contains("not found", StringComparison.OrdinalIgnoreCase)
                    ? StatusCodes.Status404NotFound
                    : StatusCodes.Status502BadGateway;
                return TypedProblem(status, "Source error", ex.Message);
            default:
                logger.LogError(ex, "Unexpected error while talking to a novel source");
                return TypedProblem(StatusCodes.Status500InternalServerError, "Unexpected error", "The novel could not be resolved.");
        }
    }

    private static ProblemHttpResult TypedProblem(int status, string title, string detail) =>
        TypedResults.Problem(new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.io/{status}"
        });
}
