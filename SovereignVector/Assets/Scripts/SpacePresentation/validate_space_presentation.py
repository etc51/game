#!/usr/bin/env python3
"""Read-only static contract checks; never launches Unity or writes project files."""

from __future__ import annotations

import hashlib
import re
import struct
import sys
from pathlib import Path

MODULE = Path(__file__).resolve().parent
PROJECT = MODULE.parents[2]
ASSETS = PROJECT / "Assets"
SHADERS = ASSETS / "Shaders" / "Space"
RESOURCES = ASSETS / "Resources" / "Space"
CONTROLLER = MODULE / "LunarPresentationController.cs"

ERRORS: list[str] = []
CHECKS = 0


def check(condition: bool, message: str) -> None:
    global CHECKS
    CHECKS += 1
    if not condition:
        ERRORS.append(message)


def text(path: Path) -> str:
    check(path.is_file(), f"Missing file: {path.relative_to(PROJECT)}")
    return path.read_text(encoding="utf-8") if path.is_file() else ""


def jpeg_dimensions(data: bytes) -> tuple[int, int]:
    if not data.startswith(b"\xff\xd8"):
        raise ValueError("Not a JPEG")
    offset = 2
    sof = {0xC0, 0xC1, 0xC2, 0xC3, 0xC5, 0xC6, 0xC7, 0xC9, 0xCA, 0xCB, 0xCD, 0xCE, 0xCF}
    while offset + 3 < len(data):
        if data[offset] != 0xFF:
            offset += 1
            continue
        while offset < len(data) and data[offset] == 0xFF:
            offset += 1
        if offset >= len(data):
            break
        marker = data[offset]
        offset += 1
        if marker in {0x01, 0xD8, 0xD9} or 0xD0 <= marker <= 0xD7:
            continue
        if offset + 2 > len(data):
            break
        length = struct.unpack(">H", data[offset:offset + 2])[0]
        if length < 2 or offset + length > len(data):
            break
        if marker in sof:
            if length < 7:
                break
            height, width = struct.unpack(">HH", data[offset + 3:offset + 7])
            return width, height
        offset += length
    raise ValueError("JPEG dimensions not found")


def balanced_csharp(source: str) -> bool:
    # Strip strings and comments sufficiently for delimiter checks, not for compilation.
    stripped = re.sub(r'@?"(?:""|\\.|[^"\\])*"', '""', source)
    stripped = re.sub(r"'(?:\\.|[^'\\])'", "''", stripped)
    stripped = re.sub(r"//.*?$|/\*.*?\*/", "", stripped, flags=re.MULTILINE | re.DOTALL)
    return stripped.count("{") == stripped.count("}") and stripped.count("(") == stripped.count(")")


def main() -> int:
    required = [
        MODULE / "MissionPresentationData.cs",
        MODULE / "LunarMeshFactory.cs",
        MODULE / "LunarTelemetryView.cs",
        CONTROLLER,
        MODULE / "API.md",
        RESOURCES / "SOURCES.md",
        RESOURCES / "moon-lroc-color-2k.jpg",
        RESOURCES / "moon-lroc-color-2k.jpg.meta",
    ]
    for path in required:
        check(path.is_file(), f"Required module file is absent: {path}")

    controller = text(CONTROLLER)
    normalized = re.sub(r"\s+", " ", controller)
    for signature in (
        r"public void Initialize\(Camera camera\)",
        r"public void Play\(MissionPresentationData resolvedOutcome\)",
        r"public void Skip\(\)",
        r"public void SetReducedMotion\(bool enabled\)",
        r"public void ReturnToMap\(\)",
    ):
        check(re.search(signature, normalized) is not None, f"Public API mismatch: {signature}")

    cs_files = sorted(MODULE.glob("*.cs"))
    check(len(cs_files) == 4, f"Expected four C# module files, found {len(cs_files)}")
    forbidden = {
        r"\b(?:UnityEngine|System)\.Random\b": "RNG use",
        r"\bRandom\.": "RNG member access",
        r"\bDeterministicRandom\b": "gameplay RNG dependency",
        r"\bPlayerPrefs\b": "persistent settings mutation risk",
        r"Time\.timeScale": "global time mutation",
        r"\bCamera\.main\b": "implicit camera lookup",
        r"\bnew\s+Material\s*\(": "runtime material allocation",
        r"\bObject\.Instantiate\b|\bInstantiate\s*\(": "runtime object instantiation",
        r"\bParticleSystem\b": "particle dependency",
        r"\bRigidbody\b|\bCollider\b": "physics dependency",
        r"\bSovereignVector\.(?:Core|Map|UI|Effects)\b": "forbidden project-layer dependency",
        r"\bGameApp\b|\bWorldMapController\b": "forbidden integration dependency",
    }
    for path in cs_files:
        source = text(path)
        check(balanced_csharp(source), f"Unbalanced C# delimiters: {path.name}")
        for pattern, description in forbidden.items():
            check(re.search(pattern, source) is None, f"{description} in {path.name}: /{pattern}/")

    check("RequireResource<Texture2D>(\"World/earth-day\")" in controller, "Existing NASA Earth day texture is not reused")
    check("Resources.Load<Texture2D>(\"World/earth-night\")" in controller, "Existing NASA Earth night texture is not reused")
    check("Time.unscaledDeltaTime" in controller, "Presentation timing must not depend on timeScale")
    check("MaterialPropertyBlock" in controller, "Shared-material property blocks are required")
    check("ownedMeshes" in controller and "Destroy(ownedMeshes[i])" in controller, "Generated meshes must have bounded lifetime")

    star_match = re.search(r"StarCounts\s*=\s*\{([^}]+)\}", controller)
    check(star_match is not None, "Star count declaration not found")
    if star_match:
        counts = [int(value.strip()) for value in star_match.group(1).split(",")]
        check(len(counts) == 4, "Exactly four star planes are required")
        check(sum(counts) <= 1024 and counts == sorted(counts), "Star budget/order violated")

    for name, maximum in (("DepartureDuration", 2.5), ("TransferDuration", 2.0),
                          ("OrbitDuration", 2.0), ("LandingDuration", 2.5)):
        match = re.search(rf"{name}\s*=\s*([0-9.]+)f", controller)
        check(match is not None and float(match.group(1)) <= maximum, f"Duration budget violated: {name}")

    shader_guids = {}
    heavy_shader = re.compile(
        r"\bGrabPass\b|\btex3D\b|\braymarch|\bvolumetric|\bcompute\b|\bgeometry\b|"
        r"\btessell|_CameraOpaqueTexture|_CameraDepthTexture|#pragma\s+require|\bSV_StencilRef\b",
        re.IGNORECASE,
    )
    for shader_name in ("SpaceBody", "SpaceTrail", "SpaceStarfield", "SpaceSurface"):
        shader_path = SHADERS / f"{shader_name}.shader"
        source = text(shader_path)
        check("#pragma target 2.0" in source, f"{shader_name}: target 2.0 required")
        check("UniversalPipeline" in source and "Core.hlsl" in source, f"{shader_name}: URP include/tag missing")
        check(heavy_shader.search(source) is None, f"{shader_name}: heavy or screen-dependent shader operation")
        check(len(re.findall(r"^\s*Pass\s*$", source, re.MULTILINE)) == 1, f"{shader_name}: exactly one pass required")
        meta = text(shader_path.with_suffix(shader_path.suffix + ".meta"))
        guid_match = re.search(r"^guid:\s*([0-9a-f]{32})$", meta, re.MULTILINE)
        check(guid_match is not None, f"{shader_name}: invalid shader meta GUID")
        if guid_match:
            shader_guids[shader_name] = guid_match.group(1)
        material = text(RESOURCES / f"{shader_name}.mat")
        guid = shader_guids.get(shader_name, "")
        check(bool(guid) and f"guid: {guid}" in material, f"{shader_name}: material does not reference shader GUID")

    moon = RESOURCES / "moon-lroc-color-2k.jpg"
    if moon.is_file():
        payload = moon.read_bytes()
        check(len(payload) == 457942, f"Unexpected NASA JPEG byte count: {len(payload)}")
        digest = hashlib.sha256(payload).hexdigest()
        check(digest == "f7130a1822681fa7512d7dcfd40db8c10b9ba4f06777910348698260ed7a2170", "NASA JPEG SHA-256 mismatch")
        try:
            dimensions = jpeg_dimensions(payload)
            check(dimensions == (2048, 1024), f"Unexpected NASA JPEG dimensions: {dimensions}")
        except ValueError as error:
            check(False, f"Invalid NASA JPEG: {error}")

    sources = text(RESOURCES / "SOURCES.md")
    check("https://science.nasa.gov/svs/cgi-moon-kit/" in sources, "Official CGI Moon Kit URL missing")
    check("https://assets.science.nasa.gov/" in sources and "lroc_color_2k.jpg" in sources, "Direct NASA asset URL missing")
    check("https://www.nasa.gov/nasa-brand-center/images-and-media/" in sources, "NASA usage terms URL missing")
    check(not moon.is_file() or digest in sources, "NASA JPEG digest not recorded in SOURCES.md")
    moon_meta = text(RESOURCES / "moon-lroc-color-2k.jpg.meta")
    check("wrapU: 0" in moon_meta and "wrapV: 1" in moon_meta, "Moon texture wrap must be Repeat U / Clamp V")
    check("maxTextureSize: 2048" in moon_meta and "isReadable: 0" in moon_meta, "Moon texture import budget mismatch")

    if ERRORS:
        print(f"Space presentation static checks: {len(ERRORS)} failure(s), {CHECKS} checks", file=sys.stderr)
        for error in ERRORS:
            print(f"FAIL: {error}", file=sys.stderr)
        return 1
    print(f"Space presentation static checks: OK ({CHECKS} checks)")
    print("Unity compilation, rendering and visual verification were not run.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
