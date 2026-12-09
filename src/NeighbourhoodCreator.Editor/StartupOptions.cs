using System.Numerics;

namespace NeighbourhoodCreator.Editor;

/// <summary>
/// Command line:
///   --open FILE | --demo            what to load (default: flat map)
///   --tool NAME[:PAGE]              active tool (select, lots, roads, sculpt, paint, river, decorate[:trees|rocks|props...])
///   --camera map|free               starting camera
///   --look X,Z,DIST                 free camera: look at world tile X,Z from DIST tiles away (screenshots)
///   --cursor X,Y                    pretend the mouse is at this 800x600 map pixel (previews in screenshots)
///   --select HOUSEID                select a lot
///   --size WxH                      window size in points
///   --save FILE.nhood               save after loading
///   --bake FILE.(bmp|jpg|png)       bake the 800x600 background
///   --export-background DIR         neighborhoodul.jpg + animation frames
///   --screenshot FILE.png           capture the editor window
///   --game-preview                  draw lots as in the game
///   --stroke TOOL:X1,Y1:X2,Y2[:shift]  drive a tool from map pixel 1 to 2 (repeatable; testing)
///   --select-prop ID                select the first map prop with that id (Select tool)
///   --prop ID:X,Y[:DEG[:SCALE]]    place map prop ID at map pixel X,Y, turned DEG degrees (repeatable; screenshots)
///   --import-model FILE.obj         import an OBJ model (with its MTL and textures) as prop custom/NAME (repeatable)
///   --import-scale S                tiles per model unit for --import-model (default 1)
///   --import-up y|z                 the imported models' up axis (default y)
///   --exit                          quit after the above (implied by --bake/--screenshot/--export-background)
/// </summary>
public sealed record StartupOptions
{
    public string? OpenPath { get; init; }
    public bool Demo { get; init; }
    public string? Tool { get; init; }
    public string Camera { get; init; } = "map";
    public Vector2? CursorMapPx { get; init; }
    public Vector3? Look { get; init; }
    public int? SelectHouseId { get; init; }
    public string? SelectPropId { get; init; }
    public Vector2 WindowSize { get; init; } = new(1600, 1000);
    public string? SavePath { get; init; }
    public string? BakePath { get; init; }
    public string? ExportBackgroundDir { get; init; }
    public string? ScreenshotPath { get; init; }
    public bool Exit { get; init; }
    public bool GamePreview { get; init; }
    public IReadOnlyList<string> Strokes { get; init; } = [];
    public IReadOnlyList<string> Props { get; init; } = [];
    public IReadOnlyList<string> ImportModels { get; init; } = [];
    public float ImportScale { get; init; } = 1;
    public Core.Model.ModelUpAxis ImportUp { get; init; } = Core.Model.ModelUpAxis.Y;

    public bool IsBatch => Exit || BakePath is not null || ScreenshotPath is not null || ExportBackgroundDir is not null;

    public static StartupOptions Parse(string[] args)
    {
        var o = new StartupOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            o = args[i] switch
            {
                "--open" => o with { OpenPath = Next() },
                "--demo" => o with { Demo = true },
                "--tool" => o with { Tool = Next() },
                "--camera" => o with { Camera = Next() },
                "--look" => o with { Look = ParseVec3(Next()) },
                "--cursor" => o with { CursorMapPx = ParseVec(Next(), ',') },
                "--select" => o with { SelectHouseId = int.Parse(Next()) },
                "--select-prop" => o with { SelectPropId = Next() },
                "--size" => o with { WindowSize = ParseVec(Next(), 'x') },
                "--save" => o with { SavePath = Next() },
                "--bake" => o with { BakePath = Next() },
                "--export-background" => o with { ExportBackgroundDir = Next() },
                "--screenshot" => o with { ScreenshotPath = Next() },
                "--exit" => o with { Exit = true },
                "--game-preview" => o with { GamePreview = true },
                "--stroke" => o with { Strokes = [.. o.Strokes, Next()] },
                "--prop" => o with { Props = [.. o.Props, Next()] },
                "--import-model" => o with { ImportModels = [.. o.ImportModels, Next()] },
                "--import-scale" => o with { ImportScale = float.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture) },
                "--import-up" => o with { ImportUp = Enum.Parse<Core.Model.ModelUpAxis>(Next(), ignoreCase: true) },
                _ when args[i].EndsWith(".nhood", StringComparison.OrdinalIgnoreCase) => o with { OpenPath = args[i] },
                _ => throw new ArgumentException($"Unknown argument '{args[i]}'"),
            };
        }
        return o;
    }

    private static Vector3 ParseVec3(string s)
    {
        var p = s.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        return p.Length == 3 ? new Vector3(p[0], p[1], p[2]) : throw new ArgumentException($"Expected X,Z,DIST, got '{s}'");
    }

    private static Vector2 ParseVec(string s, char sep)
    {
        var p = s.Split(sep);
        return new Vector2(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture),
            float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture));
    }
}
