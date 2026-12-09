using System.Text;

namespace NeighbourhoodCreator.Editor;

/// <summary>
/// Copies everything written to the console into a log file, so errors are still readable where the app has no
/// console (the Windows build is a windowed app). The file is replaced on each start.
/// </summary>
internal static class Log
{
    private const string FileName = "NeighbourhoodCreator.log";

    /// <summary>Where the log went: next to the app, or the user's local app data folder if the app's folder is read-only.</summary>
    public static string? FilePath { get; private set; }

    public static void Start()
    {
        string appFolder = AppContext.BaseDirectory;
        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NeighbourhoodCreator");
        StreamWriter? file = null;
        foreach (string folder in new[] { appFolder, fallback })
        {
            string path = Path.Combine(folder, FileName);
            try
            {
                Directory.CreateDirectory(folder);
                file = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false))
                {
                    AutoFlush = true,
                };
                FilePath = path;
                break;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Cannot open the log file {path}: {e.Message}");
            }
        }
        if (file is null) return;

        file.WriteLine($"Neighbourhood Creator, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Console.SetOut(TextWriter.Synchronized(new TeeWriter(Console.Out, file)));
        Console.SetError(TextWriter.Synchronized(new TeeWriter(Console.Error, file)));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Console.Error.WriteLine($"Unhandled exception: {e.ExceptionObject}");
    }

    /// <summary>Writes to the original console stream and to the log file.</summary>
    private sealed class TeeWriter(TextWriter console, TextWriter file) : TextWriter
    {
        public override Encoding Encoding => console.Encoding;

        public override void Write(char value)
        {
            console.Write(value);
            file.Write(value);
        }

        public override void Write(string? value)
        {
            console.Write(value);
            file.Write(value);
        }

        public override void WriteLine(string? value)
        {
            console.WriteLine(value);
            file.WriteLine(value);
        }

        public override void Flush()
        {
            console.Flush();
            file.Flush();
        }
    }
}
