#!/usr/bin/env python3
"""Build SOVEREIGN VECTOR's original, lightweight Cold Steel 2D markers.

Only Pillow is required. No engine, DCC application, network, or third-party
artwork is used. All gameplay sprites are transparent RGBA, nose-up, and
centred on a 256 x 256 canvas. Run from any directory:

    python game/tools/prepare_unit_art.py
"""

from __future__ import annotations

import hashlib
import json
import math
import random
from pathlib import Path
from typing import Iterable, Sequence

from PIL import Image, ImageDraw, ImageFilter, ImageFont

SIZE = 256
SS = 4
MAX_PNG_DIMENSION = 1024
ROOT = Path(__file__).resolve().parents[1] / "SourceAssets"
UNITS = ROOT / "Units"
EFFECTS = ROOT / "Effects"

PALETTE = {
    "ink": "#0A121B",
    "deep": "#142331",
    "shadow": "#1B2B38",
    "right": "#263A49",
    "base": "#354D5E",
    "left": "#496575",
    "edge": "#708A98",
    "cyan": "#55D6E5",
    "cyan_dark": "#237F94",
    "amber": "#F0A54A",
    "paper": "#DCE9EE",
    "muted": "#7994A3",
}

Point = tuple[float, float]


def rgba(color: str | tuple[int, ...], alpha: int | None = None) -> tuple[int, ...]:
    if isinstance(color, str):
        color = color.lstrip("#")
        values = tuple(int(color[i : i + 2], 16) for i in (0, 2, 4))
    else:
        values = tuple(color)
    if alpha is not None:
        return (*values[:3], alpha)
    return values if len(values) == 4 else (*values, 255)


class VectorCanvas:
    """Small supersampled Pillow drawing facade using final-pixel coordinates."""

    def __init__(self, size: int = SIZE):
        self.size = size
        self.image = Image.new("RGBA", (size * SS, size * SS), (0, 0, 0, 0))
        self.draw = ImageDraw.Draw(self.image, "RGBA")

    @staticmethod
    def _p(value: float) -> int:
        return round(value * SS)

    def _points(self, points: Iterable[Point]) -> list[tuple[int, int]]:
        return [(self._p(x), self._p(y)) for x, y in points]

    def polygon(
        self,
        points: Sequence[Point],
        fill: str | tuple[int, ...],
        outline: str | tuple[int, ...] | None = None,
        width: float = 1.5,
    ) -> None:
        self.draw.polygon(
            self._points(points),
            fill=rgba(fill),
            outline=rgba(outline) if outline else None,
            width=self._p(width),
        )

    def line(
        self,
        points: Sequence[Point],
        fill: str | tuple[int, ...],
        width: float = 1.5,
        joint: str = "curve",
    ) -> None:
        self.draw.line(
            self._points(points), fill=rgba(fill), width=self._p(width), joint=joint
        )

    def ellipse(
        self,
        box: tuple[float, float, float, float],
        fill: str | tuple[int, ...] | None = None,
        outline: str | tuple[int, ...] | None = None,
        width: float = 1.5,
    ) -> None:
        self.draw.ellipse(
            tuple(self._p(v) for v in box),
            fill=rgba(fill) if fill else None,
            outline=rgba(outline) if outline else None,
            width=self._p(width),
        )

    def rounded_rectangle(
        self,
        box: tuple[float, float, float, float],
        radius: float,
        fill: str | tuple[int, ...] | None = None,
        outline: str | tuple[int, ...] | None = None,
        width: float = 1.5,
    ) -> None:
        self.draw.rounded_rectangle(
            tuple(self._p(v) for v in box),
            radius=self._p(radius),
            fill=rgba(fill) if fill else None,
            outline=rgba(outline) if outline else None,
            width=self._p(width),
        )

    def composite(self, layer: Image.Image) -> None:
        self.image = Image.alpha_composite(self.image, layer)
        self.draw = ImageDraw.Draw(self.image, "RGBA")

    def finish(self, shadow: bool = True) -> Image.Image:
        source = self.image
        if shadow:
            alpha = source.getchannel("A")
            shadow_alpha = alpha.point(lambda p: round(p * 0.46))
            shadow_layer = Image.new("RGBA", source.size, (3, 9, 14, 0))
            shadow_layer.putalpha(shadow_alpha)
            shadow_layer = shadow_layer.filter(ImageFilter.GaussianBlur(2.2 * SS))
            shifted = Image.new("RGBA", source.size, (0, 0, 0, 0))
            shifted.alpha_composite(shadow_layer, (5 * SS, 7 * SS))
            source = Image.alpha_composite(shifted, source)
        return source.resize((self.size, self.size), Image.Resampling.LANCZOS)


def mirror(points: Sequence[Point]) -> list[Point]:
    return [(SIZE - x, y) for x, y in points]


def draw_jet() -> Image.Image:
    c = VectorCanvas()
    p = PALETTE
    silhouette = [
        (128, 18), (143, 64), (151, 91), (217, 145), (213, 166),
        (161, 148), (165, 181), (181, 204), (175, 215), (145, 199),
        (139, 226), (117, 226), (111, 199), (81, 215), (75, 204),
        (91, 181), (95, 148), (42, 166), (38, 145), (105, 91), (113, 64),
    ]
    c.polygon(silhouette, p["base"], p["ink"], 2.4)

    left_wing = [(112, 88), (43, 147), (47, 157), (101, 137), (113, 115)]
    c.polygon(left_wing, p["left"], p["deep"], 1.2)
    c.polygon(mirror(left_wing), p["right"], p["deep"], 1.2)
    c.line([(49, 151), (101, 130), (111, 102)], p["edge"], 1.4)
    c.line(mirror([(49, 151), (101, 130), (111, 102)]), p["deep"], 1.4)

    left_tail = [(99, 177), (80, 204), (84, 207), (112, 190), (117, 169)]
    c.polygon(left_tail, p["left"], p["deep"], 1.2)
    c.polygon(mirror(left_tail), p["right"], p["deep"], 1.2)

    fuselage = [(128, 25), (139, 71), (143, 145), (137, 201), (128, 216),
                (119, 201), (113, 145), (117, 71)]
    c.polygon(fuselage, p["base"], p["deep"], 1.4)
    c.polygon([(128, 25), (128, 211), (119, 197), (113, 143), (117, 71)], p["left"])
    c.line([(128, 29), (128, 204)], p["edge"], 1.0)

    canopy = [(128, 60), (137, 82), (136, 112), (128, 126), (120, 112), (119, 82)]
    c.polygon(canopy, p["deep"], p["ink"], 1.4)
    c.polygon([(128, 65), (132, 84), (131, 105), (124, 112), (121, 84)], p["cyan_dark"])
    c.line([(124, 73), (128, 66), (132, 82)], p["cyan"], 1.3)

    c.polygon([(45, 148), (48, 159), (69, 151), (66, 142)], p["cyan_dark"])
    c.polygon(mirror([(45, 148), (48, 159), (69, 151), (66, 142)]), p["cyan_dark"])
    c.line([(47, 148), (67, 140)], p["cyan"], 2.0)
    c.line(mirror([(47, 148), (67, 140)]), p["cyan"], 2.0)

    for x in (119, 137):
        c.ellipse((x - 6, 200, x + 6, 220), p["ink"], p["edge"], 1.0)
        c.ellipse((x - 3, 204, x + 3, 216), p["shadow"])
    c.line([(103, 164), (116, 159)], p["edge"], 1.2)
    c.line(mirror([(103, 164), (116, 159)]), p["deep"], 1.2)
    return c.finish()


def draw_tank() -> Image.Image:
    c = VectorCanvas()
    p = PALETTE

    c.rounded_rectangle((48, 61, 82, 207), 8, p["ink"], p["ink"], 2)
    c.rounded_rectangle((174, 61, 208, 207), 8, p["ink"], p["ink"], 2)
    for y in range(72, 201, 17):
        c.line([(53, y), (77, y - 2)], p["edge"], 2.2)
        c.line([(179, y - 2), (203, y)], p["shadow"], 2.2)
    c.line([(57, 68), (57, 199)], p["base"], 2)
    c.line([(199, 68), (199, 199)], p["deep"], 2)

    hull = [(88, 52), (168, 52), (184, 82), (179, 193), (160, 216),
            (96, 216), (77, 193), (72, 82)]
    c.polygon(hull, p["base"], p["ink"], 2.5)
    c.polygon([(88, 57), (128, 57), (128, 208), (98, 208), (83, 189), (78, 84)], p["left"])
    c.polygon([(128, 57), (165, 57), (178, 84), (173, 189), (157, 208), (128, 208)], p["right"])
    c.line([(87, 62), (78, 86), (83, 187), (99, 207)], p["edge"], 1.4)

    c.polygon([(92, 61), (164, 61), (169, 79), (87, 79)], p["shadow"], p["deep"], 1)
    c.line([(97, 65), (156, 65)], p["edge"], 1.4)
    c.rounded_rectangle((83, 112, 94, 158), 3, p["cyan_dark"])
    c.line([(86, 117), (86, 151)], p["cyan"], 1.8)
    c.rounded_rectangle((162, 112, 173, 158), 3, p["deep"])

    barrel = [(121, 19), (135, 19), (137, 105), (119, 105)]
    c.polygon(barrel, p["base"], p["ink"], 2)
    c.polygon([(122, 23), (128, 23), (128, 100), (121, 100)], p["left"])
    c.rounded_rectangle((118, 15, 138, 28), 2, p["deep"], p["ink"], 1.5)
    c.line([(122, 18), (133, 18)], p["edge"], 1.2)
    c.rounded_rectangle((116, 76, 140, 94), 3, p["deep"], p["ink"], 1.4)

    turret = [(105, 91), (151, 91), (164, 109), (159, 147), (143, 161),
              (113, 161), (97, 147), (92, 109)]
    c.polygon(turret, p["base"], p["ink"], 2.2)
    c.polygon([(105, 96), (128, 96), (128, 154), (113, 154), (102, 143), (97, 111)], p["left"])
    c.polygon([(128, 96), (149, 96), (158, 111), (154, 142), (141, 154), (128, 154)], p["right"])
    c.line([(105, 97), (148, 97)], p["edge"], 1.5)
    c.ellipse((110, 110, 146, 142), p["deep"], p["ink"], 1.7)
    c.ellipse((115, 113, 141, 136), p["base"], p["edge"], 1.2)
    c.line([(119, 117), (135, 117)], p["edge"], 1.2)
    c.rounded_rectangle((143, 104, 153, 124), 2, p["cyan_dark"], p["ink"], 1)
    c.line([(147, 107), (147, 119)], p["cyan"], 1.4)
    c.ellipse((100, 143, 108, 151), p["amber"], p["ink"], 1)
    return c.finish()


def draw_ship() -> Image.Image:
    c = VectorCanvas()
    p = PALETTE
    hull = [(128, 16), (153, 52), (174, 119), (169, 198), (150, 229),
            (106, 229), (87, 198), (82, 119), (103, 52)]
    c.polygon(hull, p["base"], p["ink"], 2.4)
    c.polygon([(128, 22), (128, 222), (108, 222), (93, 194), (88, 120), (107, 55)], p["left"])
    c.polygon([(128, 22), (150, 55), (168, 121), (163, 194), (147, 222), (128, 222)], p["right"])
    c.line([(127, 25), (106, 57), (89, 121), (94, 191), (110, 219)], p["edge"], 1.4)

    deck = [(128, 39), (145, 65), (158, 119), (154, 190), (142, 211),
            (114, 211), (102, 190), (98, 119), (111, 65)]
    c.polygon(deck, p["shadow"], p["deep"], 1.3)
    c.polygon([(128, 44), (128, 204), (115, 204), (107, 187), (103, 120), (114, 67)], p["base"])

    c.line([(105, 96), (97, 184)], p["cyan_dark"], 2)
    c.line([(151, 96), (159, 184)], p["deep"], 2)
    c.line([(108, 85), (100, 144)], p["cyan"], 1.2)

    # Bow fitting and a deliberately generic deck mount.
    c.ellipse((118, 56, 138, 77), p["deep"], p["ink"], 1.3)
    c.ellipse((122, 59, 134, 71), p["base"], p["edge"], 1)
    c.rounded_rectangle((125, 44, 131, 61), 2, p["edge"], p["ink"], 1)

    # Aft landing/deck marking, kept geometric rather than model-specific.
    c.ellipse((108, 168, 148, 207), p["deep"], p["edge"], 1.3)
    c.ellipse((113, 173, 143, 202), None, p["muted"], 1)
    c.line([(121, 179), (121, 196)], p["paper"], 2)
    c.line([(135, 179), (135, 196)], p["paper"], 2)
    c.line([(121, 187), (135, 187)], p["paper"], 2)

    # Tiered superstructure and bridge.
    c.polygon([(105, 113), (151, 113), (155, 158), (145, 171), (111, 171), (101, 158)],
              p["deep"], p["ink"], 1.8)
    c.polygon([(110, 108), (146, 108), (150, 151), (141, 160), (115, 160), (106, 151)],
              p["base"], p["ink"], 1.4)
    c.polygon([(110, 109), (128, 109), (128, 156), (115, 156), (109, 148)], p["left"])
    c.polygon([(108, 95), (148, 95), (151, 119), (105, 119)], p["right"], p["ink"], 1.6)
    c.polygon([(109, 96), (128, 96), (128, 115), (107, 115)], p["left"])
    for x in (113, 123, 133, 143):
        c.line([(x, 99), (x, 108)], p["cyan"], 2)
    c.rounded_rectangle((119, 124, 137, 145), 2, p["deep"], p["ink"], 1.2)
    c.line([(124, 128), (124, 140)], p["edge"], 1.2)
    c.line([(132, 128), (132, 140)], p["shadow"], 1.2)

    # Radar mast and small cold identification light.
    c.line([(128, 95), (128, 79)], p["ink"], 3)
    c.line([(128, 94), (128, 80)], p["edge"], 1.2)
    c.line([(117, 83), (139, 83)], p["ink"], 3)
    c.line([(118, 82), (138, 82)], p["edge"], 1.2)
    c.ellipse((124, 74, 132, 82), p["cyan"], p["ink"], 1)
    c.polygon([(113, 150), (121, 150), (121, 156), (113, 156)], p["amber"], p["ink"], 0.8)
    return c.finish()


def draw_missile() -> Image.Image:
    c = VectorCanvas()
    p = PALETTE
    left_fin = [(116, 150), (91, 204), (108, 199), (122, 176)]
    c.polygon(left_fin, p["left"], p["ink"], 2)
    c.polygon(mirror(left_fin), p["right"], p["ink"], 2)
    left_canard = [(116, 102), (103, 130), (116, 125)]
    c.polygon(left_canard, p["base"], p["ink"], 1.5)
    c.polygon(mirror(left_canard), p["right"], p["ink"], 1.5)

    body = [(128, 17), (139, 43), (142, 177), (137, 207), (119, 207), (114, 177), (117, 43)]
    c.polygon(body, p["base"], p["ink"], 2.2)
    c.polygon([(128, 20), (128, 201), (120, 201), (117, 176), (120, 45)], p["left"])
    c.polygon([(128, 20), (136, 45), (139, 176), (135, 201), (128, 201)], p["right"])
    c.line([(128, 23), (124, 47), (122, 173)], p["edge"], 1.4)

    c.polygon([(117, 64), (139, 64), (140, 78), (116, 78)], p["cyan_dark"], p["ink"], 1)
    c.line([(119, 66), (128, 66)], p["cyan"], 2)
    c.polygon([(119, 46), (128, 21), (128, 54)], p["edge"])
    c.line([(117, 91), (139, 91)], p["deep"], 1.2)
    c.line([(116, 164), (140, 164)], p["deep"], 1.2)
    c.ellipse((123, 139, 133, 149), p["amber"], p["ink"], 1)

    c.polygon([(119, 200), (137, 200), (135, 221), (121, 221)], p["deep"], p["ink"], 1.6)
    c.ellipse((120, 211, 136, 227), p["ink"], p["edge"], 1.2)
    c.ellipse((124, 215, 132, 223), p["shadow"])
    return c.finish()


def star_points(cx: float, cy: float, outer: float, inner: float, rays: int,
                rng: random.Random, rotation: float = -math.pi / 2) -> list[Point]:
    points: list[Point] = []
    for i in range(rays * 2):
        angle = rotation + math.pi * i / rays
        radius = outer * rng.uniform(0.82, 1.13) if i % 2 == 0 else inner * rng.uniform(0.88, 1.08)
        points.append((cx + math.cos(angle) * radius, cy + math.sin(angle) * radius))
    return points


def draw_explosion(frame: int) -> Image.Image:
    c = VectorCanvas()
    rng = random.Random(8100 + frame)
    cx = cy = 128.0
    flash_r = [20, 46, 73, 91, 85, 62, 38, 20, 0, 0][frame]
    fire_r = [12, 35, 68, 91, 99, 87, 65, 43, 20, 0][frame]
    smoke_r = [0, 0, 18, 42, 73, 93, 103, 102, 89, 70][frame]
    opacity = [255, 255, 255, 255, 245, 225, 194, 148, 88, 32][frame]

    # A restrained blurred halo sits behind hard vector shapes.
    if flash_r:
        halo = Image.new("RGBA", c.image.size, (0, 0, 0, 0))
        hd = ImageDraw.Draw(halo, "RGBA")
        # Keep even the faint blurred alpha inside the canvas; clipped glow is
        # conspicuous when an effect is additively blended over terrain.
        r = min(flash_r * 1.12, 96) * SS
        hd.ellipse((cx * SS - r, cy * SS - r, cx * SS + r, cy * SS + r),
                   fill=(255, 116, 32, round(opacity * 0.32)))
        halo = halo.filter(ImageFilter.GaussianBlur(6 * SS))
        c.composite(halo)

    # Expanding shockwave, intentionally incomplete-looking and light.
    if frame <= 4:
        ring_r = [32, 59, 88, 110, 119][frame]
        ring_alpha = [180, 155, 125, 82, 30][frame]
        c.ellipse((cx - ring_r, cy - ring_r, cx + ring_r, cy + ring_r),
                  None, (255, 193, 104, ring_alpha), 2.2)

    # Persistent smoke lobes grow behind the flame, then outlive it.
    if smoke_r:
        smoke_rng = random.Random(430)
        for i in range(13):
            angle = smoke_rng.uniform(0, math.tau)
            distance = smoke_r * smoke_rng.uniform(0.25, 0.63)
            radius = smoke_r * smoke_rng.uniform(0.28, 0.45)
            x = cx + math.cos(angle) * distance
            y = cy + math.sin(angle) * distance
            shade = smoke_rng.choice([(45, 54, 61), (55, 60, 65), (35, 46, 55)])
            c.ellipse((x - radius, y - radius, x + radius, y + radius),
                      (*shade, round(opacity * 0.72)))

    if fire_r:
        outer = star_points(cx, cy, fire_r, fire_r * 0.66, 12, rng)
        c.polygon(outer, (207, 67, 24, opacity), (108, 40, 24, opacity), 1.2)
        mid = star_points(cx - 2, cy - 3, fire_r * 0.77, fire_r * 0.47, 11, rng)
        c.polygon(mid, (247, 143, 43, opacity))
        inner = star_points(cx - 4, cy - 5, fire_r * 0.48, fire_r * 0.30, 9, rng)
        c.polygon(inner, (255, 218, 105, opacity))
        if flash_r:
            core = star_points(cx - 4, cy - 6, flash_r * 0.48, flash_r * 0.34, 8, rng)
            c.polygon(core, (255, 247, 211, opacity))
            c.ellipse((cx - flash_r * 0.22, cy - flash_r * 0.25,
                       cx + flash_r * 0.22, cy + flash_r * 0.19),
                      (255, 255, 239, opacity))

    # Radial streaks share a fixed seed so motion reads as one event.
    spark_rng = random.Random(991)
    spark_data = [(spark_rng.uniform(0, math.tau), spark_rng.uniform(75, 116),
                   spark_rng.uniform(2, 5), spark_rng.uniform(0.7, 1.25)) for _ in range(18)]
    progress = (frame + 1) / 10
    for i, (angle, speed, length, phase) in enumerate(spark_data):
        if frame == 9 and i % 2:
            continue
        distance = speed * progress * phase
        x = cx + math.cos(angle) * distance
        y = cy + math.sin(angle) * distance
        tail = length + 5 * (1 - progress)
        alpha = round(255 * (1 - progress) ** 0.65)
        c.line([(x - math.cos(angle) * tail, y - math.sin(angle) * tail), (x, y)],
               (255, 174, 66, alpha), max(0.8, 2.2 * (1 - progress)))
        if frame < 6:
            c.ellipse((x - 1.3, y - 1.3, x + 1.3, y + 1.3), (255, 231, 152, alpha))
    return c.finish(shadow=False)


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    name = "segoeuib.ttf" if bold else "segoeui.ttf"
    path = Path("C:/Windows/Fonts") / name
    try:
        return ImageFont.truetype(str(path), size)
    except OSError:
        return ImageFont.load_default(size=size)


def panel_background(size: tuple[int, int], title: str, subtitle: str) -> Image.Image:
    image = Image.new("RGBA", size, rgba("#0C1620"))
    d = ImageDraw.Draw(image, "RGBA")
    for x in range(0, size[0], 32):
        d.line((x, 0, x, size[1]), fill=(70, 100, 116, 18), width=1)
    for y in range(0, size[1], 32):
        d.line((0, y, size[0], y), fill=(70, 100, 116, 18), width=1)
    d.rectangle((0, 0, size[0], 56), fill=(8, 17, 26, 235))
    d.rectangle((0, 55, size[0], 58), fill=rgba(PALETTE["cyan_dark"]))
    d.text((28, 13), title, font=font(22, True), fill=rgba(PALETTE["paper"]))
    d.text((size[0] - 28, 20), subtitle, anchor="ra", font=font(12), fill=rgba(PALETTE["muted"]))
    return image


def make_units_sheet(files: Sequence[Path]) -> Path:
    sheet = panel_background((1024, 720), "SOVEREIGN VECTOR // COLD STEEL",
                             "ORIGINAL GENERIC CLASS MARKERS")
    d = ImageDraw.Draw(sheet, "RGBA")
    labels = [("JET", "AIR / DELTA"), ("TANK", "LAND / ARMOUR"),
              ("SHIP", "SEA / PATROL"), ("MISSILE", "ORDNANCE / GUIDED")]
    boxes = [(24, 78), (516, 78), (24, 394), (516, 394)]
    for path, (name, role), (x, y) in zip(files, labels, boxes):
        d.rounded_rectangle((x, y, x + 484, y + 296), radius=12,
                            fill=(20, 34, 46, 220), outline=(75, 108, 124, 100), width=1)
        sprite = Image.open(path).convert("RGBA")
        sheet.alpha_composite(sprite, (x + 18, y + 18))
        d.text((x + 298, y + 76), name, font=font(27, True), fill=rgba(PALETTE["paper"]))
        d.text((x + 298, y + 113), role, font=font(12), fill=rgba(PALETTE["cyan"]))
        d.text((x + 298, y + 159), "256 x 256  RGBA", font=font(13), fill=rgba(PALETTE["muted"]))
        d.text((x + 298, y + 183), "NOSE UP / CENTRED", font=font(12), fill=rgba(PALETTE["muted"]))
        d.line((x + 298, y + 220, x + 443, y + 220), fill=rgba(PALETTE["cyan_dark"]), width=2)
        d.text((x + 298, y + 235), "NO REAL VEHICLE MODEL", font=font(10), fill=rgba(PALETTE["muted"]))
    d.text((28, 700), "COLD STEEL / VECTOR SILHOUETTES / TRANSPARENT SOURCE PNG",
           font=font(11), fill=rgba(PALETTE["muted"]))
    out = UNITS / "units_contact_sheet.png"
    # Contact sheets are review images, not gameplay sprites: flatten any
    # translucent panel/grid strokes onto an opaque navy background.
    flattened = Image.new("RGBA", sheet.size, rgba("#0C1620"))
    flattened.alpha_composite(sheet)
    flattened.save(out, optimize=True)
    return out


def make_effects_sheets(frames: Sequence[Path]) -> list[Path]:
    # Raw flipbook: uniform cells, no labels, row-major order.
    flipbook = Image.new("RGBA", (960, 384), (0, 0, 0, 0))
    for i, path in enumerate(frames):
        frame_image = Image.open(path).convert("RGBA").resize((192, 192), Image.Resampling.LANCZOS)
        flipbook.alpha_composite(frame_image, ((i % 5) * 192, (i // 5) * 192))
    flipbook_path = EFFECTS / "explosion_flipbook.png"
    flipbook.save(flipbook_path, optimize=True)

    sheet = panel_background((1024, 512), "EXPLOSION // 10 FRAME FLIPBOOK",
                             "ROW-MAJOR / 12-15 FPS SUGGESTED")
    d = ImageDraw.Draw(sheet, "RGBA")
    for i, path in enumerate(frames):
        x = 32 + (i % 5) * 192
        y = 66 + (i // 5) * 210
        d.rounded_rectangle((x, y, x + 184, y + 194), radius=8,
                            fill=(19, 30, 40, 215), outline=(75, 108, 124, 85), width=1)
        frame_image = Image.open(path).convert("RGBA").resize((176, 176), Image.Resampling.LANCZOS)
        sheet.alpha_composite(frame_image, (x + 4, y + 1))
        d.rectangle((x + 8, y + 8, x + 43, y + 27), fill=(5, 12, 18, 195))
        d.text((x + 13, y + 10), f"{i:02d}", font=font(11, True), fill=rgba(PALETTE["paper"]))
        d.text((x + 92, y + 179), f"FRAME {i:02d}", anchor="ma", font=font(10),
               fill=rgba(PALETTE["muted"]))
    d.text((32, 493), "SOURCE FRAMES: 256 x 256 RGBA / RAW SHEET: 960 x 384 / 192 PX CELLS",
           font=font(10), fill=rgba(PALETTE["muted"]))
    contact_path = EFFECTS / "explosion_contact_sheet.png"
    flattened = Image.new("RGBA", sheet.size, rgba("#0C1620"))
    flattened.alpha_composite(sheet)
    flattened.save(contact_path, optimize=True)
    return [flipbook_path, contact_path]


def validate_png(path: Path) -> dict[str, object]:
    with Image.open(path) as image:
        if image.mode != "RGBA":
            raise ValueError(f"{path}: expected RGBA, got {image.mode}")
        if max(image.size) > MAX_PNG_DIMENSION:
            raise ValueError(f"{path}: exceeds {MAX_PNG_DIMENSION}px")
        alpha = image.getchannel("A")
        lo, hi = alpha.getextrema()
        # Gameplay art must contain transparency; review sheets may be opaque.
        if hi == 0 or lo not in (0, 255):
            raise ValueError(f"{path}: invalid transparency range {(lo, hi)}")
        bbox = alpha.getbbox()
        if bbox is None:
            raise ValueError(f"{path}: empty sprite")
        return {
            "file": path.name,
            "size": list(image.size),
            "mode": image.mode,
            "alpha_bbox": list(bbox),
            "bytes": path.stat().st_size,
            "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        }


def write_manifest(folder: Path, paths: Sequence[Path]) -> None:
    data = {
        "project": "SOVEREIGN VECTOR",
        "art_direction": "Cold Steel / original generic game-class markers",
        "third_party_pixels_in_final": False,
        "max_png_dimension": MAX_PNG_DIMENSION,
        "files": [validate_png(path) for path in paths],
    }
    (folder / "asset_manifest.json").write_text(
        json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8"
    )


def main() -> None:
    (EFFECTS / "explosion").mkdir(parents=True, exist_ok=True)
    UNITS.mkdir(parents=True, exist_ok=True)

    unit_builders = {
        "jet.png": draw_jet,
        "tank.png": draw_tank,
        "ship.png": draw_ship,
        "missile.png": draw_missile,
    }
    unit_paths: list[Path] = []
    for name, builder in unit_builders.items():
        path = UNITS / name
        builder().save(path, optimize=True)
        unit_paths.append(path)
    unit_sheet = make_units_sheet(unit_paths)
    write_manifest(UNITS, [*unit_paths, unit_sheet])

    frame_paths: list[Path] = []
    for i in range(10):
        path = EFFECTS / "explosion" / f"explosion_{i:02d}.png"
        draw_explosion(i).save(path, optimize=True)
        frame_paths.append(path)
    effect_sheets = make_effects_sheets(frame_paths)
    write_manifest(EFFECTS, [*frame_paths, *effect_sheets])

    for folder, paths in ((UNITS, [*unit_paths, unit_sheet]),
                          (EFFECTS, [*frame_paths, *effect_sheets])):
        print(folder)
        for path in paths:
            info = validate_png(path)
            print(f"  {path.name}: {info['size']} / {info['bytes']} bytes")


if __name__ == "__main__":
    main()
