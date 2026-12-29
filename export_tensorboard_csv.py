import csv
import glob
import os
import sys
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator


TAGS = [
    "Environment/Cumulative Reward",
    "Environment/Episode Length",
    "Environment/Lesson Number/curriculum_phase",
    "Policy/Learning Rate",
    "Policy/Epsilon",
    "Policy/Entropy",
    "Losses/Policy Loss",
    "Losses/Value Loss",
]


def export_run(run_dir: str, out_csv: str) -> None:
    pattern = os.path.join(run_dir, "**", "events.out.tfevents.*")
    files = glob.glob(pattern, recursive=True)
    if not files:
        raise FileNotFoundError(f"TensorBoard event dosyasi bulunamadi: {pattern}")

    acc = EventAccumulator(files[0])
    acc.Reload()
    available = set(acc.Tags().get("scalars", []))

    rows_by_step = {}
    used_tags = []
    for tag in TAGS:
        if tag not in available:
            continue
        used_tags.append(tag)
        for ev in acc.Scalars(tag):
            rows_by_step.setdefault(ev.step, {})[tag] = ev.value

    os.makedirs(os.path.dirname(out_csv), exist_ok=True)
    with open(out_csv, "w", newline="", encoding="utf-8") as f:
        writer = csv.writer(f, delimiter=";")
        writer.writerow(["Step"] + used_tags)
        for step in sorted(rows_by_step.keys()):
            row = [step] + [
                f"{rows_by_step[step][t]:.6f}" if t in rows_by_step[step] else ""
                for t in used_tags
            ]
            writer.writerow(row)

    print(f"Exported {len(rows_by_step)} steps -> {out_csv}")


if __name__ == "__main__":
    run_id = sys.argv[1] if len(sys.argv) > 1 else "Safety_Test_v3"
    run_dir = os.path.join("results", run_id)
    out_csv = os.path.join("Logs", f"{run_id}_tb_metrics.csv")
    export_run(run_dir, out_csv)
