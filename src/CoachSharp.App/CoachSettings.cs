using System.Text.Json;
using System.Text.Json.Serialization;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Suite;
using CoachSharp.Core.Win32;

namespace CoachSharp.App;

public sealed class CoachAppSettings
{
    [JsonPropertyName("overlay_enabled")] public bool OverlayEnabled { get; set; } = true;
    [JsonPropertyName("overlay_corner")] public string OverlayCorner { get; set; } = "right-top"; // right-top | right-mid | left-top
    [JsonPropertyName("overlay_hotkey")] public string OverlayHotkey { get; set; } = "Ctrl+Alt+O";
    [JsonPropertyName("freezetime_tip_enabled")] public bool FreezetimeTipEnabled { get; set; } = true;
    [JsonPropertyName("gsi_enabled")] public bool GsiEnabled { get; set; } = true;
    [JsonPropertyName("gsi_port")] public int GsiPort { get; set; } = Cs2GsiListener.DefaultCoachPort;
    [JsonPropertyName("gsi_token")] public string GsiToken { get; set; } = "";
    [JsonPropertyName("win_x")] public int? WinX { get; set; }
    [JsonPropertyName("win_y")] public int? WinY { get; set; }
    [JsonPropertyName("win_w")] public int WinW { get; set; } = 1240;
    [JsonPropertyName("win_h")] public int WinH { get; set; } = 820;
    [JsonPropertyName("auto_import_enabled")] public bool AutoImportEnabled { get; set; } = true;
    [JsonPropertyName("backup_demos_enabled")] public bool BackupDemosEnabled { get; set; } = true;
    [JsonPropertyName("backup_demos_dir")] public string BackupDemosDir { get; set; } = "";
    [JsonPropertyName("csgo_dir_override")] public string CsgoDirOverride { get; set; } = "";
    [JsonPropertyName("launch_on_boot")] public bool LaunchOnBoot { get; set; }
}

public sealed record CoachDisplayInfoDto(
    [property: JsonPropertyName("monitor_width")] int MonitorWidth,
    [property: JsonPropertyName("monitor_height")] int MonitorHeight,
    [property: JsonPropertyName("dpi_scale")] double DpiScale,
    [property: JsonPropertyName("dpi_pct")] int DpiPct,
    [property: JsonPropertyName("cs2_detected")] bool Cs2Detected,
    [property: JsonPropertyName("viewport_width")] int ViewportWidth,
    [property: JsonPropertyName("viewport_height")] int ViewportHeight,
    [property: JsonPropertyName("aspect_label")] string AspectLabel,
    [property: JsonPropertyName("resolved_zone")] string ResolvedZone,
    [property: JsonPropertyName("effective_scale")] double EffectiveScale,
    [property: JsonPropertyName("shifted_for_safety")] bool ShiftedForSafety,
    [property: JsonPropertyName("cs2_video_res")] string? Cs2VideoRes = null);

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
    [property: JsonPropertyName("backup_dir")] string BackupDir = "",
    [property: JsonPropertyName("hotkey_status")] string HotkeyStatus = "disabled",
    [property: JsonPropertyName("hotkey_text")] string HotkeyText = "Ctrl+Alt+O",
    [property: JsonPropertyName("freezetime_tip_enabled")] bool FreezetimeTipEnabled = true,
    [property: JsonPropertyName("display_info")] CoachDisplayInfoDto? DisplayInfo = null);

public sealed record CoachScanResultDto(
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("scanned")] int Scanned,
    [property: JsonPropertyName("skipped")] int Skipped,
    [property: JsonPropertyName("failed")] int Failed,
    [property: JsonPropertyName("message")] string Message);

public sealed record CoachLiveRoundDto(
    [property: JsonPropertyName("round")] int Round,
    [property: JsonPropertyName("map")] string Map,
    [property: JsonPropertyName("team")] string Team,
    [property: JsonPropertyName("won")] bool? Won,
    [property: JsonPropertyName("kills")] int Kills,
    [property: JsonPropertyName("headshots")] int Headshots,
    [property: JsonPropertyName("damage")] int? Damage,
    [property: JsonPropertyName("died")] bool Died,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("headline")] string Headline,
    [property: JsonPropertyName("issues")] List<string> Issues,
    [property: JsonPropertyName("tip")] string? Tip);

public sealed record CoachLiveBuyDto(
    [property: JsonPropertyName("round")] int Round,
    [property: JsonPropertyName("map")] string Map,
    [property: JsonPropertyName("team")] string Team,
    [property: JsonPropertyName("is_pistol_round")] bool IsPistolRound,
    [property: JsonPropertyName("start_wealth")] int StartWealth,
    [property: JsonPropertyName("current_money")] int CurrentMoney,
    [property: JsonPropertyName("equip_value")] int EquipValue,
    [property: JsonPropertyName("target_spend")] int TargetSpend,
    [property: JsonPropertyName("reserve_floor")] int ReserveFloor,
    [property: JsonPropertyName("loss_streak")] int LossStreak,
    [property: JsonPropertyName("next_loss_bonus")] int NextLossBonus,
    [property: JsonPropertyName("buy_call")] string BuyCall,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("action_headline")] string ActionHeadline,
    [property: JsonPropertyName("checklist")] List<string> Checklist,
    [property: JsonPropertyName("historical_tip")] string? HistoricalTip);

public sealed record CoachLiveDeathDto(
    [property: JsonPropertyName("round")] int Round,
    [property: JsonPropertyName("map")] string Map,
    [property: JsonPropertyName("team")] string Team,
    [property: JsonPropertyName("kills")] int Kills,
    [property: JsonPropertyName("damage")] int? Damage,
    [property: JsonPropertyName("money")] int Money,
    [property: JsonPropertyName("loss_streak")] int LossStreak,
    [property: JsonPropertyName("next_loss_bonus")] int NextLossBonus,
    [property: JsonPropertyName("projected_next_cash")] int ProjectedNextCash,
    [property: JsonPropertyName("next_buy_forecast")] string NextBuyForecast,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("headline")] string Headline,
    [property: JsonPropertyName("issues")] List<string> Issues,
    [property: JsonPropertyName("tip")] string? Tip);

[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(CoachAppSettings))]
[JsonSerializable(typeof(CoachDisplayInfoDto))]
[JsonSerializable(typeof(CoachOverlayStateDto))]
[JsonSerializable(typeof(CoachScanResultDto))]
[JsonSerializable(typeof(CoachLiveRoundDto))]
[JsonSerializable(typeof(List<CoachLiveRoundDto>))]
[JsonSerializable(typeof(CoachLiveBuyDto))]
[JsonSerializable(typeof(CoachLiveDeathDto))]
[JsonSerializable(typeof(SuitePointerDto))]
[JsonSerializable(typeof(SuiteActionDto))]
public sealed partial class CoachJsonContext : JsonSerializerContext;

internal sealed record OverlayDisplaySnapshot(
    int MonitorWidth,
    int MonitorHeight,
    double DpiScale,
    int DpiPct,
    bool Cs2Detected,
    int ViewportWidth,
    int ViewportHeight,
    string AspectLabel,
    string ResolvedZone,
    double EffectiveScale,
    bool ShiftedForSafety,
    string? Cs2VideoRes);

internal static class CoachPaths
{
    private static readonly object SettingsLock = new();

    /// <summary>The CS2 folder picked in Settings, or empty to find it through Steam.</summary>
    public static string CsgoDirOverride { get; private set; } = "";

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
        var clipperDb = Path.Combine(SteamEnvironment.GetAppDataDir(create: false), "matches.db");
        if (File.Exists(clipperDb) || File.Exists(GetSharedClipperSettingsPath()))
            return clipperDb;
        return GetOwnLedgerDbPath();
    }

    public static string GetOwnLedgerDbPath() => Path.Combine(GetCoachDataDir(), "matches.db");

    public static string GetBackupDemosDir(CoachAppSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.BackupDemosDir)
            ? settings.BackupDemosDir
            : Path.Combine(GetCoachDataDir(), "demos");

    /// <summary>Reads ClipSharp's settings.json for shared paths (demo archive / csgo override).</summary>
    public static string GetSharedClipperSettingsPath() => Path.Combine(SteamEnvironment.GetAppDataDir(create: false), "settings.json");

    public static CoachAppSettings LoadSettings()
    {
        var p = GetSettingsPath();
        try
        {
            if (File.Exists(p))
            {
                var json = File.ReadAllText(p);
                var s = JsonSerializer.Deserialize(json, CoachJsonContext.Default.CoachAppSettings);
                if (s != null)
                {
                    if (string.IsNullOrWhiteSpace(s.GsiToken)) s.GsiToken = Cs2GsiListener.GenerateAuthToken();
                    CsgoDirOverride = s.CsgoDirOverride ?? "";
                    return s;
                }
            }
        }
        catch (Exception ex)
        {
            // Keep the unreadable file: saving the defaults below would otherwise destroy it.
            SafeLog.Warn($"settings.json couldn't be read, using defaults: {ex.Message}");
            try { File.Copy(p, p + ".bad", overwrite: true); } catch { }
        }
        var def = new CoachAppSettings { GsiToken = Cs2GsiListener.GenerateAuthToken() };
        SaveSettings(def);
        return def;
    }

    public static void SaveSettings(CoachAppSettings s)
    {
        lock (SettingsLock)
        {
            CsgoDirOverride = s.CsgoDirOverride ?? "";
            string? tmp = null;
            try
            {
                var p = GetSettingsPath();
                tmp = $"{p}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(s, CoachJsonContext.Default.CoachAppSettings));
                File.Move(tmp, p, overwrite: true);
                tmp = null;
            }
            catch { }
            finally
            {
                if (tmp != null) { try { File.Delete(tmp); } catch { } }
            }
        }
    }
}
