#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector for a cutscene asset: drag the slider to look through its camera in the Scene view (open the level's
/// scene first), copy the Scene view into a shot, or play the whole film in Play Mode.
/// </summary>
[CustomEditor(typeof(CutsceneDefinition))]
public class CutsceneDefinitionEditor : Editor
{
    float time;

    public override void OnInspectorGUI()
    {
        var film = (CutsceneDefinition)target;
        EditorGUILayout.HelpBox($"{film.shots.Count} shots, {film.Duration:0.#} seconds", MessageType.None);

        if (Application.isPlaying)
        {
            using (new EditorGUI.DisabledScope(CutsceneDirector.IsPlaying))
                if (GUILayout.Button("Play now")) CutsceneDirector.Play(film, null, null);
        }
        else if (film.shots.Count > 0)
        {
            EditorGUI.BeginChangeCheck();
            time = EditorGUILayout.Slider("Preview (Scene view)", time, 0f, film.Duration);
            if (EditorGUI.EndChangeCheck()) Preview(film);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scene view -> shot start")) CopyView(film, true);
                if (GUILayout.Button("Scene view -> shot end")) CopyView(film, false);
            }
        }
        if (GUILayout.Button("Forget it was seen (this profile)")) { CutsceneSave.Forget(film.id); PlayerPrefs.Save(); }
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    CutsceneDefinition.Shot ShotAt(CutsceneDefinition film, out float k)
    {
        float t = time;
        foreach (var s in film.shots)
        {
            if (t <= s.duration) { k = Mathf.SmoothStep(0f, 1f, t / s.duration); return s; }
            t -= s.duration;
        }
        k = 1f;
        return film.shots[film.shots.Count - 1];
    }

    void Preview(CutsceneDefinition film)
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null) return;
        var s = ShotAt(film, out float k);
        var player = Camera.main != null ? Camera.main.transform : null;
        Vector3 from = s.from, to = s.to, fromDir = s.fromLookAt - s.from, toDir = s.toLookAt - s.to;
        if (s.fromPlayerView && player != null) { from = player.position; fromDir = player.forward; }
        if (s.toPlayerView && player != null) { to = player.position; toDir = player.forward; }
        if (fromDir == Vector3.zero || toDir == Vector3.zero) return;
        view.orthographic = false;
        view.cameraSettings.fieldOfView = Mathf.Lerp(s.fromFov, s.toFov, k);
        var rotation = Quaternion.Slerp(Quaternion.LookRotation(fromDir), Quaternion.LookRotation(toDir), k);
        view.LookAtDirect(Vector3.Lerp(from, to, k) + rotation * Vector3.forward * view.cameraDistance, rotation);
        view.Repaint();
    }

    void CopyView(CutsceneDefinition film, bool start)
    {
        var view = SceneView.lastActiveSceneView;
        if (view == null) return;
        Undo.RecordObject(film, "Set cutscene camera");
        var s = ShotAt(film, out _);
        var cam = view.camera.transform;
        if (start) { s.fromPlayerView = false; s.from = cam.position; s.fromLookAt = cam.position + cam.forward * 2f; }
        else { s.toPlayerView = false; s.to = cam.position; s.toLookAt = cam.position + cam.forward * 2f; }
        EditorUtility.SetDirty(film);
    }
}
#endif
