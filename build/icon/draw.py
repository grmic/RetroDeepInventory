"""Dessine l'icône de l'application, à la manière d'un croquis à l'encre, et ses formats.

L'ordinateur est inspiré d'une photo prise par l'auteur du logiciel.
Usage : python3 build/icon/draw.py (il faut Pillow).
"""
import math
import random
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

SCALE = 3
SIZE = 1024
FOLDER = Path(__file__).parent
INK = "#1A1614"
BODY, BODY_LIGHT, WELL = "#343C50", "#46506A", "#1F2433"
KEY, KEY_DARK, CREAM = "#67728F", "#4E5872", "#F6E9CB"
WOOD, WOOD_DARK, WOOD_LIGHT = "#E9A94F", "#D48F38", "#F4C274"
GOLD, ORANGE, RED = "#F2C14E", "#F26B2A", "#D93A2B"


class Sketch:
    """Feuille où chaque trait tremble un peu, toujours de la même façon."""

    def __init__(self, detailed):
        self.detailed = detailed
        self.random = random.Random(1985)
        self.image = Image.new("RGBA", (SIZE * SCALE, SIZE * SCALE), (0, 0, 0, 0))
        self.canvas = ImageDraw.Draw(self.image)

    def wobble(self, points, closed, strength):
        """Coupe les segments et les écarte doucement de la ligne droite."""
        path = []
        ends = points[1:] + points[:1] if closed else points[1:]
        for (x1, y1), (x2, y2) in zip(points, ends):
            length = math.hypot(x2 - x1, y2 - y1) or 1
            steps = max(2, int(length / 10))
            wave, phase = self.random.uniform(0.6, 1.4) * strength, self.random.uniform(0, 6.28)
            turns = max(1.0, length / 170)
            for step in range(steps):
                part = step / steps
                shift = wave * math.sin(phase + part * turns * 6.28) * math.sin(part * math.pi) ** 0.5
                path.append((x1 + (x2 - x1) * part - (y2 - y1) / length * shift, y1 + (y2 - y1) * part + (x2 - x1) / length * shift))
        return path if closed else [*path, points[-1]]

    def stroke(self, points, width, color=INK, closed=False, strength=2.0):
        """Trait de plume : son épaisseur varie en chemin."""
        path = self.wobble(points, closed, strength)
        if closed:
            path.append(path[0])
        phase, distance = self.random.uniform(0, 6.28), 0.0
        for (x1, y1), (x2, y2) in zip(path, path[1:]):
            length = math.hypot(x2 - x1, y2 - y1)
            for step in range(max(1, int(length * SCALE / 3))):
                part = step / max(1, int(length * SCALE / 3))
                radius = width * (0.5 + 0.14 * math.sin(phase + (distance + length * part) / 45)) * SCALE
                x, y = (x1 + (x2 - x1) * part) * SCALE, (y1 + (y2 - y1) * part) * SCALE
                self.canvas.ellipse((x - radius, y - radius, x + radius, y + radius), fill=color)
            distance += length

    def shape(self, points, fill, width=7.0, strength=2.0):
        self.canvas.polygon([(x * SCALE, y * SCALE) for x, y in points], fill=fill)
        self.stroke(points, width, closed=True, strength=strength)

    def hatch(self, points, color, gap, width, slope=0.6):
        """Hachures gardées à l'intérieur d'une forme."""
        layer, mask = Image.new("RGBA", self.image.size, (0, 0, 0, 0)), Image.new("L", self.image.size, 0)
        ImageDraw.Draw(mask).polygon([(x * SCALE, y * SCALE) for x, y in points], fill=255)
        left, right = min(x for x, _ in points), max(x for x, _ in points)
        top, bottom = min(y for _, y in points), max(y for _, y in points)
        page, self.canvas = self.canvas, ImageDraw.Draw(layer)
        x = left - (bottom - top) * slope
        while x < right:
            self.stroke([(x + (bottom - top) * slope, top), (x, bottom)], width, color)
            x += gap * self.random.uniform(0.8, 1.2)
        self.canvas = page
        layer.putalpha(ImageChops.multiply(layer.getchannel("A"), mask))
        self.image.alpha_composite(layer)


def slab(back, front):
    """Rend une fonction qui place un point (0 à 1 en largeur, 0 à 1 en profondeur) sur une face vue de biais."""
    def fit(left, right, y):
        """Laisse de l'air autour de la machine."""
        return 512 + (left - 512) * 0.93, 512 + (right - 512) * 0.93, 505 + (y - 525) * 0.95

    (left1, right1, y1), (left2, right2, y2) = fit(*back), fit(*front)

    def place(u, v):
        left, right = left1 + (left2 - left1) * v, right1 + (right2 - right1) * v
        return left + (right - left) * u, y1 + (y2 - y1) * v

    return place


def quad(place, u1, v1, u2, v2):
    return [place(u1, v1), place(u2, v1), place(u2, v2), place(u1, v2)]


def draw(detailed) -> Image.Image:
    sketch = Sketch(detailed)
    line = 9 if detailed else 15
    tile = Image.new("L", sketch.image.size, 0)
    frame = [value * SCALE for value in (100, 100, 924, 924)]
    ImageDraw.Draw(tile).rounded_rectangle(frame, 185 * SCALE, fill=255)

    # Parquet, comme sous la machine de la photo.
    sketch.canvas.rectangle(frame, fill=WOOD)
    side = 206
    for row in range(4):
        for column in range(4):
            x, y = 100 + column * side, 100 + row * side
            if (row + column) % 2:
                sketch.canvas.rectangle([value * SCALE for value in (x, y, x + side, y + side)], fill=WOOD_LIGHT)
            if detailed:
                for part in (0.25, 0.5, 0.75):
                    ends = [(x + side * part, y + 8), (x + side * part, y + side - 8)] if (row + column) % 2 else [(x + 8, y + side * part), (x + side - 8, y + side * part)]
                    sketch.stroke(ends, 4, WOOD_DARK, strength=3)
    for part in range(1, 4):
        sketch.stroke([(100, 100 + part * side), (924, 100 + part * side)], 6, WOOD_DARK, strength=4)
        sketch.stroke([(100 + part * side, 100), (100 + part * side, 924)], 6, WOOD_DARK, strength=4)

    # Ombre hachurée
    if detailed:
        sketch.hatch([(190, 720), (850, 400), (888, 760), (840, 806), (206, 806)], "#7A4A1E", 17, 7)
    else:
        sketch.canvas.polygon([(x * SCALE, y * SCALE) for x, y in [(190, 720), (850, 500), (880, 790), (206, 810)]], fill="#A8692A")

    # Arrière nervuré
    rear = slab((236, 788, 232), (206, 818, 366))
    sketch.shape(quad(rear, 0, 0, 1, 1), BODY, line)
    ribs = 15 if detailed else 7
    for rib in range(ribs):
        u = (rib + 0.18) / ribs
        sketch.shape(quad(rear, u, -0.12, u + 0.62 / ribs, 0.34), BODY_LIGHT, line * 0.6, 1)
    if detailed:
        sketch.shape(quad(rear, 0.2, 0.52, 0.6, 0.84), WELL, 6)
        sketch.stroke([rear(0.23, 0.68), rear(0.57, 0.68)], 5, KEY)
        sketch.shape([rear(0.7, 0.5), rear(0.9, 0.5), rear(0.96, 0.68), rear(0.9, 0.86), rear(0.7, 0.86)], GOLD, 6)

    # Bandeau
    band = slab((172, 852, 362), (158, 866, 474))
    sketch.shape([band(0.02, 0), band(0.98, 0), band(1, 0.2), band(1, 1), band(0, 1), band(0, 0.2)], BODY_LIGHT, line)
    # « MSX » en grosses lettres anguleuses, dessinées pour cette icône dans l'esprit du logo du standard
    letters = [
        [(0, 1), (0.1, 0), (0.34, 0), (0.5, 0.46), (0.68, 0), (0.92, 0), (1, 1), (0.74, 1), (0.71, 0.5), (0.57, 0.86), (0.43, 0.86), (0.3, 0.5), (0.26, 1)],
        [(1.14, 0), (1.94, 0), (1.98, 0.25), (1.38, 0.25), (1.38, 0.37), (1.88, 0.37), (2.02, 0.52), (2.04, 1), (1.12, 1), (1.12, 0.75), (1.76, 0.75),
         (1.76, 0.62), (1.24, 0.62), (1.12, 0.48)],
        [(2.1, 0), (2.42, 0), (2.64, 0.3), (2.88, 0), (3.2, 0), (2.82, 0.5), (3.24, 1), (2.9, 1), (2.64, 0.7), (2.4, 1), (2.06, 1), (2.46, 0.5)],
    ]
    for letter in letters:
        points = [band(0.045 + x * (0.3 if detailed else 0.42) / 3.24, 0.24 + y * 0.56) for x, y in letter]
        if detailed:
            sketch.shape(points, GOLD, 7, 0.7)
        else:
            sketch.canvas.polygon([(x * SCALE, y * SCALE) for x, y in points], fill=GOLD)
    if detailed:
        sketch.shape(quad(band, 0.39, 0.4, 0.515, 0.62), WELL, 5)
        sketch.shape(quad(band, 0.455, 0.3, 0.49, 0.72), CREAM, 5, 1)
    lamps = 5 if detailed else 3
    for lamp in range(lamps):
        u = 0.55 + lamp * 0.4 / lamps
        sketch.shape(quad(band, u, 0.34, u + 0.33 / lamps, 0.72), ORANGE if lamp == lamps - 1 else CREAM, line * 0.65, 1)

    # Coque et creux du clavier
    shell = slab((158, 866, 474), (126, 898, 790))
    sketch.shape(quad(shell, 0, 0, 1, 1), BODY, line)
    lip = slab((126, 898, 790), (142, 882, 826))
    sketch.shape(quad(lip, 0, 0, 1, 1), WELL, line)
    sketch.shape(quad(shell, 0.035, 0.07, 0.745 if detailed else 0.68, 0.8), WELL, line * 0.7)

    def key(u1, v1, u2, v2, color=KEY, mark=True):
        """Une touche : ses flancs sombres, puis son dessus décalé vers le fond."""
        sketch.shape(quad(shell, u1, v1, u2, v2), KEY_DARK, line * 0.55, 1)
        height = v2 - v1
        sketch.canvas.polygon([(x * SCALE, y * SCALE) for x, y in quad(shell, u1 + 0.006, v1 + height * 0.08, u2 - 0.006, v2 - height * 0.3)], fill=color)
        if mark and detailed:
            x, y = shell(u1 + (u2 - u1) * 0.35, v1 + height * 0.36)
            sketch.stroke([(x - 5, y), (x + 9, y + sketch.random.uniform(-4, 4))], 5, CREAM, strength=1)

    # Rangées décalées, avec des touches plus larges aux bords
    rows, columns = (4, 9) if detailed else (2, 5)
    left, right = 0.055, 0.725 if detailed else 0.66
    height = 0.5 / rows if detailed else 0.44 / rows
    for row in range(rows):
        shift = (0, 0.25, 0.45, 0.7)[row] if detailed else row * 0.4
        width = (right - left) / (columns + 1.2)
        v = 0.105 + row * (height + 0.02)
        u = left
        for column in range(columns + 1):
            size = width * (1 + shift) if column == 0 else width if column < columns else (right - u) / 1
            key(u + 0.003, v, u + size - 0.006, v + height, RED if (row, column) == (0, 0) else KEY)
            u += size
    v = 0.105 + rows * (height + 0.02)
    key(left + 0.13, v, right - 0.13, v + (0.1 if detailed else 0.15), CREAM, mark=False)

    # Pavé numérique et flèches
    if detailed:
        sketch.shape(quad(shell, 0.768, 0.07, 0.968, 0.52), WELL, 6)
        for row in range(3):
            for column in range(3):
                key(0.782 + column * 0.06, 0.1 + row * 0.135, 0.782 + column * 0.06 + 0.052, 0.1 + row * 0.135 + 0.115)
    arrows = [(0, -1), (0, 1), (-1, 0), (1, 0)]
    middle_u, middle_v, step_u, step_v = (0.868, 0.715, 0.062, 0.105) if detailed else (0.835, 0.45, 0.075, 0.2)
    for du, dv in arrows:
        u, v = middle_u + du * step_u, middle_v + dv * step_v
        half_u, half_v = step_u * 0.52, step_v * 0.5
        sketch.shape(quad(shell, u - half_u, v - half_v, u + half_u, v + half_v), KEY, line * 0.65, 1)
        if detailed:
            across = (0.016, 0) if du == 0 else (0, 0.034)
            tip = shell(u + du * 0.012, v + dv * 0.026)
            tail_u, tail_v = u - du * 0.008, v - dv * 0.018
            sketch.stroke([shell(tail_u - across[0], tail_v - across[1]), tip, shell(tail_u + across[0], tail_v + across[1])], 6, CREAM, strength=0.5)

    if detailed:
        # Étiquette et lumière sur la coque
        sketch.shape(quad(shell, 0.045, 0.85, 0.125, 0.95), RED, 6, 1)
        sketch.stroke([shell(0.16, 0.9), shell(0.42, 0.9)], 4, KEY)
        sketch.stroke([shell(0.2, 0.95), shell(0.36, 0.95)], 4, KEY)
        sketch.hatch(quad(shell, 0.5, 0.86, 0.74, 0.97), WELL, 15, 5)

    # Coins arrondis, avec la marge qu'attend macOS, puis un cadre à l'encre
    sketch.image.putalpha(ImageChops.multiply(sketch.image.getchannel("A"), tile))
    sketch.canvas = ImageDraw.Draw(sketch.image)
    corners = [(739, 285, -90), (739, 739, 0), (285, 739, 90), (285, 285, 180)]
    outline = [(x + 180 * math.cos(math.radians(start + turn)), y + 180 * math.sin(math.radians(start + turn)))
               for x, y, start in corners for turn in range(0, 91, 6)]
    sketch.stroke(outline, line * 1.2, closed=True, strength=1)
    return sketch.image.resize((SIZE, SIZE), Image.Resampling.LANCZOS)


if __name__ == "__main__":
    icon, small = draw(detailed=True), draw(detailed=False)

    def at(size):
        """Une petite icône montre moins de touches, pour rester lisible."""
        return (small if size <= 48 else icon).resize((size, size), Image.Resampling.LANCZOS)

    at(512).save(FOLDER / "RetroDeepInventory.png", optimize=True)
    icon.save(FOLDER / "RetroDeepInventory.icns", append_images=[at(size) for size in (16, 32, 64, 128, 256, 512)])
    sizes = (16, 24, 32, 48, 64, 128, 256)
    at(256).save(FOLDER / "RetroDeepInventory.ico", sizes=[(size, size) for size in sizes], append_images=[at(size) for size in sizes])
    (FOLDER / "png").mkdir(exist_ok=True)
    for size in (16, 32, 48, 64, 128, 256, 512, 1024):
        at(size).save(FOLDER / "png" / f"RetroDeepInventory-{size}.png", optimize=True)
