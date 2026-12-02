#!/usr/bin/env python3
"""Build a local-only 17-frame ship atlas and light/dark proof sheets."""

import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageOps

from ship_designs import DESIGNS, render

ROOT = Path(__file__).resolve().parents[1]
FRAME_NAMES = (
    [f"Left{i}.bmp" for i in range(8, 0, -1)]
    + ["Center.bmp"]
    + [f"Right{i}.bmp" for i in range(1, 9)]
)
SOURCE_SIZE = (800, 600)
FRAME_SIZE = (240, 180)
BORDER = 4
SLOT_SIZE = (248, 188)
ATLAS_SIZE = (1240, 752)


def synthetic_frame(index):
    """Original single-hull test craft; offsets are not historical roll angles."""
    image = Image.new("RGBA", SOURCE_SIZE)
    draw = ImageDraw.Draw(image)
    bank = index - 8
    tip = 400 + 4 * bank
    draw.polygon(
        [(400, 56), (560 - 3 * bank, 425), (492, 531), (308, 531),
         (240 - 3 * bank, 425)],
        fill=(23, 55, 75), outline=(100, 203, 209), width=7,
    )
    draw.polygon([(400, 68), (tip, 470), (250 - 3 * bank, 424)],
                 fill=(32, 121 + 7 * bank, 144))
    draw.polygon([(400, 68), (550 - 3 * bank, 424), (tip, 470)],
                 fill=(36, 121 - 7 * bank, 152))
    draw.ellipse((tip - 37, 235, tip + 37, 335), fill=(7, 18, 30),
                 outline=(186, 241, 238), width=5)
    draw.rectangle((360, 480, 440, 523), fill=(255, 171, 90))
    return image


def remove_background(source):
    rgba = source.convert("RGBA")
    if rgba.getchannel("A").getextrema()[0] < 255:
        return rgba

    # Key only exact black connected to the outside, not enclosed black hull detail.
    rgb = rgba.convert("RGB")
    red, green, blue = rgb.split()
    foreground = ImageChops.lighter(ImageChops.lighter(red, green), blue)
    mask = ImageOps.expand(foreground.point(lambda value: 255 if value else 0), border=1)
    ImageDraw.floodfill(mask, (0, 0), 128)
    rgba.putalpha(mask.crop((1, 1, 801, 601)).point(lambda value: 0 if value == 128 else 255))
    return rgba


def dilate_transparent_rgb(frame):
    pixels = np.array(frame)
    known = pixels[:, :, 3] != 0
    for _ in range(BORDER):
        reached = known.copy()
        for dst, src in ((np.s_[1:, :], np.s_[:-1, :]), (np.s_[:-1, :], np.s_[1:, :]),
                         (np.s_[:, 1:], np.s_[:, :-1]), (np.s_[:, :-1], np.s_[:, 1:])):
            copy = ~reached[dst] & known[src]
            pixels[dst][copy, :3] = pixels[src][copy, :3]
            reached[dst] |= copy
        known = reached
    return pixels


def build(sources):
    return pack_frames(convert_frame(index, source) for index, source in enumerate(sources))


def convert_frame(index, source):
    if source.size != SOURCE_SIZE:
        raise ValueError(f"Frame {index}: expected {SOURCE_SIZE}, got {source.size}")
    return (remove_background(source).convert("RGBa")
            .resize(FRAME_SIZE, Image.Resampling.LANCZOS).convert("RGBA"))


def pack_frames(frames):
    atlas = Image.new("RGBA", ATLAS_SIZE)
    light = Image.new("RGBA", (1200, 720), "#e8eef4")
    dark = Image.new("RGBA", light.size, "#101524")
    count = 0
    for index, frame in enumerate(frames):
        if index >= 17 or frame.size != FRAME_SIZE or frame.mode != "RGBA":
            raise ValueError(f"Invalid atlas frame {index}: expected at most 17 frames of {FRAME_SIZE} RGBA")
        row, column = divmod(index, 5)
        edge = np.pad(dilate_transparent_rgb(frame), ((BORDER, BORDER), (BORDER, BORDER), (0, 0)), mode="edge")
        atlas.paste(Image.fromarray(edge), (column * SLOT_SIZE[0], row * SLOT_SIZE[1]))
        for proof in (light, dark):
            proof.alpha_composite(frame, (column * FRAME_SIZE[0], row * FRAME_SIZE[1]))
        count += 1
    if count != 17:
        raise ValueError("Atlas requires exactly 17 frames")
    return atlas, light, dark


def source_frames(source):
    if source.is_dir():
        for name in FRAME_NAMES:
            with Image.open(source / name) as image:
                yield image.copy()
    else:
        with Image.open(source) as image:
            if image.size != (17 * SOURCE_SIZE[0], SOURCE_SIZE[1]):
                raise ValueError("Expected the 13600 x 600 flattened PSD with verified Top2 tile order")
            for index in range(17):
                x = index * SOURCE_SIZE[0]
                yield image.crop((x, 0, x + SOURCE_SIZE[0], SOURCE_SIZE[1]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True, help="directory outside the repository")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--source", type=Path, help="authorized BMP sequence directory or TopXwing2.psd")
    mode.add_argument("--designs", action="store_true", help="generate the three original preview ships")
    parser.add_argument("--authorization-record", type=Path, help="local permission record for source use")
    args = parser.parse_args()
    output = args.output.resolve()
    if output.is_relative_to(ROOT) or ROOT.is_relative_to(output):
        parser.error("--output must be a separate directory outside the repository")
    if args.source and not (args.authorization_record and args.authorization_record.is_file()
                            and args.authorization_record.stat().st_size):
        parser.error("--source requires a nonempty local authorization record; use synthetic frames otherwise")
    try:
        output.mkdir(parents=True, exist_ok=True)
        if args.designs:
            for design in DESIGNS:
                images = build(render(design, frame, SOURCE_SIZE) for frame in range(17))
                for suffix, image in zip((".png", "-light.png", "-dark.png"), images):
                    image.save(output / (design + suffix))
        else:
            images = build(source_frames(args.source) if args.source else map(synthetic_frame, range(17)))
            for name, image in zip(("ship-atlas.png", "proof-light.png", "proof-dark.png"), images):
                image.save(output / name)
        print(f"Wrote atlas and proof sheets to {output}")
    except (OSError, ValueError) as error:
        parser.exit(1, f"Atlas build failed: {error}\n")


if __name__ == "__main__":
    main()
