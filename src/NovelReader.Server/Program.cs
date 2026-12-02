using NovelReader.Client.Downloads;
using NovelReader.Client.Services;
using NovelReader.Server.Components;
using NovelReader.Server.Configuration;
using NovelReader.Server.Endpoints;
using NovelReader.Server.Scraping;
using NovelReader.Server.Scraping.Gutenberg;
using NovelReader.Server.Scraping.Wikisource;
using NovelReader.Server.Security;
using NovelReader.Shared.Contracts;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));

builder.Services.Configure<ScrapingOptions>(builder.Configuration.GetSection(ScrapingOptions.SectionName));
builder.Services.Configure<GenericArticleSourceOptions>(builder.Configuration.GetSection(GenericArticleSourceOptions.SectionName));
builder.Services.AddProblemDetails();
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<NetworkStatusService>();
builder.Services.AddScoped<ResolvedNovelCache>();
builder.Services.AddScoped<OfflineStore>();
builder.Services.AddScoped<ChapterDownloadClient>();
builder.Services.AddScoped<DownloadJobRunner>();
builder.Services.AddScoped<LibraryDownloadService>();
builder.Services.AddScoped(_ => new HttpClient());

builder.Services.AddSingleton<UrlSafetyGuard>();
builder.Services.AddSingleton<HostRateLimiter>();
builder.Services.AddSingleton<IRobotsTxtChecker, RobotsTxtService>();
builder.Services.AddSingleton<ISourceHttpClient, PoliteSourceHttpClient>();
builder.Services.AddSingleton<INovelSource, GutenbergSource>();
builder.Services.AddSingleton<INovelSource, WikisourceSource>();
builder.Services.AddSingleton<INovelSource, WikipediaSource>();
builder.Services.AddSingleton<INovelSource, GenericArticleSource>();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<INovelSource, DemoSource>();
}
builder.Services.AddSingleton<NovelSourceResolver>();

builder.Services.AddHttpClient("scraping", (sp, client) =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ScrapingOptions>>().Value;
    client.Timeout = TimeSpan.FromMinutes(2);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
    client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,text/plain;q=0.9,*/*;q=0.8");
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    AutomaticDecompression = System.Net.DecompressionMethods.All
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.UseAntiforgery();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(NovelReader.Client._Imports).Assembly);
app.MapNovelApi();

app.Run();
