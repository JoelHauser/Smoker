"""Turn an in-game recording into a mod-page picture (docs/page/images).

    python -I tools/page/webp.py CLIP.mp4 OUT.webp --start 12.4 --end 18.9           animated, looping WebP
    python -I tools/page/webp.py CLIP.mp4 OUT.png  --at 15.2                          one still frame
    python -I tools/page/webp.py CLIP.mp4 thumbnail.png --at 15.2 --square            square still (the Forge crops to 1:1)
    python -I tools/page/webp.py CLIP.mp4 hero.webp --start 3 --end 11 --title SMOKER --fade 0.6

--crop W:H:X:Y crops the source first (ffmpeg crop syntax, in source pixels), to frame the hands.
--fade crossfades the loop's end into its start, so the loop has no seam.
Defaults: 960 px wide, 24 fps, quality 78. The script prints the size: keep each picture under ~6 MB so the page loads.
Needs ffmpeg with libwebp on PATH.
"""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile

FONT = "C\\:/Windows/Fonts/bahnschrift.ttf"   # escaped for ffmpeg's drawtext


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.stderr.write(r.stderr[-3000:])
        sys.exit(r.returncode)


def chain(a, width, square):
    f = []
    if a.crop:
        f.append(f"crop={a.crop}")
    if square:
        f.append("crop='min(iw,ih)':'min(iw,ih)'")
    f.append(f"scale={width}:-2:flags=lanczos")
    if a.title:
        # the wordmark near the top, letter-spaced, clear of the hands; a soft shadow so it reads over smoke
        f.append(f"drawtext=fontfile='{FONT}':text='{' '.join(a.title)}':fontcolor=white@0.92:fontsize=h*0.085:"
                 f"x=(w-text_w)/2:y=h*0.11:shadowcolor=black@0.6:shadowx=2:shadowy=2")
    return ",".join(f)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("src")
    p.add_argument("out")
    p.add_argument("--start", type=float)
    p.add_argument("--end", type=float)
    p.add_argument("--at", type=float, help="time of the still (png out)")
    p.add_argument("--width", type=int, default=960)
    p.add_argument("--fps", type=int, default=24)
    p.add_argument("--quality", type=int, default=78)
    p.add_argument("--crop")
    p.add_argument("--square", action="store_true")
    p.add_argument("--title")
    p.add_argument("--fade", type=float, default=0.0, help="seconds of crossfade from the end back into the start")
    a = p.parse_args()

    if not shutil.which("ffmpeg"):
        sys.exit("ffmpeg not found on PATH")
    out = os.path.abspath(a.out)
    os.makedirs(os.path.dirname(out), exist_ok=True)

    if out.lower().endswith(".png"):
        if a.at is None:
            sys.exit("a .png needs --at")
        width = 1024 if a.square else a.width
        run(["ffmpeg", "-y", "-v", "error", "-ss", str(a.at), "-i", a.src, "-frames:v", "1",
             "-vf", chain(a, width, a.square), out])
    else:
        if a.start is None or a.end is None or a.end <= a.start:
            sys.exit("a .webp needs --start and --end (end after start)")
        length = a.end - a.start
        vf = chain(a, a.width, a.square) + f",fps={a.fps}"
        with tempfile.TemporaryDirectory() as tmp:
            src = a.src
            if a.fade > 0:
                # seamless loop: play from FADE to the end, dissolving the last FADE seconds into the clip's
                # first FADE seconds; the output then ends on the frame it starts from
                body = length - a.fade
                if body <= 2 * a.fade:
                    sys.exit("--fade is too long for this clip")
                src = os.path.join(tmp, "loop.mp4")
                run(["ffmpeg", "-y", "-v", "error", "-ss", str(a.start), "-t", str(length), "-i", a.src,
                     "-filter_complex",
                     f"[0:v]split[a][b];[a]trim={a.fade}:{length},setpts=PTS-STARTPTS[main];"
                     f"[b]trim=0:{a.fade},setpts=PTS-STARTPTS[head];"
                     f"[main][head]xfade=transition=fade:duration={a.fade}:offset={body - a.fade}[v]",
                     "-map", "[v]", "-an", "-c:v", "libx264", "-crf", "12", src])
                start, dur = 0.0, body
            else:
                start, dur = a.start, length
            run(["ffmpeg", "-y", "-v", "error", "-ss", str(start), "-t", str(dur), "-i", src, "-an",
                 "-vf", vf, "-c:v", "libwebp_anim", "-loop", "0", "-quality", str(a.quality),
                 "-compression_level", "6", "-preset", "picture", out])

    mb = os.path.getsize(out) / 1e6
    print(f"{out}  {mb:.1f} MB" + ("  (over 6 MB: shorten it, drop --width or --quality)" if mb > 6 else ""))


if __name__ == "__main__":
    main()
