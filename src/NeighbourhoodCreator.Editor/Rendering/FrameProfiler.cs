using System.Diagnostics;
using Silk.NET.OpenGL;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>
/// Per-section frame timing, on with the environment variable NC_PROFILE=1: each section waits for the GPU
/// (glFinish) so its time includes the drawing it caused; averages go to stderr every few seconds.
/// </summary>
public static class FrameProfiler
{
    public static readonly bool Enabled = Environment.GetEnvironmentVariable("NC_PROFILE") == "1";
    public static GL? Gl { get; set; }

    private static readonly Dictionary<string, (double Ms, double Max, int Count)> Totals = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static int _frames;
    private static double _frameMs, _frameMax;
    private static long _frameStart;

    public static Scope Section(string name) => new(name);

    public readonly struct Scope : IDisposable
    {
        private readonly string? _name;
        private readonly long _start;

        public Scope(string name)
        {
            if (!Enabled) { _name = null; _start = 0; return; }
            Gl?.Finish();
            _name = name;
            _start = Stopwatch.GetTimestamp();
        }

        public void Dispose()
        {
            if (_name is null) return;
            Gl?.Finish();
            double ms = Stopwatch.GetElapsedTime(_start).TotalMilliseconds;
            var t = Totals.GetValueOrDefault(_name);
            Totals[_name] = (t.Ms + ms, Math.Max(t.Max, ms), t.Count + 1);
        }
    }

    public static void BeginFrame()
    {
        if (!Enabled) return;
        if (_frameStart != 0)
        {
            double ms = Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;
            _frameMs += ms;
            _frameMax = Math.Max(_frameMax, ms);
            _frames++;
        }
        _frameStart = Stopwatch.GetTimestamp();
        if (Clock.Elapsed.TotalSeconds < 3 || _frames == 0) return;
        Console.Error.WriteLine($"[profile] {_frames} frames, avg {_frameMs / _frames:0.0} ms, worst {_frameMax:0.0} ms");
        foreach (var (name, t) in Totals.OrderByDescending(kv => kv.Value.Ms))
            Console.Error.WriteLine($"[profile]   {name,-22} avg {t.Ms / _frames,6:0.00} ms   worst {t.Max,6:0.0} ms   ({t.Count}x)");
        Totals.Clear();
        _frames = 0;
        _frameMs = _frameMax = 0;
        Clock.Restart();
    }
}
