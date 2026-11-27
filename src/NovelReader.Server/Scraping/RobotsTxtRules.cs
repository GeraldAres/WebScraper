namespace NovelReader.Server.Scraping;

public sealed class RobotsTxtRules
{
    private readonly List<(bool Allow, string Path)> _rules = [];

    public static RobotsTxtRules Parse(string text, string userAgent)
    {
        var rules = new RobotsTxtRules();
        var applicable = false;
        var inStar = false;
        var inExact = false;
        var token = userAgent.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault() ?? userAgent;

        using var reader = new StringReader(text);
        while (reader.ReadLine() is { } raw)
        {
            var line = raw.Split('#')[0].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var colon = line.IndexOf(':');
            if (colon < 0)
            {
                continue;
            }

            var field = line[..colon].Trim();
            var value = line[(colon + 1)..].Trim();

            if (field.Equals("User-agent", StringComparison.OrdinalIgnoreCase))
            {
                applicable = false;
                if (value == "*")
                {
                    inStar = true;
                    applicable = !inExact;
                }
                else if (token.Contains(value, StringComparison.OrdinalIgnoreCase)
                         || value.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    inExact = true;
                    applicable = true;
                    if (inStar)
                    {
                        rules._rules.Clear();
                    }
                }
                continue;
            }

            if (!applicable)
            {
                continue;
            }

            if (field.Equals("Disallow", StringComparison.OrdinalIgnoreCase))
            {
                rules._rules.Add((false, value));
            }
            else if (field.Equals("Allow", StringComparison.OrdinalIgnoreCase))
            {
                rules._rules.Add((true, value));
            }
        }

        return rules;
    }

    public bool IsAllowed(string pathAndQuery)
    {
        var path = string.IsNullOrEmpty(pathAndQuery) ? "/" : pathAndQuery;
        (bool Allow, string Path)? best = null;
        foreach (var rule in _rules)
        {
            if (rule.Path.Length == 0)
            {
                continue;
            }

            if (!path.StartsWith(rule.Path, StringComparison.Ordinal))
            {
                continue;
            }

            if (best is null || rule.Path.Length > best.Value.Path.Length)
            {
                best = rule;
            }
        }

        return best is not { Allow: false };
    }
}
