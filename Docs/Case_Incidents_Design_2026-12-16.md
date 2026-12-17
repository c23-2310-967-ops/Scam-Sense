# Scam Sense: One Incident per Level, and a Case Report to Close It

**Status:** built on 16 December 2026 with the recommended choices: XP, a SOLVED stamp and the "Lead Investigator" achievement only (no score change); required at the end of every level; generic hotline wording in Level 5. See "As built" at the end. Nothing is committed yet.
**Date:** 16 December 2026
**Builds on:** Phase 1 (each room's questions now come from the evidence found in that slot; citations are back on). See `Docs/Game_Content_Evaluation_2026-12-16.md`.

## 1. The problem this solves

After Phase 1, every room's questions match its evidence. But each level still **ends the same way**: answer the last question, then see the results. Nothing asks the player to put the evidence together and say what happened. So the five levels still feel like five rounds of the same scam-identification activity.

Your two points:
1. **Each level is a different cybersecurity incident.**
2. **The evidence helps understand and solve the case.**

Both are met by adding one thing to each level: a short **Case Report** after the last question. In it, the player uses the evidence they collected to:
- name the incident;
- show the evidence that proves it;
- decide the response.

Each level's report has its **own format**, matching its incident type, so the levels don't repeat.

## 2. What stays the same

- **Questions:** the validated wording, the question bank and live Supabase are not changed.
- **Scoring:**
  - The report **doesn't change the score, stars or unlock**.
  - Classroom pass marks and `submit_game_result` stay valid.
  - The report earns career XP and a "case solved" stamp instead (see 6).
- **Rooms:** furniture, puzzles, scenes and cutscenes stay. The report reuses the evidence already in each room (Phase 1 text).
- **No dead ends:** a wrong report answer is never a fail. The player sees why and goes on.

## 3. Five incidents, five report formats

| Level | Incident (what the player is solving) | Evidence the report uses | Report format |
|---|---|---|---|
| 1 | **"Is this about me?"** Messages about your own money arrive at once | Money records, IT flyer, the messages answered | **Sort** each message: real or fake, and the record that proves it |
| 2 | **Account takeover attempt** on Dana's account | Dana's password, IT log (failed sign-ins, Registrar caller, fake schedule email), IT bulletin | **Root cause and fix:** how the attacker tries to get in, then pick the fixes |
| 3 | **Phone fraud ring** hunting one-time codes | Call log, code text, PinoyBank letter, Migs's note | **Caller profile:** put the caller's script in order, then choose the response |
| 4 | **Bait and impersonation** (USB drive + fake Dean) | Custody form, USB files, voicemail, staff directory, council case | **Forensic findings:** custody steps in order, what each item really was, and whether they are linked |
| 5 | **Coordinated campus campaign** | Scholarship post, QR sticker, help-desk notes, incident report | **Incident response plan:** link the three reports, then order contain → report → recover |

Every level teaches one more incident-handling skill:
- recognising (L1)
- finding the root cause (L2)
- profiling an attacker (L3)
- handling evidence (L4)
- responding to an incident (L5)

That is a progression a panel can follow.

## 4. The report, level by level

The wording below is a first draft. Correct answers are marked ✓. Every explanation uses only evidence the room already contains.

### Level 1: "Is this about me?" (format: Sort)
1. For each message you answered (the ones drawn this attempt), mark **Real** or **Fake**, and tap the record that proves it.
   - GCash "wrong send" text → Fake ✓ (money records: nothing received)
   - GCash receipt → Real ✓ (money records: you sent ₱350 to M. Santos)
   - Card alert → Fake ✓ (money records + "call the number on your card")
   - Portal maintenance notice → Real ✓ (IT flyer)
2. **What will you do next time a message is about your money?**
   - ✓ Check it in the app or my own records before acting
   - Reply to the sender and ask if it is real
   - Click the link to see what it says

*Teaches:* check against your own records, and know that real messages exist.

### Level 2: Account takeover attempt (format: Root cause and fix)
1. **How was someone trying to get into Dana's account?** (choose all that fit)
   - ✓ Guessing a password made from things on Dana's desk
   - ✓ A fake "class schedule" email whose link went elsewhere
   - ✓ A caller pretending to be school staff and asking for a password
   - A virus on the office printer
2. **Which evidence shows the attempt was real?**
   - ✓ IT log: 3 failed sign-ins from an unknown device
   - Wall clock
   - Shelf binders
3. **Pick the three fixes that would have stopped it.**
   - ✓ A long, random password that isn't about Dana
   - ✓ Sign-in codes from the NovaAuth app
   - ✓ Normal account for daily work
   - Write the password on the calendar instead
   - Share the password with IT by email

*Teaches:* root cause → layered controls (passwords, MFA, least privilege).

### Level 3: Phone fraud ring (format: Caller profile)
1. **Put the caller's script in order** (from the call log and your own call):
   1. Says he is from the "Bank Fraud Department"
   2. Uses real staff names to sound trusted
   3. Creates urgency (a suspicious ₱25,000 charge)
   4. Asks for the code just sent to your phone
2. **Why did knowing staff names not make him real?**
   - ✓ Names are easy to find. Only the code proves who you are, so he wants it.
   - Only the bank knows staff names.
3. **What does the office do now?** (choose all that fit)
   - ✓ Report the calls (the log says so)
   - ✓ Remind staff that no one ever asks for these codes
   - ✓ Call the bank back only on the hotline on the card (PinoyBank letter)
   - Give the caller a fake code to trap him

*Teaches:* how vishing works step by step (pretext, authority, urgency, ask), and why OTPs are the target.

### Level 4: Bait and impersonation (format: Forensic findings)
1. **Put the custody steps in order:** stamp and log the evidence → lock it in the evidence locker → open it only on the offline analysis laptop. Then: **why the offline laptop?**
   - ✓ So anything harmful on the drive can't reach the network or your files
   - It is faster
2. **What was on the drive?** Match each file to what it is:
   - `Grades_Final.docm` → document with macros (don't enable content)
   - `PhotoFix_FREE.exe` → trojan
   - `READ_ME.txt` → ransom note
3. **The voicemail and the directory:** what was the "Dean" really after, and what's the rule?
   - ✓ A password reset sent to a personal email. Resets go only to the school account; call ext. 2104.
4. **Are the USB drive and the fake Dean linked?**
   - ✓ Likely the same group: both target school accounts and both rely on trust in authority (a "professor's" file and the Dean)
   - No connection

   *(This sets up the Level 4 closing film: "The USB drive. The fake dean. The same people.")*

*Teaches:* evidence handling, malware types in context, and verifying authority.

### Level 5: Coordinated campus campaign (format: Incident response plan)
1. **Link the reports:** what do the scholarship post, the QR sticker and the "GCash rewards" pages have in common?
   - ✓ All of them push students to a fake page that takes their details or money
   - They are unrelated pranks
2. **Order the response:**
   1. **Contain:** remove the QR sticker and the fake post; warn students in the group chat
   2. **Report:** to the school IT office and to the national cybercrime hotline
   3. **Recover:** the student who lost money contacts GCash through the app, changes the MPIN, and keeps screenshots and reference numbers
3. **One thing every student should do from now on?**
   - ✓ Verify through a separate official channel before paying, scanning or logging in
   - Stop using e-wallets

*Teaches:* the incident-response cycle and seeing a campaign rather than single scams. It also fills the finale gap (QR sticker and the money loss) **without new scored questions**.

> **Verify before building:** the reporting-hotline details (CICC 1326, PNP-ACG, NBI) must be checked against current official sources before they appear in the game.

## 5. How it works in the game

**When:** after the last question is answered, before the "Case Closed" film and the results.

**Screen:**
- One "CASE REPORT" panel with 2–4 short steps, in the same style as the case review and wrong-answer cards (`UIKit`).
- Works with mouse and touch.
- The **Notebook** stays open beside it, so the player can reread the evidence.

**Step types:** three are enough for all five formats.
1. **Choice:** one or several answers.
2. **Pick evidence:** chips for each piece of room evidence. Ones not found yet are shown greyed as "not found" with where to look. This reuses the "cite evidence" chips.
3. **Order:** tap the items in order (no drag needed on phones).

**Feedback:** after each step, a ✓ or a short "why" that names the evidence. Then **Next**. Wrong answers are explained, never blocking.

**Content:**
- Stored in each room's `RoomPuzzleSet` as a new `caseReport` list. It's written in `RoomPuzzleContent.cs` like the evidence, so it stays apart from the validated question bank and from Supabase.
- Answers that depend on which questions were drawn (Level 1's sort list) are built from that attempt's questions.

## 6. Rewards and records

- **Results screen:** a new line, "Case report: 3 / 3 correct". The case file also gets a **SOLVED** stamp when every step is right.
- **Career:**
  - A small XP bonus for a correct report.
  - A new achievement, **"Lead Investigator"**: every case report correct.
  - Career XP is already worked out locally from each run, so no server change is needed.
- **Score, stars, unlock, class records:** unchanged.
  - Optional later step: add the report result to the class records. That needs a Supabase change, which would come to you for approval first.

## 7. Validation and the paper

- The case reports are **new learning content**. Add them to the supplementary validation round: one page per level with the incident, the steps, the answers and the evidence each answer rests on.
- In the manuscript, the reports give a clear answer to "how does the game assess investigation, not just recognition?" Each level now has:
  - a stated incident type;
  - an investigation;
  - recognition questions;
  - a resolution that is assessed.

## 8. Build plan (after approval)

| Step | Work | Size |
|---|---|---|
| 1 | Data: `CaseReportStep` (choice / pick evidence / order), stored on `RoomPuzzleSet`; validator checks; tests | Small |
| 2 | UI: `CaseReportUI` with the three step types, mouse and touch, Notebook beside it | Medium |
| 3 | Flow: open it after the last question, before the Case Closed film; results line, SOLVED stamp, XP and achievement | Small |
| 4 | Content: the five reports above in `RoomPuzzleContent.cs`, then refill the puzzle sets | Small |
| 5 | Checks: EditMode tests, a play-through of each level on PC, and the touch tour for phone layout | Medium |

## 9. Decisions for you

1. **Reward:** XP and a SOLVED stamp only (recommended, keeps class records valid), or also a few score points?
2. **Required or skippable:** required at the end of each level (recommended; it takes about a minute), or a "skip report" button?
3. **Level 5 hotline wording:** name the national cybercrime hotline once its details are confirmed, or keep it generic ("the national cybercrime hotline and the school IT office")?

## 10. As built (16 December 2026)

- **Data:** `Assets/Scripts/Puzzles/CaseReport.cs`: the report, its four step types (Choice, Evidence, Order, Match) and `CaseReportGrader`, which checks answers and the report data. `RoomPuzzleSet.caseReport` holds each room's report, and `PuzzleSetValidator` reports problems with it.
- **Content:** `Assets/Editor/EscapeRoom/CaseReportContent.cs`: the five reports, written into the puzzle sets by "Refill Puzzle Sets From Content".
  - The wording follows section 4, with a few changes:
    - Level 1 sorts six messages, and only the ones drawn in that attempt appear.
    - Level 1 adds an evidence step: the money records prove the "wrong send" is fake.
    - Level 3 adds one: the bank letter says where the real hotline is.
    - Level 5 starts with "pick the three reports".
- **Screen:** `Assets/Scripts/UI/CaseReportUI.cs`. One step at a time. CHECK shows right or "not quite", the explanation and the correct answer; then NEXT. The player's evidence is listed on the right. It works with mouse, Enter and touch.
  - In Evidence steps, only evidence the player found can be picked.
  - If the player found none, CHECK shows the answer.
- **Flow:** `GameManager.ShowResultsAfterDelay`: the run is saved, then the report runs, then career XP is recorded, then the Case Closed film and the results. Quitting during the report loses nothing that counts.
- **Rewards:**
  - Each correct step earns 15 XP, scaled by level like the other XP lines (`CareerConfig.perReportStepXp`).
  - A report with every step right earns the "Lead Investigator" achievement (`lead_investigator`). It goes into the existing achievements table, so no schema change is needed.
  - The results screen shows "Report x/y", plus SOLVED when every step is right.
  - Score, stars, unlocking and class records are unchanged.
- **Tests:** `Assets/Tests/Editor/CaseReportTests.cs`.
