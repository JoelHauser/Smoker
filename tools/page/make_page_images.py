"""The mod page's images: thin letterboxed strips like Mercy's, single or stacked into lineups, from Joel's Camera
Mode shots and his raid recordings (kept as he made them: no grade, only cut to a band, resized and saved).

    python -I tools/page/make_page_images.py [--only NAME ...] [--shots H:/CIGS/smoker] [--screenshots H:/SPT4.1.X/Screenshots]
                                             [--videos C:/Users/Hoel/Videos]

Every band stays inside y = 140..1404 of the 3440x1440 frame: the recordings carry a performance overlay in the
top-left corner and the game's "SPT 4.1.x | LOCAL | PvE" line runs below 1404. A strip with the stance HUD on its
left edge starts at x = 340 (200 still left a sliver of the health and volume bars).
The custom packs ship with the mod (cigarettes/, 2026-12-07) and Joel keeps their names, so shots of them are fine. Only
footage from 2026-12-04 on: the earlier recordings show the old animations. A shot's stamp is its time on 2026-12-04
("10-37-59") or its full date and time ("2026-12-06 12-22-27"), looked up in --shots, then --screenshots. Rename an image
whenever its content changes (the Forge and GitHub cache images by name). Needs ffmpeg with libwebp on PATH.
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

C5 = "2026-12-04 10-45-37.mp4"     # an office, the NO SMOKING sign
C9 = "2026-12-04 11-02-30.mp4"     # the dust beam

# a strip: (("shot", stamp) or ("frame", video, seconds), band top, band bottom, x0)
IMAGES = {
    "lineup2.jpg": [(("shot", "2026-12-06 12-19-57"), 700, 1404, 0),    # Zibbo by an oil lamp, a tin shack
                    (("shot", "2026-12-06 15-59-18"), 760, 1404, 340),  # Zibbo over a sunlit courtyard, Streets
                    (("shot", "10-39-36"), 760, 1404, 0),               # SurvL under the NO AIR sign, Streets
                    (("shot", "10-21-14"), 820, 1404, 0)],              # disposable in a dark room
    "pack2.jpg": [(("shot", "2026-12-05 08-21-32"), 720, 1404, 0)],     # a custom pack open, one tapped up, Woods
    "custom.jpg": [(("shot", "2026-12-04 20-42-29"), 700, 1404, 0),     # a custom pack and its patterned cigarette, Customs
                   (("shot", "2026-12-06 15-59-37"), 620, 1404, 340),   # one drawn from a custom pack at a sunny window
                   (("shot", "2026-12-06 16-00-41"), 600, 1404, 0)],    # another custom pack, a locker room
    "grip.jpg": [(("shot", "11-28-12"), 600, 1260, 0)],       # pinched, Woods (renamed from grips.jpg so caches drop the two-strip one)
    "armed2.jpg": [(("shot", "10-37-59"), 820, 1404, 0),                # in the lips, rifle up, a ruined lobby
                   (("shot", "2026-12-06 12-22-27"), 640, 1404, 340),   # in the hand by the rifle, at a window
                   (("shot", "2026-12-05 00-35-00"), 760, 1404, 0)],    # by an ashtray on a counter, rifle up
    "noair.jpg": [(("shot", "10-39-40"), 500, 1404, 0)],      # NO AIR, cigarette in hand
    "anywhere.jpg": [(("shot", "11-03-08"), 700, 1404, 300),  # Zibbo in a tunnel
                     (("shot", "11-26-36"), 780, 1404, 0),    # Zibbo in the Woods
                     (("shot", "11-34-36"), 640, 1404, 0),    # disposable in the Woods
                     (("shot", "10-44-59"), 760, 1404, 0),    # Zibbo on the street, Streets
                     (("shot", "11-33-27"), 700, 1404, 0)],   # disposable over a fallen PMC
    # cigars (2026-12-26), from the FIKA install: --screenshots "H:/SPT4.1.X FIKA/Screenshots" --only cigar.jpg cigar_light.jpg cigar_boxes.jpg
    "cigar.jpg": [(("shot", "2026-12-26 01-29-30"), 560, 1404, 0)],        # a cigar held up over its shut box, a snowman behind
    "cigar_light.jpg": [(("shot", "2026-12-25 17-07-05"), 600, 1320, 0),   # toasted by a control panel
                        (("shot", "2026-12-26 08-37-12"), 560, 1404, 0),   # toasted by the red trucks
                        (("shot", "2026-12-26 01-33-14"), 640, 1404, 0)],  # catching in a dark corridor
    "cigar_boxes.jpg": [(("shot", "2026-12-26 13-26-20"), 540, 1404, 0),   # the wide box, snowy woods (no shots of the grab: before 15:00 they show the old hand)
                        (("shot", "2026-12-26 13-26-30"), 540, 1404, 0)],  # the narrow one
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
    p.add_argument("--screenshots", default="H:/SPT4.1.X/Screenshots")
    p.add_argument("--videos", default="C:/Users/Hoel/Videos")
    p.add_argument("--only", nargs="*", help="build only these images (default: all)")
    a = p.parse_args()

    def source(src):
        if src[0] == "shot":
            stamp = src[1] if src[1].startswith("20") else "2026-12-04 " + src[1]
            for folder in (a.shots, a.screenshots):
                path = os.path.join(folder, f"CameraMode {stamp}.png")
                if os.path.exists(path):
                    return Image.open(path).convert("RGB")
            sys.exit(f"shot {stamp} is in neither {a.shots} nor {a.screenshots}")
        with tempfile.TemporaryDirectory() as tmp:
            png = os.path.join(tmp, "f.png")
            run(["ffmpeg", "-y", "-v", "error", "-ss", str(src[2]), "-i", os.path.join(a.videos, src[1]),
                 "-frames:v", "1", png])
            return Image.open(png).convert("RGB")

    for name, strips in IMAGES.items():
        if a.only and name not in a.only:
            continue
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
        if a.only and name not in a.only:
            continue
        check(top, bottom, x0)
        run(["ffmpeg", "-y", "-v", "error", "-ss", str(start), "-t", str(end - start), "-i", os.path.join(a.videos, video),
             "-an", "-vf", f"crop={W_FULL - x0}:{bottom - top}:{x0}:{top},scale={WIDTH}:-2:flags=lanczos,fps=24",
             "-c:v", "libwebp_anim", "-loop", "0", "-quality", "72", "-compression_level", "6",
             os.path.join(OUT, name)])
        report(name)


if __name__ == "__main__":
    main()
