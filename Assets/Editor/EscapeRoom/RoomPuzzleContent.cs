#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The investigation content of the five existing rooms: what each piece of furniture holds, which codes open what,
/// and which bank question each discovery unlocks. RoomInvestigationBuilder writes it into
/// Assets/Puzzles/LevelN_PuzzleSet.asset; after that the assets can be edited in the Inspector (re-running the
/// builder refills them from here). Question ids are the question bank's; the questions themselves are not copied.
///
/// Design (2026-11-29, "fewer questions, more evidence, not too hard"): 3 questions per room; most furniture holds a
/// piece of evidence; at most one short chain of locks per room; codes are 3 digits found close together; hints come
/// early and a step can be skipped after the clear hint.
/// Rules: clue text never states a question's answer; a wrong answer never blocks progress; every room is solvable
/// (PuzzleSetValidator); each room has its own story and mix of puzzles.
/// </summary>
public static class RoomPuzzleContent
{
    public static void Fill(int level, RoomPuzzleSet s)
    {
        s.items = new List<PuzzleItem>();
        s.elements = new List<PuzzleElement>();
        s.secrets = new List<CodeSecret>();
        s.gates = new List<QuestionGate>();
        s.objectives = new List<PuzzleObjective>();
        s.citations = new List<EvidenceCitation>();
        switch (level)
        {
            case 1: Level1(s); break;
            case 2: Level2(s); break;
            case 3: Level3(s); break;
            case 4: Level4(s); break;
            case 5: Level5(s); break;
        }
    }

    // ------------------------------------------------------------------ Level 1: home office (tutorial)
    // Questions: E03 (guided), E02 (phone), L01 (behind the computer PIN).

    static void Level1(RoomPuzzleSet s)
    {
        s.levelId = "level_1";
        // Redesign (2026-12-01): "check it against your own life". No key or chest: two pieces of personal evidence,
        // one PIN note, and the player cites the evidence when judging the messages.
        s.summary = "Tutorial: search your room for evidence about your own week, find the PIN note and unlock your computer. Cite the evidence when judging your messages.";
        s.introTip = "Your computer is locked. Search your room (E): what you find about your own week helps you judge your messages. N opens your Notebook.";
        s.hints = new PuzzleHintTuning { subtleSeconds = 25f, nudgeSeconds = 50f, allowSkip = true, skipAfterSeconds = 30f };

        Add(s, Look("bed", "bed", "Neatly made. Nothing hidden under the pillow."));
        Add(s, new PuzzleElement
        {
            id = "coat_rack", kind = PuzzleElementKind.Clue, displayName = "jacket on the coat rack", prompt = "Check the jacket pocket",
            flavourText = "In your school jacket pocket: a library slip. \"Reserved: 1 book, Riverside Public Library, Monday.\"",
            rewards = { Evidence("library_slip", "Library slip", "You reserved one book at Riverside Public Library on Monday.") },
            hints = Hints("Your jacket might say where you went this week.", "Check the pocket of the jacket on the coat rack."),
        });
        Add(s, new PuzzleElement
        {
            id = "bedside_drawer", kind = PuzzleElementKind.Container, displayName = "drawer cabinet",
            flavourText = "Chargers, a torch, your online-shopping order list... and a sticky note about your new PIN.",
            rewards =
            {
                Note("sticky_note", "Sticky note", "\"New computer PIN: I wrote it on the back of the bedroom photo.\""),
                Evidence("orders", "Your order list", "Online orders this month: <b>none</b>. Last order: two months ago (delivered)."),
            },
            hints = Hints("Drawers often hold more than pens.", "Open the drawer cabinet next to your desk."),
        });
        Add(s, new PuzzleElement
        {
            id = "bedroom_photo", kind = PuzzleElementKind.Clue, displayName = "bedroom photo", prompt = "Check behind the photo",
            flavourText = "A photo from last year's clean-up. Taped to the back: <b>\"Computer PIN {secret:computer_pin}\"</b>.",
            hints = Hints("People hide notes behind pictures.", "Look behind the photo frame above the bed."),
        });
        Add(s, new PuzzleElement
        {
            id = "home_computer", kind = PuzzleElementKind.Device, displayName = "computer",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "computer_pin" },
            flavourText = "The computer unlocks. An email is waiting.",
            rewards = { Flag("computer_unlocked") },
            hints = Hints("The sticky note said where the PIN is.", "The PIN is on the back of the bedroom photo. Check your Notebook (N), then press E at the computer."),
        });

        s.secrets.Add(new CodeSecret
        {
            id = "computer_pin", displayName = "Computer PIN", value = "0614", length = 4,
            fragments = { new CodeFragment { index = -1, elementId = "bedroom_photo", text = "PIN on the back of the bedroom photo: <b>{secret:computer_pin}</b>" } },
        });

        // The delivery text arrives once the order list is in your evidence, so you can use it.
        Gate(s, "E02", "Your phone buzzes: a new text.", Cond(PuzzleConditionType.ElementOpened, "bedside_drawer"));
        Gate(s, "L01", "The computer is unlocked. A new email is waiting.", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.ElementOpened, "coat_rack"));

        Objective(s, "search", "Search your room for evidence about your week.", new[] { "bedside_drawer", "coat_rack" },
            Cond(PuzzleConditionType.ElementOpened, "bedside_drawer"), Cond(PuzzleConditionType.ElementOpened, "coat_rack"));
        Objective(s, "unlock_computer", "Find the PIN and unlock your computer.", new[] { "bedroom_photo", "home_computer" }, Cond(PuzzleConditionType.Flag, "computer_unlocked"));

        Cite(s, "E02", "orders", "You ordered nothing this month, so there is no parcel to deliver.");
        Cite(s, "L01", "library_slip", "You reserved a book on Monday, so a \"your book is ready\" email is expected.");
    }

    // ------------------------------------------------------------------ Level 2: the office (covering for Dana)
    // Questions: GC1 (phone, arrives on its own), E09 and M01 (on Dana's computer).
    // Redesign (2026-12-01): "read the desk like an attacker". No keys: the whole puzzle is guessing Dana's weak
    // password from what is on the desk. Three pieces of evidence, each one backs up one message.

    static void Level2(RoomPuzzleSet s)
    {
        s.levelId = "level_2";
        s.summary = "Dana is out sick. Guess Dana's weak password from what's on the desk, then judge what arrives. Each piece of evidence backs up one message.";
        s.introTip = "You're covering for Dana, who is out sick, and Dana's computer is locked. People often use what they love as a password. Look around Dana's desk (E).";
        s.hints = new PuzzleHintTuning { subtleSeconds = 35f, nudgeSeconds = 70f, allowSkip = true, skipAfterSeconds = 40f };

        Add(s, Look("wall_clock", "wall clock", "9:40. Dana usually starts at 8:00."));
        Add(s, Look("bookshelf", "shelf", "Binders: \"Security Awareness\", \"Privacy Basics\", \"Incident Reports\"."));
        Add(s, Look("waste_bin", "bin", "A torn mall raffle form. Dana stopped filling it in halfway and threw it away."));
        Add(s, new PuzzleElement
        {
            id = "cat_photo", kind = PuzzleElementKind.Clue, displayName = "photo on Dana's desk",
            flavourText = "A grey cat in a box. The frame says <b>\"Mochi\"</b>.",
            hints = Hints("What does Dana love?", "Look at the photo on Dana's desk."),
        });
        Add(s, new PuzzleElement
        {
            id = "wall_calendar", kind = PuzzleElementKind.Clue, displayName = "wall calendar",
            flavourText = "Dana circled a date: <b>\"Mochi's adoption day - 2019!\"</b>",
            hints = Hints("Important dates end up on calendars.", "Read the wall calendar behind Dana's desk."),
        });
        Add(s, new PuzzleElement
        {
            id = "dana_computer", kind = PuzzleElementKind.Device, displayName = "Dana's computer",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Password, secretId = "dana_password" },
            flavourText = "It worked. A pet's name plus a year is easy to guess for anyone who sees the desk.",
            rewards =
            {
                Flag("computer_unlocked"),
                Note("weak_password", "Lesson", "Dana's password was a pet's name and a year: easy to guess. Strong passwords are long and not about you."),
            },
            hints = Hints("People often use a pet's name and a year.", "The cat's name is on the photo on the desk; the year is on the wall calendar. Type them together: name then year."),
        });
        // Evidence: each one backs up one of the room's messages.
        Add(s, new PuzzleElement
        {
            id = "filing_cabinet", kind = PuzzleElementKind.Container, displayName = "filing cabinet",
            flavourText = "A folder marked \"IT tickets - today\".",
            rewards =
            {
                Evidence("ticket_log", "IT help-desk log",
                    "<b>09:14</b>   You asked NovaCloud for a password reset (\"Forgot password\").\n" +
                    "<b>09:20</b>   Dana's account: 3 failed sign-ins from an unknown device.\n\n" +
                    "Trusted domain for NovaCloud: <b>novacloud.example</b>"),
                Flag("ticket_log_read"),
            },
            hints = Hints("IT keeps today's tickets close by.", "Open the middle filing cabinet on the east wall."),
        });
        Add(s, new PuzzleElement
        {
            id = "printer_cabinet", kind = PuzzleElementKind.Clue, displayName = "printer tray",
            flavourText = "The last printout is an IT bulletin pinned for all staff.",
            rewards = { Evidence("it_bulletin", "IT security bulletin",
                "Real security warnings come from <b>your antivirus app</b>, not from web pages.\nNever call a phone number shown on a pop-up. Close the browser and tell IT.") },
        });
        Add(s, new PuzzleElement
        {
            id = "comms_desk", kind = PuzzleElementKind.Clue, displayName = "your to-do list", prompt = "Read the to-do list on the side desk",
            flavourText = "Your own to-do list: \"DONE: GCash ID verification (in the app, last year).\"",
            rewards = { Evidence("todo", "Your to-do list", "GCash ID verification: <b>done in the app last year</b>.") },
        });

        s.secrets.Add(new CodeSecret
        {
            id = "dana_password", displayName = "Dana's password", value = "Mochi2019", length = 9, charset = "",
            fragments =
            {
                new CodeFragment { index = -1, elementId = "cat_photo", text = "Dana's cat is called <b>Mochi</b>." },
                new CodeFragment { index = -1, elementId = "wall_calendar", text = "Mochi was adopted in <b>2019</b>." },
            },
        });

        Gate(s, "GC1", "Your phone buzzes: a new text.", Cond(PuzzleConditionType.ElementOpened, "comms_desk"));
        Gate(s, "E09", "Dana's computer is unlocked. Something is happening on the screen.", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.ElementOpened, "printer_cabinet"));
        Gate(s, "M01", "", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.Flag, "ticket_log_read"));

        Objective(s, "unlock_computer", "Guess Dana's password from the desk.", new[] { "cat_photo", "wall_calendar", "dana_computer" }, Cond(PuzzleConditionType.Flag, "computer_unlocked"));
        Objective(s, "desk_papers", "Read the printer tray and your to-do list.", new[] { "printer_cabinet", "comms_desk" },
            Cond(PuzzleConditionType.ElementOpened, "printer_cabinet"), Cond(PuzzleConditionType.ElementOpened, "comms_desk"));
        Objective(s, "tickets", "Check today's IT tickets in the filing cabinet.", new[] { "filing_cabinet" }, Cond(PuzzleConditionType.ElementOpened, "filing_cabinet"));

        Cite(s, "GC1", "todo", "You already finished GCash ID verification in the app last year, so this \"verify now\" text is fake.");
        Cite(s, "E09", "it_bulletin", "Real warnings come from your antivirus app, never from a web page with a phone number to call.");
        Cite(s, "M01", "ticket_log", "You asked for this reset yourself at 09:14, and it comes from novacloud.example.");
    }

    // ------------------------------------------------------------------ Level 3: cyber-ops room
    // Questions: M08 (phone, arrives on its own), CC2 (behind the two-factor locker), M04 (family photo).
    // Redesign (2026-12-01): "the code that must never leave your hands". No digit hunt: scanning your badge (something
    // you HAVE) texts you a real one-time code (something you KNOW) that opens the locker. Right after, a "bank" caller
    // asks for the code you just received. Each piece of evidence backs up one message.

    static void Level3(RoomPuzzleSet s)
    {
        s.levelId = "level_3";
        s.summary = "Two-factor for real: find your badge, scan it to get a one-time code on your phone, open the locker. Then someone calls asking for that kind of code.";
        s.introTip = "Strange calls have been coming in. The two-factor locker holds the call log: it needs your staff badge and the one-time code it texts you. Search the room (E).";
        s.hints = new PuzzleHintTuning { subtleSeconds = 40f, nudgeSeconds = 80f, allowSkip = true, skipAfterSeconds = 45f };

        Item(s, "staff_badge", "staff badge", "Your OPS-WS3 badge: something you HAVE.");

        Add(s, Look("server_rack", "server rack", "Humming quietly. Every light is green."));
        Add(s, Look("awareness_poster", "awareness poster", "\"STOP - CHECK - VERIFY. Never share a one-time code, not even with IT.\""));
        Add(s, Look("coffee_cabinet", "coffee cabinet", "Mugs, instant coffee and a note: \"Wash your own cup!\""));
        Add(s, Look("wall_clock", "wall clock", "10:20. The calls started at 10:02."));
        Add(s, Look("network_cabinet", "network cabinet", "Patch cables and two seized cafe Wi-Fi routers, labelled for analysis."));
        Add(s, new PuzzleElement
        {
            id = "archive_box", kind = PuzzleElementKind.Container, displayName = "archive box",
            flavourText = "Old reports... and your new staff badge, still in its sleeve.",
            rewards = { Give("staff_badge") },
            hints = Hints("New staff badges get left in boxes.", "Open the archive boxes in the south-west corner."),
        });
        Add(s, new PuzzleElement
        {
            id = "badge_reader", kind = PuzzleElementKind.Device, displayName = "badge reader", prompt = "Scan your staff badge",
            requires = { Cond(PuzzleConditionType.HasItem, "staff_badge") },
            requiresHint = "The badge reader is waiting. You need a staff badge first (something you HAVE).",
            flavourText = "Beep. Badge accepted. Your phone buzzes: <b>\"OPS-WS3: Your locker code is {secret:locker_pin}. Staff will NEVER ask you for this code.\"</b>",
            rewards =
            {
                Evidence("otp_sms", "One-time code text",
                    "From OPS-WS3: \"Your locker code is <b>{secret:locker_pin}</b>. Staff will <b>never</b> ask you for this code.\"\n\n" +
                    "Badge (something you HAVE) + code (something you KNOW) = two-factor."),
            },
            hints = Hints("Badges are scanned, not typed.", "Scan your staff badge at the reader next to the two-factor locker."),
        });
        Add(s, new PuzzleElement
        {
            id = "mfa_locker", kind = PuzzleElementKind.Container, displayName = "two-factor locker",
            requires = { Cond(PuzzleConditionType.ElementOpened, "badge_reader") },
            requiresHint = "Scan your badge at the reader first: it texts you a one-time code.",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "locker_pin" },
            rewards =
            {
                Evidence("call_log", "Front desk call log",
                    "<b>10:02</b>   Caller said: \"Bank Fraud Department.\" Asked staff for \"the code sent to your phone\".\n" +
                    "<b>10:15</b>   Same caller again. Knew staff members' full names.\n<b>10:16</b>   Staff told to report these calls."),
            },
            hints = Hints("Two checks: something you have and something you know.", "Type the code from the text you got when you scanned your badge (check your Notebook)."),
        });
        // Evidence: each one backs up one of the room's messages.
        Add(s, new PuzzleElement
        {
            id = "shelf_box", kind = PuzzleElementKind.Clue, displayName = "box on the top shelf",
            flavourText = "Inside: your welcome letter from ExampleBank, kept for reference.",
            rewards = { Evidence("bank_letter", "ExampleBank welcome letter",
                "\"Our only website is <b>examplebank.example</b>. We never send links by text and never ask you to update your details by message.\"") },
            hints = Hints("Important letters get filed up high.", "Slide out the box on the top shelf."),
        });
        Add(s, new PuzzleElement
        {
            id = "family_photo", kind = PuzzleElementKind.Clue, displayName = "family photo",
            flavourText = "A photo on your desk: your family at Mom's birthday. Your cousin Migs is waving at the camera.",
            rewards = { Evidence("family_photo", "Family photo",
                "Your cousin Migs at Mom's birthday. His number is saved in your phone as <b>Migs</b>, so you can always call him to check.") },
        });

        s.secrets.Add(new CodeSecret
        {
            id = "locker_pin", displayName = "Locker code", randomizePerAttempt = true, length = 6, charset = "123456789",
            fragments = { new CodeFragment { index = -1, elementId = "badge_reader", text = "Code texted to your phone: <b>{secret:locker_pin}</b>" } },
        });

        Gate(s, "CC2", "Your phone rings: \"Bank Fraud Department\".", Cond(PuzzleConditionType.ElementOpened, "mfa_locker"));
        Gate(s, "M04", "", Cond(PuzzleConditionType.ElementOpened, "family_photo"));
        Gate(s, "M08", "Your phone buzzes: a text from \"ExampleBank\".", Cond(PuzzleConditionType.ElementOpened, "shelf_box"));

        Objective(s, "find_badge", "Find your staff badge.", new[] { "archive_box" }, Cond(PuzzleConditionType.HasItem, "staff_badge"));
        Objective(s, "scan_badge", "Scan your badge at the locker to get a one-time code.", new[] { "badge_reader" }, Cond(PuzzleConditionType.ElementOpened, "badge_reader"));
        Objective(s, "open_locker", "Open the two-factor locker with the code.", new[] { "mfa_locker" }, Cond(PuzzleConditionType.ElementOpened, "mfa_locker"));
        Objective(s, "personal", "Check the box on the top shelf and the photo on your desk.", new[] { "shelf_box", "family_photo" },
            Cond(PuzzleConditionType.ElementOpened, "shelf_box"), Cond(PuzzleConditionType.ElementOpened, "family_photo"));

        Cite(s, "M08", "bank_letter", "ExampleBank's only website is examplebank.example and it never sends links by text. This link is examplebank-ph.example.");
        Cite(s, "CC2", "otp_sms", "Real codes come with a warning: no one will ever ask for them. A caller asking for your code is a scammer, whatever name they use.");
        Cite(s, "M04", "family_photo", "Migs's real number is saved in your phone. Call that number to check before sending money.");
    }

    // ------------------------------------------------------------------ Level 4: forensics lab
    // Questions: CC3 (email, arrives on its own), M10 (USB in the analysis laptop), M09 (voicemail).
    // Redesign (2026-12-01): "follow procedure, then cross-check". The chain of custody stays (stamp, form, locker,
    // sandbox laptop); the voicemail extension hunt is gone: the lab phone's voicemail light blinks, and the staff
    // directory is used to check who really called. Each piece of evidence backs up one message.

    static void Level4(RoomPuzzleSet s)
    {
        s.levelId = "level_4";
        s.summary = "Handle seized evidence by the book (stamp, custody form, locker, sandbox laptop), then check an urgent voicemail against the staff directory.";
        s.introTip = "Evidence is handled by the book here: stamp the custody form, then open the evidence locker. The lab phone has a voicemail waiting. Search the lab (E).";
        s.hints = new PuzzleHintTuning { subtleSeconds = 40f, nudgeSeconds = 80f, allowSkip = true, skipAfterSeconds = 45f };

        Item(s, "stamp", "evidence stamp", "\"RECEIVED - FORENSICS LAB\".");
        Item(s, "stamped_form", "stamped custody form", "Signed and stamped. The evidence locker accepts it.");
        Item(s, "usb_drive", "seized USB drive", "Never plug evidence into your own computer.");

        Add(s, Look("equipment_rack", "equipment rack", "Imaging drives, labelled and sealed."));
        Add(s, new PuzzleElement
        {
            id = "evidence_stamp", kind = PuzzleElementKind.Pickup, displayName = "evidence stamp",
            rewards = { Give("stamp") },
        });
        Add(s, new PuzzleElement
        {
            id = "custody_form", kind = PuzzleElementKind.Pickup, displayName = "custody form", prompt = "Stamp the custody form",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "stamp", consumeItem = true },
            rewards = { Give("stamped_form"), Note("custody", "Chain of custody", "Evidence is logged (who, when, where) before anyone opens it.") },
            hints = Hints("Paperwork first.", "Pick up the stamp on the workbench, then stamp the custody form on the light table."),
        });
        Add(s, new PuzzleElement
        {
            id = "evidence_locker", kind = PuzzleElementKind.Container, displayName = "evidence locker",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "stamped_form", consumeItem = true },
            rewards =
            {
                Give("usb_drive"),
                Evidence("seized_items", "Seized USB drive",
                    "Found on a student treasurer's desk with a sticky note: <b>\"Grades file from the professor?\"</b>\nNobody knows who left it, and no professor sent it."),
            },
            hints = Hints("Lockers only open with the right paperwork.", "Hand the stamped custody form to the middle evidence locker."),
        });
        Add(s, new PuzzleElement
        {
            id = "sandbox_laptop", kind = PuzzleElementKind.Device, displayName = "analysis laptop", prompt = "Plug the USB into the analysis laptop",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "usb_drive", consumeItem = true },
            flavourText = "The offline analysis laptop opens the drive safely. One file stands out: <b>Grades_Final.docm</b>.",
            hints = Hints("Evidence is opened on a safe, separate machine.", "Use the analysis laptop on the workbench with the USB from the locker."),
        });
        // The voicemail and the directory are read together: who called, and who the dean really is.
        Add(s, new PuzzleElement
        {
            id = "lab_phone", kind = PuzzleElementKind.Device, displayName = "lab desk phone", prompt = "Play the voicemail (light blinking)",
            rewards =
            {
                Evidence("voicemail", "Voicemail transcript",
                    "\"Hi, help desk here. A caller said he was <b>Dean Reyes</b> and needed his password reset in five minutes, " +
                    "sent to <b>deanreyes.personal@freemail.example</b>. He was in a hurry. Please follow up.\""),
            },
            hints = Hints("A red light means a message is waiting.", "Play the voicemail on the lab desk phone (light table)."),
        });
        Add(s, new PuzzleElement
        {
            id = "staff_directory", kind = PuzzleElementKind.Clue, displayName = "staff directory",
            flavourText = "The printed staff directory by the door.",
            rewards = { Evidence("staff_directory", "Staff directory",
                "<b>Dean Reyes</b>   office ext. <b>2104</b>   reyes@uphs-school.example\n<b>IT Help Desk</b>   ext. 2000\n\n" +
                "Password resets go to the <b>school account only</b>.") },
            hints = Hints("Who is the dean, really?", "Read the staff directory by the door."),
        });
        Add(s, new PuzzleElement
        {
            id = "archive_cabinet", kind = PuzzleElementKind.Container, displayName = "records cabinet",
            rewards = { Evidence("card_records", "Card account records",
                "Your bank's real domain: <b>yourbank.example</b>.\nCard ending 4821: statements usually arrive in the second week of the month.\nThis month's spending: <b>₱3,215.40</b>.") },
            hints = Hints("Old records can prove what is real.", "Open the records cabinet."),
        });

        Gate(s, "M10", "The analysis laptop found a suspicious file.", Cond(PuzzleConditionType.ElementOpened, "sandbox_laptop"));
        Gate(s, "M09", "", Cond(PuzzleConditionType.ElementOpened, "lab_phone"), Cond(PuzzleConditionType.ElementOpened, "staff_directory"));
        Gate(s, "CC3", "A new email: your card statement.", Cond(PuzzleConditionType.ElementOpened, "archive_cabinet"));

        Objective(s, "records", "Check your card records in the records cabinet.", new[] { "archive_cabinet" }, Cond(PuzzleConditionType.ElementOpened, "archive_cabinet"));
        Objective(s, "custody", "Log the evidence: stamp the custody form.", new[] { "evidence_stamp", "custody_form" }, Cond(PuzzleConditionType.HasItem, "stamped_form"));
        Objective(s, "locker", "Open the evidence locker.", new[] { "evidence_locker" }, Cond(PuzzleConditionType.ElementOpened, "evidence_locker"));
        Objective(s, "usb", "Analyse the USB drive safely.", new[] { "sandbox_laptop" }, Cond(PuzzleConditionType.ElementOpened, "sandbox_laptop"));
        Objective(s, "voicemail", "Play the voicemail, then check the staff directory.", new[] { "lab_phone", "staff_directory" },
            Cond(PuzzleConditionType.ElementOpened, "lab_phone"), Cond(PuzzleConditionType.ElementOpened, "staff_directory"));

        Cite(s, "CC3", "card_records", "It comes from yourbank.example, arrives in the second week, and ₱3,215.40 matches what you spent.");
        Cite(s, "M10", "seized_items", "Nobody sent this file: it was found on a desk with a guess on a sticky note. An unexpected .docm that asks to enable content is a trap.");
        Cite(s, "M09", "staff_directory", "The real Dean Reyes is on ext. 2104 with a school email. Call that number back; resets go to the school account only.");
    }

    // ------------------------------------------------------------------ Level 5: MacLab (finale)
    // Questions: H07 (web page, arrives on its own), H09 (QR poster), GC3 (incident drop box).
    // Redesign (2026-12-01): "put the whole picture together, then respond". No code at all: the incident drop box
    // accepts the report once the three reports by the entrance are collected. The spare ID card under the QR sticker
    // stays. Each piece of evidence backs up one message.

    static void Level5(RoomPuzzleSet s)
    {
        s.levelId = "level_5";
        s.summary = "Finale: collect the three reports by the entrance (scholarship post, fake QR sticker, help-desk notes), file them in the incident drop box, then respond to a real loss.";
        s.introTip = "The campus network has been hit. Collect the three reports near the entrance, then file them in the incident drop box. Search with E.";
        s.hints = new PuzzleHintTuning { subtleSeconds = 45f, nudgeSeconds = 90f, allowSkip = true, skipAfterSeconds = 50f };

        Item(s, "id_card", "spare ID card", "A thin plastic card. Useful for lifting a sticker edge.");

        Add(s, Look("printer", "printer", "Out of paper. Someone printed 40 copies of a \"scholarship\" form."));
        Add(s, Look("lost_found", "lost-and-found box", "Umbrellas, a water bottle and one lonely glove."));
        Add(s, new PuzzleElement
        {
            id = "supply_cabinet", kind = PuzzleElementKind.Container, displayName = "supply cabinet",
            flavourText = "Printer paper and a spare plastic ID card.",
            rewards = { Give("id_card") },
            hints = Hints("Supplies can be tools.", "Open the supply cabinet by the entrance."),
        });
        // The three reports: each one backs up one message, and together they open the drop box.
        Add(s, new PuzzleElement
        {
            id = "notice_board", kind = PuzzleElementKind.Clue, displayName = "student notice board",
            flavourText = "A printout of a student-group post: \"Scholarship Grant 2027 - apply today!\" It uses the school logo.",
            rewards = { Evidence("scholarship_post", "Scholarship post",
                "A \"Scholarship Grant 2027\" form shared in a student group, with the school logo.\nThe Scholarship Office's notice beside it: <b>\"We never ask for your MPIN or a selfie with your ID.\"</b>") },
            hints = Hints("Notice boards hold more than notices.", "Read the student notice board by the entrance."),
        });
        Add(s, new PuzzleElement
        {
            id = "qr_poster", kind = PuzzleElementKind.Clue, displayName = "canteen QR poster", prompt = "Look closely at the QR code",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "id_card", consumeItem = true },
            flavourText = "You lift the edge with the ID card: the QR code is a <b>sticker</b> on top of the printed one.",
            rewards = { Evidence("qr_sticker", "QR sticker",
                "The canteen's \"Scan to pay with PayLite\" poster has a <b>QR sticker placed over the printed code</b>.\nThe canteen's real payment page is paylite.example.") },
            hints = Hints("Something about that QR code feels raised.", "Use the spare ID card from the supply cabinet to lift the QR code on the canteen poster."),
        });
        Add(s, new PuzzleElement
        {
            id = "records_cabinet", kind = PuzzleElementKind.Container, displayName = "records cabinet",
            rewards = { Evidence("helpdesk_notes", "Help-desk notes",
                "Several students reported fake \"GCash rewards\" pages on social media this week.\n" +
                "<b>If money is taken:</b> report it at once in the GCash app's Help Center, change your MPIN, and tell the school IT office.") },
            hints = Hints("IT keeps notes on every report.", "Open the records cabinet."),
        });
        Add(s, new PuzzleElement
        {
            id = "drop_box", kind = PuzzleElementKind.Container, displayName = "incident drop box", prompt = "File the three reports",
            requires =
            {
                Cond(PuzzleConditionType.ElementOpened, "notice_board"),
                Cond(PuzzleConditionType.ElementOpened, "qr_poster"),
                Cond(PuzzleConditionType.ElementOpened, "records_cabinet"),
            },
            requiresHint = "The drop box takes a complete report: the scholarship post, the QR sticker and the help-desk notes.",
            flavourText = "You file all three reports. The duty officer hands you a new case: a student just lost money.",
            rewards =
            {
                Evidence("incident_report", "Incident report",
                    "A student found money missing from their GCash account an hour after typing their MPIN on a \"rewards\" page."),
            },
            hints = Hints("A report needs all of its evidence.", "Collect the notice-board post, the QR sticker and the help-desk notes, then use the incident drop box."),
        });

        Gate(s, "H07", "", Cond(PuzzleConditionType.ElementOpened, "notice_board"));
        Gate(s, "H09", "", Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Gate(s, "GC3", "The incident report is in your evidence.", Cond(PuzzleConditionType.ElementOpened, "drop_box"));

        Objective(s, "entrance", "Collect the reports by the entrance.", new[] { "notice_board", "supply_cabinet", "records_cabinet" },
            Cond(PuzzleConditionType.ElementOpened, "notice_board"), Cond(PuzzleConditionType.HasItem, "id_card"), Cond(PuzzleConditionType.ElementOpened, "records_cabinet"));
        Objective(s, "qr", "Check the canteen QR poster.", new[] { "qr_poster" }, Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Objective(s, "dropbox", "File the three reports in the incident drop box.", new[] { "drop_box" }, Cond(PuzzleConditionType.ElementOpened, "drop_box"));

        Cite(s, "H07", "scholarship_post", "The real Scholarship Office never asks for your MPIN or a selfie with your ID.");
        Cite(s, "H09", "qr_sticker", "The QR code is a sticker over the real one, so it leads to a fake payment page.");
        Cite(s, "GC3", "helpdesk_notes", "Report it at once in the GCash app's Help Center and change your MPIN.");
    }

    // ------------------------------------------------------------------ helpers

    static void Add(RoomPuzzleSet s, PuzzleElement e) => s.elements.Add(e);
    static void Cite(RoomPuzzleSet s, string questionId, string evidenceKey, string why) =>
        s.citations.Add(new EvidenceCitation { questionId = questionId, evidenceKey = evidenceKey, why = why });
    static void Item(RoomPuzzleSet s, string id, string name, string desc) => s.items.Add(new PuzzleItem { id = id, displayName = name, description = desc });

    static PuzzleElement Look(string id, string name, string text) =>
        new PuzzleElement { id = id, kind = PuzzleElementKind.Look, displayName = name, flavourText = text };

    static string[] Hints(string nudge, string explicitHint) => new[] { "", nudge, explicitHint };

    static PuzzleCondition Cond(PuzzleConditionType t, string id) => new PuzzleCondition(t, id);
    static PuzzleReward Give(string item) => new PuzzleReward { type = PuzzleRewardType.GiveItem, id = item };
    static PuzzleReward Flag(string flag) => new PuzzleReward { type = PuzzleRewardType.SetFlag, id = flag };
    static PuzzleReward Note(string key, string title, string body) => new PuzzleReward { type = PuzzleRewardType.NoteText, id = key, title = title, body = body };
    static PuzzleReward Evidence(string key, string title, string body) => new PuzzleReward { type = PuzzleRewardType.AddEvidence, id = key, title = title, body = body };

    static void Gate(RoomPuzzleSet s, string questionId, string note, params PuzzleCondition[] conds) =>
        s.gates.Add(new QuestionGate { questionId = questionId, requires = new List<PuzzleCondition>(conds), arrivalNote = note, arrival = GateArrival.Immediate });

    static void Objective(RoomPuzzleSet s, string id, string text, string[] focus, params PuzzleCondition[] done) =>
        s.objectives.Add(new PuzzleObjective { id = id, text = text, focusElements = focus, completeWhen = new List<PuzzleCondition>(done) });
}
#endif
