"""Maakt assets/NexusPen-Test.ico: het gewone icoon in paars, voor de testversie. Gebruik: python3 tools/maak_testicoon.py"""
import os
from PIL import Image
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
paars = (124, 58, 237)   # hetzelfde als App.TestColor
def om(im):
    im = im.convert("RGBA"); px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if r > 200 and b < 254 and r - b > 8:   # oranje, of een mengsel van oranje en wit: alleen het oranje deel verandert
                t = b / 255
                px[x, y] = tuple(round(p * (1 - t) + 255 * t) for p in paars) + (a,)
    return im
bron = Image.open(os.path.join(root, "assets/NexusPen.ico"))
beelden = [om(bron.ico.getimage(m)) for m in sorted(bron.info["sizes"])]
beelden[-1].save(os.path.join(root, "assets/NexusPen-Test.ico"), sizes=[i.size for i in beelden], append_images=beelden[:-1])
print(len(beelden), "maten")
