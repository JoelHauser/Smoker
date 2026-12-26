"""docs/page/images/cigars.gif: three boxes opened as one, cut on the move, then the last one's cigar taken out, lit and smoked.

    python tools/page/cigar_gif.py [--videos C:/Users/Hoel/Videos] [--out docs/page/images/cigars.gif] [--width 1600] [--fps 30]

The recordings run the same clip from the same spot, so a cut at one moment of it joins one hand to the next. AT: each one's clock
against the first (s; found from the picture's and the sound's movement, both agree). Needs ffmpeg on PATH.
Keep it under 100 MB: GitHub refuses more (the Forge has no limit; Joel wants it near 100). A higher HOLD is smaller but smears the gloves.
"""
import argparse
import os
import subprocess

import numpy as np

A, B, C = "2026-12-26 15-19-05.mp4", "2026-12-26 15-19-45.mp4", "2026-12-26 15-20-21.mp4"
AT = {A: 0.0, B: 0.92, C: -2.02}
CROP = 1600, 900, 1000, 504             # clear of the overlay top left and of the game's version line under 1404
# (recording, from, to on the first one's clock, speed)
CUTS = [(A, 4.08, 4.80, 0.62), (B, 4.80, 5.26, 0.50), (C, 5.26, 6.00, 0.75), (C, 6.00, 9.10, 1.0),       # shut, half open, open; the cigar out, the lid shut, held up
        (C, 13.3, 14.5, 1.0), (C, 16.4, 18.0, 1.0), (C, 21.1, 24.9, 1.1)]                                    # its foot over the flame, lit at the lips, the coal, a draw
HOLD = 4                                 # a pixel stays as it is until it has moved this far (0-255): snow's shimmer would make the file four times the size


def frames(path, start, end, speed, w, h, fps, calm):
    n = round((end - start) / speed * fps)
    vf = f"crop={CROP[0]}:{CROP[1]}:{CROP[2]}:{CROP[3]},setpts=(PTS-STARTPTS)/{speed},fps={fps},scale={w}:{h}:flags=lanczos,hqdn3d=1.5:1.5:{calm}:{calm}"
    raw = subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{start:.3f}", "-t", f"{end - start + 0.2:.3f}", "-i", path, "-an", "-vf", vf, "-pix_fmt", "rgb24", "-f", "rawvideo", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.uint8).reshape(-1, h, w, 3)[:n]


def splice(gifs):
    """One GIF of several of the same size: each one's own palette goes with its frames."""
    body = b""
    for g in gifs:
        table, bits, i = b"", 0, 13
        if g[10] & 0x80:
            bits = g[10] & 7
            table, i = g[13:13 + (6 << bits)], 13 + (6 << bits)
        while g[i] != 0x3B:
            start = i
            if g[i] == 0x21:                                 # an extension: a label, then blocks
                keep, i = g[i + 1] == 0xF9, i + 2            # (a frame's timing; the loop count is written once below)
                head = b""
            else:                                            # a picture: its place, its palette if any, then blocks
                assert g[i] == 0x2C, hex(g[i])
                keep, flags, i = True, g[i + 9], i + 10
                if flags & 0x80:
                    i += 6 << (flags & 7)
                    head = g[start:i]
                else:
                    head = g[start:start + 9] + bytes([flags & 0x40 | 0x80 | bits]) + table
                start = i
                i += 1
            while g[i]:
                i += g[i] + 1
            i += 1
            if keep:
                body += head + g[start:i]
    return b"GIF89a" + gifs[0][6:10] + b"\x70\0\0" + b"\x21\xFF\x0BNETSCAPE2.0\x03\x01\0\0\0" + body + b";"


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--videos", default="C:/Users/Hoel/Videos")
    p.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "..", "..", "docs", "page", "images", "cigars.gif"))
    p.add_argument("--width", type=int, default=1600)
    p.add_argument("--fps", type=int, default=30)
    p.add_argument("--hold", type=int, default=HOLD)
    p.add_argument("--calm", type=float, default=6, help="how much the snow's shimmer is averaged over time (0: not at all)")
    p.add_argument("--stats", default="diff")
    p.add_argument("--dither", default="bayer:bayer_scale=5")
    a = p.parse_args()
    w, h = a.width, a.width * CROP[1] // CROP[0] // 2 * 2
    out, last, starts = [], None, []
    for name, t0, t1, speed in CUTS:
        starts.append(len(out))
        for k, f in enumerate(frames(os.path.join(a.videos, name), t0 + AT[name], t1 + AT[name], speed, w, h, a.fps, a.calm)):
            f = f.astype(np.int16)
            if last is not None and k:                       # (a new cut starts clean)
                f = np.where((np.abs(f - last).max(2) > a.hold)[..., None], f, last)
            last = f
            out.append(f.astype(np.uint8))
    # a palette for every cut, made for what moves in it (hands, box, cigar): one for the whole film left them a few browns to share, and
    # one for every frame stores the still snow again each time
    vf = f"split[a][b];[a]palettegen=max_colors=255:stats_mode={a.stats}[p];[b][p]paletteuse=dither={a.dither}:diff_mode=rectangle"
    gifs = []
    for t0, t1 in zip(starts, starts[1:] + [len(out)]):
        gifs.append(subprocess.run(["ffmpeg", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-r", str(a.fps), "-i", "-", "-filter_complex", vf,
                                    "-loop", "0", "-f", "gif", "-"], input=np.array(out[t0:t1]).tobytes(), capture_output=True, check=True).stdout)
    with open(a.out, "wb") as f:
        f.write(splice(gifs))
    print(f"{a.out}: {w}x{h}, {len(out)} frames, {len(out) / a.fps:.1f} s, {os.path.getsize(a.out) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
