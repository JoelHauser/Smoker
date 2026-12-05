# Smoker (first-person smoking for SPT 4.1 / EFT 0.16.9)

Repo: JoelHauser/Smoker (git remote `smoker` at home, `origin` on the work laptop). Work on `fp-animation-polish`; push it to `smoker` `main`
(`git push <remote> fp-animation-polish:main`), only when Joel asks. Commit as joel.hauser@gmail.com.

## HOW TO WORK: FASTER, SAME QUALITY (Joel, 2026-12-02: "how can we get this to go faster" / "i dont want to lose quality")

Rules, from now on:
1. Work on what Joel would notice in game: his reports first, then clipping, snapping, floating. Don't chase a number he never complained about
   (2026-12-02: a wrist bend nobody saw cost hours and was undone).
2. Know what a check can't see BEFORE trusting it. Don't call a thing done, unchanged or clear until that exact thing was measured. Contact is both ways:
   depth AND gap, on every glove in the probe. A prop in another prop: measure it against the walls, not only once it is out.
3. After each change the QUICK check (one grip, one lighter, the part touched; minutes). The FULL check once, at the end, before every push, on the final
   code: every grip, every lighter but matches, goldens, both pack starts. Any edit to the clips after it: rerun what the edit touches.
4. Baseline first: take the old code's numbers before editing (a worktree of the last commit), so new and old problems are told apart at once.
5. Never idle beside a long run: start the next item. A run uses a FROZEN copy of the code (a worktree or copy at that state), never the tree being edited
   (the lab reloads pack / packfit on every command). One script at a time per lab: two run.sh waiting overwrite each other's cmd.py / out.txt.
6. Long checks print as they go (flush) and say how far they are. Give Joel an ETA only from a measured run, or say it is a guess.
7. An edit to author.py is run through author.py --check before a push. A second style or lab object in one process: look for state shared through module
   globals or filled in lazily (PINCH and the shield, 2026-12-02).
8. Previews: always with the pack, whole (not cut off mid-move), old | new, and looked at from start to end before Joel sees them.
9. Bundle builds, frame_check: unattended on the home PC where possible (audit.py, frame_check and the game stay the judges). Never from saved clips.
10. Updates to Joel: short, plain, what is done / running / left. No questions he can only answer from the game before he has seen it.

Checks every full pass must include (each one missed something on 2026-12-02):
- thumb / fingers on a part they should touch: deepest and widest gap per glove (reach2/g1.py); the cigarette inside the pack's walls until it is really out;
- every join a clip crosses, the cigarette's roll too (author.py's continuity lines: every light-up's end -> its smoking clip <= 0.5 deg);
- what should NOT have changed: dump and compare, fingers and roll included (dumpsurv_new.py + cmpsurv.py are the pattern).

FASTER-CHECK TOOLS (packlab/reach2; a and c built 2026-12-02, b not started):
a. DONE: split_check.py runs chk_full.py as 9 jobs (grip x lighter group). Proven: all 60 clips equal the serial run. 64 min at 4 jobs, 97 serial, both
   beside a bundle build and frame_check, so neither time is clean. Give it a COPY of the art folder while a build uses the original.
b. NOT STARTED: built light-ups saved and reused by the LAB only, keyed by a hash of every tools/clips source, the ART inputs, the base bundle and the grip /
   lighter / variant: any difference rebuilds. Prove it: a reused clip equals a rebuilt one exactly. Never read by author.py's real builds. (A lab restart
   now re-solves each grip's light-up: ~12 min.)
c. DONE: split_check.py --quick (V grip, disposable): 8 min beside a build.
d. frame_check on all 90 clips: --only "$(cat tools/clips/packlab/reach2/fc_clips.txt)" (its default list is 13 clips and misses the pulls, pinch and cupped);
   then fc_cmp.py OLD NEW. Run the old bundle through it first.
e. memguard.ps1 stops these checks, never the build, at under 5 GB RAM free, 12 GB commit free, or over 20 GB of ours (Joel's limit). Its paths are
   .work/build6: edit them. The stop itself has never fired. frame_check is the hungry one: ~1.2 GB a job.
Measured 2026-12-02 on the work laptop: chk_full 67 min alone, 100 min beside an author.py check; author.py --check with the SurvL ~45 min, 56 beside it.

## PICK UP HERE (2026-12-04 night, home PC): BUILD 14 + CLIENT INSTALLED, NOT RUN IN GAME

INSTALLED ~20:40 (Joel's word, EFT closed, hashes checked): client c9c335d7 (3,711,488 bytes, this commit) + bundle 66add35e (build 14,
83,886,986). Rollback: H:/SPTMods/_backups/smoker-installed-build12-2026-12-04-evening (client 3d066c76 + bundle 6af805a4).
Remote: JoelHauser/Smoker is the `smoker` remote (added again 2026-12-04; `nonsmoking` is an old repo, don't push there).

TWO MISTAKES TONIGHT, both guarded now:
1. `dotnet build src/Smoker.Client -c Release -p:SptRoot=...` DEPLOYS (DeployToSpt defaults true): three compiles put an unreviewed client in
   while Joel was about to play. Compile with -p:DeployToSpt=false. Both csproj now refuse to deploy while EFT or SPT.Server runs.
2. A client built in a git worktree has no src/Smoker.Client/Generated/toolparts.bin (not committed): no game parts, NO PACK IN THE HANDS
   ("no box for the ... pack in the part file"), 3,427,328 bytes. Any build outside this tree: copy Generated/ first; the DLL is ~3.7 MB.

JOEL'S TEST LIST (this install): packs in the hands (stock + custom); ARMED 5-min smoke: no looks in Fontaine patrol / short brace (also
right after leaving; a look cut by entering patrol goes back to the lips), ~1-3 looks in 5 min, the look's wrist, the cigarette 12 deg further
left after lighting, long ash + the left-hand flick (none in patrol: it falls by itself); LOWERED: V thumb along the fingers, the Tap idle when ash
built up; LAST CIGARETTE: the crumple's thumb pressing, little finger not through the palm, all three crush variants. Log lines to read:
"looks blocked: ... (active X, chosen Y, patrol pose w)", "look due but put off", "inspection wrist: worst X deg", "ashing: X mm", "ash tapped off".

CLIENT (this commit, 255 tests):
- PATROL LOOKS: cause in the 17:09 log: "stance PatrolStance" then a look with _weaponStance None. Fontaine 0.1.1's CurrentStanceType is the slot
  heading to / at its pose: patrol held back (aim settling, reload pause, an item) or easing out reads None. StanceMod also reads the chosen stance
  (_inputHandler._chosen) and the pose weights (_stanceState.GetPoseWeight). StanceMod.BlocksLook() is the one test (active, chosen, or shown
  > 0.03 patrol / short stock, or ShowsCigarette false), asked once a frame in ArmedSmoke.Update; used when picking, at the start and every frame
  of a look or ashing (blocked mid-look: Abort put back, never dropped).
- FREQUENCY: InspectPlan (ArmedSchedule.cs), F12 General "Weapon-up inspections (per 5 minutes)" default 2: first >= 35 s, >= 70 s apart, one
  pending at most (blocked: put off 25-50 s, never made up), quiet 8 s after a blocking stance, 4 s after a puff. Test: 1000 smokes of 300 s,
  none with 4+, >= 95% with 1-3. ArmedSchedule.Pick only alternates drags now.
- WRIST: EaseWrist: the elbow solved as the limb IK will (ArmedGrip.ElbowFor), the palm swung toward the forearm past 30 deg, twist kept,
  blended with the look's elbow weight. The cause (a stance moving the arms' root away from where the look was fitted) is a theory.
- ANGLE: F12 "Weapon-up cigarette angle" 12: the lips turn it further left about the filter's 6 mm in the mouth, 0.27 s after the takeover,
  over 0.9 s (the light-up itself can't: the right arm is out of reach past 10 deg, ArmedSide).
- ASH: ~0.85 mm of ash per mm burnt (growth 12.5-16 units; was 1.8-2.7), falls by itself at 10-17 mm, 1.4-2.5 mm stub after a tap, cupped capped
  at 7 mm (lit end in the hand); the ash map mirrors past 9 mm (CigaretteArt.AshMapV; was clamped to one grey band). Dedicated: the Tap idle only
  when CigaretteBurn.AshWantsTap (62% of the break length), then preferred. Armed: ArmedGesture.Ash (out, two wrist flicks, ash off at the first
  tap's bottom), only if BlocksLook allows, 30 s apart; else the passive fall. FallingAsh: 16 live at most.

BUNDLE BUILD 14 (.work/pass16/frozen2 -> build14.log, dump14.npz; worst join 0.41 cm; frame_check vs build 12 on 10 touched clips x 3 gloves:
177 measures, 0 worse, 1 better):
- tools/clips/self_check.py (NEW): a thumb inside its own glove, and fingertips in the palm (frame_check only tests one hand against the other:
  no fit ever checked this). --only / --grep v, per-span times.
- V THUMB (Joel's screenshot): Rthumb2 6.0 mm in the palm through the whole held V. grip_v_thumb.py refit against index..little + palm:
  CIG_CURLS[1] (45, 50, 40), CIG_THUMB_Y -65 (was (70, 50, 40) / -50): along the curled fingers ~1 mm, nothing inside on any glove. Held V now
  1.0 mm, 0 frames; the V light-ups 40-99 frames -> 4-5 (left: 8.8-9.3 s, into the new V rest the thumb crosses the palm, 5.8 mm).
- CRUMPLE: pack.py CRUSH_THUMB: the thumb follows its wall in (held still it ended 5.1 mm off the card): base presses mid-squeeze, the press rolls
  to the tip at the end; reference glove <= 1.3 mm off, thickest <= 2.5 mm in at every 0.025 of crush (.work/pass16/lab/thumbfit.py, final.py).
  LITTLE_KEEP 0.55 (all of CRUSH_FIT put the little tip 5.1-5.9 mm into the palm; littlecap.py). The crumple window is clean.
NOT FIXED (pre-existing, found by self_check; common cause: no fit checks a finger against its own hand: add self_check to close_fingers,
hook_finger, index_wrap, open_keys):
- ZIBBO: middle / ring / little at curl_pattern(1.3) = 102/124/81 through every hold (the search's end: they never meet the case), index
  10/84/63 (straight knuckle), thumb 45/49 on the wheel -> 0/20 in 0.2 s and rigid; tips in the palm 4 frames at 5.0 s. ZIBBO_RAISE test 1.4 /
  0.6 / 0 cm (lab out): the little finger never reaches (13-30 mm), the ring only partly, the resting thumb 4 -> 12-15 mm off the case. Needs a
  new place for the case in the hand (a real regrip), not a parameter. Kept at 1.4. Measured with .work/pass16/zibbo_fingers.py.
- Open light-ups' resting right hand (CIG_OPEN): thumb in the palm 5.7-9.3 s (zibbo_o 56 frames, 5.9 mm).
- Disposable's left ring tip in the palm 5.6-9.1 s (4.2 mm).
- V light-up -> V rest transition (above).
Pack lab: .work/pass15/lab (lab2.py, run.sh; ~12 min to start); tonight's scripts in .work/pass16/lab.

## PICK UP HERE (2026-12-04 ~16:45, home PC): BUILD 12 INSTALLED (client b3e483a7 + bundle 6af805a4), NOT RUN IN GAME

Rollback: _backups/smoker-installed-543acfa4-build11-2026-12-04 (client 543acfa4 + build 11 bundle c6607d18). Uncommitted tree. 252 tests.
Build 12 = build 11 + open (unshielded) light-ups: the disposable's "open" (style_classic.open_keys) and smoker_start_zibbo_o / surv_o
(+pull, 3 grips). Checks: min |q| 0.969, no overreach, worst join 0.41 cm; frame_check (.work/pass15/fc/fc12.txt): the 162 pairs shared with
build 11 identical, start_c open vs its old shielded self 0 worse (33 pairs), the _o clips = their shielded clips' numbers (+0.8 mm "alone" on
the thickest glove, Zibbo), SurvL open <= 3.6 mm. 83.8 MB.
Client b3e483a7 adds F12 General "Toggle smoking mode" (KeyboardShortcut, unbound): flips DefaultMode (the one setting the pack's Use reads;
saved like any setting), once per press (GetKeyDown, 0.25 s debounce), not while typing / in menus (SmokeStart.Playing); shares a key with a
smoke shortcut: more modifiers win. DefaultMode.SettingChanged -> SmokeStart.ModeChanged: the game's notification "Smoking with weapon UP/DOWN"
(F12 or key), "... from the next cigarette" while one is lit: THERE IS NO MID-SMOKE SWITCH between armed and dedicated (a cigarette keeps the
mode it was lit in). Joel's brief asked to use "the existing transition": none exists; building one is open (asked).
SPLIT BUILD (tools/clips/split_build.py; author.py --grips/--emit/--gather): NOT PROVEN, don't use it for a real bundle yet. Proof 1 crashed
(a V-only print in the pinch/cupped workers: fixed); proof 2 was running at the commit (.work/pass15/split2.log -> dump12_split.npz): it must
equal dump12.npz (the one-process build 12) value for value, and its --gather bundle the same SHA256. First run cold: the V worker alone 51 min
vs 70 for the whole serial build (each worker refits the left-hand fits; the fit cache warms after it).
TO TEST IN GAME (Animation diagnostics on, send LogOutput.log): the toggle key (outside / during a smoke, held, F12); Force lighting variant
Open on all three lighters; freelook armed starts; the armed 10 deg mouth angle with no adjustment; no looks in Patrol / Short-Stocking; no V
armed; tactical toggle mid-look; armed discards (the new "closest finger joint" lines); 5 min from the light; no black ash dot; a real pack
smoked to the end (Force cigarettes left back to 0); Zibbo thumb / index; crumple fingers; gold filter end; Catch the Light vs Read and Roll;
start setup timing lines (a first golden / new brand).

## PICK UP HERE (2026-12-04 15:00, home PC): CLIENT 543acfa4 INSTALLED ON BUILD 11; BUILD 12 BUILDING

INSTALLED 15:00: client 543acfa4 (uncommitted tree) + bundle c6607d18 (build 11). Rollback: _backups/smoker-installed-build11-2026-12-04
(client af6f5d9c + same bundle). 252 tests. NOT run in game.
In this client (Joel's second list): freelook-free mouth anchor (FreeLook.Unturned); Adjust gesture removed, ArmedSide Yaw -10; no inspections
in PatrolStance / ShortStock (0.1.1 has no "short brace"); armed never in the V (SessionGrip notV, forced V -> pinch, test); ArmedSchedule
spreads gestures with the smoke's length + looks >= 75 s apart (test); smoke duration default 300 s, counted from the lighting strike
(SmokeDurationPatch: + the chosen clip's last SmokerLighterClick / pace; armed: minus handoff-ignition), range 0-900, a config at the old
default 30 moved once ([Internal] Config version 2); ash black dot = TipMesh's collapsed end ring had zero / sideways normals (test
AshEndTests fails on the old code), now the dome's mean normal. DEBUG MEASURES (Animation diagnostics): "discard <kind>, grip g: closest
finger joint to the shaft X mm" (armed discards, held and 0.4 s thrown); "start setup took X ms (steps)" + "worst frame of the 2 s after".
BUILD 12 (.work/pass15/frozen7 -> build12.log, dump12.npz, started 15:00): open (unshielded) light-ups: the disposable's "open" no longer shields
(style_classic.open_keys; Joel had all shield since 2026-11-29, now wants open), new smoker_start_zibbo_o / surv_o (+pull, x3 grips; author
TOOL_STARTS/NO_GOLD/SURV_STARTS), client LightFor picks among "", _b, _o (F12 Force lighting variant applies to the tools).
Then: frame_check (fc_list + the new _o clips), install. Armed discard penetration: cause NOT found (takes are 0 mm; the toss holds the cigarette
rigid; fingers closed till release) -> waiting on the new log line. Start hitch: NOT measured yet -> the new log lines.
SPLIT BUILD proof still running (.work/pass15/split.log): first run refits every left-hand fit per worker, slow; compare dump11_split vs dump11.

## PICK UP HERE (2026-12-04 ~15:00, home PC): BUILD 11 INSTALLED; JOEL'S SECOND LIST OF THE DAY IN PROGRESS

INSTALLED ~15:00 (EFT closed): client af6f5d9c (uncommitted tree), bundle c6607d18 = build 11 (.work/pass15/frozen5; also copied to
unity/Build/smoker.bundle). Rollback: H:/SPTMods/_backups/smoker-installed-build11client-2026-12-04 (client a3d60bcf + build 10 bundle).
Build 11 checks: min |q| 0.969, worst join 0.41 cm, no overreach; frame_check 54 touched clips x 3 gloves vs build 10 (.work/pass15/fc):
0 worse, 24 better. 247 tests. NOT run in game.
Client since the morning install: FreeLook.Unturned (the takeover and ArmedSide take the camera WITHOUT the freelook: lit while looking aside,
the cigarette had kept the freelook in the head frame and stayed where he had looked); Adjust gesture REMOVED (enum, Shift phase, corner
fields); ArmedSide Yaw -10 (the most the right arm reaches: side16.py, 20-25 deg out of reach 3.0-6.5 s); inspections off in PatrolStance and
ShortStock (StanceMod.AllowsInspection; 0.1.1 has no "short brace"), a blocked one becomes a drag.
SPLIT BUILD (Joel OK'd "as long as it preserves quality"): author.py --grips/--emit/--gather + tools/clips/split_build.py. Proof run
.work/pass15/split.log -> dump11_split.npz must EQUAL dump11.npz before it is used. Fits thumb_off_flame / index_wrap now in the disk fit cache.
JOEL'S LIST (2026-12-04 afternoon), left: V grip out of armed smoking; armed discard through the hand; open (unshielded) light-up never seen;
5 min default smoke from ignition; ash black dot (screenshot: dark spot centre of the ash face); start-of-smoke frame spike (measure).

## PICK UP HERE (2026-12-04 morning, home PC): BUILD 11 IN PROGRESS (Joel's raid on build 10, 08:29 log)

INSTALLED 2026-12-04 ~10:00: CLIENT ONLY a3d60bcf (uncommitted tree), bundle still build 10's 1a201206. Rollback: H:/SPTMods/_backups/smoker-installed-build10-2026-12-04.
CLIENT FIXES (in the install, 247 tests pass, not run in game):
- TACTICAL TOGGLE threw the cigarette (log: "interrupted (the weapon is busy) in Away: dropped"): the mod-toggle state isn't idle, NeedsHandNow
  dropped it. ModToggleWatch (FirearmsAnimator.ModToggleTrigger postfix, 1.2 s) -> the Rescue path: back in the lips. No input blocked.
- LAST CIGARETTE never crumpled by normal use: MedsController.Setup (clip picked) runs BEFORE Spawn -> DoMedEffect (where RollPackStart ran),
  so Last / Pull / LastKind were one smoke stale; forced counts hid it. Now rolled in HandsSetup.BeforeSetup; SmokePatch takes it (TakeRoll).
- GOLDEN: forced Read and Roll / Catch the Light fell back to Read and Toss on any start without the clip (log: _c never played). Forced b/c now
  picks the first disposable light-up and no pull. Golden filter end (FilterStain) was the brand's white: CigaretteArt.GoldFilterEnd (champagne).
- ARMED MOUTH: Joel's blue line = CornerDir (33 deg left, the pre-build-8 pose). The left hand now turns it there after every armed light-up
  (Adjust, AdjustAbove 8 deg, 0.72 s). Turning the light-up itself past 12 deg is out of reach (.work/pass15/side15.log).
- ARMED INSPECT WRIST: pinch / cupped kept the weapon's elbow goal (handguard) -> wrist folded (cupped 42/36 toward it). ArmedGrip.LookElbow
  (the fit's hint) blended in for Inspect only (.work/pass15/elbow15_*.log).
- PackCrush Across 0.60 Deep 0.68 (Sides 0.20: 0.26 turned triangles over).
CLIP WORK (bundle build 11 started 12:38 from .work/pass15/frozen5 -> build11.log, dump11.npz):
- ZIBBO THUMB: the old rest (touch clear=True) ended 47 mm from its spot, up by the chimney, 17 mm from the flame. thumb_off_flame: >= 25 mm
  from the flame column, fitted from the end of the strike, the way there through a lift with both legs out of the case. Result 35 mm from the
  flame, 10 mm off the case (hovering; no reachable rest on the case clears both: gap 22 mm gave 25 mm / 8 mm). Index: index_wrap (10, 84, 63),
  natural curl, clear of the lid, flame and the case top.
  Baseline (zibbo0.log, the committed code) has the SAME clipping as the new: Lthumb3 in the lid 4-11 mm at 5.7-6.0 s (the flick), and on the
  cupped grip Lindex1 in the right palm 9.8 mm 6.6-7.8 s. Pre-existing, not fixed.
- CRUMPLE: Across 0.60 / Deep 0.68 (Sides 0.26 turned triangles over: test). CRUSH_FIT from fist8.py (every 0.05 of crush, small steps, the
  finely cut pack): index 16/20/13, middle 40/10/7, ring 32/0/0, little 48/60/39 at full; thumb 0 (any press went 5-8 mm in as the pack
  slides into the fist). FINGER_LAG staggers ring/little, never ahead of the card. Rendered worst per finger 1.5-3.2 mm (old 2.5).
  Fitting at 3 levels or downward gave a full 60/39 wrap but 5-10 mm through the card mid-squeeze: a full wrap needs a card that dents under
  each finger. Previews: .work/pass15/new*_last_v*.gif / old_last_v*.
- GOLDEN _c: CATCH_TWIST 38 / 22.
NEXT: build11 -> frame_check .work/pass15/fc (old = build 10 on the 54 touched clips, fc_list.txt) -> compare -> install pair (EFT closed).


## PICK UP HERE (2026-12-03, late evening, home PC): BUILDS 9 AND 10

STATE: build 10 INSTALLED 2026-12-03 23:56 (SHA256 client cedbd3f7, bundle 1a201206 = unity/Build/smoker.bundle, 78.8 MB, server 8f2a1170), committed +
   pushed, NOT SEEN IN GAME. Build 9 was installed 22:22 and never run either. Rollback of build 9 (client, bundle, server, config.json, cfg):
   H:/SPTMods/_backups/smoker-installed-build9-2026-12-03 (build 8: ...-build8-2026-12-03). The server upgrade empties food_snack in config.json on first start.
   Build 10 checks: joins same as build 9 (min |q| 0.969, 1.21 cm/step); variants end on the plain clip's pose (one quaternion sign-flipped, same rotation);
   frame_check 16 new clips x 3 gloves (.work/pass14/fc10.txt): none worse than its plain clip, goldens 3.3-3.5 mm (were 3.5-3.8). 247 tests.
BUILD 9 (Joel's test of build 8):
- THROWS: all 9 discards had the palm at 1-16 cm/s for ~0.5 s after the release (a "settled" key), then 1.1 s down. Key gone, down by 1.45, clip 2.0 s (was 2.6),
  DiscardLeadClip 1.76. Also: an empty hand run at 5x passed the 94% exit before Active dropped, and the animator looks again only at 194%: WaitsForTheGame,
  LeaveDiscard (SmokeEvents). Whether that second one was ever what Joel saw is NOT proven. Log: "hands out of view", "left the discard". Armed throws: read, not changed.
- GOLDEN SHIELD: my 2026-12-01 edit stretched 8 cm over ~1.5 s (3-5 cm/s). Own pace again (R_THERE), LENGTH 8.88 -> 8.30 = Ignition.GoldenExtraSeconds.
- CRUMPLE: the old finger fit had the lid mesh 3 cm off (no + HINGE), holding the fingers open. Now Joel's photos: lid stays open, front caved in under the fingers, mouth and
  ends full size. PackCrush.cs = packcrush.py (0.0000 mm; a test holds the numbers), CRUSH_FIT absolute curls (packlab/lastpack/fist.py; fit.py is the OLD fitter), higher
  (CRUSH_SHIFT), 0.56 s squeeze + 0.20 s hold, LAST_STOWED 4.673333. Card inside drawn in under the fist (PackCrush.Card). Deepest glove 2.5 mm.
- ARMED MOUTH: ArmedSide was turned 10 deg left, cancelling the light-up's 7 deg right. Now 34 mm left, not turned. Guns touched aiming: 8 of 191 (was 6).
- Checked: frame_check 135 runs vs build 8 (1 worse by 0.4 mm, 4 better), no hands overlap in 36 starts. Not run: audit.
BUILD 10:
- ZIBBOS: the finger that stuck out is the left INDEX (Joel agreed): base kept, outer joints 90 / 40.
- CRUMPLES _last, _last_b (two squeezes), _last_c (thumb shuts the lid, then crush): pack.LAST_KINDS. Golden last: "" only.
- GOLDENS _goldencig, _goldencig_b (read, finger roll), _goldencig_c (wrist to the light, roll): golden.KINDS. b and c only after the mouth start and the disposable's
  first light-up / Zibbo / SurvL (bundle size; GitHub refuses 100 MB). Picked after the golden roll, never the same twice running. F12 Debug "Force golden sequence", "Force pack crumple".
- ITEM SOUND: the server gave every smokable pack food_snack; vanilla cigarettes are "generic". Now empty = the pack's own; an old config's food_snack is emptied on start.
  (Vanilla packs went through the same code, so why Joel heard it on custom packs only is NOT explained.)
- BACKGROUND: item.backgroundColor also takes #RRGGBB (server passes it, client ItemBackground patches ItemView.UpdateStaticInfo). Not seen in game.
- BLACK SPOTS: NOT FIXED, cause unknown. F12 Debug "Black spot capture" (a key; TEMPORARY): one screenshot per suspect + report.txt in BepInEx/SmokerBlackSpots. The spots on the
  HANDS have polygon edges (.work/pass12/spots.png), the cigarette's are soft: maybe two causes. Read report.txt first (DRAWN TWICE lines, NEGATIVE scales, light shadows).
NEXT: Joel's game test of both builds; the capture. Then: goldens b / c after the other starts, if the size allows.
Scripts: .work/pass13 (lab = the pose lab, run.sh), .work/pass14.

## BEFORE THAT (2026-12-03, evening): build 8

STATE: build 8 is installed at home and pushed (82a2618 on smoker main). No check or build is running. Waiting for Joel's game test of build 8.
1. Joel reports on build 8 (list: NEXT in START HERE below). Read H:/SPT4.1.X/BepInEx/LogOutput.log first (F12 "Animation diagnostics" on): "taken / back in the lips",
   "lighting puffs" on cigarette #1 (there = it started dark), "armed:" lines, "release:", "thrown".
2. Black spots: which "Cigarette shading test" option removes them? That names the cause. None: it is screen-space, outside the cigarette's own drawing. No AO guess.
3. Extraction still robotic? Then fingers shaping their grip sooner and follow-through after the pull (not done); more speed is not the answer (it rushed the hands).
4. Right wrist at the armed light-up looks bent: less shift / yaw in ArmedSide, with a reach check (side3.py) and a gun check (corner2.py). Clips guns: x -34 mm.
5. Crumple sound drags on: trim the four takes (master.py EVENTS "packcrush" lengths), apply_picks.py with the crumple page as 4th folder.
6. Not run for build 8: audit. Run it with the next bundle.
On the laptop: pull first. The measuring scripts (.work/pass11, pass12, lab) are only on the home PC.

## START HERE (2026-12-03 20:00, home PC): BUILD 8 INSTALLED 19:57, COMMITTED + PUSHED, NOT SEEN IN GAME

INSTALLED (SHA256): client f2dc1586, bundle 333ecf29 (= unity/Build/smoker.bundle, 60.9 MB), server a295a657. 245 tests. Rollback of build 7 (client, bundle,
   server, config.json, cfg): H:/SPTMods/_backups/smoker-installed-build7-2026-12-03. Build 8 = all the laptop's 2026-12-03 work below + Joel's build 7 feedback.
JOEL ON BUILD 7: no white pack flash seen (one test, not proof), pack closing nice, ash good, armed adjust movement generally good: leave those alone.
DONE:
1 FIRST CIGARETTE LIT: confirmed in the raid log (cigarette #1 of 17, the only finished light-up without lighting puffs; flame on 0.00 s in). Templates have Ember and
  Flame active; the animator had not played a frame; one lit frame set _everLit. Now both off in BeginSmoke + IgnitionGate (dark, then flame, then ember).
2 ARMED START: ArmedSide moves the prefab's "weapon" bone (markers, bend goals, props; not the camera bone) about the mouth before IkProcess, weight 0 -> 1 over clip
  1.2-2.6 s: 30 mm left, 10 deg yaw. No Adjust gesture unless the cigarette ended up in the middle (lips x > -8 mm). At 20 deg the right arm was out of reach
  (446 of 6534 poses, 15 mm): don't go past 10 without a reach check. Guns touched aiming, of 191: centre 72, old corner 3, now 6 disposable / Zippo, 7 SurvL,
  8 cupped (x -34 mm: 6 / 7 / 6, not taken). Right wrist past comfort in 60 of 6454 poses (3 unmoved).
3 WRIST SPIN: cause found by arithmetic, not seen: cupped grip to mouth is 112-180 deg; the shortest turn ran the forearm past 150 deg twist on 125 of 154 firearms.
  ArmedGrip.Via (cupped only) + Turned (Bezier of slerps): 0 of 154 there and at the new mouth place. V and pinch 0 before, unchanged.
4 ARMED PACE: reach / home 0.95 -> 0.82 s (open air only; 0.36 s on the cigarette kept), out 0.68 -> 0.60, in 0.72 -> 0.64, inspect 0.80 / 0.85 -> 0.70 / 0.75.
6 BLACK SPOTS: NOT FOUND. 2026-11-29 captures: dark with the hand shown even with its shadows off, white with it hidden. Joel doubts AO: don't assume it. F12 Debug
  "Cigarette shading test" (CigaretteShading.cs) takes one suspect away live.
7 EXTRACTION: mouth start 5 frames sooner by the lips, pull 2. More was rushed and undone: 8 frames = L 117 cm/s (70 before, now 79); pull 5 = R 490 deg/s (253, now
  291). Left hand gives as its thumb flips the lid (was dead still 0.57 s), two gives in the pull. Closing untouched. NOT DONE: earlier finger shaping, new follow-through.
SOUNDS: Joel picked packcrush J K L P (freesound 367682 x2, 508598, 235617, CC0): packcrush_1..4. 0.75-0.82 s long, the crush is 0.36 s: trim if too long.
   apply_picks.py takes a 4th folder (the crumple page); sources .work/pass11/crush_src, page .work/pass11/crush_page.
CHECKED: split_check 60 clips (no hands overlap, seams <= 0.23 mm); full build: joins <= 0.41 cm / 0.4 deg, min |q| 0.969 (golden _last, build refuses < 0.9), no
   overreach; frame_check 90 clips x 3 gloves vs build 7: 144 better, 3 worse (all flick throws' finger press, +1.1 mm at most), 18 "alone" lines of the flicks not
   comparable; golden _last alone 3.5 mm as the plain golden. NOT RUN: audit. Opposite signs at the light-up's end (pack_cover001, 47 with the new lines): harmless,
   OUT TO USE -> USE has no blend.
NEXT: Joel's game test of build 8: first cigarette dark; armed start in all three grips (one trip of the left hand, cupped wrist, right wrist at the light-up,
   clipping when aiming); extraction; last cigarette (F12 "Force cigarettes left" 1); new throws, shortcuts, mouth gear; the black-spot test.
Scripts and logs: .work/pass11 (check.log, dump.npz), .work/pass12 (spin.py, via*.py, corner*.py, side2/side3.py, cmpq.py compares two quick checks, still.py finds
   dead-still hands, build8.log, dump8.npz, fc_build8.txt, split). They need .work/lab.

## THE DETAILS (2026-12-03, work laptop): PACK DEPLETION + LAST-CIGARETTE CRUMPLE AND THROW: IN BUILD 8, NOT SEEN IN GAME (its times are from before build 8: all 5 frames sooner)

Joel's brief (pasted 2026-12-03): the pack shows what it really has; the last cigarette's pack is crumpled and thrown. It reverses Joel's 2026-11-30 "always full".
Committed and pushed on Joel's word BEFORE the full check finished (rule 3/7 not met): author.py --check was still on its first grip.
(Steps a-c, the check, the bundle and the real crumple sounds, were done for build 8: see START HERE.)
d. Game list: 20 / 10 / 2 / 1 left (F12 "Force cigarettes left"), two packs of one brand at different counts, the lone last cigarette leaning, the taps
   straightening it; last cigarette: the look, the crumple, the throw's flight and landing (walls, slopes, looking up/down, walking); cancel before the
   take (pack put away, not crumpled), after the take, mid-crumple, mid-throw (dropped where it is, once); death mid-crumple; golden last; armed last;
   pinch / cupped (not rendered: only the right hand's way to the shield differs).
DONE (client, 236 tests, builds):
- COUNT: PackFill.Left(hp) = Ignition.GoldenKey (k all through the smoke, k-1 after; a part cigarette counts as one: SmokePatch.OneCigarette smokes it).
  Others = min(k, 20) - 1 (box holds 20; packs are 1-100). Read from the item at every dressing (HandsSetup -> ClipLibrary.LeftOf), so a remade model is right.
- ARRANGEMENT: PackFill.KeepOrder (nearest the draw slot empties first, fixed), Arrange: lean into gaps until the filter rests on a neighbour / wall,
  segment-distance pass so nothing crosses. PackModel.Merge places them (TRS). Stills: docs/previews/2026-12-03-lastpack/fill.png.
- THE ONE TAKEN rests as it would too (Joel: "if there is one cig left ... itll be leaning on the inside of the pack"): PackFill.Taken (alone: into a corner,
  side from the seed), Upright = the clips' pose, Between = the client's blend. pack.py Cig.settle (settle_keys: mouth taps 0.45 then 1, the pull's clap 1;
  SETTLE_FRAMES 4) fades it into the clip's pose as the taps pop it, BEFORE anything touches it: no hand motion changed. SmokeEvents.Settle (onBeforeRender,
  after TrueLength). The spare (PutBack) rests there too. Others are kept clear of its whole way (tests sweep it). Old bundle (no channel): straight up as before.
- CRUMPLE: PackCrush.Fine (each triangle cut in 4, outer x4 levels, card x2; same UVs) + PackCrush.Crushed(p, c, box, seed): side folds, bows, folds (triangle
  waves), twist, bend, lid end pinched; one field of position so seams stay shut. PackModel.SetCrush / BendLid (per-model dynamic meshes, ForgetCrush on reuse).
  Stills: crush.png (checker = UVs). Tunable constants at the top of PackCrush.cs. pack.py does NOT mirror it yet (needed to fit fingers on the crushed pack).
- THROW: PackFlight (box, card drag, low bounce, rests on 3+ corners; no rigidbody/collider), ThrownPack (world copy of meshes + materials + art block,
  layer 0, shadows on, max 3, 90 s after landing, gone with the GameWorld). SmokeEvents: SmokerPackToss(launch string, DiscardLaunch form, of the pack's
  middle, no pivot) once per smoke (_packTossed); Pack.vis ignored after it; cancel after Cig.out -> dropped where it is (measured pack speed); before
  Cig.out -> the old PutBack (not treated as empty); Close (death, raid end, hands taken) -> hidden, no throw made up. SmokerPackSound 6 = PackCrush.
- CHOICE: ClipLibrary.RollPackStart(pack): Last = left == 1 && bundle has smoker_start_last; then no pull, one-strike light-up only (LightFor), clip =
  light [+_goldencig] + "_last". Use time + Ignition.LastSeconds (5.30, = pack.py LAST_STOWED, a GUESS until the clip is authored). F12 Debug
  "Force cigarettes left" (looks only).
- SOUND: packcrush_1..4.wav, Joel's picks (START HERE).
SAFE WITH BUILD 7's BUNDLE: no _last clips -> Last false: fewer cigarettes shown, the last one plays the normal close-and-stow.
CLIPS (pack.py start "last", Joel: "the left hand gets rid of the empty pack"): the mouth start to M_OFF, then the LEFT hand alone: down beside the cigarette
  (CRUSH_SHIFT, left of it) tipped toward the eye (LOOK_TILT) to X_LOOKED, fingers close as it crumples X_PRESS0..X_PRESSED (Pack.crush; CRUSH_FIT from
  packlab/lastpack/fit.py: <= 3.6 mm into the card on every glove, palm on it all through; the fist pumps SQUEEZE), lid flops shut over X_LID, draw back
  (WIND_MOVE: never right, where the cigarette is), flick out low-left (SmokerPackToss at X_REL 5.06 with its launch, measured on the hand as drawn), on out
  of sight by X_GONE 5.20. Right hand: rests after the taps, then the shield (as the mouth start). LAST_STOWED 4.44 = Ignition.LastSeconds (gone - D = 0.76
  as the mouth start's). TRIED AND DROPPED: two-handed crush (the right arm crosses under the cigarette and covers the pack; the taps' right palm claps the
  fist's heel, the pack's bottom is ~6 cm above it: it never touched the pack); pack_last.json (right palm on top) is from that and unused (crush_mix).
  packcrush.py mirrors PackCrush.cs (0.0000 mm on PackDump's meshes; constants test). author.py builds LAST_STARTS (start, zibbo, surv) x grips x golden.
  Previews docs/previews/2026-12-03-lastpack: last_v.gif, last_v_gold.gif, *_keys.png, last_v_gold_after.png (the golden reveal after: clean). V only rendered;
  the crumple is left-hand only, the grips differ only in the right hand's way to the shield (reach, as the mouth start).
Lab: .work/lastpack/lab (lab2.py copy; send tools/clips/packlab/lastpack/view.py | fit.py | fit_r.py as cmd.py). This laptop throttles it to ~1/4 core:
  fit.py took 54 min.

## BEFORE THAT (2026-12-03 evening, work laptop): DISCARDS, START FLOW, SHORTCUTS, MOUTH GEAR, ARMED GESTURES, V TILT: IN BUILD 8, NOT SEEN IN GAME

Joel approved: the discard GIFs, the armed GIFs' V tilt at 32 deg ("looks good at 32"), packs from the backpack allowed. Committed and pushed 2026-12-03 on his word.
NOT RUN before the push (the full-check rule): author.py --check, frame_check, audit. The clips changed (discards, dedicated V tilt): bundle unity/Build/smoker.bundle is
   still build 7's: the new DLL and the old bundle together give the old discard clips (no launch string: old path) and the old V.
NEXT (home PC): author.py --check then the bundle build (--skip-matches, art_flap2), frame_check on all 72 clips vs build 7, audit; then install DLL + bundle together (Joel's word),
   build 7 tested first. Game list: both keys while walking, Use, backpack pack, shield down mid-smoke (both modes), armed V drag / inspect / 3 throws per grip, aiming mid-throw,
   Fontaine high ready, dedicated V drags and light-up (the 32/24/40 tilt), throws on walls / slopes, 5 in a row.

### What is in it

On top of the discards pass below (Joel on its GIFs: "the gifs look really good actually": the nine right-hand throws stay as they are). No clip changed here.
START (src/Smoker.Client/Start): every start ends in Player.Proceed(FoodDrink) -> LighterRule -> SmokeStart.Refusal (alive, not smoking, pack, lighter, mouth) -> ArmedSmoke.Plan
   (SmokeStart.Mode: the shortcut's, else F12 "Default smoking mode" = WeaponReady). Shortcuts run from RaidTracker (raids only), check UI / hands, then ApplyItem as the inventory's Use.
   The old "Smoke with your weapon up" setting is removed from the file. SmokeStart.Remember: after DoMedEffect returned an effect (last pack; memory only, not saved over a restart).
PACKS: last used, else pockets > rig > backpack (Joel: allowed) > fewest left > template > id; not the secure container.
KEYS: KeyPress, not KeyboardShortcut.IsDown: BepInEx's fails while ANY other key is held (so "Throw away cigarette" never worked while walking; now it does).
MOUTH: MouthRules (tests) + MouthAccess; docs/mouth-gear.md. Watched 5x a second: armed -> MouthCovered (falls, hand back in 0.15 s); dedicated -> WatchMouth (in/at the lips it falls,
   in the hand it is tossed, in the pack it goes back). TogglableComponent.On = shield DOWN (Player.SetupSoundsFromFaceShieldComponent).
ARMED: discards made out at OutAt (TossPose) after a 0.46 s carry, home 0.62 s (was 0.95), pinch 0.16 (0.30); drags bow off the lips (Arc), the held-out hand breathes (OutPose), reach times vary;
   aiming during a discard's carry puts it back (Rescue) and it tries again.
CHECKED: 205 tests (pure logic); rules against 73 measured items of the game's files (.work/armed: mouth.py, cover.py). NOT CHECKED: anything in game; the armed poses were not rendered
   and not measured against weapons (the discards' new place is the drags' own OutAt; .work/lab is on the home PC: run path_final.py there); Fontaine; Fika.
V OVERHAUL (Joel: "twist the V like >, maybe not completely sideways"): armed V palm turned 32 deg about the cigarette (past ~35 the elbow flips over mid-reach), its own elbow
   target (ArmedGrip.Elbow + SteerElbow on IKSolverLimb.bendGoal, given back after), Approach/Bow/OutTurn/LookTurn refitted; wrist <= 61 (was 75-125 in tests). Dedicated V: style_classic
   V_TILT 32 / SIDE 24 / LIGHT 40 + V_ELBOWS search in r_at_mouth: drag bend <= 43, wrist deviation 50-54 (was ~30). BUNDLE NOT BUILT; lowered previews docs/previews/2026-12-03-v.
   Throws: per-grip pushes (ArmedToss) fitted so the thrown cigarette doesn't enter the hand: all 0 except V flick 1.1-1.2 mm for 1-2 frames. V side now goes mostly up, little left.
ARMED GIFS: docs/previews/2026-12-03-armed (18; .work/armedgif/arm.py + seq.py read the numbers from the C#; AK-74 + Glock in their rest pose, straight camera, elbow from the prefab's bend goal:
   approximate). Hand to gun >= 3.7 cm except V roll 0.9. V at the lips: the two fingers stand tall in the view, wrist 75 (here). Awaiting Joel. 206 tests. The preview's finger opening on the way
   home after a throw is its own, not the game's.
JOEL'S GAME TEST: docs list in the chat report; first: both keys while walking, Use, shield down mid-smoke (both modes), armed discards x3 x 3 grips, aim during a discard.

## BEFORE THAT (2026-12-03 later, work laptop): DISCARDS PASS, SOURCE ONLY, UNCOMMITTED, NO BUNDLE BUILT, NEVER IN GAME

DLL AND BUNDLE GO TOGETHER (new DLL + old bundle still works: no launch string = the old measured path; OLD DLL + new bundle: weak throws, no push).
CAUSES (renders + numbers of the old clips, .work/discard/old_*): stopped dead 0.16-0.4 s before the throw; the hand dropped out of view as it let go; fingers two thirds open
   with the cigarette still between them; pinch went through the index; the roll turned with no finger moving; 650-1500 deg/s; 0.1 s carried in the CAMERA's frame
   (swung with a turning player); spin over two frames wraps past 180 deg at low fps; landing snapped flat in one frame; armed wrist stopped dead at the release.
CLIPS (style_classic.flick): DISCARD_TIMES / DISCARD_POSES / DISCARD_PUSH(_G) per grip; gather, snap, let go at 0.53-0.60, run on, settle, down by 1.95. V: index + middle flick with the
   cigarette about the knuckle line. SmokerRelease is ON the release frame (no DISCARD_FLY, no SmokerLips), its string = launch (hand v / w in clip s, fingers' push / spin).
CLIENT: DiscardLaunch (parse), CigaretteFlight (rod, 120 Hz steps, world casts, bounce / friction / rest; no rigidbody, no collider), ThrownCigarette uses it; launch is of the MIDDLE of what is
   left; camera's own move + turn added once (the launch holds none); lit flag; wall between eye and hand. DiscardReleaseClip 1.0 -> 0.6; cancel blend 0.28 @ 0.25 -> 0.25 @ 0.12.
   ArmedToss: lower spins on the wrist's own axis, wrist runs on, a cancelled toss plays at its own speed, fingers part in 0.11 s (was 0.33).
CHECKED: 197 tests; contact every frame to the release, 3 gloves, 9 clips: 2.6 mm in at most (rest 2.2), never off it by more than 0.0; min |q| 0.998; starts on the rest, ends on the entry.
NOT CHECKED: author.py --check (cut off at 10 min, only got to "grip v"), frame_check, audit, hands overlap. Armed throws: math tests only, never rendered.
NEXT: Joel on docs/previews/2026-12-03-discards (old | new); home: bundle build, frame_check, install the pair; game list: each variant x grip, walking / turning / looking up and down,
   cancel in the hand / lips / before the light, armed toss x3 and cancelled mid-look, FOV 50 / 75, wall / slope / stairs, 5 in a row, 30 and 144 fps; F12 diagnostics logs "release:" and "thrown #n".
Lab: .work/discard (lab.py, new.py, gloves.py, keys.py, run.sh).

## BEFORE THAT (2026-12-03, work laptop): CLEANUP PASS, CODE ONLY, NOT INSTALLED, NOT SEEN IN GAME

No clip, bundle, timing or sound file changed (bundle still 4ca18654). Committed and pushed 2026-12-03 (Joel's word). 186 tests. No in-game profile was possible here.
MEASURED (offline, .NET, not Mono): the burning end's rebuild 0.55-0.61 -> 0.31-0.34 ms and 285 -> 0.5 KB of garbage (up to 8 a second); 27 MB of output over 325 cases bit-identical.
FIXED (from the game's decompiled code): MedsController.Destroy pools the hands at once, so EndSmoke never ran on that path: SmokeEvents.Close now runs from
   OnDisable too (once; reopened if only toggled; the last exhale is still heard). RaidTracker missed the raid's end (destroyed world == null).
   A flame cut short died down over the next smoke's start (FlameFx.Out). Ribbon and pack-filler meshes leaked (OwnedMeshes).
   config.json was rewritten even when its backup failed. A failed armed hand-over left its copy in the world.
PER FRAME (by reading, not measured in game): health-effect list, clip.name, smoke light closures, exhale while idle, pack lid, stance lookup, flame vertices.
MAIN RISK (Joel asked for this note): the end-of-smoke cleanup (SmokeEvents.Close from OnDisable / OnEnable) is the biggest behaviour change and has never
   run in game. Expected: hands that vanish mid-throw after a cancel drop the cigarette (it used to disappear); a drag's sound fades if the hands vanish;
   the last exhale still plays in full. If a smoke ends wrongly, a cancel stops answering, or the hands' speed is off, look there first.
   Test build 7 (2ebb0a8) BEFORE a build with this in it, so a fault can be told apart.
JOEL'S GAME TEST: build 7's list below, plus: weapon key mid-smoke and mid-cancel, the last exhale to its end, two smokes in a row after a cut-short
   light-up, a snack after a smoke, two raids in one session, armed smoke into a new one.

## BEFORE THAT (2026-12-02 night, home PC): POLISH PASS (Joel's 13 points), BUILD 7 INSTALLED, NOT SEEN IN GAME

STATE: BUILD 7 installed 2026-12-02 22:15 (EFT and server closed): bundle 4ca18654 (unity/Build/smoker.bundle), client 4d2f1afa, server 388e1ce8 (SHA256). 185 tests.
Rollback (all three files): H:/SPTMods/_backups/smoker-installed-build6-2026-12-02.
CHECKED: chk_full 60 clips (9 jobs, 28 min): no hands overlap, seams <= 0.23 mm; frame_check 216 clip/glove pairs, 1 worse of 1296 (pinch smoke, default glove, 24.73 s, hands 2.9 mm,
   left); audit: L peak +5 cm/s at most in the lines read (not every line read). Left hand turns 4-12% faster to the lighter in the mouth start (off screen at its
   fastest in the plain lighting; not checked on the others).
NEXT:
a. Joel's game test of build 7: flame light, pack flash, cancel, armed adjust (aim before the hand has moved it: can clip a sight), armed looks (cupped is 21 cm, pitch
   fit), ash, inspect, pack closing. Dark places: is the light now too weak?
b. Joel's AO test (TraceSix "Ambient Occlusion" ScreenSpace -> Off, later, his call): decides the black spots.
c. Not done: fingers shaping their grip early on pack and lighter (point 7); "across" idle's 68 deg wrist; black spots.
d. Pack white flash: no flash in Joel's 19:24 video (pack scenes scanned frame by frame): the fix is a guess until he sees it.
Memory guard (20 GB, Joel; tested): .work/pass10/memguard.ps1. Logs: .work/pass10 (raid_build6.log, build7.log, split2, fc_build7.txt).
4 LIGHT: log: the flame's lights were on 18 of 18; strength 3.8 SurvL, 7-8 disposable, 8-10 Zibbo at 1-2 cm from skin = burnt out / black. Now FlameGlow is 3 cm toward the eye,
  1.15 strong, 34 cm, the same for every lighter, flicker smoothed (FlameFx.Even / Steady); FlameLight 0.85 -> 0.5 too (video 2026-12-02: it alone burns skin out). Mouth end (last 4 mm) was near black with a sharp edge in the 2026-11-29
  captures, arm hidden: its own fault, cause not proven; it is now drawn as the filter is (wear normal map + tint block). Soft darkness beside the hand: screen occlusion
  (game HBAO / TraceSix "Ambient Occlusion = ScreenSpace" in Joel's config), not fixed, needs one raid with that off.
5 PACK WHITE: the white card 0.5 mm behind the printed walls (collar 0.9) drawn while shut: now only drawn while the lid is open; no white stand-in while the material loads.
  Likely cause, not proven: Joel's 19:24 video was scanned frame by frame and holds no pack flash.
6 EMPTY HANDS: once nothing is in view after a release / put-back the lowering clip runs at 5x (SmokeEvents.HandsGone / LookForHands); the armed hand-over ends the use 0.6 s
  sooner (the game's own MedsController.Drop delay).
7 drag_keys: 5 mm gather before the lift, 3.5 mm settle after. Not done: finger shaping on the pack / lighter.
8 inspect wrist 67/30 -> 13/11, glance the same way. "across" (68) left: not an inspection. Golden's looks were already 2-29.
9 mouth start: M_LOWER 4.64 -> 4.70 (4.82 ran into the golden reveal) (the hand left 0.06 s after the lid shut). The pull's closing untouched.
10 ArmedGesture.Adjust: the cigarette stays where the light-up left it; first thing with the weapon up the left hand takes it and carries it to the corner (Shift).
11 armed looks / out refitted 21-24 cm from the eye, wrist <= 28/14 (.work/pass10/inspect_fit3.py). The cupped look (2_1) is at 21 cm.
12 CigaretteArt.Burn.cs + BurnTip.cs: one irregular burn line shared by char, coal and ash, layered ash bent along its length, crumbs after a drag. Meshes rebuilt at most every
  0.12 s; copies own theirs (BurnTip.Freeze). Old AshColumn / EmberRing are only the template's placeholders.
Also: look.tobaccoTexture, look.cigaretteGloss. 185 tests.

## BEFORE THAT (2026-12-02, work laptop): PER-LIGHTER ANGLE, THUMB ON THE LID, TOSS RETURN

STATE: BUILD 6, built from da51089, INSTALLED 2026-12-02 19:00 (home, EFT closed): bundle e8982a28 (unity/Build/smoker.bundle), client 8dc41150 (unchanged,
181 tests pass). Joel started the game after the install; NO word from Joel on it yet. It also carries everything in build 5 (below), never judged in game.
Rollback: H:/SPTMods/_backups/smoker-installed-build5-2026-12-02.
CHECKED FROM THE BUNDLE, build 6 vs 5: frame_check, 72 clips x 3 gloves: 12 measures better, 1 worse (cupped smoke, thickest glove, press 2.4 -> 2.4 mm, 9 more
   frames over 2.3). audit.py: no jump or pause worse, peak speed +2 cm/s at most. Every light-up -> smoking clip <= 0.4 deg.
   The Zibbo's left hand turns 541-559 deg/s after the flame, as in build 5, but in some clips it is now at the edge of the view: look in game.
KNOWN, LEFT: the pull's clap, one frame at 2.37 s: hands overlap 6.8 mm (thinnest glove), 4.3 (cupped, thickest); same clap in build 5; 0 on the default glove.
1. Light-up higher, PER LIGHTER (Joel chose it): LIP_DIR_LIGHT 0.34 -> 0.46 for everything but the SurvL, which keeps 0.34 (LIP_DIR_SURV).
   The angle is the style's own (style.lip_dir_light). author.py makes a second Tools at LIP_DIR_SURV for the SurvL's clips and goldens
   (SURV_STARTS, style_for, merge_tables). Lit tip, no dip: 0.334 -> 0.369 of the screen, V and cupped, disposable and Zibbo (lab h1.py).
   Two traps fixed on the way: the shield is fitted in light_thumbs, so cup_for calls it first (a style that never built a disposable
   cupped from Classic's old shield: 61 mm, wrist 69); _match_grip edits PINCH in place, so it now starts from PINCH_START.
   Proof: the SurvL's plain light-ups (1 and 2 presses, 3 grips) equal 43b4750 exactly, fingers too (dumpsurv / cmpsurv).
2. Thumb on the lid (mouth start): THUMB_OPEN_EASE 1.5, THUMB_CLOSE_EASE 2.0: in the lid 4.5 -> 2.3 mm at most in the flip and close, gaps
   up to 1.8 mm at moments, every glove touching (lab g1/g2.py). 4 and 6 floated it 1-7 mm off every glove: depth alone had called
   that better. Measure the gap too.
3. Discards: the way back down is "arm" (both hands). Same path exactly, only the turn and fingers trail; slight.
4. TRIED AND UNDONE: the left wrist at the mouth draw-off (still 42 / 32). Rolling and turning the pack once 4 cm off put the cigarette
   through its walls: it needs ~5.6 cm to be out. Joel never complained about this wrist: leave it unless he does.
PREVIEW TRAP: a plain light-up (no pack) opens with the V at the lips and the hand swinging past the eye: not in game, the pack replaces it.
   Always render with the pack (full.py). The quick turn of the hand off the shield after the flame (V 402 deg/s peak) IS in the clips; not judged.
JOEL on docs/previews/2026-12-02/old_new_mouth_v.gif and old_new_pull_v.gif (V, disposable): "both of those gifs look great". Next judgement is in game.
CHECKED (lab chk_full.py: 60 clips, 3 grips, every lighter but matches, goldens, both pack starts; .work/reach/chk_full.txt): no hands overlap, seams <=
   0.23 mm, light-up after the pack identical, SurvL R wrist no longer 69. It stops 3 s into the light-up and does not check fingers on the tools.
FOUND by author.py --check: the SurvL's end -> smoking clip turned the cigarette 5 deg (V, cupped): the styles' canon_roll differ. author.py
   rolled_onto spreads it over the clip's last 0.6 s (so the SurvL's last 0.6 s is no longer identical to 43b4750: the roll only).
   Re-run with the fix: V 5.0 -> 0.0 deg, cupped 4.9 -> 0.4 (as every other lighter), no crash (author.py --check --skip-matches --only
   smoker_start_surv). That run built only the SurvL of the tool lighters and wrote no bundle; chk_full ran before rolled_onto.
COMPARED with 43b4750 (sumchk.py, 60 clips): nothing worse by more than 0.3 mm / 3 deg of bend / 10 cm/s; only the left hand's turn in the mouth start,
   V and pinch: taps 410 -> 423, mid 363 -> 375 deg/s (the pack at the mouth follows the higher cigarette). The golden Zibbo pinch's left
   wrist 81 was there before.
STOPPED HERE (2026-12-02 15:50): everything coded today is checked as far as it can be without a bundle. Nothing half-edited.
NEXT:
a. Joel's word on build 6 in game, then fix what Joel reports.
b. DONE (build, audit, frame_check, install: above).
c. In game: the light-up's height, the thumb on the lid, the SurvL, the toss.
d. Not started: reach / leave on real contacts, finger pressure, the golden flourish, a page of takes for the take-out sound (SOUND_DRAW).
Scripts: tools/clips/packlab/reach2 (lab2.py = the lab with surv_style; g1 / g2 thumb gap, h1 height, dumpsurv_new + cmpsurv, chk_full, sumchk); work laptop paths.

## BEFORE THAT (2026-12-01 night, home PC): IN-GAME FIXES + HUMAN-MOTION PASS, PART 1

STATE: committed and pushed at the end of the 2026-12-01 night run (Joel's shutdown timer; he asked for the commit + push no matter what).
Local tag `human-pass-baseline` = afcc0bf (before any of this).
INSTALLED (2026-12-01 23:30, EFT closed) = BUILD 5 = this commit: bundle e20625b5 (unity/Build/smoker.bundle, = .work/human/
smoker.bundle.build5), client 8dc41150. frame_check5 = frame_check4 on every measure (every tool-in-hand <= 2.8 mm). Rollback:
H:/SPTMods/_backups/smoker-installed-build4-2026-12-01 (build 4), smoker-installed-afcc0bf-sounds-tempo-2026-12-01 (what Joel tested
in game this evening), smoker-installed-before-afcc0bf-2026-12-01 (75b006f). NOT YET RUN IN GAME.
NEXT, in order:
a. Joel's word in game on: the smoother bump, the pack raised while tapping, the pack held in front of the mouth (MOUTH_PITCH 0), the pack
   sounds, the segment tempo, the drags (quicker lift, relaxed ring/little at the lips), the idles (arm-led), the golden's settle.
   Previews: docs/previews/2026-12-01-ingame-fixes (full_mouth_v / full_pull_v; before_after_v_* = old | new).
b. The light-up higher (Joel: "everything higher"): LIP_DIR_LIGHT 0.46 needs the SurvL refitted first. What failed at 0.46 (build3.log):
   "surv rest" skin to part 38 mm (no thumb rest), "on the lever at the tip" -2.7 mm, the cap 10 mm in the left index 5.77-8.50
   (frame_check3). INVESTIGATED 2026-12-02 00:00 (lab c13.py: a style BUILT at 0.46: Tools.__init__ fits the lighter pose, tip and shield
   from LIP_DIR_LIGHT, so overriding lip_light at run time (c12.py) changes nothing): reproduced exactly (rest 38 mm, "cup for the surv"
   moved 35 mm, wrist 56/26/65). thumb_grip rolls -40..40 (c13 ROLLS_): the lever fits better (-0.8 mm at the tip, was -2.7) but the rest
   is still 39 mm off and the cup moves 42 mm, wrist 55/26/54: at the steeper cigarette the SurvL's tall body and cap sit where the
   shield hand goes. Not a search-width problem: the SurvL needs its own lighting pose (held lower / turned, or a per-tool lips angle
   with its golden and pack hand-over following). Even at 0.34 its thumb_grip misses 19-31 mm (the touch() fits rescue the thumb).
c. The left wrist bends 42 deg for ~0.1 s at the mouth draw-off (MOUTH_PITCH 0; was 32): a draw-off path that turns the pack as it
   comes off, or a hold a little lower at the hand-over.
d. Motion pass, the rest: "reach"/"leave" on real contacts (pack, lighter), finger pressure/release on the pack and lighter, the discards'
   return ("arm"), the golden flourish; several cigarettes in a row in game for repetition.
e. Still open from before: the thumb ~4 mm into the lid during the bump / as it shuts; the pack's draw sound (SOUND_DRAW) has no take.

Joel approved every 2026-12-01 preview GIF. Then (on top of afcc0bf; baseline tag `human-pass-baseline` = afcc0bf):
1. Bundle for afcc0bf built at home (log .work/reach_home/build.log; the previous bundle saved as .work/reach_home/smoker.bundle.e7d57092).
   Installed pair before it backed up: H:/SPTMods/_backups/smoker-installed-before-afcc0bf-2026-12-01 (75b006f). Joel wants it in game.
2. Pack sounds picked by Joel's ear (page .work/packsnd/page/sounds.html, master.py ... packtap,packopen,packclose): packtap BCEFK,
   packopen I, packclose CH (apply_picks.py PACK_PICKS; CREDITS.md has the 5 new freesound CC0 sources). SmokeSound PackTap/Open/Close;
   SmokerPackSound plays 1 open, 3 close, 5 tap (the mouth start's first tap at 0.6: "thump ... THUMP"); 2 (draw) still silent.
3. Human-motion pass (Joel's brief: H:/SPTMods/_briefs/smoker-2026-12-01-human-motion-pass.md; its "reach back toward the mouth-held
   cigarette" is read as the CURRENT straight-to-the-shield: never rebuild a hold on the cigarette before it is lit).
   - Client: SegmentTempo: each drag/idle plays at 0.95-1.05 of the pace, picked once per segment (ChooseNext), only while the smoke
     clip plays; budgets use the slowest tempo; _speed stays the pace (_appliedTempo). 179 tests.
   - Clips: style_classic.intent(): opt-in key kinds "reach" / "leave" / "arm" (INTENTS; ends exact, monotone). "arm" is on every idle's
     way out and back in smoke_library and grip_library (22 keys); drags, the light-up, the pack, the golden: untouched so far.
     Lab .work/human/lab (lab.py; c1.py = before/after with INTENTS toggled per frame call): V contact identical before/after on every
     segment, wrist trail up to 19 deg (inspect) / 15 (across); GIFs .work/human/lab/gifs. Pinch/cupped idles turn little (<1 deg change).
4. INSTALLED 2026-12-01 18:30 (afcc0bf bundle b1f69baa + client 227165f2 with 2 and the tempo; copy in _backups/smoker-installed-afcc0bf-
   sounds-tempo-2026-12-01). Its frame_check (.work/reach_home/frame_check) found a NEW clip: Lring3 4.8-5.2 mm in the lighter at 5.20-5.37 s
   on every V start and golden (was 1.6): the left hand's pack-to-lighter blend (afcc0bf's earlier L_JOIN) carried the pack hold's fingers onto
   the lighter. FIX (pack.py L_SHAPED 0.45): the left fingers close on the lighter by 45% of the way, the lighter shown once they have.
   Lab (c3.py, frame_check.measure): 1.2 / 0.4 mm (default / thickest), pull 1.3 / 0.5. Bundle with it + the arm idles: building
   (.work/human/build1.log), then frame_check, then install when EFT is closed.
5. Full pass, step 2 (after Joel: "continue with the full pass"), NOT in any bundle yet:
   - Measured the V smoking clip (lab c4.py): fingers never moved in any drag or idle; the lift to the lips started arm and wrist at the
     same instant and peaked at 50-58%; the way down was already human (the hand leads, the wrist 0.13 s later). So drag_keys (V, pinch,
     cupped, gated on "arm" in INTENTS): "pass_arm" near-lips key (wrist trails on the lift), near the lips at 64% of the lift (was 72%),
     the free ring/little fingers ease open while at the lips (V and pinch only: the cupped wraps them round it), back as it leaves.
   - Armed gestures (client): HumanEase (Reach/Leave/Turn, the same curves in C#) on ArmedPhase.Out / In. 181 tests.
   LAB TRAP: lab.py reloads only pack/packfit: after editing style_classic RESTART the lab (its `style` keeps the old class). The first
   c5 run said "identical" on the old drags for this reason.
6. Joel IN GAME on the installed afcc0bf build (2026-12-01 evening): "the bumping of the pack ... needs to be smoother"; "the pack needs to be
   higher when ... brought to the mouth"; "everything needs to be higher up so the player can see what is going on, not too high but not
   too low". Done (pack.py):
   - Bump: B_PACK/B_TILT/B_LID/B_FINGERS: shorter wind-up, ~40% smaller give and ring over 17-19 frames (RING); same hit frames. Pack peak
     92 -> 62 cm/s, accel 98 -> 52 m/s2; lid 760 -> 180 deg/s (.work/human/bump_cmp.py). Old curves in the comment.
   - PACK_LIFT (0, 4.5 cm, 0): both hands raised together through the pack's part (lift() in build(), per-hand weights; out before the
     lips). Pack while tapping 0.24-0.37 -> 0.35-0.49 of the screen's height (lab c7.py, NO dip: the game mostly drops a clip's dip).
   - MOUTH_PITCH 45 -> 0: the pack along the cigarette's line in front of the mouth (the lips take it straight). Hand-over, no dip: 62% ->
     88% of the pack in view (c6.py; the lips are below the undipped view, 0 is the most there is). Cost: left wrist bend 42 for ~0.1 s at
     the draw-off (3.77; was 32): MOUTH_OFF 0.046 only gave 38.6, not taken.
   - LIP_DIR_LIGHT 0.34 -> 0.46 TRIED (tip 0.33 -> 0.37) and REVERTED: the SurvL's fits broke (frame_check3: cap 10 mm in the left index
     5.77-8.50). Raising the light-up needs the SurvL refitted for a steeper cigarette.
   - Lighter shown only once the left fingers are closed on it (gone + L_SHAPED * (join - gone)); frame_check3 had 4.5 mm on the thick
     glove at 5.17 (its first frame shown).
   Build 3 (.work/human/smoker.bundle.build3, with the 0.46 tilt) NOT for install. Build 4 (.work/human/build4.log) = all the above with
   0.34. INSTALLED 2026-12-01 22:33 (bundle a0c017d7, client 8dc41150 = sounds + tempo + HumanEase; copy .work/human/smoker.bundle.build4)
   -- WHILE EFT WAS RUNNING (my mistake: the gate only printed a count; Joel must restart EFT to load it). frame_check4 vs the installed
   afcc0bf build: 44 measures better, 0 worse; every tool-in-hand <= 2.8 mm (was 5.3).
7. Golden shield wait (golden.py golden_clip): the right hand now settles into the shield slowly after the reveal (its last key at
   LENGTH + join instead of R_THERE; it was there 0.93 s before the lighter). Lab c8.py: R and the lighter arrive together (14.11), flame
   14.24; chk golden all grips: seams / overlap / join unchanged. Tried a rest + "reach" over the last 0.55 s: clear_keys put a waypoint
   0.1 s after the rest (a 3.7 cm jolt); not taken. LENGTH unchanged (no client change).
8. The pull's clap: PULL_SHORT 3 mm (as TAP_SHORT): hands overlap 0.8-1.2 -> 0.0 mm (lab chk).
   7 + 8 are in build 5 (.work/human/build5.log), INSTALLED.
9. Measured, not changed: the discards' return (after the release) is lock-step (place and turn together, peak at the middle) but goes
   down out of view; "arm" on it would be cheap.
OPEN: the golden's ~0.8 s wait at the shield (Joel said go ahead with it, not done yet); the pull's clap / speed; thumb 4.5 mm in the lid;
the light-up higher (SurvL refit); the left wrist 42 at the mouth draw-off.

## BEFORE THAT (2026-12-01, work laptop): STRAIGHT TO THE SHIELD, THE BUMP, NO HANG TIME, THE PULL'S OWN LENGTH

SOURCE AND PREVIEWS COMMITTED AND PUSHED 2026-12-01. NO bundle built with it, not installed, not seen in game.
DLL AND BUNDLE MUST GO TOGETHER: unity/Build/smoker.bundle (e7d57092) still has the old clips (both starts 5.40).
1. Once the cigarette is in the mouth the hand does NOT touch it before it is lit (Joel, 2026-11-30 and 12-01; a hold built from a pasted brief "looks so
   weird": removed, don't build it again). PackStart.reach(): the right hand rests, then straight to the shield: Joel on the GIFs: "PERFECT".
   Cause of the old look: join_out() aimed at the light-up's pose at 1.22 s, on its way out of a grip never taken.
2. Hang time (Joel: "weird hangtime"): the light-up starts at STOWED 4.30, under the pack's last second; the left hand goes from the pack's pocket to the
   lighter (L_JOIN). No hand in view for about 0.5-0.6 clip s (0.4 s in game; was ~1.7).
3. The bump (Joel: "more physics", then "thump *THUMP*"): HIT1 0.42, HIT2 1.18, the B_* springs: wind-up, hit, both hands give, recoil, ring; the lid
   flaps (PackLid keys), the cigarette is thrown, overshoots, settles. The pull's one clap has the ring, lid and throw, not the wind-up. Not heard:
   SmokerPackSound 5 (the taps) has no recording.
4. The pull (Joel: "too quick ... the hands dont go fully down"): it was sped up 1.19x so one PackSeconds fitted both. Now at its authored speed
   (PULL_END 6.40) with its own PULL_STOWED 5.40 = Ignition.PullSeconds. ClipLibrary.RollPackStart rolls the start in SmokePatch (Starting), before the game
   reads the use time; WithPackStart only reads it.
5. Golden: straight to the reveal's open pinch (golden.TAKE_OPEN); its opening (the V letting go of a cigarette it never held, the same touch) is skipped and the
   light-up begins GOLD_CUT 0.60 sooner (Ignition.GoldenCut, off GoldenExtraSeconds). Found only by LOOKING at the render: the numbers had passed it.
CHECKED OFFLINE with the code as it is (packlab/reach/chk.py): the pull (disposable) and every golden (disposable; both starts) on the 3 grips; the mouth start's
   V and cupped disposable and the 4 other light-ups (b, c, Zibbo, SurvL; 3 grips) with the same pack code (only the pull and the golden changed since).
   The light-up after the join is identical to the plain one, seams <= 0.25 mm, hands overlap <= 0.25 mm (pull's clap 1.0), hand >= 17 mm off the cigarette
   before it is lit (golden >= 2.4 until its pinch takes it), left skin <= 2.6 mm into the pack, 3.7 into the lid. 176 tests.
   Zibbo / SurvL on the new pull, 3 grips: clean (left hand up to 136 cm/s). Not run: two-flick Zibbo / SurvL, goldens with those lighters, two-strike and short on the new pull.
OPEN: the golden's hand waits about 0.8 s at the shield before the lighter comes (as before). Peaks: pull's right hand 113 cm/s going down, golden's left 122.
WHERE WE LEFT OFF, next in order:
a. Joel's word on docs/previews/2026-12-01/ (full_* = the whole start, golden_*, bump_mouth_v). APPROVED 2026-12-01: "all of the gifs look really good right now"
   (straight to the shield "PERFECT"; the thump, the new pull and the goldens approved as GIFs). Keep these motions; next judgement is in game.
b. At home: the bundle build (author.py ... --skip-matches, .work/art_flap2's fitcache; NOT the work laptop's), audit.py, frame_check, then install DLL + bundle
   together (back up the pair; only when Joel says so).
c. In game: the pull's use time (RollPackStart runs in SmokePatch; nothing has run it), the golden's shorter one, cancels in the pack / in the lips, TrueLength.
d. Asked, no answer yet: an audition page of thump sounds (the taps are silent); cutting the golden's ~0.8 s wait at the shield after its reveal.
LAB: packlab/reach/chk.py and full.py (paths are the work laptop's .work/reach; a lab restart costs ~6 min of thumb fits there, Windows throttles it). Write helper
scripts as files, never shell one-liners; faulthandler's repeating dump crashed Python 3.13.

Older passes (2026-11-29 to 2026-12-01 early), moved word for word: docs/briefs/session-notes-2026-11-29-to-12-01.md

## Facts to keep (from the passes before; history is in git)

Props and the bundle (2026-11-30: nothing of the original Nicotine assets left)
- The cigarette, the lighter's flame root and the plain exhale are built in code (PropKit.cs) from PropLayout.cs, the one place
  their numbers live (tools/clips/proplayout.py mirrors it for the previews; PropLayoutTests checks both). The clips animate
  them by name (SmokerCigarette, SmokerLighter/Flame, SmokerCigarette/Ember): renaming a part stops it moving.
- smoker.bundle holds only the clips, Unity's Standard and legacy particle shaders, and three bare carrier materials
  (smoker_opaque, smoker_glow with _EMISSION, smoker_particles) that every material is cloned from. Its internal file is
  CAB-dc20e0eb... (its own name: no clash with another mod's bundle). A DLL and a bundle from before this must not be mixed.
- tools/clips/bundle_clean.py strips and checks a bundle; author.py runs it on every build and refuses an unclean result.
- The 4 base clips in smoker.base.bundle are still Nicotine's motion (the pipeline's reference pose and entry pose come from
  them). Replacing them with the game's own snack clips needs a full rebuild on the home PC (Joel chose to leave it for now).
- Client layout (src/Smoker.Client, one namespace Smoker.Client; folders are only for finding things):
  Core (SmokerPlugin, Backend + Models: the server's config, RaidTracker: raid start/end, Hierarchy helpers);
  Hands (HandsSetup dresses the hands prefab in first and third person; ClipLibrary + ClipRoles: the bundle and which game
  state plays which clip; HandsClaim, UseClock, SnackSounds, ClipLook + BoneSnapshot, GameModels, and the game patches
  SmokePatch, LighterRule, PackEffects); Smoking (SmokeEvents, ObservedSmoke, CigaretteBurn, grips, pace, puffs, TrueLength,
  Ignition, SmokeProbe: F12 diagnostics); Armed (armed smoking, StanceMod); Props (PropKit/PropLayout, CigaretteArt and
  CigaretteLook, tools, pack art, thrown cigarette, falling match and ash); Effects (flame, exhale, smoke, ember); Audio
  (SmokeAudio, Sounds, the WAVs). LighterRule also patches player types from assemblies loaded later (Fika). Unity objects:
  compare with == null, never ?. or ?? (they skip Unity's destroyed check). tools/README.md maps the tools.
- Server: PackItem (a pack as a smokable food item), PackDescription (its text, pure and tested), SmokerContext (config.json:
  upgraded in place with the old file kept as config.json.bak).

Squash and frames
- EFT squashes the first-person hands along the view (Player.RibcageScaleCurrent: 1 at FOV 50, 0.79 at 65, 0.65 at 75). FRAME ORDER: animator
  events, Update and the arm IK see UNSQUASHED hands; FirstPersonStrategy.ApplyFovAdjustments squashes after the IK in LateUpdate and it
  is taken off at the end of the frame; onBeforeRender sees the squash. Never measure drawn size or place in an event: TrueLength.Remember.
- TrueLength undoes it on the cigarette every frame (8.25 cm drawn). Grip anchor 0.029 in BOTH preview.CIG_ANCHOR and TrueLength.GripZ; clips
  are authored at squash 0.79. A DLL and a bundle that differ in this must be installed together.
- "right hand jumped ~47 cm" at a light-up's frame 0 is off screen (the weapon swap). Other jump lines with 0 cm of the hand's own move are
  the view turning. The line's clip time is normalized.

Grips and lips
- One grip per cigarette (SessionGrip, by pack:number; F12 Force grip isn't remembered). Clips per grip: suffix _pinch / _cupped, V plain.
  canon_roll: in the lips the cigarette lies the same way round whatever the grip (the golden pinch's).
- V fingers sit at the filter/paper join; pinch and cupped are Tools.GRIPS_FITTED (glove skin). Cupped comes level to the lips and the lips
  raise it (lips_track). Pinch/cupped light-ups run LIGHT_DELAY 0.3 s later. Regrips happen at the lips (grip_library handoff).
- CigaretteBurn.MaxBurn 0.64 keeps the ember 1.2 cm off the fingers; burn is by share of the smoke (BurnPace), not by its length.
- Don't change without asking: the cigarette's place in the lips, the shield pose, the deeper V. Settled: the Zibbo's ring and little fingers
  stay curled under the case (reaching them put the wrist past comfort).

Light-ups, golden, discards
- Thumbs are natural (grasp.touch limits); thumb_grip moves the tool in the fist. Track(flow=True) for light-ups only. Zibbo lid-close flip
  (560 deg/s; SurvL 477) is the flick Joel asked for. Two flicks: DUD_GAP 0.9 s, never for smokes under 14 s in Auto.
- Golden: one fitted pinch all interlude; LENGTH 8.88 clip s = Ignition.GoldenExtraSeconds, GoldStampU 0.813: copy both after changing the pinch
  or golden poses. Tosses assume pace 0.9. The gold clones the Gold Zibbo's p0 material (deferred; alpha = gloss; DXT5nm: R 1, Y in G and B, X
  in A), rebuilt per raid; the stamp is engraved in the paper's maps; Standard fallback until the Zibbo loads. 1 in 100 per cigarette, from
  pack id + number, stable through re-lights and reloads; the inspect USE TIME must not show it (SmokePatch.Starting).
- Discards: each has its own launch (DISCARD_PUSH), written into SmokerRelease's string by the clip; SmokerRelease is on the frame the fingers let go
  (2026-12-03); no multiplier or randomness.
- Cigarette materials: GameFinish clones the matchbox's p0 material (ash and coal stay Standard: they glow); Standard until it has loaded. This
  bundle's Standard has NO _NORMALMAP / _METALLICGLOSSMAP variants. The paper's texture is cropped as it burns (_MainTex_ST, _BumpMap_ST).
- Smoke light: max(light probes, ambient) + sun by raycast; readings under 0.02 count as unknown (lit Factory reads 0.002).
- Faces layout: the game's front is -y; PackLayout.Frame turns the net 180 deg. Single-cigarette items were removed (Joel: packs only); a variant's
  cigaretteItem is ignored with one log line.

Known and accepted (contact, .work/pass5/cmp_b.txt): grazes <= 3.8 mm, hands 3.3 mm on one frame (1.27 s, V disposable light-ups), press <= 2.4 mm on
the thickest glove, thinnest glove's pinch <= 2 mm loose, wrists a little past comfort in some cupped start-ups and flicks.

Matches (deferred, debug only: F12 "Experimental: matches")
- Ignition.Supported / Counts gate them everywhere; build with --skip-matches (keeps the four match clips' curves; they have the old V grip). Joel's
  match briefs and choices: docs/briefs/matches-and-golden.md. The matchbox strike crowds the left fingers 11-16 mm (2.62-2.83 s): only a design change fixes it.
- Their code looks idle in a release; it is not dead.

Server and variants
- Data-driven variants: docs/variants.md; SmokerVariants (validation), SmokerDatabase (CreateItemFromClone at Preload+80100). Client: Backend.LoadConfig
  blocks at Awake; PackArt postfixes ObjectsFactory.CreateItemAsync with property blocks (pooled models are shared by prefab: restore or they
  keep the last look) and NEVER awaits in the wrapper. JSON fields that only the other side reads look unused in one assembly.
- The owner's systems brief: docs/briefs/2026-11-26-systems.md. Done: variants, sound. Not done: partial cigarettes giving proportional effects.

Not checked: Fika and third person in full (others see one fixed hold and no armed smoking), paces 0.6 / 1.5, an in-game profile, armed clearance
with optics and attachments. Open for Joel: a floor for smokes of 12 s or less.

## What lives in .work (ignored by git; don't wipe the folder)

- art_flap2: the ART folder every bundle build uses, with its fitcache (hours of fits). Rebuild: tools/art, then gameart.py.
- lab, pass4, pass5, pass6: the ARMED grips' fitting scripts and data (left_opt, left_contact, path_gather / path_cache.npz, path_final,
  approach_fit, sweep2, inspect_fit2, look_sweep, roll, gen, fit_*.json). They made ArmedGrip.Fits.cs and ArmedGrip.Way.cs, hard-code paths and are
  NOT in the repo: without them those numbers can't be refitted. pass6/src: the sounds' downloads. Raid logs and captures.
- lab/clearance.py (armed cigarette against every weapon) rebuilds its 1.8 GB cache from the game files when run.
- The pose lab: .work/lab/gold_lab.py (7 min setup; write cmd.py, read out.txt).
- Rollbacks of installed builds: H:/SPTMods/_backups. Worktrees beside the repo: _smoker_golden and _smoker_smoke hold UNCOMMITTED work;
  _smoker_stage3_before is only the old tree it was rendered from.

## Working with Joel

He tests every build in game and reports with screenshots or by ear; the game is the judge, offline checks prove only timing, continuity and geometry.
Short plain updates. Build and check offline; install only when he says so (EFT closed, the pair backed up to _backups, hashes checked after). Commit
and push only when he asks. His private authoring tool is never named or shipped here. Matches stay out of release play.
Solver notes: tool_point returns CAMERA-frame points; hands_overlap caps at max_d; wrist_bend catches folded hands the flex/dev/twist split misses.
Blender: H:/Tools/blender-4.5/blender-4.5.10-windows-x64/blender.exe. The old 80% memory rule (H:/SPTMods/_runcap/run.py) is suspended.
Run author.py in the background and watch it (it exits 3 with stacks after --stall-minutes of silence; use 20 beside EFT). `--check --dump FILE.npz` or
a full build's --dump: compare two dumps to prove a refactor changed nothing.

## Build, install, author

- Client + install: `dotnet build src/Smoker.Client/Smoker.Client.csproj -c Release -p:SptRoot=H:/SPT4.1.X`
  builds and copies the DLL and `unity/Build/smoker.bundle` into the SPT plugins folder. Back the installed
  pair up first; EFT must be restarted to load a new build. (On the work laptop the SPT install is `C:/HUH`.)
- Clips: `dotnet run -c Release --project tools/art -- ART` first (it writes `tools.json`, the ignition tools'
  geometry from `ToolArt.cs`, and the OBJs previews draw), then
  `python -I tools/clips/author.py --spt H:/SPT4.1.X --art ART [--check] [--preview DIR]` rebuilds the bundle from
  `unity/Source/smoker.base.bundle`. Poses and timing live in `tools/clips/style_classic.py` (cigarette, lighter,
  smoking styles, discards) and `style_tools.py` (Zibbo, SurvL, matches, hunting matches); the bundle is
  only ever written by this script (bundle_clean.py then keeps only clips, shaders and the three carrier materials). Its `tools:` line reports any key past a comfortable wrist (`extreme keys`). Read its output: wrist ranges, motion, the `between keys` line (every curve
  evaluated as the game does between keys; it refuses to write if any rotation passes |q| < 0.9), the `shield`
  and `cup for` fits, and the `continuity` lines (every clip boundary the game or SmokeEvents crosses; keep the worst at a
  fraction of a cm and the opposite-sign count at 0). `--preview DIR` renders contact sheets from the game
  camera with the real hands mesh: look at them for any pose change.
- Art: `dotnet run -c Release --project tools/art -- OUT` then `python -I tools/art/view.py OUT` renders
  `CigaretteArt.cs` (textures, meshes) with Unity's winding rule, so a mis-wound face shows as a hole.
- Ignition tools from the game's own models: after the art step, `python -I tools/art/gameart.py --spt C:/HUH --art ART
  --bin src/Smoker.Client/Generated/toolparts.bin` cuts the Zibbo (lid, wheel), SurvL (flip cap, bail), matchbox
  (tray) and hunting card (one match) into parts with the game's UVs, merges their geometry into `tools.json` (the
  clips need it) and writes the part file the client embeds. The game's meshes aren't CPU-readable at runtime, so the
  geometry ships in the DLL; materials never do (`GameModels.PreloadTools` takes the item prefabs' own). The
  part file is game geometry: gitignored, build it locally. Without it the tools fall back to the procedural models.
- Tool clips are fitted on the glove meshes, not the bones (`grasp.py`): the skin is 10-15 mm off a finger's bone line
  and varies by up to ~4.5 mm between tops (`handsurvey.py` measured all 76 hands meshes). Fit against
  `handset.FIT` (the thickest: no top may clip), check `handset.THIN` for the gap it leaves.
- Checks: `author.py ... --check --contact [--only CLIP]` measures clipping every frame (tool in hand, hand in tool,
  hands, cigarette, match) on several hands meshes; `--closeups DIR` writes contact sheets (penetration in red) and
  GIFs. `tools/clips/flamesheet.py DIR` renders the flames (`flame.py` mirrors `FlameFx.cs`: change both together).
- Build without installing: add `-p:DeployToSpt=false` (the default build copies into the SPT plugins folder).

- Matches are on the back burner (Joel, 2026-11-27): build with `--skip-matches` (keeps the four match light-up clips'
  curves from the current bundle instead of re-solving them: the slowest, hang-prone part). Those kept clips still have
  the pre-2026-11-27 V grip (cigarette ~1.5 cm off in the fingers with "Experimental: matches" on); rebuild them only when
  matches come back.
- Stall watchdog: author.py exits with code 3 and every thread's stack if it prints nothing for `--stall-minutes`
  (default 8; tools/clips/stall.py), after an audit run hung silently 35 min in the classic-match light-up (2026-11-27).
  Check long runs' logs while they run; build only the clips a check needs (`--check --only ...`).

Offline checks prove timing, continuity and geometry, not looks. The game is the judge: with F12
"Animation diagnostics" on, the `Smoker:` lines in `BepInEx/LogOutput.log` report every segment choice,
discard start (with its reason and the time left), cancel, release velocity, and any palm jump over 4 cm.

- Sounds: `python tools/audio/master.py SOURCES CURRENT OUT` masters the takes and writes the page to pick from; `apply_picks.py OUT
  src/Smoker.Client/Audio` copies the picked ones. Sources are the freesound previews named in CREDITS.md (<id>.mp3).
- Checks after a build: `tools/clips/frame_check.py` (every frame, three gloves, straight from a bundle, ~10 min at 12 jobs), `light_audit.py`,
  `author.py --audit / --views / --framing / --light-audit`. tool_checks knows only the Zibbo and SurvL.
- Release zip: `tools/release/pack.py` (runtime files only; refuses documents, dev exports and stray files).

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
- Grips: each smoke plays one smoking library (`ClipLibrary.SmokeClips`), picked per cigarette. Segment tables are cached per clip.
  (Segment kinds g / o, the regrips into and out of a library, are still read for older bundles.)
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
