# Smoker (first-person smoking for SPT 4.1 / EFT 0.16.9)

Repo: JoelHauser/Smoker (git remote `smoker`). Work on `fp-animation-polish`; push it to `smoker` `main`
(`git push smoker fp-animation-polish:main`), only when Joel asks. Commit as joel.hauser@gmail.com.

## PICK UP HERE (2026-11-29 night)

WHERE WE LEFT OFF: everything below is committed, pushed and INSTALLED in H:/SPT4.1.X (client 25323f06 + bundle f03ec511, together).
132 tests pass, no build is running. NOTHING in this pair has been run in game: waiting on Joel's raid. Rollback pair + cfg:
H:/SPTMods/_backups/smoker-0b63db1e-installed-2026-11-29. Commit/push/install only when Joel asks. Briefs: H:/SPTMods/_briefs/.

NEXT, in order:
1. Copy the raid's BepInEx/LogOutput.log out before EFT is relaunched. Look for: exceptions, "put out by the player" followed by exactly one
   "released", "the camera moved", "deferred: HighReady", "armed: taken from the lips" (layer must be 8), "ended the smoke itself".
2. Joel's report on: cancelling DURING lighting / in the lips / golden reveal (never tried; a weapon key pressed mid-toss waits, 3.2 s at
   most); the shield on the Zibbo and SurvL (hand 2-3 cm further right); the sounds in real play; stances; pinch and cupped armed poses.
3. Black spots, NOT fixed. Captures of 2026-11-29 (.work/pass6/cap): with the arms hidden but still casting shadow the paper is white; with
   them shown and casting none it is black. So not the glove, not its shadow: a screen-space effect (occlusion) that needs the arm
   drawn. Asked of Joel: one armed smoke with TraceSix on and one off (it replaces the ambient). Earlier causes here were wrong.
4. High ready: gestures WAIT there; a real path round the raised weapon needs a measured weapon pose in that stance.

VERIFIED IN RAID (logs .work/pass6/raid, raid2): the armed hand 0.0 mm off at every take, 0.2 at most at returns (was 5.2: MeasureError);
5 of 5 cancels threw one cigarette (3 in the smoke, 2 armed); the camera's own motion in a gesture 0.0 mm / 0.3 deg (3.5 mm once: active
aim); Stance Overhaul found, a stance change mid-toss dropped one cigarette. An older client ran those.

WHAT THE PASS IS:
- Sound: SmokeAudio (own sources, the game's Character mixer group; bots hear nothing), Sounds.cs (levels: one gain), WAVs embedded from
  src/Smoker.Client/Audio. 23 CC0 recordings (tools/audio/CREDITS.md), mastered toward the game's own mechanisms (master.py), the takes
  PICKED BY EAR by Joel (apply_picks.py; page .work/pass6/sounds/sounds.html). Claude can't hear: make a page, let Joel pick. The wheel
  sounds at the click, ignition follows the flame, the catch the ember, draw and exhale the burn. Freesound sources: .work/pass6/src.
- Nothing inherited plays or ships: lighter.mp3 is out of both bundles (tools/clips/strip_audio.py, run by author.py on every build), the
  synthetic ToolSounds and PlayLighter are gone.
- Shield on all 21 light-ups: style_classic.start (every variant), style_tools.cup_keys / cup_for (the approved hand moved as little as
  clears the open lid or cap). shield.py is UNCHANGED: Joel likes that pose. Rejected by Joel: palm-up bowls and an open upright hand.
  Show Joel a picture before any bundle build that changes a pose. Checks: .work/pass5/cmp_b.txt; b/c now have the V shield's one-frame
  3.3 mm finger brush at 1.27 s. Picture: .work/pass6/shield_all.png. Build ~45 min beside EFT (.work/pass5/run.sh).
- Cancel: PutOutPatch (MedsController.Remove: left / right click) -> SmokeEvents.CancelByPlayer (toss, or the light-up's own way of taking it
  out of the lips first); HoldActivePatch keeps the game's SetActiveParam(false) until the toss plays (OUT TO USE leaves for ABORT 0 past
  18% on one such frame). Unlit stays unlit (KeepOut). Armed: use a pack again, or F12 "Throw away cigarette (weapon up)".
- Armed: ArmedSchedule (every cigarette looked at once, early), refitted look / out poses, pinch and cupped hands rolled about the shaft
  (31% -> 11% and 34% -> 17% of the view), a shot puts it back instead of dropping it. StanceMod: Fontaine's Stance Overhaul 0.1.1 by
  reflection, optional; inferred from its code except as verified above. F12 Debug "Inspect now".
- Wear: CigaretteArt.Wear.cs, 8 variants from pack:number. Gold paper untouched. Unseen by Joel in detail.
- The "Capture hand contact" tool is removed: it showed the shadow-only body inside the camera (most of the "camera" report).

LESSONS: run scripts written with the Write tool (heredocs with quotes broke several times); a replace that matches nothing must fail loudly.
A pose fit that scores only coverage finds poses no person would hold. Fits that pass on paper still need Joel's eye.

## EARLIER: PICK UP HERE (2026-11-29 afternoon, polish pass)

Built, 117 tests pass, committed + pushed, INSTALLED 2026-11-29 (hash-checked; rollback H:/SPTMods/_backups/smoker-a741159-installed-2026-11-29), nothing in it seen in game. The set (goes in together): .work/pass4/ready, md5
client 83d6f11e, bundle a5f4d083, server c5583eab (server: item.backgroundColor, new). Installed before: a741159
(98abc920 / 4eb22487). Raid log behind this pass: .work/lab/raid-2026-11-29-b. Commit/push/install only when Joel asks.
- Armed puffs need no hand: ArmedPuffs.cs (tests). Gestures apart: drag / drag out / inspection (ArmedGrip.Way.cs LookAt, LookTurn).
  F12 Debug "Force armed gesture". Interrupted with it in the hand: put back (Rescue) or dropped (NeedsHandNow).
- Black spots, CONFIRMED by geometry, cure unseen: the left glove went through the cigarette to its axis on every reach and return
  (.work/pass4/armed_touch.py). Now ReachAt/HomeAt: stand off, open, on, close. Still a hypothesis: screen-space shadows.
  Debug log at each transfer: material, layer, scale, burn, mm/deg off.
- Shield: the old fit scored blocked directions and a fist in front of the tip won. shield.py v3: palm on the right facing left, the
  tip and flame inside the hollow (Joel rejected a palm square on beyond the tip: "still in front"). light_audit never
  audited the _pinch/_cupped light-ups: pass --only.
- Golden: GOLD_AT 0.93, the interlude has its own releases; a pass key's turn no longer stops in one frame (Track.turn_slope); the
  cupped lips raise about the lips (3.3 mm jump gone). LENGTH 8.88 = Ignition.GoldenExtraSeconds. Stamp unchanged.
- Checks: .work/pass4/cmp_b.txt, goldcmp.py, light_grips2.txt. Left: V shield hands 3.3 mm on one frame (1.27 s); golden grazes <= 3.8 mm
  (was 3.7); every armed sweep is of the weapons' base meshes at the hip.
In-game checklist: armed for 60 s hands off (puffs); Force armed gesture = Inspect in each grip, then aim / fire / reload in the middle;
close look at the paper at each touch (normal, custom, golden); Force lighting variant = Shield with the Crickent in each grip; Force
golden on each lighter. Build note: a full build was ~35 min; tools/clips planner touches the stall watchdog.

## EARLIER: PICK UP HERE (2026-11-29, correction pass, after its install)

WHERE WE LEFT OFF: the pass below is committed, pushed and INSTALLED in H:/SPT4.1.X (md5 client 98abc920, bundle 4eb22487, they go
together; server a2622020 unchanged). NOTHING in it has been seen in game: waiting on Joel's raid. No build is running. 111 tests pass.
Rollback: H:/SPTMods/_backups/smoker-9936769-installed-2026-11-29 (client + bundle together). Copy of the set: .work/pass3/ready.
Brief: H:/SPTMods/_briefs/smoker-2026-11-29-correction-pass.md. Raid log behind it: .work/lab/raid-2026-11-29. Commit/push/install only
when Joel asks.

NEXT, in order:
1. Joel's report, and the raid's BepInEx/LogOutput.log copied out at once (the next launch overwrites it). Look for: exceptions; "armed:
   took the cigarette over" (size must read 1.000, was 1.25; its place "from the camera" should be near (0, -6, 8) cm); "gesture
   interrupted"; "jumped" lines; "cigarette drawn 8.25..8.25".
2. Checklist for the raid: armed in each grip (leave / hold / put back / return, aim or fire mid-drag); pinch and cupped light-ups (elbow,
   withdrawal); double flick on Disposable, Zibbo, SurvL (F12 TwoStrike; cancel between the strikes); 14 s vs 60 s length, armed copy and
   butt size; shader option gone and the look in sun / indoors / night; several in a row with everything on Auto.
3. Least trusted: the armed hand (frame-order model is from decompiled code and arithmetic tests only: elbow, camera-bone frame and the
   squash axis Player.HandsRotation are unproven live) and the cupped startup (see Known left).
4. Open for Joel: a draw sound (none shipped); whether to floor smokes of 12 s or less. Then: pinch on the thinnest glove, grazes, the
   V's 90 deg elbow somewhere in smoker_smoke_1 (never measured before, unchanged), art code review (only skimmed), an in-game profile,
   Fika (others see no armed smoking), visual pass stage 7 (test release build).

Checks of the installed bundle (scripts in .work, not in git): .work/pass3/cmp_b.txt (every frame, 53 clips x 3 gloves, against the
overnight build), light_b.txt, kink.py, flick.py. No hand overlap over 3 mm; double flicks: flame only from the second click in all nine
clips. Build a (9c1affcb) was rejected: Zibbo pinch 8 mm, golden kink 282 cm/s. Right wrist past comfort in 5 clips (12 before).

Confirmed causes and fixes:
- FRAME ORDER (decompiled): animator events, Update and the arm IK see UNSQUASHED hands; FirstPersonStrategy.ApplyFovAdjustments squashes
  them after the IK in LateUpdate and it is taken off at the end of the frame; onBeforeRender sees the squash. Never measure drawn size
  or place in an event: TrueLength.Remember (before render) keeps it. This made armed/thrown copies 1.25 long and the armed palm 16 mm off.
- Duration: burn is by share of the smoke (BurnPace, band 3%), not time left weighted by draws.
- Pinch elbow 125 deg out: grip_mouth pulled the hand level from the right (the old reference frame); now elbow_out is scored.
- Pinch/cupped hand flying: the V's step stretched by LIGHT_DELAY, then planner vias. Now Style.withdrawn; the planner scores the view
  and jerk and keeps vias 0.1 s off keys; a withdrawal key lying in the left hand is moved (style_tools.cleared).
- Double flick: DUD_GAP 0.9 s; new smoker_start_zibbo_b / _surv_b x 3 grips (no golden ones; never for smokes under 14 s in Auto).
- F12 "Game shader on cigarettes" removed (its entry is taken out of the cfg at start).
- Armed: grips fitted on the left glove (left_opt.py -> gen_grip.py -> ArmedGrip.Fits.cs), path swept on 154 firearms. docs/armed-smoking.md.
Known left: cupped reaches the right screen edge (0.96-1.00) and its wrist is 70/13/81 at the lips; grazes to 3.8 mm (68 pairs over 3 mm, 66
of fewer before); cupped press 2.4 mm on the thickest glove; thinnest glove's pinch <= 2 mm loose.
Lab cautions: the lab re-fits the metal lighters on every reload (4+ min); stopping a background wrapper leaves author.py running.

## EARLIER: PICK UP HERE (2026-11-28 night, after the raid on the grip pass)

WHERE WE LEFT OFF (2026-11-29, about 6:06 AM, final push before the PC's shutdown timer): everything is committed and pushed, no
build is running, 100 tests pass. INSTALLED 2026-11-29 09:17, hashes checked; rollback of all three: H:/SPTMods/_backups/smoker-a5807d1-installed-2026-11-29.
NEXT STEP: Joel (files installed: .work/nextpass/ready, client DLL, server DLL, bundle,
together; server restart) runs the IN-GAME CHECKLIST below and reports. Nothing since the grip pass has been seen
in game. Hourly commit and push was for that night only: commit/push/install only when Joel asks.
Open: small contact flags (hands 3.5 mm one frame, cigarette grazes <= 3.9 mm, pinch <= 2 mm loose on the thinnest glove); the
cigarette shader is tuned by numbers only; art code (CigaretteArt, ToolArt) only skimmed; no in-game profile.

Built pair: .work/nextpass/ready (client DLL ceb9cb36, server DLL a2622020, bundle 4bed4aad; they go together). INSTALLED 2026-11-29 (before it: the grip
pass, 986c799b / 3c1fdbeb); unseen in game. Raid log: .work/lab/raid-2026-11-28-night. Joel's own report hasn't come in yet.
From that log: the hand "jumps" on screen with 0.0 cm of hand motion are the view turning (settled); the 46-49 cm ones are off
screen at the clip's start; no Smoker exception; drawn length 8.25 everywhere.
- Armed left hand (ArmedGrip.cs + tests): the old mirror flipped the cigarette's shaft, so the left hand held it back to front
  (pinch palm 8.7 cm BEHIND the eye). Now the right hand's mirror image, swung with the shaft to the corner of the mouth.
- Armed burn: budgeted over the cut-short use, it was 25-41% burnt at the handoff. Now over ArmedSeconds() until the handoff.
- Light-up whips: golden.clear_keys now costs hand speed (SPEED_OK / SPEED_COST). Pinch/cupped 398 -> 215 cm/s at most.
- Loop contact (frame_check, now run on the loops too): "across" hand crossing 13.8 -> 0; V rub and cupped roll thumb poses picked
  by a contact sweep (3.7/3.8 -> <= 2.4); smoker_lower holds the lighter in the fitted grip (5.5 -> 2.8).
- Armed discards (ArmedToss.cs + tests): flick / roll / side, launch from the palm, wrist and fingers together. Added after the
  pair above was built: the DLL in ready/ is rebuilt with each client change (check its md5), the bundle can be older.
- The Zibbo/SurvL lid-close "flip" (560 / 477 deg/s) is the flick Joel asked for: not a defect.
- Unsupported weapon states are listed in docs/armed-smoking.md.
- Bug review (same night), fixed: a burnt butt that could never be tossed (destroyed arm, knife out) blocked smoking (MakeWay: it
  falls for a new one); ArmedSmoke.EndAll was never called (now at raid end); with Smoke duration 0 armed smoking ignored the
  pack's own time. ready/ = client DLL ceb9cb36, server DLL a2622020 (corrupt save kept as .bad). Read for it: ArmedSmoke, SmokeEvents (parts), LighterRule, SmokePatch, Backend,
  Addiction (parts), CigaretteVisuals (parts). Also read: Props, ObservedSmoke, Ignition, ToolLook, FlameFx,
  CigaretteSmoke, ExhaleFx, SmokeSim (first half), the whole server. NOT read: ToolArt, CigaretteArt, PackArt, the rest of SmokeEvents.
  Second round fixed: a failed smoke sim threw every frame in its owners; golden extra time assumed pace 0.85 (F12 allows 0.6);
  one variant's loot/offer error stopped the server mod's load; a half-built tool model stayed visible; match char.
- .work tidied: old, unreferenced items are in .work/_archive/2026-11-28 (MANIFEST.txt lists them; move back to restore). Left
  alone: the worktrees _smoker_golden and _smoker_smoke, which hold uncommitted files.
- Cigarettes in the game's shader (GameFinish.cs, Joel 2026-11-28: "need to look natural in the game world"): paper, filter, filter
  end, band, tobacco and scorch clone the matchbox's material (p0/Reflective/Bumped Specular), maps copied with the gloss in
  alpha (the shader reads it there; ours were alpha 1). Ash and coal stay Standard (they glow). F12 Visuals "Game shader on
  cigarettes" (on) turns it off; Standard until the matchbox has loaded. Thrown butts cast a shadow. UNSEEN: judge indoors, in
  sun, at night with a flashlight, night vision and thermal; log line "cigarettes in the game's shader". The band, gloss
  (GameFinish.Alpha) and the ash/paper join (Standard beside p0) are the likeliest to need tuning.
- Third build (bundle 4bed4aad): cupped return waypoint chosen for the wrist (83/-71/79 deg -> 61/-27/47), the planner scores the
  wrist, the V's entry pose has its fitted grip (press 3.8 -> 2.0). 816 check values: none worse than the second build, 30 better.
  Left: hands 3.5 mm on one frame (V shield, thickest), cigarette grazes <= 3.9 mm, right wrists <= 2 deg past the limits.
- Checks of this build: .work/nextpass/fc.txt, light.txt, framing.txt (138 clip x glove pairs). The thinnest glove's pinch "float"
  is 1.7-2.0 mm against a 1.5 mm line: no thumb move of 225 tried is better on all three gloves.

- Lighting puffs (PuffFit.cs): fitted to the time each light-up leaves (the last puff was cut off in 4 of 15 at pace 0.9 and in
  every armed one). _speed starts at the pace (the first armed smoke's hands were cut off 0.24 s early).
- Armed clearance is measured now (clearance.py, clearscan.py in .work/lab; docs/armed-smoking.md): corner offset 18 -> 30 mm.
- Durations simulated (.work/lab/durations.py): every smoke of 20 s or more has its drags and discard at every pace, longest still
  hold 4.9 s. Settings of 12 s or less leave little or no room for a drag: Joel's call whether to floor them.

- Performance (2026-11-29 morning): thrown butts past 15 m make no smoke (six of them each ran a full plume for 25 s); idle plumes
  skip; the use's time left, the ember, the timeline's clip and other players' flames are looked up once, not per frame; the icon
  key looks at the art files every 5 s at most; ordinal string checks. Turbulence loop ~7% faster on .NET 10 (.work/perf/Bench,
  same checksums); not profiled in game. Falling ash (and the held-back match) dropped at the drawn size, ash keeps its tone.

IN-GAME CHECKLIST (install the three files in .work/nextpass/ready together, restart the server; nothing above has been seen):
1. Armed smoking in each grip (F12 Force grip): the left hand comes from the left, holds the filter, lit end out; three discards;
   the cigarette at the left corner of the mouth; the light-up leaves it hardly burnt; AUGs and M60E4 while aiming;
   Tightest stocks while aiming: MPX/MCX brace and early stock on the MCX/MPX, SV-98 wood (docs/armed-smoking.md).
2. Cigarette shader: indoors, sun, night with a flashlight, night vision, thermal; the band, the ash join, the golden one.
3. Pinch and cupped light-ups on each lighter: no whip, natural wrist as the hand comes back; every light-up ends on a puff out.
4. A thrown butt's shadow; "across" and "adjust" idles; a cancelled smoke; golden on a slow pace (0.6).
5. Knife out with a burnt butt in the lips: lighting another drops it. Log: "cigarettes in the game's shader", exceptions.

NEXT: Joel's report on that list. Joel's decisions: a draw sound (none shipped); whether to floor smokes of 12 s or less. Not
possible offline: optics and other attachments' clearance, other players (Fika), how it all looks. Not run since: SessionGrip
across real weapon switches, interruptions in game.

## EARLIER: grip pass (written 2026-11-28 night, after the grip pass was installed)

Where we left off: the grip pass is built, committed, pushed and INSTALLED in H:/SPT4.1.X (md5 DLL 986c799b, bundle 3c1fdbeb; they go
in together). NOTHING in it has been seen in game. Waiting on Joel's raid. Rollback pair: .work/gripass/*.before (= fd9cdbc).
Briefs (outside this repo): H:/SPTMods/_briefs/smoker-2026-11-28-grip-pass.md (current, verbatim), smoker-2026-11-27-visual-pass.md.
Pinch reference frame: .work/gripass/pinch_reference.png. Commit/push/install only when Joel asks.

NEXT, in order:
1. Read Joel's report and the raid's BepInEx/LogOutput.log (copy it out at once: the next launch overwrites it). Look for "jumped"
   lines ("the view turned against the hands" settles the old hand-snap question), "the bundle has no ... holding it in the V",
   exceptions, "armed:" lines, "cigarette drawn 8.25..8.25".
2. Armed smoking, the least trusted part: no weapon meshes offline, so clearance at the hip, while aiming (wide optics: likeliest
   clip), on the reach and the return is UNMEASURED; the left-hand poses per grip are unseen; one toss only (brief wants compact
   versions of the discards); the brief's list of unsupported weapon combinations isn't written.
3. Leftovers of the checks (.work/gripass/fc2.txt, build2.log, light2.txt): hands 3.5 mm on one frame (V shield, thickest glove);
   one-frame cigarette grazes <= 3.9 mm; V press 3.8 mm in the first 0.33 s (old); thinnest glove's pinch pads > 1.5 mm off in
   parts (reads as floating); wrists past comfort in 27 clip reports (mostly cupped startups and flicks); Zibbo/SurvL lid-close
   left-hand flip 560 / 477 deg/s (in fd9cdbc too).
4. Never checked: frame contact in the smoking loops (frame_check covers only light-ups and discards), framing (author.py
   --framing) of the new poses, paces 0.6 / 1.5, short/long durations, interruptions, consecutive cigarettes and brands, Fika /
   third person (other players get one fixed hold), thrown golden, the engraved stamp at u 0.813 in game, p0's alpha/normal
   assumptions beyond "the material loads" (logged once in game).
5. Puffs have no draw audio: the mod ships no such sound and needs one from Joel.
6. Then the older lists: visual pass stage 7 (brief point 12), test release build + one in-game checklist. Stage 6 is DEFERRED by
   Joel ("don't worry about it right now"); it isn't in this repo.

What the grip pass is (code):
- One grip per cigarette: SessionGrip.cs (by pack:number; F12 Force grip wins and isn't remembered). Clips per grip, suffix _pinch /
  _cupped, V plain: light-ups, goldens, discards, lower. style_classic using / hold / grip_rest / grip_mouth / lips_track /
  canon_roll + rolled / later. GRIPS_FITTED pinch = the reference frame (fit: .work/lab/ok_fit.py). Matches: V only, debug only;
  their kept clips lack the V's canonical roll.
- canon_roll: in the lips the cigarette lies the same way round whatever the grip (the golden pinch's), so nothing turns it to
  show the stamp. One shared read pose: after changing the pinch or golden poses copy golden's "stamp u" to GoldStampU; LENGTH
  (8.22 clip s) to Ignition.GoldenExtraSeconds.
- Cupped startups come level to the lips and the lips raise it (lips_track). Pinch/cupped: lighter hand 0.3 s later (LIGHT_DELAY).
- Crickent light-ups had the hands 21-29 mm into each other (never checked before): shield.py (skin-fitted cup on the final left
  hand), the tool waits for _b/_c, seated carry fingers.
- Puffs: 2-3 draws, LightingCoolTau, exhales between, thicker tip smoke. Discards: flick / roll (was drop) / side, per grip.
- Thrown and armed copies used lossyScale (up to 25% too big): TrueLength.DrawnScale / DrawnRotation. The thrown copy no longer
  hangs a frame, turns about its middle, and a cancel during the clip's flight frames throws it (FinishFlight).
- Armed: cigarette in the left corner of the mouth (CornerOffset / CornerDir), hand path bowed (Bow), session grip fingers, kept in
  the lips until the left hand is free (only death drops it).

Tools and lessons:
- tools/clips/frame_check.py: every frame, three gloves, straight from a bundle (39 clips x 3 in ~9 min at 16 jobs): run it after
  every build; .work/lab/sum.py summarises. .work/lab/look.py renders FP + sides. tool_checks only knows Zibbo/SurvL.
- Full build ~25 min (left-hand fits memoised per run: style_tools._once). Lab: .work/lab/gold_lab.py (~7 min setup; write cmd.py,
  read out.txt), reload.py swaps edited style code in without a restart, build_fc.py gives fcheck().
- Hand snap of 2026-11-27: the palm kept its distance from the eye (1 mm SurvL, 9 mm cupped) while the clip held it still: the view
  turning against the hands, most likely. The log saved as .work/lab/raid-2026-11-27 is really the 2026-11-28 ~15:00 session.
- The client build INSTALLS by default: -p:DeployToSpt=false.
- Everything below this section is history.

## Stage 4b + 5 (2026-11-28 afternoon;): golden animation re-authored, discards reworked

Joel said to carry on through the phases while he was away. All UNCOMMITTED. Builds go to .work/stage4 (logs, audits,
close-ups); bundle backup of the installed stage 3 build: .work/stage4/smoker.bundle.stage3.
- Golden (tools/clips/golden.py rewritten, brief point 7): ONE grip all interlude, the fitted pinch (Tools.GRIPS_FITTED).
  notice (the base's own release, then a pause on its exit path) / take (lips hold it, roll only, pinch closes) / show,
  turn, read / toss: one end-over-end flip in the screen plane (spin about the line of sight), real parabola at pace 0.9
  (G_CLIP = 9.81/PACE^2), 4.3 cm peak, caught 1.2 cm lower in the same pinch / back to the lips / ends on the base's
  resting pose (join_time) and holds it while the base replays its rise. LENGTH 7.26 (Ignition.GoldenExtraSeconds).
  clear_keys(): a via key per move that would bring the right hand within CLEAR_* of the left hand, its tool or the
  cigarette in the lips (time-dependent obstacles). Results (lab, real contact checker, 3 gloves, Zibbo + SurvL):
  (every 3rd frame only; the Crickent goldens were never contact-checked; the thickest glove presses over 1.5 mm on all
  held frames; the toss in the air is in no grip phase) held phases 0 float frames (was 63/115), press <= 1.9 mm; no hand-hand / hand-tool frames; the only flags left are the
  base clips' own known one-frame grazes (1.1 s release, ~11.7 s take). No wrist flips (358 deg/s max), wrists in limits.
- Stamp moved: CigaretteArt.StampCentreMm 4 -> 13 (the pinch's fingertips reach 3.6 cm from the filter end and covered
  it); GoldStampU 0.055 -> 0.07 (the read poses' stamp side: 0.076 for four light-ups, 0.048 for one).
- Discards (style_classic.flick + Props.ThrownCigarette, brief point 8): each discard has its own launch
  (DISCARD_PUSH: finger push in camera m/s + spin), the clip carries the cigarette DISCARD_FLY (3 frames) in the air on
  it and SmokerRelease fires then; the client's thrown copy continues from the measured speed/spin with NO multiplier
  or randomness (was x1.5 + random push/lift/spin for every toss). Launches: flick 2.9 m/s ahead level 1100 deg/s; drop
  falls; side 2.3 m/s right 650 deg/s. Wrist past comfort fixed (toss dev -12/-14; side cock no supination). After the
  flight the hidden cigarette stays parked (snapping back to the hand flipped a rotation curve, |q| 0.77).
- Lab: scratchpad glab/gold_lab.py, a command-file server holding the style (5 min setup); not durable.
- BUILT + INSTALLED 2026-11-28 ~15:45 (build5.log; bundle 0eb23bf3, DLL f82c7473, hash-verified in H:/SPT4.1.X; the
  pair in .work/stage4/installed-before is NOT pre-session: its DLL is the stage 4a build; rebuild 6e6b14b for that). clear_keys also costs turn rate (TURN_OK 400): the first planner
  pass made 633 deg/s wrist turns in the Crickent golden; now <= 386 everywhere. Stage 6 (private tool) done in its own
  repo; stage 7: both test suites pass (77 / 38), test release zip = 3 runtime files only (tools/release/pack.py). 77 tests pass. Not seen in game. Joel's in-game checks: Force golden (take, read, toss and catch, back to lips) on each lighter; each discard
  (Force discard variant) -- the thrown cigarette must leave exactly as the hand shows. Then stage 6 is the private tool
  (not this repo) and stage 7 regression + test build.

OPEN (visual pass is not finished):
- Unseen in game: 4a, 4b, 5. Stage 2 and 3 in-game reports never came in.
- The p0 gold is unproven: its alpha/reflection and normal UVs are assumed (golden_render.py encodes the same assumption).
- Stage 5: "roll into flick position" not built; discard clips not contact-checked after the rework; armed discards unchecked.
- Stage 7: only unit tests, the pack listing and the checks above. Not done: continuity review, consecutive cigarettes and
  brands, interruptions, short/long durations, other F12 paces (tosses assume 0.9), third person/Fika, before/after set.
- Not re-run: light-up framing with the new golden (framing1.txt predates most of it).

## Stage 4a (2026-11-28 morning): golden material

WHERE WE LEFT OFF: the golden MATERIAL half of stage 4 (brief point 6) is done, UNCOMMITTED, and its DLL is INSTALLED in
H:/SPT4.1.X (2026-11-28 09:15; the build installs by default; no backup was taken: the previous DLL is a HEAD build,
stage 3 never changed the client). Bundle unchanged (= stage 3's). 77 tests pass. NOT seen in game. NEXT: the golden
ANIMATION re-author (brief point 7; golden.py + style; its interlude has a right wrist past comfort at 6.1 s), then
stages 5-7. Joel's in-game check for 4a: F12 Force golden, read the stamp, look at it in daylight, indoors and in a dark
room by the lighter's flame; the log line "golden cigarette finish: the game's gold (...)" must name p0, not the fallback.
- Last night's raid (23:14-23:22, after the stage 3 install) played every lighter (8 Zibbo, 3 SurvL, 5 Crickent) and armed
  smoking end to end; no errors. Its "hand jumped" lines: frame-0 ~47 cm (off screen, known), flick_b/Zibbo/lower (off
  screen); the two ON SCREEN ones (smoke_cupped at normalized 0.25, start_surv at 0.52) fall where the authored hand is
  dead still (scratchpad palmspeed check), cause UNKNOWN. Not shown to be the camera: the cupped jump ends
  moving toward that clip's authored rest, so a runtime segment jump/blend is the likelier suspect. Investigate. Note: the jump line's clip time
  is NORMALIZED (state.normalizedTime), not seconds. Joel gave no verbal report.
- What changed: the stamp is ENGRAVED in the paper's own maps (CigaretteArt.Gold.cs: GoldSurface height/recess/rim/tone
  at 1024x2048, ~41 texels/mm; letters cut 0.035 mm with sloped walls, a graver-line frame, the two rings V-cut; brushed
  grain). The floating decal (GoldStamp object, StampMesh, slate-blue GoldStamp texture) is gone. Why it could go: the burn
  CROPS the paper's texture (_MainTex_ST), it never squashed it; the burn now crops _BumpMap_ST too.
- The gold is the GAME's: ToolLook.GameGold clones the Gold Zibbo's material (p0/Reflective/Bumped Specular: _SpecColor
  (1, 0.79, 0.43), _ReflectColor, _Cube; DEFERRED pass, so scene probes and GoldReflections apply) with Smoker's maps:
  paper albedo like the Zibbo's body (0.46, 0.37, 0.05), alpha = gloss (field ~0.42 as the Zibbo's 0.39, cut floors
  ~0.10, worn rims brighter); normal map DXT5nm (R 1, Y in G and B, X in A) as EFT's lighters_n2; Texture2D linear.
  Fallback until the Zibbo loads: Standard metallic, stamp in the albedo only, because this bundle's Standard was built
  with NO _NORMALMAP/_METALLICGLOSSMAP variants (checked in the bundle: keyword maps are dead). Rebuilt per raid
  (the Zibbo's material dies with the raid bundles). Maps prewarmed on a worker thread in PreloadTools (~0.1 s in .NET).
- The flame already has a real point light (FlameFx): the dark-room look is real lighting, no faked emission.
- Renders: tools/art/golden_render.py (rewritten: p0-like gold, alpha scales reflection strength, normal map, lights
  daylight / dark_lighter / indoor, views incl. fp_scale = the stamp at 22 cm at the game's pixel density). At fp_scale
  the dark cut letters read in daylight and indoors; approximate, the game's probes decide.
- Brand/filter: filter is the cork print in antique gold on the same shader (flat normal, gloss ~0.22); band dark;
  ash/ember/scorch unchanged (normal). Size, contacts and burn untouched.

## Stage 3 (2026-11-27 night): lighter thumbs, shield, lighting flow

WHERE WE LEFT OFF: stage 3 committed + pushed to Smoker main (fc82990) = installed build. Waiting on Joel's
in-game report (his checklist: each lighter via F12 Force tool + _b/_c variants; natural thumbs; Crickent wheel roll + lever
held; Zibbo strike/flick/snap; SurvL thumb on the button; shield reads as a cup with flame + tip visible; one smooth motion
into smoking). Stage 2's in-game report is also still outstanding. Then: fixes from both reports, then stage 4 (golden
material + re-authored golden animation; its interlude has a right wrist past comfort at 6.1 s), stage 5 (discards; the
flick's right wrist is past comfort 0.93-1.27 s), stage 6 (private tool, not this repo), stage 7 (regression + test build).
Temporary worktree H:/SPTMods/_smoker_stage3_before (before renders): remove with Joel's OK.

Bundle INSTALLED 2026-11-27 ~23:30 in H:/SPT4.1.X (hash-verified; DLL unchanged = 4dc2da6's); rollback
.work/stage3/smoker.bundle.stage2. Built with --skip-matches (final log .work/stage3/final.log, audit final.txt). Not seen in game.
Faster checks now: `--check --lightups-only`; grasp fits judge candidates on FIT_THREADS (default 8) threads (1.8x, same results).
Known: two one-frame right-hand grazes of the cigarette 0.2-0.3 mm past the 3 mm limit (1.1 s release, 4.5 s take). Joel's in-game report on stage
2 never came in; he asked to start stage 3 anyway.
- New tool: tools/clips/light_audit.py (`author.py --light-audit FILE`, or standalone on any bundle): thumb joint bends,
  speed jumps / dead stops / wrist flips (on screen only), flame-tip, wind cover by each glove, camera turn. Before numbers:
  .work/stage3/before.txt (the 4dc2da6 bundle); latest after: .work/stage3/after5.txt. Before previews .work/stage3/before_prev
  (rendered from a HEAD worktree H:/SPTMods/_smoker_stage3_before: remove with git worktree remove when done).
- Thumbs: grasp.touch has natural limits for the thumb (THUMB_EASY 35/45, THUMB_HARD 55/62, THUMB_BEND_COST, NEAR_COST for
  swept frames; cache keys touch v8/v9). Tools.thumb_grip moves the tool in the fist (palm re-solved, tool kept where it
  was) for natural reach (natural_reach: bone-level grid), then seat + hook again. Crickent: real mechanism now
  (Tools.light_thumbs: pad rests on the wheel, rolls over it, holds the gas lever; crickent_part = the client's procedural
  lighter; Classic.light_thumbs is the old hand-set fallback; Classic.light_grip carries the refit grip into the clip).
  Zibbo/SurvL: ZIBBO_GRIP / SURV_GRIP env (default on). Result: 0 thumb frames > 60 deg anywhere (was 146/141/55).
  Open: Zibbo/SurvL resting thumb can't reach the case side naturally (lifts relaxed beside it); SurvL button pad ~11 mm
  off the lever centre (pressing, skin -1.1 mm): judge in close-ups / game.
- Flow: Track(keys, flow=True) for light-ups only (smoking library untouched): out/linear ease in, sin^2 arcs, Catmull-Rom
  pass keys, constant-rate orientation (slerp_hand/turn_part), kind "away" for letting go (keeps the immediate exit).
  rise_pass() and r_wait_keys carry part of the big turns. style_classic.life(): ~1 mm left-hand drift (ends exact).
  Result: speed jumps 153 -> <=66 cm/s, wrist flips 756 -> <=343 deg/s, no dead stops, end -> smoke f0 exact.
- Shield (fit_shield): wind-cover term (SHIELD_COVER_W), deeper cup option SHIELD_CUP, wider search. Cover right 34 -> 61%,
  both 62 -> 87%; right glove 1.2-1.5 cm from the flame, 0.2 cm from the cigarette, touching the left glove (check renders).
- Runtime: nothing in the client fights the light-ups (LookWithClip adds no turn, flame body-up matches authoring).
- Contact check (after4) found at 1.10 s left index in right palm (4-10 mm), right middle in the cigarette (3-4 mm), Zibbo
  left thumb on the cigarette at 4.0 s (3.4 mm): fixes in the after5 run (step aside 6.2 cm, "away" release, snap starts
  lower: away = (-0.014, -0.042, -0.008)). NEXT: read after5 (contact + audit), close-ups, full build (`--skip-matches`),
  install when EFT is closed (DLL unchanged by stage 3 so far: bundle only), Joel's in-game checklist.
- Wrist-comfort lines in the build log for smoker_flick (0.93-1.27 s) and the golden interlude (6.1 s) are stages 5 / 4.

## Current state (2026-11-27 evening; stage 2 handoff)

Committed + pushed to Smoker main as the 2026-11-27 commit ("Visual pass stage 2: ..."). INSTALLED in H:/SPT4.1.X at
16:08 (client + bundle hash-verified; server = the 11:30 build, unchanged since), 74 tests pass, NOT run in game yet.
Joel is testing it in game next; his report decides stage 2's sign-off.

### What Joel asked for today, and where it stands
1. Brief "matches / framing / armed smoking" (done, installed):
   - Matches held back from release: Ignition.Supported/Counts gate both match tools behind F12 Debug "Experimental:
     matches" (Ignition.MatchesDefault = false); Choose, HasLighter, ForceTool, observed players all go through it. Server
     text "Needs a lighter". tests/ReleaseScopeTests. Match clips/art/scripts kept. MATCHES ARE ON THE BACK BURNER: build
     with `--skip-matches` (see Build).
   - Framing: LIP_DIR_LIGHT 0.22 -> 0.34 (light-up tip/flame 0.70 -> 0.67 of the screen from the top at FOV 65), drop +
     side-toss let-go raised. Golden AIM_Y raise tried and reverted. `author.py --framing FILE` (framing.py) measures it.
   - Armed smoking prototype (F12 Experimental "Smoke with your weapon up", off by default): ArmedSmoke.cs,
     docs/armed-smoking.md, clip event SmokerHandoff (build.py). Unrun in game.
2. Visual-quality brief: H:/SPTMods/_briefs/smoker-2026-11-27-visual-pass.md (kept OUTSIDE this public repo: its points 9-10
   are about Joel's private creator tool; never name that tool here). Stages, in Joel's order:
   - Stage 1 audit: DONE. Stage 2 grips + grip changes: DONE offline, installed, awaiting Joel's in-game report.
   - NEXT: stage 3 = lighter thumbs (each tool's own mechanism; Zibbo wheel readable, ~90 deg thumb bends), the shield
     hand (a real cup round flame + tip; it covers 69% of the centre box now), lighting flow (velocities, pauses, flips).
   - Then 4 golden material + re-authored golden animation (golden still uses the FROZEN bone-built pinch,
     Tools.cig_grips_bone, on purpose), 5 discards (contact is fine; toss wrist dev 46 at 1.07 s and drop twist 100 are
     pre-existing; release timing/throw matching), 6 creator auto-cigarette + pack wear (private tool repo, not here),
     7 regression + test build.
   - Joel's in-game checklist for stage 2 (given in chat): Force grip V/Pinch/Cupped; each looks held; at the lips the
     filter goes in with fingers just off the lips (V thumb off the filter, pinch no knuckle, cupped reads as cupped);
     the lips handoff at the start/end of pinch/cupped smokes; burn-down stops clear of the fingers.

### Stage 2 as built (the facts to keep)
- V: CIG_GRIP slid 1.5 cm along the shaft (fingers at the filter/paper join, ~1.3 cm of filter free) + thumb refit
  (grip_v.py). Grip anchor 0.014 -> 0.029 in BOTH preview.CIG_ANCHOR and TrueLength.GripZ (TrueLengthTests updated);
  CigaretteBurn.MaxBurn 0.85 -> 0.64 (ember 1.2 cm clear of the fingers). DLL and bundle must ship together.
- Pinch + cupped: Tools.GRIPS_FITTED (grip_fit.py, glove skin, thumb + index pads pressing ~1.2-1.6 mm on the default
  glove; GRIP_SPREADS 0, used by grip_library). Fitted with the HAND's direction (palm -X); the first fits used the curled
  index's last bone, which points back at the palm, and came out reversed. grip_fit.py now checks the lit end in the palm
  frame independently (pinch: out past the fingertips; cupped: back into the palm).
- Grip changes: re-grip AT THE LIPS (grip_library `handoff`: the lips hold it, "pose" + SmokerLips; the hand passes a
  relaxed open pose between grips; HELD_UNTIL 0.86, TAKEN_AT 2.04, HANDOFF 3.2 s).
- Grip-library mouth search: wide lip directions, 12 deg view cones (was 22: forced 125 deg twists), hand bones >= 2.4 cm
  from the lips, lip direction <= 25 deg off the V drag's (mouth_probe.py explores this offline). Comfort waypoints on
  every grip-library drag (`waypoint`). "across" idle direction eased (wrist 76 -> 68).
- Gate results (.work/audit27/after6.{txt,log}, views6/grips_after.png): 0 float frames on all three gloves for every grip
  and handoff; clipping only glove press (<= 2.3 mm); fingers to the lips: V 5.8-9.5 mm, pinch 3.8-7.8, cupped 3.3-4.4
  (open item: its index lies along the filter). Pinch 1 frame at deviation 41 (limit 40).

### Tools added today (tools/clips)
- `author.py --audit FILE` (grip_audit.py): per clip phase and glove (default, thickest, thinnest): clipping, supporting
  fingers and where on the shaft, float frames, nearest finger to the lips, skin over the filter.
- `author.py --views DIR` / `python -I tools/clips/grip_views.py --spt ... --bundle B --out DIR --label before`: FP camera
  + side close-ups of the grip moments (from a build, or from any bundle as "before").
- grip_fit.py (pinch/cupped skin fit; env GRIP_ONLY, PINCH_OUT, GRIP_FREE, GRIP_PRESS), grip_v.py (V), mouth_probe.py.
- framing.py (`--framing FILE`). Build also prints every clip's frames past wrist comfort with their segments.

### Build rules learned today
- `--skip-matches` for every build until matches come back (keeps the four match clips' curves from the current bundle;
  they still have the old V grip, ~1.5 cm off in the fingers with the experimental setting on). A full build is ~7 min.
- Stall watchdog: author.py exits 3 with every thread's stack after `--stall-minutes` (8) of silence (stall.py); held()
  and the match hand searches count as progress. Watch long runs (Monitor), never just wait. A check that only needs some
  tool clips: `--check --only smoker_start_zibbo,smoker_start_surv`.
- Style.held() is branch-and-bound (same poses, proven identical against the previous bundle).

### Earlier today (history)
INSTALLED-then-superseded: the 11:30 armed-smoking build (rollback for stage 2 = session scratchpad
backup-smoker-armed-build + smoker.bundle.before-stage2, temporary; or the previous commit d9e4c2d).

## Earlier state (2026-11-26 night; history)

Installed in H:/SPT4.1.X = this commit (0.2.0 + the cigarette pass + the faces front fix; client, bundle and server
hash-verified; the 0.1.2 install is backed up at H:/SPTMods/_backups/smoker-0.1.2-installed-2026-11-26). Joel's first
own variant (Northline, faces layout) loads in game; its icon showed the back until the front fix below, which has NOT
been seen in game yet. Nothing else from this pass has been judged in game.
Next: Joel's raid against the "In game to check" list below, then the systems brief stage 2 (effects).
0.2.1 (2026-11-27, THIS COMMIT, installed hash-verified): single cigarettes REMOVED (Joel: packs only). Server ignores a
variant file's cigaretteItem with one info line (VariantConfig.CigaretteItem is a JsonElement now); client lost
CigaretteItemArt and the single draw path; ResolvedVariant.Kind gone. Neither installed variant's single id is in any profile
(checked), so nothing breaks. 69 tests.

### Cigarette pass (2026-11-26 late): THIS COMMIT, 74 tests pass, bundle rebuilt, installed, unrun in game
DLL and bundle must go in TOGETHER (old bundle + new DLL: light-up flame ~1.5 cm off the tip; new bundle + old DLL: the
same in reverse). Before/after previews: .work/length/before.png, after.png; reports .work/length/{base,new,build}.log.
- Length at the mouth, ROOT CAUSE: EFT squashes the FP hands prefab along its local Z (RibcageScaleCurrent: 1 at FOV 50,
  0.79 at 65, 0.65 at 75); the cigarette inherited it, so pointing into the view (lips) it drew 6.6 cm, across it 8.2 cm
  (true 8.25). Fix: TrueLength.cs sets the cigarette's local scale per axis every frame (onBeforeRender, from the template
  scale: nothing accumulates) to undo it; anchor = grip (1.4 cm from the filter) in a hand, lit tip while alone in the
  lips (clip events SmokerLips 1/0, emitted by build.py wherever props cigarette is "pose"), blended over 0.25 s. At FOV
  65 the anchors coincide; other FOVs: flame still meets the tip, cigarette eases <=1 cm along its axis as the hand takes it.
  Clip scripts use the same model (preview.cig_local/cig_unlocal, choreo.cig_point); mouth() keeps the filter's drawn
  place in the lips exactly (Joel's rule). Rebuilt clips: flicks/abort/lower identical, smoke library only right arm +
  carrier (<=4 mm), light-ups re-solved (Zibbo yaw 90->80, left wrist dev -9->-15; shield cup cost 70.4->79.7, occlusion 0);
  wrist comfort equal or better everywhere; continuity 0.08 cm unchanged. Thrown copy now keeps the true length too.
  Debug log at the end of each smoke: "cigarette drawn A..B cm filter to tip" (should be 8.25..8.25).
- Golden audit: 1 in 100 per cigarette (hash of pack id + cigarette number), independent, stable through the smoke,
  re-lights and save/load (SPT SetInventory keeps item ids; insurance/trader buy-back = new id = new rolls). Fixed: the
  inspect window's USE TIME showed +~180 s when the next cigarette was golden (golden time now only inside DoMedEffect:
  SmokePatch.Starting); key slack = half the 0.001 margin; tooltip explains the odds. Tests drive IsGoldenCigarette.
- Brands: per-brand paper (CigaretteArt.PaperFor: tone, fibre, gloss, one print in the never-burnt 7 mm, tipping-lip
  shadow) and tobacco end (TobaccoFor), cached per brand, Generic/Malboro reuse the template's; filter marks were drawn
  ~3x taller than wide (Mark du scale) - fixed. Single-cigarette items use the brand paper too.
- Faces layout FRONT FIX (installed same night, client only): Joel's first variant (Northline) showed its BACK in the
  icon. The game's front is -y (icon/inspect camera; the vanilla Apollo lid and Malboro base print read upright from it);
  PackLayout.Frame now turns the net 180 deg about the long axis (same template, Joel's art unchanged; slots PlusX/MinusX
  are now left/right of the front). PackArt.ArtRevision 2 forces new icons. Game starters + guide regenerated.
In game to check: lips -> hand with Debug log on (drawn length line), flame at the tip for every tool, each brand's paper
print and tobacco in bright/dim light, a golden pack's inspect USE TIME equals a normal pack's.

### Variant files + single cigarettes (0.2.0): 18faa4e, installed 2026-11-26 night with the cigarette pass
Installed (see the top). Its in-game checklist below still stands.
Data side for variant authoring tools (Joel's private tooling lives outside this repo: don't name it in this public repo,
and never ship any of it). Version bumped to 0.2.0 (tools refuse to install variant files into older Smoker).
- Server: `variants/*.json` beside config.json, one variant per file (SmokerContext.LoadVariantFiles; bad files named in
  the log). New fields: `cigaretteItem` (a second cloned item, MaxResource 1, same variant look/buffs; own loot/trade/item),
  `item` stats (weight/size/prices/canSellOnFlea), `loot.looseLootRarity/maps/containerTypes/bots`, `trade.buyLimit`
  (Upd.BuyRestrictionMax), `gameplay.buffs` (own buzz, Buffs_Smoker_V_<id>) / `durationScale` / `requireLighter` /
  per-cigarette energy/hydration/pain, `retired` (registered, no loot/trade/bots), `dev.testOffer` (1 RUB, logs a warning).
  Bots via injected BotTable. Log lines: bot pools per variant at start, container types per map when loot generates.
- Client: VariantInfo.Kind "cigarette" -> PackArt.ApplyCigarette swaps the pack box mesh for CigaretteItemArt.Model and the
  texture for a composed atlas (paper/tipping/end/band/tobacco; ArtFiles.Pixels) on the pack's own material. Caught +
  fixed: pooled models kept a previous variant's texture/tint when the next variant set none. durationScale scales the
  F12 smoke duration (SmokeDurationPatch); requireLighter per variant (LighterRule).
- Verified on a headless scratch server (copy of SPT_Runtime, port 6979) with two authored variants: 7 kinds, 2 singles,
  nothing skipped, items/locale/`/smoker/config` correct, bot pools added. Trader assorts NOT checked (4.1 profile creation
  is in the web UI). `tools/release/pack.py --variants EXPORT` packs a zip and refuses dev exports, stray files, docs.
In game to check (Joel): single cigarette icon/inspect/world model (unverified mesh swap!), smoking a single, both items'
art, test offer at Therapist, Prapor offer + buy limit, bots carrying it, a retired variant still loading in a profile.

### Visual/authoring pass (2026-11-26 evening): THIS COMMIT, installed in H:\SPT4.1.X (client + server hash-verified, bundle unchanged), 47 tests pass, NOT run in game
Rollback: 3a3d441 (also session scratchpad backup-smoker-3a3d441, temporary). Next: Joel's raid with F12 Animation diagnostics on
(the exhale lines show the light readings) against the in-game list below, then the systems brief stage 2.
Joel's brief (custom-cigarette authoring, visual assets, flames, smoke, performance, cleanup). On top of 3a3d441:
- Smoke root cause: the raid log read `light probe lum 0.002 -> smoke tint 0.06` on every exhale (lit Factory):
  every smoke was drawn at 6% brightness = dark blots. Now SmokeLight takes max(light probes, ambient probe) + the sun
  if a raycast to it is clear; readings under 0.02 count as unknown (SmokeShade, tested); colour never under 55% of
  albedo; the exhale debug line prints all readings. Next raid: read those lines to tune.
- Smoke particles under 1/255 alpha are no longer uploaded (measured offline: 20% of exhale, 17% of tip quads).
- Ember: EmberResponse (two smooth stages, tested) replaces the linear 5.5/s ramp; texture is a wavy soft-edged burn
  line in charcoal (was a crisp orange band); ash end has flat UVs (was polar: radial streaks); ash darker by the coal.
- Paper texture is cropped as it burns (property block _MainTex_ST), not squashed.
- Flames: ribbon + light moved to a "SmokerFlameFx" holder beside the Flame object, so a flame dies down over
  FlameStyle.OutTime after the clip switches it off; catch blooms over FlameFx.Rise; dropped matches get their own
  live FlameFx (was a frozen copy of the held ribbon), mesh freed on destroy. flame.py mirrors all of it.
- F12 Visuals: Ember brightness, Flame brightness, Smoke opacity, Smoke brightness.
- Variant art: look.packLayout "faces" (PackLayout.cs: Smoker's own six-face UVs on a replacement box, 4.4x the
  atlas's resolution), packNormal, packGloss, paperTexture, filterTexture, filterEndTexture, bandColor (ArtFiles.cs
  loader; server validation tested). Guide: docs/custom-cigarettes.md; templates: tools/art/packtemplates.py ->
  docs/templates (game-derived starters in docs/templates/game, gitignored).
- Death ends the smoke (SmokeEvents.Smoking checks IsAlive). Dead CigaretteLook.RibbonMaterial removed.
In game to check: smoke against light/dark walls indoors and out (debug line), ember on drags, flames going out (each
tool), a dropped storm match, a faces-layout pack (needs real art; none ships), death mid-smoke.


The animation build and variants stage 1 below are 3a3d441 (also installed with this commit; NOT run in game yet).
Rollback: session scratchpad backup-smoker-anim-41d1704 (client, server, old config.json; temporary) or 41d1704.
Waiting on Joel's in-game test of BOTH parts below (his checklist was given in chat; summarised here):
- Animation: hunt pop through the torn flap, both match pinches, matchbox reach, golden framing (Force golden), smoke
  ribbon + exhale, one light-up with F12 Debug 'Animation diagnostics' on (jump/flame lines; the ~40 cm frame-0 jump
  is thought to be the off-screen weapon->entry swap).
- Variants: `spt give 6b08abfe0e966668cdd164a1 1` (Wilston Menthol): green icon/inspect while plain Wilston stays
  normal, its description, it smokes with the Wilston cigarette, count + identity survive a restart.
- Stacking: Stacks 1.4.2 raises the vanilla packs' StackMaxSize to 20 after Smoker sets 1 (pre-existing): check that
  stacked packs keep their own cigarette counts.

### Animation build (Joel's 2026-11-26 brief, HANDOFF.md top, + his matchbox-reach brief)
Bundle built from 41d1704's scripts with `--art .work/art_flap2` (log .work/r3/build.log). Checks .work/r3/{m1,m2,h2}
passed. STRIKE_CLEAR 0.03 vs 0.045 gave identical clips: the matchbox strike crowds the left fingers 11-16 mm at
2.62-2.83 s in every variant; only a design change fixes it (strike on the other end of the box, or the left fingers
off the striker side): ask Joel if he judges it wrong. Hunt: the right index/middle tips rest 4.7 mm into the card
1.4-1.9 s (reads as touching in renders; accepted). The committed Generated/toolparts.bin already had the inner flap.
What the build contains: torn-seal hunt flap + pop (gameart.tear_seal, style_tools.hunt_pop, Rig.Flap), glove-fitted
match pinch (fit_match_grip), matchbox pick-turn search + raised elbow (R_HINTS_HIGH), golden framing (golden.py
AIM_Y), SmokeSim smoke, jump/flame diagnostics; details in git history (41d1704 message).
Left: previews Joel asked for (first-person + side, 1.39-2.84 s, before/after; before sheets .work/hunt26/before);
clean-up (`if True:` approach block in style_tools.start_match; remove worktrees H:\SPTMods\_smoker_golden and
_smoker_smoke with git worktree remove; branches wip/golden-framing, wip/smoke are local only).

### Systems brief (docs/brief-2026-11-26-systems.md: verbatim, Joel's decisions at its top)
Stage 1, data-driven variants: DONE (this commit), authoring guide docs/variants.md.
- Server: SmokerVariants.cs (VariantConfig look/gameplay/loot/trade, validation with field-naming messages, stable
  ids), SmokerDatabase (CustomItemService.CreateItemFromClone at Preload+80100, per-variant ConvertPack and
  descriptions, LocationTable StaticLoot/LooseLoot transformers at rarity x base, trader offers), /smoker/config
  route. Legacy packs.ids entries without a variant become plain variants. Verified on a headless server start:
  5 pack kinds, clone served (/client/items, /client/locale/en), config.json upgraded keeping values. SPT serves
  HTTPS on 6969 with zlib bodies (compress POST bodies when probing).
- Client: Backend.LoadConfig (blocking at Awake, before profile items exist), PackArt.cs (postfix on
  ObjectsFactory.CreateItemAsync, packs only; MaterialPropertyBlock per renderer because pooled models are shared
  by prefab; restores vanilla look via PackArtMarker; IconsHash.HashForItem stamp for art changes; NEVER await in
  the wrapper: ObjectsFactory.CreateItem blocks on .Result), variant cigarette look (Ignition.BrandOf), buzz
  (PackEffects, Addiction) and nicotine (addiction gain); Relief treats every owned buff set as ours.
- Example: wilston_menthol, itemId 6b08abfe0e966668cdd164a1 (checked unique), Wilston tinted #8FE0B0, nicotine 0.8,
  rarity 0.25. No art files ship; art goes in BepInEx/plugins/Smoker/art.
Next: stage 2 effects overhaul (phases; partial cigarettes give proportional effects: today relief/buzz/addiction
apply only on a finished cigarette via EffectResidualEvent; relief on foreign effects behind a switch, default on),
stage 3 addiction (separate exposure/dependence/tolerance/withdrawal; raid time + capped offline catch-up, state
has updatedAt), stage 4 audio (ToolSounds procedural + one bundle click today; BetterAudio Character group at 15 m:
check AI hearing; breathing clips must come from Joel or a free licence).

MEMORY RULE: SUSPENDED by Joel 2026-11-26 evening ("take the cap off until otherwise told"); the launcher is optional. As it was: Task Manager memory never above 80%. Every heavy process (author.py, gameart.py, smokeview.py,
any inline script that loads meshes) goes through `python -I H:/SPTMods/_runcap/run.py --log FILE -- <program ...>`:
a Windows job object with a hard commit ceiling (default 4 GB), 5 slots, start only with room, a watchdog at 79%. It
refuses shells (`bash -c`) and rewrites `python` to the real interpreter (the Store alias escaped the job once).
An author.py check peaks ~1.1 GB. No helper agents for heavy work (one ran an unlaunched inline script to 74 GB).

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
