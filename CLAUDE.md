# Smoker (first-person smoking for SPT 4.1 / EFT 0.16.9)

Repo: JoelHauser/Smoker (git remote `smoker`). Work on `fp-animation-polish`; push it to `smoker` `main`
(`git push smoker fp-animation-polish:main`), only when Joel asks. Commit as joel.hauser@gmail.com.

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
d. frame_check on all 72 clips: --only "$(cat tools/clips/packlab/reach2/fc_clips.txt)" (its default list is 13 clips and misses the pulls, pinch and cupped);
   then fc_cmp.py OLD NEW. Run the old bundle through it first.
e. memguard.ps1 stops these checks, never the build, at under 5 GB RAM free, 12 GB commit free, or over 20 GB of ours (Joel's limit). Its paths are
   .work/build6: edit them. The stop itself has never fired. frame_check is the hungry one: ~1.2 GB a job.
Measured 2026-12-02 on the work laptop: chk_full 67 min alone, 100 min beside an author.py check; author.py --check with the SurvL ~45 min, 56 beside it.

## PICK UP HERE (2026-12-02 night, home PC): POLISH PASS (Joel's 13 points), BUILD 7 INSTALLED, NOT SEEN IN GAME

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

## BEFORE THAT (2026-12-01 early): TWO PACK STARTS, BUILT (the bundle in the repo)

Joel (2026-11-30 late): wants BOTH pack starts; "do not ask what I think of an animation, I will sort that out tomorrow". Previews for him
(committed): docs/previews/2026-11-30/ (mouth_v.gif, pull_v.gif, contact sheets per grip, pack_holdmouth_dip.png = the approved still).

1. "mouth" (candy bar): pack.py build_mouth, START = "mouth". Left hand brings the pack up, thumb flips the lid (thumb_open poses in
   pack_poses.json), right hand taps twice under it (clap_r poses), the left hand brings the pack to the mouth in the APPROVED C hold
   (ps.grip) with the pack tipped MOUTH_PITCH 45 down from the cigarette's smoking line, roll 195 (lid up, logo down), the arrangement
   turned with a MOUTH_DIP 10 head dip (style.mouth turns the lips with the dip); lips take it at M_LET, pack straight off MOUTH_OFF,
   the cigarette tips 48-58 deg into the lips' line about its filter (pre-rolled in the pack: no spin), thumb shuts the lid
   (thumb_close), pack away off screen. Right hand: taps, rests at the light-up's first pose, then straight to where the light-up
   takes the cigarette (D + join), as the old draw did. Joel saw the light-up's own first second ("the right hand doing weird
   things") when it followed the light-up from D: don't do that again.
2. "draw" (pull): build_draw = 75b006f's right-hand draw (still the old clap and right-hand lid), authored D_DRAW 6.40 and played
   sped up to STOWED 5.40 (build(..., start="draw") remaps frames, events and the timeline). Clips named <light-up>_pull
   (PULL_SUFFIX), goldens <..>_goldencig_pull. author.py builds both for every light-up (copy_tables copies the check tables).
3. Client: Ignition.PackSeconds 5.40 (= STOWED; one constant fits both starts). ClipLibrary.WithPackStart appends _pull at random
   (F12 Debug "Force pack start": Auto / ToTheMouth / Pull), HandsSetup applies it after the golden suffix. PackModel.Merge: the 19
   other cigarettes are ONE mesh on Fillers (Joel), the spare separate for PutBack. 176 tests pass.
4. Lab (pass9, scripts copied to tools/clips/packlab/pass9): m2.py checks a start on all grips, m5.py the pull, m6.py the GIFs.
   Preview bug fixed: scene0.items(show=['cigarette']) includes the arms (cig_only in dbg2.py).
Measured (m2, mouth): left wrist at the mouth bend 18 (v, pinch) / 8 (cupped); thumb 4.5 mm into the lid as it shuts (its stills
missed by 7-9 mm); L true bend 32 at the draw-off; R 50 on the way down from the taps (v); cigarette 9.6 deg/frame as the pack
swings up to the mouth; the 4.9 cm cigarette step at 0.23 s is the old off-screen bring-up. Pull (m5, sped up): R up to 5.6
cm/frame lifting off the lid, R true bend 56 at 4.0, thumb/fingers 4-5 mm into the lid.
OPEN: tap / lid / draw / close sounds have no recordings (SmokerPackSound plays only 0 and 4): need new takes picked by Joel's ear.
NOT installed, not seen in game.
BUNDLE BUILT 2026-11-30 23:30 (unity/Build/smoker.bundle sha256 ec4238f4..., 46.5 MB, was 28.2): author.py --skip-matches, log
.work/pass9/build_two_starts2.log; 36 _pull clips written, read-back 1e-6; continuity worst 94.50 cm / 22 opposite-sign = SAME as the
installed 18:09 build (flick_b end -> abort, shipped-start swap: not the pack). First build failed writing (no clip slots for _pull:
author.py VARIANTS now has them, matches excluded). Audit from the bundle (.work/pass9/audit_two_starts.txt): mouth L peak 104 cm/s,
the pack's turn 286 deg/s swinging to the mouth; pull R peak 168 cm/s, 522 deg/s lifting off the lid (the old draw sped up 1.18x).
frame_check (.work/pass9/frame_check, V light-ups and goldens, 3 gloves): the pack part is clean except the taps: the right palm
5.9-7.2 mm into the left hand / sleeve at 2.20 s on the thick and thin gloves (the clap pose). Fixed in pack.py (TAP_SHORT: the taps
stop 6 mm short) and REBUILT, IN THE REPO: unity/Build/smoker.bundle sha256 e7d57092..., 2026-12-01 00:13 (log
.work/pass9/build_two_starts3.log). frame_check after it (.work/pass9/frame_check2): the mouth start's hands overlap 0 mm on every
grip and glove; the pull keeps the old clap's 6.6-6.8 mm for one frame at 1.97 s (thick/thin gloves; the installed build has it
too); cupped 3.6 mm at 7.13 s is the light-up's own. Floating 0-3.30 s = the cigarette in the pack (expected).
NEXT: Joel's word on the previews; then install (DLL + this bundle together, back up the pair); then the pull's clap overlap and
speed (168 cm/s), the pack sounds (need recordings he picks), the thumb 4.5 mm into the lid as it shuts.
The DLL must be built WITH this bundle (PackSeconds 5.40): install both together, only when Joel says so (back up the pair first).

## BEFORE THAT (2026-11-30 night): THE CONTINUITY PASS, HALF DONE

Brief: H:/SPTMods/_briefs/smoker-2026-11-30-continuity-pass.md (Joel's, plus what he added during the pass). Lab scripts, poses and the
audit tool: tools/clips/packlab/pass9 (lab.py session, `cmd.py` scripts; see packlab/README.md; the pictures stay in .work/pass9 on the home PC).

INSTALLED in H:/SPT4.1.X and committed as 75b006f: the pack startup + the golden cancel fix (client 8c46dd7a, bundle b4476911, server b4a4fdb5,
MD5; rebuilt from 75b006f byte for byte). Raided once: no Smoker errors; cancels in the pack 3/3, in the hand 2/2, in the lips 1/1 plain; the 2
golden in-lips cancels dropped the cigarette (the fix). Joel: "the pack did look really good". Rollback: _backups/smoker-f9c62ac0-installed-2026-11-30.

THIS COMMIT IS NOT BUILT. Source and bundle disagree (Ignition.PackSeconds 6.40 here, the bundle's light-ups 5.96): never install a DLL from it
without the bundle built with it.

1. SHIELD: SETTLED (Joel: "thats it"; don't change it without asking). tools/clips/shield.py: from his photo (packlab/pass9: the hand beside
   the flame, fingers stacked round its front, thumb along the top), rolled forward and down over the lighter hand, fingers opened a little.
   Wrist true bend 15, twist 8 (he said "make sure the wrist is not tweaking": keep bend <= 24, sideways <= 18, twist <= 38). Clear of the left
   hand on all 7 gloves, also nudged 1.2 mm any way. Left hand untouched.
   TO DO: shield_keys (style_classic: the way in and out, fitted for the old pose; it must come from the taps now, not past the lips),
   SHIELD_OPEN, the Zibbo lid and SurvL cap (Tools.cup_for may move it), then the frame check's real cover number.
2. NEW PACK START (Joel's GIF, his motion reference; our poses and timing). Replaces pack.py's right-hand draw, hand-to-lips placement and the
   two-handed closing (and the closing overlap he saw: the hand went for the lips before the lid was shut). One motion for all grips:
   left hand alone brings the pack up, its thumb flips the lid; the right hand taps the bottom twice, one cigarette rises on the second;
   the left hand brings the PACK TO THE MOUTH and the lips take it; pack drawn straight off, the thumb shuts the lid, pack away; the right
   hand goes from the taps straight to the shield. No grip until lit ("once we have the cig we can use whatever grip").
   Stills done (pass9/p1-p4.py, poses in pack_new.pkl): hold and clap reused, the thumb fitted on the lid's left edge (flip, 0-60 deg) and its
   top (close), misses its spot by 7-9 mm at the ends (tighten). Joel OK'd 1-6 and 9-11 by silence; he asked for 7-8 (pack at the mouth) to be
   the hand UNDER the pack, as in the GIF: the over-the-top hold put the arm across the view at eye height.
   IN PROGRESS: p5.py, the hand under the pack (pack_under.pkl): best so far roll 300 bend 8 but 8 mm into the pack, roll 120 bend 23 at
   2.4 mm: needs a proper skin fit (packfit.solve with pads on the face the palm is under), then Joel's look, then animate.
   Still to design for it: golden (the right hand takes it from the lips for the reveal: unchanged), cancels (before the lips have it: back in
   the pack; after: tossed), the pack sounds (tap, lid).
3. KEPT FROM EARLIER IN THE PASS (in this commit, unbuilt): style_classic Track "away" leaves at 1.2x the move's mean speed, not 2x; V light-ups
   LIGHT_DELAY 0.24 (the lighter hand's approach and ready keys were 0.06 s apart: 104-137 cm/s then a dead stop); AFTER_CUP cupped 1.24 (590-610
   deg/s out of the shield) with the clip lengthened to match, V 0.82; small living motion on both hands through the flame (style_classic.plateau)
   and the Zibbo/SurvL left hand. pack.py: slower lips and lid timing and the support hand giving to the lid, pull and close: mostly REPLACED by 2.
   Measured offline only (audit.py, lab m1.py); the Zibbo / SurvL / golden recheck never ran to the end.
4. CLIENT (unbuilt): FlameFx close light 20 cm / 4.2 (the palm sits 5-10 cm off; 12 cm gave 0.19 against the room light's 0.9), a log of the
   flame's lights and the renderers near it (F12 diagnostics); the pack's inside in the game's shader; F12 Debug "Pack shading test" (removes one
   suspect of the pack's BLACK SPOTS at a time: cause NOT known; asked Joel which pack and where, no answer yet).
5. Preview only, not the game: pack_items drew the 19 others as plain tubes; p5.py's fillers() draws them as the real cigarette (Joel asked why the
   taken one looked different).

ORDER from here: finish 2 (stills of the under-hand mouth pose -> Joel -> animate, with sounds and cancels), shield_keys from the taps, Zibbo / SurvL,
the motion recheck on every grip and lighter and golden, the bundle build (author.py ... --skip-matches, watched), audit.py, frame_check (one job:
EFT is often open; 14 jobs beside it ran Windows out of memory once), previews, install only when Joel says so.

## BEFORE THAT (2026-11-30, work laptop): THE PACK STARTUP (built + installed since: 75b006f)

Every light-up now starts by taking the cigarette out of the pack. Joel approved the motion from the previews ("this looks great").
It is authored and previewed ONLY: NO bundle has been built with it, nothing was installed, nothing has run in game.
unity/Build/smoker.bundle is unchanged (sha 22499a46...). With that bundle the new DLL keeps the old light-up and length
(ClipLibrary.HasPack gates the longer use).

NEXT, in order:
1. At home: `dotnet run -c Release --project tools/art -- ART`, then `gameart.py --spt H:/SPT4.1.X --art ART --bin
   src/Smoker.Client/Generated/toolparts.bin` (REQUIRED again: it now also writes the four packs' boxes; without them no pack is drawn).
2. Full bundle build with .work/art_flap2's fitcache (author.py ... --skip-matches). Do NOT build on the work laptop's cache: a
   full build was started there and stopped, and its fitcache had been seeded from the stale nonsmoking fork.
3. Before installing, dump and compare: the smoking libraries, discards and lower must be byte for byte the old ones, and every
   light-up from STOWED + join on must equal the old light-up. NEVER BUILT with the pack: Zibbo, SurvL, _b/_c variants, goldens as clips
   (golden V and cupped were composed and seam-checked in the lab only).
4. frame_check, then the game. First things to look at there: the pack's squash against the cigarette's true length (the pack is
   squashed with the hands, TrueLength keeps the cigarette at 8.25 cm), the game materials on the pack, variant art, the first cancel.

WHAT IT IS (clip seconds; tools/clips/pack.py, poses in pack_poses.json, fitted on the glove skin by packfit.py):
- Left hand: pack in the palm, thumb up along its side, four fingers on the far edge (Joel's hold). Right hand: thumb on the lid's front,
  index and middle on top, tips it open (85 deg) -> the left hand leans the pack 50 deg and the hands CLAP, the bottom of the left
  fist into the right palm -> one cigarette pops up 44 mm -> the right hand, its fingers opening, comes straight round and takes it in
  the grip it smokes with -> lips -> the same hand folds the lid down -> pack away. STOWED = 5.96 = Ignition.PackSeconds (tested equal).
- V sessions take it in the pinch and put it in the lips with it; their V starts when the light-up takes it from the lips (Joel's call:
  the V's hand overlapped the other by 20 mm in the pack).
- The pinch's take turns the left hand 20 deg ("present" in pack_poses.json): without it the right wrist folded 71 deg, with it 23.
- Always 20 in the pack (Joel), whatever the resource says: 19 fillers + the hands' own cigarette. Gold is the hands' own cigarette, the
  same single 1 in 100 roll, gold from the lid's opening; a cancel puts the gold one back. The reveal starts after the pack is gone.
- The pack model is built in code (PackShape.cs pure geometry, PackModel.cs): the game's packs are one sealed 24-vertex box each. It is
  cut from that box with its own UVs (or the faces layout), hollow, with a collar and thumb cut-out. Works for the four vanilla packs
  and every variant cloned from them (Joel: custom packs keep those dimensions). A pack with its own mesh is NOT drawn (the hands mime).
- Runtime: the clip's SmokerTimeline carries pgrip (pack on the LEFT IK marker), Pack.vis, PackLid.rx, Cig.out; SmokeEvents.TickPack.
  Cancel before Cig.out: the cigarette goes back, lid shuts, hands lower, nothing thrown. After: the usual toss, the lid shuts.
- Sounds: SmokerPackSound 0 out, 1 lid, 2 draw, 3 close, 4 stow, 5 clap. Only 0 and 4 sound (the handle take); the rest wait for takes.

CHECKED OFFLINE (V, pinch, cupped shield light-up with the disposable; V and cupped goldens' seams): two or more fingers on the
cigarette on every frame of pull and carry; hands never overlap; no wrist past the old limits; cigarette hand-over at the lips 0.0 mm /
0.25 deg; 169 tests. Contact left in (NOT accepted by Joel yet): thickest glove up to 4.8 mm into the lid at the lid grip, 4.2 mm left
thumb / palm into the pack, 3.7 mm into the cigarette.
KNOWN, OPEN:
- True wrist bend (style.wrist_bend): left never over 28, right 23-29 at the lid, clap and take. 53 at the lips is the light-up's own
  pose (don't change); 56 for a moment leaving the lips (4.45 s, V and pinch).
- The cigarette moves up to 64 mm in one frame just before the lips (3.97 s, pinch and V): a little fast, look at it in game.
- The cupped hand passes 4.9 cm from the eye leaving the lips. Not compared with the old light-up there.
- A cancel before the cigarette is out probably still uses it up (the game floors the resource), though it is shown going back.
- Other players see no pack. Matches keep the old light-up (kept clips): their use is lengthened with no pack to fill it.
- The pack is drawn as plain card until its item bundle has loaded (GameModels.PreloadPacks).

Working notes: Joel corrects poses fast from stills: show them BEFORE animating. Judge bend by wrist_bend, hands by hands_overlap (point
distances lied twice). Never report a check that wasn't run as passed. The lab's scripts are in tools/clips/packlab (its README).
Previews (game hands, so not in git): work laptop .work/packlab/pack_{v,pinch,cupped}_final2.gif and motion_pinch_present.png.

## BEFORE THAT (2026-11-29 night)

WHERE WE LEFT OFF: 65d4ac6 is INSTALLED in H:/SPT4.1.X (client 25323f06 + bundle f03ec511) and was raided once (.work/pass6/raid3).
Committed and pushed since, NOT installed, NOT seen in game: a cleanup of code and docs (all 52 clips byte for byte the same after it), then
the new shield and the flame's light on the palm (client f9cc36fc + bundle 5f719ec0: install them together). Joel had not yet
looked at the new pose's picture (.work/pass7/fwd5.png row 1, seq_b.png). Frame check: hands 0 clips over 3 mm (was 6), tools 0; the shield
moves faster than before (peak 116 cm/s, was 74); wind cover 81% disposable, 73% Zibbo, 55% SurvL (its open left side). Rollback pair + cfg:
H:/SPTMods/_backups/smoker-0b63db1e-installed-2026-11-29. Commit/push/install only when Joel asks. Briefs: H:/SPTMods/_briefs/.

NEXT, in order:
1. BUG, confirmed in raid3: an armed toss took the cigarette with the hand 27.3 mm off (view offset 27.5 "taken off", against a steady
   5.3) after the camera had turned 18 deg of its own (free look, most likely). ArmedSmoke.MeasureError keeps the offset in camera axes and
   smooths it; a camera turning under it leaves it wrong. Keep it along the squash axis, or only learn it while the camera is still.
2. Never tried: cancelling before the flame, with the cigarette in the lips, or in the golden reveal (all 7 cancels of raid3 were with it in the
   hand, 7 of 7 threw exactly one). A weapon key pressed mid-toss waits, 3.2 s at most.
3. Joel's word on: the new shield and the light on the palm (strength: FlameFx.GlowStrength / GlowRange), the sounds in play, pinch and
   cupped armed poses.
4. Black spots, NOT fixed. Captures of 2026-11-29 (.work/pass6/cap): arms hidden but still casting shadow, the paper is white; arms shown and
   casting none, it is black. Not the glove, not its shadow: a screen-space effect (occlusion) that needs the arm drawn. Asked of Joel:
   one armed smoke with TraceSix on and one off (it replaces the ambient).
5. High ready: drags and inspections WAIT there (verified in raid3); a path round the raised weapon needs a measured pose in that stance.

VERIFIED IN RAID (logs .work/pass6/raid, raid2, raid3): the armed hand 0.0 mm off at the takes (was 5.2: MeasureError), except item 1;
every cancel threw one cigarette (raid2: 5, raid3: 7); the camera's own motion in a gesture 0.0 mm / 0.3 deg (going into aim: 47 mm,
the game's); Stance Overhaul found, a stance change mid-toss dropped one cigarette.

WHAT THE PASS IS:
- Sound: SmokeAudio (own sources, the game's Character mixer group; bots hear nothing), Sounds.cs (levels: one gain), WAVs embedded from
  src/Smoker.Client/Audio. 23 CC0 recordings (tools/audio/CREDITS.md), mastered toward the game's own mechanisms (master.py), the takes
  PICKED BY EAR by Joel (apply_picks.py; page .work/pass6/sounds/sounds.html). Claude can't hear: make a page, let Joel pick. The wheel
  sounds at the click, ignition follows the flame, the catch the ember, draw and exhale the burn. Freesound sources: .work/pass6/src.
- Nothing inherited plays or ships: lighter.mp3 is out of both bundles (tools/clips/bundle_clean.py, run by author.py on every build), the
  synthetic ToolSounds and PlayLighter are gone.
- Shield on all 21 light-ups (2026-11-29, replacing the pose of 65d4ac6: Joel, "too close to the screen ... the end of the cig and the
  lighter in the center of the palm"): shield.py now holds one pinned pose, past the tip, the palm toward flame and eye. cup_for moves it as
  little as each lid or cap needs, never nearer the eye. style_classic.shield_keys is its way in and out, by the right, for EVERY
  light-up, fitted on the skin: the planner must not touch it (it threw the hand 10 cm off in the Zibbo's lid close, and the straight way
  was 25 mm through the left fingers). Rejected by Joel before: palm-up bowls, an open upright hand.
- Flame light on the hand: the old pose showed its unlit back; the palm faces the eye now, and FlameFx has a second point light
  (FlameGlow, 12 cm, no shadows) for it.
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
- Discards: each has its own launch (DISCARD_PUSH); the clip carries the cigarette DISCARD_FLY frames, SmokerRelease hands over, the thrown
  copy goes on from the measured speed and spin, no multiplier or randomness.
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
