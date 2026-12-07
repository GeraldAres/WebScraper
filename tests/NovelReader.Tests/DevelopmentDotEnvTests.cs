using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using NovelReader.Server.Configuration;

namespace NovelReader.Tests;

public sealed class DevelopmentDotEnvTests
{
    [Fact]
    public void LoadsOnlyPublicSettingsFromDevelopmentEnv()
    {
        using var root = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(root.Path, "NovelReader.sln"), string.Empty);
        File.WriteAllText(
            Path.Combine(root.Path, ".env"),
            "Supabase__Url=https://project.supabase.co\nSupabase__AnonKey=public-test-key\nOTHER_SETTING=ignored\n");

        var configuration = new ConfigurationManager();
        DevelopmentDotEnv.LoadIfDevelopment(configuration, CreateEnvironment(root.Path, Environments.Development));

        Assert.Equal("https://project.supabase.co", configuration["Supabase:Url"]);
        Assert.Equal("public-test-key", configuration["Supabase:AnonKey"]);
        Assert.Null(configuration["OTHER_SETTING"]);
    }

    [Fact]
    public void IgnoresNonHttpsUrlAndItsAnonKey()
    {
        using var root = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(root.Path, "NovelReader.sln"), string.Empty);
        File.WriteAllText(
            Path.Combine(root.Path, ".env"),
            "Supabase__Url=postgresql://not-a-secret\nSupabase__AnonKey=public-test-key\n");

        var configuration = new ConfigurationManager();
        DevelopmentDotEnv.LoadIfDevelopment(configuration, CreateEnvironment(root.Path, Environments.Development));

        Assert.Null(configuration["Supabase:Url"]);
        Assert.Null(configuration["Supabase:AnonKey"]);
    }

    [Fact]
    public void DoesNotReadEnvOutsideDevelopment()
    {
        using var root = new TemporaryDirectory();
        File.WriteAllText(Path.Combine(root.Path, "NovelReader.sln"), string.Empty);
        File.WriteAllText(
            Path.Combine(root.Path, ".env"),
            "Supabase__Url=https://project.supabase.co\nSupabase__AnonKey=public-test-key\n");

        var configuration = new ConfigurationManager();
        DevelopmentDotEnv.LoadIfDevelopment(configuration, CreateEnvironment(root.Path, Environments.Production));

        Assert.Null(configuration["Supabase:Url"]);
        Assert.Null(configuration["Supabase:AnonKey"]);
    }

    private static IHostEnvironment CreateEnvironment(string contentRoot, string name) => new TestHostEnvironment
    {
        EnvironmentName = name,
        ContentRootPath = contentRoot,
        ContentRootFileProvider = new NullFileProvider(),
        ApplicationName = "NovelReader.Tests"
    };

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = string.Empty;
        public string ApplicationName { get; set; } = string.Empty;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"novelreader-dotenv-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
