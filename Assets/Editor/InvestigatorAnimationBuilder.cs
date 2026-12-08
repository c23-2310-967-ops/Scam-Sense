#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Scam Sense > Rebuild Investigator Animations
/// Makes the clips the animation pack doesn't have (relaxed idle, typing, phone, opening furniture), adds them to the
/// Animator Controller, and splits the jacket mesh into arms (first-person arms) and torso (seen when looking down).
/// Run it again after replacing the model. It overwrites only the files it made.
/// </summary>
public static class InvestigatorAnimationBuilder
{
    const string Root = "Assets/Characters/Investigator/";
    static readonly string[] Muscles = HumanTrait.MuscleName;
    static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

    static GameObject model;
    static Animator animator;
    static HumanPoseHandler poser;

    [MenuItem("Tools/Scam Sense/Rebuild Investigator Animations")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play Mode first."); return; }
        var importer = (ModelImporter)AssetImporter.GetAtPath(Root + "Model/Suit.fbx");
        if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Investigator.prefab");
        var pack = AssetDatabase.LoadAllAssetsAtPath(Root + "Animations/UAL1_Standard.fbx").OfType<AnimationClip>()
                                .Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            animator = model.GetComponent<Animator>();
            poser = new HumanPoseHandler(animator.avatar, model.transform);
            MakeClips(pack, out var idle, out var typing, out var phone, out var open);
            UpdateController(idle, typing, phone, open);
        }
        finally
        {
            poser?.Dispose();
            EditorSceneManager.ClosePreviewScene(scene);
        }
        SplitJacket(prefab);
        MakePrefabs();
        AssetDatabase.SaveAssets();
        Debug.Log("Investigator animations rebuilt.");
    }

    // ---------- Clips ----------

    static void MakeClips(Dictionary<string, AnimationClip> pack, out AnimationClip idle, out AnimationClip typing, out AnimationClip phone, out AnimationClip open)
    {
        var straight = Read();   // the model's own pose: straight legs, feet together
        float ground = LowestFoot();

        // Relaxed idle: the pack's breathing idle, but on straight legs and with loose hands.
        var source = pack["Idle_Loop"];
        var keys = new List<(float, HumanPose)>();
        for (int k = 0; k <= 10; k++)
        {
            float t = source.length * k / 10f;
            source.SampleAnimation(model, t);
            var p = Read();
            for (int i = 0; i < Muscles.Length; i++)
            {
                string m = Muscles[i];
                float keep = m.Contains("Leg") || m.Contains("Foot") || m.Contains("Toes") ? 0f
                           : m.StartsWith("Spine") || m.Contains("Chest") || m.StartsWith("Neck") || m.StartsWith("Head") ? 0.22f : 1f;
                if (m.Contains("Hand Down-Up") || m.Contains("Hand In-Out")) { p.muscles[i] = 0f; continue; }
                p.muscles[i] = Mathf.Lerp(straight.muscles[i], p.muscles[i], keep);
            }
            Fingers(p, -0.05f);
            p.bodyRotation = straight.bodyRotation;
            p.bodyPosition = straight.bodyPosition;
            poser.SetHumanPose(ref p);
            p.bodyPosition.y += (ground - LowestFoot()) / animator.humanScale;
            keys.Add((t, p));
        }
        idle = Write("Idle_Relaxed", keys, true, true);
        var standing = keys[0].Item2;

        // Typing: seated, both hands over a keyboard, fingers tapping in turn.
        pack["Sitting_Idle_Loop"].SampleAnimation(model, 0f);
        Vector3 chest = Shoulders();
        Hand(true, chest + new Vector3(0.13f, -0.24f, 0.26f), new Vector3(-0.15f, 0f, 1f), Vector3.up);
        Hand(false, chest + new Vector3(-0.13f, -0.24f, 0.26f), new Vector3(0.15f, 0f, 1f), Vector3.up);
        var over = Read();
        Fingers(over, 0.35f);
        keys = new List<(float, HumanPose)>();
        for (int k = 0; k <= 12; k++)
        {
            var p = Copy(over);
            for (int i = 0; i < Muscles.Length; i++)
            {
                int f = Array.FindIndex(FingerNames, x => Muscles[i].Contains(x));
                if (f < 1 || !Muscles[i].EndsWith("1 Stretched")) continue;
                if (k % 12 == (f * 5 + (Muscles[i].StartsWith("Left") ? 0 : 3)) % 12) p.muscles[i] = -0.25f;
            }
            keys.Add((k * 0.1f, p));
        }
        typing = Write("Typing", keys, false, true);

        // Phone: held up in the left hand.
        poser.SetHumanPose(ref standing);
        chest = Shoulders();
        Hand(false, chest + new Vector3(-0.06f, -0.1f, 0.26f), new Vector3(0.35f, 0.9f, 0.1f), new Vector3(0f, -0.1f, 1f));
        var held = Read();
        Fingers(held, 0f, "Left");
        phone = Write("UsePhone", new List<(float, HumanPose)> { (0f, held), (1f, held) }, false, true);

        // Open: reach out, close the hand, pull back, let go.
        Vector3 thumbUp = new Vector3(1f, 0.4f, 0f);
        poser.SetHumanPose(ref standing);
        Hand(true, chest + new Vector3(0.14f, -0.12f, 0.38f), Vector3.forward, thumbUp);
        var reach = Read();
        Fingers(reach, 0.6f, "Right");
        var grab = Copy(reach);
        Fingers(grab, -0.5f, "Right");
        poser.SetHumanPose(ref standing);
        Hand(true, chest + new Vector3(0.2f, -0.2f, 0.18f), Vector3.forward, thumbUp);
        var pull = Read();
        Fingers(pull, -0.5f, "Right");
        open = Write("Open", new List<(float, HumanPose)> { (0f, standing), (0.28f, reach), (0.38f, grab), (0.75f, pull), (1.05f, standing) }, false, false);
    }

    static HumanPose Read() { var p = new HumanPose(); poser.GetHumanPose(ref p); return Copy(p); }
    static HumanPose Copy(HumanPose p) => new HumanPose { bodyPosition = p.bodyPosition, bodyRotation = p.bodyRotation, muscles = (float[])p.muscles.Clone() };
    static Transform Bone(HumanBodyBones b) => animator.GetBoneTransform(b);
    static Vector3 Shoulders() => (Bone(HumanBodyBones.LeftUpperArm).position + Bone(HumanBodyBones.RightUpperArm).position) * 0.5f;
    static float LowestFoot() => Mathf.Min(Bone(HumanBodyBones.LeftFoot).position.y, Bone(HumanBodyBones.RightFoot).position.y);

    static void Fingers(HumanPose p, float stretch, string side = "")
    {
        for (int i = 0; i < Muscles.Length; i++)
            if (Muscles[i].StartsWith(side) && FingerNames.Any(f => Muscles[i].Contains(f)))
                p.muscles[i] = Muscles[i].EndsWith("Spread") ? 0f : stretch;
    }

    static void Hand(bool right, Vector3 wrist, Vector3 fingers, Vector3 back)
    {
        var upper = Bone(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        var lower = Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
        var hand = Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        ArmIK.Solve(upper.position, ref wrist, Vector3.Distance(upper.position, lower.position), Vector3.Distance(lower.position, hand.position),
                    new Vector3(right ? 0.5f : -0.5f, -1f, -0.3f), out Vector3 elbow);
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, elbow - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, wrist - lower.position) * lower.rotation;
        hand.rotation = Quaternion.LookRotation(back, fingers);
    }

    /// <summary>Saves the poses as a humanoid clip. Clips for the Hands layer hold the arms and fingers only.</summary>
    static AnimationClip Write(string name, List<(float time, HumanPose pose)> keys, bool wholeBody, bool loop)
    {
        string path = Root + "Animations/" + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool fresh = clip == null;
        if (fresh) clip = new AnimationClip(); else clip.ClearCurves();

        void Curve(string property, Func<HumanPose, float> value)
        {
            var c = new AnimationCurve(keys.Select(k => new Keyframe(k.time, value(k.pose))).ToArray());
            for (int i = 0; i < c.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.ClampedAuto);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property), c);
        }
        for (int i = 0; i < Muscles.Length; i++)
        {
            int k = i;
            string m = Muscles[i];
            bool finger = FingerNames.Any(m.Contains);
            if (!wholeBody && !finger && !m.Contains("Shoulder") && !m.Contains("Arm") && !m.Contains("Forearm") && !m.Contains("Hand")) continue;
            Curve(finger ? FingerProperty(m) : m, p => p.muscles[k]);
        }
        if (wholeBody)
        {
            Curve("RootT.x", p => p.bodyPosition.x); Curve("RootT.y", p => p.bodyPosition.y); Curve("RootT.z", p => p.bodyPosition.z);
            Curve("RootQ.x", p => p.bodyRotation.x); Curve("RootQ.y", p => p.bodyRotation.y); Curve("RootQ.z", p => p.bodyRotation.z); Curve("RootQ.w", p => p.bodyRotation.w);
        }
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = loop;
        s.loopBlendOrientation = s.loopBlendPositionY = s.loopBlendPositionXZ = true;
        s.keepOriginalOrientation = s.keepOriginalPositionY = s.keepOriginalPositionXZ = true;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        if (fresh) AssetDatabase.CreateAsset(clip, path); else EditorUtility.SetDirty(clip);
        return clip;
    }

    /// <summary>"Left Index 1 Stretched" is called "LeftHand.Index.1 Stretched" inside a clip.</summary>
    static string FingerProperty(string muscle)
    {
        var part = muscle.Split(new[] { ' ' }, 3);
        return part[0] + "Hand." + part[1] + "." + part[2];
    }

    // ---------- Controller and meshes ----------

    static void UpdateController(AnimationClip idle, AnimationClip typing, AnimationClip phone, AnimationClip open)
    {
        var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "Animations/Investigator.controller");
        var tree = (BlendTree)c.layers[0].stateMachine.states.First(s => s.state.name == "Locomotion").state.motion;
        var children = tree.children;
        children[0].motion = idle;
        tree.children = children;

        var hands = c.layers[1].stateMachine;
        var none = hands.states.First(s => s.state.name == "None").state;
        foreach (var (name, clip, hold) in new[] { ("Typing", typing, true), ("Phone", phone, true), ("Open", open, false) })
        {
            if (c.parameters.Any(p => p.name == name)) continue;
            c.AddParameter(name, hold ? AnimatorControllerParameterType.Bool : AnimatorControllerParameterType.Trigger);
            var state = hands.AddState(name);
            state.motion = clip;
            var start = none.AddTransition(state);
            start.hasExitTime = false;
            start.duration = 0.25f;
            start.AddCondition(AnimatorConditionMode.If, 0f, name);
            var end = state.AddTransition(none);
            end.duration = 0.25f;
            end.hasExitTime = !hold;
            if (hold) end.AddCondition(AnimatorConditionMode.IfNot, 0f, name); else end.exitTime = 0.85f;
        }
        EditorUtility.SetDirty(c);
    }

    static void SplitJacket(GameObject prefab)
    {
        var body = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suit_Body");
        string[] armBones = { "UpperArm", "LowerArm", "Hand", "Index", "Middle", "Ring", "Pinky", "Thumb" };
        var isArm = body.bones.Select(b => armBones.Any(b.name.StartsWith)).ToArray();
        var source = AssetDatabase.LoadAllAssetsAtPath(Root + "Model/Suit.fbx").OfType<Mesh>().First(m => m.name == "Suit_Body");
        var weights = source.boneWeights;
        foreach (bool arms in new[] { true, false })
        {
            string path = Root + "Model/Investigator_" + (arms ? "Arms" : "Torso") + ".asset";
            var mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = source.GetTriangles(s);
                var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                    if ((Enumerable.Range(i, 3).Count(v => isArm[weights[t[v]].boneIndex0]) >= 2) == arms)
                        keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                mesh.SetTriangles(keep, s);
            }
            if (arms) mesh.boneWeights = ArmsOnly(source, body.bones, isArm);
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.CopySerialized(mesh, old); UnityEngine.Object.DestroyImmediate(mesh); }
        }
    }

    /// <summary>Sleeve tops also follow the chest. The first-person arms have no chest, so give that share to the upper arm.</summary>
    static BoneWeight[] ArmsOnly(Mesh source, Transform[] bones, bool[] isArm)
    {
        int right = Array.FindIndex(bones, b => b.name == "UpperArm.R"), left = Array.FindIndex(bones, b => b.name == "UpperArm.L");
        var weights = source.boneWeights;
        var vertices = source.vertices;
        var bind = source.bindposes;
        for (int i = 0; i < weights.Length; i++)
        {
            int upper = bind[right].MultiplyPoint3x4(vertices[i]).sqrMagnitude < bind[left].MultiplyPoint3x4(vertices[i]).sqrMagnitude ? right : left;
            var w = weights[i];
            if (!isArm[w.boneIndex0]) w.boneIndex0 = upper;
            if (!isArm[w.boneIndex1]) w.boneIndex1 = upper;
            if (!isArm[w.boneIndex2]) w.boneIndex2 = upper;
            if (!isArm[w.boneIndex3]) w.boneIndex3 = upper;
            weights[i] = w;
        }
        return weights;
    }

    // ---------- Prefabs (made once, so values tuned in the Inspector are kept) ----------

    static void MakePrefabs()
    {
        string bodyPath = Root + "Investigator.prefab", armsPath = Root + "InvestigatorArms.prefab";
        var armsMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "Model/Investigator_Arms.asset");
        var torsoMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "Model/Investigator_Torso.asset");

        if (AssetDatabase.LoadAssetAtPath<GameObject>(armsPath) == null)
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(bodyPath));
            go.name = "InvestigatorArms";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Animator>());
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name != "Suit_Body") { UnityEngine.Object.DestroyImmediate(r.gameObject); continue; }
                r.name = "Arms";
                r.sharedMesh = armsMesh;
                r.updateWhenOffscreen = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // the body casts the shadow
            }
            var so = new SerializedObject(go.AddComponent<FirstPersonArms>());
            var bones = go.GetComponentsInChildren<Transform>(true);
            foreach (var (field, side) in new[] { ("right", ".R"), ("left", ".L") })
            {
                var arm = so.FindProperty(field);
                arm.FindPropertyRelative("upper").objectReferenceValue = bones.First(b => b.name == "UpperArm" + side);
                arm.FindPropertyRelative("lower").objectReferenceValue = bones.First(b => b.name == "LowerArm" + side);
                var hand = arm.FindPropertyRelative("hand").objectReferenceValue = bones.First(b => b.name == "Hand" + side);
                SetArray(arm.FindPropertyRelative("fingers"), new[] { "Index", "Middle", "Ring", "Pinky" }.SelectMany(f => Finger((Transform)hand, f)).ToArray());
                SetArray(arm.FindPropertyRelative("thumb"), Finger((Transform)hand, "Thumb"));
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(go, armsPath);
            UnityEngine.Object.DestroyImmediate(go);
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(bodyPath).GetComponent<PlayerAvatar>() != null) return;
        var root = PrefabUtility.LoadPrefabContents(bodyPath);
        var whole = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var jacket = whole.First(r => r.name == "Suit_Body");
        var torso = new GameObject("Suit_Torso").AddComponent<SkinnedMeshRenderer>();
        torso.transform.SetParent(jacket.transform.parent, false);
        torso.transform.SetLocalPositionAndRotation(jacket.transform.localPosition, jacket.transform.localRotation);
        torso.transform.localScale = jacket.transform.localScale;
        torso.sharedMesh = torsoMesh;
        torso.bones = jacket.bones;
        torso.rootBone = jacket.rootBone;
        torso.localBounds = jacket.localBounds;
        torso.sharedMaterials = jacket.sharedMaterials;
        torso.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var avatar = new SerializedObject(root.AddComponent<PlayerAvatar>());
        SetArray(avatar.FindProperty("fullBody"), whole);
        avatar.FindProperty("torso").objectReferenceValue = torso;
        avatar.ApplyModifiedPropertiesWithoutUndo();
        root.transform.localScale = Vector3.one * 0.97f;
        PrefabUtility.SaveAsPrefabAsset(root, bodyPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    /// <summary>The finger's three joints that bend, knuckle first.</summary>
    static Transform[] Finger(Transform hand, string name)
    {
        var all = hand.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(name) && !t.name.Contains("end")).ToArray();
        return all.Skip(Mathf.Max(0, all.Length - 3)).ToArray();
    }

    static void SetArray(SerializedProperty list, UnityEngine.Object[] values)
    {
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
#endif
