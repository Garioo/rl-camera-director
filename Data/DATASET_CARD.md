# Dataset card: camera-direction demonstrations (draft)

## Summary
Human camera-direction demonstrations for a simulated arena fight in Unity. At each decision step
(4 Hz) the state of the scene is logged together with the camera choice made by the human director.
Used to train imitation (supervised) camera directors and as a reference for the RL directors.

## Collection
- **Director:** one person (the author), the only annotator. Labels reflect one person's taste, not a consensus.
- **Interface:** Unity Play Mode, `DemoRecorder` enabled, `KeyboardPolicy` active. Keys 1–5 cut to cameras
  1–5 (Close, Wide, Overhead, Side, Elite). A key press takes effect at the next decision step (≤ 0.25 s later).
- **Episodes:** 2-minute fights, 3 hero bots vs waves of enemies, elites and health pickups.
  Fully deterministic given the seed. Session `XX` plays seeds `XX*100`, `XX*100+1`, …
- **Held out:** seeds ≥ 10000 are test episodes and are never recorded.
- **Sessions:** 8 used (1, 3, 4, 5, 6, 8, 9, 10), recorded 18 Nov 2026 (session 1) and 30 Nov 2026 (the rest),
  24.3 minutes in total. Session 3 is 5 episodes long; from session 4 on the recorder starts a new session after every
  episode. Sessions 2, 7 and 11 are kept on disk but skipped by the notebook (`MIN_ROWS = 200`): 0, 19 and 44 rows,
  Play stopped right after it started.

## Files
- `session_XX.csv`: one row per decision step.
- `sessions.csv`: session number, start time, first seed.

## Columns
| Column | Meaning |
|---|---|
| `session` | Session number. **Split train/validation/test by session**, never by row: rows in a session are strongly correlated. |
| `seed` | Episode seed; replaying this seed reproduces the fight exactly. |
| `time` | Seconds since the episode started. |
| 106 observation columns | The shared state vector, layout documented in `Assets/_Project/Scripts/Observation.cs`. Per hero: importance, and per camera: viewport x/y, in frame, occlusion, on-screen size, and whether the enemy the hero is fighting is visible. Global: live camera one-hot, time since cut, enemy count, elite presence and visibility per camera. |
| `action` | 0 = kept the shot, 1–5 = cut to that camera. |
| `camera` | Live camera after the decision (1–5). **The classification label.** |

## Size and balance
5,842 rows. Rows per session: 1: 725, 3: 2,234, 4–6 and 8–10: 480–481 each (one 2-minute episode).

| `camera` (label) | 1 Close | 2 Wide | 3 Overhead | 4 Side | 5 Elite |
|---|---|---|---|---|---|
| Rows | 2,577 (44.1%) | 2,324 (39.8%) | 445 (7.6%) | 328 (5.6%) | 168 (2.9%) |

| `action` | 0 keep | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|
| Rows | 5,390 (92.3%) | 185 | 153 | 63 | 34 | 17 |

The labels are imbalanced: Close and Wide make up 84%, and Elite is rare (it is only useful while an elite is alive).
Cut rate varies a lot between sessions, from 11 to 27 cuts per minute.

## Known limitations
- Single annotator, small dataset (~5,000 rows), one arena layout.
- Reaction delay: the label lags the event that caused it by human reaction time plus up to 0.25 s.
- Labels depend on what the live camera showed, so they are not independent of the director's own past choices.
- Close and elite cameras choose their subject automatically when cut to; the label says which camera, not which hero.

## Intended use
Training and evaluating camera-direction policies in this project only.
