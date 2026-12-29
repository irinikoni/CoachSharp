using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace CoachSharp.App;

/// <summary>Windows-only helpers: folder picker, message box and the "Start with Windows" entry.</summary>
internal static class NativeUi
{
    private const uint BIF_RETURNONLYFSDIRS = 0x0001;
    private const uint BIF_NEWDIALOGSTYLE = 0x0040;
    private const uint MB_YESNO = 0x0004;
    private const uint MB_ICONWARNING = 0x0030;
    private const int IDYES = 6;
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string WebView2Url = "https://developer.microsoft.com/microsoft-edge/webview2/";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct BROWSEINFOW
    {
        public IntPtr hwndOwner;
        public IntPtr pidlRoot;
        public IntPtr pszDisplayName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszTitle;
        public uint ulFlags;
        public IntPtr lpfn;
        public IntPtr lParam;
        public int iImage;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHBrowseForFolderW(ref BROWSEINFOW lpbi);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SHGetPathFromIDListW(IntPtr pidl, IntPtr pszPath);
    [DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr pv);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(IntPtr hwnd, string text, string caption, uint type);

    /// <summary>Call on the window's own thread.</summary>
    public static string? PickFolder(IntPtr owner, string title)
    {
        const int maxPathChars = 1024;
        var name = Marshal.AllocHGlobal(maxPathChars * 2);
        var path = Marshal.AllocHGlobal(maxPathChars * 2);
        var pidl = IntPtr.Zero;
        try
        {
            var info = new BROWSEINFOW { hwndOwner = owner, pszDisplayName = name, lpszTitle = title, ulFlags = BIF_RETURNONLYFSDIRS | BIF_NEWDIALOGSTYLE };
            pidl = SHBrowseForFolderW(ref info);
            return pidl != IntPtr.Zero && SHGetPathFromIDListW(pidl, path) ? Marshal.PtrToStringUni(path) : null;
        }
        finally
        {
            if (pidl != IntPtr.Zero) CoTaskMemFree(pidl);
            Marshal.FreeHGlobal(name);
            Marshal.FreeHGlobal(path);
        }
    }

    /// <summary>Without WebView2 the window stays blank, so say what is missing and offer the download page.</summary>
    public static void OfferWebView2(IntPtr owner, string error)
    {
        var answer = MessageBoxW(owner,
            "CoachSharp needs Microsoft Edge WebView2 to show its window, and it didn't start.\n\n" +
            "Open Microsoft's download page now? Install the \"Evergreen Bootstrapper\", then start CoachSharp again.\n\n" + error,
            "CoachSharp", MB_YESNO | MB_ICONWARNING);
        if (answer == IDYES) Process.Start(new ProcessStartInfo(WebView2Url) { UseShellExecute = true });
    }

    public static void SetStartWithWindows(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key == null) return;
            if (enabled && Environment.ProcessPath is { Length: > 0 } exe) key.SetValue("CoachSharp", $"\"{exe}\" --background");
            else key.DeleteValue("CoachSharp", throwOnMissingValue: false);
        }
        catch (Exception ex) { SafeLog.Warn($"Start with Windows: {ex.Message}"); }
    }
}
