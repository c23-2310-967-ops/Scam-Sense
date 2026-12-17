#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Light fixtures and screen content (Docs/Visual_Assessment_2026-12-16.md, items 1.3 and 1.4).
///   - Room 2's two hanging cube lamps become recessed square LED panels flush with the ceiling. The lamp objects stay
///     (only their renderers are turned off), so nothing that refers to them breaks; the room's lights are unchanged.
///   - Decor monitors and laptops that showed a blank grey face get a glowing screen: a lock screen, a dashboard or a
///     log feed (generated textures, all fictional). Interactive computers (ComputerTerminal, CaseFilesTerminal,
///     FinalCaseTerminal, InvestigationStation) are skipped, because they draw their own screens while playing.
/// Everything new sits under one "Fixtures_Screens" object per scene; running again replaces it.
///   Tools > Scam Sense > Environment > Light Fixtures and Screens   (also run by Cinematic Lighting)
/// </summary>
public static class FixturesAndScreens
{
    const string RootName = "Fixtures_Screens";
    const string TexFolder = "Assets/Textures/Screens";
    const string MatFolder = "Assets/Materials/Screens";
    static readonly string[] Scenes = { "Game", "Room2_InvestigationOffice", "Room3_DigitalTrap", "Room4_DigitalForensicsLab", "Room5_MacLab" };
    static readonly string[] Interactive = { "ComputerTerminal", "CaseFilesTerminal", "FinalCaseTerminal", "InvestigationStation" };
    enum Content { Lock, Dashboard, Logs }

    [MenuItem("Tools/Scam Sense/Environment/Light Fixtures and Screens")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = SceneManager.GetActiveScene().path;
        Apply();
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
    }

    /// <summary>Opens, changes and saves each room scene (the caller restores the open scene).</summary>
    public static void Apply()
    {
        MakeTextures();
        var report = new System.Text.StringBuilder();
        foreach (var name in Scenes)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + name + ".unity", OpenSceneMode.Single);
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            int lamps = name == "Room2_InvestigationOffice" ? Lamps(root.transform) : 0;
            if (name == "Room2_InvestigationOffice") Room2Fabrics();
            int screens = Screens(root.transform);
            if (root.transform.childCount == 0) Object.DestroyImmediate(root);
            report.AppendLine($"{name}: {lamps} lamp(s) replaced, {screens} screen(s) added");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("FixturesAndScreens:\n" + report);
    }

    // ------------------------------------------------------------------ lamps

    static int Lamps(Transform root)
    {
        var frameMat = Mat("Fixture_Frame", "#2A3140", 0.55f, 0.6f, null, 0f, null);
        var panelMat = Mat("Fixture_Panel", "#E6EEFF", 0.2f, 0f, "#E6EEFF", 1.45f, null);
        int n = 0;
        foreach (var name in new[] { "CeilingLamp_1", "CeilingLamp_2" })
        {
            var lamp = GameObject.Find(name);
            if (lamp == null) { Debug.LogWarning("FixturesAndScreens: Room 2 has no " + name); continue; }
            var lr = lamp.GetComponentsInChildren<Renderer>(true);
            if (lr.Length == 0) continue;
            Vector3 c = lr[0].bounds.center;
            float ceiling = CeilingAbove(c);
            foreach (var r in lr) { Undo.RecordObject(r, "lamp"); r.enabled = false; }

            var fixture = new GameObject("LedPanel_" + name.Substring(name.Length - 1)).transform;
            fixture.SetParent(root, false);
            fixture.position = new Vector3(c.x, ceiling, c.z);
            Box(fixture, "Frame", new Vector3(0, -0.015f, 0), new Vector3(0.66f, 0.03f, 0.66f), frameMat);
            Box(fixture, "Diffuser", new Vector3(0, -0.032f, 0), new Vector3(0.60f, 0.006f, 0.60f), panelMat);
            n++;
        }
        return n;
    }

    // ------------------------------------------------------------------ Room 2 fabrics (assessment item 2.3)

    /// <summary>
    /// Room 2's rug and chairs used the shared pastel Kenney fabrics (pink "carpet" and dusty-rose "carpetDarker"),
    /// which clash with the dark navy office. Room 2 gets its own materials; Level 1's home keeps the shared ones.
    /// Rug: warm grey with a darker border, so it still stands out from the navy floor. Chairs: charcoal and slate.
    /// </summary>
    static void Room2Fabrics()
    {
        var rugField = FabricMat("R2_RugField", "#6E665D", SurfaceTextures.Kind.Carpet);
        var rugBorder = FabricMat("R2_RugBorder", "#3F3934", SurfaceTextures.Kind.Carpet);
        var deskSeat = FabricMat("R2_ChairFabric", "#363B44", SurfaceTextures.Kind.Fabric);
        var lounge = FabricMat("R2_LoungeFabric", "#4B5262", SurfaceTextures.Kind.Fabric);
        // Book spines: dusty rose becomes leather brown, bright mint becomes muted slate blue (cyan stays for tech)
        var spineA = FabricMat("R2_BookSpineBrown", "#9A6A4C", SurfaceTextures.Kind.Paper);
        var spineB = FabricMat("R2_BookSpineSlate", "#5A7A9C", SurfaceTextures.Kind.Paper);
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            string model = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mf.sharedMesh));
            var mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name;
                Material to = null;
                if (model == "rugRectangle" && (n == "carpet" || n == rugField.name)) to = rugField;
                else if (model == "rugRectangle" && (n == "carpetDarker" || n == rugBorder.name)) to = rugBorder;
                else if (model == "chairDesk" && (n == "carpet" || n == deskSeat.name)) to = deskSeat;
                else if (model == "loungeChairRelax" && (n == "carpet" || n == lounge.name)) to = lounge;
                else if (model == "books" && (n == "carpetDarker" || n == spineA.name)) to = spineA;
                else if (model == "books" && (n == "plant" || n == spineB.name)) to = spineB;
                if (to != null && mats[i] != to) { mats[i] = to; changed = true; }
            }
            if (changed) { Undo.RecordObject(r, "Room 2 fabrics"); r.sharedMaterials = mats; }
        }
    }

    static Material FabricMat(string name, string hex, SurfaceTextures.Kind kind)
    {
        string path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString(hex, out var c);
        m.color = c;
        m.SetFloat("_Glossiness", 0.15f);
        m.SetFloat("_Metallic", 0f);
        SurfaceTextures.Apply(m, kind);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>The underside of the ceiling above a point (ceiling renderers only; falls back to the point + 0.35 m).</summary>
    static float CeilingAbove(Vector3 p)
    {
        float best = float.MaxValue;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.name.Contains("Ceiling") || r.name.Contains("Lamp")) continue;
            var b = r.bounds;
            if (b.size.y > 0.5f || p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z || b.min.y < p.y) continue;
            best = Mathf.Min(best, b.min.y);
        }
        return best < float.MaxValue ? best : p.y + 0.35f;
    }

    static void Box(Transform parent, string name, Vector3 local, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    // ------------------------------------------------------------------ screens

    static int Screens(Transform root)
    {
        var mats = new Dictionary<Content, Material>
        {
            { Content.Lock, ScreenMat(Content.Lock) }, { Content.Dashboard, ScreenMat(Content.Dashboard) }, { Content.Logs, ScreenMat(Content.Logs) },
        };
        // Small objects that could already be a screen (a glowing quad, a wallpaper plane, a world-space UI)
        var others = new List<Renderer>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.bounds.size.magnitude < 2.5f) others.Add(r);

        int n = 0, pick = 0;
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
            string model = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mf.sharedMesh));
            bool laptop = model == "laptop";
            if (model != "computerScreen" && !laptop) continue;
            if (IsInteractive(mf.transform)) continue;
            if (!ScreenFace(mf, out Vector3 centre, out Vector3 normal, out Vector3 up, out Vector2 size)) continue;

            bool covered = false;
            foreach (var r in others)
            {
                if (r.transform == mf.transform || r.transform.IsChildOf(root)) continue;
                var e = r.bounds.size;   // only a thin, flat panel counts as an existing screen (not a computer box behind it)
                if (Mathf.Min(e.x, Mathf.Min(e.y, e.z)) > 0.03f) continue;
                for (float k = 0f; k <= 0.06f && !covered; k += 0.01f)
                    if (r.bounds.Contains(centre + normal * k)) covered = true;
                if (covered) break;
            }
            if (covered) continue;
            centre += normal * InFrontOfNeighbours(mf, root, centre, normal, up, size);

            var content = laptop ? Content.Logs : (Content)(pick++ % 3);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Screen_" + mf.name;
            quad.transform.SetParent(root, true);
            quad.transform.position = centre + normal * 0.006f;
            quad.transform.rotation = Quaternion.LookRotation(-normal, up);
            quad.transform.localScale = new Vector3(size.x * 0.94f, size.y * 0.92f, 1f);
            var qr = quad.GetComponent<MeshRenderer>();
            qr.sharedMaterial = mats[content];
            qr.shadowCastingMode = ShadowCastingMode.Off;
            n++;
        }
        return n;
    }

    /// <summary>
    /// How far to move the screen forward so it is in front of any other model overlapping the display area
    /// (some desks have a second monitor model placed over the first). Only surfaces up to 5 cm in front count.
    /// </summary>
    static float InFrontOfNeighbours(MeshFilter self, Transform root, Vector3 centre, Vector3 normal, Vector3 up, Vector2 size)
    {
        var right = Vector3.Cross(up, normal);
        var area = new Bounds(centre, Vector3.one * Mathf.Max(size.x, size.y));
        float push = 0f;
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf == self || mf.sharedMesh == null || mf.transform.IsChildOf(root)) continue;   // the editor can read any mesh
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled || !r.bounds.Intersects(area)) continue;
            // Cast short lines along the display's facing direction from a 5 x 5 grid over the display and keep the
            // furthest hit within 5 cm in front (a big flat face has vertices only at its corners, so test surfaces).
            var m = mf.transform.localToWorldMatrix;
            var v = mf.sharedMesh.vertices;
            var tris = mf.sharedMesh.triangles;
            for (int gx = -2; gx <= 2; gx++)
                for (int gy = -2; gy <= 2; gy++)
                {
                    var origin = centre + right * (size.x * 0.2f * gx) + up * (size.y * 0.2f * gy) - normal * 0.02f;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        if (!RayTriangle(origin, normal, m.MultiplyPoint3x4(v[tris[i]]), m.MultiplyPoint3x4(v[tris[i + 1]]), m.MultiplyPoint3x4(v[tris[i + 2]]), out float t)) continue;
                        float d = t - 0.02f;
                        if (d > push && d < 0.05f) push = d;
                    }
                }
        }
        return push;
    }

    static bool RayTriangle(Vector3 o, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        t = 0f;
        Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < 1e-9f) return false;
        float inv = 1f / det;
        Vector3 s = o - a;
        float u = Vector3.Dot(s, p) * inv;
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(s, e1);
        float w = Vector3.Dot(dir, q) * inv;
        if (w < 0f || u + w > 1f) return false;
        t = Vector3.Dot(e2, q) * inv;
        return t > 0f;
    }

    static bool IsInteractive(Transform t)
    {
        for (var p = t; p != null; p = p.parent)
            foreach (var c in p.GetComponents<MonoBehaviour>())
                if (c != null && System.Array.IndexOf(Interactive, c.GetType().Name) >= 0) return true;
        return false;
    }

    /// <summary>
    /// The display face of a Kenney monitor or laptop: the largest flat, upright area of its second material slot
    /// (the light "metal" panel), in world space.
    /// </summary>
    static bool ScreenFace(MeshFilter mf, out Vector3 centre, out Vector3 normal, out Vector3 up, out Vector2 size)
    {
        centre = normal = up = Vector3.zero; size = Vector2.zero;
        var mesh = mf.sharedMesh;
        if (mesh.subMeshCount < 2) return false;
        var verts = mesh.vertices;
        var tris = mesh.GetTriangles(1);
        var m = mf.transform.localToWorldMatrix;
        var groups = new Dictionary<Vector3Int, (float area, Vector3 nsum, List<Vector3> pts)>();
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = m.MultiplyPoint3x4(verts[tris[i]]), b = m.MultiplyPoint3x4(verts[tris[i + 1]]), c = m.MultiplyPoint3x4(verts[tris[i + 2]]);
            var cr = Vector3.Cross(b - a, c - a);
            float area = cr.magnitude * 0.5f;
            if (area < 1e-6f) continue;
            var n = cr.normalized;
            if (Mathf.Abs(n.y) > 0.8f) continue;   // tops and bottoms
            var key = new Vector3Int(Mathf.RoundToInt(n.x * 20), Mathf.RoundToInt(n.y * 20), Mathf.RoundToInt(n.z * 20));
            if (!groups.TryGetValue(key, out var g)) g = (0f, Vector3.zero, new List<Vector3>());
            g.area += area; g.nsum += cr; g.pts.Add(a); g.pts.Add(b); g.pts.Add(c);
            groups[key] = g;
        }
        Vector3Int bestKey = default; float bestArea = 0f;
        foreach (var kv in groups) if (kv.Value.area > bestArea) { bestArea = kv.Value.area; bestKey = kv.Key; }
        if (bestArea < 0.01f) return false;

        normal = groups[bestKey].nsum.normalized;   // the exact face direction (the key is only a rounded bin)
        up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
        var right = Vector3.Cross(up, normal);
        var pts = groups[bestKey].pts;
        float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue, depth = float.MinValue;
        foreach (var p in pts)
        {
            float r = Vector3.Dot(p, right), u = Vector3.Dot(p, up), d = Vector3.Dot(p, normal);
            minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r); minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u); depth = Mathf.Max(depth, d);
        }
        size = new Vector2(maxR - minR, maxU - minU);
        if (size.x < 0.1f || size.y < 0.08f) return false;
        // The display is not always one flat plane (some monitors bow out), so sit in front of every part of the
        // model that lies inside the display area, not only the largest face.
        float midR = (minR + maxR) * 0.5f, midU = (minU + maxU) * 0.5f;
        foreach (var v in verts)
        {
            var p = m.MultiplyPoint3x4(v);
            if (Mathf.Abs(Vector3.Dot(p, right) - midR) > size.x * 0.47f || Mathf.Abs(Vector3.Dot(p, up) - midU) > size.y * 0.46f) continue;
            float d = Vector3.Dot(p, normal);
            if (d - depth < 0.05f) depth = Mathf.Max(depth, d);   // ignore anything far in front (a desk item, the keyboard)
        }
        centre = right * (minR + maxR) * 0.5f + up * (minU + maxU) * 0.5f + normal * depth;
        return true;
    }

    // ------------------------------------------------------------------ materials and textures

    static Material ScreenMat(Content c)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexFolder}/Screen_{c}.png");
        return Mat("Screen_" + c, "#05070C", 0.45f, 0f, "#FFFFFF", 0.85f, tex);
    }

    static Material Mat(string name, string hex, float smooth, float metal, string emissionHex, float emission, Texture2D emissionMap)
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Screens");
        string path = $"{MatFolder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString(hex, out var col);
        m.color = col;
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", metal);
        if (emissionHex != null)
        {
            ColorUtility.TryParseHtmlString(emissionHex, out var e);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", e * emission);
            m.SetTexture("_EmissionMap", emissionMap);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    const int W = 512, H = 320;
    static readonly Color Bg = Hex("#0A1322"), Bg2 = Hex("#0F1E36"), Cyan = Hex("#38BDF8"), Teal = Hex("#22D3EE"), Green = Hex("#34D399"),
        Amber = Hex("#F59E0B"), Red = Hex("#F43F5E"), Grey = Hex("#64748B"), Light = Hex("#CBD5E1");

    static void MakeTextures()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Textures")) AssetDatabase.CreateFolder("Assets", "Textures");
        if (!AssetDatabase.IsValidFolder(TexFolder)) AssetDatabase.CreateFolder("Assets/Textures", "Screens");
        foreach (Content c in System.Enum.GetValues(typeof(Content)))
        {
            var px = new Color[W * H];
            var rnd = new System.Random(17 + (int)c);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    px[y * W + x] = Color.Lerp(Bg, Bg2, (float)y / H * 0.8f + (float)x / W * 0.2f);
            switch (c)
            {
                case Content.Lock:
                    // soft cyan glow, a lock badge, the time as bars and a sign-in field
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.5f, H * 0.62f)) / (W * 0.6f);
                            px[y * W + x] = Color.Lerp(px[y * W + x], Cyan * 0.35f, Mathf.Clamp01(1f - d) * 0.5f);
                        }
                    Ring(px, W / 2, 205, 26, 5, Cyan);
                    Rect(px, W / 2 - 14, 186, 28, 22, Cyan);
                    Rect(px, W / 2 - 70, 140, 140, 14, Light);
                    Rect(px, W / 2 - 110, 92, 220, 26, Hex("#1E293B"));
                    Rect(px, W / 2 - 104, 101, 60, 8, Grey);
                    Rect(px, W / 2 + 82, 94, 24, 22, Cyan);
                    Rect(px, W / 2 - 50, 60, 100, 6, Grey);
                    break;
                case Content.Dashboard:
                    Rect(px, 0, H - 24, W, 24, Hex("#0B2A44"));
                    Rect(px, 12, H - 16, 90, 8, Cyan); Rect(px, W - 80, H - 16, 64, 8, Grey);
                    for (int i = 0; i < 3; i++)
                    {
                        int x0 = 12 + i * 166;
                        Rect(px, x0, 170, 154, 112, Hex("#13233D"));
                        Rect(px, x0 + 10, 264, 60, 6, Light);
                        for (int b = 0; b < 10; b++)
                        {
                            int h = 12 + rnd.Next(60);
                            Rect(px, x0 + 12 + b * 14, 182, 9, h, b == 6 && i == 1 ? Red : (i == 2 ? Green : Cyan));
                        }
                    }
                    Rect(px, 12, 16, W - 24, 140, Hex("#13233D"));
                    Rect(px, 24, 136, 90, 6, Light);
                    int py = 60;
                    for (int x = 24; x < W - 24; x++)
                    {
                        py = Mathf.Clamp(py + rnd.Next(-3, 4), 30, 118);
                        Rect(px, x, py, 1, 3, Teal);
                        Rect(px, x, 28, 1, Mathf.Max(0, py - 28), Teal * 0.18f, true);
                    }
                    break;
                default: // Logs
                    Rect(px, 0, H - 20, W, 20, Hex("#0B2A44"));
                    Rect(px, 10, H - 13, 70, 6, Green);
                    for (int line = 0; line < 22; line++)
                    {
                        int y = H - 36 - line * 13;
                        if (y < 6) break;
                        Rect(px, 10, y, 40, 6, Grey);
                        int len = 80 + rnd.Next(300);
                        int roll = rnd.Next(10);
                        Color col = roll < 6 ? Light * 0.85f : roll < 8 ? Green : roll < 9 ? Amber : Red;
                        Rect(px, 58, y, len, 6, col);
                    }
                    Rect(px, 10, 6, 8, 8, Green);
                    break;
            }
            var t = new Texture2D(W, H, TextureFormat.RGB24, false);
            t.SetPixels(px); t.Apply();
            string path = $"{TexFolder}/Screen_{c}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 512;
            ti.SaveAndReimport();
        }
    }

    static void Rect(Color[] px, int x0, int y0, int w, int h, Color c, bool add = false)
    {
        for (int y = Mathf.Max(0, y0); y < Mathf.Min(H, y0 + h); y++)
            for (int x = Mathf.Max(0, x0); x < Mathf.Min(W, x0 + w); x++)
                px[y * W + x] = add ? px[y * W + x] + c : c;
    }

    static void Ring(Color[] px, int cx, int cy, int r, int thick, Color c)
    {
        for (int y = cy - r - thick; y <= cy + r + thick; y++)
            for (int x = cx - r - thick; x <= cx + r + thick; x++)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) continue;
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                if (Mathf.Abs(d - r) <= thick * 0.5f && y >= cy) px[y * W + x] = c;
            }
    }

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
}
#endif
