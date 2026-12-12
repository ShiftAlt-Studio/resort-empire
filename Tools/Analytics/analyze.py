import argparse
import json
import re
import sys
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.ticker import MaxNLocator
import pandas as pd

RATING_ORDER = ["OneStar", "TwoStars", "ThreeStars", "FourStars", "FiveStars", "Perfect"]
RATING_SCORE = {name: index + 1 for index, name in enumerate(RATING_ORDER)}
NUMERIC_KEYS = {
    "duration_seconds", "satisfaction_percent", "served_units", "total_units",
    "coins", "energy", "resort_value", "materials", "gems", "reputation",
    "energy_cost", "boost_seconds", "level", "capacity", "stars",
    "completed_main", "total_main", "bonus_completed", "wall_duration_seconds",
    "elapsed_seconds",
}
BOOL_KEYS = {"partial_duration", "perfect", "timed_out"}
COLOR = "#2f7d6d"
COLOR_ALT = "#d9774a"


def player_of(path, root):
    relative = path.relative_to(root)
    if len(relative.parts) > 1:
        return relative.parts[0]
    return path.stem


def parse_value(key, value):
    if key in BOOL_KEYS:
        return str(value).lower() == "true"
    if key in NUMERIC_KEYS:
        try:
            return float(value)
        except (TypeError, ValueError):
            return None
    return value


def load_events(root):
    rows = []
    files = sorted(root.rglob("*.jsonl"))
    if not files:
        sys.exit("Ziadne .jsonl subory v: " + str(root))
    for path in files:
        player = player_of(path, root)
        with path.open(encoding="utf-8") as handle:
            for number, line in enumerate(handle, 1):
                line = line.strip()
                if not line:
                    continue
                try:
                    entry = json.loads(line)
                except json.JSONDecodeError:
                    print("Preskoceny chybny riadok", path.name, number)
                    continue
                row = {
                    "player": player,
                    "file": path.name,
                    "event_type": entry.get("event_type", ""),
                    "timestamp": pd.to_datetime(entry.get("timestamp_utc"), utc=True, errors="coerce"),
                    "session_id": entry.get("session_id", ""),
                    "wave_id": entry.get("wave_id", ""),
                    "wave_number": entry.get("wave_number", 0),
                    "session_elapsed_seconds": entry.get("session_elapsed_seconds", 0.0),
                }
                for param in entry.get("parameters") or []:
                    row[param["key"]] = parse_value(param["key"], param["value"])
                rows.append(row)
    frame = pd.DataFrame(rows)
    frame["wave_number"] = pd.to_numeric(frame["wave_number"], errors="coerce").fillna(0).astype(int)
    frame["session_key"] = frame["player"] + "/" + frame["session_id"]
    return drop_short_sessions(frame)


MIN_SESSION_SECONDS = 5.0


def drop_short_sessions(frame):
    longest = frame.groupby("session_key")["session_elapsed_seconds"].transform("max")
    return frame[longest >= MIN_SESSION_SECONDS].copy()


def of_type(events, name):
    return events[events["event_type"] == name].copy()


def rating_score(value):
    if value in RATING_SCORE:
        return RATING_SCORE[value]
    match = re.search(r"\d+", str(value))
    return float(match.group()) if match else None


def compute_metrics(events):
    waves = of_type(events, "wave_complete")
    full_waves = waves[waves["partial_duration"] != True]
    metrics = {
        "players": int(events["player"].nunique()),
        "sessions": int(events["session_key"].nunique()),
        "events": int(len(events)),
        "waves_completed": int(len(waves)),
        "waves_with_full_duration": int(len(full_waves)),
    }
    if len(waves):
        waves["rating_score"] = waves["rating"].map(rating_score)
        metrics["average_rating_stars"] = round(float(waves["rating_score"].mean()), 2)
        metrics["average_satisfaction_percent"] = round(float(waves["satisfaction_percent"].mean()), 1)
    if len(full_waves):
        metrics["average_wave_duration_seconds"] = round(float(full_waves["duration_seconds"].mean()), 1)
    moves = of_type(events, "worker_moved")
    metrics["worker_moves_total"] = int(len(moves))
    metrics["worker_moves_per_player"] = round(len(moves) / max(metrics["players"], 1), 1)
    energy = of_type(events, "energy_used")
    metrics["energy_used_total"] = float(energy["energy_cost"].sum()) if len(energy) else 0.0
    metrics["speed_ups_total"] = int(len(energy))
    metrics["upgrades_total"] = int(len(of_type(events, "building_upgraded")))
    for name in ("vip_accepted", "vip_deferred", "vip_declined", "vip_offer_expired", "vip_visit_complete"):
        metrics[name] = int(len(of_type(events, name)))
    visits = of_type(events, "vip_visit_complete")
    if len(visits):
        metrics["vip_average_stars"] = round(float(visits["stars"].mean()), 2)
    bottlenecks = of_type(events, "bottleneck_detected")
    metrics["bottlenecks_detected"] = int(len(bottlenecks))
    metrics["waves_with_bottleneck"] = int(bottlenecks.drop_duplicates(["player", "wave_id"]).shape[0])
    return metrics, waves, full_waves


def save(figure, output, name):
    path = output / name
    figure.tight_layout()
    figure.savefig(path, dpi=150)
    plt.close(figure)
    return path


def empty_chart(title, output, name):
    figure, axis = plt.subplots(figsize=(7, 4))
    axis.text(0.5, 0.5, "Ziadne data", ha="center", va="center", transform=axis.transAxes)
    axis.set_title(title)
    axis.set_axis_off()
    return save(figure, output, name)


def chart_wave_duration(full_waves, output):
    name = "01_wave_duration.png"
    title = "Priemerna dlzka vlny podla cisla vlny"
    if full_waves.empty:
        return empty_chart(title, output, name)
    grouped = full_waves.groupby("wave_number")["duration_seconds"].agg(["mean", "count"]).reset_index()
    figure, axis = plt.subplots(figsize=(7, 4))
    axis.bar(grouped["wave_number"], grouped["mean"], color=COLOR)
    axis.set_xlabel("Cislo vlny")
    axis.set_ylabel("Dlzka (s)")
    axis.set_title(title)
    axis.set_xticks(grouped["wave_number"])
    return save(figure, output, name)


def chart_rating(waves, output):
    name = "02_rating_distribution.png"
    title = "Rozdelenie hodnotenia vln"
    if waves.empty:
        return empty_chart(title, output, name)
    counts = waves["rating"].value_counts().reindex(RATING_ORDER).dropna()
    if counts.empty:
        counts = waves["rating"].value_counts().sort_index()
    figure, axis = plt.subplots(figsize=(7, 4))
    axis.bar(counts.index.astype(str), counts.values, color=COLOR)
    axis.set_xlabel("Hodnotenie")
    axis.set_ylabel("Pocet vln")
    axis.set_title(title)
    return save(figure, output, name)


def chart_worker_moves(events, output):
    name = "03_worker_moves.png"
    title = "Presuny workerov"
    moves = of_type(events, "worker_moved")
    if moves.empty:
        return empty_chart(title, output, name)
    routes = (moves["from"].astype(str) + " > " + moves["to"].astype(str)).value_counts().head(8)
    per_player = moves["player"].value_counts().sort_index()
    figure, (left, right) = plt.subplots(1, 2, figsize=(11, 4))
    left.barh(routes.index[::-1], routes.values[::-1], color=COLOR)
    left.set_title("Najcastejsie presuny")
    left.set_xlabel("Pocet")
    right.bar(per_player.index.astype(str), per_player.values, color=COLOR_ALT)
    right.set_title("Presuny podla hraca")
    right.set_ylabel("Pocet")
    figure.suptitle(title)
    return save(figure, output, name)


def chart_energy(events, output):
    name = "04_energy_usage.png"
    title = "Vyuzitie Energy (Speed Up)"
    energy = of_type(events, "energy_used")
    if energy.empty:
        return empty_chart(title, output, name)
    per_wave = energy.groupby("wave_number")["energy_cost"].sum()
    per_need = energy["need"].value_counts()
    figure, (left, right) = plt.subplots(1, 2, figsize=(11, 4))
    left.bar(per_wave.index, per_wave.values, color=COLOR)
    left.set_xlabel("Cislo vlny")
    left.set_ylabel("Spotrebovana Energy")
    left.set_title("Energy podla vlny")
    right.bar(per_need.index.astype(str), per_need.values, color=COLOR_ALT)
    right.set_ylabel("Pocet Speed Up")
    right.set_title("Speed Up podla potreby")
    figure.suptitle(title)
    return save(figure, output, name)


def chart_upgrades(events, output):
    name = "05_upgrades.png"
    title = "Upgrady budov"
    upgrades = of_type(events, "building_upgraded")
    if upgrades.empty:
        return empty_chart(title, output, name)
    per_building = upgrades["building"].value_counts()
    per_wave = upgrades.groupby("wave_number").size()
    figure, (left, right) = plt.subplots(1, 2, figsize=(11, 4))
    left.bar(per_building.index.astype(str), per_building.values, color=COLOR)
    left.set_ylabel("Pocet upgradov")
    left.set_title("Podla budovy")
    right.plot(per_wave.index, per_wave.values, marker="o", color=COLOR_ALT)
    right.xaxis.set_major_locator(MaxNLocator(integer=True))
    right.yaxis.set_major_locator(MaxNLocator(integer=True))
    left.yaxis.set_major_locator(MaxNLocator(integer=True))
    right.set_xlabel("Cislo vlny")
    right.set_ylabel("Pocet upgradov")
    right.set_title("Podla vlny")
    figure.suptitle(title)
    return save(figure, output, name)


def chart_vip(events, output):
    name = "06_vip_visits.png"
    title = "VIP navstevy"
    names = ["vip_accepted", "vip_deferred", "vip_declined", "vip_offer_expired"]
    counts = [len(of_type(events, item)) for item in names]
    visits = of_type(events, "vip_visit_complete")
    if sum(counts) == 0 and visits.empty:
        return empty_chart(title, output, name)
    figure, (left, right) = plt.subplots(1, 2, figsize=(11, 4))
    left.bar(["Prijate", "Odlozene", "Odmietnute", "Vyprsane"], counts, color=COLOR)
    left.set_ylabel("Pocet ponuk")
    left.set_title("Reakcia na VIP ponuky")
    if visits.empty:
        right.text(0.5, 0.5, "Ziadne dokoncene navstevy", ha="center", va="center", transform=right.transAxes)
        right.set_axis_off()
    else:
        stars = visits["stars"].value_counts().sort_index()
        right.bar(stars.index.astype(int).astype(str), stars.values, color=COLOR_ALT)
        right.set_xlabel("Hviezdy")
        right.set_ylabel("Pocet navstev")
        right.set_title("Vysledok dokoncenych navstev")
    figure.suptitle(title)
    return save(figure, output, name)


def write_report(metrics, output):
    (output / "summary.json").write_text(json.dumps(metrics, indent=2, ensure_ascii=False), encoding="utf-8")
    pd.DataFrame(list(metrics.items()), columns=["metric", "value"]).to_csv(output / "summary.csv", index=False)
    lines = ["Suhrn analyzy herných dat", ""]
    lines += [f"{key}: {value}" for key, value in metrics.items()]
    text = "\n".join(lines)
    (output / "report.txt").write_text(text, encoding="utf-8")
    return text


def main():
    parser = argparse.ArgumentParser(description="Analyza herných logov Resort Empire")
    parser.add_argument("input", type=Path, help="Priecinok s .jsonl logmi (podpriecinok = jeden hrac)")
    parser.add_argument("-o", "--output", type=Path, default=Path("analytics_output"))
    arguments = parser.parse_args()
    if not arguments.input.is_dir():
        sys.exit("Vstupny priecinok neexistuje: " + str(arguments.input))
    arguments.output.mkdir(parents=True, exist_ok=True)
    events = load_events(arguments.input)
    metrics, waves, full_waves = compute_metrics(events)
    charts = [
        chart_wave_duration(full_waves, arguments.output),
        chart_rating(waves, arguments.output),
        chart_worker_moves(events, arguments.output),
        chart_energy(events, arguments.output),
        chart_upgrades(events, arguments.output),
        chart_vip(events, arguments.output),
    ]
    print(write_report(metrics, arguments.output))
    print()
    for chart in charts:
        print("Graf ulozeny:", chart)


if __name__ == "__main__":
    main()