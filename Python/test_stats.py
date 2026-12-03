"""Report Section 4: mean reward, cuts per minute and Wilcoxon signed-rank tests on the test seeds.
Run from Python/: .venv/bin/python test_stats.py"""
import pandas as pd
from scipy.stats import wilcoxon

names = ["Random", "ClearShot", "Imitation", "QLearning"]
runs = {n: pd.read_csv(f"results/eval_{n}Policy_test.csv").set_index("seed") for n in names}

def compare(a, b):
    wins = int((runs[a].reward > runs[b].reward).sum())
    return f"{wins}/{len(runs[a])}, p = {wilcoxon(runs[a].reward, runs[b].reward).pvalue:.2g}"

for n, r in runs.items():
    vs = "" if n == "Random" else "  vs random " + compare(n, "Random")
    print(f"{n:10} {r.reward.mean():6.1f} ± {r.reward.std():5.1f}   {r.cuts.mean() / 2:4.1f} cuts/min{vs}")
print("QLearning vs Imitation", compare("QLearning", "Imitation"))
