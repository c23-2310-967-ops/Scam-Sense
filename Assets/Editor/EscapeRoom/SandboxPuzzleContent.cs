#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The escape-room sandbox's puzzle set: a draft of the Level 1 design (drawer key -> keepsake chest -> PIN behind
/// the photo -> laptop, which unlocks the two legitimate emails) plus one of each other lock type so every mechanic
/// can be tried in one small room: a password diary (two whole-value clues), a torn note that needs tape
/// (item needs item) and a receipts box (put in order). Used by EscapeRoomSandboxBuilder and the EditMode tests.
/// All names are fictional. Clue text never states a question's answer.
/// </summary>
public static class SandboxPuzzleContent
{
    public const string LevelId = "sandbox";

    public static RoomPuzzleSet Create()
    {
        var s = ScriptableObject.CreateInstance<RoomPuzzleSet>();
        s.name = "Sandbox_PuzzleSet";
        Fill(s);
        return s;
    }

    public static void Fill(RoomPuzzleSet s)
    {
        s.levelId = LevelId;
        s.summary = "Sandbox: Level 1 draft (key, chest, PIN, laptop) plus password, item-needs-item and ordering locks.";

        s.items = new List<PuzzleItem>
        {
            new PuzzleItem { id = "brass_key", displayName = "brass key", description = "Small and old. It looks like it fits a box, not a door." },
            new PuzzleItem { id = "tape", displayName = "roll of tape", description = "Clear tape. Good for fixing torn paper." },
        };

        s.elements = new List<PuzzleElement>
        {
            // Look-only furniture: prompts and a line of text, no puzzle.
            Look("clock", "wall clock", "10:42. Plenty of time today.", "living room"),
            Look("bookshelf", "bookshelf", "Mostly old school books. Nothing tucked between them.", "living room"),

            new PuzzleElement
            {
                id = "desk_drawer", kind = PuzzleElementKind.Container, displayName = "desk drawer", zone = "desk",
                flavourText = "Pens, a phone charger... and a small brass key on top of a sticky note.",
                rewards = new List<PuzzleReward>
                {
                    Give("brass_key"),
                    Note("sticky_note", "Sticky note", "\"New laptop PIN: I wrote it on the back of the photo on the wall.\""),
                },
                hints = new[] { "", "Desks often hold more than pens.", "Open the drawer of the desk under the window." },
            },
            new PuzzleElement
            {
                id = "chest", kind = PuzzleElementKind.Container, displayName = "keepsake chest", zone = "desk",
                lockSpec = new PuzzleLock { type = PuzzleLockType.Key, itemId = "brass_key", consumeItem = true },
                rewards = new List<PuzzleReward>
                {
                    Evidence("calendar", "Printed calendar",
                        "<b>Monday</b>  Reserve a book at Riverside Public Library.\n" +
                        "<b>Saturday 9:00</b>  Park clean-up. Sam is organising.\n\n" +
                        "<i>Scribbled in the corner: \"Mochi's adoption day - 2019!\"</i>"),
                    Flag("calendar_read"),
                },
                hints = new[] { "", "A small key fits a small lock.", "The brass key from the desk drawer opens the keepsake chest." },
            },
            new PuzzleElement
            {
                id = "photo_frame", kind = PuzzleElementKind.Clue, displayName = "photo frame", prompt = "Check behind the photo", zone = "desk",
                flavourText = "A photo from last year's clean-up. Taped to the back: <b>\"Laptop PIN {secret:laptop_pin}\"</b>.",
                hints = new[] { "", "People hide notes behind pictures.", "Look behind the photo frame on the wall." },
            },
            new PuzzleElement
            {
                id = "laptop", kind = PuzzleElementKind.Device, displayName = "laptop", zone = "desk",
                lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "laptop_pin" },
                flavourText = "The laptop unlocks. Your inbox is open.",
                rewards = new List<PuzzleReward> { Flag("laptop_unlocked") },
                hints = new[] { "", "The sticky note said where the PIN is.", "The PIN is on the back of the photo frame. Check your Notebook (N)." },
            },

            // Password lock with two whole-value clues.
            new PuzzleElement
            {
                id = "cat_photo", kind = PuzzleElementKind.Clue, displayName = "cat photo", zone = "desk",
                flavourText = "A grey cat in a cardboard box. The label says <b>\"Mochi\"</b>.",
            },
            new PuzzleElement
            {
                id = "diary", kind = PuzzleElementKind.Container, displayName = "locked diary", zone = "desk",
                lockSpec = new PuzzleLock { type = PuzzleLockType.Password, secretId = "diary_password" },
                rewards = new List<PuzzleReward>
                {
                    Evidence("diary_page", "Diary page",
                        "\"Note to self: a pet's name and a year is <b>not</b> a strong password. Anyone who sees my desk can guess it.\""),
                },
                hints = new[] { "", "People often use a pet's name and a year.", "The cat's name is on the cat photo; the year is on the calendar in the chest." },
            },

            // Item needs item.
            new PuzzleElement
            {
                id = "tape", kind = PuzzleElementKind.Pickup, displayName = "roll of tape", zone = "shelf",
                rewards = new List<PuzzleReward> { Give("tape") },
            },
            new PuzzleElement
            {
                id = "torn_note", kind = PuzzleElementKind.Clue, displayName = "torn note in the bin", prompt = "Look in the bin", zone = "shelf",
                lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "tape", consumeItem = true },
                flavourText = "You tape the pieces together. It's a reminder: \"Library card renewal - ask at the front desk, never by text.\"",
                hints = new[] { "", "Torn paper can be stuck back together.", "Pick up the tape on the bookshelf, then look in the bin." },
            },

            // Ordering lock.
            new PuzzleElement
            {
                id = "receipts_box", kind = PuzzleElementKind.Container, displayName = "receipts box", zone = "shelf",
                lockSpec = new PuzzleLock
                {
                    type = PuzzleLockType.Sequence,
                    instruction = "The box's lid has a sorting tray. Put the slips in the order they happened.",
                    sequence = new[] { "Mon 3 Nov - Library: book reserved", "Wed 5 Nov - Clean-up: signed up", "Fri 7 Nov - Library: book ready" },
                },
                rewards = new List<PuzzleReward> { Note("receipts", "Receipts", "You reserved the book on Monday; it was ready on Friday.") },
            },
        };

        s.secrets = new List<CodeSecret>
        {
            new CodeSecret
            {
                id = "laptop_pin", displayName = "Laptop PIN", value = "0614", length = 4,
                fragments = new List<CodeFragment> { new CodeFragment { index = -1, elementId = "photo_frame", text = "PIN on the back of the photo: <b>{secret:laptop_pin}</b>" } },
            },
            new CodeSecret
            {
                id = "diary_password", displayName = "Diary password", value = "Mochi2019", length = 9, charset = "",
                fragments = new List<CodeFragment>
                {
                    new CodeFragment { index = -1, elementId = "cat_photo", text = "The cat is called <b>Mochi</b>." },
                    new CodeFragment { index = -1, elementId = "chest", text = "Calendar: Mochi was adopted in <b>2019</b>." },
                },
            },
        };

        s.gates = new List<QuestionGate>
        {
            new QuestionGate { questionId = "L01", requires = { new PuzzleCondition(PuzzleConditionType.Flag, "laptop_unlocked") }, arrivalNote = "New emails are waiting on the laptop." },
            new QuestionGate { questionId = "L02", requires = { new PuzzleCondition(PuzzleConditionType.Flag, "laptop_unlocked") } },
        };

        s.objectives = new List<PuzzleObjective>
        {
            new PuzzleObjective { id = "find_key", text = "Find the key to the keepsake chest.", completeWhen = { new PuzzleCondition(PuzzleConditionType.HasItem, "brass_key") }, focusElements = new[] { "desk_drawer" } },
            new PuzzleObjective { id = "open_chest", text = "Open the keepsake chest.", completeWhen = { new PuzzleCondition(PuzzleConditionType.ElementOpened, "chest") }, focusElements = new[] { "chest" } },
            new PuzzleObjective { id = "unlock_laptop", text = "Get into the laptop.", completeWhen = { new PuzzleCondition(PuzzleConditionType.Flag, "laptop_unlocked") }, focusElements = new[] { "photo_frame", "laptop" } },
        };

        s.hints = new PuzzleHintTuning { subtleSeconds = 60f, nudgeSeconds = 120f, allowSkip = true, skipAfterSeconds = 60f };
    }

    static PuzzleElement Look(string id, string name, string text, string zone) =>
        new PuzzleElement { id = id, kind = PuzzleElementKind.Look, displayName = name, flavourText = text, zone = zone };

    static PuzzleReward Give(string item) => new PuzzleReward { type = PuzzleRewardType.GiveItem, id = item };
    static PuzzleReward Flag(string flag) => new PuzzleReward { type = PuzzleRewardType.SetFlag, id = flag };
    static PuzzleReward Note(string key, string title, string body) => new PuzzleReward { type = PuzzleRewardType.NoteText, id = key, title = title, body = body };
    static PuzzleReward Evidence(string key, string title, string body) => new PuzzleReward { type = PuzzleRewardType.AddEvidence, id = key, title = title, body = body };
}
#endif
