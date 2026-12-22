using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using CoachSharp.App;

namespace CoachSharp.Linux;

/// <summary>A GTK window holding a WebKitGTK view of the same pages the Windows app shows.</summary>
internal static unsafe class Program
{
    private static readonly ConcurrentQueue<string> Outbox = new();
    private static Session? _session;
    private static nint _view;
    private static nint _gFree;
    private static bool _smoke;
    private static int _exitCode;

    private static int Main(string[] args)
    {
        if (args.Contains("--selftest")) return SelfTest();
        _smoke = args.Contains("--smoke");
        if (!OperatingSystem.IsLinux())
        {
            Console.Error.WriteLine("This build of CoachSharp is for Linux. Use the Windows app instead.");
            return 1;
        }

        using var mutex = new Mutex(initiallyOwned: true, "CoachSharp_SingleInstance", out bool first);
        if (!first)
        {
            Console.Error.WriteLine("CoachSharp is already running.");
            return 0;
        }

        try
        {
            return Run();
        }
        catch (DllNotFoundException ex)
        {
            Console.Error.WriteLine("CoachSharp needs GTK 3 and WebKitGTK 4.1. On Ubuntu: sudo apt install libwebkit2gtk-4.1-0");
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static int Run()
    {
        if (Native.gtk_init_check(0, 0) == 0)
        {
            Console.Error.WriteLine("CoachSharp couldn't open a window: no display.");
            return 1;
        }

        var settings = CoachPaths.LoadSettings();
        using var session = new Session(settings, CoachPaths.GetSharedLedgerDbPath(), Send);
        _session = session;

        var manager = Native.webkit_user_content_manager_new();
        Connect(manager, "script-message-received::host", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMessage);
        Native.webkit_user_content_manager_register_script_message_handler(manager, "host");
        var script = Native.webkit_user_script_new(Encoding.UTF8.GetString(Assets.Read("bridge.js")!), 1, 0, 0, 0); // top frame, document start
        Native.webkit_user_content_manager_add_script(manager, script);
        Native.webkit_user_script_unref(script);

        _view = Native.webkit_web_view_new_with_user_content_manager(manager);
        var context = Native.webkit_web_view_get_context(_view);
        var security = Native.webkit_web_context_get_security_manager(context);
        Native.webkit_security_manager_register_uri_scheme_as_secure(security, "app");
        Native.webkit_security_manager_register_uri_scheme_as_cors_enabled(security, "app");
        Native.webkit_web_context_register_uri_scheme(context, "app", &OnAssetRequest, 0, 0);

        var window = Native.gtk_window_new(0);
        Native.gtk_window_set_title(window, "CoachSharp");
        Native.gtk_window_set_default_size(window, Math.Max(800, settings.WinW), Math.Max(600, settings.WinH));
        Native.gtk_container_add(window, _view);
        Connect(window, "destroy", (nint)(delegate* unmanaged<nint, nint, void>)&OnDestroy);
        Native.gtk_widget_show_all(window);
        Native.webkit_web_view_load_uri(_view, Assets.Origin + "index.html");

        if (_smoke)
        {
            _exitCode = 1; // until the page reports that it has started
            Native.g_timeout_add(30_000, &Quit, 0);
        }
        else
        {
            session.Start();
        }

        Native.gtk_main();
        return _exitCode;
    }

    private static void Connect(nint instance, string signal, nint handler) =>
        Native.g_signal_connect_data(instance, signal, handler, 0, 0, 0);

    /// <summary>Sends a message to the page. Safe from any thread: GTK runs <see cref="Deliver"/> on its own.</summary>
    private static void Send(JsonObject message)
    {
        Outbox.Enqueue(message.ToJsonString());
        Native.g_idle_add(&Deliver, 0);
    }

    [UnmanagedCallersOnly]
    private static int Deliver(nint data)
    {
        while (Outbox.TryDequeue(out var json))
            Native.webkit_web_view_evaluate_javascript(_view, $"window.hostMessage?.({json})", -1, 0, 0, 0, 0, 0);
        return 0;
    }

    [UnmanagedCallersOnly]
    private static void OnMessage(nint manager, nint result, nint data)
    {
        try
        {
            // Only our own pages may call the host
            var uri = Marshal.PtrToStringUTF8(Native.webkit_web_view_get_uri(_view));
            if (uri == null || !uri.StartsWith(Assets.Origin, StringComparison.Ordinal)) return;

            var text = Native.jsc_value_to_string(Native.webkit_javascript_result_get_js_value(result));
            var message = Marshal.PtrToStringUTF8(text) ?? "";
            Native.g_free(text);

            // The page sends this once it has loaded and asked for its data
            if (_smoke && message.Contains("\"coach.suite.ready\"", StringComparison.Ordinal))
            {
                Console.WriteLine("COACH_SMOKE_OK");
                _exitCode = 0;
                Native.gtk_main_quit();
                return;
            }
            _session!.Respond(message);
        }
        catch (Exception ex)
        {
            SafeLog.Error("Page message failed", ex);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnAssetRequest(nint request, nint data)
    {
        try
        {
            var path = Marshal.PtrToStringUTF8(Native.webkit_uri_scheme_request_get_path(request))?.TrimStart('/') ?? "";
            var bytes = Assets.Read("wwwroot/" + path) ?? [];
            var copy = Native.g_malloc((nuint)Math.Max(1, bytes.Length));
            Marshal.Copy(bytes, 0, copy, bytes.Length);
            if (_gFree == 0) _gFree = NativeLibrary.GetExport(NativeLibrary.Load("libglib-2.0.so.0"), "g_free");
            var stream = Native.g_memory_input_stream_new_from_data(copy, bytes.Length, _gFree);
            Native.webkit_uri_scheme_request_finish(request, stream, bytes.Length, Assets.ContentType(path));
            Native.g_object_unref(stream);
        }
        catch (Exception ex)
        {
            SafeLog.Error("Page file request failed", ex);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnDestroy(nint widget, nint data) => Native.gtk_main_quit();

    [UnmanagedCallersOnly]
    private static int Quit(nint data)
    {
        Native.gtk_main_quit();
        return 0;
    }

    /// <summary>Checks the pages are embedded and the message handling answers. Needs no display and no GTK.</summary>
    private static int SelfTest()
    {
        foreach (var name in new[] { "bridge.js", "wwwroot/index.html", "wwwroot/styles.css", "wwwroot/js/coach-app.js" })
        {
            if (Assets.Read(name) is not { Length: > 0 }) return 2;
        }

        var db = Path.Combine(Path.GetTempPath(), $"coachsharp-selftest-{Guid.NewGuid():N}.db");
        try
        {
            using var session = new Session(new CoachAppSettings(), db, _ => { });
            var reply = session.HandleAsync("""{"id":"1","method":"coach.overview","args":{}}""").GetAwaiter().GetResult();
            if (reply["ok"]?.GetValue<bool>() != true || reply["data"]?["report"] == null) return 3;
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(db);
        }

        Console.WriteLine("COACH_SELFTEST_OK");
        return 0;
    }
}
