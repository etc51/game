#!/usr/bin/env python3
"""Validate and copy completed country dossiers without treating null as zero."""
from __future__ import annotations

import json
import shutil
import sys
from collections import Counter
from pathlib import Path
from urllib.parse import urlparse

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "research"
DEST = ROOT / "game" / "research"
COUNTRIES = ("brazil", "china", "france", "germany", "india", "japan", "russia", "usa")
ISO3 = {"brazil": "BRA", "china": "CHN", "france": "FRA", "germany": "DEU", "india": "IND", "japan": "JPN", "russia": "RUS", "usa": "USA"}


def walk(value, path="$"):
    if isinstance(value, dict):
        yield path, value
        for key, child in value.items():
            yield from walk(child, f"{path}.{key}")
    elif isinstance(value, list):
        for index, child in enumerate(value):
            yield from walk(child, f"{path}[{index}]")


def validate(path: Path) -> tuple[dict, list[str]]:
    data = json.loads(path.read_text(encoding="utf-8"))
    errors: list[str] = []
    if not isinstance(data, dict):
        return data, ["root is not an object"]
    if data.get("iso3") != ISO3[path.stem]:
        errors.append(f"iso3 does not match {path.stem}")
    if data.get("asOf") != "2026-12-26":
        errors.append("unexpected asOf")

    sources = data.get("sources")
    if not isinstance(sources, list) or not sources:
        errors.append("sources missing")
        sources = []
    source_ids: set[str] = set()
    for index, source in enumerate(sources):
        if not isinstance(source, dict):
            errors.append(f"source {index} is not an object")
            continue
        source_id = source.get("id") or source.get("sourceId")
        if not isinstance(source_id, str) or not source_id:
            errors.append(f"source {index} has no id")
        elif source_id in source_ids:
            errors.append(f"duplicate source id {source_id}")
        else:
            source_ids.add(source_id)
        url = source.get("url")
        if not isinstance(url, str) or urlparse(url).scheme not in ("http", "https") or not urlparse(url).netloc:
            errors.append(f"source {source_id} has invalid HTTP(S) URL")
        accessed = source.get("accessed") or source.get("accessedDate") or source.get("accessDate") or source.get("accessedAt")
        if accessed != "2026-12-26":
            errors.append(f"source {source_id} has unexpected accessed date")

    references = 0
    for node_path, node in walk(data):
        for key in ("sourceId", "sourceIds", "sourceRefs"):
            if key not in node or (node_path.startswith("$.sources[") and key == "sourceId"):
                continue
            values = node[key] if isinstance(node[key], list) else [node[key]]
            for value in values:
                references += 1
                if value not in source_ids:
                    errors.append(f"unknown source {value!r} at {node_path}.{key}")
        for key in ("fictional", "fiction"):
            if key in node and node[key] is not True:
                errors.append(f"scenario marker is not true at {node_path}.{key}")

    gaps = data.get("researchGaps")
    if not isinstance(gaps, list) or not gaps:
        errors.append("researchGaps missing")
    if not path.with_suffix(".md").is_file():
        errors.append("companion Markdown report missing")
    return data, errors


def main() -> int:
    DEST.mkdir(parents=True, exist_ok=True)
    failed = False
    counts = Counter()
    for name in COUNTRIES:
        path = SOURCE / f"{name}.json"
        if not path.is_file():
            print(f"SKIP {name}: source not finished")
            continue
        try:
            data, errors = validate(path)
        except (OSError, UnicodeError, json.JSONDecodeError) as exc:
            print(f"FAIL {name}: {exc}")
            failed = True
            continue
        if errors:
            failed = True
            for error in errors:
                print(f"FAIL {name}: {error}")
            continue
        shutil.copy2(path, DEST / path.name)
        shutil.copy2(path.with_suffix(".md"), DEST / f"{name}.md")
        parties = data.get("parties")
        if not isinstance(parties, list):
            politics = data.get("politics", {})
            parties = politics.get("parties", []) if isinstance(politics, dict) else []
        military = data.get("military", {})
        equipment = military.get("equipment", []) if isinstance(military, dict) else []
        counts["countries"] += 1
        counts["sources"] += len(data.get("sources", []))
        counts["parties"] += len(parties) if isinstance(parties, list) else 0
        counts["equipment"] += len(equipment) if isinstance(equipment, list) else 0
        print(f"OK {name}: {len(data['sources'])} sources; copied JSON and Markdown")
    print("RESULT:", "FAIL" if failed else "PASS", dict(counts))
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
