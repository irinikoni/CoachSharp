using System.Runtime.InteropServices;

namespace CoachSharp.App;

internal static class MemoryTrim
{
    /// <summary>
    /// Gives memory back to Windows after parsing demos or when hiding. Aggressive is the only GC mode
    /// that also releases the free heap space, which would otherwise stay reserved.
    /// </summary>
    public static void Run()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            _ = K32EmptyWorkingSet(GetCurrentProcess());
        }
        catch { }
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool K32EmptyWorkingSet(IntPtr hProcess);
}
