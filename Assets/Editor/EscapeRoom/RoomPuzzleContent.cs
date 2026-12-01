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
        Gate(s, "L01", "The computer is unlocked. A new email is waiting.", Cond(PuzzleConditionType.Flag, "computer_unlocked"));

        Objective(s, "search", "Search your room for evidence about your week.", new[] { "bedside_drawer", "coat_rack" },
            Cond(PuzzleConditionType.ElementOpened, "bedside_drawer"), Cond(PuzzleConditionType.ElementOpened, "coat_rack"));
        Objective(s, "unlock_computer", "Find the PIN and unlock your computer.", new[] { "bedroom_photo", "home_computer" }, Cond(PuzzleConditionType.Flag, "computer_unlocked"));

        Cite(s, "E02", "orders", "You ordered nothing this month, so there is no parcel to deliver.");
        Cite(s, "L01", "library_slip", "You reserved a book on Monday, so a \"your book is ready\" email is expected.");
    }

    // ------------------------------------------------------------------ Level 2: the office (covering for Dana)
    // Questions: GC1 (phone, arrives on its own), E09 and M01 (on Dana's computer).

    static void Level2(RoomPuzzleSet s)
    {
        s.levelId = "level_2";
        s.summary = "Dana is out sick. Search Dana's desk area for evidence, open the filing cabinet, and work out Dana's weak password.";
        s.introTip = "You're covering for Dana, who is out sick. Dana's computer is locked. Search the office for evidence (E), and check your Notebook (N).";
        s.hints = new PuzzleHintTuning { subtleSeconds = 35f, nudgeSeconds = 70f, allowSkip = true, skipAfterSeconds = 40f };

        Item(s, "cabinet_key", "filing-cabinet key", "Tagged \"Cabinet 2\".");

        Add(s, Look("wall_clock", "wall clock", "9:40. Dana usually starts at 8:00."));
        Add(s, Look("bookshelf", "shelf", "Binders: \"Security Awareness\", \"Privacy Basics\", \"Incident Reports\"."));
        Add(s, new PuzzleElement
        {
            id = "dana_jacket", kind = PuzzleElementKind.Container, displayName = "Dana's jacket", prompt = "Check the jacket pockets",
            flavourText = "Dana left a jacket on the coat stand. In the pocket: a small key tagged \"Cabinet 2\".",
            rewards = { Give("cabinet_key") },
            hints = Hints("People leave things in their pockets.", "Check the pockets of Dana's jacket on the coat stand."),
        });
        Add(s, new PuzzleElement
        {
            id = "filing_cabinet", kind = PuzzleElementKind.Container, displayName = "filing cabinet",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Key, itemId = "cabinet_key", consumeItem = true },
            rewards =
            {
                Evidence("ticket_log", "IT help-desk log",
                    "<b>09:14</b>   You asked NovaCloud for a password reset (\"Forgot password\").\n" +
                    "<b>09:20</b>   Dana's account: 3 failed sign-ins from an unknown device.\n\n" +
                    "Trusted domain for NovaCloud: <b>novacloud.example</b>"),
                Flag("ticket_log_read"),
            },
            hints = Hints("A tagged key belongs to a numbered cabinet.", "Use the key from Dana's jacket on the middle filing cabinet (east wall)."),
        });
        Add(s, new PuzzleElement
        {
            id = "cat_photo", kind = PuzzleElementKind.Clue, displayName = "photo on Dana's desk",
            flavourText = "A grey cat in a box. The frame says <b>\"Mochi\"</b>.",
        });
        Add(s, new PuzzleElement
        {
            id = "wall_calendar", kind = PuzzleElementKind.Clue, displayName = "wall calendar",
            flavourText = "Dana circled a date: <b>\"Mochi's adoption day - 2019!\"</b>",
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
        // Evidence only (no lock): more things to find around the office.
        Add(s, new PuzzleElement
        {
            id = "printer_cabinet", kind = PuzzleElementKind.Clue, displayName = "printer tray",
            flavourText = "The last printout is an office notice: \"Dana is out sick today. Please check Dana's desk for anything urgent.\"",
            rewards = { Evidence("office_notice", "Office notice", "Dana is out sick today. You are covering Dana's desk and messages.") },
        });
        Add(s, new PuzzleElement
        {
            id = "waste_bin", kind = PuzzleElementKind.Clue, displayName = "bin", prompt = "Look in the bin",
            flavourText = "A torn mall raffle form. Dana stopped filling it in halfway and threw it away.",
            rewards = { Evidence("raffle_form", "Torn raffle form", "A mall raffle form. Dana stopped halfway through and tore it up.") },
        });
        Add(s, new PuzzleElement
        {
            id = "comms_desk", kind = PuzzleElementKind.Clue, displayName = "your to-do list", prompt = "Read the to-do list on the side desk",
            flavourText = "Your own to-do list: \"DONE: GCash ID verification (in the app, last year).  DONE: NovaCloud password reset request (this morning).\"",
            rewards = { Evidence("todo", "Your to-do list", "GCash ID verification: done in the app last year.\nNovaCloud password: reset requested this morning.") },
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

        Gate(s, "E09", "Dana's computer is unlocked. Something is happening on the screen.", Cond(PuzzleConditionType.Flag, "computer_unlocked"));
        Gate(s, "M01", "", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.Flag, "ticket_log_read"));

        Objective(s, "find_key", "Find the key to Dana's filing cabinet.", new[] { "dana_jacket" }, Cond(PuzzleConditionType.HasItem, "cabinet_key"));
        Objective(s, "open_cabinet", "Open the filing cabinet.", new[] { "filing_cabinet" }, Cond(PuzzleConditionType.ElementOpened, "filing_cabinet"));
        Objective(s, "unlock_computer", "Work out Dana's password from the desk.", new[] { "cat_photo", "wall_calendar", "dana_computer" }, Cond(PuzzleConditionType.Flag, "computer_unlocked"));
    }

    // ------------------------------------------------------------------ Level 3: cyber-ops room
    // Questions: M08 (phone, arrives on its own), CC2 (behind the two-factor locker), M04 (family photo).

    static void Level3(RoomPuzzleSet s)
    {
        s.levelId = "level_3";
        s.summary = "A two-factor locker needs your badge (something you have) and a 3-digit PIN from three places by the door (something you know).";
        s.introTip = "Strange calls have been coming in. The two-factor locker holds the call log. Find your badge and the 3 digits hidden on the south wall (E). N = Notebook.";
        s.hints = new PuzzleHintTuning { subtleSeconds = 40f, nudgeSeconds = 80f, allowSkip = true, skipAfterSeconds = 45f };

        Item(s, "staff_badge", "staff badge", "Your OPS-WS3 badge: something you HAVE.");

        Add(s, Look("server_rack", "server rack", "Humming quietly. Every light is green."));
        Add(s, new PuzzleElement
        {
            id = "archive_box", kind = PuzzleElementKind.Container, displayName = "archive box",
            flavourText = "Old reports... and your new staff badge, still in its sleeve.",
            rewards = { Give("staff_badge") },
            hints = Hints("New staff badges get left in boxes.", "Open the archive boxes in the south-west corner."),
        });
        Add(s, new PuzzleElement
        {
            id = "awareness_poster", kind = PuzzleElementKind.Clue, displayName = "awareness poster", prompt = "Lift the poster's corner",
            flavourText = "Pencilled behind the poster: <b>\"1st digit: {secret:locker_pin:0}\"</b>.",
            hints = Hints("Someone hid digits on the south wall.", "Lift the corner of the awareness poster by the door."),
        });
        Add(s, new PuzzleElement
        {
            id = "coffee_cabinet", kind = PuzzleElementKind.Clue, displayName = "coffee cabinet",
            flavourText = "Under the mugs, a sticky note: <b>\"2nd digit: {secret:locker_pin:1}\"</b>.",
            hints = Hints("Check where people take their breaks.", "Look inside the coffee cabinet on the south wall."),
        });
        Add(s, new PuzzleElement
        {
            id = "wall_clock", kind = PuzzleElementKind.Clue, displayName = "wall clock", prompt = "Look behind the clock",
            flavourText = "Written on the back of the clock: <b>\"3rd digit: {secret:locker_pin:2}\"</b>.",
            hints = Hints("Time to look at the clock.", "Look behind the wall clock above the poster."),
        });
        Add(s, new PuzzleElement
        {
            id = "mfa_locker", kind = PuzzleElementKind.Container, displayName = "two-factor locker",
            requires = { Cond(PuzzleConditionType.HasItem, "staff_badge") },
            requiresHint = "The badge reader is waiting. You need a staff badge first (something you HAVE).",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "locker_pin" },
            rewards =
            {
                Evidence("call_log", "Front desk call log",
                    "<b>10:02</b>   Caller said: \"Bank Fraud Department.\" Asked staff for \"the code sent to your phone\".\n" +
                    "<b>10:15</b>   Same caller again. Knew staff members' full names.\n<b>10:16</b>   Staff told to report these calls."),
                Evidence("signin_alert", "Sign-in alert printout",
                    "<b>03:12</b>   New sign-in to a staff account from an unknown device.\n<b>03:13</b>   Password accepted.\n<b>03:14</b>   Session ended by IT for review."),
            },
            hints = Hints("Two checks: something you have and something you know.", "Scan your badge, then enter the 3 digits from the poster, coffee cabinet and clock, in order."),
        });
        // Evidence only (no lock).
        Add(s, new PuzzleElement
        {
            id = "shelf_box", kind = PuzzleElementKind.Clue, displayName = "box on the top shelf",
            flavourText = "A binder label inside: \"Bank text messages - forwarded by staff this week: 4\".",
            rewards = { Evidence("forwarded_texts", "Forwarded texts", "Staff forwarded 4 bank text messages to the security team this week.") },
        });
        Add(s, new PuzzleElement
        {
            id = "network_cabinet", kind = PuzzleElementKind.Container, displayName = "network cabinet",
            rewards = { Evidence("wifi_labels", "Wi-Fi access point labels", "Two cafe access points were seized for analysis:\n<b>Kape_FreeWiFi</b> and <b>Kape_Free_WiFi</b>.") },
        });
        Add(s, new PuzzleElement
        {
            id = "family_photo", kind = PuzzleElementKind.Clue, displayName = "family photo",
            flavourText = "A photo on your desk: your family at Mom's birthday. Your cousin Migs is waving at the camera.",
        });

        s.secrets.Add(new CodeSecret
        {
            id = "locker_pin", displayName = "Locker PIN", randomizePerAttempt = true, length = 3, charset = "123456789",
            fragments =
            {
                new CodeFragment { index = 0, elementId = "awareness_poster" },
                new CodeFragment { index = 1, elementId = "coffee_cabinet" },
                new CodeFragment { index = 2, elementId = "wall_clock" },
            },
        });

        Gate(s, "CC2", "The call log is in your evidence.", Cond(PuzzleConditionType.ElementOpened, "mfa_locker"));
        Gate(s, "M04", "", Cond(PuzzleConditionType.ElementOpened, "family_photo"));

        Objective(s, "find_badge", "Find your staff badge.", new[] { "archive_box" }, Cond(PuzzleConditionType.HasItem, "staff_badge"));
        Objective(s, "find_digits", "Find the 3 digits of the locker PIN (south wall).", new[] { "awareness_poster", "coffee_cabinet", "wall_clock" },
            Cond(PuzzleConditionType.ElementOpened, "awareness_poster"), Cond(PuzzleConditionType.ElementOpened, "coffee_cabinet"),
            Cond(PuzzleConditionType.ElementOpened, "wall_clock"));
        Objective(s, "open_locker", "Open the two-factor locker.", new[] { "mfa_locker" }, Cond(PuzzleConditionType.ElementOpened, "mfa_locker"));
    }

    // ------------------------------------------------------------------ Level 4: forensics lab
    // Questions: CC3 (email, arrives on its own), M10 (USB in the analysis laptop), M09 (voicemail).

    static void Level4(RoomPuzzleSet s)
    {
        s.levelId = "level_4";
        s.summary = "Handle evidence properly (stamp the custody form, open the locker), analyse a USB safely, and play a voicemail.";
        s.introTip = "Evidence has to be handled properly here: stamp the custody form first, then open the evidence locker. E to search, N for your Notebook.";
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
                Evidence("seized_items", "Seized items", "A USB drive found on a student treasurer's desk, with a note: \"Grades file from the professor?\""),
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
        // Evidence only (no lock).
        Add(s, new PuzzleElement
        {
            id = "archive_cabinet", kind = PuzzleElementKind.Container, displayName = "records cabinet",
            rewards = { Evidence("card_records", "Card account records", "Your bank's real domain: <b>yourbank.example</b>.\nCard ending 4821: statements usually arrive in the second week of the month.") },
        });
        Add(s, new PuzzleElement
        {
            id = "staff_directory", kind = PuzzleElementKind.Clue, displayName = "staff directory",
            flavourText = "Lab phone extensions. Next to \"Voicemail\" someone wrote: <b>ext. {secret:voicemail_ext}</b>.",
            hints = Hints("Phones need a number.", "Read the staff directory by the door."),
        });
        Add(s, new PuzzleElement
        {
            id = "lab_phone", kind = PuzzleElementKind.Device, displayName = "lab desk phone",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "voicemail_ext" },
            rewards =
            {
                Evidence("voicemail", "Voicemail transcript",
                    "\"Hi, this is the help desk. A caller said he was Dean Reyes and needed his password reset in five minutes. He was in a hurry. Please follow up.\""),
            },
            hints = Hints("A voicemail is waiting on the lab phone.", "Dial the voicemail extension from the staff directory on the lab phone (light table)."),
        });

        s.secrets.Add(new CodeSecret
        {
            id = "voicemail_ext", displayName = "Voicemail extension", randomizePerAttempt = true, length = 3, charset = "123456789",
            fragments = { new CodeFragment { index = -1, elementId = "staff_directory", text = "Voicemail extension: <b>{secret:voicemail_ext}</b>" } },
        });

        Gate(s, "M10", "The analysis laptop found a suspicious file.", Cond(PuzzleConditionType.ElementOpened, "sandbox_laptop"));
        Gate(s, "M09", "", Cond(PuzzleConditionType.ElementOpened, "lab_phone"));

        Objective(s, "custody", "Log the evidence: stamp the custody form.", new[] { "evidence_stamp", "custody_form" }, Cond(PuzzleConditionType.HasItem, "stamped_form"));
        Objective(s, "locker", "Open the evidence locker.", new[] { "evidence_locker" }, Cond(PuzzleConditionType.ElementOpened, "evidence_locker"));
        Objective(s, "usb", "Analyse the USB drive safely.", new[] { "sandbox_laptop" }, Cond(PuzzleConditionType.ElementOpened, "sandbox_laptop"));
        Objective(s, "voicemail", "Play the voicemail on the lab phone.", new[] { "staff_directory", "lab_phone" }, Cond(PuzzleConditionType.ElementOpened, "lab_phone"));
    }

    // ------------------------------------------------------------------ Level 5: MacLab (finale)
    // Questions: H07 (web page, arrives on its own), H09 (QR poster), GC3 (incident drop box).

    static void Level5(RoomPuzzleSet s)
    {
        s.levelId = "level_5";
        s.summary = "Finale: collect evidence by the entrance (fake QR sticker, scholarship post, lost-and-found); their 3 digits open the incident drop box.";
        s.introTip = "The campus network has been hit. Evidence near the entrance carries the 3 digits of the incident drop-box PIN. N = Notebook.";
        s.hints = new PuzzleHintTuning { subtleSeconds = 45f, nudgeSeconds = 90f, allowSkip = true, skipAfterSeconds = 50f };

        Item(s, "id_card", "spare ID card", "A thin plastic card. Useful for lifting a sticker edge.");

        Add(s, Look("printer", "printer", "Out of paper. Someone printed 40 copies of a \"scholarship\" form."));
        Add(s, new PuzzleElement
        {
            id = "lost_found", kind = PuzzleElementKind.Container, displayName = "lost-and-found box",
            flavourText = "Umbrellas, a water bottle... Taped inside the lid: <b>\"3rd digit: {secret:dropbox_pin:2}\"</b>.",
            hints = Hints("Lost things end up near the door.", "Open the lost-and-found box by the entrance."),
        });
        Add(s, new PuzzleElement
        {
            id = "supply_cabinet", kind = PuzzleElementKind.Container, displayName = "supply cabinet",
            flavourText = "Printer paper and a spare plastic ID card.",
            rewards = { Give("id_card") },
        });
        Add(s, new PuzzleElement
        {
            id = "qr_poster", kind = PuzzleElementKind.Clue, displayName = "canteen QR poster", prompt = "Look closely at the QR code",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "id_card", consumeItem = true },
            flavourText = "You lift the edge with the ID card: the QR code is a <b>sticker</b> on top of the printed one. Under it, in marker: <b>\"1st digit: {secret:dropbox_pin:0}\"</b>.",
            rewards = { Evidence("qr_sticker", "QR sticker", "The canteen's \"Scan to pay with PayLite\" poster has a QR sticker placed over the printed code.") },
            hints = Hints("Something about that QR code feels raised.", "Use the spare ID card from the supply cabinet to lift the QR code on the canteen poster."),
        });
        Add(s, new PuzzleElement
        {
            id = "notice_board", kind = PuzzleElementKind.Clue, displayName = "student notice board",
            flavourText = "A printout of a student-group post: \"Scholarship Grant 2027 - apply today!\" It uses the school logo. Pencilled in the corner: <b>\"2nd digit: {secret:dropbox_pin:1}\"</b>.",
            rewards = { Evidence("scholarship_post", "Scholarship post", "A \"Scholarship Grant 2027\" form shared in a student group, with the school logo.") },
            hints = Hints("Notice boards hold more than notices.", "Read the student notice board by the entrance."),
        });
        // Evidence only (no lock).
        Add(s, new PuzzleElement
        {
            id = "records_cabinet", kind = PuzzleElementKind.Container, displayName = "records cabinet",
            rewards = { Evidence("helpdesk_notes", "Help-desk notes", "Several students reported \"GCash rewards\" pages shared on social media this week.") },
        });
        Add(s, new PuzzleElement
        {
            id = "drop_box", kind = PuzzleElementKind.Container, displayName = "incident drop box",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "dropbox_pin" },
            rewards =
            {
                Evidence("incident_report", "Incident report",
                    "A student found money missing from their GCash account an hour after typing their MPIN on a \"rewards\" page."),
            },
            hints = Hints("Every piece of evidence by the entrance carried a digit.", "Enter the digits from the QR poster, notice board and lost-and-found box, in order (1st to 3rd)."),
        });

        s.secrets.Add(new CodeSecret
        {
            id = "dropbox_pin", displayName = "Drop-box PIN", randomizePerAttempt = true, length = 3, charset = "123456789",
            fragments =
            {
                new CodeFragment { index = 0, elementId = "qr_poster" },
                new CodeFragment { index = 1, elementId = "notice_board" },
                new CodeFragment { index = 2, elementId = "lost_found" },
            },
        });

        Gate(s, "H09", "", Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Gate(s, "GC3", "The incident report is in your evidence.", Cond(PuzzleConditionType.ElementOpened, "drop_box"));

        Objective(s, "entrance", "Search the area by the entrance.", new[] { "supply_cabinet", "notice_board", "lost_found" },
            Cond(PuzzleConditionType.HasItem, "id_card"), Cond(PuzzleConditionType.ElementOpened, "notice_board"), Cond(PuzzleConditionType.ElementOpened, "lost_found"));
        Objective(s, "qr", "Check the canteen QR poster.", new[] { "qr_poster" }, Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Objective(s, "dropbox", "Open the incident drop box with the 3 digits.", new[] { "drop_box" }, Cond(PuzzleConditionType.ElementOpened, "drop_box"));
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
