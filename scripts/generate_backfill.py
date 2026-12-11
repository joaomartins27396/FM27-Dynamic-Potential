#!/usr/bin/env python3
"""
One-off backfill generator for FM 27 Dynamic Potential Mod.

Reads BepInEx/FM27DynamicPotential_Audit.csv for a given save's date range,
aggregates net PA deltas per UniqueId, and writes a one-shot <SaveKey>.backfill.tsv
into BepInEx/config/FM27DynamicPotential_State/ for the mod to apply & verify on
the next save load.
"""

from __future__ import annotations

import argparse
import csv
import os
import sys
from collections import Counter
from pathlib import Path

DEFAULT_GAME_DIR = Path(
    "/home/jmartins/.local/share/Steam/steamapps/common/Football Manager 27"
)
DEFAULT_SAVE_KEY = "_Martins Martins - Benfica the new start_"


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Generate a one-shot PA backfill TSV from FM27DynamicPotential_Audit.csv."
    )
    parser.add_argument(
        "--audit",
        type=Path,
        default=DEFAULT_GAME_DIR / "BepInEx" / "FM27DynamicPotential_Audit.csv",
        help="Path to FM27DynamicPotential_Audit.csv",
    )
    parser.add_argument(
        "--state-dir",
        type=Path,
        default=DEFAULT_GAME_DIR
        / "BepInEx"
        / "config"
        / "FM27DynamicPotential_State",
        help="Path to FM27DynamicPotential_State directory",
    )
    parser.add_argument(
        "--save-key",
        default=DEFAULT_SAVE_KEY,
        help="Exact SaveKey prefix (matches <SaveKey>.state)",
    )
    parser.add_argument(
        "--from-date",
        default="2026-08-05",
        help="Inclusive start GameDate (YYYY-MM-DD)",
    )
    parser.add_argument(
        "--to-date",
        default="2026-12-07",
        help="Inclusive end GameDate (YYYY-MM-DD)",
    )
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help="Print summary without writing the backfill TSV",
    )
    return parser.parse_args()


def load_club_report_uids(state_dir: Path, save_key: str) -> set[int]:
    report_path = state_dir / f"{save_key}.reports.tsv"
    uids: set[int] = set()
    if not report_path.exists():
        return uids
    with report_path.open("r", encoding="utf-8-sig") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            parts = line.split("\t")
            if len(parts) >= 3:
                try:
                    uids.add(int(parts[2]))
                except ValueError:
                    pass
    return uids


def main() -> int:
    args = parse_args()
    if not args.audit.exists():
        print(f"ERROR: Audit CSV not found: {args.audit}", file=sys.stderr)
        return 1

    dates = Counter()
    aggregated: dict[int, dict[str, object]] = {}

    with args.audit.open("r", encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        for row in reader:
            game_date = (row.get("GameDate") or "").strip()
            if not game_date:
                continue
            if game_date < args.from_date or game_date > args.to_date:
                continue

            try:
                uid = int(row["UniqueId"])
                delta = int(row["Delta"])
                old_pa = int(row["OldPA"])
            except (KeyError, ValueError):
                continue

            name = (row.get("Name") or "").replace("\t", " ").strip()
            dates[game_date] += 1

            entry = aggregated.get(uid)
            if entry is None:
                aggregated[uid] = {
                    "uid": uid,
                    "net_delta": delta,
                    "old_pa": old_pa,
                    "name": name,
                    "hits": 1,
                }
            else:
                entry["net_delta"] = int(entry["net_delta"]) + delta
                entry["hits"] = int(entry["hits"]) + 1
                if name:
                    entry["name"] = name

    nonzero = [e for e in aggregated.values() if int(e["net_delta"]) != 0]
    nonzero.sort(key=lambda e: int(e["uid"]))

    pos_count = sum(1 for e in nonzero if int(e["net_delta"]) > 0)
    neg_count = sum(1 for e in nonzero if int(e["net_delta"]) < 0)

    print(f"Audit source : {args.audit}")
    print(f"Date filter  : {args.from_date} .. {args.to_date}")
    print(f"Cycles found : {dict(sorted(dates.items()))}")
    print(
        f"Players      : {len(nonzero)} net non-zero ({pos_count} positive, {neg_count} negative)"
    )

    club_uids = load_club_report_uids(args.state_dir, args.save_key)
    if club_uids:
        club_entries = [e for e in nonzero if int(e["uid"]) in club_uids]
        club_entries.sort(key=lambda e: (-int(e["net_delta"]), str(e["name"])))
        print(f"\nHuman club players in backfill ({len(club_entries)}):")
        for e in club_entries:
            old_pa = int(e["old_pa"])
            net = int(e["net_delta"])
            target = max(1, min(200, old_pa + net))
            print(
                f"  - {e['name']} (UID={e['uid']}): {old_pa} -> {target} ({net:+d}, {e['hits']} cycle(s))"
            )

    out_path = args.state_dir / f"{args.save_key}.backfill.tsv"
    if args.dry_run:
        print(f"\n[DRY-RUN] Would write {len(nonzero)} entries to {out_path}")
        return 0

    args.state_dir.mkdir(parents=True, exist_ok=True)
    with out_path.open("w", encoding="utf-8", newline="\n") as f:
        f.write(
            f"# FM27 Dynamic Potential One-Shot Backfill ({args.from_date}..{args.to_date})\n"
        )
        f.write("# UniqueId\tNetDelta\tExpectedOldPA\tPlayerName\n")
        for e in nonzero:
            f.write(
                f"{e['uid']}\t{e['net_delta']}\t{e['old_pa']}\t{e['name']}\n"
            )

    print(f"\nWrote {len(nonzero)} entries to {out_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
