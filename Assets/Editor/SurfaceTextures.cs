#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Surface textures for the rooms (wood grain, brushed metal, fabric, carpet, leather, paint, ceiling tiles, floor,
/// plastic, paper, cork). The textures are generated here, so they are the team's own work with no licence questions:
/// grey seamless detail maps plus matching normal maps, 512 px, in Assets/Textures/Surfaces/.
///
/// Tools > Scam Sense > Visual Style > Apply Surface Textures
///   1. (re)generates the textures,
///   2. switches each project material to the ScamSense/Surface shader with the right texture, keeping its colour,
///      smoothness, metallic and emission (screens, LEDs, light panels, glass, pictures and characters are left on
///      Standard),
///   3. reimports the Kenney models, whose materials get the same treatment in SoftRealismMaterials.
/// Safe to run again. To undo one material, set its shader back to Standard (colour and smoothness are unchanged).
/// The room builders only create materials that are missing, so a rebuild keeps the textures.
/// </summary>
public static class SurfaceTextures
{
    public const string Folder = "Assets/Textures/Surfaces";
    public const string ShaderPath = "Assets/Resources/Shaders/ScamSenseSurface.shader";
    const int Size = 512;

    public enum Kind { Wood, Metal, Fabric, Carpet, Leather, Wall, CeilingTile, Floor, Plastic, Paper, Cork }

    /// <summary>Tiles per metre, colour variation, bump strength, smoothness variation.</summary>
    static readonly Dictionary<Kind, (float scale, float albedo, float bump, float gloss)> Look = new Dictionary<Kind, (float, float, float, float)>
    {
        { Kind.Wood,        (0.8f, 0.70f, 0.45f, 0.40f) },
        { Kind.Metal,       (1.6f, 0.45f, 0.30f, 0.50f) },
        { Kind.Fabric,      (6.0f, 0.60f, 0.90f, 0.20f) },
        { Kind.Carpet,      (3.0f, 0.70f, 0.80f, 0.20f) },
        { Kind.Leather,     (3.0f, 0.45f, 0.70f, 0.60f) },
        { Kind.Wall,        (0.7f, 0.30f, 0.45f, 0.30f) },
        { Kind.CeilingTile, (1.2f, 0.60f, 0.80f, 0.20f) },
        { Kind.Floor,       (0.6f, 0.65f, 0.35f, 0.50f) },
        { Kind.Plastic,     (2.5f, 0.30f, 0.30f, 0.35f) },
        { Kind.Paper,       (4.0f, 0.35f, 0.25f, 0.20f) },
        { Kind.Cork,        (3.0f, 0.90f, 0.90f, 0.20f) },
    };

    // ------------------------------------------------------------------ entry point

    [MenuItem("Tools/Scam Sense/Visual Style/Apply Surface Textures")]
    public static void ApplyAll()
    {
        GenerateTextures();
        int converted = 0, skipped = 0;
        var report = new System.Text.StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var kind = ClassifyProject(m);
            if (kind == null) { skipped++; continue; }
            Apply(m, kind.Value);
            EditorUtility.SetDirty(m);
            report.AppendLine($"{Path.GetFileNameWithoutExtension(path)} -> {kind}");
            converted++;
        }
        AssetDatabase.SaveAssets();
        SoftRealismMaterials.ApplyAll();   // reimports the Kenney models; their materials pick up the textures there
        Debug.Log($"SurfaceTextures: {converted} project materials textured, {skipped} left on their own shader.\n{report}");
    }

    // ------------------------------------------------------------------ materials

    /// <summary>Switches a material to the surface shader, keeping its colour, smoothness, metallic and emission.</summary>
    public static void Apply(Material m, Kind kind)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/Surface_{kind}.png");
        var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/Surface_{kind}_Normal.png");
        if (shader == null || tex == null || nrm == null) return;

        Color color = m.HasProperty("_Color") ? m.color : Color.white;
        float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.5f;
        float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
        bool emissive = m.IsKeywordEnabled("_EMISSION") || m.shader == shader;
        Color emission = emissive && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
        Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
        var flags = m.globalIlluminationFlags;

        if (m.shader != shader) m.shader = shader;
        m.shaderKeywords = new string[0];
        m.color = color;
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", metal);
        m.SetColor("_EmissionColor", emission);
        m.SetTexture("_MainTex", main);
        m.SetTexture("_SurfaceTex", tex);
        m.SetTexture("_SurfaceNormal", nrm);
        var look = Look[kind];
        m.SetFloat("_SurfaceScale", look.scale);
        m.SetFloat("_SurfaceAlbedo", look.albedo);
        m.SetFloat("_SurfaceBump", look.bump);
        m.SetFloat("_SurfaceGloss", look.gloss);
        m.globalIlluminationFlags = flags;
        m.renderQueue = -1;
    }

    static readonly string[] SkipWords =
    {
        "Led", "Screen", "LightPanel", "Ui", "Trim", "Edge", "Glass", "Photo", "Art_", "Kid_", "FX_", "Clock",
        "String", "Pin", "Seam", "Grid", "SafetyYellow", "Leaf", "Highlight", "Fruit", "Ink", "Marker", "Coffee",
        "Cable", "Mlue", "Hair", "Skin", "Header", "Sticky", "AioScreen", "LedPanel", "Inlay", "BandTrim"
    };

    /// <summary>Which surface a project material is, or null to leave it alone.</summary>
    public static Kind? ClassifyProject(Material m)
    {
        if (m == null) return null;
        string n = m.name;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (m.shader != shader && m.shader.name != "Standard") return null;
        if (m.shader.name == "Standard" && m.HasProperty("_Mode") && m.GetFloat("_Mode") > 0.5f) return null;   // transparent / cutout
        if (m.renderQueue > 2450) return null;
        if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return null;   // pictures, printed sheets
        foreach (var w in SkipWords) if (n.Contains(w)) return null;
        if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.05f) return null;

        bool Has(params string[] words) { foreach (var w in words) if (n.Contains(w)) return true; return false; }

        if (Has("CeilingTile") || n == "R4_Ceiling") return Kind.CeilingTile;
        if (Has("Floor", "Soft Aqua")) return Kind.Floor;
        if (n == "Beige") return Kind.Floor;   // Level 1's ground floor (also one sofa cover)
        if (Has("Cork", "R4_Board")) return Kind.Cork;
        if (Has("Paper", "Notebook", "Manila", "Magazine", "Poster", "TentCard", "Tag", "Badge", "Cardboard", "Folder", "Binder", "Bag")) return Kind.Paper;
        if (Has("ChairFabric", "Fabric", "ChairMesh", "Slate gray", "R5_Partition") || n == "Red") return Kind.Fabric;
        if (Has("Wallnut", "Brown", "ShelfBoard", "Wood")) return Kind.Wood;
        if (Has("ChairBlack")) return Kind.Leather;
        if (Has("Metal", "Steel", "Chrome", "Handle", "Rack", "Locker", "Tower", "ChairFrame", "Silver", "Frame", "Vent",
                "Grille", "Drive", "Cabinet", "DeskLeg")) return Kind.Metal;
        if (Has("Wall", "Ceiling", "Taupe", "Forest Green", "Baseboard", "Skirting", "Kick", "Partition", "CounterPanel",
                "DeskCore", "BoardPanel", "Door", "ServerRoomBack", "AcWhite")) return Kind.Wall;
        if (IsWoodColour(m.color)) return Kind.Wood;
        return Kind.Plastic;   // desks, keyboards, bezels, mugs, bins, counters, whiteboards ...
    }

    /// <summary>Warm, saturated mid tones read as wood (desk tops, shelves); greys and whites stay plastic/laminate.</summary>
    static bool IsWoodColour(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        return h > 0.03f && h < 0.13f && s > 0.25f && v > 0.2f && v < 0.85f;
    }

    /// <summary>The surface for a Kenney Furniture Kit material (null = leave it alone). The kit reuses "wood" for
    /// cardboard and plant pots, and "metalLight" for screens and white appliances, so the model path decides those.</summary>
    public static Kind? ClassifyKenney(string materialName, string modelPath)
    {
        string model = Path.GetFileNameWithoutExtension(modelPath);
        if (model.StartsWith("cardboardBox")) return materialName.StartsWith("wood") ? Kind.Paper : (Kind?)null;
        if (model.StartsWith("plant") || model.StartsWith("pottedPlant")) return materialName.StartsWith("wood") ? Kind.Plastic : (Kind?)null;
        if (model.StartsWith("computer") || model == "laptop") return materialName.StartsWith("metal") ? Kind.Plastic : (Kind?)null;
        switch (materialName)
        {
            case "wood": case "woodDark": return Kind.Wood;
            case "metalLight": return Kind.Plastic;   // fridge, bath, sink, toilet: white enamel
            case "metal": case "metalMedium": case "metalDark": return Kind.Metal;
            case "carpet": case "carpetBlue": case "carpetDarker": case "carpetWhite": return Kind.Fabric;
            case "fur": return Kind.Carpet;
            case "_defaultMat": return Kind.Wall;
            default: return null;   // glass, plant, lamp
        }
    }

    // ------------------------------------------------------------------ textures

    [MenuItem("Tools/Scam Sense/Visual Style/Regenerate Surface Textures Only")]
    public static void GenerateTextures()
    {
        Directory.CreateDirectory(Folder);
        foreach (Kind k in System.Enum.GetValues(typeof(Kind)))
        {
            var (h, d, bump) = Make(k);
            Write($"{Folder}/Surface_{k}.png", Grey(d));
            Write($"{Folder}/Surface_{k}_Normal.png", NormalFromHeight(h, bump));
        }
        AssetDatabase.Refresh();
        foreach (Kind k in System.Enum.GetValues(typeof(Kind)))
        {
            Configure($"{Folder}/Surface_{k}.png", false);
            Configure($"{Folder}/Surface_{k}_Normal.png", true);
        }
    }

    static void Configure(string path, bool normal)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti == null) return;
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = false;   // detail is linear: 0.5 grey = no change
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 4;
        ti.filterMode = FilterMode.Trilinear;
        ti.maxTextureSize = Size;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
    }

    static void Write(string path, Color32[] px)
    {
        var t = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        t.SetPixels32(px);
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

    static Color32[] Grey(float[] d)
    {
        var px = new Color32[d.Length];
        for (int i = 0; i < d.Length; i++) { byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(d[i] * 255f), 0, 255); px[i] = new Color32(b, b, b, 255); }
        return px;
    }

    static Color32[] NormalFromHeight(float[] h, float strength)
    {
        var px = new Color32[h.Length];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = H(h, x + 1, y) - H(h, x - 1, y);
                float dy = H(h, x, y + 1) - H(h, x, y - 1);
                var n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                px[y * Size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
            }
        return px;
    }

    static float H(float[] h, int x, int y) => h[((y + Size) % Size) * Size + (x + Size) % Size];

    /// <summary>Height field, detail (0.5 mean) and normal strength for one surface.</summary>
    static (float[] h, float[] d, float bump) Make(Kind k)
    {
        var h = new float[Size * Size];
        var d = new float[Size * Size];
        float bump = 4f;
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = (float)x / Size, v = (float)y / Size;
                float hh, dd;
                switch (k)
                {
                    case Kind.Wood:
                    {
                        // Grain runs along u: slow rings warped by noise, plus fine fibres.
                        float warp = Fbm(u, v, 2, 3, 2, 0) * 0.45f;
                        float rings = Mathf.Sin((v * 16f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        rings = rings * rings;   // thin dark late-wood lines, wide light early wood
                        float fibre = Fbm(u, v, 4, 160, 3, 11);
                        float blotch = Fbm(u, v, 2, 6, 2, 23);
                        dd = 0.5f - rings * 0.16f + fibre * 0.16f + blotch * 0.08f;
                        hh = rings * 0.25f + fibre * 0.9f;
                        bump = 5f;
                        break;
                    }
                    case Kind.Metal:
                    {
                        float streak = Fbm(u, v, 1, 256, 3, 31);
                        float streak2 = Fbm(u, v, 2, 64, 2, 37);
                        float blotch = Fbm(u, v, 3, 3, 2, 41);
                        dd = 0.5f + streak * 0.14f + streak2 * 0.08f + blotch * 0.10f;
                        hh = streak + streak2 * 0.5f;
                        bump = 2.5f;
                        break;
                    }
                    case Kind.Fabric:
                    {
                        const int N = 48;
                        bool over = (((int)(u * N) + (int)(v * N)) & 1) == 0;
                        float thread = over ? Mathf.Abs(Mathf.Sin(u * N * Mathf.PI)) : Mathf.Abs(Mathf.Sin(v * N * Mathf.PI));
                        float fuzz = Fbm(u, v, 64, 64, 2, 51);
                        float mottle = Fbm(u, v, 4, 4, 2, 53);
                        dd = 0.5f + (thread - 0.6f) * 0.22f + fuzz * 0.10f + mottle * 0.08f;
                        hh = thread + fuzz * 0.4f;
                        bump = 3f;
                        break;
                    }
                    case Kind.Carpet:
                    {
                        float tuft = Fbm(u, v, 96, 96, 2, 61);
                        float mottle = Fbm(u, v, 6, 6, 3, 67);
                        dd = 0.5f + tuft * 0.30f + mottle * 0.12f;
                        hh = tuft;
                        bump = 6f;
                        break;
                    }
                    case Kind.Leather:
                    {
                        float crease = 1f - Mathf.Abs(Fbm(u, v, 12, 12, 3, 71)) * 2.2f;
                        float pores = Fbm(u, v, 128, 128, 1, 73);
                        dd = 0.5f + (crease - 0.6f) * 0.12f + pores * 0.06f;
                        hh = crease * 0.8f + pores * 0.3f;
                        bump = 3f;
                        break;
                    }
                    case Kind.Wall:
                    {
                        float mottle = Fbm(u, v, 3, 3, 4, 81);
                        float peel = Fbm(u, v, 64, 64, 2, 83);
                        dd = 0.5f + mottle * 0.14f + peel * 0.06f;
                        hh = peel;
                        bump = 2.5f;
                        break;
                    }
                    case Kind.CeilingTile:
                    {
                        float fissure = Fbm(u, v, 24, 24, 3, 91);
                        float pit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.34f, fissure));
                        float mottle = Fbm(u, v, 4, 4, 2, 93);
                        dd = 0.56f - pit * 0.22f + mottle * 0.06f;
                        hh = -pit;
                        bump = 4f;
                        break;
                    }
                    case Kind.Floor:
                    {
                        float mottle = Fbm(u, v, 3, 3, 4, 101);
                        float fleck = Fbm(u, v, 80, 80, 1, 103);
                        float chip = Mathf.InverseLerp(0.30f, 0.45f, Mathf.Abs(fleck));
                        dd = 0.5f + mottle * 0.12f + (fleck > 0 ? chip : -chip) * 0.10f;
                        hh = mottle * 0.3f + fleck * 0.2f;
                        bump = 1.5f;
                        break;
                    }
                    case Kind.Plastic:
                    {
                        float grain = Fbm(u, v, 96, 96, 2, 111);
                        float mottle = Fbm(u, v, 4, 4, 2, 113);
                        dd = 0.5f + grain * 0.08f + mottle * 0.06f;
                        hh = grain;
                        bump = 1.5f;
                        break;
                    }
                    case Kind.Paper:
                    {
                        float f1 = Fbm(u, v, 4, 96, 2, 121), f2 = Fbm(u, v, 96, 4, 2, 123);
                        float mottle = Fbm(u, v, 6, 6, 2, 127);
                        dd = 0.5f + (f1 + f2) * 0.06f + mottle * 0.06f;
                        hh = f1 + f2;
                        bump = 1.5f;
                        break;
                    }
                    default: // Cork
                    {
                        float grain = Fbm(u, v, 40, 40, 3, 131);
                        float speck = Fbm(u, v, 96, 96, 1, 137);
                        dd = 0.5f + grain * 0.45f + speck * 0.15f;
                        hh = grain + speck * 0.5f;
                        bump = 5f;
                        break;
                    }
                }
                h[y * Size + x] = hh;
                d[y * Size + x] = Mathf.Clamp01(dd);
            }
        // Re-centre the detail on 0.5, so the average colour of every material stays exactly as it was.
        double sum = 0; foreach (var f in d) sum += f;
        float shift = 0.5f - (float)(sum / d.Length);
        for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp01(d[i] + shift);
        return (h, d, bump * Size / 512f);
    }

    // ------------------------------------------------------------------ seamless noise

    /// <summary>Tileable fractal gradient noise in about -0.5..0.5. px/py = cells across the texture on the first octave.</summary>
    static float Fbm(float u, float v, int px, int py, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += Noise(u * px, v * py, px, py, seed + o * 17) * amp;
            norm += amp;
            amp *= 0.5f; px *= 2; py *= 2;
        }
        return sum / norm * 0.7f;
    }

    static float Noise(float x, float y, int px, int py, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float sx = fx * fx * fx * (fx * (fx * 6 - 15) + 10), sy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
        float n00 = Grad(x0, y0, fx, fy, px, py, seed), n10 = Grad(x0 + 1, y0, fx - 1, fy, px, py, seed);
        float n01 = Grad(x0, y0 + 1, fx, fy - 1, px, py, seed), n11 = Grad(x0 + 1, y0 + 1, fx - 1, fy - 1, px, py, seed);
        return Mathf.Lerp(Mathf.Lerp(n00, n10, sx), Mathf.Lerp(n01, n11, sx), sy);
    }

    static float Grad(int ix, int iy, float dx, float dy, int px, int py, int seed)
    {
        ix = ((ix % px) + px) % px; iy = ((iy % py) + py) % py;
        uint hsh = (uint)(ix * 73856093) ^ (uint)(iy * 19349663) ^ (uint)(seed * 83492791);
        hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15;
        float a = (hsh & 0xFFFF) / 65535f * Mathf.PI * 2f;
        return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
    }
}
#endif
