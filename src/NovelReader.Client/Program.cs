using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NovelReader.Client.Downloads;
using NovelReader.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<NetworkStatusService>();
builder.Services.AddScoped<ResolvedNovelCache>();
builder.Services.AddScoped<OfflineStore>();
builder.Services.AddScoped<ChapterDownloadClient>();
builder.Services.AddScoped<DownloadJobRunner>();
builder.Services.AddScoped<LibraryDownloadService>();

await builder.Build().RunAsync();
