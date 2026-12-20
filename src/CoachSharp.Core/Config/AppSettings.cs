using System.Text.Json.Serialization;

namespace CoachSharp.Core.Config;

/// <summary>Minimal read-only projection of ClipSharp's shared settings.json.</summary>
public sealed class AppSettings
{
    [JsonPropertyName("csgo_dir_override")] public string CsgoDirOverride { get; set; } = "";
    [JsonPropertyName("archive_root")] public string ArchiveRoot { get; set; } = "";
}
