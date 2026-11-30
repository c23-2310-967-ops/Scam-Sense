# UI/UX Audit and Design Plan (2026-11-30)

Screens inspected in Play mode (screenshots at 3840x2160): main menu, Settings, About, Career Profile (Overview and Achievements), Classroom / Teacher Portal (loading and loaded), Room briefing, in-game HUD, phone notification, question card, answer feedback, Pause menu. Code inspected: `UIKit`, `MainMenuUI`, `AccountUI`, `ClassroomUI`, `LevelHUD`, `PauseMenu`, `BriefingUI`, `MessagePopupUI`, `ComputerTerminal`, the puzzle UIs (`CodeLockUI`, `SequenceLockUI`, `InventoryStrip`, `PuzzleToast`).

## What already works (keep)

The game already has a design system in `UIKit`, and most screens use it:
- **Palette:** dark navy panels (`#111A2B`), raised panels (`#1A273E`), cyan accent (`#38BDF8`), green = legitimate, red = scam, amber = warning.
- **Type scale:** Display 46, H1 36, H2 30, Body 27, Small 23, Button 28 (Inter-style sans).
- **Components:** angled-corner HUD buttons with a light sweep, accent strip on panels, tone callouts (Info / Success / Error / Warning), each with its own icon, `PopupAnimator` for pop-ups, key caps (`UIKit.Key`).

So the work is consistency and hierarchy, not a new look.

## Problems found (by priority)

| # | Screen | Problem | Impact |
|---|---|---|---|
| 1 | Settings, About, Career, Classroom | The account chip (top right) draws **on top of** every menu panel. It covers the Classroom CLOSE / REFRESH buttons and the Career panel corner. | Bug: buttons partly hidden |
| 2 | In-game HUD | The task card fills about 25% of the screen: level name, NEXT, an objectives list that repeats the Answered and Score lines, case notes, answered, score, toggle hint. Nothing shows how much of the **room search** is done. | Covers the room the player is meant to explore |
| 3 | Pause menu, its confirm box, content-error screen | They use the old rounded `UIKit.Button`; every other screen uses the angled HUD buttons. The controls line wraps mid-item ("Tab / Tasks") and leaves out the N and H keys. | Looks like a different game |
| 4 | Career Profile | The case row overflows ("05 The Compromised Campus Network not played" runs past its card), and the cards use different font sizes. | Visible layout bug |
| 5 | Tabs (Career, Classroom, Case Files) | The active tab shows both a highlight and a "›" marker; on narrow tabs the marker crowds the label ("›DASHBOARD"). | Visual noise |
| 6 | Teacher Portal | "◀ / NEXT ▶" next to the tabs looks like page navigation; it actually switches class. | Confusing navigation |
| 7 | Phone notification | It says "Press [E] to read" in plain text; everywhere else, keys are drawn as key caps. | Inconsistent |
| 8 | Notifications and HUD | Progress changes (answered, score) jump instantly, with no feedback. | Low polish |

Smaller notes, not changed:
- The About text still says "offline house".
- Settings: APPLY looks outlined until a display setting changes. That is intended (it is disabled), but it looks like a selected button.

## Design plan

- **Single button language:** `UIKit.HudButton` for every text button (Primary = cyan fill, Secondary = navy, Danger = red). Small icon buttons (×, ←, →) keep the compact square style.
- **Layering rule:** menu chrome (account chip, career card) always sits under the panel layer.
- **HUD = what to do now + progress.**
  - The card shows the level, NEXT, a **room search progress bar** with the current search goal, and case notes.
  - It ends with one stats line: Answered · Score · pass mark.
  - The repeated objectives list is shown only in rooms without an investigation.
  - The card is narrower and uses smaller text.
- **Key hints** always use `UIKit.Key`.
- **Tabs:** the active state is shown by the filled button only.
- **Motion:** keep the existing durations (pop-in about 0.25 s, toast fade 0.2 / 0.4 s, panel slide 0.25 s, ease-out cubic). The new progress bar and stat changes ease over about 0.35 s.

## Implemented (same day)

| # | Fix | Files |
|---|---|---|
| 1 | Account chip moved under the panel layer; it no longer covers Settings, Career or Classroom. | `AccountUI.cs` |
| 2 | HUD card narrowed (560 to 480 px) with smaller text. New **Room search** progress bar (eases over about 0.35 s) shows the current search goal. The objectives list is shown only in rooms without an investigation. The pass mark sits next to the score. | `LevelHUD.cs` |
| 3 | Pause menu, its confirm box and the content-error screen use the angled HUD buttons. RESUME is the primary button, YES is the danger button. Controls are on two lines and include N and H. | `PauseMenu.cs`, `ContentErrorScreen.cs` |
| 4 | Career case cards are equal width, with two lines (case name, then XP or "Not played"). A long name ends in "…". | `MainMenuUI.cs` |
| 5 | The "›" marker is removed from active tabs (Career, Classroom, Case Files). | `MainMenuUI.cs`, `ClassroomUI.cs`, `CaseFilesTerminal.cs` |
| 6 | The Teacher Portal class switcher is labelled **CLASS ◀ ▶**. | `ClassroomUI.cs` |
| 7 | The phone notification key hint uses a key cap. | `QuizManager.cs` |
| 8 | The Results details line no longer repeats the stars and the pass mark. | `ResultsUI.cs` |

Verified in Play mode with screenshots: menu, Career, Classroom, Room 3 HUD, Pause and Results. All 239 edit-mode tests pass.

Not covered: the code-lock, sequence-lock and Notebook pop-ups were not re-captured in this pass; they already use `UIKit` and `PopupAnimator`. Screen sizes other than 16:9 were not tested.
