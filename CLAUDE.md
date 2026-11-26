# Smoker (first-person smoking for SPT 4.1 / EFT 0.16.9)

Repo: JoelHauser/Smoker (git remote `smoker`). Work on `fp-animation-polish`; push it to `smoker` `main`
(`git push smoker fp-animation-polish:main`), only when Joel asks. Commit as joel.hauser@gmail.com.

## Current state (2026-11-26 evening; read this first: pick up exactly here)

Installed in H:\SPT4.1.X: still the 150e0a0-era build (renamed to Smoker). NOTHING below is installed yet. Joel wants
to install and test as soon as the open checks pass. Working on Joel's 2026-11-26 brief (HANDOFF.md top) plus his
matchbox-reach brief of the same day (pasted in chat: the right hand's approach 1.39-1.69 s showed a broad open palm
across the foreground with a folded wrist; build a purposeful thumb/index reach with the forearm doing the travel,
check the strike rotation 2.62-2.84 s, keep the box readable, verify on glove meshes, previews 1.39-2.84 s).

MEMORY RULE (Joel): Task Manager memory never above 80%. Every heavy process (author.py, gameart.py, smokeview.py,
any inline script that loads meshes) goes through `python -I H:/SPTMods/_runcap/run.py --log FILE -- <program ...>`:
a Windows job object with a hard commit ceiling (default 4 GB), 5 slots, start only with room, a watchdog at 79%. It
refuses shells (`bash -c`) and rewrites `python` to the real interpreter (the Store alias escaped the job once).
An author.py check peaks ~1.1 GB. No helper agents for heavy work (one ran an unlaunched inline script to 74 GB).

Done and verified offline (committed with this note):
1. Hunting matches (brief 1): the game's card backing is one slab, so the match went through it. gameart.tear_seal
   rebuilds the backing with the slot match's seal torn on three sides: a printed paper Flap part (UVs fitted to the
   print, ragged edge). HUNT_HINGE=inner (default, hinge on the slot's inner edge, opens toward the card's middle;
   outer had the open flap in the right middle finger at the pick, 11 mm, 1.4-1.9 s). Style_tools.hunt_pop: pushed
   1.5 mm through, then the tail levers out about the head end (10 deg, tail 11 mm proud), over 0.32 s (HUNT_POP);
   Slot.tx/ty/rz + Flap.rx keyed every frame, the flap's angle the least that clears every match vertex, held while
   the match is there, settling to HUNT_FLAP_REST 100 deg after the draw. Match never in the card (contact 0.0 mm).
   Fixed: the card/held match swap at the pick jumped 4.3 mm (tail from the vertex mean; now gameart HuntSlotTail).
   Strike stops 4 mm short of the slot. Client: Rig.Flap (optional part), SetFlap (AngleAxis right), SetSlot(rz),
   SmokeEvents applies Slot.rz and Flap.rx.
2. Match pinch (brief 7): fit_match_grip (called from author.py once the probe exists) fits the grip on the glove
   meshes: shaft between the thumb and index pads, 30 deg across the index, tail 10 mm past the pads (the regrip
   pivots at grip z 10 mm, both in timeline.match_offset and ToolTimeline.MatchOffset), grip y = the pinch line.
   Match-in-finger frames: hunt 27 -> 0, matchbox 24 -> 2.
3. Matchbox pick grip: the strike grip turned PICK_TURN about the pinch line, searched (pick_turn, chosen 120-150);
   tl.grip2 sign = -turn/180 (the client's halfway formula works for any turn; no client change). The old 180 turn
   twisted the forearm 145-180 deg (the "broad palm").
4. Raised elbow (R_HINTS_HIGH, R_HIGH=1): matchbox pick keys flex 78-88 -> 54-60 deg, fold 50-61 -> 31-40, twist ->
   41-51 (free solve fold 107 -> 42: the low elbows were the limit). Fold cost BEND_W/BEND_FREE (wrist_bend past 35
   deg), approach keys solved per key from the lips release (loose pinch curls, SIGHT_W keeps the tray end and the
   left thumb in view), two blended keys 1.14-1.28 s (the raised reach flipped rotation curves, |q| 0.79 at 1.22 s).
   The hunt uses the same approach scheme now.
5. Golden framing (brief 3): golden.py AIM_Y band, show/read raised (FOV 65: show 0.76 -> 0.67, read 0.82 -> 0.63
   of the screen; FOV 50 read 0.95 -> 0.70), read held 1.3 clip s, GoldStampU 0.055 (all six light-ups agree),
   LENGTH +0.55 (Ignition.GoldenExtraSeconds follows). Measurement scripts: H:\SPTMods\_smoker_golden\.work\golden_framing.
6. Smoke (brief 4): SmokeSim.cs (plain C#, shared by the game and tools/art `smoke` scenes): decaying jet, buoyancy,
   divergence-free turbulence, spreading not fading, nothing parented. tools/art/smokeview.py renders scenes (REC 13
   must match SmokeScenes.Dump; it now refuses a mismatch). Offline: the tip ribbon breaks into curls as wanted; the
   exhale may be too faint/small (the "puff" nearly invisible): judge in game. 12 tests pass.
7. Diagnostics (brief 6): the jump line logs both palm positions and whether each was on screen; the flame line also
   logs the closest the flame came while lit. The ~2 cm match flame offset is the designed tip-in-upper-flame
   (straight down along body-up); the ~40 cm frame-0 jump is very likely the off-screen weapon->entry swap
   (continuity check lists it "off screen, swap"). Need one in-game light-up with diagnostics on to confirm.
8. preview.render depth is perspective-correct now (big faces were drawn behind things under them).

Open, in order (logs in .work; art with the inner flap: .work/art_flap2):
a. Checks running at handoff: .work/r3/m1.log (matchbox, defaults), .work/r3/m2.log (matchbox, STRIKE_CLEAR=0.045),
   .work/r3/h2.log (hunt, inner flap, --art .work/art_flap2). Each ends with "EXIT n"; read the reports
   ('right wrist by key', 'approach', 'pick turn', 'hands overlap mm', 'hunt pop', the clipping lines). The matchbox
   strike crowds the left fingers 11-16 mm at 2.62-2.83 s in every fold variant (pre-existing); m2 tests more
   clearance. If m1/m2 still refuse on a sign flip, find the "between keys" 'at' time and add a blended key there.
   Hunt (outer flap) left: right index tip 4.7 mm in the card 1.4-1.9 s.
b. Choose the matchbox variant (STRIKE_CLEAR default in style_tools if m2 wins), then regenerate the client part file
   with the inner flap: run.py -- python -I tools/art/gameart.py --spt H:/SPT4.1.X --art .work/art_flap2 --bin
   src/Smoker.Client/Generated/toolparts.bin (the committed build tree has the OUTER-flap part file in Generated:
   regenerate it; old one at .work/toolparts.before-flap.bin).
c. Full bundle build through run.py: python -I -u tools/clips/author.py --spt H:/SPT4.1.X --art .work/art_flap2
   (writes unity/Build/smoker.bundle; it refuses on sign flips: the golden copies of tool clips included).
d. Install (Joel asked): tasklist for EscapeFromTarkov first; back up the installed BepInEx/plugins/Smoker DLL +
   bundle to the scratchpad; dotnet build src/Smoker.Client/Smoker.Client.csproj -c Release -p:SptRoot=H:/SPT4.1.X
   (deploys); hash-check installed vs built. Then Joel tests: hunt pop + flap, both pinches, matchbox reach,
   golden framing, smoke, and one light-up with F12 Animation diagnostics on (jump/flame lines).
e. Previews Joel asked for: first-person + side, 1.39-2.84 s, before/after (before sheets: .work/hunt26/before).
f. Clean-up: the `if True:` approach block in style_tools.start_match (always on now); remove worktrees
   H:\SPTMods\_smoker_golden and _smoker_smoke (merged) with git worktree remove (branches wip/golden-framing,
   wip/smoke are local only).

The matchbox and hunt designs in `style_tools.py` are the ones Joel chose (see the comment at its top); the rejected
experiments were removed in the 2026-11-26 cleanup and are in git history before it.

Settled, don't redo: Zibbo ring/little fingers stay curled under the case (lowering the lighter to reach them put the
left wrist past comfort 112-116 frames); the deeper-V cigarette grip. Don't change without asking: the cigarette's
place in the lips. Joel's sharper SPT logo was only pasted inline: ask him to save it in the repo to use its pixels.

Solver notes: `Style.wrist_bend` (forearm vs fingers) catches folded hands the flex/dev/twist split misses;
`tool_point` returns CAMERA-frame points (don't `to_cam` them again); `hands_overlap` caps at `max_d` (0.03): an
overlap reported at the cap is deeper. Joel offered Blender (H:\Tools\blender-4.5\blender-4.5.10-windows-x64\blender.exe)
for hand-posed key poses if the solver keeps fighting. Speed: run single-clip checks in parallel
(`--check --only <clip>` per process; 20 threads, each run uses ~1); before a full build, run the four tool checks in
parallel to fill `.work/art/fitcache`. A full build is `python -I -u tools/clips/author.py --spt H:/SPT4.1.X
--art .work/art` (~15 min). `--check --dump FILE.npz` saves every built curve: compare two dumps to prove a refactor
changed nothing.

Working with Joel: he tests every build in game and reports with screenshots; the game is the judge, offline checks
only prove timing, continuity and geometry. Say what's going on in short plain updates; build and check offline, then
install when he says "install" or asks for it (back up the installed pair to the scratchpad first, verify hashes
after). EFT locks the DLL while running: check `tasklist` before installing. Intermediate builds use
`-p:DeployToSpt=false` (the default build installs). Commit and push only when he asks.

## Build, install, author

- Client + install: `dotnet build src/Smoker.Client/Smoker.Client.csproj -c Release -p:SptRoot=H:/SPT4.1.X`
  builds and copies the DLL and `unity/Build/smoker.bundle` into the SPT plugins folder. Back the installed
  pair up first; EFT must be restarted to load a new build. (On the work laptop the SPT install is `C:/HUH`.)
- Clips: `dotnet run -c Release --project tools/art -- ART` first (it writes `tools.json`, the ignition tools'
  geometry from `ToolArt.cs`, and the OBJs previews draw), then
  `python -I tools/clips/author.py --spt H:/SPT4.1.X --art ART [--check] [--preview DIR]` rebuilds the bundle from
  `unity/Source/smoker.base.bundle`. Poses and timing live in `tools/clips/style_classic.py` (cigarette, lighter,
  smoking styles, discards) and `style_tools.py` (Zibbo, SurvL, matches, hunting matches); the bundle is
  only ever written by this script. Its `tools:` line reports any key past a comfortable wrist (`extreme keys`). Read its output: wrist ranges, motion, the `between keys` line (every curve
  evaluated as the game does between keys; it refuses to write if any rotation passes |q| < 0.9), the `shield`
  fit, and the `continuity` lines (every clip boundary the game or SmokeEvents crosses; keep the worst at a
  fraction of a cm and the opposite-sign count at 0). `--preview DIR` renders contact sheets from the game
  camera with the real hands mesh: look at them for any pose change.
- Art: `dotnet run -c Release --project tools/art -- OUT` then `python -I tools/art/view.py OUT` renders
  `CigaretteArt.cs` (textures, meshes) with Unity's winding rule, so a mis-wound face shows as a hole.
- Ignition tools from the game's own models: after the art step, `python -I tools/art/gameart.py --spt C:/HUH --art ART
  --bin src/Smoker.Client/Generated/toolparts.bin` cuts the Zibbo (lid, wheel), SurvL (flip cap, bail), matchbox
  (tray) and hunting card (one match) into parts with the game's UVs, merges their geometry into `tools.json` (the
  clips need it) and writes the part file the client embeds. The game's meshes aren't CPU-readable at runtime, so the
  geometry ships in the DLL; materials never do (`CigaretteVisuals.PreloadTools` takes the item prefabs' own). The
  part file is game geometry: gitignored, build it locally. Without it the tools fall back to the procedural models.
- Tool clips are fitted on the glove meshes, not the bones (`grasp.py`): the skin is 10-15 mm off a finger's bone line
  and varies by up to ~4.5 mm between tops (`handsurvey.py` measured all 76 hands meshes). Fit against
  `handset.FIT` (the thickest: no top may clip), check `handset.THIN` for the gap it leaves.
- Checks: `author.py ... --check --contact [--only CLIP]` measures clipping every frame (tool in hand, hand in tool,
  hands, cigarette, match) on several hands meshes; `--closeups DIR` writes contact sheets (penetration in red) and
  GIFs. `tools/clips/flamesheet.py DIR` renders the flames (`flame.py` mirrors `FlameFx.cs`: change both together).
- Build without installing: add `-p:DeployToSpt=false` (the default build copies into the SPT plugins folder).

Offline checks prove timing, continuity and geometry, not looks. The game is the judge: with F12
"Animation diagnostics" on, the `Smoker:` lines in `BepInEx/LogOutput.log` report every segment choice,
discard start (with its reason and the time left), cancel, release velocity, and any palm jump over 4 cm.

## The game's controller (item_food_snacker_beef, hands layer)

| From | To | When | Blend |
|---|---|---|---|
| OUT TO USE (light-up) | USE | 100% | none |
| USE (smoking) | USE 1 (discard) | 90%, Active | 10% of USE (2.6 s of our 41 s clip) |
| USE | ABORT 1 | 100%, not Active | none |
| USE 1 | ABORT 2 | 94%, not Active | 0.25 s |

ABORT 0/1/2 play abort_1/_2/_3 (`smoker_lower`, `smoker_lower`, `smoker_abort`). The game's own
transitions wash out the discard and hard-cut on a cancel, so `SmokeEvents` drives the ending itself:
crossfade into `Hands.USE 1` when the time left equals the discard's lead (use ends at 88% of it), and into
ABORT 0/1 when `Active` drops early. Every real segment stays below 90% of the smoking clip (the `pad`).

## Runtime rules learned the hard way

- Unity evaluates a clip's rotation curve one component at a time between keys: two keys of opposite sign
  (q, -q) pass through ~0 and the bone spins for the frames in between. This was the right hand's "snap toward
  the screen" (24 flips on the right palm/IK marker/carrier in the smoking clip). `build.hemispheres` keeps every
  curve on one sign, frame 0 agreeing with the smoking clip's frame 0; the key-only checks could not see it.
- Brands come from the pack template, the ignition tool from the first `Packs.LighterIds` entry carried
  (`Ignition.cs`); both are derived, so Fika clients agree. Tool clips (`smoker_start_zibbo/_surv/_match/_hunt`)
  carry a `SmokerTimeline` event (`timeline.py` writes it, `ToolTimeline.cs` reads it from the clip) that poses
  the tool's parts (lid, cap, tray) and the match (on the right IK marker at the timeline's grip). Moving parts are
  procedural meshes (`ToolArt.cs`): the game's lighter and matchbox models are single static meshes.
- The snack's own clips bind arms with Euler curves composed X, then Y, then Z (q = qz*qy*qx, verified palm on
  marker to 0.01 cm); Unity's documented ZXY order is off by 58 cm. Their collarbones equal Smoker's (rest).
- The segment table in the `SmokerSegment` event is `name:kind:start:end` (d drag, i busy idle, q quiet
  idle, h hold, p pad); SmokeEvents and `SmokeCycle` names follow `style_classic`'s DRAGS/IDLES/QUIET.

- Segment jumps use `Animator.Play` at normalized time; segments share one pose, so no blend.
  A fixed-time crossfade lands off by the clip speed (~1.49x) and snaps the hand toward the face.
- The hands prefab is pooled and reused for other items: per-smoke state resets in `BeginSmoke`, sizes come
  from the cigarette template (never the live parts), and cached objects must be rechecked against the
  current lighter/cigarette.
- Effects are cosmetic: wrap their setup so a failure logs and the smoke still plays. A throw in
  `BeginSmoke` once left the snack's animation in place.
- Loaded prefab assets can't take new children: `CigaretteLook.BuildCigarette` dresses an inactive copy.
- Upload procedural textures with `SetPixelData(level 0)` + `Apply(true)`; `LoadRawTextureData` wants the
  whole mip chain.
- Unity emits particles before EFT places the first-person rig; anything tied to the hands (tip smoke)
  is fed from `Application.onBeforeRender`, in world space, unparented.
- Only shaders the bundle ships are safe (Standard with/without `_EMISSION`, legacy particles); additive
  particles come from `Shader.Find` with a fallback.
- Grips: each smoke plays one smoking library, picked per cigarette (`CigaretteVisuals.SmokeClips`: V `smoker_smoke_1`,
  `smoker_smoke_pinch`, `smoker_smoke_cupped`; F12 Force grip). The grip libraries (`style_classic.grip_library`)
  start on the V the light-ups end on: segment kind `g` (grip_in) plays first, kind `o` (grip_out) back to the V just
  before the discard (`SmokeEvents.OutLead` keeps room for it; a cancel skips it). Segment tables are cached per clip.
- Pace (F12 Animation pace): the hands state's speed multiplier comes from an animator float, found by value on the first
  smoke (UseTimeMultiplier is not on the first-person hands' animator) and put back in `EndSmoke`.
- `Mathf.SmoothStep(a, b, t)` eases between a and b; it is not GLSL smoothstep (`FlameFx.Edge` is). Misused, it kept
  every flame vertex's alpha under 0.02: no flame in game. One NaN vertex and Unity drops a whole mesh (`Pow` of a
  float-rounded -8e-8); `FlameFx.Tick` keeps the last good frame. `flame.py` runs in doubles and hides both.
- The game unloads the Raid pools after a raid: game materials cached from item bundles (`ToolLook.GameMaterials`) die
  then; `PreloadTools` drops dead entries and reloads at the next raid start.
- Switching tools on the pooled lighter: `ToolLook.Dress` hides every `Tool_`/`ToolG_` root first (a matchbox once
  stayed visible over the disposable).
- csproj paths with backslashes: an escaped `\t` became a literal tab once and the part file never embedded; the build
  now warns when `Generated/toolparts.bin` is missing and errors clearly on a wrong `SptRoot`.
- Tests: `dotnet test tests/Smoker.Tests -p:SptRoot=H:/SPT4.1.X` (never deploys) checks every flame kind's mesh stays
  finite and each layer visible. It catches the smoothstep misuse; the NaN came from Mono's float rounding with the old
  taper constants and .NET doesn't reproduce it, so the clamp and `Tick`'s finite check are the guards there.
