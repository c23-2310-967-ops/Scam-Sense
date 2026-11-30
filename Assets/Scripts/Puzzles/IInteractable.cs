/// <summary>
/// Anything the player can look at and press E on, handled by PlayerInteractor's generic branch (after doors and
/// readable documents). The prompt is registered with the interactable as its owner, so InteractHighlighter
/// gives it the usual glow. Implement on a MonoBehaviour that has (or whose children have) a non-trigger collider.
/// </summary>
public interface IInteractable
{
    /// <summary>Reach in metres.</summary>
    float InteractDistance { get; }
    /// <summary>False hides the prompt entirely (e.g. no puzzle data for this object).</summary>
    bool CanFocus { get; }
    /// <summary>"Open drawer", "Look at clock".</summary>
    string PromptText { get; }
    /// <summary>Second prompt line ("Locked", "4-digit code"), or null.</summary>
    string PromptSecondary { get; }
    void Interact();
}
