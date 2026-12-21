using System.Text.RegularExpressions;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class UiTokenTests
{
    /// <summary>An undefined CSS variable fails silently (text just loses its colour), so check it here.</summary>
    [Fact]
    public void EveryCssVariableUsedByTheUi_IsDefined()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "CoachSharp.slnx"))) dir = dir.Parent;
        if (dir == null) return; // running outside the repo

        var source = string.Join(" ", Directory
            .EnumerateFiles(Path.Combine(dir.FullName, "src", "CoachSharp.App", "wwwroot"), "*.*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".css" or ".js" or ".html")
            .Select(File.ReadAllText));

        // Defined as "--name: value" in CSS/inline styles, or via setProperty("--name", value).
        var defined = Regex.Matches(source, @"(?<!var\()(--[\w-]+)[""']?\s*[:,]").Select(m => m.Groups[1].Value).ToHashSet();
        var used = Regex.Matches(source, @"var\((--[\w-]+)").Select(m => m.Groups[1].Value).ToHashSet();

        Assert.NotEmpty(used);
        Assert.Empty(used.Except(defined));
    }
}
