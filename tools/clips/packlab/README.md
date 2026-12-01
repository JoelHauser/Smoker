# Pack startup lab

The scripts the poses in `../pack_poses.json` came from (2026-11-30, work laptop). They are working scripts, kept so the numbers
can be refitted: paths are hard-coded (`C:/Users/jhouser/...`, SPT in `C:/HUH`), and they share one Python session's names.
None of this is needed to build: `pack.py` reads only `pack_poses.json`.

To use: copy the folder to `.work/packlab`, fix the paths (`SPT`, `ART`, `D_`, `ROOT`), run `lab.py` (a few minutes; it writes
`ready.txt`), then put a script at `cmd.tmp` and rename it to `cmd.py` (a rename: a half-written file gets run). Output: `out.txt`.

- `hold_fit.py`, `poses2.py` the hold, the first stills. `keys.py`, `save.py` the lid grip at 0..85 deg.
- `poses3.py` the hold with the base clear, the takes. Run it (after `hold_fit`'s names exist) to get the names later scripts use.
- `palm4.py`, `lean.py`, `savelean.py` the clap. `retake.py` the pinch's take with the left hand turned to it.
- `motion.py` every frame checked + a contact sheet (set `TAG`, `GRIPS_`). `gif.py` moving GIFs, seams, golden.

Traps met here: `motion.py` once overwrote the lab's `Q` (fits against a pack that wasn't there); point-to-point distance does not
see one hand inside another (use `style.hands_overlap`); the flex/sideways/twist check passes a folded hand (use `wrist_bend`).

## pass9 (2026-11-30 night, home PC: the continuity pass)

Same session (`lab.py`, paths in it pointed at H:/SPT4.1.X and .work/art_flap2). Run in order, each needs the names the ones before left:
`w1`..`w4` the first shield fits; `y1`..`y4`, `z1`, `z3` the shield from Joel's photo (with the hard wrist limits); `z4`, `z5` write and check it
in shield.py. `p1` the thumb on the lid, `p2`..`p4` the new pack start's stills, `p5` the hand under the pack at the mouth (in progress) and the
fillers drawn as the real cigarette. `audit.py BUNDLE [clips]` measures every light-up's motion straight from a bundle.

## reach (2026-12-01, work laptop: the right hand after the pack, the bump)

Same session (`lab.py`, paths pointed at C:/HUH and .work/reach). `trace.py BUNDLE` measures the palm against the cigarette from a bundle;
`full.py` draws the whole starts as GIFs; `chk.py` checks joins, contact and clearance (set GRIPS_ and WHAT first).
