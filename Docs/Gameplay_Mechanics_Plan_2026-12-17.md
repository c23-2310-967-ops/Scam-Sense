# Scam Sense: Gameplay Mechanics Assessment and Plan (Phase 1, for approval)

**Date:** 17 December 2026 · **Branch:** `release/v0.2.0` at `f19876f` · **Status:** assessment and plan only. No game files were changed.
**Read:** `Assets/Scripts/Puzzles/*` (PuzzleDirector, PuzzleEngine, PuzzleNode, Openable, ComputerLock, CodeLockUI, SequenceLockUI, CaseReport, EvidenceCitations), `Assets/Editor/EscapeRoom/RoomPuzzleContent.cs` and `CaseReportContent.cs`, `QuizManager`, `MessageInvestigation`, `InvestigationStation`, `ComputerTerminal(.Apps)`, `PocketPhone`, `WrongAnswerConsequences`, `AtmosphereDirector`, `LevelHUD`, `DocumentReaderUI`, the player scripts, and the earlier proposals (`Gameplay_Loop_Proposal.md`, the escape-room notes, `Content_Polish_Proposal_2026-12-17.md`). Unity console: no errors.

---

## 1. How the game plays today

### What already works (keep and build on it)
- **Movement and controls:** `PlayerMotor` (WASD, jump), mouse look, sitting at desks, footsteps, first-person arms. They're solid, and the game doesn't need more verbs here (no sprint or crouch).
- **Interaction:** one look ray (`LookRaycast`), one E prompt, a rim highlight, and `InteractionGate` for UI ownership. It's clean and reliable.
- **Escape-room layer (data-driven):** `RoomPuzzleSet` per room, with elements, locks (key, code, password, sequence, item), rewards, slot-based question gates, objectives, three-tier hints with Skip, and per-profile saves.
- **Furniture motion:** `Openable` (slide, hinge, lift, eased, with a locked rattle), `FurnitureSounds`, pickups that glide to the hand, monitors that wake, a boot sequence after `ComputerLock`, and discovery cutscenes (L1 computer, L2 password, L3 locker, L4 drive, L5 reports).
- **Message investigation:** clickable details inside the message, finding cards, key clues found or missed, and the SCAM / LEGITIMATE verdict. A wrong answer brings a consequence card, a re-check checklist, and tension lighting (`AtmosphereDirector`).
- **Closure:** "cite your evidence" chips and a per-room Case Report in five formats (Sort, Root cause, Caller profile, Forensic findings, Response plan).

### The actual moment-to-moment loop
> Walk to a highlighted object → **E** → it animates → **a full-screen reader opens with text** → close → a toast says "X added to Evidence" → a message arrives → **read it, click its details, press SCAM or LEGITIMATE** → (optional) tap an evidence chip → repeat → Case Report.

The structure of an investigation is there. The trouble is that **the player's hands only ever do three things: press E, read a panel, and click a verdict.** The detective work (seeing that the message says one thing and the evidence says another) happens entirely in the player's head, and the game never asks for it or rewards it.

### Mechanics that are repetitive, underdeveloped or disconnected

| # | Problem | Where it comes from | Effect on play |
|---|---|---|---|
| P1 | **Evidence is read, never used.** It goes from the reader into a list. Its only use is an optional chip tapped *after* the verdict, which doesn't score. | `PuzzleDirector.Reveal` → `DocumentReaderUI`; `EvidenceCitations` | Collecting evidence feels like reading pages, not detective work. The key action of the game (comparing) has no mechanic. |
| P2 | **Every discovery is the same full-screen popup.** A drawer, a photo, a phone and a box all end in the same reader panel, so the room disappears at the moment of discovery. | `ShowContents` opens the reader for every Clue and any evidence | Objects feel like menu buttons. "Turn over the photo" is text, not an action. |
| P3 | **Clues are handed over, not worked out.** The L1 sticky note says where the PIN is, the photo prints it, and the Notebook stores it for you. The L3 code is printed in the toast. Only L2's password needs a deduction. | `CodeFragment` index -1 text, auto Notebook | The puzzles are fetch chains: find A, which tells you B. Nothing to connect. |
| P4 | **Items are "used automatically"** (stamp, form, USB, ID card). The player never chooses to use anything. | `PuzzleEngine` item locks | L4's chain of custody, the best procedural idea in the game, plays as "press E at the next glowing thing". |
| P5 | **The phone and the computer only deliver questions.** The pocket phone comes out only for a quiz message. Computers have Email, Chat and Web, but each holds one question to judge. Nothing on a device is investigated for its own sake (logs, file properties, a code arriving live). | `PocketPhone`, `ComputerTerminal.Apps` | Devices feel like question screens. The L3 "your phone buzzes" OTP is a toast, not the phone. |
| P6 | **Same flow in every level.** Search → evidence → message → verdict → report. The identities are in the *content* (pet password, two-factor, custody) but the *verbs* don't change, and L5 is mostly a quiz (see the content proposal's §1.2). | Shared director flow | Difficulty grows only through more questions and slightly longer chains. |
| P7 | **Discovery has no weight.** A key piece of evidence gets the same star chime and toast as a "Look" at a clock. Objectives update as text in a card. | `Reveal` → `PlayStar` + toast | Finding the thing that breaks the case doesn't feel like an achievement. |
| P8 | **Decisions have no consequences in the room.** A wrong verdict changes the lighting and shows a card, then the room carries on the same. | `WrongAnswerConsequences`, `AtmosphereDirector` | Choices feel like quiz items, not investigative decisions. |

---

## 2. The improvement plan (prioritized)

The rule throughout: **no new rooms, no question bank changes, scoring unchanged** (points still come only from validated questions, so Supabase `activities` and pass marks stay valid). Every item is driven by `RoomPuzzleSet` data written in `RoomPuzzleContent`, so it's per-room content, not hardcoded behaviour. Complexity: **S** about half a day, **M** 1 to 2 days, **L** 3 or more days (each includes tests and a Play-mode check).

### Tier A: core mechanics (these change what the player does)

#### A1. Cross-check: point at the contradiction · **M** · fixes P1, P3
- **What the player does:** while a message is open, they click a suspicious detail (the existing clickable details), then click **Cross-check** and pick one of their evidence cards from a tray beside the message. If the card really contradicts (or confirms) that detail, the two light up with a short "MISMATCH" or "MATCHES" stamp and a line saying why ("Your GCash history shows no PHP 2,500 coming in"). A wrong pairing gives a gentle "This doesn't prove anything about that detail". The verdict is still SCAM or LEGITIMATE.
- **Why it's better:** it turns the game's core skill (check the message against what you know) into an action the player performs and is rewarded for. Evidence becomes a tool, not reading material. It also replaces the after-the-fact cite chip with something that happens *during* the investigation.
- **Builds on:** `MessageInvestigation` (details and finding cards), `EvidenceCitations` (the question-to-evidence-to-why data already exists for each cited question), `EvidenceCiteRow` (becomes the tray). A citation gets an optional `detailId` so it can name which detail it proves; without one, any detail accepts it (so no content is required).
- **Scoring:** unchanged. A successful cross-check counts as a found key clue (already shown in feedback) and as a cited answer for career XP, as the chip does today.

#### A2. Examine mode: hold it, turn it, find it · **M–L** · fixes P2, P3
- **What the player does:** picking up a small evidence object (a photo, note, letter, flyer, badge or USB) brings it into the hand in front of the camera instead of opening a panel. The player turns it with the mouse or drag (and **F** flips it), and the hidden part is physically on it: the PIN is written on the back of the L1 photo, Migs's note is stuck behind the L3 frame, and the QR sticker's edge lifts on the L5 poster. Readable text sits on the object. **E** puts it back, and **R** reads it at full size (the existing reader, for accessibility). Large furniture (drawers and lockers) keeps its `Openable` animation, and its *contents* are examined.
- **Why it's better:** discoveries happen in the 3D room, the player has to look (turn the object) to find the clue, and full-screen popups drop from about 4–6 per room to the cases that really need them.
- **Builds on:** `PuzzleNode` / `PuzzleDirector.Present` (one new presentation path, chosen per element by a new `examine` field), `FirstPersonArms` / `FloatingHand` (hand pose), `InteractionGate` (freeze), and the existing camera-to-screen move used by `InvestigationStation`. The object is a temporary copy, so the scene object is never moved.
- **Content:** a "hidden on the back" flag per examinable element. The clue reward is given when the back is seen, not when the object is picked up.

#### A3. Live devices: the phone and computer as investigation tools · **M** · fixes P5
Three device activities, each placed where its lesson is:
1. **Live OTP on the pocket phone (L3):** scanning the badge makes the phone buzz (the existing pocket-reach animation). The code arrives as a real SMS on the phone screen with a 60-second expiry bar, and the keypad on the locker reads it from there. If it expires, the player scans again. While the code is still on screen, the **"bank" call (slot 3) rings on the same phone**. The lesson happens in the player's hand.
2. **Sign-in activity log (L2, Dana's computer):** after the unlock, the desktop gets an **Activity** app with Dana's recent sign-ins (3 failed from an unknown device at 09:20, the admin session, the password last changed in 2019). The player flags the suspicious rows, which gives the ticket-log evidence its "digital twin" and sets up B03 / B16.
3. **File inspector (L4, analysis laptop):** instead of a text dump of the USB, the laptop shows the three files, and the player opens each one's **Properties** (real extension, macros yes or no, source, what it touches). Flagging the dangerous property of each file gives the `usb_files` evidence, one line per file.
- **Why it's better:** devices stop being question screens and become the places where digital evidence is dug out. Each activity is short (one screen, about 30–60 s) and directly tied to a slot question.
- **Builds on:** `PocketPhone` (pull-out, screen root), `MessagePopupUI` (SMS skin), `ComputerTerminal.Apps` (one new `ComputerApp` value, appended), and `PuzzleDirector` rewards (completing the activity "opens" the element, so gates and objectives work unchanged).

#### A4. Investigation board: the case you can see · **M** · fixes P6, P7, part of P1
- **What the player does:** each room's case report location gets a **physical corkboard** (L1: next to the upstairs computer; L2: office wall; L3: ops wall; L4: light-table wall; L5: by the drop box). Each piece of evidence found appears on it as a pinned card *in the world*, with a pin sound when you're near. The board shows the case filling up. At the end, the **Case Report is done at the board**: its existing steps (Evidence, Order, Match, Choice) become dragging red string between cards and pinning a conclusion. In L5 the board *is* the finale puzzle (see §3).
- **Why it's better:** progression is visible in the room, finding key evidence visibly changes something, and closing the case becomes a physical act at a place instead of a form.
- **Builds on:** `CaseReport` / `CaseReportUI` (same steps, same data, same XP and SOLVED stamp; only the presentation changes), `PuzzleState.Evidence`, `InvestigationStation.RequestReport` (the board becomes another station target), and the room builders (one board prefab placed by `RoomInvestigationBuilder`).

### Tier B: per-level mechanics (each case gets its own verbs) · see §3

#### B1. Deliberate item use · **S–M** · fixes P4
- **What the player does:** items go into the existing `InventoryStrip`. At an item lock the prompt says "[E] Use… (stamp?)". The player has to have **selected** the right item (1–4 keys or a click on the strip). The wrong item gives a contextual line ("The locker wants paperwork, not a USB drive"). L1 has no items. L4 is where it matters most: **order matters**. Opening the evidence bag before stamping custody gives a procedure warning that's noted in the case report's Forensic findings ("evidence handled before logging").
- **Builds on:** `InventoryStrip`, `PuzzleEngine` item locks (add a "needs selection" flag per lock, off by default, on in L4 and L5).

#### B2. Attempt-limited password lock (L2) · **S**
- Three wrong guesses lock Dana's computer for 20 s with a "Too many attempts" screen. The result evidence records how many guesses it took ("You got in after 2 guesses: an attacker would too"). It teaches why lockouts exist and makes the guess feel weighty.
- **Builds on:** `CodeLockUI` (attempt count already tracked), `ComputerLock` lock screen.

#### B3. Timeline sequencing (L4 records cabinet) · **S**
- The council case becomes four log entries (Jenny leaves, access not removed, 2:14 AM deletion, account used) that the player orders. Putting them in order reveals the access-list line that proves B18. It reuses `SequenceLockUI`, which exists but no room uses today.

### Tier C: feedback and polish

#### C1. Key-evidence moment · **S** · fixes P7
- Elements get an `isKey` flag. When one is found: a soft slow-motion beat (0.4 s), the camera eases a few degrees toward the object, a distinct low sting (not the generic star chime), the evidence card flies into the Notebook / board icon, and the objective line strikes through with a tick, then the next objective slides in. Ordinary finds keep the quiet toast.
- **Builds on:** `PuzzleDirector.Reveal`, `LevelAudio`, `LevelHUD.RefreshObjectives`, `AtmosphereDirector` (a brief warm lift).

#### C2. In-world arrival instead of toasts · **S**
- When a gate opens: for a phone message, the pocket buzzes (a small camera nudge, the buzz sound and a phone icon). For a computer message, *that monitor* lights up and chimes, and the highlight pulses once so the player sees where to go. The arrival note becomes the objective line ("Dana's computer: something new is waiting") instead of a toast.
- **Builds on:** `QuizManager` gate arrival, `MessageDevice`, `ComputerTerminal.ScreenCanvas`, `InteractHighlighter`.

#### C3. Consequences that stay in the room · **S–M** · fixes P8
- One room-specific consequence per level when a scam is trusted, using the `WrongAnswerConsequences` hook. **L2:** Dana's account shows a new "unknown device" row in the Activity app. **L3:** the ops wall display goes amber ("incident open"). **L4:** a "contaminated" stamp on the board card. **L5:** the board shows a second victim card. The effects show in the Case Report ("you missed one, and here is what it cost"), never in the score.
- **Builds on:** `WrongAnswerConsequences`, `OpsWallDisplay`, the board (A4).

#### C4. Smoother transitions · **S**
- The camera eases in for every device (it already does for the station; extend it to `ComputerLock` and the lab phone). The phone stays up between the OTP and the call. The reader fades instead of snapping. Locked furniture rattles *and* the prompt says what kind of thing it needs ("needs a small key", "badge reader").

---

## 3. Gameplay identity per level

| Level | Identity | Signature mechanic (new) | Supporting | Difficulty lever |
|---|---|---|---|---|
| **1 Home (tutorial)** | *Check it against your own life* | **Examine** the photo (flip it to find the PIN) and the money records; first **Cross-check** taught step by step by `TutorialCoach` | Key-evidence moment, board fills with 3 cards | Everything guided; hints at 25 s |
| **2 Office** | *Think like an attacker* | **Password guessing with lockout** (B2), then the **Activity log** on Dana's PC (A3.2) | Cross-check the IT ticket against the schedule email | The player must infer the password; first device investigation |
| **3 Cyber ops** | *The code must never leave your hand* | **Live OTP on the pocket phone with expiry** and the **call arriving while the code is on screen** (A3.1) | Examine Migs's note behind the frame; ops wall consequence | Time pressure (soft: the code just re-sends); two devices at once |
| **4 Forensics lab** | *Procedure, then analysis* | **Deliberate item use where order matters** (B1), **file Properties inspector** (A3.3), **timeline ordering** (B3) | Procedure warnings feed the Forensic findings report | First room where *how* you do things is judged; fewer nudge hints |
| **5 MacLab (finale)** | *Put the whole picture together* | **Investigation board as the final puzzle:** string the three reports (scholarship post, QR sticker, help-desk notes) to the attack pattern and the victim, which opens the drop box and the response | Examine the QR sticker edge with the ID card; cross-check against all earlier kinds of evidence | Least guidance (hints at 45 s, no Skip on the board), uses every verb learned |

Difficulty comes from **which verbs are combined and how much is guided**, not from more objects or questions:
- L1 teaches examine and cross-check.
- L2 adds inference.
- L3 adds timing and two devices.
- L4 adds procedure and analysis.
- L5 asks for synthesis.

---

## 4. Recommended order and estimate

| Order | Item | Size | Depends on |
|---|---|---|---|
| 1 | **A1 Cross-check** | M | none |
| 2 | **C1 Key-evidence moment** + **C2 in-world arrival** | S + S | none |
| 3 | **A2 Examine mode** (L1 photo and records first, then the other levels' small objects) | M–L | none |
| 4 | **A3 Live devices** (L3 OTP, L2 Activity, L4 File inspector) | M | none |
| 5 | **B1 Item use**, **B2 Lockout**, **B3 Timeline** | S each | none |
| 6 | **A4 Investigation board** (incl. L5 finale) | M | A1 makes it richer, but it doesn't depend on it |
| 7 | **C3 Consequences**, **C4 Transitions** | S each | A3, A4 for some effects |

If time is tight, the most valuable minimum is **A1 + A2 + A3.1 + C1 + C2**: they change the core verb, remove most popups, make the phone part of the case, and make discoveries feel earned.

## 5. Risks and rules
- **Tests:** existing `PuzzleTests`, `RoomInvestigationTests` and `SceneIntegrityTests` must still pass. New data fields default to today's behaviour (a room with no new data plays exactly as now). New EditMode tests cover cross-check matching, the lockout rule, item selection and the room content.
- **Scenes:** placements (boards, examine copies) go through `RoomInvestigationBuilder`, never hand edits, and only one session at a time should run builders.
- **Validated content:** no question text changes. Cross-check "why" lines reuse the existing [Free] citation text.
- **Classroom time:** each room gains about 1 to 2 minutes at most. Hints and Skip stay (except the L5 board, if you agree).
- **Mobile:** every new interaction has a tap equivalent (`TouchMode`), and examine supports drag-to-rotate.

## 6. Decisions for you
1. Which items to approve (all, the "minimum" set, or a custom list)?
2. **A4:** should the board replace the Case Report screen at the end of every level (recommended), or only be the L5 finale?
3. **L3 OTP expiry:** a real 60 s timer (re-scan when it expires), or no expiry?
4. **L5 board:** no Skip in the finale, or keep Skip after the last hint as in other rooms?
