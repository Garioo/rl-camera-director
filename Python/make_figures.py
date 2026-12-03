"""Makes the report figures from the result CSVs and the Unity camera stills.
Run from Python/: .venv/bin/python make_figures.py  ->  ../Report/figures/fig*.png"""
from pathlib import Path

import matplotlib.pyplot as plt
import pandas as pd
from matplotlib.patches import FancyArrowPatch

RES, OUT = Path("results"), Path("../Report/figures")
WIDTH = 6.3  # inches, the text width of an A4 page
plt.rcParams.update({"font.size": 9, "axes.spines.top": False, "axes.spines.right": False, "savefig.dpi": 300,
                     "savefig.bbox": "tight"})


def fig1_stills():
    """The five cameras side by side (images rendered by Director > Capture camera stills in Unity)."""
    names = ["Close", "Wide", "Overhead", "Side", "Elite"]
    fig, axes = plt.subplots(2, 3, figsize=(WIDTH, 2.5))
    for i, ax in enumerate(axes.flat):
        ax.axis("off")
        if i < 5:
            ax.imshow(plt.imread(OUT / f"still_{i + 1}_{names[i]}.png"))
            ax.set_title(f"{i + 1}. {names[i]}", fontsize=9)
    fig.savefig(OUT / "fig1_cameras.png")


def fig2_system():
    """Four boxes in a row: what happens every decision step."""
    fig, ax = plt.subplots(figsize=(WIDTH, 1.0))
    ax.set(xlim=(0, 10), ylim=(0, 1))
    ax.axis("off")
    labels = ["Arena\n(seeded fight)", "Observation\n(106 numbers)", "Director\n(keep or cut)", "Cinemachine\n(5 cameras)"]
    for i, label in enumerate(labels):
        x = 0.2 + i * 2.5
        ax.add_patch(plt.Rectangle((x, 0.15), 2.0, 0.7, fill=False))
        ax.text(x + 1.0, 0.5, label, ha="center", va="center")
        if i < 3:
            ax.add_patch(FancyArrowPatch((x + 2.0, 0.5), (x + 2.5, 0.5), arrowstyle="->", mutation_scale=10))
    fig.savefig(OUT / "fig2_system.png")


def fig3_learning():
    """Q-learning training reward per episode."""
    c = pd.read_csv(RES / "qlearning_curve.csv")
    fig, ax = plt.subplots(figsize=(WIDTH * 0.75, 2.2))
    ax.plot(c.episode, c.reward.rolling(10).mean())
    ax.set(xlabel="Training episode", ylabel="Reward (10-episode average)")
    fig.savefig(OUT / "fig3_learning.png")


def fig4_test():
    """Mean reward per director on the test seeds."""
    names = {"Random": "Random", "ClearShot": "Cinemachine", "Imitation": "Imitation", "QLearning": "Q-learning"}
    means = [pd.read_csv(RES / f"eval_{f}Policy_test.csv").reward.mean() for f in names]
    fig, ax = plt.subplots(figsize=(WIDTH * 0.75, 2.2))
    bars = ax.bar(list(names.values()), means, color="#4a7fb5")
    ax.bar_label(bars, fmt="%.0f")
    ax.set(ylabel="Mean reward per episode")
    fig.savefig(OUT / "fig4_test.png")


if __name__ == "__main__":
    for make in [fig1_stills, fig2_system, fig3_learning, fig4_test]:
        make()
        plt.close("all")
    print("figures written to", OUT.resolve())
