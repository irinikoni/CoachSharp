using System.Text.Json;
using System.Text.Json.Serialization;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Win32;

namespace CoachSharp.App;

public sealed class CoachAppSettings
{
    [JsonPropertyName("overlay_enabled")] public bool OverlayEnabled { get; set; } = true;
    [JsonPropertyName("overlay_corner")] public string OverlayCorner { get; set; } = "right-top"; // right-top | right-mid | left-top
    [JsonPropertyName("gsi_enabled")] public bool GsiEnabled { get; set; } = true;
    [JsonPropertyName("gsi_port")] public int GsiPort { get; set; } = Cs2GsiListener.DefaultCoachPort;
    [JsonPropertyName("gsi_token")] public string GsiToken { get; set; } = "";
    [JsonPropertyName("win_x")] public int? WinX { get; set; }
    [JsonPropertyName("win_y")] public int? WinY { get; set; }
    [JsonPropertyName("win_w")] public int WinW { get; set; } = 1240;
    [JsonPropertyName("win_h")] public int WinH { get; set; } = 820;
    [JsonPropertyName("auto_import_enabled")] public bool AutoImportEnabled { get; set; } = true;
    [JsonPropertyName("backup_demos_dir")] public string BackupDemosDir { get; set; } = "";
}

public sealed record CoachOverlayStateDto(
    [property: JsonPropertyName("overlay_enabled")] bool OverlayEnabled,
    [property: JsonPropertyName("overlay_corner")] string OverlayCorner,
    [property: JsonPropertyName("gsi_enabled")] bool GsiEnabled,
    [property: JsonPropertyName("gsi_running")] bool GsiRunning,
    [property: JsonPropertyName("gsi_port")] int GsiPort,
    [property: JsonPropertyName("gsi_cfg_installed")] bool GsiConfigInstalled,
    [property: JsonPropertyName("gsi_map")] string? GsiMap,
    [property: JsonPropertyName("gsi_round_phase")] string? GsiRoundPhase,
    [property: JsonPropertyName("gsi_error")] string? GsiError,
    [property: JsonPropertyName("clipper_detected")] bool ClipperDetected = false,
    [property: JsonPropertyName("clipper_reason")] string ClipperReason = "",
    [property: JsonPropertyName("auto_import_active")] bool AutoImportActive = false,
    [property: JsonPropertyName("auto_import_enabled")] bool AutoImportEnabled = true,
    [property: JsonPropertyName("auto_import_count")] int AutoImportCount = 0,
    [property: JsonPropertyName("backup_count")] int BackupCount = 0,
    [property: JsonPropertyName("backup_dir")] string BackupDir = "");

public sealed record CoachScanResultDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("scanned")] int Scanned,
    [property: JsonPropertyName("skipped")] int Skipped,
    [property: JsonPropertyName("failed")] int Failed,
    [property: JsonPropertyName("archive_dir")] string ArchiveDir,
    [property: JsonPropertyName("message")] string Message);

public sealed record CoachLiveRoundDto(
    [property: JsonPropertyName("round")] int Round,
    [property: JsonPropertyName("map")] string Map,
    [property: JsonPropertyName("team")] string Team,
    [property: JsonPropertyName("won")] bool? Won,
    [property: JsonPropertyName("kills")] int Kills,
    [property: JsonPropertyName("headshots")] int Headshots,
    [property: JsonPropertyName("damage")] int Damage,
    [property: JsonPropertyName("died")] bool Died,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("headline")] string Headline,
    [property: JsonPropertyName("issues")] List<string> Issues,
    [property: JsonPropertyName("tip")] string? Tip);

[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(CoachAppSettings))]
[JsonSerializable(typeof(CoachOverlayStateDto))]
[JsonSerializable(typeof(CoachScanResultDto))]
[JsonSerializable(typeof(CoachLiveRoundDto))]
[JsonSerializable(typeof(List<CoachLiveRoundDto>))]
public sealed partial class CoachJsonContext : JsonSerializerContext;

internal static class CoachPaths
{
    public static string GetCoachDataDir()
    {
        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var dir = Path.Combine(localApp, "CoachSharp");
        var legacy = Path.Combine(localApp, "CS2Coach");
        if (!File.Exists(Path.Combine(dir, "settings.json")) && File.Exists(Path.Combine(legacy, "settings.json")))
            return legacy;
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetSettingsPath() => Path.Combine(GetCoachDataDir(), "settings.json");

    /// <summary>
    /// Shares ClipSharp's <c>matches.db</c> when ClipSharp is known on this PC;
    /// otherwise uses standalone <c>%LOCALAPPDATA%\CoachSharp\matches.db</c>.
    /// </summary>
    public static string GetSharedLedgerDbPath()
    {
        var clipperDb = Path.Combine(SteamEnvironment.GetAppDataDir(), "matches.db");
        if (File.Exists(clipperDb) || File.Exists(GetSharedClipperSettingsPath()))
            return clipperDb;
        return Path.Combine(GetCoachDataDir(), "matches.db");
    }

    public static string GetBackupDemosDir(CoachAppSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.BackupDemosDir)
            ? settings.BackupDemosDir
            : Path.Combine(GetCoachDataDir(), "demos");

    /// <summary>Reads ClipSharp's settings.json for shared paths (demo archive / csgo override).</summary>
    public static string GetSharedClipperSettingsPath() => Path.Combine(SteamEnvironment.GetAppDataDir(), "settings.json");

    public static CoachAppSettings LoadSettings()
    {
        try
        {
            var p = GetSettingsPath();
            if (File.Exists(p))
            {
                var json = File.ReadAllText(p);
                var s = JsonSerializer.Deserialize(json, CoachJsonContext.Default.CoachAppSettings);
                if (s != null)
                {
                    if (string.IsNullOrWhiteSpace(s.GsiToken)) s.GsiToken = Cs2GsiListener.GenerateAuthToken();
                    return s;
                }
            }
        }
        catch { }
        var def = new CoachAppSettings { GsiToken = Cs2GsiListener.GenerateAuthToken() };
        SaveSettings(def);
        return def;
    }

    public static void SaveSettings(CoachAppSettings s)
    {
        try
        {
            var p = GetSettingsPath();
            var tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(s, CoachJsonContext.Default.CoachAppSettings));
            File.Move(tmp, p, overwrite: true);
        }
        catch { }
    }
}
