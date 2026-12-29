"""Correlate an explicit game observation with an optional issue 164 CSV, on host QPC."""
import argparse
import csv
import json
import re
from collections import Counter, defaultdict
from pathlib import Path


def read_rows(file):
    with file.open(encoding="utf-8-sig", newline="") as source:
        yield from csv.DictReader(source)


def read_pad(path, origin, hz, pid, mode, low, high):
    rows = []
    game, selected = set(), set()
    with path.open(encoding="utf-8-sig", newline="") as source:
        header = dict(re.findall(r"(\w+)=([\d.]+)", next(source)))
        if int(header["qpc_hz"]) != hz:
            raise ValueError("Different performance counter clocks")
        offset = (int(header["origin_qpc"]) - origin) * 1000 / hz
        if offset > high or offset + float(header["duration_ms"]) < low:
            raise ValueError("No time overlap with the application capture")
        for r in csv.DictReader(line for line in source if not line.startswith("#")):
            t = offset + float(r["ms"])
            stage = r["stage"]
            if stage == "ControllerMode":
                selected.add("gamepad" if int(r["c"]) == 1 else "virtual")
            if not low <= t <= high:
                continue
            if stage == "GameCpu":
                game.add(int(r["sequence"]))
            if stage not in ("TouchMouse", "PhysicalPad", "VirtualPadWritten", "ViiperUsbRequest",
                             "PlaybackSession", "ViiperPlayback", "PhysicalCross", "VirtualCross"):
                continue
            a, b, c, d = (int(r[k]) for k in "abcd")
            if stage == "PlaybackSession" and a != pid:
                continue
            rows.append((t, stage, a, b, c, d, int(r["sequence"])))
    if selected != {mode} or mode == "native":
        raise ValueError("Wrong controller mode for this capture")
    if not rows:
        raise ValueError("No matching controller observations during overlap")
    if game and pid not in game:
        raise ValueError("No matching foreground game PID during overlap")
    return rows, {k: int(header[k]) for k in ("dropped", "bridge_lost") if k in header}


def timeline(tag, pad=None):
    def path(s):
        return tag.with_name(tag.name + s)
    log = path(".txt").read_text()
    route = path("-routes.txt").read_text()
    if ("finish" not in route or "stop=0" not in log or "lost=0 rtLost=0" not in log
            or "over=0" not in log or "Raw Input unavailable" in log
            or "Enable " in log or "ProcessTrace status" in log or "audioDecodeFailures=0" not in log):
        raise ValueError("Incomplete observer data. Inspect the trace and route logs.")
    pid = int(re.search(r"ready pid=(\d+)", log)[1])
    origin, hz = map(int, re.search(r"qpc=(\d+) hz=(\d+)", log).groups())
    end = int(re.search(r"finish qpc=(\d+)", log)[1])
    mode = re.search(r"ready mode=(\w+)", route)[1]

    def ms(row):
        return (int(row["qpc"]) - origin) * 1000 / hz

    points = defaultdict(Counter)
    def add(t, key, value=1):
        points[int(t // 20)][key] += value

    frames = []
    for row in read_rows(path("-events.csv")):
        t = ms(row)
        if row["kind"] == "dxgi" and row["id"] in ("42", "55"):
            frames.append(t)
            add(t, "presents")
        if row["description"].endswith(".IAudioClient__Start"):
            add(t, "game_audio_starts")
        if row["description"].endswith(".IAudioClient__Stop"):
            add(t, "game_audio_stops")
    frames.sort()
    for row in read_rows(path("-movement.csv")):
        add(ms(row), "mouse_reports" if row["event"] == "move" else row["event"],
            int(row["count"]) if row["event"] == "move" else 1)
    for row in read_rows(path("-sessions.csv")):
        if int(row["qpcHz"]) != hz:
            raise ValueError("Session observer frequency mismatch")
        t = ms(row)
        if not 0 <= t <= (end - origin) * 1000 / hz:
            continue
        role = row["endpoint"]
        if row["event"] in ("Active", "Inactive", "Expired", "Disconnected", "Exclusive", "Removed"):
            add(t, role + "_" + row["event"].lower())
        if row["event"] == "sample":
            add(t, role + "_samples")
            if int(row["state"]) > 0:
                add(t, role + "_active_samples")
                if int(row["peak"]) == 0:
                    add(t, role + "_silent_samples")
    losses = {}
    if pad:
        data, losses = read_pad(pad, origin, hz, pid, mode, 0, (end - origin) * 1000 / hz)
        for t, stage, a, b, c, d, seq in data:
            if stage == "TouchMouse":
                add(t, "touch_mouse_dispatches", a+b)
            elif stage in ("VirtualPadWritten", "PhysicalPad"):
                source = "viiper" if stage == "VirtualPadWritten" else "pad"
                add(t, source + "_reports", a)
                add(t, source + "_changes", c)
                add(t, source + "_drift_changes", b-c)
                if stage == "PhysicalPad":
                    add(t, "touch_mode_" + str(seq))
                if d & 8:
                    add(t, source + "_touch_windows")
                if d & 7:
                    add(t, source + "_non_neutral_windows")
            elif stage == "ViiperUsbRequest":
                add(t, "usb_" + {1:"start", 2:"stop", 3:"clear_halt", 4:"configuration", 5:"disconnect"}[a])
            elif stage == "PlaybackSession" and b in (1,2):
                add(t, "app_virtual_active" if b == 1 else "app_virtual_inactive")
            elif stage == "ViiperPlayback" and a in (1,2):
                add(t, "backend_selected" if a == 1 else "backend_stopped")
            elif stage in ("PhysicalCross", "VirtualCross") and a:
                add(t, stage)
    if not frames:
        raise ValueError("No frame submissions observed. Verify the graphics API and tracing permissions.")
    totals = Counter()
    for point in points.values():
        totals.update(point)
    gaps = []
    for left, right in zip(frames, frames[1:]):
        if right - left <= 250:
            continue
        nearby = Counter()
        for bucket, point in points.items():
            if left-250 <= bucket*20 <= right+100:
                nearby.update(point)
        gaps.append(dict(after_ms=round(left, 2), gap_ms=round(right-left, 2), nearby=dict(nearby)))
    fields = sorted(totals)
    with path("-timeline.csv").open("w", newline="", encoding="utf-8") as out:
        writer = csv.writer(out)
        writer.writerow(["ms", *fields])
        for bucket in sorted(points):
            writer.writerow([bucket*20, *(points[bucket][key] for key in fields)])
    return dict(mode=mode, game_pid=pid, app_capture=bool(pad), trace_losses=losses,
                totals=dict(totals), gaps_over_250_ms=gaps, frames_observed=bool(frames))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tag", type=Path, help="Path prefix of the external trace")
    parser.add_argument("pad", type=Path, nargs="?", help="Matching DS4Windows gameplay CSV")
    args = parser.parse_args()
    print(json.dumps(timeline(args.tag, args.pad), indent=2))
