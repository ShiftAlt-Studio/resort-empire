import argparse
import json
import random
from datetime import datetime, timedelta, timezone
from pathlib import Path

NEEDS = ["Rooms", "Food", "Drinks", "Relax", "OceanView"]
BUILDINGS = ["Reception", "Restaurant", "BeachBar", "Pool", "Bungalows", "Spa"]
GUESTS = ["TravelBlogger", "WeddingCouple", "Investor", "Influencer"]
RATINGS = ["OneStar", "TwoStars", "ThreeStars", "FourStars", "FiveStars", "Perfect"]


class Writer:
    def __init__(self, handle, session_id, start):
        self.handle = handle
        self.session_id = session_id
        self.start = start
        self.clock = 0.0
        self.wave_id = ""
        self.wave_number = 1
        self.state = "AWAITING_WAVE"

    def write(self, event_type, **parameters):
        entry = {
            "event_type": event_type,
            "timestamp_utc": (self.start + timedelta(seconds=self.clock)).isoformat(),
            "session_id": self.session_id,
            "wave_id": self.wave_id,
            "state": self.state,
            "wave_number": self.wave_number,
            "session_elapsed_seconds": round(self.clock, 2),
            "parameters": [{"key": key, "value": str(value)} for key, value in parameters.items()],
        }
        self.handle.write(json.dumps(entry) + "\n")


def play_session(path, rng, first_wave, waves, start):
    session_id = "%032x" % rng.getrandbits(128)
    with path.open("w", encoding="utf-8") as handle:
        out = Writer(handle, session_id, start)
        out.write("session_start", platform="WindowsEditor", version="0.1")
        for offset in range(waves):
            number = first_wave + offset
            out.wave_number = number
            out.wave_id = "%032x" % rng.getrandbits(128)
            out.clock += rng.uniform(5, 20)
            out.state = "WAVE_INCOMING"
            out.write("wave_start")
            duration = rng.uniform(70, 140) + number * 3
            out.clock += 20
            out.state = "WAVE_ACTIVE"
            out.write("arrival_finished")
            for _ in range(rng.randint(0, 4)):
                out.clock += rng.uniform(3, 15)
                source, target = rng.sample(NEEDS, 2)
                out.write("worker_moved", **{"from": source, "to": target})
            if rng.random() < 0.6:
                out.clock += rng.uniform(2, 10)
                out.write("bottleneck_detected", need=rng.choice(NEEDS))
            if rng.random() < 0.5:
                out.clock += rng.uniform(2, 10)
                out.write("energy_used", need=rng.choice(NEEDS), energy_cost=3, boost_seconds=15)
            if rng.random() < 0.4:
                out.clock += 5
                guest = rng.choice(GUESTS)
                out.write("vip_accepted", guest=guest)
                out.write("vip_visit_start", guest=guest)
                stars = rng.randint(1, 5)
                out.clock += rng.uniform(20, 50)
                out.write("vip_visit_complete", guest=guest, stars=stars,
                          satisfaction_percent=stars * 20 - rng.randint(0, 9), perfect=stars == 5,
                          completed_main=3, total_main=3, bonus_completed=1, timed_out=False,
                          wall_duration_seconds=round(rng.uniform(20, 50), 1))
                out.write("vip_rewards_claimed", guest=guest, coins=100, energy=10, materials=2,
                          gems=0, reputation=20, resort_value=40)
            elif rng.random() < 0.5:
                out.write(rng.choice(["vip_declined", "vip_deferred", "vip_offer_expired"]),
                          guest=rng.choice(GUESTS))
            satisfaction = max(20.0, min(100.0, rng.gauss(72, 18)))
            rating = RATINGS[min(5, int(satisfaction // 20))]
            out.clock += duration
            out.state = "WAVE_COMPLETE"
            out.write("wave_complete", wave_number=number, duration_seconds=round(duration, 1),
                      partial_duration=False, rating=rating, satisfaction_percent=round(satisfaction, 1),
                      served_units=30, total_units=30, coins=120, energy=5, resort_value=30, materials=1)
            if rng.random() < 0.7:
                out.clock += 10
                out.write("building_upgraded", building=rng.choice(BUILDINGS),
                          level=rng.randint(2, 5), capacity=rng.randint(4, 12))
            out.write("wave_rewards_claimed", wave_number=number, coins=120, energy=5, materials=1, resort_value=30)
            out.wave_id = ""
            out.state = "AWAITING_WAVE"
        out.write("session_end", duration_seconds=round(out.clock, 1), reason="application_quit")


def main():
    parser = argparse.ArgumentParser(description="Generuje testovacie logy vo formate GameEventLogger")
    parser.add_argument("-o", "--output", type=Path, default=Path("sample_data"))
    parser.add_argument("--players", type=int, default=4)
    parser.add_argument("--seed", type=int, default=7)
    arguments = parser.parse_args()
    rng = random.Random(arguments.seed)
    base = datetime(2026, 12, 10, 16, 0, tzinfo=timezone.utc)
    for index in range(1, arguments.players + 1):
        folder = arguments.output / f"player{index}"
        folder.mkdir(parents=True, exist_ok=True)
        waves = 0
        for session in range(rng.randint(1, 3)):
            count = rng.randint(2, 4)
            start = base + timedelta(days=index, hours=session * 2)
            path = folder / f"resort-events-synthetic-{session + 1}.jsonl"
            play_session(path, rng, waves + 1, count, start)
            waves += count
    print("Vygenerovane testovacie data:", arguments.output)


if __name__ == "__main__":
    main()
