using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Places the key and the locked exit door in Rooms 1-4 (Tools > Scam Sense > Escape Room > Build Exit Doors And Keys)
/// and names the keys in the level assets. All four doors are in the south wall: the tool cuts the opening, hangs the
/// room's own door on a hinge (Room 1 copies the house's door), and adds a short hallway behind it.
/// Everything new sits under one root, "RoomProgression". The objects it replaces are only switched off, so running
/// it again first puts the room back as it was and then rebuilds.
/// Which key opens which room is not set here: it follows LevelDefinition > Next Level Id.
/// </summary>
public static class RoomExitBuilder
{
    public const string RootName = "RoomProgression";
    const string Mats = "Assets/Materials/Investigation/";

    class Plan
    {
        public string scene, level;
        public string keyName, keyPlace, doorName;
        public Color keyColor;
        // Door
        public float gapMin, gapMax, gapTop, floorY, wallZ;
        public bool hingeAtMax;
        public string wall;                         // the wall that gets the opening
        public string[] trims = new string[0];      // skirting and trim strips that would cross the doorway
        public string[] leaf = new string[0];       // the existing door's parts: copied onto the hinge, originals off
        public string floorMat, lamp;
        public Vector3 lockAt;
        // Key
        public Vector3 keyAt;
        public float reach = 2.6f;
        public string container;                    // puzzle node of the locker the key lies in
    }

    static readonly Plan[] Plans =
    {
        new Plan
        {
            scene = "Game", level = "Level1_TheFirstCase",
            keyName = "Office Key", keyPlace = "it is upstairs, on the computer desk", doorName = "front door",
            keyColor = new Color(0.22f, 0.74f, 0.97f),
            wall = "Room/WallSouth", gapMin = 6.36f, gapMax = 7.51f, gapTop = 0.64f, floorY = -1.64f, wallZ = -6.2f, hingeAtMax = true,
            floorMat = "Room/Floor", lockAt = new Vector3(6.47f, -0.36f, -6.04f),
            keyAt = new Vector3(2.38f, 3.75f, 6.82f),
        },
        new Plan
        {
            scene = "Room2_InvestigationOffice", level = "Level2_TheInvestigation",
            keyName = "Cyber Room Key", keyPlace = "it is on the shelf under the investigation board", doorName = "office door",
            keyColor = new Color(0.98f, 0.62f, 0.18f),
            wall = "Environment/Wall_South", trims = new[] { "Environment/Trim_S" }, leaf = new[] { "Environment/Door/door" },
            gapMin = 1.95f, gapMax = 3.25f, gapTop = 2.95f, floorY = 0f, wallZ = -3.6f, hingeAtMax = false,
            floorMat = "Environment/Floor", lockAt = new Vector3(3.12f, 1.2f, -3.42f),
            keyAt = new Vector3(-4.34f, 0.93f, 0.3f),
        },
        new Plan
        {
            scene = "Room3_DigitalTrap", level = "Level3_TheDigitalTrap",
            keyName = "Forensics Lab Key", keyPlace = "it is inside the two-factor locker", doorName = "exit door",
            keyColor = new Color(0.35f, 0.85f, 0.45f),
            wall = "Environment/Structure/Wall_South", trims = new[] { "Environment/Structure/Baseboard_S" },
            leaf = new[] { "Environment/Structure/Door", "Environment/Structure/DoorWindow", "Environment/Structure/DoorHandle" },
            gapMin = 3.78f, gapMax = 4.82f, gapTop = 2.18f, floorY = 0f, wallZ = -4.6f, hingeAtMax = true,
            floorMat = "Environment/Structure/Floor", lamp = "Environment/Structure/BadgeReaderLed", lockAt = new Vector3(3.87f, 1.14f, -4.435f),
            keyAt = new Vector3(5.68f, 1.65f, 3f), container = "mfa_locker",
        },
        new Plan
        {
            scene = "Room4_DigitalForensicsLab", level = "Level4_DigitalForensicsLab",
            keyName = "Campus Lab Key", keyPlace = "it is inside the evidence locker", doorName = "security door",
            keyColor = new Color(0.9f, 0.35f, 0.85f),
            wall = "Environment/Structure/Wall_South",
            leaf = new[] { "Environment/Structure/SecureDoor", "Environment/Structure/DoorWindow", "Environment/Structure/PushBar" },
            gapMin = 0.63f, gapMax = 1.77f, gapTop = 2.215f, floorY = 0f, wallZ = -4.6f, hingeAtMax = true,
            floorMat = "Environment/Structure/Floor", lamp = "Environment/Structure/AccessPanelLed", lockAt = new Vector3(0.73f, 1.2f, -4.425f),
            keyAt = new Vector3(-4.73f, 1.25f, -3.82f), container = "evidence_locker",
        },
    };

    [MenuItem("Tools/Scam Sense/Escape Room/Build Exit Doors And Keys", priority = 40)]
    public static void BuildAll()
    {
        if (Application.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var before = EditorSceneManager.GetSceneManagerSetup();
        foreach (var p in Plans) Debug.Log(Build(p));
        AssetDatabase.SaveAssets();
        if (before != null && before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
    }

    static string Build(Plan p)
    {
        var scene = EditorSceneManager.OpenScene($"Assets/Scenes/{p.scene}.unity", OpenSceneMode.Single);

        // Back to the room as it was before this tool.
        foreach (var o in scene.GetRootGameObjects().Where(o => o.name == RootName).ToArray()) Object.DestroyImmediate(o);
        foreach (var path in p.trims.Append(p.wall)) Show(At(path), true);
        foreach (var path in p.leaf) At(path).gameObject.SetActive(true);

        var root = new GameObject(RootName).transform;
        Split(At(p.wall), p, root);
        foreach (var t in p.trims) Split(At(t), p, root);

        // ---------- The door ----------
        float mid = (p.gapMin + p.gapMax) / 2f, width = p.gapMax - p.gapMin;
        var door = Empty("ExitDoor", root, new Vector3(p.hingeAtMax ? p.gapMax : p.gapMin, p.floorY, p.wallZ + (p.leaf.Length == 0 ? 0.07f : 0.14f)));   // the hinge, in the plane of the door
        if (p.leaf.Length == 0) HouseDoor(p, root, door);
        foreach (var path in p.leaf)
        {
            var from = At(path);
            var copy = Object.Instantiate(from.gameObject);   // at its own world size and place
            copy.name = from.name;
            copy.transform.SetPositionAndRotation(from.position, from.rotation);
            copy.transform.localScale = from.lossyScale;
            copy.transform.SetParent(door, true);
            from.gameObject.SetActive(false);
        }
        foreach (var t in door.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        foreach (var c in door.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        var b = Bounds(door);
        var box = door.gameObject.AddComponent<BoxCollider>();
        box.center = door.InverseTransformPoint(b.center);
        box.size = new Vector3(b.size.x, b.size.y, Mathf.Max(0.12f, b.size.z));
        var swing = door.gameObject.AddComponent<Door>();
        var so = new SerializedObject(swing);
        so.FindProperty("openAngle").floatValue = 92f;
        so.FindProperty("speed").floatValue = 80f;
        so.FindProperty("invertDirection").boolValue = p.hingeAtMax;   // always out of the room, away from the player
        so.ApplyModifiedPropertiesWithoutUndo();

        Box("LockPlate", door, p.lockAt - door.position, new Vector3(0.05f, 0.1f, 0.016f), Mat("SetDressing/SD_MetalDark"));
        var keyInLock = Empty("KeyInLock", door, p.lockAt - door.position + new Vector3(0, 0, 0.035f));
        keyInLock.localRotation = Quaternion.Euler(90, 0, 0);   // the bow points into the room, the teeth into the lock
        KeyModel(keyInLock, 0.5f, out var lockTag);

        var threshold = Empty("Threshold", root, new Vector3(mid, p.floorY, p.wallZ));
        threshold.rotation = Quaternion.Euler(0, 180, 0);

        // ---------- The hallway behind it ----------
        var hall = Empty("Hallway", root, new Vector3(mid, p.floorY, p.wallZ - 0.1f));
        var wallMat = At(p.wall).GetComponent<Renderer>().sharedMaterial;
        var floorMat = At(p.floorMat).GetComponent<Renderer>().sharedMaterial;
        float w = width + 0.5f, h = p.gapTop - p.floorY + 0.15f;
        const float depth = 3.2f, k = 0.1f;
        Solid("Floor", hall, new Vector3(0, -k / 2f - 0.002f, -depth / 2f + 0.1f), new Vector3(w, k, depth + 0.2f), floorMat);
        Solid("Ceiling", hall, new Vector3(0, h + k / 2f, -depth / 2f), new Vector3(w, k, depth), wallMat);
        Solid("SideA", hall, new Vector3(-w / 2f - k / 2f, h / 2f, -depth / 2f), new Vector3(k, h + 2 * k, depth), wallMat);
        Solid("SideB", hall, new Vector3(w / 2f + k / 2f, h / 2f, -depth / 2f), new Vector3(k, h + 2 * k, depth), wallMat);
        Solid("End", hall, new Vector3(0, h / 2f, -depth - k / 2f), new Vector3(w + 2 * k, h + 2 * k, k), wallMat);
        Box("CeilingLight", hall, new Vector3(0, h - 0.015f, -1.9f), new Vector3(0.5f, 0.03f, 0.25f), Mat("R3_LightPanel"));
        var light = Empty("HallLight", hall, new Vector3(0, h - 0.35f, -1.9f)).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 3.2f;
        light.intensity = 1.1f;
        light.color = new Color(1f, 0.93f, 0.82f);
        light.enabled = false;

        // ---------- The key ----------
        var key = Empty("RoomKey", root, p.keyAt);
        var look = key.gameObject.AddComponent<BoxCollider>();
        look.size = new Vector3(0.2f, 0.24f, 0.2f);
        var model = Empty("Model", key, Vector3.zero);
        KeyModel(model, 1f, out var tag);
        var glow = Empty("Glow", key, new Vector3(0, 0.1f, 0)).gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 1.1f;
        glow.intensity = 1.6f;
        glow.color = Color.Lerp(p.keyColor, new Color(1f, 0.85f, 0.5f), 0.5f);
        var pickup = key.gameObject.AddComponent<RoomKeyPickup>();
        pickup.model = model;
        pickup.tagRenderer = tag;
        pickup.glow = glow;
        pickup.interactDistance = p.reach;
        if (p.container != null)
        {
            var node = Object.FindObjectsByType<PuzzleNode>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(n => n.nodeId == p.container);
            pickup.container = node.openable;
            pickup.containerBlocker = node.GetComponent<Collider>();
        }
        if (p.scene == "Room2_InvestigationOffice")
        {
            Box("KeyShelf", root, new Vector3(-4.38f, 0.83f, 0.3f), new Vector3(0.24f, 0.025f, 0.6f), Mat("SetDressing/SD_Frame"));
            foreach (float z in new[] { 0.1f, 0.5f })
                Box("ShelfBracket", root, new Vector3(-4.44f, 0.775f, z), new Vector3(0.12f, 0.085f, 0.02f), Mat("SetDressing/SD_MetalDark"));
        }

        // ---------- The lock ----------
        var exit = door.gameObject.AddComponent<RoomExitDoor>();
        exit.pickup = pickup;
        exit.keyInLock = keyInLock;
        exit.keyInLockTag = lockTag;
        exit.threshold = threshold;
        exit.hallLight = light;
        exit.lampLocked = Mat("SetDressing/SD_UiRed");
        exit.lampUnlocked = Mat("SetDressing/SD_LedGreen");
        if (p.lamp != null) exit.lamp = At(p.lamp).GetComponent<Renderer>();
        else
        {
            float x = p.hingeAtMax ? p.gapMin - 0.3f : p.gapMax + 0.25f;
            Box("LockPanel", root, new Vector3(x, p.floorY + 1.3f, p.wallZ + 0.115f), new Vector3(0.1f, 0.16f, 0.03f), Mat("SetDressing/SD_Plastic"));
            exit.lamp = Box("LockPanelLed", root, new Vector3(x, p.floorY + 1.34f, p.wallZ + 0.132f), new Vector3(0.03f, 0.03f, 0.006f), exit.lampLocked).GetComponent<Renderer>();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>($"Assets/Levels/{p.level}.asset");
        level.exitKeyName = p.keyName;
        level.exitKeyColor = p.keyColor;
        level.exitKeyPlace = p.keyPlace;
        level.exitDoorName = p.doorName;
        EditorUtility.SetDirty(level);
        return $"{p.scene}: {p.keyName} and the {p.doorName} are in place.";
    }

    /// <summary>Room 1 has no exit yet: a copy of the restroom door, turned so its front faces the room, in a wooden frame.</summary>
    static void HouseDoor(Plan p, Transform root, Transform door)
    {
        var from = Object.FindObjectsByType<Door>(FindObjectsSortMode.None).First(d => Vector3.Distance(d.transform.position, new Vector3(5.95f, -1.61f, 4.59f)) < 0.2f).transform;
        var copy = Object.Instantiate(from.gameObject);
        copy.name = "Leaf";
        Object.DestroyImmediate(copy.GetComponent<Door>());
        copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180, 0));
        copy.transform.localScale = from.lossyScale;
        var b = Bounds(copy.transform);
        copy.transform.position = new Vector3(p.gapMax - 0.01f - b.max.x, p.floorY + 0.01f - b.min.y, p.wallZ + 0.07f - b.center.z);
        copy.transform.SetParent(door, true);

        var wood = Mat("SetDressing/SD_Frame");
        float h = p.gapTop - p.floorY, y = p.floorY + h / 2f;
        Box("FrameA", root, new Vector3(p.gapMin - 0.04f, y, p.wallZ), new Vector3(0.09f, h, 0.26f), wood);
        Box("FrameB", root, new Vector3(p.gapMax + 0.04f, y, p.wallZ), new Vector3(0.09f, h, 0.26f), wood);
        Box("FrameTop", root, new Vector3((p.gapMin + p.gapMax) / 2f, p.gapTop + 0.045f, p.wallZ), new Vector3(p.gapMax - p.gapMin + 0.17f, 0.09f, 0.26f), wood);
    }

    /// <summary>A chunky key, readable from across a desk: upright along Y, bow on top, 16 cm tall at scale 1.</summary>
    static void KeyModel(Transform parent, float scale, out Renderer tag)
    {
        var brass = Own("IV_KeyBrass", new Color(0.93f, 0.72f, 0.28f), 0.75f, 0.72f);
        var k = Empty("Key", parent, Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var seg = Box("Bow", k, new Vector3(Mathf.Cos(a) * 0.026f, 0.05f + Mathf.Sin(a) * 0.026f, 0), new Vector3(0.011f, 0.025f, 0.009f), brass);
            seg.localRotation = Quaternion.Euler(0, 0, i * 45f);
        }
        Box("Collar", k, new Vector3(0, 0.016f, 0), new Vector3(0.018f, 0.01f, 0.012f), brass);
        var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(shaft.GetComponent<Collider>());
        shaft.name = "Shaft";
        shaft.transform.SetParent(k, false);
        shaft.transform.localPosition = new Vector3(0, -0.032f, 0);
        shaft.transform.localScale = new Vector3(0.011f, 0.048f, 0.011f);
        shaft.GetComponent<Renderer>().sharedMaterial = brass;
        Box("Tooth", k, new Vector3(0.013f, -0.07f, 0), new Vector3(0.02f, 0.009f, 0.007f), brass);
        Box("Tooth", k, new Vector3(0.011f, -0.053f, 0), new Vector3(0.015f, 0.009f, 0.007f), brass);
        var t = Box("Tag", k, new Vector3(-0.034f, 0.016f, 0), new Vector3(0.024f, 0.042f, 0.005f), Own("IV_KeyTag", new Color(0.22f, 0.74f, 0.97f), 0f, 0.35f));
        t.localRotation = Quaternion.Euler(0, 0, -18f);
        tag = t.GetComponent<Renderer>();
        k.localScale = Vector3.one * scale;
    }

    // ---------- Cutting the opening ----------

    /// <summary>Replaces an axis-aligned box that crosses the doorway with the pieces left, right and above it.</summary>
    static void Split(Transform src, Plan p, Transform root)
    {
        var b = src.GetComponent<Renderer>().bounds;
        void Piece(string side, float x0, float x1, float y0, float y1)
        {
            if (x1 - x0 < 0.01f || y1 - y0 < 0.01f) return;
            var t = Box(src.name + side, root, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, b.center.z), new Vector3(x1 - x0, y1 - y0, b.size.z), src.GetComponent<Renderer>().sharedMaterial);
            if (src.GetComponent<Collider>() != null) t.gameObject.AddComponent<BoxCollider>();
            t.gameObject.layer = src.gameObject.layer;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(src.gameObject));
        }
        Piece("_A", b.min.x, p.gapMin, b.min.y, b.max.y);
        Piece("_B", p.gapMax, b.max.x, b.min.y, b.max.y);
        Piece("_Above", p.gapMin, p.gapMax, Mathf.Max(b.min.y, p.gapTop), b.max.y);
        Show(src, false);
    }

    static void Show(Transform t, bool on)
    {
        t.GetComponent<Renderer>().enabled = on;
        var c = t.GetComponent<Collider>();
        if (c != null) c.enabled = on;
    }

    // ---------- Small helpers ----------

    /// <summary>A scene object by path, switched off or not.</summary>
    static Transform At(string path)
    {
        int slash = path.IndexOf('/');
        var top = EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o => o.name == path.Substring(0, slash));
        var t = top != null ? top.transform.Find(path.Substring(slash + 1)) : null;
        if (t == null) throw new System.InvalidOperationException($"RoomExitBuilder: '{path}' is not in {EditorSceneManager.GetActiveScene().name}.");
        return t;
    }

    static Bounds Bounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Transform Empty(string name, Transform parent, Vector3 local)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = local;
        return t;
    }

    static Transform Box(string name, Transform parent, Vector3 local, Vector3 size, Material mat)
    {
        var t = Solid(name, parent, local, size, mat);
        Object.DestroyImmediate(t.GetComponent<Collider>());
        return t;
    }

    static Transform Solid(string name, Transform parent, Vector3 local, Vector3 size, Material mat)
    {
        var t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        t.name = name;
        t.SetParent(parent, false);
        t.localPosition = local;
        t.localScale = size;
        t.GetComponent<Renderer>().sharedMaterial = mat;
        return t;
    }

    static Material Mat(string name)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{name}.mat");
        if (m == null) throw new System.InvalidOperationException($"RoomExitBuilder: material {name} is missing.");
        return m;
    }

    static Material Own(string name, Color color, float metallic, float smooth)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");
        if (m != null) return m;
        m = new Material(Shader.Find("Standard")) { color = color };
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * 0.25f);   // readable in the dark rooms
        AssetDatabase.CreateAsset(m, Mats + name + ".mat");
        return m;
    }
}
