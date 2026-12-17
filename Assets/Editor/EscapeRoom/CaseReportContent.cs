using System.Collections.Generic;

/// <summary>
/// The five Case Reports (Docs/Case_Incidents_Design_2026-12-16.md, built 2026-12-16). Each level closes with a
/// different kind of report, answered only from evidence that room contains. Written into the RoomPuzzleSet assets by
/// RoomPuzzleContent.Fill ("Tools/Scam Sense/Escape Room/Refill Puzzle Sets From Content"). Not part of the validated
/// question bank: it is never scored, it earns career XP and the SOLVED stamp only.
/// </summary>
public static class CaseReportContent
{
    public static CaseReport For(int level)
    {
        switch (level)
        {
            case 1: return Level1();
            case 2: return Level2();
            case 3: return Level3();
            case 4: return Level4();
            case 5: return Level5();
        }
        return new CaseReport();
    }

    // Level 1: "Is this about me?" Sort what you saw against your own records.
    static CaseReport Level1() => new CaseReport
    {
        incident = "Is this about me?",
        format = "Sort",
        brief = "At your computer upstairs: sort the messages you saw. Your own records settle most of them.",
        steps =
        {
            Match("Mark each message you saw as REAL or FAKE.", new[] { "REAL", "FAKE" },
                "Your money records, the IT flyer and your card are the proof. Real messages match them; fake ones don't.",
                Row("B23", "A \"PinoyBank\" page asking for your full card details", 1, "your bank app says the bank never sends links asking for your card details."),
                Row("GC2", "\"You received PHP 2,500 by mistake, please send it back\"", 1, "your money records show no money received."),
                Row("B33", "GCash: you sent PHP 350.00 to M. SANTOS, Ref. 9021 5567 8812", 0, "your records show this exact payment."),
                Row("CC1", "Card alert: PHP 18,450 at ONLINESHOP-PH, \"cancel within 30 minutes\"", 1, "your card's last purchase was PHP 540 at the canteen."),
                Row("B13", "IT Services: portal maintenance Saturday, 8:00-10:00 AM", 0, "the IT flyer in your jacket gives the same date and time."),
                Row("C03", "\"Your phone has 3 viruses! Download CleanBoost.apk\"", 1, "phones don't announce viruses in pop-ups, and apps come from the official store.")),
            Evidence("Which record shows where to check a message about your card?",
                "Your bank app: open it from your own bookmark, or call the number on the back of your card. Never use a link in the message.",
                "bank_app"),
            Evidence("Which record proves the \"wrong send\" text is fake?", "Your money records say <b>Money received: none</b>. Nothing came in, so there is nothing to send back.",
                "money_records"),
            Choice("What will you do the next time a message is about your money?",
                "Check it in the official app or against your own records first. Replying or tapping the link only talks to the sender.",
                Right("Check it in the official app or my own records before doing anything"),
                Wrong("Reply to the sender and ask if it is real"),
                Wrong("Tap the link to see what it says")),
        },
    };

    // Level 2: account takeover attempt. Root cause and fix.
    static CaseReport Level2() => new CaseReport
    {
        incident = "Account takeover attempt",
        format = "Root cause and fix",
        brief = "Someone tried to get into Dana's account this morning. Report how, and what stops it.",
        steps =
        {
            Choice("How was someone trying to get in? Pick every way that fits.",
                "Three ways at once: a password you guessed from the desk, a fake schedule email (help-desk log 09:31) and a fake Registrar caller (09:05).",
                Right("Guessing a password made from things on Dana's desk"),
                Right("A fake \"class schedule\" email whose link went to another site"),
                Right("A caller pretending to be school staff and asking for a password"),
                Wrong("A virus on the office printer")),
            Evidence("Which record shows someone actually tried to sign in to Dana's account?",
                "The help-desk log, 09:20: <b>3 failed sign-ins from an unknown device</b>. Someone was really trying.",
                "ticket_log"),
            Choice("Pick the three fixes that would have stopped it.",
                "The IT bulletin: a password that isn't about Dana, NovaAuth sign-in codes, and a normal account for daily work (admin only for installs).",
                Right("A long, random password that isn't about Dana"),
                Right("Sign-in codes from the NovaAuth app"),
                Right("A normal staff account for daily work, not the administrator account"),
                Wrong("Write the password on the calendar instead"),
                Wrong("Email the password to IT so they can keep it safe")),
        },
    };

    // Level 3: phone fraud ring. Caller profile.
    static CaseReport Level3() => new CaseReport
    {
        incident = "Phone fraud ring",
        format = "Caller profile",
        brief = "The same caller rang the front desk twice. Build a profile so staff know the script.",
        steps =
        {
            Order("Put the caller's script in order.",
                "Pretext, trust, urgency, then the ask. Everything before the last step only sets up the request for the code.",
                "Says he is from the bank's \"Fraud Department\"",
                "Uses real staff names to sound trusted",
                "Creates urgency with a suspicious charge",
                "Asks for the code just sent to your phone"),
            Choice("He knew staff members' full names. Why doesn't that make him real?",
                "Names are easy to find. The code is the one thing that proves it's you, so that's what he asks for.",
                Right("Names are easy to find. Only the code proves who you are, so he wants it"),
                Wrong("Only the bank could know staff names")),
            Evidence("Which record tells you how to reach the real bank?",
                "The PinoyBank letter: the hotline is <b>printed on the back of your card</b>. Call that, never a number the caller gives.",
                "bank_letter"),
            Choice("What does the office do now? Pick every step that fits.",
                "The call log says to report the calls; the code text says staff will never ask for it; the letter says to use the hotline on the card.",
                Right("Report the calls"),
                Right("Remind staff that no one ever asks for these codes"),
                Right("Call the bank back only on the hotline on the card"),
                Wrong("Give the caller a fake code to trap him")),
        },
    };

    // Level 4: bait and impersonation. Forensic findings.
    static CaseReport Level4() => new CaseReport
    {
        incident = "Bait and impersonation",
        format = "Forensic findings",
        brief = "File your findings on the seized USB drive and the \"Dean\" voicemail.",
        steps =
        {
            Order("Put the evidence-handling steps in order.",
                "Log it first so nobody can question it, lock it away, and open it only on a machine that can't spread anything.",
                "Stamp and log it on the custody form",
                "Lock it in the evidence locker",
                "Open it only on the offline analysis laptop"),
            Choice("Why the offline analysis laptop?",
                "Anything harmful on the drive stays on a machine that isn't connected to the network or your files.",
                Right("So anything harmful on the drive can't reach the network or your files"),
                Wrong("Because it is faster than the lab computers")),
            Match("What is each file on the drive?", new[] { "MACRO", "TROJAN", "RANSOM" },
                "The files on the seized USB: macros that need \"Enable Content\", a free app that copies contacts, and a demand to pay.",
                Row("", "Grades_Final.docm", 0, "a document with macros. \"Click Enable Content\" runs them, so don't."),
                Row("", "PhotoFix_FREE.exe", 1, "it looks like a free app but copies the contact list."),
                Row("", "READ_ME.txt", 2, "a ransom note that demands payment to unlock your files.")),
            Choice("What was the \"Dean\" on the voicemail really after?",
                "A reset sent to a personal email. The staff directory: resets go to the school account only, and Dean Reyes is on ext. 2104.",
                Right("A password reset sent to a personal email. Resets go only to the school account; call ext. 2104 to check"),
                Wrong("Nothing: the Dean was in a hurry and the help desk should just send it")),
            Choice("Are the USB drive and the fake Dean linked?",
                "Both target school accounts and both lean on trust in authority: a \"professor's\" file and the Dean's name.",
                Right("Probably the same group: both target school accounts using trust in authority"),
                Wrong("No connection")),
        },
    };

    // Level 5: coordinated campus campaign. Incident response plan. Hotline kept generic until verified.
    static CaseReport Level5() => new CaseReport
    {
        incident = "Coordinated campus campaign",
        format = "Incident response plan",
        brief = "The reports you filed aren't separate pranks. Write the response plan.",
        steps =
        {
            Evidence("Which three reports belong to the same campaign?",
                "The scholarship post, the QR sticker and the help-desk notes. The incident report is the result: a student who lost money.",
                "scholarship_post", "qr_sticker", "helpdesk_notes"),
            Choice("What do they have in common?",
                "Each one sends students to a fake page that takes their details or their money.",
                Right("They all push students to a fake page that takes their details or money"),
                Wrong("They are unrelated pranks")),
            Order("Put the response in order.",
                "Contain first so no one else is caught, then report, then recover what you can.",
                "Contain: remove the QR sticker and the fake post, warn students",
                "Report: to the school IT office and the official cybercrime hotline",
                "Recover: contact GCash in the app, change the MPIN, keep screenshots"),
            Choice("What should every student do from now on?",
                "Check through a separate, official channel before paying, scanning or signing in.",
                Right("Verify through a separate official channel before paying, scanning or logging in"),
                Wrong("Stop using e-wallets")),
        },
    };

    // ---------- helpers ----------

    static CaseReportOption Right(string text) => new CaseReportOption { text = text, correct = true };
    static CaseReportOption Wrong(string text) => new CaseReportOption { text = text };

    static CaseReportStep Choice(string prompt, string why, params CaseReportOption[] options) =>
        new CaseReportStep { kind = CaseReportStepKind.Choice, prompt = prompt, why = why, options = new List<CaseReportOption>(options) };

    static CaseReportStep Evidence(string prompt, string why, params string[] keys) =>
        new CaseReportStep { kind = CaseReportStepKind.Evidence, prompt = prompt, why = why, evidenceKeys = new List<string>(keys) };

    static CaseReportStep Order(string prompt, string why, params string[] inOrder) =>
        new CaseReportStep { kind = CaseReportStepKind.Order, prompt = prompt, why = why, order = new List<string>(inOrder) };

    static CaseReportStep Match(string prompt, string[] labels, string why, params CaseReportRow[] rows) =>
        new CaseReportStep { kind = CaseReportStepKind.Match, prompt = prompt, why = why, labels = new List<string>(labels), rows = new List<CaseReportRow>(rows) };

    static CaseReportRow Row(string questionId, string text, int answer, string why) =>
        new CaseReportRow { questionId = questionId, text = text, answer = answer, why = why };
}
