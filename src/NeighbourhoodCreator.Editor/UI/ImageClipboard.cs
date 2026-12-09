using System.Diagnostics;

namespace NeighbourhoodCreator.Editor.UI;

/// <summary>Puts a PNG file's image on the system clipboard, through each system's own clipboard tool.</summary>
public static class ImageClipboard
{
    public static void CopyPng(string pngPath)
    {
        if (OperatingSystem.IsMacOS())
            Run("osascript", "-e", $"set the clipboard to (read (POSIX file \"{pngPath}\") as «class PNGf»)");
        else if (OperatingSystem.IsWindows())
            Run("powershell", "-NoProfile", "-STA", "-Command",
                "Add-Type -AssemblyName System.Windows.Forms; Add-Type -AssemblyName System.Drawing; " +
                $"$img = [System.Drawing.Image]::FromFile('{pngPath.Replace("'", "''")}'); " +
                "[System.Windows.Forms.Clipboard]::SetImage($img); $img.Dispose()");
        else if (Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is not null)
            RunWithInput("wl-copy", pngPath, "--type", "image/png");
        else
            Run("xclip", "-selection", "clipboard", "-t", "image/png", "-i", pngPath);
    }

    private static void Run(string tool, params string[] args) => Wait(Start(tool, args, redirectInput: false));

    private static void RunWithInput(string tool, string inputFile, params string[] args)
    {
        using var p = Start(tool, args, redirectInput: true);
        using (var input = File.OpenRead(inputFile)) input.CopyTo(p.StandardInput.BaseStream);
        p.StandardInput.Close();
        Wait(p);
    }

    private static Process Start(string tool, string[] args, bool redirectInput)
    {
        var info = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardInput = redirectInput };
        foreach (var a in args) info.ArgumentList.Add(a);
        return Process.Start(info) ?? throw new InvalidOperationException($"Could not start {tool}.");
    }

    private static void Wait(Process p)
    {
        string error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new InvalidOperationException(error.Trim() is { Length: > 0 } e ? e : $"Clipboard tool failed ({p.ExitCode}).");
    }
}
