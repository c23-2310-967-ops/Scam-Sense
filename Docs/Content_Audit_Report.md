# Scam Sense: Think Before You Click — Content Audit Report

**Reviewer roles:** senior game developer, game design reviewer, educational game specialist, IT capstone panelist
**Date:** 4 December 2026
**Build reviewed:** branch `release/v0.2.0`, commit `4bb432a` ("Questions come from the investigation") plus the uncommitted working tree (the uncommitted changes to `MessageInvestigation.cs` and `MessagePopupUI.cs` only adjust colours and font sizes on the phone; they don't change any content).
**Method:** read-only review of the files. Unity was not opened and no level was played, so timing, readability on screen and bugs are not covered here. Nothing in the project was changed by this review.

**Sources read**
- Questions and level text: `Assets/Resources/Content/question_bank.json` (contentVersion 2026-11-30.1, 67 entries: 15 active in rooms, 23 in reserve, 3 inbox fillers per room, 20 inactive legacy messages)
- Room investigations: `Assets/Editor/EscapeRoom/RoomPuzzleContent.cs` (evidence, locks, gates, citations for all five rooms)
- Level assets: `Assets/Levels/Level1-5_*.asset` (briefings, scoring, star and unlock thresholds)
- Runtime and UI: `MessageInvestigation.cs`, `TutorialCoach.cs`, `ScoringSystem.cs`, `WrongAnswerConsequences.cs`, `EvidenceCitations.cs`, `UIKit.cs` (case note display)
- Intent: `Docs/Source_Based_Question_Bank.md` (B01–B40), `Docs/Validation_Review_Notes.md`, `Docs/ScamSense_Validation_Revision_Summary.md`, `Docs/Level1Tutorial.md`, `Docs/Scoring.md`, and the manuscript `Chapter 1-3 .docx` (objectives, scope, target users, Table 3.1)

> **Update, 4 Dec 2026: priority fixes 2–4 have been applied** (see §10 at the end). The findings below describe the build *before* those fixes and are kept as the record of the audit.

---

## 1. Overall Game Content Assessment

Scam Sense is now a coherent, small and focused educational game. The five rooms have a clear structure: **search the room → collect evidence → a message arrives → inspect its details → cite the evidence → answer → get feedback.** The redesign of Rooms 1–5 and the evidence gating in commit `4bb432a` were good decisions. Each question now arrives because of something the player did in the room, not at random, and the room's furniture means something.

The 15 scored questions are mostly accurate and realistic, and well localised for Filipino students. They cover GCash, the ₱ amounts, a Taglish "new number" family scam, a fake canteen QR sticker, a scholarship form harvesting IDs, and a dean impersonation at the school help desk. The explanations are short, correct and written for students. Three of the 15 are **legitimate** messages (L01, M01, CC3), which is pedagogically important and often missing from student projects.

The three biggest content problems are:

1. **The answers are given away too often.** Several room evidence texts and case notes state the rule that decides the answer. The clearest example is the Room 5 help-desk notes, which contain GC3's correct answer almost word for word. So the game often tests whether the player can match a sentence, not whether they can judge a message. This also makes the "progressively more challenging" objective hard to defend. Room 5 is labelled Hard but plays as one of the easiest rooms.
2. **The validated questions are not the ones in the game.** The expert validation completed on 3 Dec 2026 covers B01–B40. Only **4 of the 15 in-game questions** are B-bank items: GC1 = B21, CC2 = B28, CC3 = B35, GC3 = B36. CC1 (B22) and GC2 (B29) are in reserve. The other 11 come from the curriculum set (E/M/H), whose validation results the manuscript says are "not yet available", plus L01, which was never put through any validation. A panel will notice this.
3. **Several multiple-choice items have weak distractors.** M04, M09, M10, E03 and GC3 each have one or two options no student would pick, and the correct option is often the longest and most specific. This makes the questions easier than their labels and weakens them as assessment items.

None of these needs a new feature. All three can be fixed by **editing text in the question bank and in `RoomPuzzleContent.cs`**, plus one validation round.

**Overall content grade: B (good, defensible, needs one focused revision pass).**

---

## 2. Level-by-Level Evaluation

Scoring per room (from the level assets): you need 50% of the maximum to unlock the next room, and 3 stars needs every answer right. Wrong answers lose points and offer one re-check for recovery points.

| Room | Questions (type) | Scam / legit | Base pts | Unlock |
|---|---|---|---|---|
| 1 The First Case (home, tutorial) | E03 (choice, guided), E02 (SMS), L01 (email) | 2 / 1 | 100 | 150 |
| 2 The Investigation (office) | GC1 (SMS), E09 (web pop-up), M01 (email) | 2 / 1 | 150 | 225 |
| 3 The Digital Trap (cyber-ops room) | M08 (SMS), CC2 (call, choice), M04 (chat, choice) | 3 / 0 | 200 | 295 |
| 4 Digital Forensics Lab | M10 (attachment, choice), M09 (call, choice), CC3 (email) | 2 / 1 | 250 | 365 |
| 5 The Compromised Campus Network (MacLab) | H07 (web form), H09 (QR page), GC3 (choice) | 3 / 0 | 300 | 435 |

Note: the brief says Level 1 was cut to four messages. The bundled content has **three scored questions** in Room 1 (E02, E03, L01) plus the tutorial steps. Check which number the manuscript and the defense slides should use.

### Level 1 — The First Case (home office, tutorial)

- **Theme:** your own bedroom/home office. "Check messages against your own life."
- **Learning objective:** recognise a fake delivery text, name phishing and spot a look-alike domain (uphs**1** vs uphs**l**), and recognise a genuine notice.
- **Gameplay/content:** guided tutorial (controls → warning signs → underlined clues → hint → answer → feedback → Case Review). Search a jacket (library slip) and a drawer (order list: no orders this month, plus a PIN note). Read the PIN behind the photo and unlock the computer. E02 arrives once the order list is found; L01 arrives once the computer is unlocked and the slip is found.
- **Strengths:** the best-designed room. The evidence is personal and directly relevant ("I didn't order anything" → fake parcel text). The look-alike domain `uphs1-binan` uses the school's own name, which suits UPHSL students. Having one legitimate message in the first room sets the right expectation: "not everything is a scam". The tutorial is thorough and teaches by doing.
- **Weaknesses:** the case notes repeat the room evidence ("You have not ordered anything this month", "You reserved a book… on Monday"), so the search isn't needed to answer. E02 lists "Unofficial, **insecure** link" (http) as a key clue, which can reinforce the padlock myth (HTTPS ≠ safe; B05 and B33 in your own validated bank teach that). E03's distractor "Denial-of-service attack" is not a believable option.
- **Confusing/unnecessary:** the game tells the player to write down a PIN and hide it behind a photo, then never says this is a bad habit. Room 2 does point out its weak password; Room 1 should do the same in one line.
- **Difficulty:** ★☆☆☆☆ (1/5). Right for a tutorial.
- **Educational value:** High. It teaches the core habit (compare the message with what you know) that the rest of the game repeats.
- **Recommended improvements:** (1) Remove the two case notes, or shorten them to "Check your room evidence", so the evidence actually matters. (2) Change E02's key clue to "The link isn't the courier's own site" and drop "insecure". (3) Replace E03's "Denial-of-service attack" with a believable wrong answer such as "Spam (unwanted advertising)". (4) Add one sentence to the sticky-note or PIN reward: "(Writing a PIN down next to the computer isn't safe. You'll see why in Room 2.)"

### Level 2 — The Investigation (cybersecurity office, covering for Dana)

- **Theme:** "read the desk like an attacker". Guess a coworker's weak password from a cat photo and a calendar (Mochi2019).
- **Learning objective:** know where real security alerts come from (tech-support scam), recognise a real password-reset email, and spot a fake GCash verification text.
- **Gameplay/content:** cat photo + calendar → password → computer. Filing cabinet (IT ticket log), printer tray (IT bulletin), to-do list (GCash verification done). GC1 arrives on the phone. E09 and M01 arrive on Dana's computer.
- **Strengths:** the password-guessing puzzle is memorable and teaches a real lesson (personal facts = guessable passwords). M01 is one of the best items in the game: it is legitimate even though it has a link and a 15-minute expiry, and the explanation correctly says short expiry is a security feature, not pressure. GC1 is very relevant to the target students.
- **Weaknesses:** (1) **The puzzle's lesson (weak passwords) is never assessed.** None of the room's three questions is about passwords. B03 and B16 in the validated bank are, and they sit unused. (2) **Ethics framing:** the player logs into a coworker's account by guessing the password. A panelist from cybersecurity may say the game rewards unauthorised access, which is itself a security-policy violation. (3) The IT bulletin ("Real security warnings come from your antivirus app… Never call a phone number shown on a pop-up") **is the answer to E09**. The to-do list repeats GC1's case note.
- **Confusing/unnecessary:** "Your own to-do list" sits on Dana's side desk, which is slightly odd. The three unscored inbox emails (office supplies, meeting, aircon maintenance) are harmless background but can be mistaken for tasks.
- **Difficulty:** ★★☆☆☆ (2/5). The puzzle is easy with hints. E09 and GC1 are easy, and M01 is moderate.
- **Educational value:** Medium-high. It's the best room for "legitimate vs scam", but the password lesson isn't checked.
- **Recommended improvements:** (1) Reframe in one sentence of the intro: "IT has asked you to test how easy Dana's password is to guess. Dana agreed." This keeps the puzzle and removes the ethics problem. (2) Rewrite the IT bulletin as a fact rather than the rule, e.g. "Our antivirus is SecureShield. Its alerts appear in the taskbar corner and never show a phone number." (3) Consider swapping E09 or GC1 for **B16 (password reuse)** or **B03 (strongest password)**, so the room's own lesson is assessed. This needs no new mechanic.

### Level 3 — The Digital Trap (cybersecurity operations room)

- **Theme:** "the code that must never leave your hands". Real two-factor: find your badge (something you have), scan it, receive a one-time code (something you know), open the locker, and then a "bank" calls asking for a code.
- **Learning objective:** never share an OTP, know that sender names on SMS can be spoofed, and recognise family-impersonation scams.
- **Gameplay/content:** archive box → badge → reader texts a random 6-digit code → two-factor locker (call log). Shelf box (ExampleBank welcome letter), family photo (Migs's real number). CC2 (OTP call), M08 (spoofed bank SMS) and M04 (Taglish "new number" chat) follow.
- **Strengths:** **the strongest link between mechanic and lesson in the game.** The player uses a real OTP to open the locker and is then asked for one by a scammer. That is excellent game-based learning and worth showing in the defense demo. M08 (spoofed sender in the real bank thread) teaches a non-obvious, current Philippine threat. M04 in Taglish, with an English translation, is realistic and well localised. CC2 is validated (B28).
- **Weaknesses:** (1) The ExampleBank letter says "We never send links by text", which answers M08. (2) **M04 is labelled Medium but plays as Easy.** The distractors (malware, data breach, promotional spam) are not believable, and the correct option is the only long, specific one. Its explanation calls the attack "social engineering" while the correct option says "Impersonation", so the two should use the same term. (3) All three messages are scams. That's fine for this room, but the room has no "is this real?" doubt.
- **Confusing/unnecessary:** five "look" objects (rack, poster, coffee cabinet, clock, network cabinet) are fine flavour. The poster ("Never share a one-time code, not even with IT") repeats the CC2 answer a third time, after the badge SMS and the call log.
- **Difficulty:** ★★☆☆☆ (2.5/5). The puzzle chain is the longest so far, but the questions are easy given the evidence.
- **Educational value:** High. It's the clearest demonstration of what MFA is and why the OTP must stay private.
- **Recommended improvements:** (1) Keep the badge SMS warning, because real OTP texts say this and learning to read it is the point. Remove or soften the poster line, though. (2) Rewrite the bank letter to a fact: "Our only website is examplebank.example." Drop "never send links by text" and let the player conclude it. (3) Replace M04's distractors with believable ones: "A real emergency: send the money quickly before calling", "A wrong-number text meant for someone else", "A smishing link that installs malware". Then use the same term in the option and the explanation.

### Level 4 — Digital Forensics Lab

- **Theme:** "follow procedure, then cross-check": chain of custody (stamp → custody form → evidence locker → offline analysis laptop), then check a voicemail against the staff directory.
- **Learning objective:** don't enable macros on unexpected attachments, follow verification procedure even under pressure from authority (pretexting), and recognise a genuine bank statement email.
- **Gameplay/content:** stamp → form → locker (USB + note) → sandbox laptop shows Grades_Final.docm → M10. Lab phone voicemail + staff directory → M09. Records cabinet (card records) → CC3.
- **Strengths:** the chain-of-custody sequence is authentic for an IT/cyber audience and gives the room its own identity. "Never plug evidence into your own computer" is a good professional habit. M09 (fake dean asking for a reset to a personal email) is a realistic campus scenario, and its "What happens next" outcomes are well written. CC3 is validated (B35) and is a good, harder legitimate item.
- **Weaknesses:** (1) **The story doesn't hold together.** The voicemail says *the help desk* got the dean call and asks you to follow up, but M09 then says "You're a student assistant at the IT help desk. A caller says…". And *your own* credit card records are in a forensics lab's records cabinet. (2) The custody chain teaches forensics procedure, which no question assesses, so it is flavour. That's acceptable, but say so honestly. (3) M09's distractors are not believable ("Do it, because the dean outranks you", "Give the caller your own login"), and the correct option is by far the longest. M10's distractors ("A normal Word update", "The document is just read-only") are also weak. (4) **Stale text:** the room's welcome email (`l4_old_welcome`) mentions "the evidence wall and the network analysis station" and "the final case review terminal", but the final case (`l4_final_case`) is inactive and the evidence is now in the records cabinet and directory.
- **Confusing/unnecessary:** the stale welcome email above. Players may look for a final case terminal that never unlocks.
- **Difficulty:** ★★★☆☆ (3/5). This is the most procedural room. CC3 (legitimate) is the hardest judgement in the game.
- **Educational value:** Medium-high.
- **Recommended improvements:** (1) Rewrite `l4_old_welcome` to match the redesigned room. (2) Change M09's opening to fit the voicemail: "The help desk forwards you this call to follow up: …". (3) Give the card records a reason to be there, e.g. "a case file from a student's complaint", or a one-line note that you brought your own statement for comparison. (4) Replace M09's distractors with believable ones: "Reset it and send it to the personal email, but log the request", "Ask the caller to confirm his birthday, then reset it", "Reset it and send it to the school email, then read the new password to the caller". (5) Consider replacing M10 with its validated twin **B12** (same `.docm` scenario, asked as "What should you do?"). This raises the validated count at no cost.

### Level 5 — The Compromised Campus Network (MacLab, finale)

- **Theme:** "put the whole picture together, then respond". Collect three reports (scholarship post, QR sticker, help-desk notes), file them in the incident drop box, then deal with a real loss.
- **Learning objective:** tell a normal data request from identity theft, treat QR codes like links (look for stickers), and respond to an unauthorised e-wallet transfer.
- **Gameplay/content:** supply cabinet (spare ID card) → lift the QR sticker on the canteen poster (H09). Notice board (H07). Records cabinet (help-desk notes). All three → drop box → incident report → GC3.
- **Strengths:** the most relevant scenarios for students: a scholarship form asking for ID + selfie + MPIN, a canteen QR sticker, and an emptied GCash account. Lifting the sticker with an ID card is a lovely physical metaphor for "look closer". Ending on **incident response** (what to do after you've been scammed) is the right finale. GC3 is validated (B36).
- **Weaknesses:** (1) **Labelled Hard, plays Easy.** The help-desk notes say "If money is taken: report it at once in the GCash app's Help Center, change your MPIN". That is GC3's correct answer, word for word. The Scholarship Office notice beside the post ("We never ask for your MPIN or a selfie with your ID") answers H07. GC3's distractors ("Post the number on Facebook", "Text the scammer", "Wait a day") are obviously wrong. (2) The puzzle is the simplest in the game (no code, one item), so the "finale" is easier than Room 4. (3) It mixes the fictional "PayLite" (H07, H09) with the real "GCash" (GC3) in the same room without explaining why.
- **Confusing/unnecessary:** none significant. The printer flavour ("40 copies of a scholarship form") is a nice touch.
- **Difficulty:** ★★☆☆☆ (2.5/5), against a label of Hard ×3.
- **Educational value:** High in topic. Medium as an assessment, because the answers are given away.
- **Recommended improvements:** (1) Rewrite the help-desk notes as a log of what happened ("Several students reported fake 'GCash rewards' pages this week. Two said their balance dropped after typing their MPIN.") and take out the instructions. (2) Rewrite the Scholarship Office notice to a fact: "Official scholarship forms are posted only on the student portal and list the Scholarship Office email." (3) Make GC3's distractors believable: "Change your MPIN first, then report it tomorrow if the money doesn't return", "Report it to your bank instead, since GCash can't reverse transfers", "Call the number back to ask for a refund before reporting". (4) In GC3's explanation, add the official Philippine reporting channels after checking them, e.g. the CICC hotline 1326, PNP Anti-Cybercrime Group and NBI Cybercrime Division.

---

## 3. Strengths

1. **Evidence-based investigation is a real mechanic, not decoration.** Since `4bb432a`, every question is unlocked by room evidence, and "cite your evidence" ties furniture to reasoning. Few student serious games manage this.
2. **Mechanic matches lesson in the best rooms.** The two-factor locker followed by the OTP vishing call (Room 3), the QR sticker lifted with an ID card (Room 5), and guessing a password from a desk (Room 2) are moments a panel will remember.
3. **Localised and relevant.** GCash, ₱ amounts, Taglish chat with a translation, a uphs1/uphsl look-alike, the dean, a scholarship form and the canteen. These match the stated target users (CCS students of UPHSL Biñan).
4. **Legitimate examples are included (3 of 15)** and they are good ones: an expected notice (L01), a self-requested reset with a link (M01), and a bank statement with no link (CC3). This teaches calibration, not paranoia.
5. **The explanations are accurate, short and in plain language.** I found no factually wrong correct answers. The explanations avoid option letters (they were fixed for shuffling), and the feedback lines are memorable ("Enable Content = run their program").
6. **The feedback loop is complete:** clue inspection (key clues ★), hint, immediate verdict, explanation, key clues found and missed, a consequence card for a wrong answer, and one re-check for recovery points. The scoring is forgiving and fair (reading allowance, timer pauses while reading findings).
7. **Each room has its own identity.** The rooms don't have equal content, but each has a distinct story and puzzle type: personal evidence, password deduction, MFA, chain of custody, report filing.
8. **Safe content design.** All domains use `.example`, links are never opened, and the case notes say what the player knows. That is ethically responsible and easy to defend.

## 4. Weaknesses and Content Problems

| # | Problem | Where | Severity |
|---|---|---|---|
| W1 | **Evidence or case notes state the answer**, so questions test matching, not judgement | Room 5 help-desk notes (GC3), scholarship notice (H07); Room 2 IT bulletin (E09); Room 3 bank letter (M08) and poster (CC2); case notes on E02, L01, M01, GC1, M08, CC3 duplicate room evidence | **High** |
| W2 | **Validation gap:** only 4 of the 15 in-game questions are validated B-items. 11 are from the curriculum set (results pending per manuscript) and L01 was never validated | Question bank vs `Source_Based_Question_Bank.md` | **High** (panel risk) |
| W3 | **Weak distractors / longest-answer cue** | M04, M09, M10, GC3, E03 | Medium-high |
| W4 | **"Progressively more challenging" isn't true in play:** Room 5 is labelled Hard but is easier than Room 4, and difficulty labels don't match the experience (M04 "Medium", H07/H09/GC3 "Hard") | Rooms 3–5 | Medium |
| W5 | **Room 2's puzzle models unauthorised access** (guessing a coworker's password) without permission framing | Room 2 intro | Medium |
| W6 | **Puzzle lessons not assessed:** weak passwords (Room 2) and chain of custody (Room 4) have no matching question | Rooms 2, 4 | Medium-low |
| W7 | **Stale text:** Room 4 welcome email mentions a final case terminal and stations that no longer apply; Room 3 welcome mentions a case-files computer | `l4_old_welcome`, `l3_old_welcome` | Medium (visible in demo) |
| W8 | **Story inconsistencies:** M09 caller vs voicemail; your card records in a forensics lab; Room 1 writes a PIN down without comment | Rooms 1, 4 | Low |
| W9 | **HTTP/"insecure link" taught as a key clue** (padlock myth risk) | E02 | Low |
| W10 | **Topic gaps vs manuscript claims:** the Significance section mentions "fake online sellers", but no in-game question covers them (B25 does, in reserve). Password security and social-media account takeover are also absent | Manuscript 1.6 vs game | Low-medium |
| W11 | **Weak curriculum mappings** (already noted in your own review notes): GC1/M08 → "Mobile Device Forensics", CC2/M09 → "Authentication and Access Control" | `curriculumRef` fields | Low |
| W12 | **Brand mix:** real GCash next to fictional PayLite, ExampleBank and yourbank.example (three different fictional bank names) | Rooms 3–5 | Low |

## 5. Questions and Learning Material Review

### In-game questions (15)

| ID | Room | Verdict | Why / what to change |
|---|---|---|---|
| **E02** | 1 | **Keep, small revision** | Strong opener. Drop "insecure" from the link key clue and say "not the courier's site". Remove the case note so the order list matters. |
| **E03** | 1 | **Keep, revise one distractor** | Excellent localised look-alike (uphs1). Replace "Denial-of-service attack" with "Spam (unwanted advertising)". |
| **L01** | 1 | **Keep; get it validated** | A good legitimate item, but not in any validation set. Have the validator rate it, or swap in validated **B13** (portal maintenance email). B13 needs a matching room clue, so validating L01 is cheaper. |
| **GC1** | 2 | **Keep** (validated B21) | Remove the duplicate case note, or the to-do list. Fix the curriculum reference. |
| **E09** | 2 | **Keep, revise the evidence** | Accurate. The IT bulletin must not state the rule (W1). |
| **M01** | 2 | **Keep as is** | One of the best items. It teaches that a legitimate email can have a link and a short expiry. |
| **M08** | 3 | **Keep, revise the evidence** | Excellent (spoofed sender ID). Remove "never send links by text" from the bank letter. Your review notes already suggest citing a BSP advisory for the "banks don't send links" claim. |
| **CC2** | 3 | **Keep** (validated B28) | Strong. "An OTP approves, not blocks" is a great teaching line. |
| **M04** | 3 | **Revise** | Replace all three distractors (see Level 3) and use one term (impersonation / social engineering) consistently. As written it's an Easy item. |
| **M10** | 4 | **Revise or replace with B12** | Same scenario as validated B12, which asks the better question ("What should you do?"). The current distractors are weak. |
| **M09** | 4 | **Revise** | Good scenario. The distractors are not believable and the correct answer is the longest. Align the opening line with the voicemail. |
| **CC3** | 4 | **Keep** (validated B35) | Add one sentence to the explanation: "The 'we will never ask for your PIN' line alone doesn't prove it's real: scammers copy it. The domain and the expected amount do." (This is what validated B39 teaches.) |
| **H07** | 5 | **Keep, revise the evidence** | Excellent and relevant. The Scholarship Office notice must not state the answer. |
| **H09** | 5 | **Keep as is** | Excellent. The mechanic matches the lesson. |
| **GC3** | 5 | **Keep the item, revise the distractors and evidence** (validated B36) | The help-desk notes give the answer verbatim. If you change the distractors, the B36 validation no longer covers them exactly; note this as a minor revision for the validator. |

### Reserve and legacy content

- **Reserve (23 items):** fine as a classroom/teacher pool. The best candidates to bring into rooms without new mechanics are **B16** (password reuse → Room 2), **B12** (→ Room 4 instead of M10), **B39** ("which detail proves it's real? none") and **B25** (fake online seller, which the manuscript mentions).
- **Inactive legacy messages (`l3_*`, `l4_*`, `l5_*`, 20 items):** harmless while inactive, but they make the bank look bigger than it is and can confuse an admin in the question editor. Consider marking them clearly as archived in their notes. Don't delete them before the defense.
- **Inbox fillers:** fine. Fix `l4_old_welcome` and `l3_old_welcome` (W7).

### Coverage of the 15 in-game items

Smishing/SMS 4, email phishing 4 (incl. 3 legitimate), vishing/calls 2, tech-support pop-up 1, malware attachment 1, data privacy/identity theft 1, QR phishing 1, incident response 1. That is a balanced spread for 15 items. The **gaps are password hygiene and fake online sellers**, both available in the validated reserve.

## 6. Gameplay and Educational Experience

- **Investigation serves learning: mostly yes.** The gating ("a question waits for its room evidence") and citation turn the rooms into the reasoning step. The weakness is W1: once the evidence states the rule, citing it is matching, not reasoning. The fix is to make evidence give **facts** (trusted domain, what you ordered, who the real dean is, what the office actually posts) and let the player apply the **rule** to them. Rooms 1 and 4 (records and directory) already do this well. Copy that style everywhere.
- **Balance of activities.** Per room: about 3–6 searchable objects, one short lock chain, 3 scored decisions, and feedback after each. For a capstone that's a sensible balance. Exploration doesn't drown the learning, and puzzles are short with skippable hints. A panel might say "only 15 questions". The answer is depth per question (clue inspection, citation, explanation, consequence, re-check), plus the 23-item reserve and the classroom pool. Don't add questions before the defense; improve the 15.
- **Instruction clarity.** The tutorial is clear and well paced (5 steps, Enter to continue, hints that never give the answer). In later rooms the intro tips and objectives say what to do. The case note label "CASE NOTE" is clear.
- **Understandability.** The language is simple and consistent: short sentences, bolded key terms, Taglish translated. Suitable for 1st–4th year IT students. Some explanations may feel basic to cybersecurity majors (e.g. "Phishing is a fake message…"). That's acceptable for awareness, but expect a panelist to ask whether it's challenging enough for cybersecurity students.
- **Feedback and rewards.** Strong: points, speed bonus, stars, unlock, clue checklist, consequence card, recovery. The 50% unlock threshold is forgiving; 3 stars needs every answer right.
- **Difficulty curve.** The context progresses well (home → office → ops room → lab → campus) and the puzzle complexity peaks in Room 4. The **question difficulty doesn't rise**, because the late rooms give the answers away. After the W1/W3 fixes, Room 5 will play as intended.
- **Level identity.** Good. Unequal content per room isn't a problem, and each room has a distinct "verb" (check your life / guess / authenticate / follow procedure / report).

## 7. Capstone Readiness Assessment

| Criterion | Status | Comment |
|---|---|---|
| Title alignment ("Think Before You Click") | ✅ | Every room rewards checking before acting. Legitimate items prevent "click nothing" paranoia. |
| Objectives alignment (manuscript 1.4.2) | ✅ mostly | 5 rooms × 3 questions, 10 curriculum + 4 GCash/CC + 1 legitimate, tutorial, hints, shuffle, evidence citation and classroom all match the manuscript's scope text. ⚠ Objective 6 "progressively more challenging" is weak in play (W4). ⚠ Objective 1 says the questions are "subject to expert validation", but the completed validation covers a *different* set (W2). |
| Target users (CCS students and teachers, UPHSL Biñan) | ✅ | Content is localised to the school and to student life. Teacher features exist (not audited here). The difficulty may be low for cybersecurity majors, so be ready to defend "awareness" as the goal. |
| Learning progression | ⚠ | Story and puzzle progression yes; question difficulty no (see §6). |
| Feedback | ✅ | A strength of the project. |
| Assessment | ⚠ | The scores measure in-game decisions, and answer leakage inflates them. The manuscript evaluates functionality/usability/UX (fine), but panels often ask "how do you know they learned?". First-attempt accuracy per question from the classroom data is your existing answer. Don't claim learning gains you didn't measure. |
| Content accuracy | ✅ | No wrong correct answers found. A few claims need a citation (banks and SMS links; official PH reporting channels). |
| Completeness for demo | ✅ with caveats | All five rooms have content, gating and citations. Fix the stale Room 4 welcome email before demoing Room 4. Room investigation progress is saved locally only, which the manuscript already states. |
| Validation evidence | ⚠ | Strongest panel risk. See priority 1. |

### Likely panel questions and criticisms

1. "Your validator approved B01–B40. Which of those are actually in the game?" (Answer honestly: 4 of 15. Then say what you did about the other 11.)
2. "Where is the curriculum-question validation result the manuscript says is pending?"
3. "The help-desk notes tell the player exactly what to do in GC3. What is the question testing?"
4. "You claim progressively challenging levels. Why is Room 5 easier than Room 4?"
5. "In Room 2 the player guesses a coworker's password and logs in. Isn't that teaching unauthorised access?"
6. "Your target users are cybersecurity students. Isn't 'a fake parcel text is a scam' too basic for them?"
7. "How do you measure learning, not just usability? Did you do a pre-test and post-test?"
8. "Why use the real GCash brand? Do you have permission? Why are the other brands fictional?"
9. "What do the stars and points mean educationally? Can a student pass by guessing?" (Unlock is 50%, and SCAM/LEGIT items are 50/50 guesses.)
10. "The scenarios use `.example` domains. Is that realistic enough for students to transfer to real life?" (Defensible: it's a safety choice, and the look-alike patterns are what transfer.)
11. "Your Significance section mentions fake online sellers. Where is that in the game?"
12. "Which syllabus topic does GC1 come from? 'Mobile Device Forensics' seems a stretch."
13. "What happens if a student gets a question wrong: do they learn the right answer, or just lose points?" (Strong answer available: consequence card + re-check.)

## 8. Priority Improvements (ranked, all text-only or process-only, no new features)

1. **Close the validation gap (process, not code).** Before the defense, send the 11 non-B in-game items (E02, E03, L01, E09, M01, M04, M08, M09, M10, H07, H09) to the validator as a short supplementary form. Or, where a B-item is a twin, swap it in (M10 → B12). In the manuscript, state exactly which in-game items are validated and when. *Highest value, lowest effort.*
2. **Stop the evidence from stating answers (text edits in `RoomPuzzleContent.cs`).** Rewrite the Room 5 help-desk notes and scholarship notice, the Room 2 IT bulletin, the Room 3 bank letter and the Room 3 poster line so they give **facts**, not rules. Remove or shorten the case notes that duplicate room evidence (E02, L01, M01, GC1, M08, CC3). This restores real judgement and the Room 5 difficulty.
3. **Fix the weak distractors** in M04, M09, M10 (or swap to B12), GC3 and E03 (question bank text). Avoid making the correct option the longest every time.
4. **Fix the stale and inconsistent text:** `l4_old_welcome` (final case terminal), `l3_old_welcome` (case-files computer), the M09 opening vs the voicemail, and a reason for the card records in Room 4.
5. **Add one permission sentence to the Room 2 intro** (IT asked you to test the password; Dana agreed) and one "bad habit" sentence to the Room 1 PIN note.
6. **Align the difficulty labels with reality** after fixes 2–3, or relabel honestly. Make sure the manuscript's "progressively more challenging" claim refers to what the rooms actually do (context and procedure complexity) as well as the labels.
7. **Optional, content-only:** swap one Room 2 question for B16 (password reuse) so the room's puzzle lesson is assessed, and mention fake online sellers in the manuscript only where the game or reserve really covers them.
8. **Manuscript notes:** cite a BSP/bank advisory for "banks don't send links by SMS", verify and name the official PH reporting channels in GC3, add a one-line GCash trademark/educational-use disclaimer, and tighten the weak curriculum references (your own `Validation_Review_Notes.md` already lists them).

Things to **keep exactly as they are:** the evidence-gating design, the Room 3 two-factor sequence, the Room 5 QR sticker, M01, H09, CC2, the tutorial flow, the feedback and re-check loop, the localisation and the three legitimate items. Do **not** add new rooms, mechanics, mini-games or question counts before the defense.

## 9. Final Verdict

**Nearly Ready.**

The game is complete enough to demo, coherent, accurate and well matched to its title, scope and target users. The remaining problems are content problems, not engineering problems: answers given away by evidence, weak distractors, a validation set that doesn't match the in-game questions, and a few stale lines. All of them can be fixed with text edits and one validation round, without touching mechanics or scenes.

---

### "If you were one of our capstone panelists, would you consider the current Scam Sense game ready?"

**Honestly: yes for demonstration, not quite yet for defending it as a validated learning tool.** As a panelist I would pass the game on functionality and design. The evidence-gated investigation, the two-factor locker and the QR sticker room are genuinely good educational design, the content is accurate and localised, and the feedback loop is better than most capstones I would see. I would *not* accept it without revisions for two reasons I would raise in the room. First, the questions you validated (B01–B40) are mostly not the questions in the game: only 4 of the 15 are covered. Second, in the later rooms the evidence tells the player the answer, so neither the scores nor the "progressively more challenging" claim are convincing. Fix priorities 1–4 above, which are text edits and one supplementary validation form, and I would consider Scam Sense **ready and defensible**. As it stands today, I'd expect a "passed with revisions" outcome rather than a rejection.

---

## 10. Changes Applied (4 Dec 2026, priority fixes 2–4)

Only text was changed. No mechanics, scenes, scoring or question IDs changed, and nothing was committed.

**Files:** `Assets/Resources/Content/question_bank.json` (contentVersion → `2026-12-04.1`), `Assets/Editor/EscapeRoom/RoomPuzzleContent.cs`, `Assets/Puzzles/Level2-5_PuzzleSet.asset` (edited to match the .cs; checked identical to what `RoomPuzzleContent.Fill` now generates), `Assets/Levels/Level1-5_*.asset` (rebaked with Tools > Scam Sense > Content > Bake Fallback).

### Priority 2: evidence and case notes no longer state the answers
| Where | Before | After |
|---|---|---|
| Room 2 IT bulletin (E09) | "Real warnings come from your antivirus app… Never call a number on a pop-up" | Fact only: the office antivirus is SecureShield, alerts appear in the taskbar corner, IT is ext. 2000 |
| Room 3 bank letter (M08) | "…We never send links by text…" | "Our only website is examplebank.example, and our app is ExampleBank Mobile" |
| Room 3 poster (CC2) | "Never share a one-time code, not even with IT" | "STOP - CHECK - VERIFY. Think before you click." (the badge SMS warning stays: real OTP texts say it) |
| Room 5 scholarship notice (H07) | "We never ask for your MPIN or a selfie with your ID" | "Official scholarship forms are posted only on the student portal. Contact: scholarship@uphsl-binan.example." |
| Room 5 help-desk notes (GC3) | The correct answer, word for word | What happened: fake "GCash rewards" pages; money left accounts within an hour of typing the MPIN |
| Case notes E02, L01, M01, M08, CC3 | Repeated the room evidence | A pointer to the room evidence ("Use what you found in your room (Notebook: N)", "Check today's IT tickets…", "Check your card records…") |
| Case note GC1 | Said verification was already done | Keeps "You use GCash every week", then points to the office evidence |
| Hints and clue findings for E02, L01, M01, M08 | Referred to "case notes/case files" | Refer to the actual evidence (order list, library slip, IT help-desk log, bank welcome letter) |
| E02 link clue | "starts with http (not secure)" was a key clue | "Not the courier's own site", with a note that a padlock/https wouldn't make it safe either |
| Citations (shown after answering) | | Updated to match the new evidence |

### Priority 3: weak distractors replaced
| ID | New wrong options (correct answer unchanged unless noted) |
|---|---|
| E03 | "Denial-of-service attack" → "Spam (unwanted advertising)" |
| M04 | Wrong-number text; a real emergency from Migs on a borrowed phone; a smishing text that installs malware. Question now asks "What is this?". The explanation names **impersonation** (a kind of social engineering), the same term as the correct option, and says why the distractors don't fit |
| M09 | Log it then send to the personal email; verify by asking the dean's birthday; read the new password to the caller. Correct option shortened to "Call the dean back on the official number first; resets go only to the school account". The four "what happens next" outcomes were rewritten to match |
| M10 | Older Word format that only converts; a normal warning for every USB file; a read-only lock |
| GC3 | Change MPIN now and report tomorrow; call the number to ask for it back; reinstall the app. The explanation now covers why each fails and names the CICC hotline (1326), PNP Anti-Cybercrime Group and NBI Cybercrime Division (**verify these before the defense**) |
| CC3 | Explanation adds that "we will never ask for your PIN" proves nothing on its own |

### Priority 4: stale and inconsistent text
- `l4_old_welcome`: no more "evidence wall", "network analysis station" or "final case review terminal"; it now describes the custody procedure, the records cabinet and the staff directory.
- `l3_old_welcome`: no longer promises a case-files computer full of records; it says to search the room.
- M09 now follows up the help desk's voicemail ("The caller calls back…"), matching the Room 4 voicemail.
- M10 now describes the USB drive left on a desk with the "Grades file from the professor?" note (it used to say email attachment), matching the Room 4 evidence locker. The activity window title, item and clue were updated with it.
- Room 4 records cabinet: it's now "your own drawer" where you keep bank papers, and the evidence is called "Your card records".
- Staff directory: the dean's email is `reyes@uphsl-binan.example` (it was `uphs-school.example`), the same school domain used elsewhere.
- M04: the text now starts "Insan" (cousin), not "Ma" (Mom), because the Room 3 family photo says Migs is your cousin.

### Checks run
- Question bank validator: 0 errors, 0 warnings.
- Puzzle set validator: all five rooms OK (solvable, references valid).
- All five level assets resolve to the same messages and inbox as the bundled bank, which is what `QuestionBankTests.ExistingLevels_PlayExactlyAsBefore` and `LevelDataTests.Rooms_MatchTheValidatedQuestionBank` check. The full EditMode suite could not be started remotely: **run it in Unity (Test Runner) before committing.** No test asserts any of the changed strings.
- Not play-tested in the rooms.

### Still to do
- **Live Supabase question bank:** signed-in players download the cloud copy, which still has the old text. The changed rows (E02, E03, L01, M01, M04, M08, M09, M10, GC1, CC3, GC3 and the two welcome inbox messages) need updating there too.
- **Validation records:** M04, M09, M10 and E03 (curriculum set) and GC3 and CC3 (B36 and B35) changed wording or options since they were prepared for validation. Mention this in the supplementary validation form (priority 1).
- The docs `Docs/Curriculum_Question_Bank.md` and `Assets/Editor/CurriculumQuestions.json` (the legacy migration source) still have the old wording. That's intentional, because they record what was submitted.
