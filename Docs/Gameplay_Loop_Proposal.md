# Gameplay Loop Redesign: Proposal (for approval)

Status: **proposal only, nothing implemented yet.** Based on an inspection of `RoomPuzzleContent.cs`, the five room scenes, the question bank (15 active questions), `PuzzleEngine` / `PuzzleDirector`, `QuizManager`, `MessagePopupUI`, `ScoringSystem` and `CareerSystem`.

---

## 1. How the game plays today

Every room runs the same loop:

> Briefing → search furniture → find an **item** → open a **container** → collect **code digits** → unlock a **device or locker** → that unlocks 1–2 questions → answer 3 questions → results.

| Room | Puzzle chain today | Questions (all rooms: 3) |
|---|---|---|
| 1 Bedroom | drawer → **brass key** → keepsake chest; PIN behind the photo → computer | E02 delivery text · E03 phishing (choice) · L01 library email (real) |
| 2 Office | jacket → **cabinet key** → filing cabinet; cat photo + calendar → password "Mochi2019" → Dana's computer | GC1 GCash text · E09 fake virus page · M01 password reset (real) |
| 3 Cyber-ops | archive box → badge; **3 digits** behind poster / coffee cabinet / clock → two-factor locker | M08 bank text · CC2 OTP caller (choice) · M04 "family member" chat (choice) |
| 4 Forensics | stamp → custody form → evidence locker → USB → laptop; directory → **3-digit extension** → phone | CC3 card statement (real) · M10 macro file (choice) · M09 "dean" call (choice) |
| 5 MacLab | supply cabinet → ID card → QR sticker; notice board; lost and found → **3 digits** → drop box | H07 scholarship form · H09 QR payment page · GC3 stolen GCash (choice) |

### What works (keep)
- **Room 2's password puzzle** is good design: you work out a weak password from a pet's name plus a year. It *is* the lesson.
- **Room 3's badge + PIN** teaches two-factor (something you have + something you know).
- **Room 4's chain of custody** (stamp → form → locker → sandbox laptop) is real forensic procedure.
- Evidence is sometimes *connected* to a question: no online orders → fake delivery text; you requested a reset → the reset email is real; cousin Migs → the "family member" chat.
- Hints, Notebook, saved progress and the readable feedback card all work.

### What doesn't
1. **Same skeleton everywhere.** Rooms 3 and 5 are the same puzzle ("find 3 digits in 3 places, enter in order"). Rooms 1 and 2 both open with "find a key in a pocket or drawer → open a container".
2. **Digit hunts are arbitrary.** "1st digit pencilled behind a poster" teaches nothing about cybersecurity. Neither does the voicemail extension or the drop-box PIN.
3. **Evidence never feeds the answer.** Puzzles only *gate when a question arrives*. The player can ignore every document and still answer. The investigation and the scam detection are two separate games.
4. **Decorative evidence.** For example, the Wi-Fi labels and forwarded texts (Room 3) and the help-desk notes (Room 5) relate to no question in the room.
5. **Same numbers everywhere.** 3 objectives and 3 questions per room, with the same rhythm.

---

## 2. The new loop (shared core)

> Briefing (1 line) → **explore** → **discover evidence** → *(puzzle, only where it means something)* → **digital analysis** (phone, email, web, call) → **verdict + cite evidence** → short feedback that names *your* evidence → case report.

**One new shared mechanic: "Cite your evidence."**
- On every answer card, under SCAM / LEGITIMATE or the A–D choices, a row of up to 3 **evidence chips** from the Notebook appears: "Your order list", "Help-desk log", and so on.
- The player may tap the one that proves their answer. It's optional, so no one gets stuck.
- The right citation adds a small bonus (+25) and the feedback says *why*: "Your order list shows no orders this month, so there is no parcel."
- Answering without citing still works exactly as today.

This is the bridge that makes exploring matter: what you found in the room is what you use to decide.

Everything else is reused: puzzle engine, Notebook, hints, gates, phone, computers, activities, scoring, results, career.

---

## 3. Each case, redesigned

### Case 1: The First Case (tutorial: *"Check it against your own life"*)
| Category | Description |
|---|---|
| Case Title | The First Case |
| Main Objective | Unlock your computer and check three messages against what you know about your own week |
| Exploration | Your bedroom: jacket, drawer, photo, computer (4 objects; the **keepsake chest and brass key are removed**) |
| Evidence | Library slip (jacket), your order list (drawer), PIN note (drawer → photo) |
| Puzzle | One simple one: the sticky note says the PIN is behind the photo → computer. It teaches "look, read, use". |
| Scam Detection | Delivery text (cite *order list*), phishing email (spot uphs**1**), library email (cite *library slip*) |
| Learning Outcome | A message is suspicious when it doesn't match your life; real ones do |
| Reward | First rank, "First Case Solved", and the cite-evidence mechanic is introduced by the guide |
| Different because | Shortest room; the guide walks you through the first citation |

### Case 2: The Investigation (*"Read the desk like an attacker"*)
| Category | Description |
|---|---|
| Case Title | The Investigation: Dana's Desk |
| Main Objective | Get into Dana's computer the way an attacker would, then judge what arrives |
| Exploration | Dana's desk area only: photo, wall calendar, printer, bin, your to-do list. The **jacket key → filing cabinet step is removed**; the help-desk log moves to the printer tray. |
| Evidence | Cat's name and adoption year (password), help-desk log (you requested a reset), to-do list (GCash already verified) |
| Puzzle | **Main puzzle: guess the weak password** (Mochi2019) from what's on the desk. No keys, no digits. |
| Scam Detection | Fake virus page pops up the moment the computer unlocks; GCash text (cite *to-do list*); NovaCloud reset email (cite *help-desk log*) |
| Learning Outcome | Personal details make weak passwords; check facts before calling something a scam |
| Reward | XP; "Password Breaker" Notebook lesson card; Room 3 unlocks |
| Different because | An *OSINT / deduction* room: the whole puzzle is reading personal info, and there are no locks with keys |

### Case 3: The Digital Trap (*"The code that must never leave your hands"*)
| Category | Description |
|---|---|
| Case Title | The Digital Trap |
| Main Objective | Open the two-factor locker the right way, then catch the people trying to steal codes |
| Exploration | Archive box (badge), the locker, family photo, network cabinet. The **poster / coffee cabinet / clock digit hunt is removed**. |
| Evidence | Staff badge; a real **one-time code arrives on your phone** when you scan the badge ("Your locker code is 482. Never share this code."); call log in the locker; family photo (cousin Migs) |
| Puzzle | Badge (have) + code from your phone (know) → locker. The player *uses* a real OTP. |
| Scam Detection | Right after, a "Bank Fraud Department" caller asks for "the code we just sent you" (CC2). Then a bank text (M08). Then "Migs" asks for money in chat (M04; cite *family photo*). |
| Learning Outcome | An OTP is only for you; anyone asking for it is a scammer, whatever name they use |
| Reward | XP; "Two-Factor" Notebook card; Room 4 unlocks |
| Different because | The puzzle *creates* the scam: you just used the very code the caller wants |

### Case 4: Digital Forensics Lab (*"Follow procedure, connect the evidence"*)
| Category | Description |
|---|---|
| Case Title | Digital Forensics Lab |
| Main Objective | Handle seized evidence correctly and verify an urgent request through official records |
| Exploration | Workbench, evidence locker, analysis laptop, lab phone, staff directory, records cabinet |
| Evidence | Chain-of-custody note, USB file list, voicemail, **staff directory with the dean's real extension**, card records (real bank domain) |
| Puzzle | Custody chain stays (stamp → form → locker → sandbox laptop). The **voicemail extension hunt is removed**: the lab phone's voicemail light blinks, so you just play it. The new logic step: the voicemail gives a callback number, and the directory shows the dean's real one is different. |
| Scam Detection | Macro file on the USB (M10); the "dean" call (M09; cite *staff directory*); credit card statement (CC3, real; cite *card records*) |
| Learning Outcome | Open unknown files only in a safe place; verify urgent requests through official channels; a real bank message matches your records |
| Reward | XP; "Evidence Expert" achievement when every question is answered with the right citation |
| Different because | A *procedure* room: order matters, and the answer depends on comparing two documents |

### Case 5: The Compromised Campus Network (*"Put the whole picture together"*)
| Category | Description |
|---|---|
| Case Title | The Compromised Campus Network (finale) |
| Main Objective | Gather three reports by the entrance, file the incident and respond to a real loss |
| Exploration | Notice board, canteen QR poster (lift the sticker with the spare ID card), records cabinet, drop box. The **3-digit drop-box PIN is removed**. |
| Evidence | Scholarship post (notice board), QR sticker (poster), help-desk notes ("GCash rewards pages") |
| Puzzle | **No code.** The incident drop box accepts a report once you've attached the three pieces of evidence (a condition, not a PIN). The ID-card-under-the-sticker discovery stays. |
| Scam Detection | Scholarship form page (H07; cite *scholarship post*), QR payment page (H09; cite *QR sticker*), then the incident report triggers "what do you do?" after money is stolen (GC3; cite *help-desk notes*) |
| Learning Outcome | Spot identity-theft forms and swapped QR codes; respond to an incident: report through official channels and secure the account |
| Reward | Final rank progress, a case report listing all your cited evidence, game-complete screen |
| Different because | No locks at all: it's about collecting and connecting, then *responding* rather than just detecting |

### How the five differ at a glance
| | Core verb | Puzzles | Locks with codes | Evidence objects |
|---|---|---|---|---|
| 1 | Compare with your life | 1 (PIN note) | 1 | 3 |
| 2 | Deduce a password | 1 (password) | 0 | 4 |
| 3 | Use an OTP, then protect it | 1 (badge + phone code) | 1 | 3 |
| 4 | Follow procedure, cross-check | 2 (custody chain, directory check) | 0 | 5 |
| 5 | Connect and respond | 1 (sticker) | 0 | 3 |

**Question counts.** I'd keep 3 scored questions per room, as you asked earlier, so the thresholds and classroom records stay valid. Variety comes from the rooms instead. If you also want different counts, the easiest option is Room 1 = 2 questions (drop E03, the phishing definition) and Room 5 = 4 (add H03 from the reserve).

---

## 4. Removed complexity

| Removed | Why |
|---|---|
| Room 1 brass key + keepsake chest | Adds a step; the calendar repeated the library slip |
| Room 2 jacket key → filing cabinet | A generic key hunt; the log moves to the printer tray |
| Room 3 digits behind poster / coffee / clock | Arbitrary; replaced by a real OTP on the phone |
| Room 4 voicemail extension code | Arbitrary; replaced by a directory cross-check |
| Room 5 drop-box PIN | The same puzzle as Room 3; replaced by "attach the evidence" |
| Decorative evidence (Wi-Fi labels, forwarded texts) | Not used by any question; left as plain "look" text or removed |

Net effect: fewer interactions per room (about 4–6 meaningful objects instead of 7–9), and every one leads somewhere.

---

## 5. Scripts and systems to change

| Area | Change | Files |
|---|---|---|
| Room content | Rewrite the 5 puzzle sets as above; rebuild `LevelN_PuzzleSet.asset` | `Assets/Editor/EscapeRoom/RoomPuzzleContent.cs` |
| Scene props | Re-run the Investigation layer: remove the digit props, add Room 3 phone OTP hook, Room 4 voicemail light, Room 5 evidence tray. The original rooms are untouched. | `Assets/Editor/EscapeRoom/RoomInvestigationBuilder.cs`, the 5 room scenes |
| New condition | `HasEvidence` (Room 5 drop box) | `PuzzleData.cs`, `PuzzleEngine.cs` |
| OTP on the phone | Badge scan sends a phone notification with the code (secret) and writes it in the Notebook | `PuzzleDirector.cs`, `PocketPhone.cs` / `LevelHUD` toast |
| Cite evidence | Question → supporting evidence ids in the puzzle set; chips on the answer cards; bonus and feedback line | `RoomPuzzleSet.cs`, `MessagePopupUI.cs`, `ComputerTerminal.cs`, `ScoringSystem.cs`, `QuizManager.cs` |
| Results / career | "Evidence cited 2/3" on the results; "Evidence Expert" uses citations | `ResultsUI.cs`, `CareerSystem` config |
| Question text | M09: add the callback number so the directory check works | `question_bank.json` (+ Supabase update) |
| Tests | Update the puzzle and room tests; add citation and HasEvidence tests | `PuzzleTests.cs`, `RoomInvestigationTests.cs` |

---

## 6. Risks

| Risk | Mitigation |
|---|---|
| **Saved puzzle progress** uses element ids that will disappear (your Rooms 1–2 saves) | Bump the save version, so old room progress is ignored and rooms restart cleanly. Scores and stars are not affected. |
| **Scoring / max score** change with a citation bonus | Keep the bonus outside the pass threshold (it only raises the score), and recompute the classroom catalog max scores |
| Scene edits | Only the "Investigation" layer is rebuilt (same as before); compare original object names to HEAD |
| Soft-locks (player can't progress) | Every gate keeps the existing skip-after-hints; citation is optional; the validator checks every gate is reachable |
| Online players see old question text (M09) | Same Supabase `content_levels` / `question_bank` update as before, with your approval |
| Size of the change | Build in order: Room 3 first (biggest change), then 5, 4, 2, 1, with tests and a playthrough after each |
