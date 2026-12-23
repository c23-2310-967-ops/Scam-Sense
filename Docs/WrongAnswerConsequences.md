# Wrong answer consequences

A wrong answer plays as a short scene in the room instead of a pop-up: the evidence reacts, the words the player missed light up in it, and one card, tied to those words by a string, explains them. It is built on the existing systems:
- `QuizManager` still scores each answer once, through `ScoringSystem`.
- `WrongAnswerConsequences` reacts to that real result. It decides what is said and what the buttons do. It is added at runtime by QuizManager, so the scenes need no setup.
- `MistakeScene` plays the scene and `MistakeDebrief` draws the card. Neither knows about scores or answers.

## What happens

| Mistake | Tone | Behind MORE | Follow-up |
|---|---|---|---|
| Trusted a scam (answered LEGITIMATE) | Red | Why it's a scam, and a **simulated security incident** that depends on the message: a look-alike sign-in, a suspicious payment attempt, or a request completed for an impostor | Investigated messages only |
| Reported a genuine message as a scam | Amber | Why it's real, and what a false alarm costs. There is never a fake incident | Investigated messages only |
| Wrong choice | Red | Why it was wrong | None |
| Wrong final case | Amber | Why it was wrong. The card lists the required records the player never opened | None |

## The card

One card, made for a phone first. Everything a player needs is on it at once, without scrolling:
1. **INCORRECT**, with the points.
2. The correct answer, and below it, smaller, the answer that was chosen.
3. **The clue they missed**: its exact words and why they matter. The string ends here. With more than one clue, tapping it shows the next one, and the marks and the string move along.
4. Why, in a sentence or two (the question's `feedback` line without the praise).
5. The buttons: **CONTINUE**, or **TRY AGAIN** with the points to win back and **SKIP**. **MORE** turns to the full explanation, the room evidence that proves it (rooms with citations) and what could happen, one page at a time.

| | Phone (message) | Computer (email, web page, case file) | Case sheet |
|---|---|---|---|
| Card | Chat bubble | Analysis window | Note pinned to the board |
| Marks | Signal frame | Brackets | Marker circle |

**Sizes:** on a touch screen the card is scaled to real sizes, whatever the resolution: text of 15 dp and buttons of 48 dp. If a long text does not fit, the card gets up to a third smaller, and long pages behind MORE are split.

**Which clue is shown:** the key clues of the question (`evidence` with *supports verdict*), the ones the player missed first, up to three. Their exact words come from the matching `inspectables`. A clue without words in the message shows its title instead; the string then starts at the edge of the message.

## The effects

One thing happens at a time, and the effects are over before there is anything to read. The whole scene takes about a second and a quarter. A click, a tap, E or Esc skips to the end.

| Moment | Phone | Computer | Case sheet |
|---|---|---|---|
| 1. Impact | One shared hit: the camera recoils once, the lights dip, the lens splits colour for a moment, the music drops back | The same | The same, as the INCORRECT stamp lands |
| 2. Incident | The phone buzzes, its picture slips and bits of the message leak out | The page breaks into tiles and is put back together; the camera moves aside to make room | The sheet tears in two and is taped together |
| 3. Trace | A scan line runs down the message and marks the missed words | A scan line crosses the page and marks them | A marker circles them |
| 4. Debrief | The card slides in and the string is tied | The same | The note is pinned and the string is tied |
| 5. Leaving | The string turns green and reels in, the phone goes back in the pocket | The string reels in, the camera moves back | The sheet and the note are put away |

**Rules it keeps:**
- One reaction per answer, and each button works once.
- Score, attempts and progress are never touched.
- Nothing shakes or flashes while the card is on screen.
- The room, the camera, the lights and the music end exactly as they were. `CameraReaction` is taken off again after every frame, so no other script sees it.
- The scene stands still while the game is paused.
- The lowest quality level (reduced effects) shows the finished card at once, without motion.

**A presenter takes part** by implementing `IMistakeStage`: what kind it is, which part of the screen is the evidence, and its own feedback card (hidden meanwhile). Presenters without it still get the card.

## Follow-up investigation (re-check)
For messages with investigation data, **TRY AGAIN** opens the same message again with a checklist next to it:
1. Inspect up to three key details. Links and senders come first.
2. Give the verdict again. SCAM and LEGITIMATE stay locked until step 1 is done.

**Scoring the re-check:**
- A correct re-check earns the level's **recovery points** (20 / 40 / 50 / 60 for Levels 1-4), or half if HINT was used.
- It is allowed once per message. A wrong re-check earns 0 with no further penalty.
- The first answer's result is never changed.

**SKIP** gives up the recovery and continues.

## Scoring and case evaluation (`ScoringSystem`)
- A wrong answer costs the level's **wrong-answer penalty** (10 / 25 / 40 / 50 for Levels 1-4), once per message. The shown total never goes below 0.
- Penalties and recovery points are set per level in the Level Definition's **Scoring** block (see `Scoring.md`).
- **Results screen:** case grade (A-F, half score and half accuracy, with a corrected mistake counting half), first-answer accuracy, evidence found, mistakes corrected, hints and average response time.
- **HUD:** the case status line ("On track", "1 security risk missed" and so on) with the accuracy.
- Stars, room unlocking (score only), career XP, saving and the cloud results are unchanged. They read the same `TotalScore`.

## Per-message settings (optional)
Each message in a Level Definition has a **Wrong answer** block (`consequence`). Empty fields are generated.

| Field | What it does |
|---|---|
| Kind | Auto, Security Incident, Accuracy Warning, Missed Clue or Feedback Only. A genuine message never gets a security incident. |
| Alert Title / Alert Body | Custom text for the simulated alert. Use fictional content only. |
| Overlooked Clue | The text for the first clue. |
| Follow Up | Auto (offered when the message is investigated) or None. |
| Recheck Details | The inspectable ids to re-check. If empty, up to three key details are chosen. |

Everything shown is simulated: no account is accessed, nothing is sent and no file is changed. Links are never opened.
