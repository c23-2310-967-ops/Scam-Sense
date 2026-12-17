# Scoring and reading time

All scoring rules live in each level's **Level Definition** asset, in its **Scoring** block (`LevelDefinition.scoring`). `ScoringSystem` reads them when the level starts. No other script hardcodes points. To rebalance a level, edit its asset in `Assets/Levels/`.

## How an answer is scored
- **Correct, within the reading allowance:** the level's **base points**.
- **Speed bonus:** a small extra for a quick, correct answer. The full bonus applies in the first 35% of the allowance and fades to 0 by the end of it. It never replaces the base points. A fast but wrong answer always earns 0.
- **Overtime:** after the allowance, a small deduction applies in steps (for example, 10 points every 10 seconds). It is capped, and a correct answer never drops below the level's minimum. Time never drains per second, and the first step past the allowance is free.
- **Wrong:** 0 points and the level's **wrong-answer penalty** comes off the total (once per message). The total never goes below 0. The wrong-answer card explains the mistake and offers the follow-up re-check (see `WrongAnswerConsequences.md`).
- **Scored once:** each message is scored exactly once. Repeated clicks are ignored.

## Fair reading time
Each message gets its own **reading allowance**:

`allowance = base seconds + words x seconds per word + details x seconds per detail`

- **Words:** sender, address, subject, body and link.
- **Details:** clickable details plus Details clues.
- **Limits:** clamped between the level's minimum and maximum.
- **Final cases:** get extra time on top.
- **Manual override:** set **Reading Seconds** on any message.

**When the timer runs:**
- It runs only while the message can be read. It stops in the pause menu and while the phone is being pulled out.
- It stops for 6 seconds after each newly inspected detail, so reading a finding is free.
- Follow-up re-checks are not timed.

**When the allowance runs out:** the message stays open and nothing is auto-answered. The timer shows **Overtime** and the capped deduction begins (no deduction in Level 1).

## Values per level

Current values in `Assets/Levels/` (checked 16 Dec 2026). Questions per attempt come from the question bank's `draw` (Easy/Medium/Hard).

| | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
|---|---:|---:|---:|---:|---:|
| Questions per attempt | 3 | 4 | 5 | 6 | 7 |
| Mix (Easy / Medium / Hard) | 3 / 0 / 0 | 3 / 1 / 0 | 1 / 3 / 1 | 0 / 4 / 2 | 0 / 3 / 4 |
| Phone questions per attempt | exactly 1 | exactly 1 | at least 2 | at least 1 | at least 1 |
| Base points (correct) | 100 | 150 | 200 | 250 | 300 |
| Speed bonus (max) | none | none | +20 | +25 | +30 |
| Wrong-answer penalty | 10 | 15 | 25 | 35 | 45 |
| Recovery (re-check) | 25 | 38 | 50 | 62 | 75 |
| Reading time: base + per word + per detail | 25 s + 0.6 + 4 | 20 s + 0.5 + 3 | 20 s + 0.5 + 3 | 20 s + 0.5 + 3 | 20 s + 0.5 + 3 |
| Reading time limits (min-max) | 45-150 s | 45-150 s | 45-140 s | 45-150 s | 45-150 s |
| Overtime deduction | none | none | 5 per 10 s | 10 per 10 s | 10 per 10 s |
| Max overtime deduction | 0 | 0 | 25 | 50 | 60 |
| Minimum for a correct answer | 80 | 120 | 160 | 200 | 240 |
| Stars (1 / 2 / 3) | 60 / 150 / 300 | 210 / 345 / 600 | 245 / 430 / 1000 | 495 / 730 / 1500 | 540 / 1110 / 2100 |
| Score to unlock the next room | 150 | 345 | 430 | 730 | 1110 |

Levels 1 and 2 have no time pressure.

**How the thresholds are set:** `LevelContentRules.ApplyThresholds` works them out from the number of questions. About half right earns 1 star, and about 60% right (never all of them) unlocks the next room, even if every right answer ran over its reading time. 3 stars = every question right at base points.

## Connections
- **Stars and unlocking** still use the final `TotalScore` (stars are a reward; unlocking is score only).
- **Saves and cloud results** store the score and its maximum per run, as before.
- **Career XP** uses the score as a share of the maximum, so it works with any scale.
- **Rapid Response achievement:** every message answered correctly at full points.
- **Score scale change:** best scores saved before this change for Levels 2-4 are on the old 100-per-message scale. Any new run that scores higher replaces them.
- **Where the rules are shown:** the briefing shows each level's rules (`LevelScoring.Summary()`), and How to Play shows Level 1's.
