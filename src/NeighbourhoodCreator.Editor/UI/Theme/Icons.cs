using System.Numerics;
using Hexa.NET.ImGui;

namespace NeighbourhoodCreator.Editor.UI.Theme;

public enum Icon
{
    Hand, Lot, Road, Sculpt, Paint, River, Tree, Prop,
    CameraIso, CameraFree, Frame, Undo, Redo, Folder, Save, Export, Eye,
}

/// <summary>Flat vector glyphs for the round buttons, drawn in a [-1, 1] box (y down) scaled to the button.</summary>
public static class Icons
{
    public static void Draw(ImDrawListPtr dl, Icon icon, Vector2 center, float halfSize, uint color, uint cutout)
    {
        var g = new Glyph(dl, center, halfSize, color, cutout);
        switch (icon)
        {
            case Icon.Hand: Hand(g); break;
            case Icon.Lot: Lot(g); break;
            case Icon.Road: Road(g); break;
            case Icon.Sculpt: Sculpt(g); break;
            case Icon.Paint: Paint(g); break;
            case Icon.River: River(g); break;
            case Icon.Tree: Tree(g); break;
            case Icon.Prop: Prop(g); break;
            case Icon.CameraIso: CameraIso(g); break;
            case Icon.CameraFree: CameraFree(g); break;
            case Icon.Frame: Frame(g); break;
            case Icon.Undo: Arrow(g, mirror: false); break;
            case Icon.Redo: Arrow(g, mirror: true); break;
            case Icon.Folder: Folder(g); break;
            case Icon.Save: Save(g); break;
            case Icon.Export: Export(g); break;
            case Icon.Eye: Eye(g); break;
        }
    }

    private static void Hand(Glyph g)
    {
        g.Fill(g.RoundRect(-0.48f, -0.05f, 0.5f, 0.78f, 0.28f));
        float[] xs = [-0.36f, -0.12f, 0.12f, 0.36f];
        float[] tops = [-0.5f, -0.78f, -0.72f, -0.48f];
        for (int i = 0; i < 4; i++) g.Stroke((xs[i], tops[i]), (xs[i], 0.15f), 0.2f);
        g.Stroke((-0.48f, 0.38f), (-0.8f, 0.0f), 0.2f);
        // finger gaps
        for (int i = 0; i < 3; i++) g.Line(((xs[i] + xs[i + 1]) / 2, 0.02f), ((xs[i] + xs[i + 1]) / 2, 0.2f), 0.05f, g.Cutout);
    }

    private static void Lot(Glyph g)
    {
        // ground diamond + house
        g.Poly([(-0.95f, 0.55f), (0, 0.98f), (0.95f, 0.55f), (0, 0.12f)], g.Color, filled: false, 0.09f);
        g.Fill([(-0.55f, -0.1f), (0, -0.62f), (0.55f, -0.1f), (0.55f, 0.55f), (-0.55f, 0.55f)]);
        g.Fill([(-0.75f, -0.02f), (0, -0.82f), (0.75f, -0.02f), (0.62f, 0.08f), (0, -0.56f), (-0.62f, 0.08f)]);
        g.Fill(g.RoundRect(-0.14f, 0.18f, 0.14f, 0.55f, 0.02f), g.Cutout);
        g.Fill(g.RoundRect(0.22f, 0.0f, 0.42f, 0.2f, 0.02f), g.Cutout);
    }

    private static void Prop(Glyph g)
    {
        // A water tower: round tank on four legs (the map props' best-known piece).
        var tank = new (float X, float Y)[16];
        for (int i = 0; i < tank.Length; i++)
        {
            float a = i / (float)tank.Length * MathF.Tau;
            tank[i] = (MathF.Cos(a) * 0.6f, -0.38f + MathF.Sin(a) * 0.5f);
        }
        g.Fill(tank);
        g.Stroke((-0.42f, 0.0f), (-0.7f, 0.95f), 0.13f);
        g.Stroke((0.42f, 0.0f), (0.7f, 0.95f), 0.13f);
        g.Stroke((-0.14f, 0.1f), (-0.2f, 0.95f), 0.11f);
        g.Stroke((0.14f, 0.1f), (0.2f, 0.95f), 0.11f);
        g.Stroke((-0.6f, 0.55f), (0.6f, 0.55f), 0.1f);
    }

    private static void Road(Glyph g)
    {
        g.Fill([(-0.35f, -0.9f), (0.35f, -0.9f), (0.9f, 0.9f), (-0.9f, 0.9f)]);
        for (int i = 0; i < 3; i++)
        {
            float t0 = -0.75f + i * 0.6f, t1 = t0 + 0.3f;
            g.Line((0, t0), (0, t1), 0.06f + 0.05f * i, g.Cutout);
        }
    }

    private static void Sculpt(Glyph g)
    {
        g.Fill([(-0.95f, 0.7f), (-0.25f, -0.65f), (0.15f, 0.05f), (0.4f, -0.25f), (0.95f, 0.7f)]);
        g.Fill([(-0.25f, -0.65f), (-0.08f, -0.32f), (-0.22f, -0.38f), (-0.33f, -0.24f), (-0.42f, -0.32f)], g.Cutout);
        g.Line((-0.95f, 0.82f), (0.95f, 0.82f), 0.08f, g.Color);
    }

    private static void Paint(Glyph g)
    {
        g.Stroke((0.75f, -0.75f), (0.05f, -0.05f), 0.18f);
        g.Fill([(-0.02f, -0.2f), (0.2f, 0.02f), (0.0f, 0.22f), (-0.22f, 0.0f)], g.Cutout);
        g.Fill([(-0.1f, -0.1f), (0.1f, 0.1f), (-0.25f, 0.55f), (-0.75f, 0.8f), (-0.55f, 0.25f)]);
    }

    private static void River(Glyph g)
    {
        for (int i = 0; i < 3; i++)
        {
            float y = -0.55f + i * 0.5f;
            var a = g.P(-0.9f, y);
            g.Dl.AddBezierCubic(a, g.P(-0.45f, y - 0.35f), g.P(0f, y + 0.35f), g.P(0.45f, y), g.Color, g.W(0.16f));
            g.Dl.AddBezierCubic(g.P(0.45f, y), g.P(0.6f, y - 0.12f), g.P(0.75f, y - 0.15f), g.P(0.9f, y - 0.1f), g.Color, g.W(0.16f));
        }
    }

    private static void Tree(Glyph g)
    {
        g.Fill(g.RoundRect(-0.1f, 0.5f, 0.1f, 0.92f, 0.02f));
        g.Fill([(0, -0.95f), (0.42f, -0.35f), (-0.42f, -0.35f)]);
        g.Fill([(0, -0.6f), (0.6f, 0.12f), (-0.6f, 0.12f)]);
        g.Fill([(0, -0.2f), (0.8f, 0.6f), (-0.8f, 0.6f)]);
    }

    private static void CameraIso(Glyph g)
    {
        // isometric cube: the game's fixed map view
        (float, float) top = (0, -0.85f), l = (-0.8f, -0.42f), r = (0.8f, -0.42f), c = (0, 0.0f);
        (float, float) bl = (-0.8f, 0.45f), br = (0.8f, 0.45f), b = (0, 0.88f);
        g.Fill([top, r, c, l]);
        g.Poly([l, c, b, bl], g.Color, filled: false, 0.1f);
        g.Poly([c, r, br, b], g.Color, filled: false, 0.1f);
    }

    private static void CameraFree(Glyph g)
    {
        g.Fill(g.RoundRect(-0.85f, -0.4f, 0.35f, 0.5f, 0.15f));
        g.Fill([(0.35f, 0.05f), (0.9f, -0.35f), (0.9f, 0.45f)]);
        g.Dl.AddCircleFilled(g.P(-0.45f, -0.62f), g.W(0.24f), g.Color);
        g.Dl.AddCircleFilled(g.P(0.0f, -0.62f), g.W(0.24f), g.Color);
        g.Dl.AddCircleFilled(g.P(-0.25f, 0.05f), g.W(0.22f), g.Cutout);
    }

    private static void Frame(Glyph g)
    {
        foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            var corner = (0.8f * sx, 0.7f * sy);
            g.Line(corner, (0.35f * sx, 0.7f * sy), 0.14f, g.Color);
            g.Line(corner, (0.8f * sx, 0.25f * sy), 0.14f, g.Color);
        }
        g.Dl.AddCircleFilled(g.P(0, 0), g.W(0.18f), g.Color);
    }

    private static void Arrow(Glyph g, bool mirror)
    {
        float m = mirror ? -1 : 1;
        int n = 18;
        var pts = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float a = MathF.PI * (1.15f - 1.05f * i / (n - 1));
            pts[i] = g.P(m * (0.1f + 0.55f * MathF.Cos(a + MathF.PI)) * -1, 0.15f - 0.55f * MathF.Sin(a));
        }
        g.Dl.AddPolyline(ref pts[0], n, g.Color, ImDrawFlags.None, g.W(0.17f));
        var tip = pts[0];
        var dir = Vector2.Normalize(pts[0] - pts[2]);
        var nrm = new Vector2(-dir.Y, dir.X);
        float s = g.W(0.38f);
        g.Dl.AddTriangleFilled(tip + dir * s, tip + nrm * s * 0.9f, tip - nrm * s * 0.9f, g.Color);
    }

    private static void Folder(Glyph g)
    {
        g.Fill([(-0.9f, -0.6f), (-0.3f, -0.6f), (-0.15f, -0.42f), (0.85f, -0.42f), (0.85f, 0.7f), (-0.9f, 0.7f)]);
        g.Fill([(-0.9f, 0.7f), (-0.6f, -0.12f), (0.95f, -0.12f), (0.65f, 0.7f)], g.Cutout);
        g.Poly([(-0.9f, 0.7f), (-0.6f, -0.12f), (0.95f, -0.12f), (0.65f, 0.7f)], g.Color, filled: false, 0.1f);
    }

    private static void Save(Glyph g)
    {
        g.Fill([(-0.8f, -0.8f), (0.55f, -0.8f), (0.8f, -0.55f), (0.8f, 0.8f), (-0.8f, 0.8f)]);
        g.Fill(g.RoundRect(-0.45f, -0.8f, 0.35f, -0.3f, 0.02f), g.Cutout);
        g.Fill(g.RoundRect(0.08f, -0.72f, 0.25f, -0.38f, 0.02f));
        g.Fill(g.RoundRect(-0.55f, 0.08f, 0.55f, 0.66f, 0.06f), g.Cutout);
    }

    private static void Export(Glyph g)
    {
        g.Poly([(-0.35f, -0.1f), (-0.8f, -0.1f), (-0.8f, 0.85f), (0.8f, 0.85f), (0.8f, -0.1f), (0.35f, -0.1f)], g.Color, filled: false, 0.13f, closed: false);
        g.Line((0, 0.45f), (0, -0.55f), 0.16f, g.Color);
        g.Fill([(0, -0.95f), (0.42f, -0.45f), (-0.42f, -0.45f)]);
    }

    private static void Eye(Glyph g)
    {
        int n = 16;
        var pts = new List<(float, float)>();
        for (int i = 0; i <= n; i++) { float t = -0.9f + 1.8f * i / n; pts.Add((t, -0.55f * (1 - t * t / 0.81f))); }
        for (int i = n - 1; i > 0; i--) { float t = -0.9f + 1.8f * i / n; pts.Add((t, 0.55f * (1 - t * t / 0.81f))); }
        g.Poly(pts.ToArray(), g.Color, filled: false, 0.12f);
        g.Dl.AddCircleFilled(g.P(0, 0), g.W(0.32f), g.Color);
        g.Dl.AddCircleFilled(g.P(0.1f, -0.08f), g.W(0.1f), g.Cutout);
    }

    /// <summary>Drawing helper bound to one icon's position and scale.</summary>
    private sealed class Glyph(ImDrawListPtr dl, Vector2 center, float s, uint color, uint cutout)
    {
        public ImDrawListPtr Dl { get; } = dl;
        public uint Color { get; } = color;
        public uint Cutout { get; } = cutout;

        public Vector2 P(float x, float y) => center + new Vector2(x, y) * s;
        public float W(float w) => MathF.Max(1, w * s);

        public void Line((float X, float Y) a, (float X, float Y) b, float w, uint col) =>
            Dl.AddLine(P(a.X, a.Y), P(b.X, b.Y), col, W(w));

        /// <summary>Thick line with round caps.</summary>
        public void Stroke((float X, float Y) a, (float X, float Y) b, float w)
        {
            Dl.AddLine(P(a.X, a.Y), P(b.X, b.Y), Color, W(w));
            Dl.AddCircleFilled(P(a.X, a.Y), W(w) / 2, Color);
            Dl.AddCircleFilled(P(b.X, b.Y), W(w) / 2, Color);
        }

        public void Fill((float X, float Y)[] pts) => Fill(pts, Color);

        public void Fill((float X, float Y)[] pts, uint col)
        {
            // Fan-triangulate: the glyph polygons are star-shaped around their first vertex or convex.
            var v = pts.Select(p => P(p.X, p.Y)).ToArray();
            if (IsConvex(v)) Dl.AddConvexPolyFilled(ref v[0], v.Length, col);
            else
                for (int i = 1; i + 1 < v.Length; i++) Dl.AddTriangleFilled(v[0], v[i], v[i + 1], col);
        }

        public void Poly((float X, float Y)[] pts, uint col, bool filled, float w, bool closed = true)
        {
            var v = pts.Select(p => P(p.X, p.Y)).ToArray();
            if (filled) Dl.AddConvexPolyFilled(ref v[0], v.Length, col);
            else Dl.AddPolyline(ref v[0], v.Length, col, closed ? ImDrawFlags.Closed : ImDrawFlags.None, W(w));
        }

        public (float, float)[] RoundRect(float x0, float y0, float x1, float y1, float r)
        {
            var pts = new List<(float, float)>();
            void Arc(float cx, float cy, float a0)
            {
                for (int i = 0; i <= 4; i++)
                {
                    float a = a0 + MathF.PI / 2 * i / 4;
                    pts.Add((cx + r * MathF.Cos(a), cy + r * MathF.Sin(a)));
                }
            }
            Arc(x1 - r, y0 + r, -MathF.PI / 2);
            Arc(x1 - r, y1 - r, 0);
            Arc(x0 + r, y1 - r, MathF.PI / 2);
            Arc(x0 + r, y0 + r, MathF.PI);
            return pts.ToArray();
        }

        private static bool IsConvex(Vector2[] v)
        {
            int sign = 0;
            for (int i = 0; i < v.Length; i++)
            {
                var a = v[i]; var b = v[(i + 1) % v.Length]; var c = v[(i + 2) % v.Length];
                float cross = (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
                if (MathF.Abs(cross) < 1e-6f) continue;
                int sg = MathF.Sign(cross);
                if (sign == 0) sign = sg;
                else if (sg != sign) return false;
            }
            return true;
        }
    }
}
