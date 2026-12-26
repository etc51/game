#!/usr/bin/env python3
"""Download documented open game source assets sequentially; no executables."""
from pathlib import Path
import time
import urllib.request

ROOT = Path(__file__).resolve().parents[1]
ASSETS = [
    (
        "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_110m_admin_0_countries.geojson",
        ROOT / "SourceAssets" / "NaturalEarth" / "ne_110m_admin_0_countries.geojson",
    ),
    (
        "https://raw.githubusercontent.com/pjcigan/skyplothelper/main/examples/data/world.topo.bathy.200412.3x5400x2700.jpg",
        ROOT / "SourceAssets" / "NASA" / "earth-day.jpg",
    ),
    (
        "https://raw.githubusercontent.com/pjcigan/skyplothelper/main/examples/data/BlackMarble_2016_01deg.jpg",
        ROOT / "SourceAssets" / "NASA" / "earth-night.jpg",
    ),
    (
        "https://raw.githubusercontent.com/google/fonts/main/ofl/manrope/Manrope%5Bwght%5D.ttf",
        ROOT / "SourceAssets" / "Manrope" / "Manrope.ttf",
    ),
    (
        "https://raw.githubusercontent.com/google/fonts/main/ofl/manrope/OFL.txt",
        ROOT / "SourceAssets" / "Manrope" / "OFL.txt",
    ),
]


def fetch(url: str, target: Path) -> None:
    target.parent.mkdir(parents=True, exist_ok=True)
    if target.exists() and target.stat().st_size > 100:
        print(f"EXISTS {target.name} {target.stat().st_size}", flush=True)
        return
    error = None
    for attempt in range(3):
        try:
            request = urllib.request.Request(url, headers={"User-Agent": "SovereignVector-Prototype/0.1"})
            with urllib.request.urlopen(request, timeout=90) as response:
                payload = response.read()
            if len(payload) < 100:
                raise ValueError(f"implausibly small response: {len(payload)}")
            temporary = target.with_suffix(target.suffix + ".part")
            temporary.write_bytes(payload)
            temporary.replace(target)
            print(f"SAVED {target.name} {len(payload)}", flush=True)
            return
        except Exception as exc:  # report and retry dropped downloads
            error = exc
            print(f"RETRY {attempt + 1} {target.name}: {exc}", flush=True)
            time.sleep(2 + attempt * 2)
    raise RuntimeError(f"failed {url}: {error}")


if __name__ == "__main__":
    failures = []
    for source, destination in ASSETS:
        try:
            fetch(source, destination)
        except RuntimeError as exc:
            failures.append(str(exc))
            print(f"SKIPPED {destination.name}: {exc}", flush=True)
    if failures:
        print(f"RESULT: {len(failures)} downloads unavailable", flush=True)
        raise SystemExit(1)
    print("RESULT: content downloads complete", flush=True)
