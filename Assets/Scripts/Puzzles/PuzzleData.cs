using System;
using System.Collections.Generic;
using UnityEngine;

// Data types for the escape-room layer. A room's puzzles are a RoomPuzzleSet asset made of these records; scene
// furniture only carries a PuzzleNode with the matching element id. Puzzles refer to questions by their question-bank
// id (they never copy question content). New enum values are only ever appended (they are serialized as numbers).

/// <summary>How a piece of furniture presents itself. The puzzle rules (requirements, lock, rewards) are the same for all.</summary>
public enum PuzzleElementKind
{
    /// <summary>Something to look at: one line of flavour text, maybe a clue. Most furniture is this.</summary>
    Look,
    /// <summary>Opens (drawer, cabinet, chest, locker) and may hold items or documents.</summary>
    Container,
    /// <summary>An item that is picked up and disappears from the scene.</summary>
    Pickup,
    /// <summary>A readable clue (note, memo, back of a frame): its text opens in the document reader.</summary>
    Clue,
    /// <summary>A device (computer, desk phone, router). Phase 2 wires computers through ComputerLock.</summary>
    Device,
}

public enum PuzzleLockType
{
    None,
    /// <summary>Opens when the player carries the key item (used automatically).</summary>
    Key,
    /// <summary>Digits typed on a keypad.</summary>
    Code,
    /// <summary>Text typed into a login / password field.</summary>
    Password,
    /// <summary>Cards put in the right order.</summary>
    Sequence,
    /// <summary>Needs another item first (tape for a torn form, a USB drive for a PC). Same as Key, different wording.</summary>
    RequiresItem,
    /// <summary>Flag the suspicious rows on a screen (sign-in log, file properties): exactly the right rows. Appended 2026-12-17.</summary>
    Select,
}

/// <summary>
/// Something that must be true. There is deliberately no "answered correctly" condition: a wrong answer never blocks
/// progress through a room.
/// </summary>
public enum PuzzleConditionType
{
    HasItem,
    Flag,
    /// <summary>The element with this id has been opened / read.</summary>
    ElementOpened,
    /// <summary>The question with this bank id has been answered (right or wrong).</summary>
    QuestionAnswered,
}

public enum PuzzleRewardType
{
    GiveItem,
    SetFlag,
    /// <summary>A document added to Evidence (title + body), shown in the reader when found.</summary>
    AddEvidence,
    /// <summary>A line written into the Investigation Notebook (title + body).</summary>
    NoteText,
}

public enum GateArrival
{
    /// <summary>The question becomes eligible and arrives at the next normal message slot.</summary>
    NextSlot,
    /// <summary>The question arrives as soon as its gate opens (if nothing else is waiting).</summary>
    Immediate,
}

[Serializable]
public class PuzzleCondition
{
    public PuzzleConditionType type = PuzzleConditionType.Flag;
    [Tooltip("Item id, flag name, element id or question id, depending on the type.")]
    public string id = "";

    public PuzzleCondition() { }
    public PuzzleCondition(PuzzleConditionType type, string id) { this.type = type; this.id = id; }
    public override string ToString() => $"{type}:{id}";
}

[Serializable]
public class PuzzleLock
{
    public PuzzleLockType type = PuzzleLockType.None;
    [Tooltip("Key / Requires Item: the item that opens it.")]
    public string itemId = "";
    [Tooltip("Code / Password: after this many wrong tries in a row the lock refuses input for a while (0 = never). 2026-12-17.")]
    public int lockoutAfter;
    [Tooltip("Code / Password: how long the lockout lasts, in seconds.")]
    public float lockoutSeconds = 20f;
    [Tooltip("Choose Item elements: what is said when the player picks the wrong item, e.g. 'The locker wants paperwork, not a USB drive.'")]
    public string wrongItemText = "";
    [Tooltip("Key / Requires Item: the item is used up when it opens the lock.")]
    public bool consumeItem;
    [Tooltip("Code / Password: the secret (RoomPuzzleSet > Secrets) that opens it.")]
    public string secretId = "";
    [Tooltip("Password: letter case must match.")]
    public bool caseSensitive;
    [Tooltip("Sequence: the cards in their correct order (shown shuffled).")]
    public string[] sequence = new string[0];
    [Tooltip("Sequence: what the player is asked to do, e.g. 'Put the emails in the order they were sent.'")]
    public string instruction = "";

    public bool IsItemLock => type == PuzzleLockType.Key || type == PuzzleLockType.RequiresItem;
    [Tooltip("Select: the app name shown on the screen, e.g. 'Account activity'.")]
    public string screenApp = "";
    [Tooltip("Select: the rows shown on the screen; the ones marked Flag must all be flagged, and no others.")]
    public List<SelectRow> rows = new List<SelectRow>();

    public bool NeedsInput => type == PuzzleLockType.Code || type == PuzzleLockType.Password || type == PuzzleLockType.Sequence || type == PuzzleLockType.Select;
}

[Serializable]
public class PuzzleReward
{
    public PuzzleRewardType type = PuzzleRewardType.AddEvidence;
    [Tooltip("Give Item: item id. Set Flag: flag name. Evidence / Note: a stable key (defaults to the title).")]
    public string id = "";
    [Tooltip("Evidence / Note title.")]
    public string title = "";
    [Tooltip("Evidence / Note text. Tokens: {secret:id} (whole value) and {secret:id:0} (one character, 0-based).")]
    [TextArea(2, 8)] public string body = "";

    public string Key => !string.IsNullOrEmpty(id) ? id : title;
}

[Serializable]
public class PuzzleItem
{
    public string id = "";
    public string displayName = "";
    [TextArea(1, 3)] public string description = "";
    public Sprite icon;
}

/// <summary>One interactive thing in the room. The scene object holds a PuzzleNode whose Node Id equals <see cref="id"/>.</summary>
[Serializable]
public class PuzzleElement
{
    public string id = "";
    public PuzzleElementKind kind = PuzzleElementKind.Look;
    [Tooltip("Name used in prompts and messages, e.g. 'desk drawer'.")]
    public string displayName = "";
    [Tooltip("Prompt override, e.g. 'Check behind the frame'. Empty = a default for the kind.")]
    public string prompt = "";
    [Tooltip("What the player sees when it opens (Look: the whole interaction). Tokens allowed.")]
    [TextArea(1, 5)] public string flavourText = "";
    [Tooltip("Room zone (for hints and the 'no long backtracking' check).")]
    public string zone = "";

    [Header("Availability")]
    [Tooltip("All must hold before the player can use it.")]
    public List<PuzzleCondition> requires = new List<PuzzleCondition>();
    [Tooltip("Shown when a requirement is not met yet, e.g. 'The section is roped off. Find the technician's key.'")]
    public string requiresHint = "";

    [Header("Lock")]
    public PuzzleLock lockSpec = new PuzzleLock();

    [Header("When opened")]
    public List<PuzzleReward> rewards = new List<PuzzleReward>();

    [Header("Hints (subtle, nudge, explicit)")]
    [Tooltip("Never state a question's answer. Tier 1 is used as a text fallback only; tier 1 is normally a glint.")]
    public string[] hints = new string[3];

    [Header("Presentation (2026-12-17)")]
    [Tooltip("Key evidence: finding it breaks the case open (sting, camera punch-in, KEY EVIDENCE banner).")]
    public bool isKey;
    [Tooltip("The hint system never offers to skip this step (Level 5's investigation board: the finale is the lesson).")]
    public bool noSkip;
    [Tooltip("Small objects: picked up and turned in the hand (Examine mode) instead of opening the reader. " +
             "The clue on the back is only revealed once the player turns it over.")]
    public bool examine;
    [Tooltip("Examine: text on the back of the object (revealed by turning it over). Empty = the back is blank.")]
    [TextArea(1, 3)] public string backText = "";
    [Tooltip("Item locks: the player must choose the right item from the inventory strip (1-4) before using it. " +
             "Off = the carried item is used automatically.")]
    public bool chooseItem;
    [Tooltip("This step happens at another element's device (e.g. the sign-in log on Dana's computer): the element id of that device. " +
             "It needs no furniture of its own; using the device (once it is open) runs this step first.")]
    public string hostElement = "";

    public bool IsLocked => lockSpec != null && lockSpec.type != PuzzleLockType.None;
}

/// <summary>Where one character of a code is hidden (the clue is revealed when that element is opened).</summary>
[Serializable]
public class CodeFragment
{
    [Tooltip("Character position, 0-based (-1 = a hint for the whole value, e.g. 'Pet name: Mochi').")]
    public int index;
    [Tooltip("The element whose opening reveals it.")]
    public string elementId = "";
    [Tooltip("Optional label; empty = '2nd digit' etc.")]
    public string label = "";
    [Tooltip("Index -1 only: the note text (tokens allowed).")]
    public string text = "";

    /// <summary>Saved key of this fragment: the character position, or "@element" for a whole-value hint.</summary>
    public string Slot => index >= 0 ? index.ToString() : "@" + elementId;
}

/// <summary>A code or password. Clue text refers to it with tokens, so changing the value updates every clue.</summary>
[Serializable]
public class CodeSecret
{
    public string id = "";
    [Tooltip("Display name, e.g. 'Laptop PIN'.")]
    public string displayName = "";
    [Tooltip("The value (ignored when Randomize Per Attempt is on).")]
    public string value = "";
    [Tooltip("Pick a new value each attempt (stops answers being shared in class).")]
    public bool randomizePerAttempt;
    [Min(1)] public int length = 4;
    public string charset = "0123456789";
    public List<CodeFragment> fragments = new List<CodeFragment>();

    [Header("One-time code (2026-12-17)")]
    [Tooltip("Above 0: the code arrives as a text on the player's phone and expires after this many seconds; " +
             "using the element that sent it again sends a new code (randomised secrets only).")]
    public float expiresSeconds;
    [Tooltip("One-time code: the sender shown on the phone, e.g. 'OPS-WS3'.")]
    public string smsSender = "";
    [Tooltip("One-time code: the text on the phone. Tokens allowed, e.g. 'Your locker code is {secret:locker_pin}.'")]
    [TextArea(1, 3)] public string smsText = "";

    public bool IsOneTimeCode => expiresSeconds > 0f;
}

/// <summary>Holds a bank question back until the room's puzzle has led the player to it.</summary>
[Serializable]
public class QuestionGate
{
    [Tooltip("Question-bank id, e.g. L01.")]
    public string questionId = "";
    public List<PuzzleCondition> requires = new List<PuzzleCondition>();
    public GateArrival arrival = GateArrival.Immediate;
    [Tooltip("Shown with the notification, e.g. 'The laptop is unlocked. New emails are waiting.'")]
    public string arrivalNote = "";
}

/// <summary>A step of the room's story, used for the NEXT line and stuck hints.</summary>
[Serializable]
public class PuzzleObjective
{
    public string id = "";
    [Tooltip("e.g. 'Find a way into the laptop.'")]
    public string text = "";
    public List<PuzzleCondition> completeWhen = new List<PuzzleCondition>();
    [Tooltip("Elements the hints point at, in order.")]
    public string[] focusElements = new string[0];
}

[Serializable]
public class PuzzleHintTuning
{
    [Tooltip("Seconds without progress before the subtle (glint) hint.")]
    public float subtleSeconds = 90f;
    [Tooltip("Seconds without progress before the nudge text.")]
    public float nudgeSeconds = 150f;
    [Tooltip("After the explicit hint, allow skipping the step.")]
    public bool allowSkip = true;
    [Tooltip("Seconds after the explicit hint before Skip is offered.")]
    public float skipAfterSeconds = 60f;
}

/// <summary>One row of a Select lock: a sign-in, a file property, a log line. (2026-12-17)</summary>
[Serializable]
public class SelectRow
{
    public string id = "";
    [Tooltip("The row as shown, e.g. '09:20  Sign-in FAILED  Unknown device (Chrome, Vietnam)'.")]
    public string text = "";
    [Tooltip("Smaller second line (optional).")]
    public string detail = "";
    [Tooltip("This row is suspicious: it must be flagged.")]
    public bool flag;
    [Tooltip("Shown after the rows are checked correctly: why this row matters (optional).")]
    public string why = "";
}
