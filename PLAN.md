# Plan: RL Camera Director

Build order is chosen so the demonstration dataset can be recorded as early as possible.
Each phase ends with something that runs. Dates are added once the hand-in date is known.

## Arena concept: simple survivors-style fight
- Flat square arena with a few pillars and low walls (these create occlusion for the cameras).
- 3 hero bots (capsules, one flat colour each) fighting waves of enemies (small red cubes).
- Occasional elite enemy (bigger cube) and health pickups (green spheres).
- Simple style throughout: Unity primitives, flat URP Lit materials, no imported assets,
  no animation beyond movement, scale pulses and colour flashes on hit.
- Everything driven by one seed, so an episode replays identically.

## Phase 1: Setup
- [x] Add packages: Cinemachine 3.1.6, ML-Agents 4.1.0
- [x] Folders: `Assets/_Project/{Scripts,Scenes,Prefabs,Materials}`, `Python/`, `Data/`
- [x] Remove the URP sample/tutorial content (SampleScene moved to `_Project/Scenes/Arena.unity`)
- **Done when:** empty `Arena` scene opens with no errors.

## Phase 2: Arena and fight
- [ ] Arena geometry (floor, pillars, walls) and flat materials
- [ ] Hero bot: wander, pick nearest enemy, auto-attack in range, health, death and respawn
- [ ] Enemy: chase nearest hero, contact damage; elite variant
- [ ] Wave spawner and pickups
- [ ] `EpisodeManager`: seeded random, fixed episode length (2 min), reset
- [ ] Event signals for the camera: hero low health, elite spawned, hero killed, pickup taken
- **Done when:** a 2-minute fight runs on its own and replays identically with the same seed.

## Phase 3: Cameras
- [ ] 5 Cinemachine cameras: close follow (per hero, retargetable), wide group, overhead, side angle, elite focus
- [ ] `CameraDirector`: holds the live camera, `Cut(int)`, tracks time since last cut
- [ ] Interface `IDirectorPolicy` so keyboard, classifier, Q-learning and PPO all plug in the same way
- **Done when:** cameras can be switched from code and from a test script.

## Phase 4: Observation builder (shared by everything)
- [ ] Per hero: position relative to each camera, on-screen and occluded per camera (raycasts), importance score
- [ ] Global: current live camera, time since last cut, enemy count
- [ ] Fixed-length float vector with a documented layout
- **Done when:** state vector prints correctly and matches what is on screen.

## Phase 5: Recording mode → dataset
- [ ] Keys 1–5 cut cameras (Input System)
- [ ] Log state + chosen camera at 4 Hz to `Data/session_XX.csv`, with seed and timestamp
- [ ] Record about 10 sessions of 2 minutes
- [ ] Draft the dataset card
- **Done when:** ~5,000 labelled samples exist.

## Phase 6: Imitation director
- [ ] Notebook: load CSVs, split by session, train kNN, random forest, MLP
- [ ] Accuracy, macro F1, confusion matrix
- [ ] Export best model to ONNX, run it in Unity via the Inference package as an `IDirectorPolicy`
- **Done when:** the imitation director cuts cameras live in Unity.

## Phase 7: Reward and Q-learning
- [ ] Reward function (visibility, framing, occlusion, short-cut penalty, empty-frame penalty)
- [ ] Discretised state for Q-learning
- [ ] Tabular Q-learning in C#, training at accelerated time, save/load Q-table
- [ ] Learning curve export
- **Done when:** Q-learning director beats the random director on total reward.

## Phase 8: PPO with ML-Agents (extension)
- [ ] Agent wrapping the observation builder and reward
- [ ] Training config, train with `mlagents-learn`
- [ ] Optional: start from my demonstrations
- **Done when:** trained PPO model runs in Unity. Skip if time is short.

## Phase 9: Evaluation
- [ ] 20 held-out seeded test episodes
- [ ] Run every director (random, Cinemachine-only, imitation, Q-learning, PPO) on them
- [ ] Metrics: event visibility, occlusion time, cuts per minute, shot length, total reward
- [ ] Reward ablation
- [ ] Viewer test with 3–5 people (blind clip comparison)

## Phase 10: Report and video
- [ ] Report (≤1000 words) with dataset card, figures and tables
- [ ] 1-minute video: recording demonstrations, baseline vs learned directors, key results
- [ ] Zip: code, notebook, CSVs, trained models; credit reused code
