# RL Camera Director (MLME mini-project)

Individual exam mini-project for the MLME course (Medialogy MSc, 1st semester). A learned camera
director for a Unity scene with several characters: Cinemachine handles camera mechanics, and a
learned policy decides which virtual camera is live, when to cut and who to prioritise.

The director is learned two ways and compared:
1. **Imitation (supervised):** classifiers (kNN, random forest, small MLP) predict which camera I
   would pick, trained on my own recorded directing demonstrations.
2. **Reinforcement learning:** tabular Q-learning written in C# (core), and PPO via Unity ML-Agents
   (extension, deep RL).
Baselines: Cinemachine-only (Target Group + ClearShot) and a random director.

## Tech stack
- Unity 6000.6.0f1, URP 17.6, new Input System (use it, not the legacy Input class).
- Cinemachine 3.1.6 (namespace `Unity.Cinemachine`), ML-Agents 4.1.0 (uses com.unity.ai.inference).
- Python: Jupyter notebook + scikit-learn for the classifiers; mlagents trainer for PPO
  (ML-Agents requires Python 3.10, 3.10.12 recommended; use a separate venv in `Python/`).

## Core design
- **Arena:** floor, walls for occlusion, 3–4 scripted bots (wander, chase, attack, pickups, random events).
- **Cameras:** about 5 Cinemachine cameras (close follow, wide group, overhead, side, target focus); one live at a time.
- **Decision step:** about 4 times per second.
- **State:** per-character position relative to each camera, importance score (attacking, low health,
  pickup), occlusion per camera, current live camera, time since last cut.
- **Actions (discrete):** keep shot, or cut to camera 1..N.
- **Reward:** + important characters visible and unoccluded, + rule-of-thirds framing;
  − occlusion, − cuts shorter than a minimum shot length, − frames with no action.
- **Data:** recording mode, keys 1–5 cut cameras, logs state + my choice to CSV. Split by session.
  Test set: ~20 seeded episodes replayed identically for every director.

## Conventions
- Project code lives under `Assets/_Project/` (Scripts, Scenes, Prefabs, Materials).
  Python code and notebooks in `Python/`, recorded data in `Data/` (CSV, kept small).
- Never edit `Library/`, `Temp/`, `Logs/`, `UserSettings/` or generated `.csproj`/`.slnx` files.
- Keep one shared observation builder so recording, imitation, Q-learning and PPO use the exact same state.
- Everything must be deterministic given a seed (bots, events) so test episodes can be replayed.
- Prefer small, readable scripts over clever ones; the code is graded and must be explained.

## Course constraints
- Deliverables: report PDF (≤1000 words, with dataset card), ~1-minute demo video, zip of code.
  Code must reproduce the results; include trained models; give credit for any reused code.
- Assessment rests on design rationale, extent of implementation and critical thinking,
  not on novelty or absolute performance.

## Git
- Never add Claude as co-author: no `Co-Authored-By: Claude` trailer, no "Generated with Claude" lines,
  and no other AI attribution in commit messages or pull requests.
