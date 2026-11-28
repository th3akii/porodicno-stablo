namespace PorodicnoStablo.Services;

// ASP.NET does not read .env, but the Chetah CLI does; this lets the app share the same connection string.
public static class DotEnv
{
    public static void Load(string directory)
    {
        var path = Path.Combine(directory, ".env");
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadLines(path))
        {
            if (line.TrimStart().StartsWith('#') || line.IndexOf('=') is not (> 0 and var eq)) continue;
            var key = line[..eq].Trim();
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, line[(eq + 1)..].Trim().Trim('"'));
        }
    }
}
