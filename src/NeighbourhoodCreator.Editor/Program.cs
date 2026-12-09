namespace NeighbourhoodCreator.Editor;

internal static class Program
{
    /// <summary>
    /// Entry point. STA because Windows' native file dialogs (COM IFileDialog) want a single-threaded apartment on
    /// the thread that shows them; elsewhere the attribute does nothing.
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        Log.Start();
        // Registered explicitly: native AOT builds cannot find the window and input backends by reflection.
        Silk.NET.Windowing.Glfw.GlfwWindowing.RegisterPlatform();
        Silk.NET.Input.Glfw.GlfwInput.RegisterPlatform();
        try
        {
            var options = StartupOptions.Parse(args);
            using var app = new EditorApp(options);
            app.Run();
            return app.ExitCode;
        }
        catch (ArgumentException e)
        {
            Console.Error.WriteLine(e.Message);
            return 2;
        }
    }
}
