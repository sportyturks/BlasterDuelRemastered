"""Original P1 preview artwork, drawn onto the shared shipping-independent canvas."""

import math

from PIL import Image, ImageDraw


DESIGNS = ("light-interceptor", "medium-fighter", "advanced-fighter")


def render(design, frame, canvas):
    image = Image.new("RGBA", canvas)
    draw = ImageDraw.Draw(image)
    # Orthographic roll about the longitudinal axis. These are authored poses,
    # not estimates of the legacy angles.
    roll = math.radians((frame - 8) * 5)
    sin, cos = math.sin(roll), math.cos(roll)

    def point(x, y, z):
        return (round(400 + x * cos + z * sin), round(y + (z * cos - x * sin) * .17))

    def plate(vertices, color, z=0, edge=None, width=0):
        draw.polygon([point(x, y, z) for x, y in vertices], fill=color, outline=edge, width=width)

    def panel_color(color, side):
        rgb = tuple(int(color[i:i + 2], 16) for i in (1, 3, 5))
        return tuple(max(0, min(255, round(channel * (1 + side * sin * .38)))) for channel in rgb)

    if design == "light-interceptor":
        for side in (-1, 1):
            plate([(side*x, y) for x, y in [(22, 185), (143, 412), (103, 510), (40, 442)]],
                  panel_color("#247980", side), edge="#092d38", width=9)
            plate([(side*x, y) for x, y in [(59, 345), (110, 371), (122, 504), (96, 555), (55, 513)]],
                  "#183c50", z=27, edge="#83d8c6", width=8)
            plate([(side*x, y) for x, y in [(69, 473), (102, 476), (106, 521), (82, 541), (64, 512)]],
                  "#79f9de", z=33)
        plate([(0, 40), (40, 179), (65, 344), (49, 477), (0, 517), (-49, 477), (-65, 344), (-40, 179)],
              "#c1f0df", z=32, edge="#205463", width=10)
        plate([(0, 144), (28, 248), (28, 318), (0, 346), (-28, 318), (-28, 248)],
              "#10334f", z=49, edge="#55b5b3", width=6)
    elif design == "medium-fighter":
        for side in (-1, 1):
            plate([(side*x, y) for x, y in [(55, 219), (148, 183), (217, 276), (217, 423),
                                            (154, 487), (66, 451)]],
                  panel_color("#a17b51", side), edge="#342e29", width=12)
            plate([(side*x, y) for x, y in [(138, 225), (176, 236), (191, 274), (181, 310), (141, 291)]],
                  "#f5b960", z=13)
            plate([(side*x, y) for x, y in [(91, 388), (148, 408), (148, 521), (100, 549), (79, 505)]],
                  "#443a35", z=28, edge="#917057", width=8)
            plate([(side*x, y) for x, y in [(99, 497), (134, 487), (134, 517), (100, 537)]],
                  "#f8b069", z=30)
        plate([(-45, 80), (45, 80), (94, 139), (105, 369), (74, 500), (39, 533),
               (-39, 533), (-74, 500), (-105, 369), (-94, 139)],
              "#ded5ba", z=40, edge="#594c40", width=12)
        plate([(-39, 153), (39, 153), (54, 227), (37, 286), (-37, 286), (-54, 227)],
              "#21394b", z=62, edge="#aaa987", width=7)
        plate([(-21, 323), (21, 323), (19, 446), (-19, 446)], "#b17849", z=51)
    else:
        for side in (-1, 1):
            plate([(side*x, y) for x, y in [(50, 255), (112, 221), (202, 105), (229, 134),
                                            (191, 327), (124, 472), (63, 489)]],
                  panel_color("#7764b6", side), edge="#332255", width=11)
            plate([(side*x, y) for x, y in [(97, 270), (190, 149), (150, 296), (110, 352)]],
                  "#a18ae5", z=18)
            plate([(side*x, y) for x, y in [(119, 365), (196, 414), (163, 508), (105, 531), (74, 460)]],
                  "#564492", z=35, edge="#251f49", width=9)
            plate([(side*x, y) for x, y in [(119, 402), (159, 425), (133, 478), (103, 485)]],
                  "#94f6fa", z=42)
        plate([(0, 52), (61, 132), (101, 311), (71, 437), (36, 504), (0, 560),
               (-36, 504), (-71, 437), (-101, 311), (-61, 132)],
              "#ccc3ee", z=53, edge="#544286", width=10)
        plate([(0, 129), (34, 227), (29, 312), (0, 353), (-29, 312), (-34, 227)],
              "#24264b", z=74, edge="#9083d5", width=8)
        plate([(0, 361), (22, 416), (0, 511), (-22, 416)], "#8ce9ff", z=64)

    return image
