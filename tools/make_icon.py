"""Draws the mod's 32x32 pixel-art icon: a folded newspaper."""
import sys
from PIL import Image, ImageDraw

out = sys.argv[1]
img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
paper, edge, ink, accent = (236, 226, 196, 255), (90, 70, 45, 255), (40, 34, 28, 255), (170, 40, 35, 255)
d.rectangle([3, 5, 28, 27], fill=paper, outline=edge)
d.rectangle([5, 7, 26, 10], fill=ink)            # masthead
d.line([5, 12, 26, 12], fill=accent)             # rule under masthead
d.rectangle([5, 14, 14, 20], fill=(150, 140, 120, 255))  # picture box
for y in (14, 16, 18, 20, 22, 24):
    d.line([17, y, 26, y], fill=ink)
for y in (22, 24):
    d.line([5, y, 14, y], fill=ink)
d.line([29, 7, 29, 28], fill=edge)               # page shadow
d.line([4, 28, 29, 28], fill=edge)
img.resize((64, 64), Image.NEAREST).save(out)
