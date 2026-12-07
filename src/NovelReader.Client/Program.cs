using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NovelReader.Client.Downloads;
using NovelReader.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});
builder.Services.AddScoped<ThemeService>();
builder.Services.AddScoped<IThemeService>(sp => sp.GetRequiredService<ThemeService>());
builder.Services.AddScoped<NetworkStatusService>();
builder.Services.AddScoped<ResolvedNovelCache>();
builder.Services.AddScoped<OfflineStore>();
builder.Services.AddScoped<IOfflineStore>(sp => sp.GetRequiredService<OfflineStore>());
builder.Services.AddScoped<ChapterDownloadClient>();
builder.Services.AddScoped<DownloadJobRunner>();
builder.Services.AddScoped<LibraryDownloadService>();
builder.Services.AddScoped<IDownloadService>(sp => sp.GetRequiredService<LibraryDownloadService>());
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IAuthService>(sp => sp.GetRequiredService<AuthService>());
builder.Services.AddScoped<ICloudLibraryService, SupabaseRestCloudLibraryService>();
builder.Services.AddScoped<CloudSyncService>();
builder.Services.AddScoped<ISyncService>(sp => sp.GetRequiredService<CloudSyncService>());
builder.Services.AddScoped<IToastService, ToastService>();

await builder.Build().RunAsync();
