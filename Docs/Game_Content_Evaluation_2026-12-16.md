# Scam Sense: Game Content Evaluation and Improvement Proposal

**Date:** 16 December 2026
**Reviewer roles:** senior game designer, cybersecurity educator, educational content specialist, capstone panelist
**Build reviewed:** branch `release/v0.2.0`, commit `61cebb0`, plus the uncommitted working tree
**Method:** read-only. I read the question bank (`Assets/Resources/Content/question_bank.json`, contentVersion 2026-12-06.1), the presentation list (`question_scenes.json`), the five room investigations (`Assets/Editor/EscapeRoom/RoomPuzzleContent.cs`, `Assets/Puzzles/Level1-5_PuzzleSet.asset`), the level assets, the cutscene captions, the draw logic (`LevelContentResolver.cs`), the scoring rules and the earlier audit (`Docs/Content_Audit_Report.md`, 4 Dec).
Nothing in the project was changed. This file is the only thing written.

Every statement in "Existing" sections was checked in the files. Everything under "Proposed" is a recommendation and **does not exist yet**.

---

## A. Overall Game Content Evaluation

Scam Sense has two strong halves that no longer fit together.

1. **The question bank is good.** It has 54 questions (53 in rooms, 1 in reserve). They are short, accurate, written for Filipino students (GCash, PinoyBank, ₱, Taglish wrong-send text), and most are traced to a source: NIST SP 800-12, the school handbook, or the Data Privacy Act. 34 Source-Based items are expert-approved, and 16 Curriculum Set 2 items are approved by the professor.
2. **The rooms are good investigations.** Examples: guessing Dana's weak password from the cat photo and calendar, a real two-factor locker (badge + texted code), and a chain-of-custody routine for a seized USB drive.

**The main problem is that the questions and the rooms were built for each other, and then the questions were swapped.** On 6 December (commit `d296efd`), the rooms began drawing random validated questions into numbered "slots". The room evidence was written for the old questions (E02, L01, M01, M04, M08, M09, M10, GC3), and those were removed. So most evidence now proves nothing, and "cite your evidence" is switched off: every room's citation list is empty. The player searches a room, a notice says "Something new just arrived", and the question that appears usually has nothing to do with what they found.

As a result, the game plays as **an escape room with a quiz attached**, not as an investigation. This is fixable without new levels or new mechanics, and it is the most important thing to fix before the defense.

**Overall rating, content only:**

| Area | Rating | Why |
|---|---|---|
| Accuracy | Good | Explanations are correct and sourced |
| Realism and local relevance | Good | GCash, SIM swap, fake support pages, renting e-wallet accounts |
| Critical thinking | Fair | Too many definition questions and obviously wrong distractors |
| Question–investigation link | **Weak** | Evidence no longer matches the questions drawn |
| Difficulty progression | Fair | Steps up by level, but several "Hard" labels are easy questions |
| Story | Fair | A clear arc in the cutscenes, but questions are third-person vignettes outside it |
| Scam vs real balance | **Weak** | 2 real messages out of 54 |

---

## B. Strengths of the Existing Game

1. **Sourced, validated content.** Each question has an explanation, feedback, a hint, a learning objective and a `curriculumRef`. B30, for example, cites NIST SP 800-12 Sec. 4.1.1 on fake customer-service accounts. Few student games can show this.
2. **Local and current scams.** Examples: GC2, the Taglish "napadala ko sa maling number" wrong-send scam; B31, SIM swap shown as "No SIM" and then an MPIN change; B39, renting a verified e-wallet (a money-mule recruitment); C19, OAuth consent abuse ("StudyHelper AI"); C20, reconnaissance for spear phishing. These go beyond "spot the typo".
3. **Questions about the right action, not only labels.** GC2 (check the app's history before refunding), CC2 (hang up and call the number on the card), B19 (change password and report), B15 (isolate, report, restore from an offline backup) and C17 (follow verification even when the Dean pushes) teach behaviour.
4. **Investigation mechanics that teach in themselves.**
   - Level 2: the player guesses `Mochi2019` from the desk. That is a direct, memorable lesson on guessable passwords.
   - Level 3: the badge (something you have) plus a texted code (something you know) opens the locker. The SMS says "Staff will NEVER ask you for this code."
   - Level 4: stamp the custody form, open the locker, read the USB only on the offline analysis laptop.
   These are the best ideas in the game.
5. **Good supporting systems.** Choices and question order are shuffled each attempt, and a run never draws two questions from the same `conceptGroup`. Level 1 has no timer. Wrong answers get an explanation card and one re-check for partial points. 29 questions are presented as calls, chats, browser pages or emails instead of a plain sheet.
6. **A clear story arc in the cutscenes.** Home → Dana's office → the 10:02 calls → the bait USB and fake dean → the campus attack. The ending ("The post. The sticker. The fake page. One group.") ties the five cases together.

---

## C. Weaknesses and Content Gaps

### C1. Critical: the room evidence no longer matches the questions

Questions are drawn at random per slot (`slot1`…`slot7`). The evidence was written for questions that are gone. Checked against the current bank:

| Room | Evidence the player collects | A matching question in the bank? |
|---|---|---|
| 1 | Library slip; online order list ("no orders this month") | **None**: written for the courier text E02 and library email L01, both removed |
| 1 | — | CC1 "card ending 4821 charged ₱18,450" is in Level 1, but the card-4821 records are in **Room 4's** cabinet |
| 2 | IT ticket log: trusted domain `novacloud.example` | **None** (old M01) |
| 2 | IT bulletin: antivirus is SecureShield, alerts in the taskbar | **None in Level 2**: the fake virus pop-up (C03) is in Level 1 |
| 2 | To-do list: GCash verification done last year | GC1 (GCash "verify within 24 hours"): **matches**, when drawn |
| 3 | ExampleBank welcome letter ("our only website is examplebank.example") | **None**: the questions use "PinoyBank" or "your bank" |
| 3 | Family photo: cousin Migs, call him to check | **None** (old M04 "new number" family scam) |
| 3 | Badge, texted code | CC2, B40, C02, C08, B07: **matches**, when drawn |
| 4 | Card records: yourbank.example, card 4821, this month's spending | **None in Level 4** |
| 4 | USB `Grades_Final.docm` | B11 (`Grades_Update.docm` by **email**): close, Hard, drawn about half the time |
| 4 | Voicemail from the "Dean", staff directory | C17 (help-desk Dean pretext): **matches**, Hard, drawn about half the time |
| 5 | Scholarship post | C13 (scholarship form asking for an ATM PIN): matches, drawn about 3 times in 5 |
| 5 | QR **sticker** over the canteen poster | **None**: no QR question exists anywhere in the bank |
| 5 | Help-desk notes on fake "GCash rewards" pages | B40 is about the same thing, but it is in **Level 3** |

So in a typical run, most of the evidence a player reads is never used. The 4 December audit fixed "evidence gives away the answer", but that was for the old questions. `EvidenceCitations` and `RoomPuzzleContent.Cite()` still exist, but no room calls `Cite()`, so the "cite your evidence" step never appears.

**Why it matters to a panel:** the title promises an investigation, and the methodology probably describes evidence-based decisions. If a panelist opens a drawer, reads "no online orders this month", and is then asked "Which security goal does ransomware break?", the investigation looks like decoration.

### C2. Critical: almost everything is a scam

- Only **B13** (portal maintenance) and **B33** (GCash receipt) are real messages. That is 2 of 54.
- 6 of the 8 "Scam or Legitimate" items are scams. A player who always answers "scam" passes those.
- Real life is the opposite: most messages are real, and the skill is telling them apart.
- The earlier bank had more real items (L01, M01, CC3), but they were removed with the unvalidated set. Level 1 draws 3 easy questions from 8, so a player may meet **no** real message in the whole tutorial.

### C3. High: the answer can often be guessed without reading

- In **about 36 of the 46 multiple-choice questions, the correct choice is the longest one.** Examples: B17 (172 characters against 30–62), B39 (152 against 32–44), B15 (128 against 35–55).
- Many distractors are not believable:
  - B07: "It stops all scams forever"
  - B40: "Her phone was too old", "The promo page was slow"
  - B16: "Admin accounts cannot open email"
  - B39: "Accept, because it is easy money"
  - B15: "Pay right away, because paying always returns the files"
  - B27: "Post a screenshot of the OTP"
  - C06: "Nothing; delete the chat so you can forget about it"
- For BSIT cybersecurity students, this makes most items a test of reading length and common sense, not of judgement.
- Constraint: these are validated wordings. Changing them means a supplementary validation round (see H).

### C4. High: too many terminology questions, and repetition

- About 10 questions ask for a name: B23 "What is this called?", B01, B12 "What type of malware?", C01, C08, C15 "Which risk treatment strategy?", C20, and the CIA set.
- There are **four "which security goal was broken"** questions: C01 Integrity, B25 Confidentiality, B34 Integrity, B06 Availability.
- There are **three padlock/https** questions: C10, B32, B05. B05 ("at minimum it starts with https://") sits in Level 5 as "Hard" after Level 4 has already taught that the padlock proves little.
- Terminology is valid for BSIT, but these items do not use the investigation, and several sit in the final levels where judgement should be hardest.

### C5. High: difficulty labels do not match the questions

- Labelled **Hard** but easy: B05 (https), B06 (ransomware → availability), B12 (free app sends contacts → trojan).
- Labelled **Easy** but harder: C01 (an edited payment screenshot → **integrity**, an abstract mapping).
- Because the draw picks by label (Level 5 draws 4 Hard), mislabels decide what the final level feels like.

### C6. High: the questions don't happen to the player

- Many items are third-person vignettes from other people's lives: "Mika gets a call", "Ana uses an administrator account", "Paolo plays a game", "Jenny left the student council", "Leo downloads an app".
- They appear as "Case Review" sheets in a room where the player is supposedly investigating one case: Dana's account, the 10:02 calls, the USB drive.
- Only 29 of 54 have a phone/computer presentation, and 25 remain plain case files.
- The `activity` and `consequence` fields are empty for every current question, so all wrong-answer cards are generated generically.

### C7. Medium: scoring rewards speed in a game called "Think Before You Click"

- Levels 2–5 give a speed bonus. Level 5's `speedBonus` is 30.
- The "Rapid Response" achievement requires every answer correct **at full speed**.
- A panelist may point out that the scoring rewards the behaviour the game warns against.
- The investigation itself earns nothing: points come only from questions.

### C8. Medium: missing topics that the rooms already hint at

- **QR phishing (quishing):** Room 5's sticker, with no question.
- **USB baiting / found drives:** Room 4's locker, while B11 is about an email.
- **Reporting channels:** GC3 named CICC 1326, PNP-ACG and NBI and was removed. Now only C06 (keep evidence) and B19 touch reporting.
- **Family/friend "new number" impersonation:** Room 3's Migs photo; M04 was removed.
- **Delivery/courier smishing:** Room 1's order list; E02 was removed. This is one of the most common texts students receive.
- **Topics with no room hint:**
  - Job/task scams ("like and earn", paid reviews), very common among students
  - AI voice cloning / deepfake calls
  - Online lending apps that harvest contacts (local, and a Data Privacy Act case)
  - Investment/crypto "double your money" schemes
  - Password managers and account recovery

### C9. Medium: documentation inconsistencies a panel could find

- `Docs/Scoring.md` says Level 1 unlocks at 325 and lists 5/7/6/8 messages. The level assets now say 150 to unlock and 3/4/5/6/7 questions.
- Level 2–5 briefings and all `learningSummary` fields are empty in the bank; the level assets fill the briefings.
- The level lessons promise things the draw may not deliver. Level 4's lesson "Don't enable content on unexpected files" only appears if B11 is drawn.
- Validation: under `playRule: EitherApproved`, the B-set has expert approval only and the C-set has professor approval only. No item has both. Be ready to explain this rule.

---

## D. Level-by-Level Evaluation

### Level 1: The First Case (home office, tutorial)

**Existing.**
- The player searches the bedroom (jacket, drawer, photo), finds the PIN note and unlocks the computer.
- It draws 3 Easy questions from 8: B23, CC1, B13, B33, GC2, C03, C04, C06. The first is always B23 (name the fake bank page).
- There is a guide, and no timer.

**Weaknesses.**
- The order list and library slip are orphans (C1).
- The first question is terminology ("What is this called? Phishing"), which is the weakest possible start for a "look at the evidence" game.
- CC1 (card 4821) has its evidence two rooms later.
- A run may contain no real message.

**Proposed improvements.**
- Bind the slots: slot 1 (after the drawer) draws from {CC1, GC2, B33}, which are "check against what you really did" items. Slot 2 (computer unlocked) draws from {B13, C03, C04}.
- Move the card-4821 records into the Level 1 drawer next to the order list, as **text-only** evidence: "Card ending 4821: last purchase ₱540 at the canteen." CC1 then becomes a real deduction.
- Make the first question CC1 or B33 instead of B23, so the tutorial teaches "compare with your own records" first and the name second.
- **New (needs validation):** a courier text ("your parcel is on hold, pay ₱45") that the order list disproves. This restores what the room was built for.

**Difficulty:** Easy. **Learning outcome:** check a message against your own records before acting; know that real notices ask for nothing secret.

### Level 2: The Investigation (covering for Dana)

**Existing.**
- Guess Dana's password (`Mochi2019`), read the IT bulletin, the to-do list and the IT ticket log.
- It draws 3 Easy + 1 Medium from 12, covering passwords, social engineering, links and GCash.

**Weaknesses.**
- The best mechanic in the game (the guessable password) is only tied to B03 by chance.
- The NovaCloud trusted domain and the SecureShield bulletin are orphans.
- C01 (integrity of an edited screenshot) and C05 (fake ayuda post) don't fit "Dana's account" at all.

**Proposed improvements.**
- Bind slot 1 (after the password) to the password group: {B03, B16, B14}. This turns "you just broke a weak password" into "now pick a strong one".
- Bind the IT ticket log to the link/phishing group {B04, B02, B20}. Rewrite the log entry (text only) as "Today: 3 staff reported a fake 'class schedule' email; real portal is portal.yourschool.edu.example". B04 then needs that evidence.
- Bind the to-do list to GC1.
- Move the SecureShield bulletin's job to the C03 fake-virus pop-up, or move C03 into Level 2.
- **Story beat (proposed):** someone *else* is trying to sign in as Dana (the opening cutscene already says so), so the room ends with a "who is trying to get in" call (B01/C07).

**Difficulty:** Easy to Medium. **Learning outcome:** strong, separate passwords; least privilege; check where a link really goes; refuse anyone who asks for a password.

### Level 3: The Digital Trap (cyber-ops room)

**Existing.**
- Find the badge, scan it to get a texted code, open the two-factor locker (call log), then read the bank letter and the family photo.
- It draws 1E + 3M + 1H from 11 OTP/2FA/account items.

**Weaknesses.**
- This room has the best theme–question fit (the OTP and 2FA items match the locker).
- But the ExampleBank letter and the Migs photo are orphans.
- C15 (risk treatment strategy) and B25 (shoulder surfing → confidentiality) are off-theme.

**Proposed improvements.**
- Bind slot 3 (phone rings after the badge scan) to {CC2, B30}, the fake bank caller and fake support page.
- Make the bank letter evidence say "PinoyBank" so the letter supports CC2 and B30.
- Bind the locker slot to {B07, C08, B40}.
- **New (needs validation):** restore a family "new number" scam that the Migs photo disproves. Also add one **real** OTP/bank message (for example, a genuine login alert you triggered yourself by scanning the badge) so the player must tell real from fake in this room.
- Move C15 to Level 5 (incident and risk) or into reserve.

**Difficulty:** Medium. **Learning outcome:** an OTP is a key; 2FA protects only while the code stays secret; verify bank contacts through the number on the card.

### Level 4: Digital Forensics Lab

**Existing.**
- Stamp the custody form, open the locker, analyse the USB on the offline laptop, play the voicemail and check the directory.
- It draws 4M + 2H from 10: CIA, padlock (×2), VPN, malware, the help-desk Dean.

**Weaknesses.**
- The two strongest story items (the USB drive and the Dean voicemail) are each drawn only about half the time.
- The card records in this room are orphans.
- Two CIA questions and the trojan definition add little.
- Chain of custody is taught but never assessed.

**Proposed improvements.**
- Bind the sandbox-laptop slot to {B11, B12} and the voicemail slot to C17. Then every run assesses the two things the player just investigated.
- **New (needs validation):** a found-USB question: "You find a USB labelled 'Grades' in the hallway. What do you do?" This is baiting, distinct from B11's email.
- **Proposed small assessed step:** after the custody routine, one question on *why* the drive is opened on an offline machine. It is relevant to BSIT cybersecurity students and uses what they just did.
- Move the card-4821 records to Level 1 (see above), and use the cabinet for the staff directory or the custody log instead.

**Difficulty:** Medium to Hard. **Learning outcome:** don't plug in or enable unknown files; a padlock proves encryption, not identity; follow verification even under pressure.

### Level 5: The Compromised Campus Network (MacLab, finale)

**Existing.**
- Collect three reports (scholarship post, QR sticker, help-desk notes on fake GCash rewards), file them, then a student reports a loss.
- It draws 3M + 4H from 12: privacy, remote access, account renting, evil twin, ransomware, zero trust, OAuth, reconnaissance.

**Weaknesses.**
- The finale's three reports are the case, yet only the scholarship one has a question. The QR sticker has none in the bank, and the "rewards page" one is in Level 3 (B40).
- The final beat, "a student just lost money", has no question since GC3 was removed.
- B05 (https minimum) is not a finale question.
- The finale never asks the player to **connect** the three reports, even though the closing cutscene says they are "one group".

**Proposed improvements.**
- **New (needs validation):** a QR sticker question (what the lifted sticker means and what to do), and a "student lost money, what now?" response question. Restore GC3's content with re-verified hotline details: CICC 1326, PNP-ACG, NBI.
- Bind the scholarship slot to C13 and the drop-box slot to the new loss-response item.
- Move B40 here, or bind a reserve "rewards page" item.
- **Proposed case resolution (see F):** the player builds a short incident report from the three reports. This is the capstone moment the room is built for.
- Move B05 to Level 4 or into reserve, and keep C18, C19, C20 and B15 as the hard finale questions.

**Difficulty:** Hard. **Learning outcome:** recognise a coordinated campaign, verify through a separate channel, report through the proper channels, and respond to a real loss.

---

## E. Recommended New Content and Scenarios

Only topics that fit "think before you click" for UPHSL students, and preferably ones a room already sets up. All of these are **new** and would need validation.

| Priority | Topic | Scenario (short) | Room | Why |
|---|---|---|---|---|
| Critical | **Real (legitimate) messages** | 4–6 genuine items: a real OTP you triggered, a real bank alert matching your records, a real portal notice, a real GCash receipt | All | Fixes C2; teaches verification instead of suspicion |
| Critical | **QR phishing** | Sticker over the canteen QR leads to a fake "GCash pay" page | 5 | Evidence already exists; very common locally |
| Critical | **Reporting and recovery** | Student lost money: contact GCash in the app, report to CICC 1326 / PNP-ACG, keep evidence | 5 | The finale's own story beat; strong "what to do" outcome |
| High | Courier/delivery smishing | "Parcel on hold, pay ₱45" against an order list with no orders | 1 | Evidence already exists; the most common student text |
| High | Family "new number" scam | "Insan, new number ko 'to, send load" against the Migs photo | 3 | Evidence already exists; local Taglish |
| High | USB baiting | Found "Grades" USB in a hallway | 4 | Evidence already exists |
| High | Job/task scam | "Earn ₱500/day liking videos, pay ₱300 to unlock tasks" | 2 or 5 | Very common among students |
| Optional | AI voice-clone call | "Your cousin's voice" asks for an urgent transfer | 3 or 5 | Current threat; teaches a call-back code |
| Optional | Online lending app permissions | Loan app asks for all contacts and photos | 5 | Data Privacy Act; pairs with C19 |
| Optional | Password manager / unique passwords | Follow-up to Dana's password | 2 | Gives a practical fix, not only a warning |

---

## F. Suggested Gameplay and Investigation Improvements

All of these reuse existing systems: the puzzle gates, `EvidenceCitations`, `QuestionScenes`, `WrongAnswerConsequences` and the drop box. None adds a new level or mechanic family.

1. **Bind each slot to a concept pool (Critical).** Instead of "slot 2 = any Easy question", use "slot 2 = one of {GC1, B04, B02}". The draw stays random (re-playability and validation intact), but the question always matches the evidence that opened it. In data this is a list of allowed `conceptGroup`s per gate. `LevelContentResolver` already draws by group.
2. **Turn citations back on (Critical).** For each bound slot, add `Cite()` entries in `RoomPuzzleContent.cs`, so after answering the player sees "Your order list proves it: you ordered nothing." This is already built and tested; it only needs data.
3. **Rewrite the room evidence to match the current pool (Critical, text only).** For example, ExampleBank → PinoyBank; move the card records to Room 1; replace the NovaCloud ticket with the schedule-email ticket.
4. **Make one question per room require evidence (High).** At least one question per room should be impossible to answer from the text alone, such as CC1 with the card records ("₱18,450 at ONLINESHOP-PH, but your last purchase was ₱540 at the canteen"). That is what separates an investigation from a quiz. The answer stays in the evidence, never in the question.
5. **Add a case resolution step per room (High).** After the last question, show a short "case report" card in the drop-box/HUD style.
   - The player picks: (a) what the attack was, (b) which evidence proved it, (c) the right response.
   - It uses only what they found. Level 5's version links the three reports into one campaign.
   - Award it modest points, or only XP if score thresholds must not change (the classroom pass marks are stored in Supabase).
6. **Score investigation, not speed (Medium).** Options: replace the speed bonus with a "careful investigator" bonus (all key clues inspected, or evidence cited correctly). Or keep the speed bonus but rename "Rapid Response" and stop it requiring full speed. This removes the "think before you click" contradiction.
7. **Give the 25 plain "Case Review" questions a scene (Medium).** `question_scenes.json` is presentation-only and does not alter validated text. Third-person items (Mika, Paolo, Jenny) can be framed as "a case file on the desk" or "a student's report", so they fit the investigator fiction.
8. **Write a consequence per bound question (Optional).** The `consequence` fields are empty. A specific outcome ("you read the OTP: ₱25,000 left the card") is more memorable than the generic one.

Avoid: more lock types, more codes, or longer searches. Each room already has 3–5 puzzle steps, which is the right amount.

---

## G. Educational Value and Learning Outcomes

| Check | Finding |
|---|---|
| Alignment with cybersecurity awareness | Strong. Every question is awareness-level and practical |
| Relevance to BSIT students | Good. CIA, risk treatment, OAuth, reconnaissance and zero trust suit BSIT; custody fits the cybersecurity track |
| Accuracy | Good. No factual errors found. Re-check before the defense: any hotline numbers you restore (CICC 1326 etc.) and "SMS OTP is less secure than an app" (B14, true per NIST SP 800-63B) |
| Learning outcomes | Clear per level (`lessons`), but **not guaranteed**: a lesson is only taught if its question happens to be drawn. Binding slots (F1) fixes this |
| Suitability | Easy–Medium items fit 1st–2nd year. For 3rd–4th year cybersecurity students, Levels 1–3 will feel easy; the Level 4–5 Hard items are the right level |
| Effectiveness as game-based learning | The mechanics (password guessing, 2FA locker, custody) are effective. The quiz layer is effective only when it connects to them, which today it mostly doesn't |
| Teachers | Teachers get the classroom, records and question-request tools. The content itself is student-facing, which is appropriate. Make sure the paper describes teachers as facilitators/evaluators, not players being trained |

**Before expert validation and user testing:**
1. Get both validations (expert and professor) for every item that will be in play, or explain `EitherApproved` in the paper.
2. Submit any rewritten distractors and all new items as one supplementary validation round.
3. Fix the difficulty labels and say so in the validation form.
4. Write a pre-test/post-test from the bound items, so the pilot measures what the rooms actually teach.

---

## H. Priority Improvements

### Critical: must be addressed
1. **Reconnect evidence and questions:** bound slots (F1), rewritten evidence text (F3), and citations turned back on (F2). *Why:* the game's identity is investigation, and today most evidence is unused.
2. **Add real (legitimate) messages:** at least 1 per room, 5–6 in total. *Why:* "always say scam" currently passes; real-world skill is discrimination.
3. **Give the finale its own questions:** QR sticker and loss response (with reporting channels). *Why:* the last level's story isn't assessed.

### High priority: strongly recommended
4. Fix the difficulty labels (B05, B06, B12, C01) and move off-theme items: B05 → Level 4, C15 → Level 5, B40 → Level 5.
5. Supplementary validation round: rewrite the weakest distractors and balance option lengths, so the correct answer is not the longest about 80% of the time.
6. One evidence-required question per room (F4).
7. A case resolution step per room (F5), at least in Level 5.
8. Restore the courier, family new-number and USB baiting items, whose evidence already exists.
9. Update `Docs/Scoring.md` and fill the empty `learningSummary`/briefing fields, so the docs match the game.

### Optional: additional enhancements
10. Replace or soften the speed bonus and "Rapid Response" (F6).
11. Scenes for the remaining plain Case Review items (F7).
12. Per-question consequences (F8).
13. Job/task scam, voice-clone and lending-app items.

---

## I. Recommended Development Roadmap

| Phase | Work | Touches validated text? | Size |
|---|---|---|---|
| **1. Reconnect (Critical)** | Slot → concept pool binding; evidence text rewritten for the current pool; `Cite()` entries; difficulty label fixes; move B05/C15/B40; update Scoring.md | No (labels and placement only; note them on the validation form) | Small–medium; mostly data in `RoomPuzzleContent.cs` and `question_bank.json`, plus one resolver change |
| **2. New content and validation** | Write 6–10 new items: real messages, QR, loss response, courier, new-number, USB baiting. Rewrite the weakest distractors. One supplementary validation round (expert + professor). Update live Supabase after approval | Yes; needs approval before play | Medium; mostly writing and validation turnaround |
| **3. Case resolution** | Level 5 incident-report step first, then the other rooms; decide scoring vs XP so classroom pass marks stay valid | No | Medium |
| **4. Polish** | Speed bonus / achievement change, scenes for plain items, per-question consequences | No | Small each |
| **5. Pilot** | Pre/post test from the bound items, student pilot survey (already drafted in `Docs`), fix what testers trip on | — | — |

Phase 1 alone fixes the most visible problem and needs no new validation. Do it first.

---

## J. Final Verdict as a Capstone Panelist

**Is the content sufficient?** For a pass, yes. It is accurate, sourced, locally relevant and validated, and the rooms contain three genuinely good teaching mechanics. That is more than most capstone games have.

**Is it defensible as an *investigation* game in its current state?** Not fully. A careful panelist who plays one room will notice three things:
- The evidence they read doesn't relate to the question they get.
- Nearly every message is a scam.
- The right answer is usually the longest option.

Each of these weakens the claim that players learn to *think before they click*. They learn instead that everything is a scam and the long answer is right.

**What would make it defensible:**
1. Every room's questions come from what the player found there (Phase 1). You can demo this live: "open the drawer, the order list proves the text is fake."
2. Real messages exist, so the game measures judgement, not suspicion.
3. The finale ends with the player resolving the case: connecting the three reports and responding to a loss.
4. One sentence in the paper on how questions were validated and why randomisation keeps validated text intact.

With Phase 1 and the Critical part of Phase 2 done, I would consider the content ready for the final defense and for user testing.

*No project files were changed. Awaiting approval before any implementation.*
