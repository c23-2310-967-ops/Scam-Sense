#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Scam Sense > Escape Room > Build Investigations In All Rooms (or one room at a time)
/// Adds the investigation layer to the EXISTING room scenes (no new scenes, nothing deleted):
///   - fills Assets/Puzzles/LevelN_PuzzleSet.asset from RoomPuzzleContent;
///   - puts a PuzzleDirector (with that set) on the level's manager object;
///   - makes existing furniture interactive WITHOUT changing it: an invisible "Investigation/Node_..." box is fitted
///     around the object (the look ray hits the box; the object itself is only moved at runtime by Openable);
///   - adds a few new low-poly pieces (chests, lockers, cabinets, notes, a laptop...) under the scene's
///     "Investigation" object, in the same flat style as the set dressing;
///   - locks an existing computer with ComputerLock where the room's story needs it.
/// Safe to run again: the "Investigation" object and any ComputerLock it added are removed first and rebuilt.
/// Every placement is checked against existing colliders and interactive objects; problems are listed in the report.
/// </summary>
public static class RoomInvestigationBuilder
{
    public const string RootName = "Investigation";
    public const string SetFolder = "Assets/Puzzles";
    const string DressingMats = "Assets/Materials/SetDressing";
    const string OwnMats = "Assets/Materials/Investigation";

    public static readonly string[] Scenes =
    {
        "Assets/Scenes/Game.unity",
        "Assets/Scenes/Room2_InvestigationOffice.unity",
        "Assets/Scenes/Room3_DigitalTrap.unity",
        "Assets/Scenes/Room4_DigitalForensicsLab.unity",
        "Assets/Scenes/Room5_MacLab.unity",
    };

    public static string SetPath(int level) => $"{SetFolder}/Level{level}_PuzzleSet.asset";

    [MenuItem("Tools/Scam Sense/Escape Room/Build Investigations In All Rooms", priority = 30)]
    public static void BuildAllMenu()
    {
        if (!Prepare()) return;
        var report = new StringBuilder();
        for (int i = 1; i <= 5; i++) report.AppendLine(BuildRoom(i));
        EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity", OpenSceneMode.Single);
        Debug.Log("Escape-room investigations built:\n" + report);
    }

    [MenuItem("Tools/Scam Sense/Escape Room/Rooms/Level 1", priority = 31)] static void B1() { if (Prepare()) Debug.Log(BuildRoom(1)); }
    [MenuItem("Tools/Scam Sense/Escape Room/Rooms/Level 2", priority = 32)] static void B2() { if (Prepare()) Debug.Log(BuildRoom(2)); }
    [MenuItem("Tools/Scam Sense/Escape Room/Rooms/Level 3", priority = 33)] static void B3() { if (Prepare()) Debug.Log(BuildRoom(3)); }
    [MenuItem("Tools/Scam Sense/Escape Room/Rooms/Level 4", priority = 34)] static void B4() { if (Prepare()) Debug.Log(BuildRoom(4)); }
    [MenuItem("Tools/Scam Sense/Escape Room/Rooms/Level 5", priority = 35)] static void B5() { if (Prepare()) Debug.Log(BuildRoom(5)); }

    /// <summary>
    /// Batch-mode entry (no editor window): rebuilds the rooms named by "-rooms 4,5" (default: all), bakes the
    /// fallback content, exports the Supabase seed and validates the puzzle sets. Exits 0 when there are no problems.
    /// Unity.exe -batchmode -quit -projectPath . -executeMethod RoomInvestigationBuilder.BatchBuild -rooms 4
    /// </summary>
    public static void BatchBuild()
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-rooms");
        var rooms = at >= 0 && at + 1 < args.Length
            ? args[at + 1].Split(',').Select(s => int.Parse(s.Trim())).ToArray()
            : new[] { 1, 2, 3, 4, 5 };
        var report = new StringBuilder();
        bool problems = false;
        foreach (int r in rooms)
        {
            string line = BuildRoom(r);
            problems |= !line.EndsWith("no problems.");
            report.AppendLine(line);
        }
        QuestionBankTools.BakeFallback();
        QuestionBankTools.ExportSeedMenu();
        PuzzleSetTools.ValidateAll();
        Debug.Log("BATCH BUILD REPORT\n" + report);
        if (Application.isBatchMode) EditorApplication.Exit(problems ? 1 : 0);
    }

    static bool Prepare()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play Mode first."); return false; }
        return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
    }

    // ------------------------------------------------------------------ one room

    /// <summary>Builds one room (opens its scene, saves it) and returns a short report.</summary>
    public static string BuildRoom(int level)
    {
        var set = EnsureSet(level);
        var scene = EditorSceneManager.OpenScene(Scenes[level - 1], OpenSceneMode.Single);
        set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(SetPath(level));   // opening a scene unloads unused assets
        var c = new Ctx { level = level };
        RemovePrevious();

        var quiz = UnityEngine.Object.FindFirstObjectByType<QuizManager>();
        if (quiz == null) return $"Level {level}: no QuizManager in {scene.path} - skipped.";
        var director = quiz.GetComponent<PuzzleDirector>();
        if (director == null) director = quiz.gameObject.AddComponent<PuzzleDirector>();
        var so = new SerializedObject(director);
        so.FindProperty("puzzleSet").objectReferenceValue = set;
        so.ApplyModifiedPropertiesWithoutUndo();

        c.root = new GameObject(RootName).transform;
        switch (level)
        {
            case 1: Room1(c); break;
            case 2: Room2(c); break;
            case 3: Room3(c); break;
            case 4: Room4(c); break;
            case 5: Room5(c); break;
        }
        int unbatched = UnbatchMovingParts(scene);
        if (unbatched > 0) Debug.Log($"Level {level}: {unbatched} moving furniture part(s) taken out of static batching.");
        Physics.SyncTransforms();
        CheckPlacements(c);

        var sceneIds = new HashSet<string>(UnityEngine.Object.FindObjectsByType<PuzzleNode>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(n => n.nodeId));
        foreach (var i in PuzzleSetValidator.Validate(set, sceneIds)) c.Problem(i.ToString());

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return $"Level {level} ({scene.name}): {c.nodes} interactive objects ({c.wrapped} existing, {c.created} new)" +
               (c.problems.Count == 0 ? ", no problems." : $", {c.problems.Count} problem(s):\n   " + string.Join("\n   ", c.problems));
    }

    /// <summary>
    /// Moving furniture must not be static-batched: Unity merges a batched mesh into one fixed mesh when the scene
    /// loads, so the part (a drawer, a lid, a locker handle) would stay where it is on screen while only its collider
    /// moves. Set-dressing passes mark whole groups static, so this clears the flag again on every Openable part, its
    /// children and its extra parts (other static flags are kept). Returns how many objects changed.
    /// </summary>
    public static int UnbatchMovingParts(UnityEngine.SceneManagement.Scene scene)
    {
        int changed = 0;
        void Clear(Transform root)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                changed++;
            }
        }
        foreach (var root in scene.GetRootGameObjects())
            foreach (var o in root.GetComponentsInChildren<Openable>(true))
            {
                Clear(o.part != null ? o.part : o.transform);
                if (o.extraParts != null) foreach (var e in o.extraParts) Clear(e);
            }
        return changed;
    }

    static RoomPuzzleSet EnsureSet(int level)
    {
        if (!AssetDatabase.IsValidFolder(SetFolder)) AssetDatabase.CreateFolder("Assets", "Puzzles");
        var set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(SetPath(level));
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<RoomPuzzleSet>();
            AssetDatabase.CreateAsset(set, SetPath(level));
        }
        RoomPuzzleContent.Fill(level, set);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        return set;
    }

    /// <summary>Removes what an earlier run added (the Investigation object, ComputerLocks and their PuzzleNodes).</summary>
    static void RemovePrevious()
    {
        foreach (var go in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => t.parent == null && t.name == RootName).Select(t => t.gameObject).ToList())
            UnityEngine.Object.DestroyImmediate(go);
        foreach (var s in UnityEngine.Object.FindObjectsByType<InvestigationStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var n = s.GetComponent<PuzzleNode>();
            var term = s.GetComponent<ComputerTerminal>();
            UnityEngine.Object.DestroyImmediate(s);
            if (n != null) UnityEngine.Object.DestroyImmediate(n);
            if (term != null) { var so = new SerializedObject(term); so.FindProperty("servesMessages").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        foreach (var l in UnityEngine.Object.FindObjectsByType<ComputerLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var n = l.GetComponent<PuzzleNode>();
            UnityEngine.Object.DestroyImmediate(l);
            if (n != null) UnityEngine.Object.DestroyImmediate(n);
        }
    }

    // ------------------------------------------------------------------ rooms

    // Room 1 - home office (downstairs bedroom). Floor y -1.64; desk on the east wall, bed on the west wall.
    static void Room1(Ctx c)
    {
        const float F = -1.64f;
        // The cabinet's own drawer mesh slides out (its front faces -X, into the bedroom).
        var drawer = c.Wrap("bedside_drawer", "Furnitures/cabinetBedDrawer");
        c.WorldMotion(drawer, "Furnitures/cabinetBedDrawer/drawer", Openable.Motion.Slide, Vector3.left, distance: 0.26f, duration: 0.55f);
        c.Wrap("bed", "Furnitures/bedSingle", reach: 3f);
        c.Wrap("coat_rack", "Furnitures/coatRack");
        // The photo tilts away from the (west) wall on its top edge, so you can see the back.
        var photo = c.Wrap("bedroom_photo", "VisualUpgrade/Decor/Art_Bedroom", reach: 3.3f);
        c.TiltOffWall(photo, Vector3.right, 16f);
        c.LockComputer("home_computer", "Furnitures/Workstation_Downstairs");
        // The upstairs computer is the investigation station: your bank app (digital evidence), and where the case report is filed.
        c.Station("study_computer", "ComputerRoom/Workstation");
        // (The keepsake chest was removed in the 2026-12-01 redesign: Room 1 has no key-and-box step.)
    }

    // Room 2 - office, floor y 0, inner walls x +-4.5, z +-3.5.
    static void Room2(Ctx c)
    {
        // Filing cabinet (faces -X): the third drawer's front slides out with a drawer tray behind it.
        var cabinet = c.Wrap("filing_cabinet", "Environment/FilingCabinet_1",
               also: new[] { "Environment/Drawer_1_0", "Environment/Drawer_1_1", "Environment/Drawer_1_2", "Environment/Drawer_1_3" });
        c.WorldMotion(cabinet, "Environment/Drawer_1_2", Openable.Motion.Slide, Vector3.left, distance: 0.32f, duration: 0.6f, tray: 0.34f);
        // Printer cabinet (faces -Z): the top drawer and its handle slide out together, with a tray.
        var printer = c.Wrap("printer_cabinet", "SetDressing/Printer_Cabinet", also: new[] { "SetDressing/Printer" });
        c.WorldMotion(printer, "SetDressing/Printer_Cabinet/Drawer", Openable.Motion.Slide, Vector3.back, distance: 0.26f, duration: 0.55f, tray: 0.3f,
                      near: new Vector3(-2.6f, 0.54f, 2.92f), extras: new[] { ("SetDressing/Printer_Cabinet/Handle", new Vector3(-2.6f, 0.56f, 2.91f)) });
        c.Wrap("waste_bin", "Environment/Bin");
        c.Wrap("comms_desk", "SetDressing/Comms_Desk", also: new[] { "SetDressing/Comms_DeskTop" });
        c.Wrap("wall_clock", "VisualUpgrade/Props/WallClock", reach: 3.2f);
        c.Wrap("bookshelf", "Environment/Shelf");
        c.LockComputer("dana_computer", "Environment/Workstation");
        // (Dana's jacket and coat stand were removed in the 2026-12-01 redesign: Room 2 has no key hunt.)
        DeskPhoto(c.New("cat_photo", new Vector3(0.85f, 1.15f, 2.38f), 0f, reach: 2.2f), c, "Photo3");   // front-right corner (monitors hide the back)
        WallPaper(c.New("wall_calendar", new Vector3(-1.7f, 1.45f, 3.493f), 0f, reach: 2.6f), c, 0.42f, 0.5f, "Paper", "FolderRed");
        // 2026-12-17: the investigation board (evidence is pinned here; the case report is filed here). West wall, clear of furniture.
        Board(OnWall(c, "case_board", new Vector3(-4.5f, 1.5f, 0.3f), Vector3.right), c);
    }

    // Room 3 - cyber-ops room, floor y 0, inner walls x +-6, z +-4.5.
    static void Room3(Ctx c)
    {
        // Archive box: its own lid swings up on the back edge (the label faces the room, +Z).
        var box = c.Wrap("archive_box", "SetDressing/Floor_Archive_2", also: new[] { "SetDressing/Floor_Archive_1", "SetDressing/Floor_Archive_3" });
        c.HingeLid(box, "SetDressing/Floor_Archive_2/Lid", Vector3.forward, 75f);
        // Poster and clock tilt away from the south wall on their top edge.
        var poster = c.Wrap("awareness_poster", "Environment/Props/AwarenessPoster", reach: 2.8f);
        c.TiltOffWall(poster, Vector3.forward, 16f);
        // Coffee cabinet is one solid block: a door in its own material swings open on the left, showing a dark inside.
        var coffee = c.Wrap("coffee_cabinet", "Environment/Furniture/CoffeeCabinet");
        c.FrontDoor(coffee, Vector3.forward, Vector3.left);
        // The box on the top shelf slides forward off the shelf.
        var shelfBox = c.Wrap("shelf_box", "Environment/Furniture/Shelving/StorageBox", reach: 2.8f);
        c.WorldMotion(shelfBox, "Environment/Furniture/Shelving/StorageBox", Openable.Motion.Slide, Vector3.forward, distance: 0.17f, duration: 0.5f);
        var clock = c.Wrap("wall_clock", "Environment/Props/WallClock", reach: 3.2f);
        c.TiltOffWall(clock, Vector3.forward, 14f);
        c.Wrap("server_rack", "Environment/Furniture/ServerRack_2");
        // The locker's keypad stays on its body; the badge reader is its own node on the wall beside it (2026-12-01 redesign:
        // scanning the badge texts you the one-time code). It sits clear of the door's swing.
        Locker(c.New("mfa_locker", new Vector3(5.72f, 0f, 3.0f), 90f), c, 0.6f, 0.5f, 1.9f, badgeReader: true);
        BadgeReader(c.New("badge_reader", new Vector3(5.94f, 1.2f, 2.58f), 90f, reach: 2.4f), c);
        Locker(c.New("network_cabinet", new Vector3(5.83f, 1.1f, -2.9f), 90f, reach: 2.6f), c, 0.7f, 0.3f, 0.7f, badgeReader: false);
        DeskPhoto(c.New("family_photo", new Vector3(0.85f, 1.15f, 3.28f), 0f, reach: 2.2f), c, "Photo2");   // front-right corner (monitors hide the back)
        Board(OnWall(c, "case_board", new Vector3(-6f, 1.5f, -1.9f), Vector3.right), c);
    }

    // Room 4 - forensics lab, floor y 0, inner walls x +-6, z +-4.5.
    static void Room4(Ctx c)
    {
        // The middle evidence locker gets a door in its own material; its existing seam, handle and label swing with it.
        var locker = c.Wrap("evidence_locker", "Environment/Furniture/EvidenceLocker", near: new Vector3(-4.73f, 1f, -4.2f));
        c.FrontDoor(locker, Vector3.forward, Vector3.left, extras: new[]
        {
            ("Environment/Furniture/LockerSeam", new Vector3(-4.73f, 0.95f, -3.9f)),
            ("Environment/Furniture/LockerHandle", new Vector3(-4.68f, 1.05f, -3.89f)),
            ("Environment/Furniture/LockerLabel", new Vector3(-4.88f, 1.6f, -3.9f)),
        });
        c.Wrap("equipment_rack", "Environment/Furniture/EquipmentRack");
        Stamp(c.New("evidence_stamp", new Vector3(3.75f, 0.93f, -3.55f), 0f, reach: 2.2f), c);
        Paper(c.New("custody_form", new Vector3(-2.85f, 0.96f, -3.0f), 180f, reach: 2.2f), c, "Paper");
        Laptop(c.New("sandbox_laptop", new Vector3(5.05f, 0.93f, -3.75f), 180f, reach: 2.2f), c);
        FilingCabinet(c.New("archive_cabinet", new Vector3(-4.2f, 0f, 4.2f), 0f), c, 0.8f, 0.5f, 0.8f);
        WallPaper(c.New("staff_directory", new Vector3(-0.2f, 1.45f, -4.455f), 180f, reach: 2.6f), c, 0.4f, 0.55f, "Paper", "HeaderBlue");
        DeskPhone(c.New("lab_phone", new Vector3(-3.9f, 0.96f, -3.0f), 180f, reach: 2.2f), c);
        Board(OnWall(c, "case_board", new Vector3(-6f, 1.5f, -2.3f), Vector3.right), c);
    }

    // Room 5 - MacLab, floor y 0, inner walls x +-10, z +-7. Entrance on the east wall.
    static void Room5(Ctx c)
    {
        // Supply cabinet (faces -X, into the lab): a door in its own material swings open, hinged at the south edge.
        var supply = c.Wrap("supply_cabinet", "Environment/MacLab_Props/Cabinet");
        c.FrontDoor(supply, Vector3.left, Vector3.back);
        c.Wrap("printer", "Environment/MacLab_Props/Printer", also: new[] { "Environment/MacLab_Props/PrinterTray" });
        CardboardBox(c.New("lost_found", new Vector3(9.5f, 0f, -2.0f), 90f), c);
        // The east wall has a feature panel 2.5 cm in front of it (face at x 9.975): mount in front of that.
        // The room sign is at z 0.75..1.25, so the notice board starts after it.
        QrPoster(c.New("qr_poster", new Vector3(9.958f, 1.5f, 3.3f), 90f, reach: 2.6f), c);
        WallPaper(c.New("notice_board", new Vector3(9.958f, 1.45f, 2.0f), 90f, reach: 2.6f), c, 0.9f, 0.6f, "Cork", "Paper");
        FilingCabinet(c.New("records_cabinet", new Vector3(-5.0f, 0f, 6.68f), 0f), c, 0.5f, 0.6f, 1.3f);
        DropBox(c.New("drop_box", new Vector3(-6.4f, 0f, 6.72f), 0f), c);
        // The finale board hangs beside the drop box: the reports are connected here before they are filed.
        Board(OnWall(c, "case_board", new Vector3(-8.2f, 1.5f, 7f), Vector3.back), c);
    }

    // ------------------------------------------------------------------ furniture (local origin = bottom centre, front = local -Z)

    static void Chest(Transform t, Ctx c)
    {
        c.Box("Body", t, new Vector3(0, 0.22f, 0), new Vector3(0.8f, 0.44f, 0.5f), "Frame");
        c.Box("Band", t, new Vector3(0, 0.22f, 0), new Vector3(0.82f, 0.05f, 0.52f), "MetalDark");
        var pivot = c.Empty("LidPivot", t, new Vector3(0, 0.44f, 0.25f));
        c.Box("Lid", pivot, new Vector3(0, 0.04f, -0.25f), new Vector3(0.82f, 0.08f, 0.52f), "DeskTop");
        c.Box("Lock", t, new Vector3(0, 0.38f, -0.26f), new Vector3(0.08f, 0.1f, 0.02f), "Metal");
        c.Motion(t, pivot, Openable.Motion.Hinge, Vector3.right, angle: 100f);
    }

    /// <summary>
    /// A steel locker (2026-12-17 redesign: it was a plain dark block). A hollow painted body with a dark inside and a
    /// shelf, a framed door with louvred vents, hinges and a chrome lift handle, a number card, and - for the
    /// two-factor locker - an electronic keypad with a status light and a STAFF ONLY sticker. Tall lockers stand on a
    /// kick plate; short ones (the wall-mounted network cabinet) don't. The door swings on its left edge.
    /// </summary>
    static void Locker(Transform t, Ctx c, float w, float d, float h, bool badgeReader)
    {
        bool tall = h > 1.2f;
        float baseH = tall ? 0.1f : 0f, top = h;
        float front = -d / 2f + 0.02f;          // the body's front plane (the door sits just in front of it)
        const float k = 0.02f;                  // panel thickness

        // Body: a hollow shell, so an open door shows an inside.
        c.Box("Back", t, new Vector3(0, (baseH + top) / 2f, d / 2f - k / 2f), new Vector3(w, top - baseH, k), "LockerPaint");
        c.Box("SideL", t, new Vector3(-w / 2f + k / 2f, (baseH + top) / 2f, (front + d / 2f) / 2f), new Vector3(k, top - baseH, d / 2f - front), "LockerPaint");
        c.Box("SideR", t, new Vector3(w / 2f - k / 2f, (baseH + top) / 2f, (front + d / 2f) / 2f), new Vector3(k, top - baseH, d / 2f - front), "LockerPaint");
        c.Box("Top", t, new Vector3(0, top - k / 2f, (front + d / 2f) / 2f), new Vector3(w, k, d / 2f - front), "LockerPaint");
        c.Box("Floor", t, new Vector3(0, baseH + k / 2f, (front + d / 2f) / 2f), new Vector3(w, k, d / 2f - front), "LockerPaint");
        c.Box("Inside", t, new Vector3(0, (baseH + top) / 2f, d / 2f - k - 0.003f), new Vector3(w - 2 * k, top - baseH - 2 * k, 0.004f), "Gap");
        c.Box("Shelf", t, new Vector3(0, baseH + (top - baseH) * 0.8f, (front + d / 2f) / 2f + 0.01f), new Vector3(w - 2 * k, 0.012f, d / 2f - front - 0.04f), "Metal");
        if (tall)
        {
            c.Box("KickPlate", t, new Vector3(0, baseH / 2f, 0.02f), new Vector3(w - 0.03f, baseH, d - 0.04f), "Gap");
            c.Box("Crown", t, new Vector3(0, top + 0.012f, 0.01f), new Vector3(w + 0.02f, 0.024f, d + 0.01f), "LockerPaint");
        }

        // Door (hinged at the left edge): framed panel, louvres, hinges, handle.
        var pivot = c.Empty("DoorPivot", t, new Vector3(-w / 2f, 0, front));
        float dBot = baseH + 0.005f, dTop = top - 0.005f, dMid = (dBot + dTop) / 2f, dH = dTop - dBot;
        c.Box("Door", pivot, new Vector3(w / 2f, dMid, -0.01f), new Vector3(w - 0.008f, dH, 0.02f), "LockerPaint");
        c.Box("DoorInset", pivot, new Vector3(w / 2f, dMid, -0.0215f), new Vector3(w - 0.09f, dH - 0.09f, 0.003f), "Metal");
        int slats = tall ? 6 : 3;
        float slatTop = dTop - (tall ? 0.16f : 0.07f);
        for (int i = 0; i < slats; i++)
            c.Box("Louvre" + i, pivot, new Vector3(w * 0.45f, slatTop - i * 0.032f, -0.026f), new Vector3(w * 0.5f, 0.01f, 0.01f), "Gap");
        if (tall)
            for (int i = 0; i < slats; i++)
                c.Box("LouvreLow" + i, pivot, new Vector3(w * 0.45f, dBot + 0.08f + i * 0.032f, -0.026f), new Vector3(w * 0.5f, 0.01f, 0.01f), "Gap");
        c.Cyl("HingeTop", pivot, new Vector3(0.004f, dTop - dH * 0.15f, -0.012f), new Vector3(0.018f, 0.03f, 0.018f), "Chrome");
        c.Cyl("HingeLow", pivot, new Vector3(0.004f, dBot + dH * 0.15f, -0.012f), new Vector3(0.018f, 0.03f, 0.018f), "Chrome");
        float hx = w - 0.065f, hy = tall ? dBot + dH * 0.5f : dMid;
        c.Box("HandlePocket", pivot, new Vector3(hx, hy, -0.0225f), new Vector3(0.05f, 0.15f, 0.004f), "Gap");
        c.Box("Handle", pivot, new Vector3(hx, hy, -0.032f), new Vector3(0.02f, 0.12f, 0.016f), "Chrome");

        // Number card under the top louvres.
        float cardY = slatTop - slats * 0.032f - 0.05f;
        c.Box("CardHolder", pivot, new Vector3(w * 0.45f, cardY, -0.0235f), new Vector3(0.13f, 0.06f, 0.004f), "Chrome");
        c.Box("Card", pivot, new Vector3(w * 0.45f, cardY, -0.026f), new Vector3(0.11f, 0.045f, 0.002f), "Paper");
        BoardText(pivot, "CardText", new Vector3(w * 0.45f, cardY, -0.0275f), new Vector2(0.1f, 0.04f), badgeReader ? "OPS  03" : "NET  01", 0.3f, true);

        if (badgeReader)
        {
            // Electronic lock on the door (the badge reader is its own node on the wall beside it, see BadgeReader).
            float ky = hy + 0.2f;
            c.Box("Keypad", pivot, new Vector3(hx, ky, -0.032f), new Vector3(0.085f, 0.13f, 0.02f), "Plastic");
            c.Box("KeypadLed", pivot, new Vector3(hx, ky + 0.048f, -0.0425f), new Vector3(0.05f, 0.012f, 0.003f), "UiRed");
            for (int r = 0; r < 3; r++)
                for (int col = 0; col < 3; col++)
                    c.Box($"Key{r}{col}", pivot, new Vector3(hx - 0.022f + col * 0.022f, ky + 0.015f - r * 0.022f, -0.0425f), new Vector3(0.016f, 0.014f, 0.003f), "PlasticLight");
            // A STAFF ONLY sticker across the door.
            float sy = hy - 0.22f;
            c.Box("Sticker", pivot, new Vector3(w * 0.45f, sy, -0.0245f), new Vector3(w * 0.62f, 0.07f, 0.002f), "WarnYellow");
            BoardText(pivot, "StickerText", new Vector3(w * 0.45f, sy, -0.026f), new Vector2(w * 0.58f, 0.06f), "2-FACTOR LOCKER\nAUTHORISED STAFF ONLY", 0.25f, true);
        }
        else c.Box("Lock", pivot, new Vector3(hx, hy + 0.11f, -0.027f), new Vector3(0.03f, 0.03f, 0.01f), "Chrome");
        c.Motion(t, pivot, Openable.Motion.Hinge, Vector3.up, angle: 100f);
    }

    static void FilingCabinet(Transform t, Ctx c, float w, float d, float h)
    {
        c.Box("Body", t, new Vector3(0, h / 2f, 0.01f), new Vector3(w, h, d - 0.02f), "MetalDark");
        int drawers = h > 1f ? 3 : 2;
        float dh = (h - 0.06f) / drawers;
        Transform top = null;
        for (int i = 0; i < drawers; i++)
        {
            var dr = c.Empty("Drawer" + i, t, new Vector3(0, 0.03f + dh * i + dh / 2f, -d / 2f));
            c.Box("Front", dr, Vector3.zero, new Vector3(w - 0.04f, dh - 0.03f, 0.02f), "Metal");
            c.Box("Handle", dr, new Vector3(0, dh * 0.2f, -0.02f), new Vector3(w * 0.3f, 0.025f, 0.025f), "Plastic");
            c.Box("Label", dr, new Vector3(0, -dh * 0.15f, -0.011f), new Vector3(w * 0.25f, 0.05f, 0.002f), "Paper");
            top = dr;
        }
        // The top drawer has a real box behind its front (inside the cabinet until it slides out).
        float depth = d * 0.7f;
        c.Box("TrayBottom", top, new Vector3(0, -dh * 0.35f, depth / 2f + 0.012f), new Vector3(w - 0.08f, 0.015f, depth), "MetalDark");
        foreach (float s in new[] { -1f, 1f })
            c.Box("TraySide", top, new Vector3(s * (w / 2f - 0.05f), -dh * 0.1f, depth / 2f + 0.012f), new Vector3(0.015f, dh * 0.5f, depth), "MetalDark");
        c.Box("TrayFolders", top, new Vector3(0, -dh * 0.12f, depth / 2f + 0.03f), new Vector3(w - 0.16f, dh * 0.4f, depth * 0.8f), "Manila");
        c.Motion(t, top, Openable.Motion.Slide, Vector3.back, distance: 0.3f);
    }

    /// <summary>Wall-mounted badge reader (faces the node's -Z): body, red status light and a card slot.</summary>
    static void BadgeReader(Transform t, Ctx c)
    {
        c.Box("Body", t, Vector3.zero, new Vector3(0.13f, 0.2f, 0.035f), "Plastic");
        c.Box("Led", t, new Vector3(0, 0.07f, -0.019f), new Vector3(0.07f, 0.016f, 0.004f), "UiRed");
        c.Box("CardSlot", t, new Vector3(0, -0.03f, -0.019f), new Vector3(0.09f, 0.06f, 0.004f), "PlasticLight");
    }

    static void CoatStand(Transform t, Ctx c)
    {
        c.Cyl("Base", t, new Vector3(0, 0.02f, 0), new Vector3(0.4f, 0.02f, 0.4f), "MetalDark");
        c.Cyl("Pole", t, new Vector3(0, 0.88f, 0), new Vector3(0.045f, 0.86f, 0.045f), "Frame");
        c.Box("Hooks", t, new Vector3(0, 1.66f, 0), new Vector3(0.36f, 0.03f, 0.03f), "MetalDark");
        c.Box("Jacket", t, new Vector3(0, 1.25f, -0.05f), new Vector3(0.46f, 0.72f, 0.16f), "Fabric");
        c.Box("Pocket", t, new Vector3(0.12f, 1.05f, -0.135f), new Vector3(0.14f, 0.1f, 0.01f), "InkDark");
    }

    static void DeskPhoto(Transform t, Ctx c, string photo)
    {
        var f = c.Box("Frame", t, new Vector3(0, 0.08f, 0), new Vector3(0.17f, 0.14f, 0.02f), "Frame");
        f.localRotation = Quaternion.Euler(-12f, 0, 0);
        c.Box("Photo", f, new Vector3(0, 0, -0.6f), new Vector3(0.82f, 0.78f, 0.2f), photo);
        c.Box("Stand", t, new Vector3(0, 0.05f, 0.04f), new Vector3(0.03f, 0.1f, 0.06f), "Frame");
    }

    /// <summary>
    /// A new node flush on a wall (2026-12-17): casts from inside the room toward <paramref name="approx"/> and sits
    /// 2 cm in front of the surface it hits, facing <paramref name="intoRoom"/> (local -Z = front).
    /// </summary>
    static Transform OnWall(Ctx c, string id, Vector3 approx, Vector3 intoRoom, float reach = 2.8f)
    {
        Physics.SyncTransforms();
        var from = approx + intoRoom * 2f;
        var pos = approx + intoRoom * 0.02f;
        foreach (var h in Physics.RaycastAll(from, -intoRoom, 3f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
        {
            if (h.transform.IsChildOf(c.root)) continue;
            pos = h.point + intoRoom * 0.02f;
            break;
        }
        float rotY = Quaternion.LookRotation(-intoRoom).eulerAngles.y;
        return c.New(id, pos, rotY, reach);
    }

    /// <summary>The investigation board: a framed corkboard and a hidden card template that EvidenceBoard clones.</summary>
    static void Board(Transform t, Ctx c)
    {
        c.Box("Frame", t, new Vector3(0, 0, 0.0f), new Vector3(1.24f, 0.86f, 0.03f), "Frame");
        c.Box("Cork", t, new Vector3(0, 0, -0.017f), new Vector3(1.18f, 0.8f, 0.006f), "Cork");
        c.Box("HeaderStrip", t, new Vector3(0, 0.34f, -0.021f), new Vector3(0.62f, 0.07f, 0.002f), "Paper");
        BoardText(t, "Header", new Vector3(0, 0.34f, -0.0235f), new Vector2(0.6f, 0.065f), "INVESTIGATION BOARD", 0.45f, true);
        var tpl = c.Empty("CardTemplate", t, Vector3.zero);
        c.Box("Sheet", tpl, Vector3.zero, new Vector3(0.23f, 0.15f, 0.003f), "Paper");
        c.Box("Pin", tpl, new Vector3(0, 0.058f, -0.006f), new Vector3(0.018f, 0.018f, 0.01f), "FolderRed");
        BoardText(tpl, "Label", new Vector3(0, -0.006f, -0.0022f), new Vector2(0.2f, 0.11f), "Evidence", 0.22f, false);
        tpl.gameObject.SetActive(false);
        t.gameObject.AddComponent<EvidenceBoard>();
    }

    static void BoardText(Transform parent, string name, Vector3 local, Vector2 size, string text, float maxSize, bool bold)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        var tmp = go.AddComponent<TMPro.TextMeshPro>();
        tmp.text = text;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;   // TextMeshPro world units: 0.1 is about 1 cm
        tmp.fontSizeMax = maxSize;
        tmp.fontStyle = bold ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
        tmp.color = new Color(0.12f, 0.12f, 0.14f);
        tmp.alignment = TMPro.TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = size;
    }

    static void WallPaper(Transform t, Ctx c, float w, float h, string mat, string accent)
    {
        c.Box("Sheet", t, Vector3.zero, new Vector3(w, h, 0.012f), mat);
        c.Box("Header", t, new Vector3(0, h * 0.38f, -0.007f), new Vector3(w * 0.9f, h * 0.12f, 0.002f), accent);
        for (int i = 0; i < 4; i++)
            c.Box("Line" + i, t, new Vector3(0, h * (0.18f - i * 0.14f), -0.007f), new Vector3(w * 0.75f, 0.012f, 0.002f), "Ink");
        if (mat == "Cork")
        {
            c.Box("Note1", t, new Vector3(-w * 0.22f, 0, -0.009f), new Vector3(w * 0.3f, h * 0.45f, 0.003f), "Paper");
            c.Box("Note2", t, new Vector3(w * 0.22f, -h * 0.05f, -0.009f), new Vector3(w * 0.28f, h * 0.38f, 0.003f), "StickyYellow");
        }
    }

    static void QrPoster(Transform t, Ctx c)
    {
        c.Box("Sheet", t, Vector3.zero, new Vector3(0.5f, 0.7f, 0.012f), "PaperBlue");
        c.Box("Header", t, new Vector3(0, 0.26f, -0.007f), new Vector3(0.44f, 0.1f, 0.002f), "HeaderBlue");
        c.Box("QrPrinted", t, new Vector3(0, -0.02f, -0.007f), new Vector3(0.26f, 0.26f, 0.002f), "InkDark");
        var sticker = c.Box("QrSticker", t, new Vector3(0.008f, -0.015f, -0.01f), new Vector3(0.25f, 0.25f, 0.002f), "Plastic");
        c.Box("Caption", t, new Vector3(0, -0.25f, -0.007f), new Vector3(0.36f, 0.04f, 0.002f), "Ink");
        // Lifting the sticker: it peels back from its left edge, showing the printed code under it.
        c.Motion(t, sticker, Openable.Motion.Hinge, Vector3.up, angle: 65f);
        var o = t.GetComponent<Openable>();
        o.pivot = new Vector3(-0.5f, 0f, 0f);
        o.duration = 0.7f;
    }

    static void Paper(Transform t, Ctx c, string mat)
    {
        c.Box("Sheet", t, new Vector3(0, 0.003f, 0), new Vector3(0.21f, 0.004f, 0.29f), mat);
        c.Box("Header", t, new Vector3(0, 0.006f, 0.1f), new Vector3(0.17f, 0.002f, 0.03f), "HeaderBlue");
    }

    static void Stamp(Transform t, Ctx c)
    {
        c.Box("Base", t, new Vector3(0, 0.02f, 0), new Vector3(0.09f, 0.04f, 0.06f), "InkDark");
        c.Cyl("Handle", t, new Vector3(0, 0.08f, 0), new Vector3(0.04f, 0.04f, 0.04f), "FolderRed");
    }

    static void Laptop(Transform t, Ctx c)
    {
        c.Box("Base", t, new Vector3(0, 0.01f, 0), new Vector3(0.34f, 0.02f, 0.24f), "Plastic");
        var lid = c.Box("Screen", t, new Vector3(0, 0.12f, 0.12f), new Vector3(0.34f, 0.22f, 0.012f), "Plastic");
        lid.localRotation = Quaternion.Euler(-15f, 0, 0);
        var display = c.Box("Display", lid, new Vector3(0, 0, -0.6f), new Vector3(0.92f, 0.88f, 0.2f), "ScreenDark");
        t.GetComponent<PuzzleNode>().screen = display.GetComponent<Renderer>();   // wakes up when the USB goes in
        c.Box("UsbPort", t, new Vector3(0.17f, 0.01f, 0), new Vector3(0.005f, 0.008f, 0.02f), "MetalDark");
    }

    static void DeskPhone(Transform t, Ctx c)
    {
        c.Box("Base", t, new Vector3(0, 0.03f, 0), new Vector3(0.2f, 0.06f, 0.18f), "Plastic");
        c.Box("Handset", t, new Vector3(-0.05f, 0.075f, 0), new Vector3(0.06f, 0.03f, 0.18f), "PlasticLight");
        c.Box("Keys", t, new Vector3(0.05f, 0.062f, 0), new Vector3(0.08f, 0.004f, 0.1f), "InkDark");
        c.Box("Led", t, new Vector3(0.05f, 0.062f, 0.07f), new Vector3(0.02f, 0.005f, 0.01f), "UiAmber");
    }

    static void CardboardBox(Transform t, Ctx c)
    {
        c.Box("Box", t, new Vector3(0, 0.2f, 0), new Vector3(0.6f, 0.4f, 0.45f), "Cardboard");
        var lid = c.Box("Lid", t, new Vector3(0, 0.42f, 0), new Vector3(0.62f, 0.04f, 0.47f), "Cardboard");
        c.Box("Label", t, new Vector3(0, 0.25f, -0.226f), new Vector3(0.3f, 0.1f, 0.002f), "Paper");
        // The lid tips up on its back edge (the label side is the front) and lifts a little, like a lid being taken off.
        c.Motion(t, lid, Openable.Motion.Lift, Vector3.right, distance: 0.04f, angle: 28f);
        t.GetComponent<Openable>().pivot = new Vector3(0f, -0.5f, 0.5f);
    }

    static void DropBox(Transform t, Ctx c)
    {
        c.Box("Stand", t, new Vector3(0, 0.35f, 0), new Vector3(0.12f, 0.7f, 0.12f), "MetalDark");
        c.Box("Box", t, new Vector3(0, 0.95f, 0), new Vector3(0.45f, 0.5f, 0.35f), "Metal");
        var pivot = c.Empty("DoorPivot", t, new Vector3(-0.225f, 0.7f, -0.175f));
        c.Box("Door", pivot, new Vector3(0.225f, 0.25f, -0.01f), new Vector3(0.44f, 0.48f, 0.02f), "MetalDark");
        c.Box("Slot", t, new Vector3(0, 1.15f, -0.19f), new Vector3(0.25f, 0.02f, 0.01f), "InkDark");
        c.Box("Keypad", pivot, new Vector3(0.34f, 0.25f, -0.025f), new Vector3(0.08f, 0.1f, 0.01f), "PlasticLight");
        c.Box("Label", pivot, new Vector3(0.15f, 0.36f, -0.022f), new Vector3(0.18f, 0.05f, 0.002f), "UiAmber");
        c.Motion(t, pivot, Openable.Motion.Hinge, Vector3.up, angle: 100f);
    }

    // ------------------------------------------------------------------ placement checks

    static void CheckPlacements(Ctx c)
    {
        var interactive = new List<(string what, Bounds b)>();
        void AddAll<T>(string label) where T : Component
        {
            foreach (var x in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (x.transform.IsChildOf(c.root)) continue;
                foreach (var col in x.GetComponentsInChildren<Collider>()) interactive.Add(($"{label} {x.name}", col.bounds));
            }
        }
        AddAll<InspectableObject>("readable");
        AddAll<ComputerTerminal>("computer");
        AddAll<MessageDevice>("device");
        AddAll<Door>("door");
        AddAll<SittableChair>("chair");
        AddAll<CaseFilesTerminal>("case files");
        AddAll<FinalCaseTerminal>("final case");

        foreach (var node in c.root.GetComponentsInChildren<PuzzleNode>())
        {
            var box = node.GetComponent<BoxCollider>();
            if (box == null) { c.Problem($"{node.nodeId}: no collider"); continue; }
            var b = box.bounds;
            foreach (var (what, ib) in interactive)
                if (b.Intersects(ib) && Overlap(b, ib) > 0.0005f)
                    c.Problem($"{node.nodeId}: its look box overlaps the {what} (it could steal that object's E press)");
            if (!c.newNodes.Contains(node)) continue;
            // New furniture must not sit inside existing furniture (resting on a surface is fine).
            var shrunk = new Bounds(b.center, b.size - Vector3.one * 0.04f);
            foreach (var col in Physics.OverlapBox(shrunk.center, shrunk.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (col.transform.IsChildOf(c.root) || col.transform.root.CompareTag("Player")) continue;
                var cb = col.bounds;
                if (cb.size.x > 3f && cb.size.z > 3f) continue;               // floors / ceilings
                if ((cb.size.x > 3f || cb.size.z > 3f) && cb.size.y > 2f) continue;   // walls
                c.Problem($"{node.nodeId}: overlaps existing '{Path(col.transform)}'");
            }
        }
    }

    static float Overlap(Bounds a, Bounds b)
    {
        float x = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
        float y = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
        float z = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
        return Mathf.Max(0, x) * Mathf.Max(0, y) * Mathf.Max(0, z);
    }

    static string Path(Transform t)
    {
        string p = t.name;
        for (var x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }

    // ------------------------------------------------------------------ build context

    class Ctx
    {
        public int level;
        public Transform root;
        public int nodes, wrapped, created;
        public readonly List<string> problems = new List<string>();
        public readonly HashSet<PuzzleNode> newNodes = new HashSet<PuzzleNode>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public void Problem(string p) => problems.Add(p);

        /// <summary>Makes an existing object interactive: an invisible look box around it, under Investigation.</summary>
        public PuzzleNode Wrap(string id, string path, Vector3? near = null, float reach = 2.5f, Openable.Motion motion = Openable.Motion.None,
                               Vector3 axis = default, float distance = 0f, float angle = 0f, string part = null, string[] also = null)
        {
            var target = Find(path, near);
            if (target == null) { Problem($"{id}: existing object '{path}' not found"); return null; }
            var targets = new List<Transform> { target };
            if (also != null) foreach (var a in also) { var t = Find(a, null); if (t != null) targets.Add(t); else Problem($"{id}: '{a}' not found"); }

            bool any = false;
            var b = new Bounds(target.position, Vector3.zero);
            foreach (var t in targets)
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    if (r.GetComponentInParent<Canvas>() != null || r is ParticleSystemRenderer) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
            if (!any) { Problem($"{id}: '{path}' has nothing visible to fit around"); return null; }

            var go = new GameObject("Node_" + id);
            go.transform.SetParent(root, false);
            go.transform.position = b.center;
            var box = go.AddComponent<BoxCollider>();
            box.size = b.size + Vector3.one * 0.03f;
            var node = go.AddComponent<PuzzleNode>();
            node.nodeId = id;
            node.interactDistance = reach;
            node.highlightRoot = target;
            if (motion != Openable.Motion.None)
            {
                var p = part != null ? Find(part, null) : target;
                if (p == null) Problem($"{id}: moving part '{part}' not found");
                else
                {
                    var o = go.AddComponent<Openable>();
                    o.part = p;
                    o.motion = motion;
                    o.axis = axis == default ? Vector3.forward : axis;
                    o.distance = distance;
                    o.angle = angle;
                    node.openable = o;
                }
            }
            nodes++; wrapped++;
            return node;
        }

        // ---------- motion for existing furniture (only transforms move; nothing is replaced) ----------

        static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.GetComponentInParent<Canvas>() == null && !(r is ParticleSystemRenderer)).ToArray();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static float Extent(Bounds b, Vector3 dir) => Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z))));

        Openable AddOpenable(PuzzleNode node, Transform part, Openable.Motion motion, Vector3 axisWorld, float distance, float angle, float duration)
        {
            foreach (var old in node.GetComponents<Openable>()) UnityEngine.Object.DestroyImmediate(old);
            var o = node.gameObject.AddComponent<Openable>();
            o.part = part;
            o.motion = motion;
            o.axisInWorld = true;
            o.axis = axisWorld;
            o.distance = distance;
            o.angle = angle;
            o.duration = duration;
            node.openable = o;
            return o;
        }

        static void SetPivot(Openable o, Vector3 pivotWorld) => o.pivot = o.part.InverseTransformPoint(pivotWorld);

        /// <summary>
        /// Slides a real part of an existing model (a drawer or drawer front) along a world direction. With a tray depth,
        /// a drawer box is added behind the front, hidden inside the cabinet until the drawer comes out.
        /// </summary>
        public void WorldMotion(PuzzleNode node, string partPath, Openable.Motion motion, Vector3 dirWorld, float distance = 0.3f,
                                float angle = 0f, float duration = 0.55f, float tray = 0f, Vector3? near = null, (string path, Vector3 near)[] extras = null)
        {
            if (node == null) return;
            var part = Find(partPath, near);
            if (part == null) { Problem($"{node.nodeId}: moving part '{partPath}' not found"); return; }
            var o = AddOpenable(node, part, motion, dirWorld.normalized, distance, angle, duration);
            var moving = new List<Transform>();
            if (extras != null)
                foreach (var (p, n) in extras) { var e = Find(p, n); if (e != null) moving.Add(e); else Problem($"{node.nodeId}: '{p}' not found"); }
            if (tray > 0f) moving.Add(Tray(node, part, dirWorld.normalized, tray));
            o.extraParts = moving.ToArray();
        }

        /// <summary>A drawer box behind a drawer front (inside the cabinet while closed), so an opened drawer looks real.</summary>
        Transform Tray(PuzzleNode node, Transform front, Vector3 outward, float depth)
        {
            var b = BoundsOf(front);
            float thick = Extent(b, outward);
            Vector3 size = new Vector3(Mathf.Abs(outward.x) > 0.5f ? depth : b.size.x * 0.9f, b.size.y * 0.8f, Mathf.Abs(outward.z) > 0.5f ? depth : b.size.z * 0.9f);
            Vector3 centre = b.center - outward * (thick + depth / 2f + 0.005f) - Vector3.up * b.size.y * 0.08f;
            var tray = Empty("DrawerTray", node.transform, node.transform.InverseTransformPoint(centre));
            Box("Bottom", tray, new Vector3(0, -size.y / 2f + 0.01f, 0), new Vector3(size.x, 0.02f, size.z), "MetalDark");
            Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
            float width = Mathf.Abs(Vector3.Dot(size, new Vector3(Mathf.Abs(side.x), 0, Mathf.Abs(side.z))));
            foreach (float s in new[] { -1f, 1f })
                Box("Side", tray, side * (s * (width / 2f - 0.01f)), new Vector3(Mathf.Abs(side.x) > 0.5f ? 0.02f : size.x, size.y, Mathf.Abs(side.z) > 0.5f ? 0.02f : size.z), "MetalDark");
            Box("Back", tray, -outward * (depth / 2f - 0.01f), new Vector3(Mathf.Abs(outward.x) > 0.5f ? 0.02f : size.x, size.y, Mathf.Abs(outward.z) > 0.5f ? 0.02f : size.z), "MetalDark");
            Box("Folders", tray, new Vector3(0, -size.y * 0.15f, 0), new Vector3(size.x * 0.8f, size.y * 0.55f, size.z * 0.8f), "Manila");
            return tray;
        }

        /// <summary>Wall art / posters / clocks: tilt away from the wall on the top edge (outward = away from the wall).</summary>
        public void TiltOffWall(PuzzleNode node, Vector3 outward, float angle)
        {
            if (node == null || node.highlightRoot == null) return;
            var part = node.highlightRoot;
            var b = BoundsOf(part);
            var o = AddOpenable(node, part, Openable.Motion.Hinge, Vector3.Cross(outward, Vector3.up), 0f, angle, 0.6f);
            SetPivot(o, new Vector3(b.center.x, b.max.y, b.center.z) - outward * Extent(b, outward));
        }

        /// <summary>A box's own lid swings up on its back edge (front = the side facing the room).</summary>
        public void HingeLid(PuzzleNode node, string lidPath, Vector3 front, float angle)
        {
            if (node == null) return;
            var lid = Find(lidPath, null);
            if (lid == null) { Problem($"{node.nodeId}: lid '{lidPath}' not found"); return; }
            var b = BoundsOf(lid);
            var o = AddOpenable(node, lid, Openable.Motion.Hinge, Vector3.Cross(front, Vector3.up), 0f, angle, 0.65f);
            SetPivot(o, b.center - front * Extent(b, front) + Vector3.up * b.extents.y);
        }

        /// <summary>
        /// A solid-block cabinet or locker gets a hinged door in the block's own material, just in front of its face, with
        /// a dark "inside" behind it that only shows when the door swings open. Existing details on the face (handle, seam,
        /// label) can swing with the door. outward = the side the cabinet faces; hingeSide = direction of the hinge edge.
        /// </summary>
        public void FrontDoor(PuzzleNode node, Vector3 outward, Vector3 hingeSide, (string path, Vector3 near)[] extras = null)
        {
            if (node == null || node.highlightRoot == null) return;
            var body = node.highlightRoot;
            var b = BoundsOf(body);
            var mat = body.GetComponentInChildren<Renderer>()?.sharedMaterial;
            Vector3 face = b.center + outward * Extent(b, outward);
            float width = Extent(b, hingeSide) * 2f - 0.03f, height = b.size.y - 0.04f;
            Vector3 Size(float along) => new Vector3(Mathf.Abs(outward.x) > 0.5f ? along : width, height, Mathf.Abs(outward.z) > 0.5f ? along : width);

            var recess = Box("Inside", node.transform, node.transform.InverseTransformPoint(face + outward * 0.0015f), Size(0.001f), "Plastic");
            recess.localScale = Size(0.001f) - new Vector3(Mathf.Abs(outward.x) > 0.5f ? 0 : 0.02f, 0.02f, Mathf.Abs(outward.z) > 0.5f ? 0 : 0.02f);
            var door = Box("Door", node.transform, node.transform.InverseTransformPoint(face + outward * 0.005f), Size(0.006f), "MetalDark");
            if (mat != null) door.GetComponent<Renderer>().sharedMaterial = mat;
            Vector3 freeEdge = -hingeSide;
            var handle = Box("DoorHandle", door, Vector3.zero, Vector3.one, "Plastic");
            handle.SetParent(node.transform, true);
            handle.position = face + outward * 0.02f + freeEdge * (width / 2f - 0.07f) + Vector3.up * 0.05f;
            handle.localScale = new Vector3(Mathf.Abs(outward.x) > 0.5f ? 0.025f : 0.02f, 0.14f, Mathf.Abs(outward.z) > 0.5f ? 0.025f : 0.02f);

            float sign = Mathf.Sign(Vector3.Dot(outward, Vector3.Cross(Vector3.up, freeEdge)));
            var o = AddOpenable(node, door, Openable.Motion.Hinge, Vector3.up, 0f, 100f * sign, 0.75f);
            SetPivot(o, face + outward * 0.005f + hingeSide * (width / 2f));
            var moving = new List<Transform> { handle };
            if (extras != null)
                foreach (var (p, n) in extras) { var e = Find(p, n); if (e != null) moving.Add(e); else Problem($"{node.nodeId}: '{p}' not found"); }
            o.extraParts = moving.ToArray();
        }

        /// <summary>Locks an existing computer behind the room's puzzle (PuzzleNode + ComputerLock on the terminal).</summary>
        public void LockComputer(string id, string path)
        {
            var t = Find(path, null);
            var term = t != null ? t.GetComponent<ComputerTerminal>() : null;
            if (term == null) { Problem($"{id}: no ComputerTerminal at '{path}'"); return; }
            var node = term.gameObject.AddComponent<PuzzleNode>();
            node.nodeId = id;
            term.gameObject.AddComponent<ComputerLock>();
            nodes++; wrapped++;
        }

        /// <summary>Makes an existing computer the room's investigation station: evidence and the case report on top of its
        /// usual emails and web pages (2026-12-17: the computer keeps its messages; see InvestigationStation.StationHandlesUse).</summary>
        public void Station(string id, string path)
        {
            var t = Find(path, null);
            var term = t != null ? t.GetComponent<ComputerTerminal>() : null;
            if (term == null) { Problem($"{id}: no ComputerTerminal at '{path}'"); return; }
            var node = term.gameObject.AddComponent<PuzzleNode>();
            node.nodeId = id;
            term.gameObject.AddComponent<InvestigationStation>();
            var so = new SerializedObject(term);
            so.FindProperty("servesMessages").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            nodes++; wrapped++;
        }

        /// <summary>A new piece of furniture under Investigation (front = local -Z, rotated by rotY).</summary>
        public Transform New(string id, Vector3 pos, float rotY, float reach = 2.5f)
        {
            var go = new GameObject("Node_" + id);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var node = go.AddComponent<PuzzleNode>();
            node.nodeId = id;
            node.interactDistance = reach;
            newNodes.Add(node);
            nodes++; created++;
            return go.transform;   // its look box grows to fit each part added (FitNodeBox)
        }

        public Transform Empty(string name, Transform parent, Vector3 local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            return go.transform;
        }

        public void Motion(Transform node, Transform part, Openable.Motion motion, Vector3 axis, float distance = 0f, float angle = 0f)
        {
            var o = node.gameObject.AddComponent<Openable>();
            o.part = part;
            o.motion = motion;
            o.axis = axis;
            o.distance = distance;
            o.angle = angle;
            node.GetComponent<PuzzleNode>().openable = o;
        }

        public Transform Box(string name, Transform parent, Vector3 pos, Vector3 size, string mat) => Prim(PrimitiveType.Cube, name, parent, pos, size, mat);
        public Transform Cyl(string name, Transform parent, Vector3 pos, Vector3 size, string mat) => Prim(PrimitiveType.Cylinder, name, parent, pos, size, mat);

        Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 size, string mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());   // one look box per node instead
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Mat(mat);
            r.shadowCastingMode = size.magnitude < 0.25f ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            FitNodeBox(go.transform);
            return go.transform;
        }

        /// <summary>Grows the owning new node's look box to cover this part (in the node's local space).</summary>
        void FitNodeBox(Transform part)
        {
            var node = part.GetComponentInParent<PuzzleNode>();
            if (node == null || !newNodes.Contains(node)) return;
            var box = node.GetComponent<BoxCollider>();
            var r = part.GetComponent<Renderer>();
            var b = r.bounds;   // world AABB; convert its corners into the node's local space
            var nb = new Bounds(node.transform.InverseTransformPoint(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                nb.Encapsulate(node.transform.InverseTransformPoint(corner));
            }
            if (box == null)
            {
                box = node.gameObject.AddComponent<BoxCollider>();
                box.center = nb.center;
                box.size = nb.size;
                return;
            }
            var cur = new Bounds(box.center, box.size);
            cur.Encapsulate(nb);
            box.center = cur.center;
            box.size = cur.size;
        }

        Material Mat(string key)
        {
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            m = AssetDatabase.LoadAssetAtPath<Material>($"{DressingMats}/SD_{key}.mat");
            if (m == null)
            {
                string path = $"{OwnMats}/IV_{key}.mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
                    if (!AssetDatabase.IsValidFolder(OwnMats)) AssetDatabase.CreateFolder("Assets/Materials", "Investigation");
                    m = new Material(Shader.Find("Standard")) { color = Colour(key) };
                    m.SetFloat("_Glossiness", 0.2f);
                    if (key.StartsWith("Ui") || key == "ScreenDark")
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", Colour(key) * 0.8f);
                    }
                    AssetDatabase.CreateAsset(m, path);
                }
            }
            mats[key] = m;
            return m;
        }

        static Color Colour(string key)
        {
            switch (key)
            {
                case "Frame": return Hex("#5A3E2B");
                case "DeskTop": return Hex("#C7B08A");
                case "Cardboard": return Hex("#B88D5A");
                case "Metal": return Hex("#8E949C");
                case "MetalDark": return Hex("#4A4F57");
                case "Plastic": return Hex("#2A2F38");
                case "PlasticLight": return Hex("#C9CED6");
                case "Paper": return Hex("#F1F0EA");
                case "PaperBlue": return Hex("#E4ECF5");
                case "Ink": return Hex("#8C939E");
                case "InkDark": return Hex("#3B4250");
                case "HeaderBlue": return Hex("#2F6FB3");
                case "FolderRed": return Hex("#B5483F");
                case "Fabric": return Hex("#3C4A5C");
                case "Cork": return Hex("#B98A57");
                case "StickyYellow": return Hex("#F6E27A");
                case "Photo2": return Hex("#7FA36B");
                case "Photo3": return Hex("#9C8A7A");
                case "ScreenDark": return Hex("#0E1726");
                case "UiRed": return Hex("#EF4444");
                case "UiAmber": return Hex("#F59E0B");
                // 2026-12-17: steel lockers
                case "LockerPaint": return Hex("#A7B1BA");
                case "Chrome": return Hex("#DCE1E7");
                case "Gap": return Hex("#15181D");
                case "WarnYellow": return Hex("#F2C230");
                default: return Color.gray;
            }
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        /// <summary>Finds a scene object by path ("Root/Child/..."); with <paramref name="near"/>, the closest of same-named siblings.</summary>
        public static Transform Find(string path, Vector3? near)
        {
            string[] parts = path.Split('/');
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name == parts[0]).Select(g => g.transform).ToList();
            var level = roots;
            for (int i = 1; i < parts.Length; i++)
            {
                var next = new List<Transform>();
                foreach (var t in level) foreach (Transform ch in t) if (ch.name == parts[i]) next.Add(ch);
                level = next;
            }
            if (level.Count == 0) return null;
            if (near == null || level.Count == 1) return level[0];
            return level.OrderBy(t => (Centre(t) - near.Value).sqrMagnitude).First();
        }

        static Vector3 Centre(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return t.position;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }
    }
}
#endif
