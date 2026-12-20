using System.Runtime.InteropServices;
using System.Security.Cryptography;
using CoachSharp.Core.Steam;

namespace CoachSharp.App;

internal static class Program
{
    [DllImport("ole32.dll")] private static extern int OleInitialize(IntPtr pvReserved);
    [DllImport("ole32.dll")] private static extern void OleUninitialize();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDllDirectoryW(string lpPathName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string? cls, string? title);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);

    [STAThread]
    private static int Main(string[] args)
    {
        BootstrapNativeDlls();

        if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
        {
            var gsiCoach = new GsiRoundCoach();
            Console.WriteLine("COACH_SELFTEST_OK");
            return 0;
        }

        _ = OleInitialize(IntPtr.Zero);
        try
        {
            using var mutex = new Mutex(initiallyOwned: true, @"Local\CoachSharp_SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                var existing = FindWindowW("CoachSharpMainWindow", null);
                if (existing != IntPtr.Zero)
                {
                    ShowWindow(existing, 9); // SW_RESTORE
                    SetForegroundWindow(existing);
                }
                return 0;
            }

            using var win = new CoachCompanionWindow();
            return win.Run();
        }
        finally
        {
            OleUninitialize();
        }
    }

    private static void BootstrapNativeDlls()
    {
        try
        {
            var nativeDir = Path.Combine(CoachPaths.GetCoachDataDir(), "native");
            Directory.CreateDirectory(nativeDir);
            var asm = typeof(Program).Assembly;
            foreach (var fileName in new[] { "WebView2Loader.dll", "e_sqlite3.dll" })
            {
                var resName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.Replace('\\', '/').Equals($"native/{fileName}", StringComparison.OrdinalIgnoreCase));
                if (resName == null) continue;
                using var s = asm.GetManifestResourceStream(resName);
                if (s == null) continue;
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                var bytes = ms.ToArray();
                var dst = Path.Combine(nativeDir, fileName);
                var stampPath = dst + ".sha";
                var sha = Convert.ToHexString(SHA256.HashData(bytes));
                bool needWrite = !File.Exists(dst) ||
                                 new FileInfo(dst).Length != bytes.Length ||
                                 !File.Exists(stampPath) ||
                                 File.ReadAllText(stampPath).Trim() != sha;
                if (needWrite)
                {
                    try { File.WriteAllBytes(dst, bytes); File.WriteAllText(stampPath, sha); }
                    catch { }
                }
                try { NativeLibrary.Load(dst); } catch { }
            }
            SetDllDirectoryW(nativeDir);
        }
        catch { }
    }
}
