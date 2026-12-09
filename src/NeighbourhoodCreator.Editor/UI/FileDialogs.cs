using Hexa.NET.ImGui;
using NativeFileDialogs.Net;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>
/// Native open / save / folder dialogs (NSOpenPanel / NSSavePanel on macOS, IFileDialog on Windows) through
/// nativefiledialog-extended. Each call is modal and blocks until the user picks or cancels, so it must run on the
/// main thread (AppKit requires it) and outside GLFW's event callbacks: <see cref="FileMenu"/> queues dialog requests
/// and runs them from the frame's UI pass.
/// </summary>
public static class FileDialogs
{
    /// <summary>File filter: a label and its extensions without dots, comma-separated (e.g. <c>"bmp,jpg,png"</c>).</summary>
    public readonly record struct Filter(string Name, string Extensions);

    public static readonly Filter Neighbourhood = new("Neighbourhood", "nhood");

    /// <summary>Asks for an existing file; null when cancelled.</summary>
    public static string? Open(Filter filter, string defaultFolder) =>
        Run(() => Nfd.OpenDialog(out var path, Filters(filter), defaultFolder) == NfdStatus.Ok ? path : null);

    /// <summary>
    /// Asks where to save a file; null when cancelled. The filter's first extension is appended when the user
    /// typed a name without one.
    /// </summary>
    public static string? Save(Filter filter, string defaultFolder, string defaultName)
    {
        var path = Run(() => Nfd.SaveDialog(out var p, Filters(filter), defaultName, defaultFolder) == NfdStatus.Ok ? p : null);
        if (path is null || Path.HasExtension(path)) return path;
        return path + "." + filter.Extensions.Split(',')[0];
    }

    /// <summary>Asks for a folder; null when cancelled.</summary>
    public static string? PickFolder(string defaultFolder) =>
        Run(() => Nfd.PickFolder(out var path, defaultFolder) == NfdStatus.Ok ? path : null);

    private static Dictionary<string, string> Filters(Filter f) => new() { [f.Name] = f.Extensions };

    /// <summary>
    /// Runs a dialog, then drops ImGui's mouse and key state: presses and releases that happened inside the dialog
    /// (or the shortcut that opened it) must not leave a button or modifier "held" in the editor.
    /// </summary>
    private static string? Run(Func<string?> dialog)
    {
        try
        {
            var path = dialog();
            return string.IsNullOrEmpty(path) ? null : path;
        }
        finally
        {
            var io = ImGui.GetIO();
            io.ClearInputMouse();
            io.ClearInputKeys();
        }
    }
}
