using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lines, dots and filled shapes drawn straight into one UI mesh (pen strokes, string, brackets, scan lines). Redrawn
/// whenever it moves: <see cref="Clear"/>, draw, <see cref="Show"/>. Positions are this rect's own (layout units, centre
/// = 0,0 for a full-screen layer). Edges are softened, so thin lines stay smooth without anti-aliasing.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class VectorLayer : MaskableGraphic
{
    const float Feather = 1.3f;

    readonly List<UIVertex> vertices = new List<UIVertex>();
    readonly List<int> triangles = new List<int>();
    readonly List<Vector2> path = new List<Vector2>();

    /// <summary>A full-size layer inside <paramref name="parent"/>. It never catches clicks.</summary>
    public static VectorLayer Create(string name, Transform parent)
    {
        var r = UIKit.Rect(name, parent);
        UIKit.Stretch(r);
        var layer = r.gameObject.AddComponent<VectorLayer>();
        layer.raycastTarget = false;
        return layer;
    }

    /// <summary>A screen position (pixels) in the layout units of a full-screen overlay canvas, centre = 0,0.</summary>
    public static Vector2 FromScreen(Canvas canvas, Vector2 pixels)
    {
        float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        return new Vector2(pixels.x - Screen.width * 0.5f, pixels.y - Screen.height * 0.5f) / scale;
    }

    public void Clear()
    {
        vertices.Clear();
        triangles.Clear();
    }

    /// <summary>Puts what was drawn since <see cref="Clear"/> on screen.</summary>
    public void Show() => SetVerticesDirty();

    // ---------- Shapes ----------

    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color) => Quad(a, b, c, d, color, color, color, color);

    /// <summary>Four corners in order, each with its own colour (for soft fades).</summary>
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        int first = vertices.Count;
        Add(a, ca); Add(b, cb); Add(c, cc); Add(d, cd);
        Face(first, first + 1, first + 2, first + 3);
    }

    public void Dot(Vector2 centre, float radius, Color color)
    {
        if (radius <= 0f || color.a <= 0f) return;
        const int Sides = 20;
        int first = vertices.Count;
        Color clear = Clear(color);
        Add(centre, color);
        for (int i = 0; i <= Sides; i++)
        {
            float a = i * Mathf.PI * 2f / Sides;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Add(centre + dir * Mathf.Max(0f, radius - Feather * 0.5f), color);
            Add(centre + dir * (radius + Feather * 0.5f), clear);
            if (i == 0) continue;
            int p = first + 1 + (i - 1) * 2;
            triangles.Add(first); triangles.Add(p); triangles.Add(p + 2);
            Face(p, p + 1, p + 3, p + 2);
        }
    }

    /// <summary>
    /// A line through <paramref name="points"/>. <paramref name="from"/> and <paramref name="to"/> (0..1 of its length)
    /// draw only that part, so a line can draw itself.
    /// </summary>
    public void Line(IReadOnlyList<Vector2> points, float width, Color color, float from = 0f, float to = 1f)
    {
        if (points.Count < 2 || color.a <= 0f || to <= from || width <= 0f) return;
        Cut(points, Mathf.Clamp01(from), Mathf.Clamp01(to));
        if (path.Count < 2) return;

        float half = width * 0.5f, core = Mathf.Max(0f, half - Feather * 0.5f), rim = half + Feather * 0.5f;
        Color clear = Clear(color);
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 before = i > 0 ? (path[i] - path[i - 1]).normalized : Vector2.zero;
            Vector2 after = i < path.Count - 1 ? (path[i + 1] - path[i]).normalized : Vector2.zero;
            Vector2 along = (before + after).normalized;
            if (along == Vector2.zero) along = before != Vector2.zero ? before : after;
            var side = new Vector2(-along.y, along.x);
            // Corners: keep the width of both segments, but never spike.
            float bend = i > 0 && i < path.Count - 1 ? Mathf.Max(0.62f, Mathf.Abs(Vector2.Dot(side, new Vector2(-after.y, after.x)))) : 1f;
            side /= bend;

            int first = vertices.Count;
            Add(path[i] + side * rim, clear);
            Add(path[i] + side * core, color);
            Add(path[i] - side * core, color);
            Add(path[i] - side * rim, clear);
            if (i == 0) continue;
            for (int k = 0; k < 3; k++) Face(first - 4 + k, first + k, first + k + 1, first - 3 + k);
        }
    }

    /// <summary>The part of a line between two shares of its length, in <see cref="path"/>.</summary>
    void Cut(IReadOnlyList<Vector2> points, float from, float to)
    {
        path.Clear();
        float length = 0f;
        for (int i = 1; i < points.Count; i++) length += Vector2.Distance(points[i - 1], points[i]);
        if (length <= 0f) return;
        float start = from * length, end = to * length, at = 0f;
        for (int i = 1; i < points.Count && at < end; i++)
        {
            Vector2 a = points[i - 1], b = points[i];
            float d = Vector2.Distance(a, b);
            if (d <= 0f) continue;
            if (at + d > start)
            {
                if (path.Count == 0) path.Add(Vector2.Lerp(a, b, (start - at) / d));
                path.Add(at + d <= end ? b : Vector2.Lerp(a, b, (end - at) / d));
            }
            at += d;
        }
    }

    // ---------- Mesh ----------

    static Color Clear(Color c) => new Color(c.r, c.g, c.b, 0f);

    void Add(Vector2 position, Color c)
    {
        var v = UIVertex.simpleVert;
        v.position = position;
        v.color = c * color;
        vertices.Add(v);
    }

    void Face(int a, int b, int c, int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(c); triangles.Add(d); triangles.Add(a);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (vertices.Count > 0) vh.AddUIVertexStream(vertices, triangles);
    }
}
