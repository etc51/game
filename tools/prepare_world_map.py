#!/usr/bin/env python3
"""Convert Natural Earth GeoJSON to the JsonUtility-friendly SOVEREIGN VECTOR map.

Only Python's standard library is required. Exterior rings are written CCW and
holes CW; every ring is an independent item in ``polygons``. The final point is
not repeated because Unity closes rendered rings implicitly.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from collections import OrderedDict
from pathlib import Path
from typing import Any, Iterable, Sequence

GAME_ROOT = Path(__file__).resolve().parents[1]
DEFAULT_INPUT = GAME_ROOT / "SourceAssets" / "NaturalEarth" / "ne_110m_admin_0_countries.geojson"
DEFAULT_OUTPUT = GAME_ROOT / "SovereignVector" / "Assets" / "StreamingAssets" / "Data" / "world-map.json"
DEFAULT_SOURCE_OUTPUT = DEFAULT_OUTPUT.with_name("SOURCE-world-map.txt")
COORDINATE_DIGITS = 6
MIN_RING_AREA = 1e-12


def signed_area(points: Sequence[dict[str, float]]) -> float:
    return 0.5 * sum(
        points[i]["x"] * points[(i + 1) % len(points)]["y"]
        - points[(i + 1) % len(points)]["x"] * points[i]["y"]
        for i in range(len(points))
    )


def ring_centroid(points: Sequence[dict[str, float]]) -> tuple[float, float]:
    area = signed_area(points)
    if abs(area) <= MIN_RING_AREA:
        return (
            sum(point["x"] for point in points) / len(points),
            sum(point["y"] for point in points) / len(points),
        )

    cross_sum_x = 0.0
    cross_sum_y = 0.0
    for index, point in enumerate(points):
        following = points[(index + 1) % len(points)]
        cross = point["x"] * following["y"] - following["x"] * point["y"]
        cross_sum_x += (point["x"] + following["x"]) * cross
        cross_sum_y += (point["y"] + following["y"]) * cross
    factor = 1.0 / (6.0 * area)
    return cross_sum_x * factor, cross_sum_y * factor


def clean_ring(raw_ring: Iterable[Sequence[float]], stats: dict[str, int]) -> list[dict[str, float]] | None:
    cleaned: list[dict[str, float]] = []
    seen: set[tuple[float, float]] = set()
    for raw_point in raw_ring:
        if len(raw_point) < 2:
            raise ValueError("A GeoJSON position has fewer than two coordinates")
        longitude = float(raw_point[0])
        latitude = float(raw_point[1])
        if not math.isfinite(longitude) or not math.isfinite(latitude):
            raise ValueError("A GeoJSON position is not finite")
        if not -180.0 <= longitude <= 180.0 or not -90.0 <= latitude <= 90.0:
            raise ValueError(f"Coordinate outside lon/lat bounds: {longitude}, {latitude}")
        point = (round(longitude, COORDINATE_DIGITS), round(latitude, COORDINATE_DIGITS))
        if point in seen:
            stats["duplicatePointsRemoved"] += 1
            continue
        seen.add(point)
        cleaned.append({"x": point[0], "y": point[1]})

    if len(cleaned) < 3 or abs(signed_area(cleaned)) <= MIN_RING_AREA:
        stats["degenerateRingsSkipped"] += 1
        return None
    return cleaned


def geometry_rings(geometry: dict[str, Any]) -> Iterable[tuple[list[Any], bool]]:
    geometry_type = geometry.get("type")
    coordinates = geometry.get("coordinates")
    if geometry_type == "Polygon":
        polygons = [coordinates]
    elif geometry_type == "MultiPolygon":
        polygons = coordinates
    else:
        raise ValueError(f"Unsupported geometry type: {geometry_type!r}")

    for polygon in polygons:
        if not polygon:
            continue
        for ring_index, ring in enumerate(polygon):
            yield ring, ring_index > 0


def valid_iso(value: Any) -> bool:
    return isinstance(value, str) and len(value) == 3 and value.isascii() and value.isalpha() and value != "-99"


def choose_iso(properties: dict[str, Any], stats: dict[str, int]) -> str:
    iso = properties.get("ISO_A3")
    if not valid_iso(iso):
        iso = properties.get("ADM0_A3")
        stats["isoFallbacks"] += 1
    if not valid_iso(iso):
        raise ValueError(f"No usable ISO_A3/ADM0_A3 for {properties.get('ADMIN')!r}")
    return str(iso).upper()


def finite_label(properties: dict[str, Any]) -> tuple[float, float] | None:
    longitude = properties.get("LABEL_X")
    latitude = properties.get("LABEL_Y")
    if isinstance(longitude, (int, float)) and isinstance(latitude, (int, float)):
        if math.isfinite(longitude) and math.isfinite(latitude):
            return float(longitude), float(latitude)
    return None


def convert(source: dict[str, Any]) -> tuple[dict[str, Any], dict[str, int]]:
    if source.get("type") != "FeatureCollection":
        raise ValueError("Expected a GeoJSON FeatureCollection")

    stats = {
        "sourceFeatures": len(source.get("features", [])),
        "isoFallbacks": 0,
        "duplicatePointsRemoved": 0,
        "degenerateRingsSkipped": 0,
        "exteriorPolygons": 0,
        "holes": 0,
        "antimeridianJumps": 0,
        "polarClosureSegments": 0,
    }
    countries: OrderedDict[str, dict[str, Any]] = OrderedDict()
    country_labels: dict[str, list[tuple[float, float] | None]] = {}

    for feature in source.get("features", []):
        properties = feature.get("properties") or {}
        iso3 = choose_iso(properties, stats)
        name_en = properties.get("NAME_EN") or properties.get("NAME_LONG") or properties.get("ADMIN") or iso3
        name_ru = properties.get("NAME_RU") or name_en
        label = finite_label(properties)
        country = countries.get(iso3)
        if country is None:
            country = {
                "iso3": iso3,
                "nameRu": str(name_ru),
                "nameEn": str(name_en),
                "labelLongitude": 0.0,
                "labelLatitude": 0.0,
                "polygons": [],
            }
            countries[iso3] = country
            labels: list[tuple[float, float] | None] = []
            country_labels[iso3] = labels
        country_labels[iso3].append(label)

        for raw_ring, is_hole in geometry_rings(feature["geometry"]):
            points = clean_ring(raw_ring, stats)
            if points is None:
                continue
            desired_ccw = not is_hole
            if (signed_area(points) > 0.0) != desired_ccw:
                points.reverse()
            for index, point in enumerate(points):
                following = points[(index + 1) % len(points)]
                if abs(point["x"] - following["x"]) > 180.0:
                    is_polar_closure = (
                        abs(point["x"]) == 180.0
                        and abs(following["x"]) == 180.0
                        and abs(point["y"] - following["y"]) <= 1e-6
                        and abs(point["y"]) >= 89.0
                    )
                    stats["polarClosureSegments" if is_polar_closure else "antimeridianJumps"] += 1
            country["polygons"].append({"points": points})
            stats["holes" if is_hole else "exteriorPolygons"] += 1

    result_countries = []
    for iso3 in sorted(countries):
        country = countries[iso3]
        label = next((item for item in country_labels[iso3] if item is not None), None)
        if label is None:
            exteriors = [polygon["points"] for polygon in country["polygons"] if signed_area(polygon["points"]) > 0.0]
            if not exteriors:
                raise ValueError(f"Country {iso3} has no non-degenerate exterior ring")
            largest = max(exteriors, key=lambda ring: abs(signed_area(ring)))
            label = ring_centroid(largest)
        country["labelLongitude"] = round(label[0], COORDINATE_DIGITS)
        country["labelLatitude"] = round(label[1], COORDINATE_DIGITS)
        result_countries.append(country)

    stats["countries"] = len(result_countries)
    stats["polygons"] = stats["exteriorPolygons"] + stats["holes"]
    stats["points"] = sum(len(polygon["points"]) for country in result_countries for polygon in country["polygons"])
    return {"countries": result_countries}, stats


def validate_document(document: dict[str, Any]) -> None:
    countries = document.get("countries")
    if not isinstance(countries, list) or not countries:
        raise ValueError("Output contains no countries")
    identifiers = set()
    for country in countries:
        for field in ("iso3", "nameRu", "nameEn", "labelLongitude", "labelLatitude", "polygons"):
            if field not in country:
                raise ValueError(f"Missing country field: {field}")
        if country["iso3"] in identifiers:
            raise ValueError(f"Duplicate ISO3: {country['iso3']}")
        identifiers.add(country["iso3"])
        for polygon in country["polygons"]:
            points = polygon["points"]
            if len(points) < 3:
                raise ValueError(f"Ring has fewer than three points: {country['iso3']}")
            coordinates = [(point["x"], point["y"]) for point in points]
            if len(coordinates) != len(set(coordinates)):
                raise ValueError(f"Ring contains duplicate points: {country['iso3']}")
            if abs(signed_area(points)) <= MIN_RING_AREA:
                raise ValueError(f"Ring is degenerate: {country['iso3']}")


def write_source_note(path: Path, source_path: Path, source_bytes: bytes, output_path: Path, stats: dict[str, int]) -> None:
    digest = hashlib.sha256(source_bytes).hexdigest()
    lines = [
        "SOVEREIGN VECTOR world map source and conversion",
        "",
        "Source: Natural Earth, 1:110m Cultural Vectors, Admin 0 - Countries.",
        "Catalogue: https://www.naturalearthdata.com/downloads/110m-cultural-vectors/",
        "License: Natural Earth public domain (https://www.naturalearthdata.com/about/terms-of-use/).",
        f"Local input: {source_path.name}",
        f"Input SHA-256: {digest}",
        "Input CRS: OGC:CRS84; coordinates remain equirectangular longitude/latitude in degrees.",
        f"Generator: game/tools/{Path(__file__).name}",
        f"Output: {output_path.name}",
        "",
        "Conversion rules:",
        "- ISO_A3 is used unless missing or -99; then ADM0_A3 is used.",
        "- Polygon and MultiPolygon are flattened to one entry per ring.",
        "- Exterior rings are CCW; holes are CW. Ring closure is implicit.",
        "- Coordinates are rounded to six decimal places; duplicate ring points are removed.",
        "- Antimeridian coordinates are not unwrapped or shifted. The runtime refuses to fill",
        "  rings containing a non-polar >180-degree segment and never draws that segment;",
        "  explicit -180/+180 closure segments near a geographic pole are preserved.",
        "- LABEL_X/LABEL_Y supply label anchors, with the largest exterior centroid as fallback.",
        "- No boundaries are synthesized or simplified.",
        "",
        "Statistics:",
    ]
    lines.extend(f"- {key}: {value}" for key, value in stats.items())
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", type=Path, default=DEFAULT_INPUT)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--source-output", type=Path, default=DEFAULT_SOURCE_OUTPUT)
    parser.add_argument("--pretty", action="store_true", help="Indent JSON; compact output is the default")
    parser.add_argument("--check", action="store_true", help="Validate an existing output instead of converting")
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    if args.check:
        document = json.loads(args.output.read_text(encoding="utf-8"))
        validate_document(document)
        print(f"OK: {args.output} ({len(document['countries'])} countries)")
        return

    source_bytes = args.input.read_bytes()
    source = json.loads(source_bytes.decode("utf-8-sig"))
    document, stats = convert(source)
    validate_document(document)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("w", encoding="utf-8", newline="\n") as output_file:
        json.dump(
            document,
            output_file,
            ensure_ascii=False,
            allow_nan=False,
            indent=2 if args.pretty else None,
            separators=None if args.pretty else (",", ":"),
        )
        output_file.write("\n")
    write_source_note(args.source_output, args.input, source_bytes, args.output, stats)
    print(json.dumps(stats, ensure_ascii=False, indent=2))
    print(f"Output bytes: {args.output.stat().st_size}")


if __name__ == "__main__":
    main()
