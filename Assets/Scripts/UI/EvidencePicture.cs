using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A still picture of the evidence (the phone's screen, a monitor, the case sheet) cut into pieces that move on their
/// own, so what the player judged can slip apart, break into blocks or tear. Pieces are placed on the evidence itself
/// (0..1 across it), so they stay on it while the phone sways or the camera moves.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class EvidencePicture : MaskableGraphic
{
    public class Piece
    {
        /// <summary>Four corners per quad, 0..1 across the evidence (0,0 = bottom left).</summary>
        public Vector2[] quads;
        /// <summary>The point it turns and scales around, 0..1.</summary>
        public Vector2 pivot;
        /// <summary>How far it has moved, in layout units.</summary>
        public Vector2 offset;
        public float angle;
        public Vector2 scale = Vector2.one;
        /// <summary>Alpha 0 = not drawn.</summary>
        public Color color = Color.white;
        internal Vector2[] uv;

        public static Vector2[] Box(float x0, float y0, float x1, float y1) =>
            new[] { new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(x1, y0) };
    }

    readonly List<Piece> pieces = new List<Piece>();
    RectTransform evidence;
    Texture2D picture;
    Rect taken;   // pixels

    public override Texture mainTexture => picture != null ? picture : base.mainTexture;

    /// <summary>A picture has been taken and is being shown in pieces.</summary>
    public bool Ready => picture != null;

    public static EvidencePicture Create(string name, Transform parent)
    {
        var r = UIKit.Rect(name, parent);
        UIKit.Stretch(r);
        var p = r.gameObject.AddComponent<EvidencePicture>();
        p.raycastTarget = false;
        return p;
    }

    /// <summary>
    /// Photographs the evidence as it is on screen now. Call it at the end of a frame (WaitForEndOfFrame).
    /// False = it is not on screen, so there is nothing to break.
    /// </summary>
    public bool Take(RectTransform target)
    {
        Drop();
        if (target == null || !target.gameObject.activeInHierarchy || !MessageInvestigation.ScreenRect(target, out var r)) return false;
        r = Rect.MinMaxRect(Mathf.Floor(Mathf.Clamp(r.xMin, 0f, Screen.width)), Mathf.Floor(Mathf.Clamp(r.yMin, 0f, Screen.height)),
                            Mathf.Ceil(Mathf.Clamp(r.xMax, 0f, Screen.width)), Mathf.Ceil(Mathf.Clamp(r.yMax, 0f, Screen.height)));
        if (r.width < 16f || r.height < 16f) return false;
        evidence = target;
        taken = r;
        picture = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGB24, false) { name = "EvidencePicture", wrapMode = TextureWrapMode.Clamp };
        picture.ReadPixels(r, 0, 0, false);
        picture.Apply(false, true);
        SetMaterialDirty();
        return true;
    }

    /// <summary>Adds a piece cut from the picture as it was taken. Add the ones that lie underneath first.</summary>
    public Piece Add(Piece piece)
    {
        piece.uv = new Vector2[piece.quads.Length];
        for (int i = 0; i < piece.quads.Length; i++)
        {
            Vector2 p = Pixels(piece.quads[i]);
            piece.uv[i] = new Vector2((p.x - taken.x) / taken.width, (p.y - taken.y) / taken.height);
        }
        pieces.Add(piece);
        return piece;
    }

    /// <summary>Lets go of the picture and its pieces.</summary>
    public void Drop()
    {
        pieces.Clear();
        if (picture != null) Destroy(picture);
        picture = null;
        evidence = null;
        SetAllDirty();
    }

    public void Show() => SetVerticesDirty();

    protected override void OnDestroy()
    {
        if (picture != null) Destroy(picture);
        base.OnDestroy();
    }

    // ---------- Positions ----------

    /// <summary>A point of the evidence (0..1) on the screen, in pixels, wherever the evidence is now.</summary>
    Vector2 Pixels(Vector2 point) => Pixels(evidence, point);

    public static Vector2 Pixels(RectTransform evidence, Vector2 point)
    {
        if (evidence == null) return Vector2.zero;
        var canvas = evidence.GetComponentInParent<Canvas>();
        Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null
                   : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        var r = evidence.rect;
        var world = evidence.TransformPoint(new Vector3(r.x + r.width * point.x, r.y + r.height * point.y, 0f));
        return RectTransformUtility.WorldToScreenPoint(cam, world);
    }

    /// <summary>Where a point of the evidence is now, in layout units, moved along with <paramref name="piece"/> (null = not moved).</summary>
    public Vector2 Place(Vector2 point, Piece piece = null)
    {
        Vector2 p = VectorLayer.FromScreen(canvas, Pixels(point));
        return piece == null ? p : Move(p, VectorLayer.FromScreen(canvas, Pixels(piece.pivot)), piece);
    }

    static Vector2 Move(Vector2 p, Vector2 pivot, Piece piece)
    {
        Vector2 d = Vector2.Scale(p - pivot, piece.scale);
        float a = piece.angle * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
        return pivot + piece.offset + new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (picture == null || evidence == null) return;
        foreach (var piece in pieces)
        {
            if (piece.color.a <= 0.003f) continue;
            Vector2 pivot = Place(piece.pivot);
            Color32 tint = piece.color * color;
            for (int i = 0; i < piece.quads.Length; i++)
            {
                if (i % 4 == 0)
                {
                    int first = vh.currentVertCount;
                    vh.AddTriangle(first, first + 1, first + 2);
                    vh.AddTriangle(first + 2, first + 3, first);
                }
                vh.AddVert(Move(Place(piece.quads[i]), pivot, piece), tint, piece.uv[i]);
            }
        }
    }
}
