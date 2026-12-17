using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

/// <summary>
/// Holds the Post Processing shaders and textures, so <see cref="RoomPostFX"/> can add the effect to a camera at
/// runtime (a component added by script needs them passed in). Lives in Resources/PostFX/; made by
/// Tools > Scam Sense > Environment > Cinematic Lighting.
/// </summary>
public class RoomPostFXConfig : ScriptableObject
{
    public PostProcessResources resources;
}
