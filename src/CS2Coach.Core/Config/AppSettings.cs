using System.Text.Json.Serialization;

namespace CS2Clipper.Core.Config;

/// <summary>Minimal read-only projection of CS2Clipper's shared settings.json.</summary>
public sealed class AppSettings
{
    [JsonPropertyName("csgo_dir_override")] public string CsgoDirOverride { get; set; } = "";
    [JsonPropertyName("archive_root")] public string ArchiveRoot { get; set; } = "";
}
