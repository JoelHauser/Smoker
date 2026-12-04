"""Candidates for the smoking sounds, mastered toward the game's own handling sounds (band shares and tails measured on ~70 of its
small mechanisms: about 2 / 18 / 45 / 35 % below 400 Hz / 2 k / 6 k / above, tails 0.2-0.5 s), and a page to hear and pick them.
master.py SOURCES CURRENT OUT"""
import base64, io, json, os, subprocess, sys
import numpy as np
from scipy.io import wavfile
from scipy.ndimage import gaussian_filter1d
from scipy.signal import butter, sosfiltfilt, fftconvolve

SR = 44100
METAL, PLASTIC, GAS = (2, 18, 45, 35), (3, 22, 45, 30), (8, 40, 40, 12)
DRAW, EXHALE, MATCH, PAPER = (3, 38, 48, 11), (6, 58, 31, 5), (6, 30, 42, 22), (5, 35, 42, 18)
# event: (target shares, rms50 dB, wet, [(id, start, seconds, fade in, fade out), ...])
EVENTS = {
    "lidopen": (METAL, -24, .10, [(460574, 10.06, .38, .002, .20), (264867, .235, .42, .002, .22), (838151, .155, .42, .002, .22), (403589, .555, .45, .002, .25),
                                  (759500, .73, .45, .002, .25), (330995, .17, .35, .002, .18)]),
    "lidclose": (METAL, -23, .10, [(460574, 11.13, .42, .002, .24), (264867, 2.455, .45, .002, .25), (838151, 1.13, .48, .002, .26), (403589, 4.55, .55, .002, .28),
                                   (330995, 3.46, .34, .002, .18), (319805, 0, .16, .001, .08)]),
    "zwheel": (METAL, -26, .07, [(460574, 22.87, .22, .003, .10), (403589, 2.18, .24, .003, .12), (330995, 1.205, .22, .003, .10), (264867, .855, .24, .004, .12),
                                 (134963, 10.02, .26, .003, .14), (700883, .82, .28, .004, .14)]),
    "wheel": (PLASTIC, -26, .07, [(819587, .735, .22, .003, .10), (819587, 11.715, .20, .003, .10), (827024, .055, .20, .003, .10), (827023, .04, .20, .003, .10),
                                  (708546, .235, .26, .003, .12), (786127, .06, .26, .004, .10), (171704, .17, .20, .003, .10)]),
    "ignite": (GAS, -30, .06, [(171704, .225, .34, .02, .22), (463993, .60, .26, .02, .18), (708546, .30, .30, .02, .18), (460574, 26.12, .30, .015, .18),
                               (264867, .90, .40, .03, .25), (434538, .40, .42, .03, .26)]),
    "capopen": (METAL, -27, .09, [(467206, .15, .34, .003, .18), (467206, 3.23, .30, .003, .16), (838151, .155, .36, .002, .20), (403589, 2.18, .30, .003, .16)]),
    "capclose": (METAL, -26, .09, [(467206, 1.40, .36, .003, .20), (467206, 4.68, .34, .003, .18), (185903, 0, .24, .002, .14), (330995, 3.46, .34, .002, .18)]),
    "handle": (PLASTIC, -36, .06, [(708546, 2.53, .22, .01, .12), (708546, 4.98, .22, .01, .12), (656036, 5.50, .24, .01, .12), (819587, 2.98, .28, .01, .14)]),
    "draw": (DRAW, -30, .04, [(837240, 3.98, 1.0, .25, .35), (682100, .35, 1.7, .30, .55), (787406, .20, 1.7, .30, .60), (268963, .10, 1.55, .30, .55),
                              (790482, .62, 1.30, .25, .40), (383764, 1.72, 1.6, .30, .50), (218082, 1.38, 1.2, .25, .45)]),
    "exhale": (EXHALE, -30, .06, [(837240, .95, 1.40, .20, .65), (837240, 6.72, 1.45, .20, .65), (837240, 23.75, 1.45, .22, .65), (513854, 6.75, 1.25, .18, .60),
                                  (795416, .50, 1.05, .16, .50), (722717, 1.0, 1.8, .30, .80)]),
    "catch": (DRAW, -34, .04, [(787406, .36, .60, .12, .40), (218082, 5.05, .60, .12, .38), (434538, .55, .55, .10, .35), (237402, .25, .70, .15, .45)]),
    "release": (PLASTIC, -38, .05, [(656036, .59, .10, .002, .05), (656036, .775, .10, .002, .05)]),
    "matchstrike": (MATCH, -24, .08, [(522166, .0, 1.5, .01, .7), (382653, 7.20, 1.4, .01, .7), (462111, 0, 1.6, .01, .8), (437548, 5.42, 1.1, .01, .5)]),
    "matchbox": (PAPER, -32, .05, [(386771, .0, .9, .02, .3), (386771, 1.2, .9, .02, .3), (382653, 1.48, .35, .02, .15)]),
}
# the cigarette pack (2026-12-01): pack.py SOUND_SLAP (the taps; the mouth start's first is played softer), SOUND_OPEN, SOUND_CLOSE.
# Card and cellophane, not metal. Only on the page when asked for: master.py SOURCES CURRENT OUT packtap,packopen,packclose
CARD = (6, 42, 38, 14)
PACK_EVENTS = {
    "packtap": (CARD, -26, .05, [(383857, 2.06, .30, .002, .16), (383857, 2.77, .30, .002, .16), (383857, 3.85, .30, .002, .16), (383857, 4.54, .30, .002, .16),
                                 (383857, 6.47, .30, .002, .16), (383857, 6.81, .30, .002, .16), (364932, .01, .28, .002, .15), (364932, 2.42, .28, .002, .15),
                                 (716591, .89, .26, .002, .14), (716591, 2.98, .26, .002, .14), (658608, 7.25, .26, .002, .14)]),
    "packopen": (PAPER, -32, .05, [(383857, 12.26, .50, .01, .22), (383857, 13.28, .55, .005, .25), (125376, .32, .45, .01, .20), (320246, .72, .40, .01, .20),
                                   (550844, .80, .40, .01, .20), (550844, 3.13, .45, .01, .22), (495914, 1.04, .45, .01, .22), (495914, 6.30, .55, .01, .25),
                                   (135014, .24, .20, .005, .08)]),
    "packclose": (PAPER, -30, .05, [(495914, 5.86, .30, .003, .15), (495914, 11.37, .32, .003, .16), (495914, 13.03, .32, .003, .16), (495914, 17.09, .30, .003, .15),
                                    (135014, .34, .07, .002, .03), (383857, 13.58, .35, .003, .16), (550844, 5.76, .30, .003, .15), (550844, 9.42, .30, .003, .15),
                                    (170773, 1.30, .32, .003, .16)]),
    # the empty pack crumpled in the fist (2026-12-03): master.py SOURCES CURRENT OUT packcrush
    "packcrush": (CARD, -27, .05, [(840238, .10, .60, .003, .28), (330242, .70, .55, .003, .25), (563736, .0, .54, .005, .20), (334215, .62, .60, .01, .25),
                                   (334215, 2.52, .60, .01, .25), (82562, .04, .62, .01, .28), (151231, .66, .60, .01, .25), (270364, .60, .62, .01, .25),
                                   (270364, 1.28, .60, .01, .25), (367682, .44, .62, .01, .25), (367682, 1.06, .60, .01, .25), (508598, .0, .54, .005, .20),
                                   (334201, .04, .55, .01, .22), (345569, 30.58, .60, .01, .25), (345569, 20.96, .60, .01, .25), (235617, 2.16, .62, .01, .25)]),
}
EVENTS.update(PACK_EVENTS)
src, cur, out = sys.argv[1:4]
ONLY = sys.argv[4].split(",") if len(sys.argv) > 4 else [e for e in EVENTS if e not in PACK_EVENTS]
EVENTS = {k: v for k, v in EVENTS.items() if k in ONLY}
os.makedirs(out, exist_ok=True)
rng = np.random.default_rng(7)
_cache = {}


def load(i):
    if i not in _cache:
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(src, f"{i}.mp3"), "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"],
                             capture_output=True, check=True).stdout
        _cache[i] = np.frombuffer(raw, np.int16) / 32768.0
    return _cache[i]


def denoise(x, noise):
    """Spectral subtraction against the recording's own quietest stretch (never below -14 dB: no watery gaps)."""
    n, hop = 1024, 256
    win = np.hanning(n)
    pad = np.concatenate([np.zeros(n), x, np.zeros(n)])
    frames = np.array([np.fft.rfft(pad[i:i + n] * win) for i in range(0, len(pad) - n, hop)])
    nf = np.array([np.abs(np.fft.rfft(noise[i:i + n] * win)) ** 2 for i in range(0, max(1, len(noise) - n), hop)]).mean(0)
    p = np.abs(frames) ** 2
    g = np.clip(1.0 - 1.6 * nf / (gaussian_filter1d(p, 2, axis=0) + 1e-12), 0.2, 1.0)
    y, w = np.zeros(len(pad)), np.zeros(len(pad))
    for k, i in enumerate(range(0, len(pad) - n, hop)):
        y[i:i + n] += np.fft.irfft(frames[k] * g[k]) * win
        w[i:i + n] += win ** 2
    return (y / np.maximum(w, 1e-3))[n:n + len(x)]


def quiet(x):
    n = int(.12 * SR)
    if len(x) < 4 * n:
        return None
    e = [(float((x[i:i + n] ** 2).mean()), i) for i in range(0, len(x) - n, n // 2)]
    e = [v for v in e if v[0] > 1e-10]
    return x[min(e)[1]:min(e)[1] + n] if e else None


def shares(x):
    S = np.abs(np.fft.rfft(x)) ** 2
    f = np.fft.rfftfreq(len(x), 1 / SR)
    b = np.array([S[(f >= a) & (f < c)].sum() for a, c in ((0, 400), (400, 2000), (2000, 6000), (6000, 3e4))])
    return 100 * b / (b.sum() + 1e-12)


def toward(x, target):
    """Broad EQ toward the target band shares, at most +-9 dB, smooth between the bands."""
    s = shares(x)
    g = np.clip(10 * np.log10((np.array(target) + .5) / (s + .5)), -12, 9) * .8
    f = np.fft.rfftfreq(len(x), 1 / SR)
    curve = np.interp(np.log10(np.maximum(f, 20)), np.log10([150, 900, 3500, 9000]), g)
    return np.fft.irfft(np.fft.rfft(x) * 10 ** (curve / 20), len(x))


def room(n=.22):
    t = np.arange(int(n * SR)) / SR
    ir = rng.normal(size=len(t)) * np.exp(-t / .045)
    ir[:int(.004 * SR)] = 0
    ir = sosfiltfilt(butter(2, [250, 5200], "bp", fs=SR, output="sos"), ir)
    return ir / np.sqrt((ir ** 2).sum())


ROOM = room()


def master(ev, take):
    target, db, wet, _ = EVENTS[ev]
    i, at, n, fi, fo = take
    full = load(i)
    q = quiet(full)
    x = full[int(at * SR):int((at + n) * SR)].copy()
    if q is not None:
        x = denoise(x, q)
    x = sosfiltfilt(butter(2, 90, "hp", fs=SR, output="sos"), x)
    x = toward(toward(x, target), target)
    a, b = int(fi * SR), min(len(x) - 1, int(fo * SR))
    x[:a] *= np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    x[-b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    if ev in ("draw", "exhale", "catch"):
        x = np.concatenate([x, np.zeros(int(.12 * SR))])
    else:
        x = np.concatenate([x, np.zeros(int(.20 * SR))])
    r = fftconvolve(x, ROOM)[:len(x)]
    x = x + r * wet * np.sqrt((x ** 2).sum() / ((r ** 2).sum() + 1e-12)) * 3
    k = int(.04 * SR)
    x[-k:] *= np.cos(np.linspace(0, np.pi / 2, k)) ** 2
    w = int(.05 * SR)
    x *= 10 ** (db / 20) / np.sqrt(np.convolve(x * x, np.ones(w) / w, "same").max())
    lim = 10 ** ((db + 17) / 20)                        # a needle of a transient is softened, the rest left alone
    return np.where(np.abs(x) > lim * .6, np.sign(x) * (lim * .6 + lim * .4 * np.tanh((np.abs(x) - lim * .6) / (lim * .4))), x)


def b64(x):
    f = io.BytesIO()
    wavfile.write(f, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
    return "data:audio/wav;base64," + base64.b64encode(f.getvalue()).decode()


made, report = {}, []
for ev, (target, db, wet, takes) in EVENTS.items():
    made[ev] = []
    for j, t in enumerate(takes):
        if not os.path.exists(os.path.join(src, f"{t[0]}.mp3")):
            continue
        x = master(ev, t)
        name = f"{ev}_{chr(65 + j)}"
        wavfile.write(os.path.join(out, name + ".wav"), SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        made[ev].append((chr(65 + j), x, t[0]))
        report.append((name, "/".join("%d" % v for v in shares(x)), "want " + "/".join(map(str, target)), "%.2fs" % (len(x) / SR)))
for row in report:
    print("%-14s %-14s %-18s %s" % row)
now = {}
for f in sorted(os.listdir(cur)):
    if f.endswith("_1.wav"):
        sr, x = wavfile.read(os.path.join(cur, f))
        x = x / 32768.0
        now[f[:-6]] = np.interp(np.arange(0, len(x), sr / SR), np.arange(len(x)), x)


def line(parts, length):
    y = np.zeros(int(length * SR))
    for at, x, g in parts:
        i = int(at * SR)
        n = min(len(x), len(y) - i)
        y[i:i + n] += x[:n] * g
    return y


def pick(ev, j):
    c = made.get(ev) or [(None, np.zeros(1), 0)]
    return c[min(j, len(c) - 1)][1]


seq = {}
PACK = any(e in PACK_EVENTS for e in EVENTS if e != "packcrush")
for j, nm in enumerate(("Set 1", "Set 2", "Set 3") if PACK else ()):
    # pack.py's event times: the mouth start (M_OPEN0 + .04, M_TAP1, M_TAP2, M_SHUT - .02) and the pull (T_GRIP + .08, T_SLAP, T_SHUT - .02)
    seq[f"To the mouth, {nm}"] = line([(1.02, pick("packopen", j), 1), (1.97, pick("packtap", j), .6), (2.44, pick("packtap", j + 1), 1),
                                       (4.56, pick("packclose", j), 1)], 5.4)
    seq[f"The pull, {nm}"] = line([(1.08, pick("packopen", j), 1), (2.30, pick("packtap", j), 1), (5.64, pick("packclose", j), 1)], 6.4)
    seq[f"Both taps only, {nm}"] = line([(.3, pick("packtap", j), .6), (.77, pick("packtap", j + 1), 1)], 1.6)
for j, nm in enumerate(("Set 1", "Set 2", "Set 3") if not PACK and list(EVENTS) != ["packcrush"] else ()):
    seq[f"Zibbo light-up, {nm}"] = line([(.7, pick("handle", j), 1), (1.13, pick("lidopen", j), 1), (1.50, pick("zwheel", j), 1), (1.55, pick("ignite", j), 1),
                                         (3.1, pick("catch", j), 1), (3.15, pick("draw", j), .8), (4.0, pick("lidclose", j), 1), (5.2, pick("exhale", j), 1)], 7)
    seq[f"Disposable, two strikes, {nm}"] = line([(.9, pick("handle", j), 1), (1.42, pick("wheel", j), 1), (2.32, pick("wheel", j + 1), 1), (2.36, pick("ignite", j), 1),
                                                  (3.06, pick("catch", j), 1), (3.1, pick("draw", j), .8), (5.4, pick("exhale", j), 1)], 7)
    seq[f"A drag, {nm}"] = line([(.3, pick("draw", j), 1), (2.6, pick("exhale", j), 1)], 4.6)
LABEL = dict(release="Gas lever released", lidopen="Zibbo lid opens", lidclose="Zibbo lid shuts", zwheel="Zibbo / SurvL wheel (also the failed flick)", wheel="Disposable wheel (also the failed flick)",
             ignite="Flame catches", capopen="SurvL cap opens", capclose="SurvL cap shuts", handle="Lighter handled", draw="Inhale", exhale="Exhale", catch="Tobacco catches",
             matchstrike="Match strike (debug only)", matchbox="Matchbox (debug only)",
             packtap="Pack tapped on the hand (the mouth start plays the first one softer)", packopen="Pack lid flipped open", packclose="Pack lid shut", packcrush="Empty pack crumpled in the fist")
h = ['<!doctype html><meta charset="utf-8"><title>Smoker sounds</title><style>body{background:#16181a;color:#ddd;font:15px/1.5 Segoe UI,sans-serif;max-width:980px;margin:24px auto;padding:0 16px}'
     'h2{font-size:17px;margin:26px 0 6px}.r{display:flex;flex-wrap:wrap;gap:8px}button{background:#2a2e32;color:#eee;border:1px solid #3c4248;border-radius:5px;padding:7px 12px;font:inherit;cursor:pointer}'
     'button:hover{background:#363c42}.c{display:flex;align-items:center;gap:6px;border:1px solid #2e3338;border-radius:6px;padding:4px 8px}.c.on{border-color:#d9a441;background:#2b2619}'
     'textarea{width:100%;height:120px;background:#0f1112;color:#ddd;border:1px solid #3c4248;font:13px Consolas,monospace;padding:8px;box-sizing:border-box}input[type=range]{width:220px;vertical-align:middle}small{color:#999}</style>'
     '<h1 style="font-size:22px">Smoker sounds: pick by ear</h1><p>Play each one. Tick every take you like (more than one is good: they alternate in game). '
     '"Now" is what is installed. "None" if nothing fits. Then press Copy and paste the result to Claude.</p>'
     '<p>Volume <input type=range id=v min=0 max=1 step=.02 value=.6> <small>one knob for all; the balance between them is as it would be in game</small></p>'
     '<h2>Whole sequences first</h2><div class=r>']
sounds = {}
for k, x in seq.items():
    sid = "s" + str(len(sounds))
    sounds[sid] = b64(x)
    h.append(f'<button onclick="play(\'{sid}\')">&#9654; {k}</button>')
h.append("</div>")
for ev in EVENTS:
    if not made[ev]:
        continue
    h.append(f"<h2>{LABEL[ev]}</h2><div class=r>")
    if ev in now:
        sid = "s" + str(len(sounds))
        sounds[sid] = b64(now[ev] * 10 ** (EVENTS[ev][1] / 20) / (np.sqrt(np.convolve(now[ev] ** 2, np.ones(2205) / 2205, "same").max()) + 1e-9))
        h.append(f'<div class=c><button onclick="play(\'{sid}\')">&#9654; now</button><input type=checkbox data-e="{ev}" data-t="now"></div>')
    for letter, x, i in made[ev]:
        sid = "s" + str(len(sounds))
        sounds[sid] = b64(x)
        h.append(f'<div class=c><button onclick="play(\'{sid}\')">&#9654; {letter}</button><input type=checkbox data-e="{ev}" data-t="{letter}"></div>')
    h.append(f'<div class=c>none<input type=checkbox data-e="{ev}" data-t="none"></div></div>')
h.append('<h2>Notes for Claude</h2><textarea id=n placeholder="Anything: too sharp, too long, breathier, quieter..."></textarea><p><button onclick="copy()">Copy my picks</button> <small id=m></small></p><textarea id=o readonly></textarea>')
h.append("<script>const S=" + json.dumps(sounds) + """;let a=null;
function play(i){if(a){a.pause()}a=new Audio(S[i]);a.volume=+document.getElementById('v').value;a.play()}
document.querySelectorAll('input[type=checkbox]').forEach(c=>c.onchange=()=>{c.parentElement.classList.toggle('on',c.checked)});
function copy(){const r={};document.querySelectorAll('input[type=checkbox]:checked').forEach(c=>(r[c.dataset.e]=r[c.dataset.e]||[]).push(c.dataset.t));
const t=Object.keys(r).map(k=>k+': '+r[k].join(', ')).join('\\n')+'\\nnotes: '+document.getElementById('n').value;
const o=document.getElementById('o');o.value=t;o.select();document.execCommand('copy');document.getElementById('m').textContent='copied'}
</script>""")
open(os.path.join(out, "sounds.html"), "w", encoding="utf-8").write("\n".join(h))
print(os.path.getsize(os.path.join(out, "sounds.html")) // 1024, "KB page")
