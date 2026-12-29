namespace CoachSharp.Linux;

/// <summary>The embedded pages, served under <c>app://coachsharp/</c>.</summary>
internal static class Assets
{
    public const string Origin = "app://coachsharp/";

    public static byte[]? Read(string name)
    {
        var asm = typeof(Assets).Assembly;
        // MSBuild on Windows leaves backslashes from %(RecursiveDir) in the resource name
        var resource = asm.GetManifestResourceNames().FirstOrDefault(n => n.Replace('\\', '/') == name);
        if (resource == null) return null;
        using var stream = asm.GetManifestResourceStream(resource)!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    public static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".html" => "text/html",
        ".js" => "text/javascript",
        ".css" => "text/css",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        ".ico" => "image/x-icon",
        ".json" => "application/json",
        ".woff2" => "font/woff2",
        _ => "application/octet-stream",
    };
}
