using System.Numerics;
using NeighbourhoodCreator.Core.Model;

namespace NeighbourhoodCreator.Editor.Rendering;

/// <summary>Procedural low-poly meshes for each <see cref="DecorationKind"/>, sized in tiles.</summary>
public static class DecorationMeshes
{
    private static Vector3 Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    public static float[] Build(DecorationKind kind)
    {
        var m = new MeshBuilder();
        switch (kind)
        {
            case DecorationKind.Conifer:
                m.Cone(0, 1.2f, 0.25f, 0.2f, 5, Rgb(80, 58, 36));
                m.Cone(0.8f, 3.6f, 1.7f, 0, 7, Rgb(24, 62, 28), Rgb(40, 86, 38));
                m.Cone(2.6f, 3.4f, 1.2f, 0, 7, Rgb(28, 70, 32), Rgb(48, 96, 42));
                break;
            case DecorationKind.Deciduous:
                m.Cone(0, 2.2f, 0.3f, 0.22f, 5, Rgb(90, 66, 42));
                m.Blob(new Vector3(0, 3.4f, 0), new Vector3(2.1f, 1.8f, 2.1f), Rgb(62, 108, 40), 11);
                m.Blob(new Vector3(0.6f, 4.3f, -0.3f), new Vector3(1.3f, 1.2f, 1.3f), Rgb(76, 124, 46), 12);
                break;
            case DecorationKind.Bush:
                m.Blob(new Vector3(0, 0.6f, 0), new Vector3(1.2f, 0.8f, 1.2f), Rgb(52, 96, 36), 21);
                break;
            case DecorationKind.Rock:
                m.Blob(new Vector3(0, 0.25f, 0), new Vector3(0.8f, 0.55f, 0.7f), Rgb(150, 142, 128), 31);
                break;
            case DecorationKind.Boulder:
                m.Blob(new Vector3(0, 0.6f, 0), new Vector3(1.8f, 1.2f, 1.5f), Rgb(170, 160, 142), 41);
                break;
            case DecorationKind.Flowers:
                m.Blob(new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.3f, 0.9f), Rgb(70, 120, 46), 51);
                m.Blob(new Vector3(0.3f, 0.45f, 0.2f), new Vector3(0.35f, 0.2f, 0.35f), Rgb(220, 90, 140), 52);
                m.Blob(new Vector3(-0.35f, 0.42f, -0.1f), new Vector3(0.3f, 0.2f, 0.3f), Rgb(240, 220, 90), 53);
                break;
            case DecorationKind.Palm:
                m.Cone(0, 3.6f, 0.22f, 0.16f, 5, Rgb(120, 96, 64));
                for (int i = 0; i < 5; i++)
                {
                    float a = i * MathF.Tau / 5;
                    var dir = new Vector3(MathF.Cos(a), -0.35f, MathF.Sin(a));
                    m.Blob(new Vector3(0, 3.7f, 0) + dir * 0.9f, new Vector3(1.0f, 0.18f, 1.0f), Rgb(60, 118, 44), 61 + i);
                }
                break;
            case DecorationKind.Prop:
                // Stand-in for a prop whose model is missing: a grey block, so it can still be seen and erased.
                m.Cone(0, 2f, 1.4f, 1.4f, 4, Rgb(150, 150, 150));
                break;
        }
        return m.ToArray();
    }
}
