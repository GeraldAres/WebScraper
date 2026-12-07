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
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
DevelopmentDotEnv.LoadIfDevelopment(builder.Configuration, builder.Environment);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));

builder.Services.Configure<ScrapingOptions>(builder.Configuration.GetSection(ScrapingOptions.SectionName));
builder.Services.Configure<GenericArticleSourceOptions>(builder.Configuration.GetSection(GenericArticleSourceOptions.SectionName));
builder.Services.AddProblemDetails();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    foreach (var address in builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
    {
        if (!System.Net.IPAddress.TryParse(address, out var proxy))
        {
            throw new InvalidOperationException($"ForwardedHeaders:KnownProxies contains an invalid IP address: {address}");
        }

        options.KnownProxies.Add(proxy);
    }

    foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
    {
        if (!System.Net.IPNetwork.TryParse(network, out var proxyNetwork))
        {
            throw new InvalidOperationException($"ForwardedHeaders:KnownNetworks contains an invalid IP network: {network}");
        }

        options.KnownIPNetworks.Add(proxyNetwork);
    }
});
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

app.UseForwardedHeaders();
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
app.MapGet("/api/config", (IConfiguration configuration) =>
{
    var url = configuration["Supabase:Url"];
    var anonKey = configuration["Supabase:AnonKey"];
    var validUrl = Uri.TryCreate(url, UriKind.Absolute, out var parsed)
        && parsed.Scheme == Uri.UriSchemeHttps;
    return Results.Ok(new
    {
        url = validUrl ? url : null,
        anonKey = validUrl ? anonKey : null
    });
});
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(NovelReader.Client._Imports).Assembly);
app.MapNovelApi();

app.Run();
