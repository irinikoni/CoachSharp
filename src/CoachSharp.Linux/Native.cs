using System.Runtime.InteropServices;

namespace CoachSharp.Linux;

/// <summary>The GTK 3 and WebKitGTK 4.1 calls the host needs. gboolean is int, gssize and gulong are pointer sized.</summary>
internal static unsafe partial class Native
{
    private const string Gtk = "libgtk-3.so.0";
    private const string GLib = "libglib-2.0.so.0";
    private const string GObject = "libgobject-2.0.so.0";
    private const string Gio = "libgio-2.0.so.0";
    private const string WebKit = "libwebkit2gtk-4.1.so.0";
    private const string Jsc = "libjavascriptcoregtk-4.1.so.0";

    [LibraryImport(Gtk)] internal static partial int gtk_init_check(nint argc, nint argv);
    [LibraryImport(Gtk)] internal static partial nint gtk_window_new(int type);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] internal static partial void gtk_window_set_title(nint window, string title);
    [LibraryImport(Gtk)] internal static partial void gtk_window_set_default_size(nint window, int width, int height);
    [LibraryImport(Gtk)] internal static partial void gtk_container_add(nint container, nint widget);
    [LibraryImport(Gtk)] internal static partial void gtk_widget_show_all(nint widget);
    [LibraryImport(Gtk)] internal static partial void gtk_main();
    [LibraryImport(Gtk)] internal static partial void gtk_main_quit();

    [LibraryImport(GLib)] internal static partial uint g_idle_add(delegate* unmanaged<nint, int> function, nint data);
    [LibraryImport(GLib)] internal static partial uint g_timeout_add(uint milliseconds, delegate* unmanaged<nint, int> function, nint data);
    [LibraryImport(GLib)] internal static partial nint g_malloc(nuint size);
    [LibraryImport(GLib)] internal static partial void g_free(nint memory);

    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nuint g_signal_connect_data(nint instance, string signal, nint handler, nint data, nint destroy, int flags);
    [LibraryImport(GObject)] internal static partial void g_object_unref(nint instance);

    [LibraryImport(Gio)] internal static partial nint g_memory_input_stream_new_from_data(nint data, nint length, nint destroy);

    [LibraryImport(WebKit)] internal static partial nint webkit_user_content_manager_new();
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial int webkit_user_content_manager_register_script_message_handler(nint manager, string name);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial nint webkit_user_script_new(string source, int injectedFrames, int injectionTime, nint allowList, nint blockList);
    [LibraryImport(WebKit)] internal static partial void webkit_user_content_manager_add_script(nint manager, nint script);
    [LibraryImport(WebKit)] internal static partial void webkit_user_script_unref(nint script);

    [LibraryImport(WebKit)] internal static partial nint webkit_web_view_new_with_user_content_manager(nint manager);
    [LibraryImport(WebKit)] internal static partial nint webkit_web_view_get_context(nint view);
    [LibraryImport(WebKit)] internal static partial nint webkit_web_view_get_uri(nint view);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)] internal static partial void webkit_web_view_load_uri(nint view, string uri);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial void webkit_web_view_evaluate_javascript(nint view, string script, nint length, nint world, nint source, nint cancellable, nint callback, nint data);

    [LibraryImport(WebKit)] internal static partial nint webkit_web_context_get_security_manager(nint context);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)] internal static partial void webkit_security_manager_register_uri_scheme_as_secure(nint manager, string scheme);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)] internal static partial void webkit_security_manager_register_uri_scheme_as_cors_enabled(nint manager, string scheme);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial void webkit_web_context_register_uri_scheme(nint context, string scheme, delegate* unmanaged<nint, nint, void> callback, nint data, nint destroy);

    [LibraryImport(WebKit)] internal static partial nint webkit_uri_scheme_request_get_path(nint request);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    internal static partial void webkit_uri_scheme_request_finish(nint request, nint stream, long length, string contentType);

    [LibraryImport(WebKit)] internal static partial nint webkit_javascript_result_get_js_value(nint result);
    [LibraryImport(Jsc)] internal static partial nint jsc_value_to_string(nint value);
}
