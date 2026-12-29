"""Dessine l'icône de l'application et ses formats. Usage : python3 build/icon/draw.py (il faut Pillow)."""
from pathlib import Path

from PIL import Image, ImageDraw

SCALE = 4
SIZE = 1024
FOLDER = Path(__file__).parent


def draw() -> Image.Image:
    image = Image.new("RGBA", (SIZE * SCALE, SIZE * SCALE), (0, 0, 0, 0))
    canvas = ImageDraw.Draw(image)

    def box(left, top, right, bottom, radius, color):
        canvas.rounded_rectangle([value * SCALE for value in (left, top, right, bottom)], radius * SCALE, fill=color)

    # Fond arrondi, avec la marge qu'attend macOS.
    box(100, 100, 924, 924, 185, "#1F4E79")
    # Écran
    box(236, 218, 788, 612, 46, "#E9E0CB")
    box(284, 264, 740, 552, 30, "#14281D")
    # Liste d'inventaire à l'écran : une case et une ligne par objet
    for row, width in enumerate((250, 180, 215)):
        top = 306 + row * 76
        box(330, top, 374, top + 44, 8, "#5BE37D")
        box(404, top + 11, 404 + width, top + 33, 8, "#5BE37D")
    # Voyant et pied
    box(716, 572, 744, 588, 8, "#D9503F")
    box(432, 612, 592, 656, 0, "#CFC4AA")
    # Clavier
    box(196, 656, 828, 812, 36, "#E9E0CB")
    for row in range(2):
        for key in range(9):
            left = 236 + key * 62
            box(left, 688 + row * 36, left + 48, 712 + row * 36, 6, "#8C8168")
    box(332, 762, 692, 786, 6, "#8C8168")
    return image.resize((SIZE, SIZE), Image.Resampling.LANCZOS)


icon = draw()
icon.resize((512, 512), Image.Resampling.LANCZOS).save(FOLDER / "RetroDeepInventory.png", optimize=True)
icon.save(FOLDER / "RetroDeepInventory.icns")
icon.save(FOLDER / "RetroDeepInventory.ico", sizes=[(size, size) for size in (16, 24, 32, 48, 64, 128, 256)])
