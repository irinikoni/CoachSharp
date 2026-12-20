using CoachSharp.Core.Diagnostics;

namespace CoachSharp.App;

/// <summary>Matches the linked WebView2Host.cs logging contract inside CoachSharp.exe.</summary>
internal static class SafeLog
{
    public static void Error(string context, Exception ex)
    {
        try { AppLog.Error(context, ex); } catch { }
    }

    public static void Error(string message)
    {
        try { AppLog.Error(message); } catch { }
    }

    public static void Warn(string message)
    {
        try { AppLog.Warn(message); } catch { }
    }
}
