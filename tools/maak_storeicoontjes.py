"""Maakt de icoontjes voor het Store-pakket uit het grote logo. Gebruik: python3 tools/maak_storeicoontjes.py"""
import os
from PIL import Image
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
src = Image.open(os.path.join(root, "assets/logo/png/nexuspen-icoon-1024.png")).convert("RGBA")
src = src.crop(src.getbbox())
out = os.path.join(root, "installer/store/Assets"); os.makedirs(out, exist_ok=True)
def make(name, w, h, part):
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0)); d = max(1, round(min(w, h) * part))
    im.alpha_composite(src.resize((d, d), Image.LANCZOS), ((w - d) // 2, (h - d) // 2))
    im.save(os.path.join(out, name + ".png"), optimize=True)
for name, w, h, part in (("Square44x44Logo", 44, 44, 1), ("Square71x71Logo", 71, 71, .7), ("Square150x150Logo", 150, 150, .6), ("Square310x310Logo", 310, 310, .55), ("Wide310x150Logo", 310, 150, .6), ("StoreLogo", 50, 50, 1)):
    for s in (100, 125, 150, 200, 400): make("%s.scale-%d" % (name, s), round(w * s / 100), round(h * s / 100), part)
for t in (16, 24, 32, 48, 256):
    for form in ("", "_altform-unplated", "_altform-lightunplated"): make("Square44x44Logo.targetsize-%d%s" % (t, form), t, t, 1)
print(len(os.listdir(out)), "icoontjes")
