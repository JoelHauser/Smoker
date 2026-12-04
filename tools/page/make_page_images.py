"""The mod page's images: thin letterboxed strips like Mercy's, single or stacked into lineups, from Joel's Camera
Mode shots and his raid recordings (kept as he made them: no grade, only cut to a band, resized and saved).

    python -I tools/page/make_page_images.py [--shots H:/CIGS/smoker] [--videos C:/Users/Hoel/Videos]

Every band stays inside y = 140..1404 of the 3440x1440 frame: the recordings carry a performance overlay in the
top-left corner and the game's "SPT 4.1.x | LOCAL | PvE" line runs below 1404. A strip with the stance HUD on its
left edge starts at x = 200.
Never use a shot that shows a custom pack copying a real brand (the Manchester, Gold Flake, American Spirit and
Kentucky Ace packs are Joel's local items, not part of the mod). Needs ffmpeg with libwebp on PATH.
"""
import argparse
import os
import subprocess
import sys
import tempfile

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "docs", "page", "images")
WIDTH = 1600
GAP = 8                     # black line between stacked strips
INK = (10, 10, 12)
TOP_CLEAN, BOTTOM_CLEAN, W_FULL = 140, 1404, 3440

C1 = "2026-12-02 19-24-36.mp4"     # Factory
C2 = "2026-12-03 20-06-43.mp4"     # Customs
C5 = "2026-12-04 10-45-37.mp4"     # an office, the NO SMOKING sign
C7 = "2026-12-04 11-00-52.mp4"     # the Factory mural
C9 = "2026-12-04 11-02-30.mp4"     # the dust beam

# a strip: (("shot", stamp) or ("frame", video, seconds), band top, band bottom, x0)
IMAGES = {
    "lineup.jpg": [(("shot", "11-00-03"), 780, 1404, 0),      # Zibbo at the mural, Factory
                   (("shot", "10-15-21"), 780, 1404, 0),      # Zibbo on the balcony, Shoreline
                   (("shot", "10-39-36"), 760, 1404, 0),      # SurvL under the NO AIR sign, Streets
                   (("shot", "10-21-14"), 820, 1404, 0)],     # disposable in a dark room
    "pack.jpg": [(("frame", C5, 8.0), 760, 1404, 200)],       # the pack open, one tapped up
    "grips.jpg": [(("shot", "11-28-12"), 600, 1260, 0),       # pinched, Woods
                  (("shot", "11-28-53"), 520, 1180, 0)],      # V, Woods
    "burn.jpg": [(("frame", C7, 16.5), 300, 940, 0)],         # smoke rising past the mural
    "armed.jpg": [(("frame", C1, 20.0), 700, 1404, 330),      # in the lips, rifle up, dark Factory offices
                  (("shot", "10-37-59"), 820, 1404, 0),       # in the lips, rifle up, a ruined lobby
                  (("shot", "10-38-10"), 860, 1404, 0)],      # in the hand by the rifle
    "noair.jpg": [(("shot", "10-39-40"), 500, 1404, 0)],      # NO AIR, cigarette in hand
    "anywhere.jpg": [(("shot", "11-03-08"), 700, 1404, 300),  # Zibbo in a tunnel
                     (("frame", C1, 10.6), 680, 1404, 200),   # Zibbo by the Factory lamp
                     (("shot", "11-34-36"), 640, 1404, 0),    # disposable in the Woods
                     (("frame", C2, 9.0), 760, 1404, 0),      # disposable on Customs concrete
                     (("shot", "11-33-27"), 700, 1404, 0)],   # disposable over a fallen PMC
    "idea.jpg": [(("shot", "11-35-09"), 860, 1404, 0)],       # hands lit at the foot of a dark stairwell
}
# moving strips: name -> (video, start, end, band top, band bottom, x0)
LOOPS = {"beam.webp": (C9, 8.8, 15.6, 560, 1240, 0),         # the flare, then the exhale in the beam
         "sign.webp": (C5, 17.9, 19.6, 340, 1100, 1100)}     # the exhale by the boxes, turning to the NO SMOKING sign


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(r.stderr[-2000:])


def check(top, bottom, x0=0):
    assert TOP_CLEAN <= top < bottom <= BOTTOM_CLEAN and 0 <= x0 < W_FULL, (top, bottom, x0)


def report(name):
    path = os.path.join(OUT, name)
    with Image.open(path) as im:
        size = im.size
    print(f"{name}: {size[0]}x{size[1]}, {os.path.getsize(path) / 1e6:.2f} MB")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--shots", default="H:/CIGS/smoker")
    p.add_argument("--videos", default="C:/Users/Hoel/Videos")
    a = p.parse_args()

    def source(src):
        if src[0] == "shot":
            return Image.open(os.path.join(a.shots, f"CameraMode 2026-12-04 {src[1]}.png")).convert("RGB")
        with tempfile.TemporaryDirectory() as tmp:
            png = os.path.join(tmp, "f.png")
            run(["ffmpeg", "-y", "-v", "error", "-ss", str(src[2]), "-i", os.path.join(a.videos, src[1]),
                 "-frames:v", "1", png])
            return Image.open(png).convert("RGB")

    for name, strips in IMAGES.items():
        cut = []
        for src, top, bottom, x0 in strips:
            check(top, bottom, x0)
            im = source(src).crop((x0, top, W_FULL, bottom))
            cut.append(im.resize((WIDTH, round(im.height * WIDTH / im.width)), Image.LANCZOS))
        page = Image.new("RGB", (WIDTH, sum(s.height for s in cut) + GAP * (len(cut) - 1)), INK)
        y = 0
        for s in cut:
            page.paste(s, (0, y))
            y += s.height + GAP
        page.save(os.path.join(OUT, name), quality=90, optimize=True, progressive=True)
        report(name)

    for name, (video, start, end, top, bottom, x0) in LOOPS.items():
        check(top, bottom, x0)
        run(["ffmpeg", "-y", "-v", "error", "-ss", str(start), "-t", str(end - start), "-i", os.path.join(a.videos, video),
             "-an", "-vf", f"crop={W_FULL - x0}:{bottom - top}:{x0}:{top},scale={WIDTH}:-2:flags=lanczos,fps=24",
             "-c:v", "libwebp_anim", "-loop", "0", "-quality", "72", "-compression_level", "6",
             os.path.join(OUT, name)])
        report(name)


if __name__ == "__main__":
    main()
