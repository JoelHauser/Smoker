"""The cigars' and boxes' painted sheets (src/Smoker.Client/Cigars/Art) as the graphics card takes them: src/Smoker.Client/Cigars/Baked,
embedded in the DLL in their place. In the game the pictures were decoded, filled in and compressed in the frame the first cigar came out.

    python tools/art/cigar_bake.py [--check] [--only gold]        (after cigar_art.py, cigar_gold.py or lighter_art.py; --check only compares what is there)

Each NAME.dxt.gz is gzip of: b"SCD1", width, height, levels (int32), then BC3 (DXT5) blocks, every level, bottom row first (Unity's order).
A "_gold" sheet is b"SCD2": each level's blocks a column at a time. Its pattern repeats along the cigar, and only so does a repeat come round soon
enough for gzip to find it (a fifth of the size); CigarLook.Unpack puts them back in rows.
"""
import argparse
import gzip
import os
import struct
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
CLIENT = os.path.join(HERE, "..", "..", "src", "Smoker.Client", "Cigars")
ART, BAKED = os.path.join(CLIENT, "Art"), os.path.join(CLIENT, "Baked")
SHEEN = 0.42            # a leaf's sheen beside the cigarette's paper: as painted it took a lamp as one bright sweep (Joel 2026-12-25)


def read(name, mode="RGB"):
    return np.asarray(Image.open(os.path.join(ART, name)).convert(mode))[::-1].astype(np.float32)


def colour(sheet):
    """The colour, its gloss map in the alpha (where the game's shader reads it)."""
    px, gloss = read(sheet + "_color.jpg"), read(sheet + "_gloss.png")[..., 0]
    h, w = px.shape[:2]
    gh, gw = gloss.shape
    a = gloss[np.arange(h) * gh // h][:, np.arange(w) * gw // w] * (1.0 if sheet.startswith(("box", "lighter")) or sheet.endswith("_gold") else SHEEN)
    return np.dstack([px, np.floor(a)])


def normal(sheet):
    """As the game's shaders unpack it: r 1, g and b Y, a X."""
    n = read(sheet + "_normal.jpg")
    return np.dstack([np.full(n.shape[:2], 255, np.float32), n[..., 1], n[..., 1], n[..., 0]])


def levels(img):
    out = [img]
    while img.shape[0] > 1 or img.shape[1] > 1:
        if img.shape[0] > 1:
            img = (img[::2] + img[1::2]) / 2
        if img.shape[1] > 1:
            img = (img[:, ::2] + img[:, 1::2]) / 2
        out.append(img)
    return out


def blocks(img):
    h, w = img.shape[:2]
    img = np.pad(img, ((0, -h % 4), (0, -w % 4), (0, 0)), mode="edge")
    h, w = img.shape[:2]
    return img.reshape(h // 4, 4, w // 4, 4, 4).transpose(0, 2, 1, 3, 4).reshape(-1, 16, 4)


def alpha_block(a):
    hi, lo = np.round(a.max(1)), np.round(a.min(1))
    span = np.maximum(hi - lo, 1e-6)
    step = np.clip(np.round((hi[:, None] - a) / span[:, None] * 7), 0, 7).astype(np.uint64)       # 0 = hi ... 7 = lo
    index = np.where(step == 0, 0, np.where(step == 7, 1, step + 1)).astype(np.uint64)
    index[hi == lo] = 0
    bits = (index << (np.arange(16, dtype=np.uint64) * 3)).sum(1, dtype=np.uint64)
    return hi.astype(np.uint64) | lo.astype(np.uint64) << np.uint64(8) | bits << np.uint64(16)


Q = np.array([31, 63, 31], np.float32)
W = np.array([0.0, 1.0, 1 / 3, 2 / 3], np.float32)              # index -> how far from c0 to c1


def pick(c, a, b):
    a5, b5 = (np.round(np.clip(x, 0, 255) / 255 * Q) for x in (a, b))
    ends = [x / Q * 255 for x in (a5, b5)]
    pal = ends[0][:, None] * (1 - W[None, :, None]) + ends[1][:, None] * W[None, :, None]
    d = ((c[:, :, None] - pal[:, None]) ** 2).sum(3)
    i = d.argmin(2)
    return a5, b5, i, np.take_along_axis(d, i[..., None], 2)[..., 0].sum(1)


def colour_block(c):
    """Ends along the block's main axis, then moved to the least-squares best for the choices made, while that helps."""
    mean = c.mean(1, keepdims=True)
    x = c - mean
    v = np.linalg.eigh(np.einsum("nki,nkj->nij", x, x))[1][:, :, -1]
    t = np.einsum("nki,ni->nk", x, v)
    best = pick(c, mean[:, 0] + v * t.max(1)[:, None], mean[:, 0] + v * t.min(1)[:, None])
    for _ in range(6):
        w = W[best[2]]
        aa, bb, ab = ((1 - w) ** 2).sum(1), (w ** 2).sum(1), (w * (1 - w)).sum(1)
        ca, cb = np.einsum("nk,nki->ni", 1 - w, c), np.einsum("nk,nki->ni", w, c)
        det = aa * bb - ab * ab
        ok = det > 1e-4
        det = np.where(ok, det, 1)[:, None]
        new = pick(c, (ca * bb[:, None] - cb * ab[:, None]) / det, (cb * aa[:, None] - ca * ab[:, None]) / det)
        better = ok & (new[3] < best[3])
        if not better.any():
            break
        best = tuple(np.where(better.reshape((-1,) + (1,) * (n.ndim - 1)), n, o) for n, o in zip(new, best))
    a5, b5, i, _ = best
    c0, c1 = ((e[:, 0].astype(np.uint64) << np.uint64(11)) | (e[:, 1].astype(np.uint64) << np.uint64(5)) | e[:, 2].astype(np.uint64) for e in (a5, b5))
    # (DXT5's colour is always the four-colour kind, whichever end is the larger; larger first all the same, for decoders that mind)
    swap = c0 < c1
    i = np.where(swap[:, None], np.array([1, 0, 3, 2])[i], i).astype(np.uint64)
    i[c0 == c1] = 0
    c0, c1 = np.where(swap, c1, c0), np.where(swap, c0, c1)
    bits = (i << (np.arange(16, dtype=np.uint64) * 2)).sum(1, dtype=np.uint64)
    return c0 | c1 << np.uint64(16) | bits << np.uint64(32)


def bc3(img):
    b = blocks(np.clip(img, 0, 255))
    return np.stack([alpha_block(b[..., 3]), colour_block(b[..., :3])], 1).astype("<u8").tobytes()


def turned(data, w, h):
    """A level's blocks from rows to columns, or with w and h swapped back again."""
    a, b = (h + 3) // 4, (w + 3) // 4
    return np.frombuffer(data, "V16").reshape(a, b).T.tobytes()


def decode(data, w, h):
    import texture2ddecoder
    return np.frombuffer(texture2ddecoder.decode_bc3(data, w, h), np.uint8).reshape(h, w, 4)[..., [2, 1, 0, 3]].astype(np.float32)


def psnr(a, b):
    return 10 * np.log10(255 ** 2 / max(1e-9, ((a - b) ** 2).mean()))


def job(args):
    name, make, sheet, check = args
    want = {"colour": colour, "normal": normal}[make](sheet)
    h, w = want.shape[:2]
    path = os.path.join(BAKED, name + ".dxt.gz")
    if not check:
        mips = levels(want)
        columns = "_gold" in name
        data = b"".join(turned(bc3(m), m.shape[1], m.shape[0]) if columns else bc3(m) for m in mips)
        with open(path, "wb") as f:
            f.write(gzip.compress((b"SCD2" if columns else b"SCD1") + struct.pack("<3i", w, h, len(mips)) + data, 9, mtime=0))
    raw = gzip.decompress(open(path, "rb").read())
    size = struct.unpack("<3i", raw[4:16])
    first = raw[16:16 + w * h]
    got = decode(turned(first, h, w) if raw[:4] == b"SCD2" else first, w, h)
    import etcpak
    fast = decode(etcpak.compress_bc3(np.clip(want, 0, 255).astype(np.uint8).tobytes(), w, h), w, h)
    return (f"{name:22} {size} file {os.path.getsize(path) / 1e6:5.2f} MB, in memory {len(raw) / 1e6:5.2f} MB; colour {psnr(got[..., :3], want[..., :3]):.1f} dB "
            f"(quick compressor {psnr(fast[..., :3], want[..., :3]):.1f}), alpha {psnr(got[..., 3], want[..., 3]):.1f} dB")


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--only", help="sheets whose name has this in it")
    a = ap.parse_args()
    os.makedirs(BAKED, exist_ok=True)
    sheets = sorted(f[:-len("_color.jpg")] for f in os.listdir(ART) if f.endswith("_color.jpg") and (a.only or "") in f)
    jobs = [(s, "colour", s, a.check) for s in sheets] + [(s + "_n", "normal", s, a.check) for s in sheets]
    with ProcessPoolExecutor(3) as pool:
        for line in pool.map(job, jobs):
            print(line, flush=True)
    print(f"{sum(os.path.getsize(os.path.join(BAKED, f)) for f in os.listdir(BAKED)) / 1e6:.1f} MB in {len(jobs)} files")


if __name__ == "__main__":
    main()
