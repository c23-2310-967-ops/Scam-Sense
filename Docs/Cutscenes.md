# Cutscenes

Each cutscene is one asset in `Assets/Resources/Cutscenes`. The game finds it by itself; no scene or gameplay code changes are needed. All five levels have an opening, a discovery and a case-closed film.

| When it plays | Trigger | Needs |
|---|---|---|
| Before the case briefing | `LevelIntro` | `levelId` |
| When a puzzle element is opened | `Discovery` | `levelId` + `elementId` (the id in the room's puzzle set) |
| After a passed level, before the results | `CaseClosed` | `levelId` |

## Add, edit, remove

- **Add:** duplicate an asset in that folder (Ctrl+D), then give it a new `id`, `levelId`, trigger and shots.
- **Edit:** open the level's scene and select the asset. Drag the preview slider to look through its camera in the Scene view. *Scene view -> shot start / end* copies your current view into the shot.
- **Remove:** delete the asset. The game carries on without it.
- **Test:** press *Play now* in Play Mode. *Forget it was seen* makes it play again for the current profile.

## Rules

- A discovery is at most 15 seconds, any other cutscene at most 60. Captions are at most 70 characters.
- Use world positions and puzzle ids, not scene objects, so rebuilding a room doesn't break a cutscene. If furniture moves, check the framing.
- Each cutscene plays once per player profile. RESET PROGRESS makes them play again; `playEveryTime` always replays.
- Hold Space to skip. Esc pauses.
- Sounds are generated in code. To use a recording, set `clip` on a shot's sound.

`CutsceneTests` checks every asset (Tools > Scam Sense > Run All Tests).
