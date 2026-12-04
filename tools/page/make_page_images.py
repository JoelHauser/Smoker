"""The mod page's section images, from Joel's Camera Mode shots (kept as he made them: no grade, only cut, resized
and saved as JPEG for the page). Same treatment as Mercy's page.

    python -I tools/page/make_page_images.py [--shots H:/CIGS/smoker]

Every crop stops at y=1404 of the 3440x1440 shot: below that runs the game's "SPT 4.1.x | LOCAL | PvE" line.
Never use a shot that shows a custom pack copying a real brand (the Manchester, Gold Flake, American Spirit
and Kentucky Ace packs are Joel's local items, not part of the mod).
"""
import argparse
import os

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "docs", "page", "images")
WIDTH = 1600
GAP = 8                     # black line between stacked strips
INK = (10, 10, 12)
CLEAN_BOTTOM = 1404         # the watermark line starts below this

# the lineup: four light-ups on four maps, each strip a band across the hands
LINEUP = [("11-00-03", 780),   # Zibbo at the mural, Factory
          ("10-15-21", 780),   # Zibbo on the balcony, Shoreline
          ("10-39-36", 760),   # SurvL under the NO AIR sign, Streets
          ("10-21-14", 820)]   # disposable in a dark room
WIDE = {"armed.jpg": "11-28-51",    # V grip, rifle up, Woods
        "lobby.jpg": "10-37-47",    # cigarette in hand, rifle up, a ruined lobby
        "idea.jpg": "11-35-09"}     # lit by the flame at the foot of a dark stairwell


def load(shots, stamp):
    return Image.open(os.path.join(shots, f"CameraMode 2026-12-04 {stamp}.png")).convert("RGB")


def fit(im, w=WIDTH):
    return im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)


def save(im, name):
    path = os.path.join(OUT, name)
    im.save(path, quality=90, optimize=True, progressive=True)
    print(f"{name}: {im.size[0]}x{im.size[1]}, {os.path.getsize(path) / 1e6:.2f} MB")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--shots", default="H:/CIGS/smoker")
    a = p.parse_args()

    strips = [fit(load(a.shots, s).crop((0, top, 3440, CLEAN_BOTTOM))) for s, top in LINEUP]
    h = sum(s.height for s in strips) + GAP * (len(strips) - 1)
    lineup = Image.new("RGB", (WIDTH, h), INK)
    y = 0
    for s in strips:
        lineup.paste(s, (0, y))
        y += s.height + GAP
    save(lineup, "lineup.jpg")

    for name, stamp in WIDE.items():
        save(fit(load(a.shots, stamp).crop((0, 0, 3440, CLEAN_BOTTOM))), name)


if __name__ == "__main__":
    main()
