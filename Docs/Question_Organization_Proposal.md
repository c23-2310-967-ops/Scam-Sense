# Proposal: Organize Questions by Difficulty and Validation Status

**Status:** approved on 6 Dec 2026 ("Yes, build it") and built as section 0b (shuffled pools). Data structure as in section 2, except that verdicts live inside each question's content (Supabase: `content -> validation`) instead of a separate table; see Docs/ContentManagement.md §8 and supabase/migrations/20261206120000_question_validation.sql.
**Date:** 6 Dec 2026 · **Branch:** release/v0.2.0

---

## 0. Revised plan (6 Dec 2026, from your instructions): only validated questions, new counts

**What you asked for:**
- Remove the 30 curriculum Set 1 questions (E01–E10, M01–M10, H01–H10) from the game, because they have no validation record.
- Use these counts per level:

| Level | Easy | Medium | Hard | Total |
|---|---|---|---|---|
| L1 The First Case | 3 | – | – | 3 |
| L2 The Investigation | 3 | 1 | – | 4 |
| L3 The Digital Trap | 1 | 3 | 1 | 5 |
| L4 Digital Forensics Lab | – | 4 | 2 | 6 |
| L5 Mac Lab | – | 3 | 4 | 7 |
| **Total** | **7** | **11** | **7** | **25** |

**Rules I used to pick the questions:**
- Every question comes from a validated set:
  - **B** = expert-approved (Garcia, 3 Dec 2026)
  - **C** = professor "Retain as is" (Orozco, Set 2)
- Difficulty is the **validator's** rating.
- No question I edited after validation is used, and no two twins (same concept) are used.
- Each question fits its room's theme.
- The validated question, choices, answer and explanation are kept **word for word**. I only add game presentation: sender, clues, hint, and room evidence that never states the answer.

### Proposed questions per level

**Level 1: The First Case** (home, tutorial; check messages against your own week): 3 Easy

| # | ID | Question | Diff | Validated by | Replaces |
|---|---|---|---|---|---|
| 1 (tutorial, guided) | **B23** | Email link opens a perfect copy of the bank site asking for card number, expiry, CVV | Easy | Expert | E03 |
| 2 | **B22 (CC1)** | "[CARD ALERT] ₱18,450 charged" SMS on the card you didn't use this week | Easy | Expert | E02 |
| 3 | **B13** | School IT maintenance email from the address it always uses (**legitimate**) | Easy | Expert | L01 |

**Level 2: The Investigation** (office; Dana's weak password, IT tickets): 3 Easy + 1 Medium

| # | ID | Question | Diff | Validated by | Replaces |
|---|---|---|---|---|---|
| 1 | **B21 (GC1)** | GCash "temporarily restricted" SMS | Easy | Expert | (kept) |
| 2 | **B03** | Which password is the strongest? (ties to guessing Dana's weak password) | Easy | Expert | E09 |
| 3 | **B16** | Why use a normal (non-admin) account for daily work? | Easy | Expert | new |
| 4 | **B04** | Email "view your updated class schedule": what to check before clicking | Medium | Expert | M01 |

**Level 3: The Digital Trap** (badge, one-time-code locker, bank): 1 Easy + 3 Medium + 1 Hard

| # | ID | Question | Diff | Validated by | Replaces |
|---|---|---|---|---|---|
| 1 | **B31** | Phone shows "No SIM" for hours, then the e-wallet MPIN is changed (SIM swap) | Easy | Expert | new |
| 2 | **B28 (CC2)** | "Fraud Department" call asks you to read the 6-digit code | Medium | Expert | (kept) |
| 3 | **B07** | Why is password + authenticator code safer than a password alone? | Medium | Expert | new |
| 4 | **B30** | Fake "PinoyBank Support Team" page replies to your complaint | Medium | Expert | M08 / M04 |
| 5 | **B40** | Rina typed her MPIN **and** OTP on a fake promo page: why didn't the OTP protect her? | Hard | Expert | new |

**Level 4: Digital Forensics Lab** (seized items, sandbox laptop, voicemail vs. directory): 4 Medium + 2 Hard

| # | ID | Question | Diff | Validated by | Replaces |
|---|---|---|---|---|---|
| 1 | **C10** | `https://paylite-rewards-claim.example` has a padlock: what does it prove? | Medium | Professor | new |
| 2 | **B18** | Ex-council member's account still works and deleted files: which control failed? | Medium | Expert | new |
| 3 | **B19** | You typed your portal password on a phishing page 10 minutes ago: what first? | Medium | Expert | new |
| 4 | **B34** | Supplier invoice's bank account was secretly changed before it arrived | Medium | Expert | new |
| 5 | **B11** | `Grades_Update.docm`: "Click Enable Content to view your grades" | Hard | Expert | M10 |
| 6 | **C17** | Caller says he's the Dean, demands a password reset with no ID check | Hard | Professor | M09 |

**Level 5: Mac Lab** (scholarship post, QR poster, help-desk reports, respond to a loss): 3 Medium + 4 Hard

| # | ID | Question | Diff | Validated by | Replaces |
|---|---|---|---|---|---|
| 1 | **C13** | "Scholarship" form asks for ID photos, a selfie and your ATM PIN: which is disproportionate? | Medium | Professor | H07 |
| 2 | **B37** | "Refund team" asks you to install QuickHelp Remote | Medium | Expert | new |
| 3 | **B39** | Stranger offers ₱1,000 to "rent" your verified e-wallet | Medium | Expert | GC3 |
| 4 | **C18** | President's real account: "Send ₱8,000 now, can't call" (zero trust) | Hard | Professor | new |
| 5 | **C19** | "StudyHelper AI" on the real Google sign-in asks to read all mail and Drive | Hard | Professor | new |
| 6 | **C20** | Email using your org's public details asks you to "confirm attendance" (reconnaissance) | Hard | Professor | H09 |
| 7 | **B15** | Ransomware on your laptop, but you have an unplugged backup: what now? | Hard | Expert | new |

### What happens to the rest

- **E01–H10 (30), L01 and L02:** turned **off**. They are kept in the bank but never shown, with status **Pending**, so they could be validated later. Nothing is deleted.
- **CC3 (B35) and GC3 (B36):** moved to **Reserve**. Both were edited after validation, and GC3 was rated Easy.
- All other B and C questions are added as **Reserve**, with their real validation records, so the panel shows them.

### What it takes to build

- **Questions:** 22 questions written as full game records (`question_bank.json`). The validated wording stays as is.
- **Rooms:** `RoomPuzzleContent.cs` and `Level1–5_PuzzleSet.asset` need 25 question gates and 25 pieces of evidence.
  - These reuse each room's existing objects (drawer, desk, laptop, notice board…), so **no scene rebuild** is needed.
  - Star and unlock scores adjust to the new counts automatically.
- **Validation data and panel:** the fields, filters and play rule from sections 2 and 6.
- **Afterwards:** bake the fallback content, run the validators, and update the tests that check the room questions.

---

## 0b. Shuffled version (6 Dec 2026): each attempt draws from a validated pool

**What you asked for:** the validated questions are shuffled into the game, instead of every room always asking the same 25.

**How the draw works:**
- Each level gets its **own pool** of validated questions, chosen to match the room's theme.
- At the start of every attempt, the game **draws at random** the number of questions that level needs at each difficulty.
- A question belongs to only one level's pool, so **it never appears in two levels**.
- Questions from the same twin group are never drawn together.
- Only playable questions are drawn: Pending, Needs Revision and Rejected never are.
- Replays give different questions.

| Level | Draw | Easy pool | Medium pool | Hard pool |
|---|---|---|---|---|
| L1 | 3 E | **B23** (always first: guided tutorial), B22, B13, B33, B29, C03, C04, C06 | – | – |
| L2 | 3 E + 1 M | B01, B03, B10, B16, B20, B21, C01, C05, C07 | B02, B04, B14 | – |
| L3 | 1 E + 3 M + 1 H | B31, B38, C02 | B07 / C08 *(twins)*, B25, B26, B28, B30 | B17, B40, C15 |
| L4 | 4 M + 2 H | – | B18, B19, B34, C10 / B32 *(twins)*, C11 | B06, B11, B12, C17 |
| L5 | 3 M + 4 H | – | B09, B27, B37, B39, C13 | B05, B08, B15, B24, C18, C19, C20 |

That is 20 Easy, 20 Medium and 14 Hard: every validated question that I did not edit after validation. B35 and B36 stay in Reserve.

**Trade-off with the room puzzles:**
- Today each room gate waits for **one specific question**, and the room holds evidence written for that question.
- With a random draw, gates become **numbered slots**. For example, opening the drawer sends the 1st drawn question and unlocking the computer sends the 2nd.
- The facts a player needs come from the question's own **Context** line (most B questions already have one), not from room evidence written for that question.
- The room puzzles themselves (codes, locks, objectives) stay the same.

**Code changes:**
- `LevelContentRecord`: a `draw` setting (Easy / Medium / Hard counts).
- `LevelContentResolver`: draw at random per attempt, with the twin rule and only playable questions.
- `QuestionGate`: slot gates.
- `PuzzleDirector` / `PuzzleEngine`: map each slot to the question drawn for it.
- `RoomPuzzleContent` and the puzzle sets: slot gates in place of question gates.
- `question_bank.json`: the 54 questions and their pools.
- Plus the validation fields and panel from sections 2 and 6, the validators and the tests.

Teachers and admins can move a question to another level's pool, or change its difficulty, from the panel. The draw picks up the change with no code edits.

---

## 1. What I found

### 1.1 Validation records you sent

| Record | Who | Questions | Result | Missing from the record |
|---|---|---|---|---|
| `ScamSense_ValidationForm.pdf` (expert) | **Zymoun Garcia**, IT Head / IT Capstone and Thesis Evaluator, 7 years | **B01–B40** (Source-Based bank) | All 40 **Approved**. Every criterion rated 4. Comment: "Relevant and Acceptable statement". The expert also gave each item a difficulty level. | Nothing. Dated **3 Dec 2026**. |
| `Untitled document.docx` (21 photos) | **Michael M. Orozco**, Assistant Dean / Vice Dean | **C01–C20** (Curriculum **Set 2**, `Docs/Curriculum_Question_Bank_Set2.md`) | Mean 3.93/4.00. Difficulty OK for 20/20. **16 "Retain as is"**. **4 "Revise"**: C09, C12, C14, C16. | **No date.** The **Overall Recommendation box is not ticked.** The photos start at page 3, so pages 1–2 (cover and evaluator details) are not included. |

> ⚠️ **Important.** The professor's form covers **Set 2 (C01–C20)**. **None of the C questions are in the game yet.**
> The 30 curriculum questions the game uses (**E01–E10, M01–M10, H01–H10**, "Set 1") were sent on a different form (`Docs/ScamSense_Question_Validation_Form.pdf`). **I have not seen a filled-in, signed copy of that form.**
> Per your rule ("existing questions without validation records must remain Pending"), Set 1 stays **Pending** until you send me that signed form.

Other questions with no validation record at all:
- **L01** and **L02**: in neither set.
- The 20 inactive legacy messages (`l3_*`, `l4_*`, `l5_*`).

Questions changed **after** they were validated (my 4 Dec fixes):
- **E03, M04, M09, M10** (Set 1)
- **CC3 = B35** and **GC3 = B36** (expert set)

Once the text changes, the old approval is for different wording. I propose these six count as **Pending (re-validation needed)**. I would not mark them Approved.

### 1.2 How questions are stored, loaded and shown today

| Layer | Where | What it does |
|---|---|---|
| Bundled data | `Assets/Resources/Content/question_bank.json` (schema 2) | Every level text and every question (`QuestionRecord`). |
| Cloud data | Supabase `question_bank` table (management columns + `content` jsonb), `question_bank_history`, `question_requests` | Admins edit directly. Teachers send add/edit/delete requests, and an admin approves or rejects them. `get_content_bundle()` sends players only active questions that are assigned to a room. |
| Loading | `QuestionBankRepository` → `CloudContentSync` (cloud cache, then bundled) → `LevelContentResolver` | Picks the **active questions whose `levelId` is this room**, then validates and maps them. If none can play, it falls back to the questions baked into the `LevelDefinition` asset. |
| Room design | `Assets/Editor/EscapeRoom/RoomPuzzleContent.cs` → `Assets/Puzzles/LevelN_PuzzleSet.asset` | Each room has **3 question gates**. Every gate is tied to a piece of room evidence for **that exact question**, since the 4 Dec "questions come from the investigation" commit. |
| Order | `QuestionShuffle.cs` | Question and choice order is shuffled on each attempt. A question belongs to only one room, so it never repeats in a run. |
| Panel | `ClassroomUI.Questions.cs`, `ClassroomUI.Requests.cs`, `QuestionEditing.cs`, `QuestionBankService.cs` | Filters: by room (L1–L5) / RESERVE / OFF / ALL. Add, edit, turn off and delete (admins only). Teacher requests. History. **There is no difficulty filter and no validation data.** |
| Roles | Supabase `content_admins`, classroom roles | Admin, Teacher and Student, all enforced by RLS on the server. |

**What this means for the design.** Because rooms are built around the evidence for specific questions, "pick random questions from a pool" would break the room puzzles. I recommend:
- Keep **fixed room assignments**.
- Add a **validation gate**, so a room only ever plays approved questions.
- Use the validated B and C questions as **approved substitutes** for any room question that is not approved.

---

## 2. Proposed data structure (data-driven; no code changes needed to add/edit/delete)

### 2.1 New fields on every question (`QuestionRecord`, and `content` in Supabase)

```jsonc
"createdAt": "2026-11-20",          // ISO date
"updatedAt": "2026-12-04",
"sourceSet": "Curriculum Set 1",    // Curriculum Set 1 | Curriculum Set 2 | Source-Based | Game Original
"sourceRef": "E03",                 // the ID on the validation form (B21, C17, ...)
"conceptGroup": "macro-attachment", // twins share a group, so a room never gets two of them
"validation": {
  "teacher": { "status": "Pending", "reviewer": "", "role": "", "reviewerUserId": "", "date": "", "comments": "", "ratings": [], "document": "" },
  "expert":  { "status": "Pending", "reviewer": "", "role": "", "reviewerUserId": "", "date": "", "comments": "", "ratings": [], "document": "" }
}
```

Status values: **Pending · Approved · Needs Revision · Rejected**.
- A "Revise" decision on a form becomes **Needs Revision**.
- The teacher block and the expert block are **set separately**. Nothing ever copies one into the other.

### 2.2 Database (new migration; existing tables kept)

- **New table `question_validations`**, one row per (question_id, validator_type). Validator type is `teacher` or `expert`.
  - Columns: status, reviewer_name, reviewer_role, reviewer_user_id (nullable; the expert has no account), reviewed_on, comments, ratings jsonb, source_document, recorded_by, recorded_at.
  - A history table keeps every earlier verdict.
  - Two separate rows per question: they cannot be merged by accident.
- **`question_bank`** gains `created_at`, `source_set`, `source_ref` and `concept_group`. It already has `updated_at`.
- **Rule for edits after approval.** When an approved question's message, choices, correct answer or explanation changes, a trigger sets **both** verdicts back to **Pending**, with the comment "Text changed after validation on <date>".
  - This keeps an approval tied to the text that was actually reviewed.
  - Typo-only edits still trigger it. That is the safe choice.
- **Who can set what (RLS):**
  - **Admin:** can set both verdicts.
  - **Teacher:** can record a **teacher** verdict, in their own name only. Cannot touch expert verdicts.
  - **Student:** cannot see validation data.
- **`get_content_bundle()`:** players receive only **playable** questions (rule below). Editors receive everything, with validation data.

### 2.3 Gameplay rule (one switch in the bank file: `playRule`)

A question is **playable** only when all of these hold:
- It is active and assigned to a room.
- It has no errors.
- It meets the rule below.

| Rule | Meaning |
|---|---|
| **`EitherApproved` (recommended)** | At least one verdict is **Approved**, and neither verdict is **Rejected** or **Needs Revision**. This matches your process: each set went to **one** validator. |
| `BothApproved` | The teacher **and** the expert must both approve. With your current records, **no** question qualifies, because no question was reviewed by both. |

**Pending** and **Rejected** questions never reach players. The check runs in three places:
- On the server, in `get_content_bundle`.
- In the game, in `LevelContentResolver`.
- In the baked fallback, which only bakes playable questions.

If a room is left with fewer than 2 playable questions, it shows "This room is being reviewed by your teacher" instead of falling back to unvalidated content.

---

## 3. Difficulty classification method

| Level | What the player must do | Example |
|---|---|---|
| **Easy** | Recall a basic idea, or spot **one obvious** red flag. The answer is in the message. | Pop-up "your phone has 3 viruses" (C03) |
| **Medium** | **Compare** two pieces of information (message vs. a fact you know), or **apply** a named concept. | Bank text vs. the bank's real domain (M08) |
| **Hard** | Several steps of reasoning. Real-looking signals (real address, real sign-in page). Choose **the order** of a response, or weigh trade-offs. | Real login page that asks for OAuth access (C19) |

Where a validator rated difficulty, **I use the validator's rating**:
- the expert's column for the B questions
- the professor's "Difficulty OK" (20/20) for the C questions

I flag each case where the rubric disagrees (Appendix A), so you can decide.

---

## 4. Proposed distribution per level

**Target progression:**

| Level | Questions | Mix |
|---|---|---|
| L1 | 3 | Easy ×3 |
| L2 | 3 | Easy ×2 + Medium ×1 |
| L3 | 3 | Medium ×3 |
| L4 | 3 (+1 optional) | Medium ×1 + Hard ×2 |
| L5 | 3 (+1 optional) | Hard ×3 |

Total: **15 questions (17 with the optional ones): 5 Easy · 4 Medium · 6–8 Hard.** Each room gets harder without forcing equal counts.

The current room questions already follow this progression closely. So I mainly propose **keeping** them, with three changes:
- swap L01
- re-rate M10
- re-check GC3

The *Substitute* column lists an **already approved** question with the same teaching goal. It is used if the room question cannot get its approval.

### Level 1: The First Case (tutorial; basic red flags) · Easy ×3

| Slot | Keep / change | Question | Difficulty | Teacher | Expert | Substitute (approved) |
|---|---|---|---|---|---|---|
| Tutorial first | Keep | **E03** fake IT helpdesk email | Easy | Pending: Set 1 form + revised 4 Dec (1 distractor) | — | Put back the validated distractor, **or** B23 (Easy, approved) |
| 2 | Keep | **E02** parcel redelivery SMS | Easy | Pending: Set 1 form | — | CC1 = B22 (Easy, approved) |
| 3 | **Swap** | ~~L01~~ library notice (legitimate) → **B13** IT maintenance email from the real address (legitimate) | Easy (expert) | — | **Approved** 3 Dec | — |

*Why swap L01:*
- L01 was never validated.
- B13 teaches the same lesson (not every message is a scam), is already approved, and was rated Easy by the expert.
- The room's L01 evidence (the notebook) needs a small rewrite to point at B13.

### Level 2: The Investigation (office, IT tickets, password deduction) · Easy ×2 + Medium ×1

| Slot | Keep / change | Question | Difficulty | Teacher | Expert | Substitute |
|---|---|---|---|---|---|---|
| 1 | Keep | **GC1 = B21** GCash "restricted" SMS | Easy (expert) | — | **Approved** | — |
| 2 | Keep | **E09** fake "computer locked" support page | Easy | Pending: Set 1 form | — | C03 pop-up virus scare (Easy, teacher approved) |
| 3 | Keep | **M01** real password-reset email (legitimate) | Medium | Pending: Set 1 form | — | B04 check the real link before clicking (Medium, approved) |

### Level 3: The Digital Trap (badge, one-time code, bank) · Medium ×3

| Slot | Keep / change | Question | Difficulty | Teacher | Expert | Substitute |
|---|---|---|---|---|---|---|
| 1 | Keep | **M08** bank "suspended today" SMS | Medium | Pending: Set 1 form | — | B02 reply-with-password email (Medium, approved) |
| 2 | Keep | **CC2 = B28** "fraud department" call asks for OTP | Medium (expert) | — | **Approved** | — |
| 3 | Keep | **M04** "cousin, new number" text | Medium | Pending: Set 1 form + revised 4 Dec | — | B30 fake bank support page (Medium, approved) |

### Level 4: Digital Forensics Lab (custody chain; voicemail vs. directory) · Medium ×1 + Hard ×2

| Slot | Keep / change | Question | Difficulty | Teacher | Expert | Substitute |
|---|---|---|---|---|---|---|
| 1 | Keep | **M09** dean voicemail, password-reset pressure | Medium | Pending: Set 1 form + revised 4 Dec | — | **C17** same help-desk scenario (Hard, teacher approved) |
| 2 | Keep, **re-rate Hard** | **M10** USB `Grades_Final.docm` macro file | **Hard** (its twin B11 was rated Hard by the expert) | Pending: Set 1 form + revised 4 Dec | — | **B11** `Grades_Update.docm` (Hard, approved) |
| 3 | Keep | **CC3 = B35** real card statement (legitimate) | Hard (expert) | — | Pending: re-validation (I added one sentence to the explanation on 4 Dec) | Remove that sentence, which restores the approved B35 wording |
| *4 (optional)* | **New** | **C16** email headers: Reply-To + SPF fail | Hard | Needs Revision (professor: "briefly define SPF: fail") | — | — |

*Why add C16:* it is the only header-forensics question with a teacher record, and it fits the forensics lab's theme. It can be added after the SPF definition is written and the professor confirms it.

### Level 5: Mac Lab (collect reports, file them, respond to a loss) · Hard ×3

| Slot | Keep / change | Question | Difficulty | Teacher | Expert | Substitute |
|---|---|---|---|---|---|---|
| 1 | Keep | **H07** over-collecting "scholarship" form | Hard | Pending: Set 1 form | — | C13 Data Privacy Act proportionality (Medium, teacher approved) |
| 2 | Keep | **H09** "enter mobile number + MPIN" page | Hard | Pending: Set 1 form | — | **B40** why the OTP did not protect Rina (Hard, approved) |
| 3 | Keep, **re-check difficulty** | **GC3 = B36** respond to a GCash loss | Expert rated **Easy**. My 4 Dec distractors made it a judgment about order of steps. | — | Pending: re-validation (distractors and explanation changed) | If it stays Easy: B40 (Hard, approved) |
| *4 (optional)* | **New** | **C20** reconnaissance → spear-phishing email | Hard | **Approved** ("Retain", no comments) | — | — |

*Why add C20:* it needs the most critical thinking of all approved questions (it turns real public details into a test of trust), so it suits the final room.

### 4.1 What is playable under each scenario

| Scenario | Playable room questions |
|---|---|
| **Today**, strict rule, no new records | **2 of 15** (GC1, CC2). The game would show "being reviewed" in most rooms. |
| **A.** You send the signed Set 1 form (all items approved) | 9 of 15 (E02, GC1, E09, M01, M08, CC2, H07, H09, + B13). Still waiting: the 6 revised items. |
| **A + re-validation** of the 6 revised items (one short sheet each to Prof. Orozco / Mr. Garcia) | **15 of 15** |
| **B.** No Set 1 form | Every Pending slot uses its approved substitute. Each swap needs a room-evidence rewrite in `RoomPuzzleContent.cs` (about 1–2 evidence texts and 1 gate per swap). |

---

## 5. Questions brought into the bank (records only; no room changes)

So the panel shows every validated question with its real record:

**B items: 34 not yet in the bank.** B01–B20, B23–B27, B30–B34, B37–B40 are added as **Reserve**:
- **Expert:** Approved, Zymoun Garcia, 2026-12-03, "Relevant and Acceptable statement", with the expert's difficulty.
- **Teacher:** Pending.

**C items: all 20 added as Reserve:**
- **Teacher:** Michael M. Orozco, Assistant Dean / Vice Dean, date = *(blank on the form; you tell me the date)*, with each item's own comment.
  - 16 Approved (Retain as is).
  - C09, C12, C14 and C16 = Needs Revision.
- **Expert:** Pending.

**Duplicates.** Twin groups (`conceptGroup`) stop two versions of one idea from landing in rooms. The validator warns if that happens.

| Concept group | Twins |
|---|---|
| macro-attachment | M10 / B11 |
| help-desk vishing | M09 / C17 |
| padlock | M03 / C10 / B32 |
| evil twin | M07 / B08 |
| OAuth consent | H02 / C19 |
| zero trust | H03 / C18 |
| email headers | H06 / C16 |
| evidence | E10 / C06 |
| over-collection | H07 / C13 / E07 |
| quiz harvesting | E06 / B09 |
| OTP vishing | E04 / CC2 (B28) |
| clicked a phishing link | M05 / B19 |
| ransomware | H08 / B15 |
| password reuse | E08 / B17 |
| 2FA | M06 / B07 / B14 / C08 |

**No new (unvalidated) questions are needed.** Every slot can be filled from questions that are validated already, or will be once Set 1's form is found. The two optional additions (C16, C20) are already in the professor's record.

---

## 6. Admin / teacher panel changes (`ClassroomUI.Questions.cs` + new partial `ClassroomUI.Validation.cs`)

- **New filter row**, next to the room filters:
  - **Difficulty:** All · Easy · Medium · Hard
  - **Teacher status:** All · Pending · Approved · Needs Revision · Rejected
  - **Expert status:** same options
- **Quick tabs:**
  - **PENDING REVIEW**: either verdict Pending
  - **APPROVED**: playable
  - **REJECTED / NEEDS REVISION**
- **Each row shows:** `EASY` · `TEACHER: APPROVED` · `EXPERT: PENDING` · **PLAYABLE / NOT PLAYABLE (reason)**. Colour plus text, so it does not rely on colour alone.
- **Edit form, new "Validation" section** with **two separate blocks**:
  - Each block has status, reviewer, role, date, comments, ratings and source document, with its own **SAVE TEACHER VERDICT / SAVE EXPERT VERDICT** button.
  - Teachers only see their own block as editable.
- **Feedback view:** both comment histories, with dates.
- Add, edit and delete keep working as they do now (teachers through requests, admins directly).

## 7. Files that would change

| Area | Files |
|---|---|
| Data model | `Content/QuestionBankModels.cs` (new fields + `ValidationRecord`), `QuestionBankValidator.cs` (status values, twin warning, playable rule), `QuestionEditing.cs` (copy / row JSON) |
| Gameplay | `Content/LevelContentResolver.cs` (playable filter, "being reviewed" state), `Editor/.../QuestionBankTools.cs` (bake only playable) |
| Online | `Online/QuestionBankService.cs` (save verdicts), new migration `supabase/migrations/<ts>_question_validation.sql` |
| UI | `UI/ClassroomUI.Questions.cs`, new `UI/ClassroomUI.Validation.cs` |
| Content | `Resources/Content/question_bank.json` (fields + records + reserve B/C items) |
| Rooms (only for approved swaps) | `Editor/EscapeRoom/RoomPuzzleContent.cs`, `Puzzles/Level1_PuzzleSet.asset` (L01 → B13) |
| Tests | `QuestionBankTests`, `LevelDataTests`, new `QuestionValidationTests` |
| Docs | `Docs/ContentManagement.md`, `Docs/ClassroomGuide.md` |

*Not touched:* `ClassroomUI.cs`, `ClassroomService.cs` and `ClassroomModels.cs`, which have another session's uncommitted teacher-code work.

---

## 8. Decisions I need from you

1. **Set 1 form:** do you have the professor's **signed form for E01–H10**? If not, those 30 stay Pending (scenario B).
2. **Play rule:** `EitherApproved` (recommended) or `BothApproved`?
3. **Set 2 date and overall box:** what date did Prof. Orozco sign? Is it OK to treat his item-level "Retain as is" as **Approved**, even though the overall box is unticked?
4. **The 6 revised items:** send them for re-validation (recommended), or put back the validated wording where possible (E03 distractor, CC3 sentence)?
5. **Room swaps:** approve **L01 → B13**? **M10 → Hard**? Add the **optional C20 (L5)** and **C16 (L4, after revision)**?

---

## Appendix A: Classification of every question

Columns: **Diff** = proposed difficulty · **Basis** = where it comes from (V = validator's rating, R = rubric, S = stated by author) · **T / X** = teacher / expert status as it would be recorded from the documents you have.

Status codes:
- **P** = Pending
- **A** = Approved
- **NR** = Needs Revision
- **P\*** = was approved, but the text changed on 4 Dec, so it needs re-validation
- **—** = not sent to that validator (Pending)

### In the game bank now

| ID | Room | Topic | Diff | Basis | T | X | Note |
|---|---|---|---|---|---|---|---|
| E01 | — | Stolen login → what attacker reads | Easy | S | P | — | |
| E02 | L1 | Parcel redelivery SMS | Easy | S | P | — | |
| E03 | L1 | Fake helpdesk email (threat type) | Easy | S | P\* | — | revised 4 Dec |
| E04 | — | "Fraud dept" call | Easy | S | P | — | twin of CC2 |
| E05 | — | FreeSkins .exe | Easy | S | P | — | |
| E06 | — | Quiz post harvesting answers | Easy | S | P | — | twin of B09 |
| E07 | — | Raffle form over-collection | Easy | S | P | — | |
| E08 | — | Which account to protect first | Easy | S | P | — | |
| E09 | L2 | Fake "locked computer" page | Easy | S | P | — | |
| E10 | — | Seller blocked you: what to do | Easy | S | P | — | twin of C06 |
| M01 | L2 | Real password-reset email (legit) | Medium | S | P | — | |
| M02 | — | Lookalike subdomain URL | Medium | S | P | — | |
| M03 | — | What the padlock proves | Medium | S | P | — | twin of C10 |
| M04 | L3 | "Cousin, new number" | Medium | S | P\* | — | revised 4 Dec |
| M05 | — | Typed work password on a phishing page | Medium | S | P | — | twin of B19 |
| M06 | — | Best protection after password theft | Medium | S | P | — | |
| M07 | — | Evil-twin café Wi-Fi | Medium | S, R | P | — | B08 (twin) rated Hard by the expert |
| M08 | L3 | Bank "suspended" SMS | Medium | S | P | — | |
| M09 | L4 | Dean voicemail vishing | Medium | S | P\* | — | revised 4 Dec |
| M10 | L4 | USB .docm macro | **Hard** | V (twin B11), R | P\* | — | proposed re-rate |
| H01 | — | Treasurer email from "Prof." | Hard | S | P | — | |
| H02 | — | Real sign-in page, OAuth | Hard | S | P | — | twin of C19 |
| H03 | — | Real address, payment change | Hard | S | P | — | twin of C18 |
| H04 | — | Which IT problem to fix first | Hard | S | P | — | |
| H05 | — | Handling a scam report | Hard | S | P | — | |
| H06 | — | Header excerpt | Hard | S | P | — | twin of C16 |
| H07 | L5 | Over-collecting form | Hard | S | P | — | |
| H08 | — | Ransomware on a lab PC | Hard | S | P | — | twin of B15 |
| H09 | L5 | MPIN page | Hard | S | P | — | |
| H10 | — | Open admin page of a fake login | Hard | S | P | — | |
| L01 | L1 | Library notice (legit) | Easy | R | P | P | never validated → swap for B13 |
| L02 | — | Clean-up meetup (legit) | Easy | R | P | P | never validated |
| GC1 | L2 | GCash restricted SMS | Easy | V | — | A | = B21 |
| CC1 | — | Card alert SMS | Easy | V | — | A | = B22 |
| CC2 | L3 | Fraud call asks for OTP | Medium | V | — | A | = B28 |
| GC2 | — | Wrong-send refund | **Easy** | V | — | A | = B29. Expert rated Easy; the bank says Medium. |
| CC3 | L4 | Real card statement (legit) | Hard | V | — | P\* | = B35, revised 4 Dec |
| GC3 | L5 | Respond to a GCash loss | **Easy?** | V | — | P\* | = B36. Expert rated Easy; re-check after revision. |
| l3_/l4_/l5_ ×20 | — | Inactive legacy messages | — | — | P | P | stay inactive |

### Expert set to add as Reserve (expert difficulty column)

All 34 are **Teacher: —** (Pending) and **Expert: A** (Garcia, 3 Dec 2026).

| Expert difficulty | Questions |
|---|---|
| **Easy** | B01, B03, B10, B13, B16, B20, B23, B31, B33, B38 |
| **Medium** | B02, B04, B07, B09, B14, B18, B19, B25, B26, B27, B30, B32, B34, B37, B39 |
| **Hard** | B05, B06, B08, B11, B12, B15, B17, B24, B40 |

(B21, B22, B28, B29, B35 and B36 are already in the game as GC1, CC1, CC2, GC2, CC3 and GC3.)

**The expert's rating differs from the author's:**
- Rated harder than written: B05, B06, B24 (written Easy → rated Hard); B08, B11, B12 (Medium → Hard).
- Rated easier than written: B10, B13, B31, B33 (Medium → Easy); B16, B20, B38 (Hard → Easy); B18, B19, B37, B39 (Hard → Medium).
- Rated Medium though written Easy: B02, B04, B07, B25, B26, B27.

I propose recording the **expert's** rating, because it is the validated one.

### Professor's Set 2 to add as Reserve (difficulty confirmed by the professor, 20/20)

All 20 are **Expert: —** (Pending).

| ID | Diff | Topic | T | Professor's comment (summary) |
|---|---|---|---|---|
| C01 | Easy | Edited payment screenshot → integrity | A | High-frequency scam; separates integrity from confidentiality |
| C02 | Easy | Most valuable asset = OTP | A | — |
| C03 | Easy | Pop-up "3 viruses" | A | — |
| C04 | Easy | Safe way to update the phone | A | — |
| C05 | Easy | Fake ayuda post: responsible action | A | — |
| C06 | Easy | Evidence to keep after a scam | A | — |
| C07 | Easy | IT "never asks for your password" policy | A | — |
| C08 | Medium | OTP supports authentication | A | — |
| C09 | Medium | Call-back rule = administrative control | **NR** | Focuses on policy; reframe as scam detection |
| C10 | Medium | What the padlock proves | A | — |
| C11 | Medium | VPN vs. phishing page | A | Clear line between encryption and a malicious destination |
| C12 | Medium | Fake SMS in the real OTP thread | **NR** | Link to mobile forensics is weak |
| C13 | Medium | DPA proportionality: ATM PIN | A | — |
| C14 | Medium | Containment phase | **NR** | Tighten "log out of all devices"; add a hijacked-account hook |
| C15 | Hard | 2FA + two approvers = risk mitigation | A | — |
| C16 | Hard | Reply-To + SPF fail | **NR** | Briefly define "SPF: fail" |
| C17 | Hard | "Dean" demands reset, no ID check | A | Good pretexting scenario |
| C18 | Hard | Zero trust: verify the president's request | A | — |
| C19 | Hard | OAuth consent on the real Google page | A | — |
| C20 | Hard | Reconnaissance → spear phishing | A | "None required" |

*"—" means I only photographed the pages that had revisions or notable comments. I will read every page's comment and copy it word for word when I enter the records.*
