"""Recompute the published section 6.5 examples. Requires Python 3.8+ only."""

import json
import math
from pathlib import Path
from statistics import mean, pstdev


DATA = Path(__file__).resolve().parents[1] / "Assets/StreamingAssets/osiria-study-demo.json"


def check(label, actual, expected):
    if actual != expected:
        raise ValueError(f"{label}: expected {expected!r}, got {actual!r}")
    print(f"{label}: {actual}")


def main():
    source = json.loads(DATA.read_text(encoding="utf-8-sig"))
    stores = {
        row["id"]: (row["values"]["ticket"], row["profit"], row["values"]["orders"])
        for row in source["shops"] if not row.get("candidate", False)
    }
    home = source["homeId"]
    peers = sorted(code for code in stores if code != home)
    check("Reference and comparison stores", (home, len(peers)), ("HOME", 27))

    # Axes are scaled over all 28 stores, including the reference store.
    scale = [pstdev(column) or 1.0 for column in zip(*stores.values())]
    coordinates = {
        code: [(x - origin) / sd for x, origin, sd in zip(values, stores[home], scale)]
        for code, values in stores.items()
    }
    high = min(peers, key=lambda code: (-stores[code][1], code))
    check("Highest-profit comparison store", high, "S09")
    from_home = {p: math.dist(coordinates[p], coordinates[home]) for p in peers}
    from_high = {p: math.dist(coordinates[p], coordinates[high]) for p in peers}

    def members(home_radius, high_radius=math.inf):
        return [p for p in peers if from_home[p] <= home_radius + 1e-8
                and from_high[p] <= high_radius + 1e-8]

    def summary(group):
        # The UI rounds mean tickets (won) to the nearest integer, halves up.
        ticket = math.floor(mean(stores[p][0] for p in group) + 0.5)
        recommended = min(group, key=lambda p: (-stores[p][1], p))
        return len(group), ticket, recommended

    initial_radius = sorted(from_home.values())[9]
    initial_group = members(initial_radius)
    check("6.5.1 initial radius (displayed)", round(initial_radius, 2), 1.38)
    check("6.5.1 (count, mean ticket in won, recommendation)",
          summary(initial_group), (10, 17094, "S11"))

    check("6.5.2 distances from HOME to (S11, S17)",
          (round(from_home["S11"], 2), round(from_home["S17"], 2)), (1.18, 1.29))
    check("6.5.2 HOME and S17 daily orders", (stores[home][2], stores["S17"][2]), (46, 46))
    check("6.5.2 HOME and S17 ticket in won", (stores[home][0], stores["S17"][0]),
          (16789, 18705))

    check("6.5.3 intersection at radii 1.38 and 2.00", members(1.38, 2.00), [])
    intersection = members(1.38, 2.70)
    check("6.5.3 intersection at radii 1.38 and 2.70",
          intersection, ["S01", "S11", "S13", "S17"])
    check("6.5.3 (count, mean ticket in won, recommendation)",
          summary(intersection), (4, 17828, "S11"))

    baseline, expanded = members(1.38), members(1.41)
    check("6.5.4 baseline at 1.38", summary(baseline), (10, 17094, "S11"))
    check("6.5.4 expanded group at 1.41", summary(expanded), (12, 16780, "S21"))
    check("6.5.4 added stores", sorted(set(expanded) - set(baseline)), ["S10", "S21"])


if __name__ == "__main__":
    main()
