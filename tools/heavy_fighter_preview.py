#!/usr/bin/env python3
"""Render the Heavy Fighter review sequence from the supplied 1448x1086 artwork."""

import argparse
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from ship_atlas import FRAME_SIZE, ROOT, SOURCE_SIZE, pack_frames
from reference_ship_mattes import ADVANCED, EXPERIMENTAL, STEALTH, STRIKE, VANGUARD


SOURCE = (1448, 1086)
PIVOT = (400, 600 * 26 / 45)
MAX_ROLL = 34

# Reference-image pixels, following the rim of the armor and nozzle mouths.
LEFT_RIM = [
    (724, 26), (696, 27), (681, 42), (650, 82), (629, 134), (600, 174),
    (596, 202), (593, 254), (596, 295), (571, 323), (548, 354), (540, 376),
    (532, 378), (534, 340), (526, 302), (520, 297), (408, 363), (375, 404),
    (328, 431), (171, 556), (160, 593), (155, 558), (144, 526), (130, 535),
    (117, 570), (108, 614), (95, 637), (83, 745), (82, 781), (89, 820),
    (101, 851), (103, 862), (122, 864), (142, 834), (154, 802), (182, 792),
    (325, 771), (354, 798), (477, 875), (491, 878), (502, 808), (506, 865),
    (516, 912), (531, 937), (553, 949), (580, 953), (609, 951), (642, 944),
    (662, 925), (673, 891), (676, 848), (683, 836), (697, 845), (724, 847),
]

# Slug, supplied filename, rim, symmetry axis, exhaust (offset, start, end, warm),
# upside-down input. Matte coordinates refer to the unrotated attachment.
REFERENCES = [
    ("heavy-fighter", "Olive Military Sci\u2011Fi Bomber Blueprint-1.webp", LEFT_RIM, 724, (134, 922, 1076, False), False),
    ("strike-fighter", "Symmetrical Red-and-Silver Strike Fighter-2.webp", STRIKE, 725, (119, 90, 2, False), True),
    ("stealth-interceptor", "Futuristic Purple Stealth Interceptor-3.webp", STEALTH, 768, None, False),
    ("experimental-fighter", "Cyan-Clad Experimental Starfighter-4.webp", EXPERIMENTAL, 724, (116, 817, 1040, False), False),
    ("advanced-fighter", "Gunmetal Starfighter with Twin Orange Thrusters-5.webp", ADVANCED, 726, (137, 882, 1055, True), False),
    ("vanguard-fighter", "Vanguard Fighter_ Twin Blue Thrusters-6.webp", VANGUARD, 724, (124, 886, 1072, False), False),
]

# Outlet centers in nose-up reference coordinates, including the rotated Strike.
OUTLETS = {
    "heavy-fighter": ((590, 935), (859, 935)),
    "strike-fighter": ((609, 976), (832, 976)),
    "stealth-interceptor": ((695, 811), (841, 811)),
    "experimental-fighter": ((605, 841), (844, 841)),
    "advanced-fighter": ((590, 893), (864, 893)),
    "vanguard-fighter": ((601, 911), (849, 911)),
}


def premultiply(image):
    channels = np.asarray(image, dtype=np.float32) / 255
    channels[..., :3] *= channels[..., 3:]
    return channels


def straight(channels):
    rgb = np.divide(channels[..., :3], channels[..., 3:], out=np.zeros_like(channels[..., :3]),
                    where=channels[..., 3:] > 1e-6)
    return Image.fromarray(np.uint8(np.rint(np.clip(np.dstack((rgb, channels[..., 3])), 0, 1) * 255)))


def extract_layers(reference, rim, axis, exhaust, upside_down):
    mask = Image.new("L", reference.size)
    ImageDraw.Draw(mask).polygon(rim + [(2 * axis - x, y) for x, y in reversed(rim)], fill=255)
    hull = reference.copy()
    hull.putalpha(mask.filter(ImageFilter.GaussianBlur(1.7)))

    rgb = np.asarray(reference, dtype=np.float32) / 255
    y, x = np.indices(rgb.shape[:2], dtype=np.float32)
    plume = np.zeros_like(rgb)
    if exhaust:
        offset, start, end, warm = exhaust
        sign = 1 if end > start else -1
        axial = np.clip(sign * (y - start) / 18, 0, 1) * np.clip(sign * (end - y) / 47, 0, 1)
        chroma = rgb[..., 0] - rgb[..., 2] if warm else rgb[..., 2] - rgb[..., 0]
        for center in (axis - offset, axis + offset):
            radial = np.clip((65 - np.abs(x - center)) / 22, 0, 1)
            alpha = np.clip((chroma - .07) * 2.8, 0, 1) * axial * radial
            plume[..., 3] = np.maximum(plume[..., 3], alpha)
    plume[..., :3] = np.clip((rgb[..., :3] - .09) / .91, 0, 1) * plume[..., 3:]
    layers = hull, straight(plume)
    return tuple(layer.transpose(Image.Transpose.ROTATE_180) for layer in layers) if upside_down else layers


def registration(size):
    scale = min(720 / size[0], 540 / size[1])
    width, height = (round(value * scale) for value in size)
    return (width, height), ((800 - width) // 2, 35 + (540 - height) // 2)


def frame_canvas(image):
    size, offset = registration(image.size)
    scaled = image.convert("RGBa").resize(size, Image.Resampling.LANCZOS).convert("RGBA")
    canvas = Image.new("RGBA", SOURCE_SIZE)
    canvas.paste(scaled, offset)
    return premultiply(canvas)


def sample(image, x, y):
    x0 = np.clip(np.floor(x).astype(np.int32), 0, image.shape[1] - 2)
    y0 = np.clip(np.floor(y).astype(np.int32), 0, image.shape[0] - 2)
    dx = np.clip(x - x0, 0, 1)[..., None]
    dy = np.clip(y - y0, 0, 1)[..., None]
    top = image[y0, x0] * (1 - dx) + image[y0, x0 + 1] * dx
    bottom = image[y0 + 1, x0] * (1 - dx) + image[y0 + 1, x0 + 1] * dx
    return (top * (1 - dy) + bottom * dy) * (
        (x >= 0) & (x < image.shape[1] - 1) & (y >= 0) & (y < image.shape[0] - 1)
    )[..., None]


def relief(x, y):
    # Raised fuselage and paired nacelles; tapered wings stay relatively flat.
    def bump(cx, cy, sx, sy):
        return np.exp(-((x - cx) / sx)**2 - ((y - cy) / sy)**2)

    return (43 * bump(0, 222, 42, 156) + 32 * bump(0, 348, 53, 180)
            + 47 * bump(-74, 434, 43, 119) + 47 * bump(74, 434, 43, 119)
            + 14 * bump(0, 347, 310, 113) - 18)


def project(layers, angle):
    if angle == 0:
        return layers
    sin, cos = math.sin(angle), math.cos(angle)
    yy, xx = np.indices(layers[0].shape[:2], dtype=np.float32)
    dx = xx - PIVOT[0]
    x, y = dx / cos, yy
    height_at_pivot = relief(0, PIVOT[1])
    for _ in range(12):
        z = relief(x, y) - height_at_pivot
        x = (dx - z * sin) / cos
        y = yy - .32 * (x * sin + z * (1 - cos))
    return tuple(sample(layer, x + PIVOT[0], y) for layer in layers)


def render(reference, spec, separate_exhaust=False):
    matte_spec = (spec[2], spec[3], None if separate_exhaust else spec[4], spec[5])
    hull, exhaust = map(frame_canvas, extract_layers(reference, *matte_spec))
    for index in range(17):
        angle = math.radians((index - 8) * MAX_ROLL / 8)
        armor, glow = project((hull, exhaust), angle)
        composed = armor + glow * (1 - armor[..., 3:])
        yield straight(composed).convert("RGBa").resize(FRAME_SIZE, Image.Resampling.LANCZOS).convert("RGBA")


def outlet_rows(slug, source_size):
    size, offset = registration(source_size)
    pivot_height = relief(0, PIVOT[1])
    for index in range(17):
        angle = math.radians((index - 8) * MAX_ROLL / 8)
        sin, cos = math.sin(angle), math.cos(angle)

        def point(px, py):
            x = px * size[0] / source_size[0] + offset[0] - PIVOT[0]
            y = py * size[1] / source_size[1] + offset[1]
            z = relief(x, y) - pivot_height
            return (PIVOT[0] + x * cos + z * sin) * .3, (y + .32 * (x * sin + z * (1 - cos))) * .3

        row = []
        for px, py in OUTLETS[slug]:
            start = point(px, py)
            end = point(px, py + 28)
            angle_from_aft = math.atan2(start[0] - end[0], end[1] - start[1])
            row.extend((*start, angle_from_aft))
        yield ",".join(f"{value:.5f}" for value in row)


def contact_sheet(frames):
    sheet = Image.new("RGBA", (1260, 840), "#252c38")
    draw = ImageDraw.Draw(sheet)
    for index, frame in enumerate(frames):
        col, row = index % 5, index // 5
        x, y = 6 + 252 * col, 6 + 210 * row
        sheet.alpha_composite(frame, (x, y))
        angle = (index - 8) * MAX_ROLL / 8
        label = "neutral" if index == 8 else f"{abs(angle):g} deg {'L' if index < 8 else 'R'}"
        draw.text((x + 7, y + 183), f"{index:02d} / {label}", fill="#e1e9f4")
    return sheet


def write_ship(output, source, spec, separate_exhaust):
    slug = spec[0]
    with Image.open(source) as reference:
        expected = (1536, 1024) if slug == "stealth-interceptor" else SOURCE
        if reference.size != expected:
            raise ValueError(f"{slug} traced matte requires a {expected[0]} x {expected[1]} reference")
        frames = list(render(reference.convert("RGBA"), spec, separate_exhaust))
    atlas, light, dark = pack_frames(frames)
    frame_dir = output / "frames" / slug
    frame_dir.mkdir(parents=True)
    for index, frame in enumerate(frames):
        frame.save(frame_dir / f"{slug}-{index:02d}.png")
    atlas.save(output / f"{slug}-atlas.png")
    if separate_exhaust:
        (output / f"{slug}-atlas.exhaust.csv").write_text(
            "\n".join(outlet_rows(slug, expected)) + "\n", encoding="ascii")
    for name, image in (("contact", contact_sheet(frames)), ("light", light), ("dark", dark)):
        image.save(output / f"{slug}-{name}.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    inputs = parser.add_mutually_exclusive_group(required=True)
    inputs.add_argument("--reference", type=Path, help="Heavy Fighter only")
    inputs.add_argument("--references", type=Path, help="directory with the six supplied WebP files")
    parser.add_argument("--output", type=Path, required=True, help="new directory outside the repository")
    parser.add_argument("--separate-exhaust", action="store_true", help="output hull-only atlases and banked outlet coordinates")
    args = parser.parse_args()
    output = args.output.resolve()
    if output.is_relative_to(ROOT) or ROOT.is_relative_to(output) or output.exists():
        parser.error("--output must be a new directory outside the repository")
    specs = REFERENCES[:1] if args.reference else REFERENCES
    sources = [args.reference or args.references / spec[1] for spec in specs]
    for source in sources:
        if not source.is_file():
            parser.error(f"missing supplied artwork: {source}")
    for source, spec in zip(sources, specs):
        write_ship(output, source, spec, args.separate_exhaust)
    print(output)


if __name__ == "__main__":
    main()
