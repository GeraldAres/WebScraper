using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace NovelReader.Server.Configuration;

internal static class DevelopmentDotEnv
{
    private static readonly IReadOnlyDictionary<string, string> PublicSettings = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Supabase__Url"] = "Supabase:Url",
        ["Supabase__AnonKey"] = "Supabase:AnonKey"
    };

    public static void LoadIfDevelopment(IConfigurationManager configuration, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        var solutionRoot = FindSolutionRoot(environment.ContentRootPath);
        if (solutionRoot is null)
        {
            return;
        }

        var missingSettings = PublicSettings.Values
            .Where(key => string.IsNullOrWhiteSpace(configuration[key]))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (missingSettings.Count == 0)
        {
            return;
        }

        var values = ReadPublicSettings(Path.Combine(solutionRoot.FullName, ".env"), missingSettings);
        configuration.AddInMemoryCollection(values);
    }

    private static DirectoryInfo? FindSolutionRoot(string contentRoot)
    {
        DirectoryInfo? directory = new(contentRoot);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "NovelReader.sln")))
            {
                return directory;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static IReadOnlyDictionary<string, string?> ReadPublicSettings(
        string path,
        IReadOnlySet<string> missingSettings)
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path))
        {
            return values;
        }

        var lineNumber = 0;
        foreach (var rawLine in File.ReadLines(path))
        {
            lineNumber++;
            var line = rawLine.AsSpan().Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = line[..separator].Trim().ToString();
            if (!PublicSettings.TryGetValue(name, out var configurationKey))
            {
                continue;
            }

            if (!missingSettings.Contains(configurationKey))
            {
                continue;
            }

            var value = line[(separator + 1)..].Trim();
            if (value.Length > 0 && (value[0] == '"' || value[0] == '\''))
            {
                if (value.Length < 2 || value[^1] != value[0])
                {
                    throw new InvalidDataException($"Malformed quoted value for {name} on .env line {lineNumber}.");
                }

                value = value[1..^1];
            }

            if (value.IsEmpty)
            {
                continue;
            }

            if (configurationKey == "Supabase:Url"
                && !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine(
                    "Ignoring local Supabase configuration: Supabase__Url must be an HTTPS API URL, not a database connection string.");
                return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            }

            var settingValue = value.ToString();
            if (configurationKey == "Supabase:Url"
                && (!Uri.TryCreate(settingValue, UriKind.Absolute, out var parsed)
                    || parsed.Scheme != Uri.UriSchemeHttps
                    || !string.IsNullOrEmpty(parsed.UserInfo)))
            {
                Console.Error.WriteLine(
                    "Ignoring local Supabase configuration: Supabase__Url must be an HTTPS API URL without user information.");
                return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            }

            if (!values.TryAdd(configurationKey, settingValue))
            {
                throw new InvalidDataException($"Duplicate {name} entry in .env.");
            }
        }

        return values;
    }
}
