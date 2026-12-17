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
        // 2026-12-17: rooms 2-4 have an investigation board (Level 5 defines its own, with the finale step; Level 1 files at its station).
        if (level >= 2 && level <= 4)
            Add(s, new PuzzleElement { id = "case_board", kind = PuzzleElementKind.Look, displayName = "investigation board", flavourText = "Every record you find is pinned here." });
        s.consequence = Consequence(level);   // what a trusted scam leaves in the room (2026-12-17, plan C3)
        s.caseReport = CaseReportContent.For(level);   // the report that closes the room (2026-12-16)
    }

    // ------------------------------------------------------------------ Level 1: home office (tutorial)
    // Questions: 3 Easy drawn per attempt: the guided B23 first, then slot1 (drawer) and slot2 (computer PIN).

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
            id = "coat_rack", examine = true, kind = PuzzleElementKind.Clue, displayName = "jacket on the coat rack", prompt = "Check the jacket pocket",
            flavourText = "In your school jacket pocket: a flyer you took from the IT Services office this week.",
            rewards = { Evidence("it_flyer", "IT Services flyer",
                "IT SERVICES - December notices (picked up at the IT office, Room 105):\n" +
                "Student portal maintenance: <b>Saturday, 8:00-10:00 AM</b>.\nQuestions? Visit Room 105 or call local 1050.") },
            hints = Hints("Your jacket might say where you went this week.", "Check the pocket of the jacket on the coat rack."),
        });
        Add(s, new PuzzleElement
        {
            id = "bedside_drawer", isKey = true, kind = PuzzleElementKind.Container, displayName = "drawer cabinet",
            flavourText = "Chargers, a torch, a printout of your money records... and a sticky note about your new PIN.",
            rewards =
            {
                Note("sticky_note", "Sticky note", "\"New computer PIN: I wrote it on the back of the bedroom photo.\""),
                Evidence("money_records", "Your money records",
                    "<b>GCash, this week</b> (printed from the app):\n" +
                    "Dec 3, 10:42 AM   Sent <b>PHP 350.00 to M. SANTOS</b> (class shirt)   Ref. 9021 5567 8812\n" +
                    "Money received: <b>none</b>\n\n" +
                    "<b>Credit card ending 4821</b>: last purchase PHP 540.00 at the school canteen."),
            },
            hints = Hints("Drawers often hold more than pens.", "Open the drawer cabinet next to your desk."),
        });
        Add(s, new PuzzleElement
        {
            id = "bedroom_photo", examine = true, kind = PuzzleElementKind.Clue, displayName = "bedroom photo", prompt = "Take down the photo",
            flavourText = "Last year's clean-up at the park. Everyone is holding a trash bag and grinning.",
            backText = "Taped to the back, in your handwriting:\n<b>Computer PIN {secret:computer_pin}</b>",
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

        // The upstairs computer (2026-12-16): your digital investigation station. After the paper records, you check
        // your real accounts there, opened from your own bookmark. It backs up the guided PinoyBank question (B23) and the
        // card alert, and it is where the case report is filed at the end (InvestigationStation).
        Add(s, new PuzzleElement
        {
            id = "study_computer", isKey = true, kind = PuzzleElementKind.Device, displayName = "upstairs computer", prompt = "Check your bank app",
            requires = { Cond(PuzzleConditionType.ElementOpened, "bedside_drawer") },
            requiresHint = "Find your money records first (the drawer cabinet downstairs), then compare them with your accounts here.",
            flavourText = "You open your bank app from your own bookmark, not from a link in a message. It matches your printed records.",
            rewards = { Evidence("bank_app", "Your bank app",
                "Opened from your own bookmark: <b>app.pinoybank.example</b>\n" +
                "Card ending <b>4821</b>   Last purchase: PHP 540.00, school canteen.   No other charges this month.\n\n" +
                "PinoyBank notice: <b>\"We never send links asking for your full card number, expiry date or CVV. " +
                "Check alerts here in the app, or call the number on the back of your card.\"</b>") },
            hints = Hints("Your accounts are online too.", "Use the computer upstairs to check your bank app."),
        });

        s.secrets.Add(new CodeSecret
        {
            id = "computer_pin", displayName = "Computer PIN", value = "0614", length = 4,
            fragments = { new CodeFragment { index = -1, elementId = "bedroom_photo", text = "PIN on the back of the bedroom photo: <b>{secret:computer_pin}</b>" } },
        });

        // Questions are drawn at random each attempt (LevelContentRecord.draw), so gates name slots: slot1 = the 1st
        // drawn question after the guided one, slot2 the 2nd. Each slot is pinned (question_scenes.json "slots") to the
        // questions its evidence backs up: slot1 = GC2 / B33 / CC1 (money records), slot2 = B13 / C03 / C06 (computer).
        Gate(s, Slot(1), "Something new just arrived. Check it.", Cond(PuzzleConditionType.ElementOpened, "bedside_drawer"));
        Gate(s, Slot(2), "The computer is unlocked. Something new is waiting.", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.ElementOpened, "coat_rack"));

        // Cite your evidence: shown after answering (the records never say which message is fake).
        Cite(s, "GC2", "money_records", "Your GCash history shows no PHP 2,500 coming in, so there is nothing to send back.", "Money received this week: <b>none</b>. Your only GCash transfer was PHP 350 to M. SANTOS on Dec 3.");
        Cite(s, "B33", "money_records", "You really sent PHP 350 to M. Santos on Dec 3 at 10:42: the receipt matches your own record.", "Dec 3, 10:42 AM: sent <b>PHP 350.00 to M. SANTOS</b>, Ref. 9021 5567 8812 (class shirt).");
        Cite(s, "CC1", "money_records", "Your last card purchase was PHP 540 at the canteen. Check a charge you don't know with the number on the back of your card, not a link.", "Card ending 4821: last purchase <b>PHP 540.00 at the school canteen</b>.");
        Cite(s, "B13", "it_flyer", "The IT office's own flyer lists the same Saturday maintenance, and the notice asks you for nothing.", "IT Services flyer: portal maintenance <b>Saturday, 8:00-10:00 AM</b>. Questions: Room 105 or local 1050.");

        Objective(s, "search", "Search your room for evidence about your week.", new[] { "bedside_drawer", "coat_rack" },
            Cond(PuzzleConditionType.ElementOpened, "bedside_drawer"), Cond(PuzzleConditionType.ElementOpened, "coat_rack"));
        Objective(s, "unlock_computer", "Find the PIN and unlock your computer.", new[] { "bedroom_photo", "home_computer" }, Cond(PuzzleConditionType.Flag, "computer_unlocked"));
        Objective(s, "bank_app", "Check your bank app on the upstairs computer.", new[] { "study_computer" }, Cond(PuzzleConditionType.ElementOpened, "study_computer"));

    }

    // ------------------------------------------------------------------ Level 2: the office (covering for Dana)
    // Questions: 3 Easy + 1 Medium drawn per attempt, in slots 1-4 (to-do list, computer, IT tickets, all desk work).
    // Redesign (2026-12-01): "read the desk like an attacker". No keys: the whole puzzle is guessing Dana's weak
    // password from what is on the desk. Three pieces of evidence, each one backs up one message.

    static void Level2(RoomPuzzleSet s)
    {
        s.levelId = "level_2";
        s.summary = "Dana is out sick. Guess Dana's weak password from what's on the desk, then judge what arrives. Each piece of evidence backs up one message.";
        s.introTip = "You're covering for Dana, who is out sick. Dana and IT approved this test: can you guess Dana's password? People often use what they love. Look around the desk (E).";
        s.hints = new PuzzleHintTuning { subtleSeconds = 35f, nudgeSeconds = 70f, allowSkip = true, skipAfterSeconds = 40f };

        Add(s, Look("wall_clock", "wall clock", "9:40. Dana usually starts at 8:00."));
        Add(s, Look("bookshelf", "shelf", "Binders: \"Security Awareness\", \"Privacy Basics\", \"Incident Reports\"."));
        Add(s, Look("waste_bin", "bin", "A torn mall raffle form. Dana stopped filling it in halfway and threw it away."));
        Add(s, new PuzzleElement
        {
            id = "cat_photo", examine = true, kind = PuzzleElementKind.Clue, displayName = "photo on Dana's desk",
            flavourText = "A grey cat in a box. The frame says <b>\"Mochi\"</b>.",
            backText = "\"Mochi, day one at home!\"",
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
            id = "dana_computer", isKey = true, kind = PuzzleElementKind.Device, displayName = "Dana's computer",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Password, secretId = "dana_password", lockoutAfter = 3, lockoutSeconds = 20f },
            flavourText = "It worked. A pet's name plus a year is easy to guess for anyone who sees the desk.",
            rewards =
            {
                Flag("computer_unlocked"),
                Evidence("dana_pw", "Dana's password",
                    "Dana's password was <b>Mochi2019</b>: the cat's name on the desk photo plus the year on the wall calendar.\n" +
                    "You guessed it from the desk in a few minutes. Dana's computer also signs in to an <b>administrator</b> account."),
            },
            hints = Hints("People often use a pet's name and a year.", "The cat's name is on the photo on the desk; the year is on the wall calendar. Type them together: name then year."),
        });
        // 2026-12-17: once unlocked, the computer's first job is Dana's sign-in log (a hosted step on the same machine).
        Add(s, new PuzzleElement
        {
            id = "dana_activity", isKey = true, kind = PuzzleElementKind.Device, displayName = "Dana's sign-in log", prompt = "Check Dana's sign-in activity",
            hostElement = "dana_computer",
            requires = { Cond(PuzzleConditionType.ElementOpened, "dana_computer") },
            requiresHint = "Unlock Dana's computer first.",
            lockSpec = new PuzzleLock
            {
                type = PuzzleLockType.Select, screenApp = "Account activity",
                instruction = "Dana works only on this office PC and has been home sick since yesterday afternoon. Flag every sign-in that was <b>not</b> Dana.",
                rows =
                {
                    Row("mon_in", "Mon 08:02   Signed in    OFFICE-PC-07 (this computer)", "Dana's usual device"),
                    Row("mon_out", "Mon 17:31   Signed out   OFFICE-PC-07", ""),
                    Row("tue_in", "Tue 08:05   Signed in    OFFICE-PC-07", "Dana went home sick at 13:00"),
                    Row("tue_night", "Tue 22:47   Signed in    Unknown Windows laptop", "", true, "Dana was at home, sick, and never uses a laptop for work."),
                    Row("wed_f1", "Wed 09:18   Sign-in FAILED   Unknown Android phone", "", true, "Not Dana's PC, and Dana is off today."),
                    Row("wed_f2", "Wed 09:19   Sign-in FAILED   Unknown Android phone", "", true, "Someone is guessing the password."),
                    Row("wed_f3", "Wed 09:20   Sign-in FAILED   Unknown Android phone", "", true, "No lockout stopped the guessing."),
                    Row("wed_you", "Wed 09:41   Signed in    OFFICE-PC-07", "That's you, at Dana's desk"),
                },
            },
            rewards =
            {
                Flag("activity_checked"),
                Evidence("sign_in_log", "Dana's sign-in log",
                    "<b>Tue 22:47</b>   Signed in from an <b>unknown Windows laptop</b> while Dana was home sick.\n" +
                    "<b>Wed 09:18-09:20</b>   3 failed sign-ins from an unknown Android phone.\n" +
                    "No lockout after wrong passwords. The account has <b>administrator</b> rights."),
            },
            hints = Hints("Who signs in from where?", "Dana only uses OFFICE-PC-07. Flag the sign-ins from other devices, including the late-night one."),
        });
        // Evidence: each one backs up one of the room's messages.
        Add(s, new PuzzleElement
        {
            id = "filing_cabinet", isKey = true, kind = PuzzleElementKind.Container, displayName = "filing cabinet",
            flavourText = "A folder marked \"IT tickets - today\".",
            rewards =
            {
                Evidence("ticket_log", "IT help-desk log",
                    "<b>09:05</b>   Student Mika: a caller \"from the Registrar\" said her enrollment would be cancelled unless she gave her portal password. She hung up.\n" +
                    "<b>09:20</b>   Dana's account: 3 failed sign-ins from an unknown device.\n" +
                    "<b>09:31</b>   Staff got an email \"Click here to view your updated class schedule\". The button showed portal.yourschool.edu.example, " +
                    "but it really led to <b>schedule-yourschool.example</b>.\n\n" +
                    "The school portal's real address: <b>portal.yourschool.edu.example</b>"),
                Flag("ticket_log_read"),
            },
            hints = Hints("IT keeps today's tickets close by.", "Open the middle filing cabinet on the east wall."),
        });
        Add(s, new PuzzleElement
        {
            id = "printer_cabinet", kind = PuzzleElementKind.Clue, displayName = "printer tray",
            flavourText = "The last printout is an IT bulletin pinned for all staff.",
            rewards = { Evidence("it_bulletin", "IT security bulletin",
                "From Monday, staff sign in with their password <b>and</b> a code from the <b>NovaAuth app</b> on their own phone.\n" +
                "Daily work (email, browsing) is done on a <b>normal staff account</b>. Admin accounts are only for installing approved software.\n" +
                "IT help desk: ext. 2000.") },
        });
        Add(s, new PuzzleElement
        {
            id = "comms_desk", examine = true, kind = PuzzleElementKind.Clue, displayName = "your to-do list", prompt = "Read the to-do list on the side desk",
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

        Gate(s, Slot(1), "Something new just arrived. Check it.", Cond(PuzzleConditionType.ElementOpened, "comms_desk"));
        Gate(s, Slot(2), "Dana's computer is unlocked. Something new is waiting.", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.ElementOpened, "printer_cabinet"));
        Gate(s, Slot(3), "", Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.Flag, "ticket_log_read"));
        Gate(s, Slot(4), "One more case is waiting.", Cond(PuzzleConditionType.Flag, "activity_checked"), Cond(PuzzleConditionType.Flag, "computer_unlocked"), Cond(PuzzleConditionType.Flag, "ticket_log_read"), Cond(PuzzleConditionType.ElementOpened, "comms_desk"), Cond(PuzzleConditionType.ElementOpened, "printer_cabinet"));

        // Slots pinned in question_scenes.json: slot1 = GC1 (to-do list), slot2 = B03 / B16 / B14 (Dana's password and
        // the IT bulletin), slot3 = B01 / B04 (the IT tickets). Slot 4 is any question left in the draw.
        Cite(s, "GC1", "todo", "You finished your GCash ID verification in the app last year, so \"incomplete verification\" is false.", "Your to-do list: GCash ID verification <b>done in the app last year</b>.");
        Cite(s, "B03", "dana_pw", "Mochi2019 was guessed from Dana's desk in minutes: a strong password is long, random and not about you.", "Dana's password was <b>Mochi2019</b>, worked out from a desk photo and a wall calendar.");
        Cite(s, "B16", "it_bulletin", "IT keeps admin accounts for installing software only: malware that gets in on a normal account can do far less.", "IT bulletin: daily work on a <b>normal staff account</b>; admin accounts only for installing approved software.");
        Cite(s, "B14", "it_bulletin", "The office moved to codes from an app on your own phone, which can't be redirected like an SMS.", "IT bulletin: sign-in needs the password <b>and</b> a code from the NovaAuth app on your own phone.");
        Cite(s, "B01", "ticket_log", "Mika's ticket: a \"Registrar\" caller used a threat to get a password. That is social engineering, not a school process.", "09:05 ticket: a caller \"from the Registrar\" said Mika's enrollment would be cancelled unless she gave her <b>portal password</b>.");
        Cite(s, "B04", "ticket_log", "The ticket shows a schedule button whose text and real address were different. Check where a link goes first.", "09:31 ticket: the button showed portal.yourschool.edu.example but led to <b>schedule-yourschool.example</b>.");

        Objective(s, "unlock_computer", "Guess Dana's password from the desk.", new[] { "cat_photo", "wall_calendar", "dana_computer" }, Cond(PuzzleConditionType.Flag, "computer_unlocked"));
        Objective(s, "activity", "Check Dana's sign-in activity on the computer.", new[] { "dana_computer" }, Cond(PuzzleConditionType.Flag, "activity_checked"));
        Objective(s, "desk_papers", "Read the printer tray and your to-do list.", new[] { "printer_cabinet", "comms_desk" },
            Cond(PuzzleConditionType.ElementOpened, "printer_cabinet"), Cond(PuzzleConditionType.ElementOpened, "comms_desk"));
        Objective(s, "tickets", "Check today's IT tickets in the filing cabinet.", new[] { "filing_cabinet" }, Cond(PuzzleConditionType.ElementOpened, "filing_cabinet"));

    }

    // ------------------------------------------------------------------ Level 3: cyber-ops room
    // Questions: 1 Easy + 3 Medium + 1 Hard drawn per attempt, in slots 1-5 (shelf box, photo, badge, locker, all).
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
        Add(s, Look("awareness_poster", "awareness poster", "\"STOP - CHECK - VERIFY. Think before you click.\""));
        Add(s, Look("coffee_cabinet", "coffee cabinet", "Mugs, instant coffee and a note: \"Wash your own cup!\""));
        Add(s, Look("wall_clock", "wall clock", "10:20. The calls started at 10:02."));
        Add(s, Look("network_cabinet", "network cabinet", "Patch cables and two seized cafe Wi-Fi routers, labelled for analysis."));
        Add(s, new PuzzleElement
        {
            id = "archive_box", isKey = true, kind = PuzzleElementKind.Container, displayName = "archive box",
            flavourText = "Old reports... and your new staff badge, still in its sleeve.",
            rewards = { Give("staff_badge") },
            hints = Hints("New staff badges get left in boxes.", "Open the archive boxes in the south-west corner."),
        });
        Add(s, new PuzzleElement
        {
            id = "badge_reader", kind = PuzzleElementKind.Device, displayName = "badge reader", prompt = "Scan your staff badge",
            requires = { Cond(PuzzleConditionType.HasItem, "staff_badge") },
            requiresHint = "The badge reader is waiting. You need a staff badge first (something you HAVE).",
            flavourText = "Beep. Badge accepted. Your phone buzzes with a one-time code. It only works for a minute.",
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
            id = "mfa_locker", isKey = true, kind = PuzzleElementKind.Container, displayName = "two-factor locker",
            requires = { Cond(PuzzleConditionType.ElementOpened, "badge_reader") },
            requiresHint = "Scan your badge at the reader first: it texts you a one-time code.",
            lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "locker_pin" },
            rewards =
            {
                Evidence("call_log", "Front desk call log",
                    "<b>10:02</b>   Caller said: \"Bank Fraud Department.\" Asked staff for \"the code sent to your phone\".\n" +
                    "<b>10:15</b>   Same caller again. Knew staff members' full names.\n<b>10:16</b>   Staff told to report these calls."),
            },
            hints = Hints("Two checks: something you have and something you know.", "Type the code shown on your phone. If it expired, scan your badge again for a new one."),
        });
        // Evidence: each one backs up one of the room's messages.
        Add(s, new PuzzleElement
        {
            id = "shelf_box", kind = PuzzleElementKind.Clue, displayName = "box on the top shelf",
            flavourText = "Inside: the welcome letter that came with your PinoyBank credit card, kept for reference.",
            rewards = { Evidence("bank_letter", "PinoyBank welcome letter",
                "\"Welcome to PinoyBank. Your card ends in <b>4821</b>.\n" +
                "Our hotline is printed on the back of your card. Our Facebook page is <b>PinoyBank</b>, verified, with over 2 million followers since 2010.\"") },
            hints = Hints("Important letters get filed up high.", "Slide out the box on the top shelf."),
        });
        Add(s, new PuzzleElement
        {
            id = "family_photo", examine = true, kind = PuzzleElementKind.Clue, displayName = "family photo",
            flavourText = "Your family at Mom's birthday. Cousin Migs is pulling a face at the back.",
            backText = "Something is stuck to the back of the frame: a note from Migs.",
            rewards = { Evidence("migs_note", "Note from cousin Migs",
                "\"Insan, ingat! Yesterday someone on Messenger pretended to be you and kept asking for <b>the code my e-wallet had just sent me</b>. " +
                "Last month my phone showed <b>No SIM</b> for hours, then my MPIN was changed. Call me on my saved number if anything looks weird.\"") },
        });

        s.secrets.Add(new CodeSecret
        {
            id = "locker_pin", displayName = "Locker code", randomizePerAttempt = true, length = 6, charset = "123456789",
            // A real one-time code (2026-12-17): it arrives on the phone, expires after 60 s, and a new scan sends a new one.
            expiresSeconds = 60f, smsSender = "OPS-WS3",
            smsText = "Your locker code is <b>{secret:locker_pin}</b>.\nStaff will <b>NEVER</b> ask you for this code.",
            fragments = { new CodeFragment { index = -1, elementId = "badge_reader", text = "Code texted to your phone: <b>{secret:locker_pin}</b>" } },
        });

        Gate(s, Slot(1), "Something new just arrived. Check it.", Cond(PuzzleConditionType.ElementOpened, "shelf_box"));
        Gate(s, Slot(2), "", Cond(PuzzleConditionType.ElementOpened, "family_photo"));
        Gate(s, Slot(3), "Your phone rings.", Cond(PuzzleConditionType.ElementOpened, "badge_reader"));
        Gate(s, Slot(4), "", Cond(PuzzleConditionType.ElementOpened, "mfa_locker"));
        Gate(s, Slot(5), "One more case is waiting.", Cond(PuzzleConditionType.ElementOpened, "mfa_locker"), Cond(PuzzleConditionType.ElementOpened, "shelf_box"), Cond(PuzzleConditionType.ElementOpened, "family_photo"));

        // Slots pinned in question_scenes.json: slot1 = B30 / B38 (bank letter), slot2 = C02 / B31 (Migs's note),
        // slot3 = CC2 (the phone rings right after your code arrives), slot4 = B07 / C08 (the two-factor locker).
        Cite(s, "B30", "bank_letter", "Your bank's real page is verified and has been around since 2010. A week-old \"Support Team\" page with 120 followers is not it.", "PinoyBank's real page: <b>verified</b>, over 2 million followers, since 2010. Hotline on the back of your card.");
        Cite(s, "B38", "bank_letter", "Names, the last 4 digits and a padlock can all be copied. The letter says how to check: the hotline on the back of your card.", "The letter: card ending 4821, and the way to check is <b>the hotline on the back of your card</b>.");
        Cite(s, "C02", "migs_note", "The scammer went after the code Migs's e-wallet had just sent, not his photos or his schedule.", "Migs: the impostor kept asking for <b>the code his e-wallet had just sent him</b>.");
        Cite(s, "B31", "migs_note", "Migs lost his signal, then his MPIN changed: whoever had his number got his SMS codes.", "Migs: his phone showed <b>No SIM</b> for hours, then his MPIN was changed.");
        Cite(s, "CC2", "otp_sms", "The code you just got says staff will never ask for it. No real bank will either: hang up and call the number on your card.", "The text you just received: <b>\"Staff will NEVER ask you for this code.\"</b>");
        Cite(s, "B07", "otp_sms", "The locker wanted your badge (something you have) and the texted code (something you know). One alone was not enough.", "The locker needed your <b>badge</b> (something you have) <b>and</b> the texted code (something you know).");
        Cite(s, "C08", "otp_sms", "The texted code proved it was really you at the locker. That is authentication.", "The code went only to <b>your</b> phone, right after <b>your</b> badge was scanned.");

        Objective(s, "find_badge", "Find your staff badge.", new[] { "archive_box" }, Cond(PuzzleConditionType.HasItem, "staff_badge"));
        Objective(s, "scan_badge", "Scan your badge at the locker to get a one-time code.", new[] { "badge_reader" }, Cond(PuzzleConditionType.ElementOpened, "badge_reader"));
        Objective(s, "open_locker", "Open the two-factor locker with the code.", new[] { "mfa_locker" }, Cond(PuzzleConditionType.ElementOpened, "mfa_locker"));
        Objective(s, "personal", "Check the box on the top shelf and the photo on your desk.", new[] { "shelf_box", "family_photo" },
            Cond(PuzzleConditionType.ElementOpened, "shelf_box"), Cond(PuzzleConditionType.ElementOpened, "family_photo"));

    }

    // ------------------------------------------------------------------ Level 4: forensics lab
    // Questions: 4 Medium + 2 Hard drawn per attempt, in slots 1-6 (records, custody, locker, voicemail, laptop, all).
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
            id = "custody_form", chooseItem = true, kind = PuzzleElementKind.Pickup, displayName = "custody form", prompt = "Stamp the custody form",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "stamp", consumeItem = true, wrongItemText = "The form needs the lab's RECEIVED stamp before anything else." },
            rewards = { Give("stamped_form"), Note("custody", "Chain of custody", "Evidence is logged (who, when, where) before anyone opens it.") },
            hints = Hints("Paperwork first.", "Pick up the stamp on the workbench, then stamp the custody form on the light table."),
        });
        Add(s, new PuzzleElement
        {
            id = "evidence_locker", isKey = true, chooseItem = true, kind = PuzzleElementKind.Container, displayName = "evidence locker",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "stamped_form", consumeItem = true, wrongItemText = "The locker only opens for logged evidence: it wants the stamped custody form." },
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
            id = "sandbox_laptop", chooseItem = true, kind = PuzzleElementKind.Device, displayName = "analysis laptop", prompt = "Plug something into the analysis laptop",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "usb_drive", consumeItem = true, wrongItemText = "Only the seized drive goes into the offline analysis laptop." },
            flavourText = "The offline analysis laptop opens the drive safely. Three files. Check each one's properties before trusting any of them.",
            rewards = { Flag("usb_mounted") },
            hints = Hints("Evidence is opened on a safe, separate machine.", "Use the analysis laptop on the workbench with the USB from the locker."),
        });
        // 2026-12-17: the files are examined, not just read: flag the properties that are warning signs (hosted on the laptop).
        Add(s, new PuzzleElement
        {
            id = "usb_analysis", isKey = true, kind = PuzzleElementKind.Device, displayName = "files on the seized USB", prompt = "Check the files' properties",
            hostElement = "sandbox_laptop",
            requires = { Cond(PuzzleConditionType.ElementOpened, "sandbox_laptop") },
            lockSpec = new PuzzleLock
            {
                type = PuzzleLockType.Select, screenApp = "File properties",
                instruction = "Nobody knows who left this drive. Flag every property that is a <b>warning sign</b>.",
                rows =
                {
                    Row("docm_type", "Grades_Final.docm   Type: Word document with macros", "", true, "Macros can run code the moment someone clicks Enable Content."),
                    Row("docm_from", "Grades_Final.docm   Sent by: nobody (found on a desk)", "", true, "No professor sent it."),
                    Row("docm_size", "Grades_Final.docm   Size: 48 KB", ""),
                    Row("exe_source", "PhotoFix_FREE.exe   Downloaded from: an unofficial site", "", true, "Unofficial downloads can hide extra code."),
                    Row("exe_perm", "PhotoFix_FREE.exe   Wants access to: your contact list", "", true, "A photo editor has no reason to read contacts."),
                    Row("exe_works", "PhotoFix_FREE.exe   Edits photos: yes, quite well", ""),
                    Row("txt_text", "READ_ME.txt   Says: \"Your files will be locked until you pay.\"", "", true, "A ransom note: the files can't be used."),
                    Row("txt_time", "READ_ME.txt   Created: Tuesday 2:14 AM", ""),
                },
            },
            rewards = { Evidence("usb_files", "Files on the seized USB",
                "<b>Grades_Final.docm</b>   a Word file with macros. Opening it shows \"Click Enable Content to view your grades.\"\n" +
                "<b>PhotoFix_FREE.exe</b>   a free photo app from an unofficial site. It also copies the contact list.\n" +
                "<b>READ_ME.txt</b>   \"Your files will be locked until you pay.\"") },
            hints = Hints("Not every property is a problem.", "Flag the macros, the missing sender, the unofficial download, the contacts permission and the ransom note."),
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
            id = "staff_directory", examine = true, kind = PuzzleElementKind.Clue, displayName = "staff directory",
            flavourText = "The printed staff directory by the door.",
            rewards = { Evidence("staff_directory", "Staff directory",
                "<b>Dean Reyes</b>   office ext. <b>2104</b>   reyes@uphsl-binan.example\n<b>IT Help Desk</b>   ext. 2000\n\n" +
                "Password resets go to the <b>school account only</b>.") },
            hints = Hints("Who is the dean, really?", "Read the staff directory by the door."),
        });
        Add(s, new PuzzleElement
        {
            id = "archive_cabinet", kind = PuzzleElementKind.Container, displayName = "records cabinet",
            flavourText = "Open cases. On top: the student council's folder. Four log printouts, out of order. Sort them to see what happened.",
            rewards = { Note("council_folder", "Student council case", "Four log printouts about the council's shared drive. Put them in time order.") },
            hints = Hints("Open cases are filed in the lab.", "Open the records cabinet."),
        });
        // 2026-12-17: the case is pieced together, not handed over: put the logs in order (hosted on the cabinet).
        Add(s, new PuzzleElement
        {
            id = "council_timeline", isKey = true, kind = PuzzleElementKind.Clue, displayName = "council drive logs", prompt = "Sort the council drive logs",
            hostElement = "archive_cabinet",
            requires = { Cond(PuzzleConditionType.ElementOpened, "archive_cabinet") },
            lockSpec = new PuzzleLock
            {
                type = PuzzleLockType.Sequence,
                instruction = "Put the printouts in the order they happened. The dates tell you.",
                sequence = new[]
                {
                    "Aug 12  -  Jenny resigns from the student council",
                    "Sep 1  -  Quarterly access review skipped: drive access list unchanged",
                    "Nov 16, 2:14 AM  -  Jenny's account signs in to the council drive",
                    "Nov 16, 2:15 AM  -  37 files deleted from the council drive",
                },
            },
            rewards = { Evidence("council_case", "Student council case",
                "Files on the council's shared drive were deleted at <b>2:14 AM</b> yesterday.\n" +
                "Council members: Carlo, Bea, Ana. <b>Jenny left the council three months ago.</b>\n" +
                "Drive access list: Carlo, Bea, Ana, <b>Jenny (still active)</b>.") },
            hints = Hints("Dates first.", "August, then September, then the two November entries by time."),
        });

        Gate(s, Slot(1), "Something new just arrived. Check it.", Cond(PuzzleConditionType.ElementOpened, "council_timeline"));
        Gate(s, Slot(2), "", Cond(PuzzleConditionType.HasItem, "stamped_form"));
        Gate(s, Slot(3), "", Cond(PuzzleConditionType.ElementOpened, "evidence_locker"));
        Gate(s, Slot(4), "", Cond(PuzzleConditionType.ElementOpened, "lab_phone"), Cond(PuzzleConditionType.ElementOpened, "staff_directory"));
        Gate(s, Slot(5), "The file check is done. A new case is waiting.", Cond(PuzzleConditionType.ElementOpened, "usb_analysis"));
        Gate(s, Slot(6), "One more case is waiting.", Cond(PuzzleConditionType.ElementOpened, "usb_analysis"), Cond(PuzzleConditionType.ElementOpened, "staff_directory"), Cond(PuzzleConditionType.ElementOpened, "council_timeline"));

        // Slots pinned in question_scenes.json: slot1 = B18 (council case), slot4 = C17 (voicemail + directory),
        // slot5 = B11 / B12 / B06 (the files on the seized USB).
        Cite(s, "B18", "council_case", "Jenny left three months ago, but the access list still shows her as active.", "Jenny left <b>three months ago</b>. Access list: Carlo, Bea, Ana, <b>Jenny (still active)</b>. Files deleted at 2:14 AM.");
        Cite(s, "C17", "staff_directory", "The directory: password resets go to the school account only, and the dean's line is ext. 2104. Verify, however urgent the caller sounds.", "Dean Reyes: ext. <b>2104</b>, reyes@uphsl-binan.example. Password resets go to the <b>school account only</b>.");
        Cite(s, "B11", "usb_files", "Nobody sent this grades file, and it asks you to enable macros before you can see anything.", "<b>Grades_Final.docm</b>: has macros, says \"Click Enable Content to view your grades\". Nobody sent it.");
        Cite(s, "B12", "usb_files", "PhotoFix works as a photo app but secretly copies contacts: useful on the outside, harmful inside.", "<b>PhotoFix_FREE.exe</b>: a working photo app from an unofficial site that also copies the contact list.");
        Cite(s, "B06", "usb_files", "The note says the files stay locked until someone pays: nobody can use them.", "<b>READ_ME.txt</b>: \"Your files will be locked until you pay.\"");

        Objective(s, "records", "Sort the council case logs in the records cabinet.", new[] { "archive_cabinet" }, Cond(PuzzleConditionType.ElementOpened, "council_timeline"));
        Objective(s, "custody", "Log the evidence: stamp the custody form.", new[] { "evidence_stamp", "custody_form" }, Cond(PuzzleConditionType.HasItem, "stamped_form"));
        Objective(s, "locker", "Open the evidence locker.", new[] { "evidence_locker" }, Cond(PuzzleConditionType.ElementOpened, "evidence_locker"));
        Objective(s, "usb", "Analyse the USB drive safely: check its files' properties.", new[] { "sandbox_laptop" }, Cond(PuzzleConditionType.ElementOpened, "usb_analysis"));
        Objective(s, "voicemail", "Play the voicemail, then check the staff directory.", new[] { "lab_phone", "staff_directory" },
            Cond(PuzzleConditionType.ElementOpened, "lab_phone"), Cond(PuzzleConditionType.ElementOpened, "staff_directory"));

    }

    // ------------------------------------------------------------------ Level 5: MacLab (finale)
    // Questions: 3 Medium + 4 Hard drawn per attempt, in slots 1-7 (notice board, cabinets, QR poster, drop box).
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
            id = "notice_board", examine = true, kind = PuzzleElementKind.Clue, displayName = "student notice board",
            flavourText = "A printout of a student-group post: \"Scholarship Grant 2027 - apply today!\" It uses the school logo.",
            rewards = { Evidence("scholarship_post", "Scholarship post",
                "A \"Scholarship Grant 2027\" form shared in a student group, with the school logo.\nThe Scholarship Office's notice beside it: <b>\"Official scholarship forms are posted only on the student portal. Contact: scholarship@uphsl-binan.example.\"</b>") },
            hints = Hints("Notice boards hold more than notices.", "Read the student notice board by the entrance."),
        });
        Add(s, new PuzzleElement
        {
            id = "qr_poster", isKey = true, chooseItem = true, kind = PuzzleElementKind.Clue, displayName = "canteen QR poster", prompt = "Look closely at the QR code",
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "id_card", consumeItem = true },
            flavourText = "You lift the edge with the ID card: the QR code is a <b>sticker</b> on top of the printed one.",
            rewards = { Evidence("qr_sticker", "QR sticker",
                "The canteen's \"Scan to pay with PayLite\" poster has a <b>QR sticker placed over the printed code</b>.\nThe canteen's real payment page is paylite.example.") },
            hints = Hints("Something about that QR code feels raised.", "Use the spare ID card from the supply cabinet to lift the QR code on the canteen poster."),
        });
        Add(s, new PuzzleElement
        {
            id = "records_cabinet", isKey = true, kind = PuzzleElementKind.Container, displayName = "records cabinet",
            rewards = { Evidence("helpdesk_notes", "Help-desk notes",
                "Reports from students this week:\n" +
                "•  Fake \"GCash rewards\" pages on social media. Two students lost money <b>within an hour</b> of typing their MPIN there.\n" +
                "•  A \"refund team\" caller asked a student to install <b>QuickHelp Remote</b> and then open GCash \"so he can guide you\".\n" +
                "•  Strangers in a buy-and-sell group offer <b>PHP 1,000 a week to \"rent\"</b> a verified e-wallet account. Three accounts are now frozen for receiving stolen money.") },
            hints = Hints("IT keeps notes on every report.", "Open the records cabinet."),
        });
        // 2026-12-17 finale (plan A4): before the drop box takes the reports, connect them on the investigation board.
        Add(s, new PuzzleElement
        {
            id = "scam_link", isKey = true, noSkip = true, kind = PuzzleElementKind.Clue, displayName = "the reports on the board", prompt = "Connect the reports on the board",
            hostElement = "case_board",
            requires =
            {
                Cond(PuzzleConditionType.ElementOpened, "case_board"),
                Cond(PuzzleConditionType.ElementOpened, "notice_board"),
                Cond(PuzzleConditionType.ElementOpened, "qr_poster"),
                Cond(PuzzleConditionType.ElementOpened, "records_cabinet"),
            },
            requiresHint = "Find the three reports first: the scholarship post, the QR sticker and the help-desk notes.",
            lockSpec = new PuzzleLock
            {
                type = PuzzleLockType.Select, screenApp = "Investigation board",
                instruction = "Three reports, one pattern. Flag every record where someone <b>pretends to be an official channel</b> to get money or access.",
                rows =
                {
                    Row("post", "Scholarship post: school logo, form shared in a student group", "", true, "A borrowed logo on an unofficial channel."),
                    Row("portal", "Scholarship Office: official forms only on the student portal", ""),
                    Row("sticker", "A QR sticker over the canteen's printed payment code", "", true, "A fake payment page in the canteen's name."),
                    Row("paylite", "The canteen's real payment page: paylite.example", ""),
                    Row("refund", "A \"refund team\" caller asks you to install QuickHelp Remote", "", true, "Pretends to be support to see and control your screen."),
                    Row("rewards", "\"GCash rewards\" pages that ask for your MPIN", "", true, "No real e-wallet asks for your MPIN on a promo page."),
                    Row("helpdesk", "The help desk logs every report students make", ""),
                },
            },
            rewards =
            {
                Note("pattern", "The pattern", "All three reports use the same trick: <b>a fake official channel</b> (a logo, a payment code, a support line) to get your money or your access."),
            },
            hints = Hints("What do the three reports have in common?", "Flag the records where a scammer borrows an official name: the post, the sticker, the refund caller and the rewards pages."),
        });
        Add(s, new PuzzleElement
        {
            id = "case_board", kind = PuzzleElementKind.Look, displayName = "investigation board",
            flavourText = "Every record you find is pinned here.",
        });
        Add(s, new PuzzleElement
        {
            id = "drop_box", isKey = true, kind = PuzzleElementKind.Container, displayName = "incident drop box", prompt = "File the three reports",
            requires =
            {
                Cond(PuzzleConditionType.ElementOpened, "notice_board"),
                Cond(PuzzleConditionType.ElementOpened, "qr_poster"),
                Cond(PuzzleConditionType.ElementOpened, "records_cabinet"),
                Cond(PuzzleConditionType.ElementOpened, "scam_link"),
            },
            requiresHint = "The drop box takes a complete report: find the three reports, then connect them on the investigation board.",
            flavourText = "You file all three reports. The duty officer hands you a new case: a student just lost money.",
            rewards =
            {
                Evidence("incident_report", "Incident report",
                    "A student found money missing from their GCash account an hour after typing their MPIN on a \"rewards\" page."),
            },
            hints = Hints("A report needs all of its evidence.", "Collect the notice-board post, the QR sticker and the help-desk notes, then use the incident drop box."),
        });

        Gate(s, Slot(1), "", Cond(PuzzleConditionType.ElementOpened, "notice_board"));
        Gate(s, Slot(2), "", Cond(PuzzleConditionType.ElementOpened, "supply_cabinet"));
        Gate(s, Slot(3), "", Cond(PuzzleConditionType.ElementOpened, "records_cabinet"));
        Gate(s, Slot(4), "", Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Gate(s, Slot(5), "The reports are filed. A new case is waiting.", Cond(PuzzleConditionType.ElementOpened, "drop_box"));
        Gate(s, Slot(6), "", Cond(PuzzleConditionType.ElementOpened, "drop_box"), Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Gate(s, Slot(7), "The last case is waiting.", Cond(PuzzleConditionType.ElementOpened, "drop_box"), Cond(PuzzleConditionType.ElementOpened, "qr_poster"), Cond(PuzzleConditionType.ElementOpened, "notice_board"));

        // Slots pinned in question_scenes.json: slot1 = C13 (scholarship post), slot3 = B37 / B39 (help-desk notes).
        Cite(s, "C13", "scholarship_post", "Official forms are only on the student portal, and no scholarship office needs your ATM PIN.", "Scholarship Office notice: official forms are posted <b>only on the student portal</b>.");
        Cite(s, "B37", "helpdesk_notes", "The help desk already logged this caller: a remote app lets him watch and control your screen while you open GCash.", "Help-desk notes: a \"refund team\" caller had a student install <b>QuickHelp Remote</b>, then open GCash.");
        Cite(s, "B39", "helpdesk_notes", "Rented accounts are frozen for receiving stolen money, and they are verified under the owner's name.", "Help-desk notes: accounts \"rented\" for PHP 1,000 a week are now <b>frozen for receiving stolen money</b>.");

        Objective(s, "entrance", "Collect the reports by the entrance.", new[] { "notice_board", "supply_cabinet", "records_cabinet" },
            Cond(PuzzleConditionType.ElementOpened, "notice_board"), Cond(PuzzleConditionType.HasItem, "id_card"), Cond(PuzzleConditionType.ElementOpened, "records_cabinet"));
        Objective(s, "qr", "Check the canteen QR poster.", new[] { "qr_poster" }, Cond(PuzzleConditionType.ElementOpened, "qr_poster"));
        Objective(s, "connect", "Connect the three reports on the investigation board.", new[] { "case_board" }, Cond(PuzzleConditionType.ElementOpened, "scam_link"));
        Objective(s, "dropbox", "File the three reports in the incident drop box.", new[] { "drop_box" }, Cond(PuzzleConditionType.ElementOpened, "drop_box"));

    }

    // ------------------------------------------------------------------ helpers

    static void Add(RoomPuzzleSet s, PuzzleElement e) => s.elements.Add(e);

    static RoomConsequence Consequence(int level)
    {
        switch (level)
        {
            case 1: return new RoomConsequence { title = "Bank alert", body = "After you trusted {message}, your bank app shows a sign-in from a phone you don't own. In real life, this is when the money starts to move." };
            case 2: return new RoomConsequence { title = "New sign-in on Dana's account", body = "Dana's sign-in log has a new line: a session from an unknown device, minutes after you trusted {message}." };
            case 3: return new RoomConsequence { title = "Ops wall alert", body = "The ops wall turns amber: the attacker used what you trusted in {message} to try the company network." };
            case 4: return new RoomConsequence { title = "Evidence contaminated", body = "A CONTAMINATED stamp on the case file: trusting {message} let the attacker's file touch the evidence." };
            case 5: return new RoomConsequence { title = "A second victim", body = "Another student reports losing money to the same trick you trusted in {message}." };
        }
        return new RoomConsequence();
    }
    // fact = the neutral side-by-side line shown when the player cross-checks the right record (never the verdict).
    static void Cite(RoomPuzzleSet s, string questionId, string evidenceKey, string why, string fact = "") =>
        s.citations.Add(new EvidenceCitation { questionId = questionId, evidenceKey = evidenceKey, why = why, fact = fact });
    static void Item(RoomPuzzleSet s, string id, string name, string desc) => s.items.Add(new PuzzleItem { id = id, displayName = name, description = desc });

    static PuzzleElement Look(string id, string name, string text) =>
        new PuzzleElement { id = id, kind = PuzzleElementKind.Look, displayName = name, flavourText = text };

    static string[] Hints(string nudge, string explicitHint) => new[] { "", nudge, explicitHint };

    static PuzzleCondition Cond(PuzzleConditionType t, string id) => new PuzzleCondition(t, id);
    static SelectRow Row(string id, string text, string detail, bool flag = false, string why = "") =>
        new SelectRow { id = id, text = text, detail = detail, flag = flag, why = why };
    static PuzzleReward Give(string item) => new PuzzleReward { type = PuzzleRewardType.GiveItem, id = item };
    static PuzzleReward Flag(string flag) => new PuzzleReward { type = PuzzleRewardType.SetFlag, id = flag };
    static PuzzleReward Note(string key, string title, string body) => new PuzzleReward { type = PuzzleRewardType.NoteText, id = key, title = title, body = body };
    static PuzzleReward Evidence(string key, string title, string body) => new PuzzleReward { type = PuzzleRewardType.AddEvidence, id = key, title = title, body = body };

    static string Slot(int n) => RoomPuzzleSet.Slot(n);
    static void Gate(RoomPuzzleSet s, string questionId, string note, params PuzzleCondition[] conds) =>
        s.gates.Add(new QuestionGate { questionId = questionId, requires = new List<PuzzleCondition>(conds), arrivalNote = note, arrival = GateArrival.Immediate });

    static void Objective(RoomPuzzleSet s, string id, string text, string[] focus, params PuzzleCondition[] done) =>
        s.objectives.Add(new PuzzleObjective { id = id, text = text, focusElements = focus, completeWhen = new List<PuzzleCondition>(done) });
}
#endif
