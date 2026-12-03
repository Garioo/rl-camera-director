# RL Camera Director (MLME mini-project)

A learned camera director for a Unity arena. Cinemachine moves five cameras; four times a second a director
picks which one is live. Four directors are compared: imitation of my own directing (MLP), tabular Q-learning,
a random director and Cinemachine on its own (ClearShot).

- Report: `Report/report.docx`
- Demo video: `Report/demo.mp4`

## Just watch it
No Python and no training are needed: the trained models are included.

1. Open the project in **Unity 6000.6.0f1**. The packages install by themselves on first open.
2. Open `Assets/_Project/Scenes/Arena.unity` and press **Play**. The Q-learning director is live.
3. To watch another director, stop Play, select **Episode** in the Hierarchy, and drag one of the objects under
   **Episode > Policies** into the director's **Policy** field:

| Policies object | Director |
|---|---|
| Q-learning | Trained Q-table (`Models/qtable.csv`) |
| Imitation | MLP trained on my demonstrations (`Models/imitation_mlp.onnx`) |
| ClearShot | Cinemachine only, no learning |
| Random | Cuts to a random camera |
| Keyboard | You direct: keys 1–5 cut to cameras 1–5 |

An episode is a 2-minute fight. When it ends, the next one starts with the next seed.

## Reproduce the results
Everything is seeded, so the runs repeat exactly. In Unity, open the Arena scene and use the **Director** menu:

| Menu item | What it does | Output |
|---|---|---|
| Evaluate all on test seeds | Runs every director on test seeds 10000–10019 (Table 2) | `Python/results/eval_*_test.csv` |
| Evaluate all | Same on validation seeds 2000–2019 | `Python/results/eval_*.csv` |
| Train Q-learning | Retrains the Q-table (300 episodes, seeds 5000+) | `Assets/_Project/Models/qtable.csv`, `Python/results/qlearning_curve.csv` |
| Capture camera stills | Renders each camera (Figure 1) | `Report/figures/still_*.png` |

Python 3.10.12, set up once:

```bash
cd Python && python3.10 -m venv .venv && .venv/bin/pip install -r requirements.txt
```

- `Python/imitation.ipynb` retrains the imitation models on `Data/` and exports `imitation_mlp.onnx`.
- `Python/test_stats.py` prints Table 2 (means, cut rates, Wilcoxon tests) from the test CSVs.
- `Python/make_figures.py` makes the report figures in `Report/figures/`.

To record new demonstrations, set the policy to **Keyboard**, activate **Episode > Recorder** and press Play.
Each session is written to `Data/session_XX.csv`.

## Contents
- `Assets/_Project/Scripts/`: the arena and bots (`Arena`, `Hero`, `Enemy`, `EpisodeManager`), the shared
  observation and reward (`Observation`, `Reward`), the director and its policies (`CameraDirector`, `*Policy`),
  recording (`DemoRecorder`) and evaluation (`Evaluation`). `Editor/` holds the Director menu.
- `Assets/_Project/Models/`: `qtable.csv` is the Q-learning director used in the report (the same as
  `qtable_v4.csv`). `qtable_v1`–`v7` are the earlier reward and state versions, and `imitation_mlp.onnx` is the
  imitation director.
- `Data/`: my recorded demonstrations (5,842 rows), with a dataset card in `Data/DATASET_CARD.md`.
- `Python/results/`: the evaluation and training CSVs behind the report.

## Credits
Unity Cinemachine, Unity Inference Engine, scikit-learn and SciPy. No other code was reused.
