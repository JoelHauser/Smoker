"""List the transients in freesound previews: time, peak dB (10 ms), centroid Hz, length to -20 dB. onsets.py SRC id [id ...]"""
import os, subprocess, sys
import numpy as np

SR = 44100
src = sys.argv[1]
for i in sys.argv[2:]:
    p = os.path.join(src, f"{i}.mp3")
    if not os.path.exists(p):
        print(i, "missing")
        continue
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", p, "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, np.int16) / 32768.0
    h = int(.01 * SR)
    n = len(x) // h
    e = np.sqrt((x[:n * h].reshape(n, h) ** 2).mean(1)) + 1e-9
    db = 20 * np.log10(e)
    floor = np.percentile(db, 20)
    thr = max(floor + 18, db.max() - 30)
    picks, last = [], -99
    for k in range(1, n - 1):
        if db[k] > thr and db[k] >= db[k - 1] and db[k] >= db[k + 1] and db[k] - db[max(0, k - 4)] > 6 and k - last > 8:
            end = k
            while end < n - 1 and db[end] > db[k] - 20:
                end += 1
            seg = x[k * h - 2 * h:end * h]
            S = np.abs(np.fft.rfft(seg)) ** 2
            f = np.fft.rfftfreq(len(seg), 1 / SR)
            picks.append((k * .01, db[k], (S * f).sum() / (S.sum() + 1e-12), (end - k) * .01))
            last = k
    print(f"{i}: {len(x) / SR:.1f}s floor {floor:.0f} dB, {len(picks)} hits")
    for t, d, c, L in picks[:40]:
        print(f"   {t:7.2f}s {d:6.1f} dB  centroid {c:6.0f} Hz  len {L:.2f}s")
