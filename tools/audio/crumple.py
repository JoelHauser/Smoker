"""Stand-in takes for the empty pack crumpled in the fist (SmokeSound.PackCrush, pack.py SOUND_CRUSH), made from noise, not recorded:
a train of card crackles that thickens as the fist closes and thins as it settles, a few low folds of the card, a little room. Levelled
to the pack-close takes (loudest 50 ms about -29 dB; 16-bit mono WAV as the others). Replace them with recorded takes picked by ear (master.py)
when there are some. crumple.py OUT [takes]"""
import os, sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

SR = 44100


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], "bandpass", fs=SR, output="sos"), x)


def take(seed, length=0.62):
    rng = np.random.default_rng(seed)
    n = int(length * SR)
    out = np.zeros(n)
    t = np.arange(n) / SR
    # crackle rate over the squeeze: up quickly as the card gives, then a few last settles
    squeeze = 0.42 + 0.05 * rng.standard_normal()
    rate = 260 * np.exp(-((t - 0.16) / 0.11) ** 2) + 60 * np.exp(-((t - squeeze) / 0.06) ** 2)
    for i in np.nonzero(rng.random(n) < rate / SR)[0]:
        d = int(rng.uniform(0.0008, 0.005) * SR)
        if i + d >= n:
            continue
        burst = rng.standard_normal(d) * np.exp(-np.arange(d) / (d / 3.5))
        lo = rng.uniform(1200, 2600)
        out[i:i + d] += np.exp(rng.normal(0, 0.7)) * band(burst, lo, min(lo * rng.uniform(2.5, 5), 15000))
    # the folds: a few dull thumps of card bending
    for c in rng.uniform(0.06, 0.40, 3):
        i, d = int(c * SR), int(0.03 * SR)
        thump = rng.standard_normal(d) * np.exp(-np.arange(d) / (d / 4))
        out[i:i + d] += 2.5 * band(thump, 180, 900)
    # the hand's skin on the card: a soft bed of rustle under it all
    out += 0.08 * band(rng.standard_normal(n), 2000, 9000) * np.clip(rate / rate.max(), 0, 1) ** 0.5
    # a small room
    ir = rng.standard_normal(int(0.08 * SR)) * np.exp(-np.arange(int(0.08 * SR)) / (0.012 * SR))
    out = out + 0.05 * np.convolve(out, ir)[:n]
    fade = np.ones(n)
    k = int(0.12 * SR)
    fade[-k:] = np.linspace(1, 0, k) ** 2
    out *= fade
    w = int(0.05 * SR)
    loud = max(np.sqrt(np.mean(out[i:i + w] ** 2)) for i in range(0, n - w, w // 4))
    out *= 10 ** (-29 / 20) / loud
    peak = np.abs(out).max()
    return out / peak * 0.3 if peak > 0.3 else out


if __name__ == "__main__":
    folder = sys.argv[1]
    takes = int(sys.argv[2]) if len(sys.argv) > 2 else 3
    os.makedirs(folder, exist_ok=True)
    for k in range(takes):
        wavfile.write(os.path.join(folder, f"packcrush_{k + 1}.wav"), SR, np.round(take(1000 + k) * 32767).astype(np.int16))
