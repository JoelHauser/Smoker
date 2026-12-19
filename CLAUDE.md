# Smoker (first-person smoking for SPT 4.1 / EFT 0.16.9)

Repo: JoelHauser/Smoker (git remote `smoker` at home, `origin` on the work laptop). Work on `fp-animation-polish`; push it to `smoker` `main`
(`git push <remote> fp-animation-polish:main`), only when Joel asks. Commit as joel.hauser@gmail.com.

## SPT 5.0 PORT: STATUS (branch spt-5.0 of the Smoker repo; worktree H:\SPTMods\_spt5\Smoker, from fp-animation-polish 2478567)
Goal (Joel): the smoking experience 1:1 with the 4.1.x build, weapon down AND weapon up.
Target: SPT 5.0.0 BLEEDINGEDGEMODS 64eb88e / SPTushonka 40f94a9, BepInEx 6.0.0-be.86, Il2CppInterop 1.6.25, EFT 1.3.5.1.48982, Unity 6000.5.7f1.
Build: `dotnet build src/Smoker.Client/Smoker.Client.csproj -c Release -p:SptRoot=H:/SPT5.X -p:DeployToSpt=false`; pack:
`python tools/release/pack.py --out dist/Smoker-2.0.0-SPT5.0.zip` (dist/ is ignored). Checks after every build (SPTStudy, SPT5_PATH=H:\SPT5.X):
SPT's analyzer (patchsig can't see ModulePatch patches), tools/jitcheck (0 invalid), tools/inlined.cs Type Method before patching anything new.
ALSO tools/icallcheck.cs <dll> (engine functions 1.3.5 can't resolve; jitcheck can't see them): 2026-12-11 the merged TipGlow
called Renderer.HasPropertyBlock (missing) and stopped on its first frame: no ember. Every new call must be absent from its list.
Install rule (Joel,
2026-12-09): install verified builds yourself whenever EFT AND SPT.Server are closed (hard gate in the same command).

### 2.0.0 RELEASED 2026-12-19 (Joel): tag v2.0.0 on 70974aa (spt-5.0, pushed), GitHub release "Smoker 2.0.0 (SPT 5.0)", NOT marked Latest
(1.0.7 stays Latest for 4.1 players). Asset dist/Smoker-2.0.0-SPT5.0.zip (67 files, no docs): client 28919AC5, server 5189BD38 (same source
as f87ef771, rebuilt against the 12-18 server drop), bundle 8A72FD76. Installed in H:\SPT5.X = release (server backup
_backups/smoker5-server-before-2.0.0-2026-12-19). Next 5.0 changes: 2.0.1 etc. on spt-5.0; 4.1 stays 1.0.x.

### 2026-12-19: the two fixes that went into 2.0.0
Two 5.0-only fixes, both confirmed by Joel's raid log (a temporary per-frame HandoffTrace found them; removed again):
- **Right hand glitching as the weapon comes up** (weapon-up light-up, and a switch to weapon up mid-smoke). Animator.speed is one number
  for the layer and in a blend carries the ratio of the state being entered: the state being left ran at the wrong ratio (light-up's
  0.76 s snack clip under the lower's 1.33 = ~19x; its last ~7 s of lighter stowing flashed past in the 0.3 s blend). VirtualOverride.Tick:
  in a blend the state being left keeps its own clock (Advance from LastCur at curRate), as an override controller plays it.
- **"The cig gets shorter faster"**: a weapon-down resume of an armed cigarette kept the server's 7.4 s use (IntendedSeconds returned -1
  for SmokeSwitch.IsResume): flicked as "almost finished" ~15 s later, or burnt 0.03 -> 0.45 in one drag when Pending was already cleared
  and a new cigarette's 315 s came too late. Now IntendedSeconds gives Pending.Seconds + ResumeRaiseSeconds (4.1's postfix),
  EnsureUseLength uses this smoke's own Resume record, and the burn budgets on Resume.Seconds until the use is set. Log: 289.2 s left ->
  use set to 290.7 s, burn 0.01 -> 0.02 across it.
- Joel's config had the hidden "Inspect now key = Mouse2" (4.1: empty): cleared. Gesture/inspection rates are the same code as 4.1.
Checks: icallcheck missing set unchanged (8), jitcheck --refs 1034 / 0 invalid. Backup of the previous install: _backups/smoker5-before-clean-2026-12-19.
Still to see in game: the clean build (same code minus the trace).

### LEAVING OFF HERE (2026-12-16): STILL 2.0.0, CLIENT DF7FDD3B INSTALLED IN H:\SPT5.X, COMMITTED LOCALLY, NOT PUSHED
Holds everything up to 4.1's 1.0.6. Fixes asked for on 5.0 stay here: Joel, "those changes were specifically for 5.0" (4.1 is untouched; a patch of
two that had been made there is _backups/smoker41-undone-golden-changes-2026-12-16.patch).
Done, each seen in game by Joel unless it says otherwise:
- **Every patch through ModulePatch** (SPT will disable mods that don't: analyzer SPT0014, not enforced yet). Core/SmokerPatch.cs: the base, and
  EnableAll's explicit list in the old PatchAll order (the analyzer must see each one enabled). SmokerTargetPatch: one instance per run-time target.
  SPT0003 on SmokingInteractPatch and SmokingPickupPatch is known: folded bodies, told apart by pointer.
- **Doors with the weapon down** (SmokingBusyPatch): "OpenDoor" asks MovementContext.CanInteract, and 1.3.5's smoking hands count as in an
  interaction ("busy", hand progress 0). Only that answer is cleared. Search skips the check, which is why containers always worked.
- **Golden cigarette lit the hands and close walls** (weapon down, up and down with the puffs): its realtime reflection probe. Removed on 5.0
  (Props/GoldReflections.cs; a 4.1 merge will want it back). It uses the map's reflections.
- **A lit cigarette changed look going weapon down** (golden turned plain): HandsSetup asked the pack again, which already counts the next one.
  ArmedSmoke keeps Golden + Seed, SmokeSwitch.Resume carries them, DressLikeThis hands over the paper/filter/band/tobacco materials.
- **Ember blinking on and off**: TipGlow's _InvFade 1e6 + TowardEye 0.5 mm, so soft particles can't fade the glow. Stopped with that change; that
  1.3.5 flips SOFTPARTICLES_ON mid-frame is inferred. If it returns: NOT DLSS, the clips, the draw list (240/240 frames) or the brightness.
- **Golden "SPT" stamp** the right way round again after 1.0.6's PrintedCylinder (stampU = 0.5 - GoldStampU, round axis flipped).
- CigaretteBurn.CopyLook skips empty property blocks (HasPropertyBlock has no native function on 1.3.5). By code.
To check in game: the clean build itself (DF7FDD3B; diagnostics and two dead workarounds were removed after the last confirmed one), an item off
the ground while smoking, a winter raid. Known noise: get_CurrentScope ArgumentOutOfRange (Inventory Walker's patch).
BepInEx.Configuration.KeyboardShortcut is [Obsolete] since be.86 and still works; Better BepInEx 5.0 now draws both types, so this mod may move.
Backups of every step: H:/SPTMods/_backups/*2026-12-16.

### 2026-12-13: MIRRORED CIGARETTE PRINT FIXED (committed 2026-12-16), STILL 2.0.0
- Creator text on the paper/tipping read backwards: Tube's u is counter-clockwise (right-handed), Unity is left-handed.
  CigaretteArt.PrintedCylinder (u = 0.5 - angle, the u 0.25 face unchanged) for Paper, Filter, Band. Same change as 4.1 (tested there:
  PrintedCylinderTests, copied here; this test project does not build against SPT5.X, as before).
- Client 23dd890b INSTALLED in SPT5.X 2026-12-13 (patchsig ok 44/0/2, jitcheck 1062/0 invalid, icall set identical to 7f3e5855;
  backup H:/SPTMods/_backups/smoker5-client-before-printfix-2026-12-13 = 7f3e5855), unrun.

### 2026-12-12: TWO F12 SETTINGS FROM 4.1 (committed 2026-12-16), STILL 2.0.0
- FIX: the switch is "Show notifications" (key "Notifications" is the first version's and is Config.Remove'd at the end of Awake: it
  vanished from F12). Client 7f3e5855 INSTALLED in SPT5.X 2026-12-12 (patchsig ok 44/0/2, jitcheck 0 invalid,
  icall set unchanged; backup _spt5-study/backups/installed-20261212-2 = 25daac80), unrun.
- Same edits as 4.1 (applied by hand, not merged: 4.1's are uncommitted too): "Smoke info" removed (Config.Remove), "Notifications"
  (default on; off gates SmokeStart.Say, LighterRule.Refuse, RaidTracker's pack note), "Smoke through masks and face shields" (default
  off; on, MouthAccess.Blocked returns null). docs/page/SHOTS.md doesn't exist here.
- Checks: patchsig ok 44 bad 0 skip 2, jitcheck 1062 / 0 invalid, icallcheck missing set identical to the installed a82cab2c (12).
- Client 25daac80 INSTALLED in H:\SPT5.X (backup _spt5-study/backups/installed-20261212-1 = a82cab2c), unrun. dist/ zip not rebuilt.

### LEAVING OFF HERE (2026-12-11, latest): 4.1's 1.0.5 MERGED IN, STILL 2.0.0 (doors/inventory/pickups put the armed cigarette back)
- VERSION RULE (Joel 2026-12-11): the 5.0 build stays 2.0.0 until the official 5.0 release; merges from 4.1 never bump it.
- HandsWatch ported: TryCast for the firearm, Il2CppHelpers.Same for the player, __instance._player (no ____player field injection).
  MovementContext.SetInteractInHands / SetIKInteraction not inlined on 1.3.5 (inlined.cs: no InlinedInto).
- Checks: patchsig ok 44 bad 0 skip 2 (the usual two), icallcheck missing set identical to 7bbeb6fe, jitcheck 1062 / 0 invalid.
- dist/Smoker-2.0.0-SPT5.0.zip (67 files, rebuilt at 2.0.0): client a82cab2c, server f87ef771 (per-cigarette debug lines removed), bundle 8a72fd76. INSTALLED in H:\SPT5.X (backup
  _spt5-study/backups/installed-20261211-3), unrun. No GitHub release for 5.0 (none exists yet). Game check: a door/inventory mid-drag.

### Where it stands (LEAVING OFF HERE, 2026-12-11): 4.1's 1.0.4 MERGED IN = 2.0.0, INSTALLED IN H:\SPT5.X, NOT YET RUN
- Merged fp-animation-polish at v1.0.4 (d0db49e): matches removed, GUID com.mybutthasarash.smoker (OwnSettingsFrom carries
  com.smoker.client.cfg over once), hidden F12 settings, sounds fix, weapon-down effects at the light-up (LightEffects), KeepHidden,
  face covers, junkbox, winter snow/stencil (HandsStencil, GameFinish ash/coal), TipGlow + the armed-copy ember fix, cold breath.
- 5.0 changes on top: TipGlow's Camera.onPreCull through Il2CppSystem.Delegate.Combine/Remove with a kept delegate, its PreCull wrapped
  (nothing escapes native); LightEffects reads ActiveHealthController.HealerDoneEventField (the event's interop field; AccessTools.Field
  returns null on IL2CPP) and Cast<IHealthEffect>(); mesh vertex colours as colors32 arrays (CigaretteLook.ToMesh, BurnTip.Fill: no
  List overloads); SmokeAudio's remade clips KeepLoaded; managedmath (6 sites), structctors (1). keeploaded.py is NOT idempotent: it
  doubled every existing wrap and broke UnityEngine.Sprite.Create (fixed by hand): run it only on files without wraps.
- Checks: client + server build against H:/SPT5.X, patchsig all ok (2 hand-checked SKIPs as before), jitcheck 1062 reachable / 0 invalid,
  implicit array copies all inputs, MedEffect.Residue not inlined. tests/ can't build on this branch (it compiles the 5.0 client); the
  same logic passed 317/317 on 4.1.
- 2026-12-11 later: Joel ran it, NO EMBER: log "the tip glow stopped: ICall ... Renderer::HasPropertyBlock_Injected was not resolved".
  Fixed (GetPropertyBlock only; no block reads back black and is skipped). icallcheck: same missing set as the pre-merge build.
  Client 7bbeb6fe INSTALLED (backup _spt5-study/backups/installed-20261211-2). CONFIRMED IN GAME (Joel, weapon up): the ember
  glows, sounds play, no cigarette jumps (the 12 "armed check: moved by something else" lines are head motion, noise). Log clean.
  Still unrun on 5.0: a weapon-down smoke ("effects given at the light-up" + energy/water/pain relief), a winter raid.
- Installed 2026-12-11 from dist/Smoker-2.0.0-SPT5.0.zip: client 47e74e77, server 26218fd8, bundle 8a72fd76; backup
  _spt5-study/backups/installed-20261211-1 (client, server, com.smoker.client.cfg). NOT RUN: first check Player.log/LogOutput for
  "the tip glow stopped", "HealerDone", "shares its native body", then the ember (weapon up and down), a weapon-down light-up's effects,
  a winter raid (no snow on the pack/cigarette, bigger breath), sounds.

### Before that (2026-12-09 ~22:20)
- CONFIRMED IN GAME on 4fd2f7c6 (= 09e93a6; Joel 22:11 "we got it!"): props build; light-up/smoking/flick play through Playables at
  full weight with the game's timing following ours; the full smoke length (F12 300 s); smoke trails world-space; weapon-raised from the
  first cigarette (armed planned, use 13.3 s, takeover burns ~298 s); the mode toggle (Backspace) switches with one press; the weapon-up
  INSPECTION: the left hand leaves the weapon and pinches the cigarette (IK trace: palm on the steered target from the end of IkApply
  to render, index finger 0 deg off the pinch).
- CUSTOM BRANDS copied into H:\SPT5.X 2026-12-09 ~22:15 (Joel: "we still need the custom assets"), NOT YET RUN: the 11 brands of the
  4.1 install (server SPT_Runtime\user\mods\Smoker\variants\*.json, client BepInEx\plugins\Smoker\art\*.png: pack, paper, filter,
  filter_end, tobacco). They are local content, not in the repo or the release zip. ImageConversion.LoadImage is game-compiled on 1.3.5
  (works). Check: the server's "15 cigarette pack type(s) are now smokable (11 new brand(s))"; the brands at traders/flea; a brand's
  own pack art and paper/filter when smoked. The variant items are clones made by the 5.0 server code: untested on SPT 5.
- NEXT after the brands: the cosmetic list below; then strip or gate the diagnostics; then a 5.0 release candidate.
- Not 1:1 yet (cosmetic, engine functions missing): smoke colour fade, emit cone, texture-sheet tiles, velocity damping/gravity, ambient
  tint, two reflection-probe settings, per-material property blocks (pack art carry-over unconfirmed). Fix = bake into the bundle.
- Diagnostics still in (remove or gate behind Debug before a release): VirtualOverride.Diagnose/Trace, ArmedSmoke "armed check" lines,
  IkTrace (8 traced frames a session), UseClock.ReportMissing, SceneIkSteer (no longer patched, only read by IkTrace).

### What 1.3.5 changed and how the port handles it (each found in game 2026-12-09)
- AnimatorOverrideController can't be made/edited -> Hands/VirtualOverride.cs: the snack's controller keeps playing; a PlayableGraph
  (two AnimationClipPlayables per role: current + next state, since USE crossfades into itself) plays ours over it. Each frame
  (RaidTracker.Update) the clips are set from the hands layer's state; Animator.speed = pace (BaseSpeed) x snack length / our length, so
  the game's exit times match our clips. Use NON-generic handle calls (ConnectInternal, PlayableHandle.SetTime/SetInputWeight).
  AnimatorStateInfo.length already includes Animator.speed: don't divide by the ratio again (StateLength returns it as is).
- The snack's FP controller has ONE layer, "Hands", at index 0 (0.16.9: layer 1) -> Hands/HandsLayers.cs finds it by name.
- AnimationClip.events builds an IL2CPP AnimationEvent array, and il2cpp_array_new answers null for that class; the half-built wrapper's
  finalizer then frees GC handle 0 and crashes the game later (finalizer thread AV, 2026-12-09) -> Hands/ClipEvents.cs reads events one
  by one (GetEventsInternal + PointerToAnimationEvent) and clears them with SetEventsInternal(null, 0). Never let an interop wrapper
  constructor throw.
- UseTime: 1.3.5 doesn't read it through SmokeDurationPatch's getter -> SmokeEvents.EnsureUseLength sets the running MedEffect to
  SmokeDurationPatch.IntendedSeconds (AddWorkTime), and SmokeDurationPatch.BaseSeconds is the 4.1 rule for every other length read
  (armed burn, inspect USE TIME). The player's health is PlayerHealthController (a subclass of ActiveHealthController).
- Left-hand IK (weapon-up gestures): IkProcess is inlined, and the arms are solved in a NATIVE BATCH (Player.EnqueueLocalSceneIkPlayer ->
  ExecuteLocalSceneIkBatch, which recomputes targets from the weapon markers inside the solve -> ApplyLocalSceneIkPostBatch -> IkApply
  -> EndLocalSceneIkLateUpdate squashes the FP hands). Writing the FinalIK solver, its PrepareParallelSolve, or the batch arrays does
  nothing. Fix: ArmedArmSolve = Player.IkApply POSTFIX -> ArmedSmoke.SolveLeftArm then PoseFingers: FinalIK's own IKSolverTrigonometric.Solve on the
  left arm to the steer (computed in the AdjustElbows prefix), bend normal from the elbow goal, palm to the steered rotation.
- Engine functions: IL2CPP.ResolveICall never throws for a missing icall (it returns a stub that throws "was not resolved" when
  called); test with IL2CPP.il2cpp_resolve_icall(name) != 0 (EngineCheck does). tushonka.log lists names only once asked. Interop
  setters of nested types ask for "ParticleSystem+MainModule::..." which the game doesn't answer; ParticleModules calls the
  "ParticleSystem/MainModule::..." native ones directly (simulationSpace, scalingMode, playOnAwake). Cosmetic calls that stay missing
  go through Core/EngineSafe.cs (no-op after the first failure, logged once). PropKit.Ready requires the exhale too.
- docs/spt5-engine-functions-request.md (asking SPTushonka for engine names) is obsolete for the animation; kept for reference.

### Seen in game before 2026-12-09 (still true)
- Bundle (Unity 2022.3) loads and its shaders run on Unity 6; 154 clips load async; MedsController.Setup<T> patch fires.
- Interop AssetBundle has an INSTANCE LoadAll<T>() that beat our extension -> LoadAllOf.
- Folded bodies: CanInteract / SupportPickup share `return false` with ~930 methods: their postfixes only compare __instance.Pointer
  with SmokingFreedom.SmokingHands. Read the load log for "shares its native body" after every change.
- Game noise, not ours: "Fatal|Logger.output|Object reference" at the connection step; "Failed prewarm shot delegate";
  ProceduralWeaponAnimation.get_CurrentScope ArgumentOutOfRange through Inventory Walker's TranslateAxes patch.
- Hands rig identical on 1.3.5 (149 bones): the 4.1 bundle is reused. UnityPy 1.25.4 reads 6000.5 bundles (1.25.3 can't).
- Other moved targets: ItemView.UpdateStaticInfo -> GridItemView; HashForItem inlined (changed pack art keeps its cached icon).
  ~1,900 Unity math sites -> UMath (managedmath). Fontaine's Stance Overhaul is BepInEx 5 only (not on 5.0).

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

## LEAVING OFF HERE (2026-12-11, late): DOORS / INVENTORY NO LONGER DROP AN ARMED CIGARETTE. CONFIRMED IN GAME BY JOEL ("all looks good"), INSTALLED (4.1.X + FIKA), UNCOMMITTED
Player report: "I'll take one out and notice after a minute that it's gone ... caught it dropping to the floor when I opened a door".
Cause (decompiled 0.16.9): a door with an idle weapon goes MovementState.ExecuteDoorInteraction -> MovementContext.SetInteractInHands ->
AnimatedInteractions.SetInteraction, so IsInteractionPlaying -> NeedsHandNow -> Drop() whenever the cigarette was in the hand (drag,
look, ash). Grip doors (LeftHandInteractionTarget) the same. The inventory: the 2026-12-06 "inventory puts it back" fix only covered
an inspect (LookWatch); opening the inventory doesn't call LookTrigger, so the weapon going not-idle still dropped it. Pickups, backpack
drop, bipod, helmet toggle (HelmetRailGear) share SetInteractInHands. Fix: HandsWatch (ArmedSmoke.cs) marks SetInteractInHands /
SetIKInteraction (not the stance's marker) for 1.2 s, plus IsInventoryOpened; NeedsHandNow then puts it back (Rescue) instead of
dropping; and if the game's animation already took the hand (IK weight < 0.95) it goes BackToLips() instead of falling. Reload,
weapon switch, death, covered mouth, a toss under way still drop. Client 14e94d22 (patchcheck ok 29 bad 0 against both installs, tests 317/317)
INSTALLED on Joel's word in H:/SPT4.1.X (client only; rollback .work/install-2026-12-11-doors/) and in H:/SPT4.1.X FIKA (first Smoker
there: the 1.0.4 zip, server a49e8cdd, bundle 8a72fd76, 11 variants, then client 14e94d22; to undo, remove both Smoker folders). Unrun.
Game check: mid-drag/look, open a door (push, pull, grip door), open the inventory, pick something up: cigarette back in the lips.

## LEAVING OFF HERE (2026-12-11 night): 1.0.4 RELEASED (v1.0.4 Latest, d0db49e) + SPT 5.0 PORT 2.0.0 (spt-5.0 dcaa89e) INSTALLED IN H:/SPT5.X
1.0.4 = ember fix (armed copy tracked) + winter (snow off held pack/paper/lighters, cold breath, fewer armed puffs). Zip from pack.py
(67 files) in .work/release/Smoker-1.0.4.zip, notes .work/release/notes-1.0.4.md: client 364cfa9e, server a49e8cdd, bundle 8a72fd76.
H:/SPT4.1.X: 1.0.4 installed from the release zip 2026-12-11 (rollback .work/install-1.0.4), unrun. Forge page not updated (Joel's job). The 5.0 merge, its IL2CPP
changes and what to check first are in the spt-5.0 worktree's CLAUDE.md (H:/SPTMods/_spt5/Smoker).

## LEAVING OFF HERE (2026-12-11 evening, home PC): EMBER FIXED, CONFIRMED IN GAME BY JOEL ("it looks like its working now!"). UNCOMMITTED
Cause: armed smoking Instantiates the hands' cigarette (ArmedSmoke) and that copy's Ash/Ember (p0 surfaces since the snow fix, no
emission) were never given to TipGlow, so no glow once armed (the lips preview copy too). Standard surfaces had glowed by themselves, which
is why it appeared with the snow fix. Fix: TipGlow.TrackCopy(source, copy) in ArmedSmoke, PreviewLips and ThrownCigarette, matching only the
source's own parts, never twice (before it matched every tracked Ash/Ember by name: a thrown copy could glow double).
WRONG THEORY, kept so nobody re-chases it: EFT's clouds at AfterForwardOpaque leaving CameraTarget bound. A one-off screen capture
(BepInEx/SmokerGlowCapture/2026-12-11_10-43-55, crops scored vs glow off) showed the glow arriving at every event tried, AfterForwardOpaque
(after the cloud buffers) included, with or without own matrices. TipGlow stays at AfterLighting (the event confirmed in game).
INSTALLED in H:/SPT4.1.X on Joel's word: dd5fa466 = the fix without the capture (tests 317/317, patchcheck bad 0), unrun. Rollbacks in
.work/install-2026-12-11-snow/ (capture build: Smoker.Client.dll.capture-1910e5af).
Still unchecked in game: drag vs rest across the burn, after ashing, dark/bright, bloom off, golden, thrown copy brightness.

## LEAVING OFF HERE (2026-12-11, home PC): WINTER SNOW ON THE HELD PACK/CIGARETTE. OPEN ISSUE: NO EMBER ON A DRAG
Installed in H:/SPT4.1.X only (client e7fee2e2; the FIKA install has no Smoker). Rollbacks, one per try, in
.work/install-2026-12-11-snow/. Pushed to smoker main, not released.
- FIXED, confirmed in game: snow no longer sticks to the pack, the paper or the lighters (HandsStencil: their p0 materials get
  _StencilType 2 = hands, the game's own value for hands and weapon LOD0; items ship with 1). Snow on the ash: gone in the last
  builds (the ash and coal are now in p0 too), confirmed on the TipGlow builds.
- FIXED LATER THE SAME DAY (see above: untracked armed copy). Was: THE EMBER (the coal's and the ash's glow) DOES NOT SHOW, at rest or on a drag, since the ash/coal left Standard. The glow
  is TipGlow (command buffer, AfterForwardOpaque, Particles/Additive from the parts' emission maps, tint = MPB _EmissionColor / 2,
  soft particles off). The log says it draws ("tip glow drawing (soft particles on, off for it, MBOIT keywords: )"). Builds tried:
  6ad54689 no vertex colours (black); 5f8bdfac colours back, surface Offset +1 (= forward here: hid the glow); e7fee2e2 (installed)
  no Offset, glow mesh 2% larger about its centre - NOT YET SEEN IN GAME. If e7fee2e2 still shows no ember, suspects in order:
  the command buffer's draw not landing in the frame the player sees (EFT/DLSS target), the legacy additive shader's MBOIT passes,
  the tint. The fallback that certainly glows is the ash/coal back on Standard (CigaretteLook.AshMaterial/EmberMaterial) at the
  cost of snow on the ash: one line in GameFinish.DressGlowing (want = standard).
- Tried and failed (details in "Facts to keep", Props): forward queue (TAA static at the tip); stencil stamps under/after Standard;
  writing _DisableSnowMask; an additive second material on the part (soft particles + no vertex colours).
- Also in this push, unconfirmed in game: winter breath bigger (BreathCloud.Cold), armed lip puffs every 16-26 s (Joel: "drags too
  much"). Game crashes (NVIDIA driver, nvwgf2umx) twice right as TraceSix logged it was starting ray tracing, early in the raid
  with a smoke going; Smoker logged nothing wrong. Unresolved; Joel was asked to wait ~1 min into a raid before smoking.

## 2026-12-07 evening: MATCHES REMOVED, SETTINGS HIDDEN, ANGLE 25, MENTHOL GONE, CIGARETTES IN THE REPO. PUSHED + INSTALLED, UNRUN
INSTALLED on Joel's word (built from 14f618d): client d40840f7 + server 7776abe0; then b1c11f8's client 9a7505c2 (Lighter visible in
F12 General; rollback client d40840f7 in .work/nomatch/installed-d40840f7), bundle 8a72fd76 unchanged; Joel's variant files in the
install left as the authoring tool installed them. Rollback (the cleanup build): .work/nomatch/installed-cleanup-build. Curves proven identical with matches removed (.work/nomatch: before.npz vs
after.npz, 154 arrays, 0 different). Tests 309/309, patchcheck bad 0. cigarettes/ = Joel's 11 custom cigarettes, release exports from
the private authoring tool (SPT layout); pack.py includes it by default (trial zip: 67 files, 11 variants). Joel keeps the real brand
names (2026-12-07: "its okay"). In-game checks still open from the cleanup build (doors, Overall tab, raid end), plus: F12 shows only
the seven entries, weapon-up angle 25, no matches anywhere.

## 1.0.0 RELEASED (2026-12-07): GitHub release v1.0.0 (Latest; re-tagged on d61a1be the same night, server start lines at debug level).
INSTALLED from the release zip: client 78038e8c, server 2c5938da, bundle 8a72fd76; UNRUN (first launch moves the settings to
com.mybutthasarash.smoker.cfg). Rollback: .work/release/installed-before-1.0.0. Zip from tools/release/pack.py (67 files, 11 cigarettes), MIT license.
Public repo cleaned the same day: docs/previews, docs/briefs, tools/clips/packlab, zgrip*.py, docs/variants.md, docs/custom-cigarettes.md and
docs/page/SHOTS.md are untracked (still on this PC; .gitignore lists them; the work laptop no longer gets them through git).

## RELEASE PLAN (Joel, 2026-12-07): the final release is 1.0.0, after Joel finishes ALL the custom cigarette models; they ship
packaged with the mod (pack.py; cigarettes/ since 2026-12-07 evening, all 11 done). Not before. Still to settle then: which F12 "Temporary" debug captures ship,
and no real brand names in what ships (his rule for the page and notes). Steps at release: version 0.2.1 -> 1.0.0 (Directory.Build.props,
SmokerMetadata), clean build + patchcheck + tests, pack with the variant exports, short release notes, GitHub release on his word.

## CLEANUP PASS (2026-12-07, after client 37): f4a0564 (code) + f4028c3 (release/docs), PUSHED to smoker main, INSTALLED 2026-12-07 (client 2051d2cd + server 28ab985d, bundle 8a72fd76 unchanged), UNRUN. Rollback (client 37 + its
server): .work/pass22/installed-client37
Built client = client 37 minus dead code, plus: DoorReach one extendable timer per player, PreviewSmoke leaves Active on destroy, raid end
cancels PendingUse and forgets PackRefund / ClipLibrary roll items, FleaSearch warns once. Bundle unchanged (8a72fd76). Tests 320/320,
patchcheck bad 0. pack.py refuses a client without toolparts. Game check when installed: two doors back to back while smoking (left
hand reaches both), Overall tab open/close a few times while smoking, a raid end mid-smoke then a new raid's first smoke.
Scripts and analyzer reports: .work/cleanup (onerefs.py, coderefs.py, hotpaths.py, pyunused.py).

## 2026-12-08 (home PC): PACKS IN THE SCAV JUNKBOX = 1.0.3, RELEASED (v1.0.3 Latest; client 7c3172d4, server 4de50339), INSTALLED 2026-12-09 (rollback .work/install-1.0.3), not yet run
Joel: cigarettes are food now (PackItem.FoodParent) so the Lucky Scav Junk box (5b7c710788a4506dec015957, filter = BarterItem, Info,
Electronics... parents) refused them. SmokerDatabase.AllowInJunkbox adds every used variant's item id (the 4 game packs + the 11
custom, retired ones too) to the box's first grid filter: by id, so other food stays out. Server only; client unchanged.

## 1.0.2 RELEASED (2026-12-08, home PC, Joel's word): v1.0.2 full release + Latest, tag moved to the release commit; zip rebuilt
from the installed build (client 9a4a1e69, server 7d8c1d28). Adds KeepHidden (Total Optimization jerky) + balaclavas/shemaghs to the
pre-release. Run in game once (Factory, 4 smokes, Player.log clean); balaclava and Total Optimization not seen in that log.
Credited: EvaNeuH (Forge, jerky bag report). The Forge page still needs 1.0.2 uploaded by Joel.

## 1.0.2 PRE-RELEASE (2026-12-08, work laptop): GitHub pre-release v1.0.2 (not Latest; 1.0.1 stays Latest). NEVER RUN IN GAME.
= the two 2026-12-08 changes below (weapon-down effects at the light-up, snack guard). Built here against C:/HUH (DeployToSpt=false):
317 tests, patchcheck bad 0, bundle unchanged 8a72fd76; zip from pack.py, 67 files. NOT installed anywhere. Promote to a full release
(gh release edit v1.0.2 --prerelease=false --latest) only on Joel's word after a game test; the Forge page still says 1.0.1.

## 2026-12-08 (home PC): INSTALLED on Joel's word: 1.0.2 + KeepHidden + face covers, uncommitted. Client 9a4a1e69, server 7d8c1d28,
bundle unchanged. Rollback = .work/install-2026-12-08 (client 910ffd66, server 2c5938da). Never run in game. Check: balaclava smoke,
Shattered/neoprene still blocked, no jerky bag with Total Optimization, Player.log clean.

## 2026-12-08 (home PC): CLOTH FACE COVERS DON'T BLOCK SMOKING. UNCOMMITTED, INSTALLED (above), NEVER IN GAME
Joel: smoke with face covers (balaclava); face shields and masks (Shattered) as they were. MouthRules.Open gained every balaclava (with
or without mouth hole) and shemaghs (Joel: half-masks/neoprene stay blocked, clipping is okay); Covering lost the ski hat and the
Jack Pyke boonie net (cloth). Still covering: half-masks, neoprene masks, armored masks, gas masks, Respirator, Work Peak training masks, toy/costume masks, Big Pipe's
pipe, unknown modded face-slot items, lowered jaw shields. Ids from SPT_Data items.json (parent 5a341c4686f77469e155819e, 119 items). The
cigarette clips through the cloth on balaclavas without a mouth hole (accepted). docs/mouth-gear.md updated. Tests 317/317, patchcheck bad 0.

## 2026-12-08 (home PC): JERKY CAUSE FOUND = TOTAL OPTIMIZATION. KeepHidden REPLACES THE SNACK GUARD. UNCOMMITTED, INSTALLED (above), NEVER IN GAME
Joel: the jerky glitch came from Kaomagikian/totaloptimization. Its Components/PlayerWeaponSentinel.cs (your player only) sets
enabled = true and forceRenderingOff = false on EVERY Renderer under HandsController.ControllerGameObject in LateUpdate, every frame
(rescans each 1 s / on hands change). Anything of ours hidden by Renderer.enabled = false came back: the snack bag, the lighter bundle's
flame cones (FlameFx.Attach), the flame ribbon once out (FlameFx.Dark), a closed pack's cigarettes (PackModel fillers). SetActive(false)
objects are safe (it can't activate GameObjects). The old GuardSnack ran in FollowHead only after Smoking(), so it missed the start of the
light-up, when the bag was seen. Fix: Core/KeepHidden.cs, a static set kept off in Application.onBeforeRender (after every LateUpdate),
hooked only while non-empty, independent of the smoke; Hide/Show/Set replace those four enabled writes; SmokeEvents.GuardSnack and
SnackRenderers removed; SmokerPlugin.OnDestroy calls KeepHidden.Unhook. Logs once a session naming the mesh. Tests 317/317, patchcheck bad 0.
Ships in 1.0.2 (still a pre-release). Rule: hide a renderer under the hands only through KeepHidden (or SetActive), never enabled = false.

## 2026-12-08 (work laptop): SNACK GUARD. PUSHED TO main (4.1.x), NOT INSTALLED, NEVER IN GAME, NOT RELEASED
Forge report (EvaNeuH, v1.0.1): a jerky bag at the mouth during the light-up, gone once lit; same with Nicotine. Checked: every renderer
of item_food_snacker_beef_container sits under `weapon` (4 SkinnedMeshRenderers: top/bottom, plain + _simple) and ShowSnack hides them all;
nothing of ours re-shows them mid-smoke. Nicotine installed alongside (same 4 vanilla pack ids, same MedsController.Setup prefix, its
Restore re-shows the meshes on a pooled prefab it once dressed) is one way. Guard: HandsSetup keeps the snack's renderers
(SmokeEvents.SnackRenderers, cleared in Restore); SmokeEvents.GuardSnack in onBeforeRender (FollowHead) switches any back off and logs
once a session "something switched the snack's own mesh (...) back on mid-smoke". Tests 317/317, patchcheck bad 0.
Next release (1.0.2) carries both 2026-12-08 changes: client AND server (the pack description text). Ask the reporter whether Nicotine was
installed alongside, for their mod list and LogOutput.log (the guard line names the mesh, not the mod).
Same report, hydration 100 -> 0 smoking a Marlboro: the code takes 0.5 a cigarette in total (CutPiece(Amount) = value x 1/20 checked in
the decompile; EndUseIn's rescale matches AddWorkTime: WorkStateTime = now + t). Not reproduced from code: another mod suspected, needs their list.
Reporter's logs (codepaste.sp-mod.com, PrivateBin: decrypted locally, the key is the URL fragment; scratch script pb_decrypt.py, not kept):
1. EFT's own errors log (2026-12-08 20:02-21:44): no Smoker/Nicotine/food lines; routine noise only (PerfectCulling NREs, bot cover,
   missing quests). Useless for this.
2. BepInEx LogOutput.log: Smoker 1.0.1 loads clean (15 pack kinds, bundle, 45 sounds, tool parts), no Smoker warnings/errors. NOT Nicotine.
   Fika co-op (Fika.Core 2.4.6; teammates vova / Kaczuch smoked the vanilla 'malboro' pack). Their own two weapon-down smokes (pinch, V);
   the second switched to weapon up at burnt 0.07 ("the use ends in 0.15s (was 266.42s)": handed over normally). 1.0.1 logs nothing about
   hydration or the snack, so neither shows. Suspects (not checked: none of these mods is on this laptop):
   jerky: Total Optimization 1.8.0 (perf mods toggle renderers), BodyCamera 1.0.0 (turned itself off just before a smoke, on during it),
   EFTEffectManager 1.1.1, 7Bpencil MaterialEditor. Hydration: TraumaCore 1.7.6 (the only health overhaul in the list).
   Ruled out by name: UIFixes RebindFoodMedsPatch (key binds), SAIN SetInHands_Food_Patch (bots).
   Side finding: armed "cigarette in the lips is drawn but no camera has seen it for 0.5 s ... on screen (0.34, -0.76)" = below the view;
   they run Fontaine-FOVFix 5.0.1. Not reported by them: leave unless asked.
   Asked (draft reply): a raid without Total Optimization and BodyCamera; hydration without TraumaCore. Their full mod list is in the log.

## 2026-12-08 (work laptop): WEAPON-DOWN EFFECTS AT THE LIGHT-UP. PUSHED 244a701 TO main (4.1.x), NOT INSTALLED, NEVER IN GAME, NOT RELEASED
Joel: "apply all buffs / debuffs after the animation starts, the user shouldn't have to smoke the whole thing". Weapon up already gave
everything at the handoff (the use ends naturally there). Weapon down now does too: Hands/LightEffects.cs, called from
SmokeEvents.SmokerHandoff when !Armed (GiveAtLight: not cancelled, not a resume, your player). It gives the energy/water still due at
once (use's points zeroed), plays MedEffect.Residue's uninterrupted part for food (cures, pain relief, stimulator; HealerDoneEvent
raised by reflection), and RaidTracker.SmokedNow counts it (energy drain + "N left"). Its Residue prefix then runs the real residue as
interrupted, with the gained counters zeroed (the game's undo of a use cut short takes nothing back). Pack cost unchanged (one, floored at
the end). A cancel BEFORE the handoff still gives nothing. Pack description now says "after lighting a cigarette" (server change).
Built with C:/HUH: client + server, tests 317/317, patchcheck bad 0. GAME TEST: weapon down, light, put it out right after the light-up:
energy/water/pain relief/buffs/energy-drain icon all there, one cigarette gone; smoke one to the end: effects once, not twice; light weapon
down then toggle weapon up mid-smoke: no second set; weapon up then down (resume): no second set.

## LEAVING OFF HERE (2026-12-08). 1.0.1 RELEASED (v1.0.1 Latest, 2832a66): smoking sounds fixed, CONFIRMED IN GAME by Joel ("works").
Cause: since cc28347 (raid-start warm-up) every sound played as a 0.00 s clip: AudioClips made in code while the raid loads are
emptied by a Unity audio reset (AudioSettings.Reset; Sound Engine Backport references it). Found with a diagnostic build
(.work/sounddiag: route report + End-key A/B/C test; all three silent, clip length 0). Fix in SmokeAudio: samples kept, clips
made again on OnAudioConfigurationChanged or an empty clip (at most 3 without a reset); a skipped sound logs why, once.
Installed in H:\SPT4.1.X: client 910ffd66 (.work/soundfix = the fix WITH the End-key test, not the release DLL). Its log
line was "smoking sounds made again (a clip had come back empty): 45, first 1.82 s": OnAudioConfigurationChanged did NOT
fire; the empty-clip check in Fresh() is what fixes it. Never remove that check (the reset hook alone is not enough).
Rollback 1.0.0 client: .work/sounddiag/installed-1.0.0.dll. Open: the Forge page still says 1.0.0 (repo MOD-PAGE says 1.0.1).

## EARLIER: LEAVING OFF HERE (2026-12-07). The cleanup build above is INSTALLED, unrun; before it CLIENT 37 was FULLY CONFIRMED IN GAME: Joel checked the whole list below ("it all looks good"). PUSHED to smoker main. Nothing open.
Installed in H:\SPT4.1.X\BepInEx\plugins\Smoker: client ec8a9f6a (.work/pass22/client37) + bundle 8a72fd76 (build 22, unchanged) + server
unchanged. Backups of every earlier client this round: .work/pass22/installed-clientNN (24..36; 36 is the BROKEN one).

What this round (clients 25-37, 2026-12-06) added, all confirmed in game by 37 unless marked:
- Overall tab (Hands/PreviewPatch.cs, PreviewWait.cs, Smoking/PreviewSmoke.cs, PreviewLips.cs, Armed/ArmedSmoke.Preview.cs):
  unarmed: the menu's CreateWeapon gives a food item's LOOT model, so we build the pack's hands prefab (CreateItemUsablePrefab) and
  dress it; the menu body has no meds states, so PreviewHandsPatch (MenuPlayerPoser.LateUpdate prefix) places the IK markers: rest
  hold at the chest, drag = hand moved (never turned: HoldPosition is 12 cm off the marker) so the filter sits in the lips, cigarette
  eased from fingers to lips. Weapon up: PreviewLips puts a copy of the armed cigarette at the menu body's mouth. Both follow the head
  (head->body turn taken at the first frame). Lip/mouth offsets are estimates: tune from Joel's close-ups if he asks.
- Weapon down (armed -> hands): the press cuts the gesture short (Abort, cigarette back in the lips); the pickup uses a random drag
  (never the last), entered 0.12 before its lips point; the lips cigarette is eased into the hidden hand one from 6 cm (PullToward),
  taken at 12 mm or the drag's nearest approach. Joel called it "a bit clunky" before the last two changes: ask again.
- Weapon up (hands -> armed): HurryToDrag jumps to the drag's learned lips point (LipsAt, from where draws start; 0.3 guessed),
  the hands lower at 1.8x after the takeover (_fastLower).
- Armed: weapon inspect (LookWatch) and opening the inventory put a looked-at cigarette back in the lips instead of dropping it.
  Meds allowed with an armed cigarette in the lips; food/drink makes it fall (DropToEat, "You spit out your cigarette.").
- Smoking with the pack in the hands (Hands/SmokingFreedom.cs): interactions allowed (MedsController.CanInteract), "Take" offered
  (AbstractHandsController.SupportPickup for MedsController), the body's interaction animation played (SetInteractInHands bypass:
  the door push / take frees the left arm through LEFT_HAND_WEIGHT), grip doors also lerp the hand (DoorReachPatch), stand up from
  prone (CanStandAt), items used (ApplyItem prefix: ReadyToApplyItem refuses any item while the smoke's meds effect runs; food puts
  the cigarette out, meds take it to the lips first, PendingUse retries ApplyItem every 0.2 s, 8 s cap).
- Startup safety: SmokerPlugin.PatchEach applies each patch class in its own try/catch (client 36's single bad target made PatchAll
  abort: packs went back to beef jerky and base icons). RULE: run tools/patchcheck on the built DLL before every install, it must say
  "bad 0"; after an install check Player.log (not LogOutput.log) for Smoker exceptions on the first launch.
- Diagnostics added (log lines): weapon up/down switch steps, unseen frames around the take, Overall tab dressed / not dressed + why,
  item use while smoking, interaction animation while smoking.

Install routine this round: Joel says "install"; hard-check EFT AND SPT.Server closed (an install was refused once for the server),
back up the installed client to .work/pass22/installed-clientNN, copy, compare sha256. Joel asked to batch: build everything he
reported, then one install.
CLOSED 2026-12-07 (Joel: "it all looks good"): weapon-down switch feel, Overall tab lip placement close up, standing from prone, meds/food while smoking (pack + armed), inspect/inventory keeps the lips cigarette, grip-door hand reach.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~16:30, home PC). CLIENT 36 INSTALLED on Joel's word (ded45ab2, bundle 8a72fd76), NOT YET RUN. Rollback = .work/pass22/installed-client34 (b658d15f)
Joel: "i should be able to take items or use them if im smoking while not armed". Why "Use" never reached Proceed: ReadyToApplyItem
refuses any item while a meds effect runs (the smoke). Client 36 (3782144, sha256 ded45ab2): SmokingApplyItemPatch on
PlayerHealthController/ClientPlayerHealthController.ApplyItem -> WhileSmokingInHands; PendingUse retries ApplyItem every 0.2 s.
UseLooseLoot (Gaylatea-UseLooseLoot.dll, DrakiaXYZ repo) is not at fault: it only adds "Use" -> ApplyItem(item, Common).

### client 35
Joel (client 34): weapon down: can't use food/drink on the ground or pick anything up; doors still no animation. Log: none of 34's
lines fired ("used while smoking", "a door while smoking"). Causes found: "Take" needs HandsController.SupportPickup() (MedsController:
false); the common door path is MovementState.ExecuteDoorInteraction -> SetInteractInHands (bails unless the hands FirearmsAnimator
IsIdling) -> no body interaction anim, and FP arm IK weights come from the body animator's LEFT_HAND_WEIGHT curve (Player ~25911), so
nothing freed the left arm. DoorInteractState (grip doors) is a rarer path. Why "Use" never reached Proceed: unknown; 35 logs it.
Client 35 (3780608, sha256 7d916867), tests 320/320, NOT RUN: SmokingPickupPatch (SupportPickup true), SmokingInteractAnimPatch
(SetInteractInHands prefix: LeftHandFree -> RemoveLeftHandItem + AnimatedInteractions.SetInteraction + OnAnimatedInteraction).
Joel wants ONE install when everything is finished.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~15:45, home PC). CLIENT 34 INSTALLED on Joel's word (b658d15f, bundle 8a72fd76), NOT YET RUN. Rollback = .work/pass22/installed-client33 (6547ef36)
Joel (client 33): ground items can't be used while smoking; doors open but with no left-hand animation.
Causes: (1) Player.Proceed(food/meds) while the pack's MedsController runs: the game's Process won't take the hands; UseLooseLoot
(Gaylatea-UseLooseLoot.dll: "Use" -> HealthController.ApplyItem) just does nothing. (2) DoorInteractState.StartInteractionAnimation ->
MovementContext.SetInteractInHands returns unless HandsController.FirearmsAnimator.IsIdling(): no hand anim, no IKTransit events,
ThirdIkWeight stays 0, so IkProcess never lerps the left hand to LeftHandInteractionTarget (the grip).
Client 34 (3779072, sha256 b658d15f), tests 320/320, NOT RUN:
- LighterRule.WhileSmokingInHands (food + meds prefixes; meds bound as __0): food -> PendingUse + live.Controller.Remove() (tossed);
  meds -> live.SwitchToArmed() then PendingUse waits for ArmedSmoke to have it and ApplyItem(item, Common). Skipped once armed has it.
- DoorReachPatch: SetIKInteraction(grip) postfix while smoking with LeftHandFree (UseState) -> ThirdIkWeight.Target 1, back to 0 after 0.55 s.
Joel wants ONE install when everything is finished.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~15:15, home PC). CLIENT 33 INSTALLED on Joel's word (6547ef36, bundle 8a72fd76), NOT YET RUN. Rollback = .work/pass22/installed-client32 (c26abb01)
JOEL: "wait till its all finished then install": NO per-fix installs; batch, install once all open items are done and he says so.
Client 33 = 32 + weapon-down pickup enters the drag 0.12 before its lips point (was its start: ~1 s to the take).
.work/pass22/client33 (3776512, sha256 6547ef36), tests 320/320. Open: Joel's description/video of what is clunky in weapon up -> down.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~15:00, home PC). CLIENT 32 INSTALLED on Joel's word (c26abb01, bundle 8a72fd76), NOT YET RUN. Rollback = .work/pass22/installed-client31 (402e1b24)
Joel (client 31): armed Overall cigarette floats when the head turns, not on the lips; unarmed Overall "completely bugged out"
(arms knotted at a drag); weapon up -> down "a bit clunky still, lets refine" (asked for a video); prone: should be able to get up
while smoking; doors: should open while smoking.
Client 32 (3776512, sha256 c26abb01), tests 320/320, NOT RUN:
- Hands/SmokingFreedom.cs: MedsController.CanInteract postfix true for your pack smoke (all interactions, not only doors);
  MovementContext.CanStandAt prefix/postfix clears UsingMeds for the one test when prone + smoking a pack.
- PreviewSmoke: drag keeps rest rotation (HoldPosition is 12 cm off the IK marker: rotating swung it); marker moved so the hold
  point is 2 cm out from the lips; cigarette world pose eased from the fingers into the lips (raise 0.35..0.9); HeadFace = head.rotation
  * (head->body turn taken at first frame); breath uses it too. PreviewLips uses the same head frame.
Not verified: interactions while smoking (door anim with meds hands: Interact is empty), standing from prone mid-smoke.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~14:30, home PC). CLIENT 31 INSTALLED on Joel's word (402e1b24, bundle 8a72fd76), NOT YET RUN. Rollback = .work/pass22/installed-client30 (a76ea257)
Joel (client 30): Overall unarmed drag put the fist on the chin, cigarette hidden (screenshot); armed screenshot NOT received yet.
Asks: (a) armed: weapon inspect or inventory during a cigarette look tossed it -> should go back in the mouth; (b) items used
while smoking should work; food/drink should auto-discard the cigarette.
Client 31 (3775488, sha256 402e1b24), tests 320/320, NOT RUN:
- LookWatch (postfix FirearmsAnimator.LookTrigger, 1.2 s window) + IsInventoryOpened removed from NeedsHandNow -> Rescue, not drop.
- LighterRule: MedsPrefix allows meds (cigarette stays in the lips; burnt butt falls); non-pack FoodDrink -> ArmedSmoke.DropToEat
  (falls like the covered mouth) + "You spit out your cigarette." and the food proceeds. Unarmed smoking + food: untouched (game's own).
- PreviewSmoke.PlaceHands: at a drag the marker goes where the cigarette's filter sits 6 mm in the lips (head + 0.11 fwd - 0.035
  down), cigarette direction body*(0.28,-0.22,1); rest unchanged.
Not verified: meds hands with ArmedSmoke alive (lips cigarette posed from the meds prefab's Cam), weapon returning after.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~14:00, home PC). CLIENT 30 INSTALLED on Joel's word (a76ea257, bundle 8a72fd76), NOT YET RUN. Rollback = .work/pass22/installed-client28 (197fb38c)
Joel (client 28): armed -> unarmed "still a little weird", "always the same grip", "cig will disappear still". Log: unseen 0/120
(lips) and 0/40 (hand) frames, take 11 mm at 0.99 s: isVisible says drawn (shadow passes count too), so the blink is likely the
rising hand covering it or the jump at the take; NOT proven. If client 30 still blinks: ask Joel for a short video (probe lesson).
Client 30: PickResumeDrag random over all drags, never the last (static _lastSwitchDrag); ArmedSmoke.PullToward eases the lips'
cigarette into the hands' hidden one from 6 cm to 12 mm (LipsPosition = unpulled, used for distance); take also at the nearest
approach (< 4 cm, then leaving by 3 mm). .work/pass22/client30 (3,773,952, sha256 a76ea257), tests 320/320. NOT RUN.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~13:40, home PC). CLIENT 29 BUILT, NOT INSTALLED (client 28 installed)
Joel's client 28 Overall tab screenshot: unarmed "almost - the hand is looking better" (fist at chest, cigarette across it);
"when the weapon is up there is no cig displayed at all". Client 29: Smoking/PreviewLips.cs (+ Armed/ArmedSmoke.Preview.cs
read-only accessors): PreviewPatch.Lips on CreateWeapon of the weapon in the armed smoker's hands -> copy of the armed cigarette
under the poser root, posed each LateUpdate at head + forward 0.11 - down 0.035 + right 0.012, turned 18 deg right / 14 down,
burn CopyTo + ember; removed in BeforeClear or when ArmedSmoke.Current changes. Unarmed RightRest forward 0.24 -> 0.28.
.work/pass22/client29 (3,773,440, sha256 aecc7c4a), tests 320/320. NOT RUN. Next: Joel's screenshots to tune both poses.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~13:20, home PC). CLIENT 28 INSTALLED on Joel's word (197fb38c, bundle 8a72fd76), NOT YET RUN. Local 461eda4, NOT pushed. Rollback = .work/pass22/installed-client26 (e2ab67c2)
Client 28 = client 27 (Overall tab hands, below) + weapon up faster (Joel: "the animation hung around for a little then switches"):
the press CrossFades (0.3 s) to the drag's LEARNED lips point (LipsAt[clip/segment] = segment fraction where a draw starts,
recorded in Burn at Draws++; 0.3 guessed until learned; jump to it - 0.06); a drag still reaching is skipped ahead; after the
takeover (switch only, _fastLower) the lower plays at 1.8x with a 0.22 s blend and EndUseIn matches. Log: "weapon up asked for
while smoking: X: into Classic at 0.NN (the lips as measured|guessed) now". .work/pass22/client28 (3,771,392, sha256 197fb38c), tests 320/320.

### client 27 (folded into 28)
Joel's client 26 test: Overall tab now shows the cigarette in the hand (dressed, log "the character smokes along"), but the arms sat at
the hips ("hands are bugged"). Cause: the menu body has no meds/food states; in raid the body's meds layer moves the weapon root
(ShiftWeaponRoot, WEAPON_ROOT_3RD) and the hands prefab sits at the ribcage with HandsRotation; in the menu the snack's markers land
at the hips. Client 27: PreviewHandsPatch (prefix MenuPlayerPoser.LateUpdate) -> PreviewSmoke.PlaceHands sets weapon_R/L_IK_marker
+ Bend_Goal_Right/Left in the body's frame (head-relative up/forward/right: RightRest (-0.34,0.24,0.09), RightMouth (-0.08,0.11,0.03),
LeftRest (-0.64,0.05,-0.21), elbows); hand turns = the snack pose's at the first frame. Each live drag: raise 0.6 s, hold 1.3, lower 0.7
(the "Hands.USE" crossfade is gone). Tune those constants from Joel's screenshots. NOT RUN.
Client 26 switch logs: weapon up hurry WORKS ("still cut short: into classic now", "on this drag (double, 0.48 through)").
Up->down blink: camera stand-in used 0 frames (theory WRONG, stand-in harmless); lips cigarette unseen 0 of 116/100 frames; the hand's
cigarette unseen 1 of 39 frames after the take in one switch, 0 of 28 in the other. Ask Joel if he still sees the blink.
Client 27 = .work/pass22/client27/Smoker.Client.dll (3,770,368, sha256 4e785cb3), tests 320/320. Rollback: installed-client25 or client26 dir.

## EARLIER: LEAVING OFF HERE (2026-12-06 ~12:30, home PC). CLIENT 26 INSTALLED on Joel's word (e2ab67c2, bundle 8a72fd76), NOT YET RUN. Local 40852d7, NOT pushed. Rollback = .work/pass22/installed-client25 (a7f187d8)
Joel's client 25 test: (1) Overall tab still empty; log "Overall tab not dressed: the preview's hands prefab has no object".
(2) armed -> down at the press: much faster, good. Wants down -> up fast too (log: "weapon up ... at the next drag").
(3) up -> down: "when the player goes to grab the cig the cig briefly disappears".
Client 26 (.work/pass22/client26/Smoker.Client.dll, 3,768,320, sha256 e2ab67c2; tests 320/320; csproj now references AnimationSystem.Types):
1. ROOT CAUSE of the empty Overall tab: PlayerModelLoader.CreateWeapon -> ObjectsFactory.CreateItem builds item.Prefab = a food
   item's LOOT model, no WeaponPrefab -> _weaponPrefab null, nothing in hand (the old notes' "it copies the pack's hands prefab" was
   wrong). PreviewPatch.MakeHands: CreateItemUsablePrefab(item, null) (as ItemHandsController), on poser ribcage, Init(null,true),
   loader._weaponPrefab/_weaponAnimator set, poser.ChangeWeapon(..links..), layers; then DressPreview as before. NOT RUN.
2. Weapon up: SmokeEvents.HurryToDrag at the press: idle (or a drag >= 0.55 through) CrossFades (0.3 s) into PickResumeDrag
   (Classic); a drag early on its way is let reach the lips; hold/grip-in/out wait. Log "weapon up asked for while smoking: X cut short: into Classic now".
3. Blink at the take: UNPROVEN theory: HandsContainer.CameraTransform still the pooled (inactive) weapon's Cam between weapon
   away and smoking hands -> lips pose follows it off screen. ArmedSmoke.ResolveHead: inactive Cam -> stand-in on Camera.main at
   the last live offset. Diagnostics: "the hand has it (...); ... went unseen N of M frames, the camera stand-in was used K frames"
   and "the hand's cigarette went unseen N of M frames in the 0.6 s after it took it". Read these to finish (3).
Rollback: .work/pass22/installed-client24 (b3970e34) or client 25 (.work/pass22/client25, a7f187d8).

## EARLIER: LEAVING OFF HERE (2026-12-06 ~12:00, home PC). CLIENT 25 INSTALLED on Joel's word (a7f187d8, bundle 8a72fd76), NOT YET RUN. Local commit 6f14c3d, NOT pushed. Rollback = .work/pass22/installed-client24 (b3970e34)
Joel's client 24 test: Overall tab character held nothing (hands posed, no cigarette); no "Overall tab" log line at all.
And: weapon-down switch from armed felt late ("switches once an animation is complete").
1. Overall tab: DressPreview bailed silently. Most likely the tab built its model before SmokeEvents.Live was set (smoke started
   with the inventory open / tab opened at the press). DressPreview now returns why (string, null = dressed, out waiting);
   Hands/PreviewWait.cs retries every 0.2 s while only the live smoke is missing (20 s cap; Cancel in UndressPreview; gone on
   disable). Log: "Overall tab dressed N s after it was built (then: ...)" or "Overall tab not dressed: <why>" (always, not debug).
   If it still shows nothing, that line names the cause. (UIFixes' PlayerModelPreviewPatch only replaces the onCreated camera/drag
   callback: ruled out.)
2. Weapon down: log showed "weapon down asked for: once the hand is back on the weapon" = RequestLower waited out the whole drag.
   Now it calls Abort("weapon down", false) (cigarette put back in the lips 0.26 s / hand home 0.15 s) and StepLower starts the
   resume as soon as the phase is None. Discard gestures still refuse. The rest (game's weapon put-away, the hand taking it ~1 s
   after the hands come) is unchanged.
Client 25 = .work/pass22/client25/Smoker.Client.dll (3,764,224, sha256 a7f187d8). Tests 320/320. Bundle unchanged (8a72fd76).
Install only on Joel's word, EFT + server closed; back up installed client 24 (b3970e34) first.
GAME TEST: start a smoke unarmed with the inventory open on Overall, and open Overall mid-smoke (log line above);
armed: press toggle mid-drag -> hand drops back at once and the weapon-down switch starts.

## EARLIER (2026-12-06 evening, home PC). CLIENT 24 INSTALLED on Joel's word; Overall tab FAILED in game (see above)
Installed in H:\SPT4.1.X\BepInEx\plugins\Smoker: client b3970e34 (client 24) + bundle 8a72fd76 (build 22, unchanged). Rollback =
.work/pass21/installed-client23/Smoker.Client.dll (2526b6a6, client 23, confirmed in game). Next: Joel runs the GAME TEST list below.
Client 24 = .work/pass21/client24/Smoker.Client.dll (3,762,176, sha256 b3970e34), from ca00cb7. Bundle unchanged (build 22, 8a72fd76),
now ALSO the committed unity/Build/smoker.bundle (it was still build 15: a pack or plain build would have shipped it). Tests 320/320.
1. OVERALL TAB (Joel: "the character model does nothing" smoking unarmed). Cause: EFT.UI.PlayerModelLoader builds its own menu body
   (menuplayer.bundle, MenuPlayerPoser: own Animator + LimbIK to the item prefab's IK markers) and CreateWeapon makes a fresh copy of
   ItemInHands = the pack's snack prefab: never dressed (HandsSetup only runs on MedsController.Setup) and it plays "PATROL", which the
   snack controller lacks. Fix: Hands/PreviewPatch.cs (postfix CreateWeapon, prefix Clear) -> HandsSetup.DressPreview (Restore, then
   the ThirdPerson look: cigarette on the right marker, same brand/wear/golden, snack sounds muted, original controller, ThirdPerson=1)
   + Smoking/PreviewSmoke.cs (each frame: live burn CopyTo, coal, shown/hidden; at each live drag CrossFade "Hands.USE"; exhale from the
   menu head along the body's facing). Reads SmokeEvents.Preview.cs only (Draws/Exhales counters etc.). UndressPreview before Clear
   (the prefab returns to the pool the real hands use); BeforeSetup ends any preview driver on real hands. Representation, not sync:
   first-person clips can't drive the menu body; drags line up. Armed: the item in hands is the weapon, the preview is untouched.
   NOT RUN IN GAME. Debug log line: "Overall tab: the character smokes along (...)".
2. Perf/cleanup: warm-up logs its longest step's name; per-gesture armed Note behind diagnostics; energy-drain patch no closure per
   tick; CigaretteBurn.CopyTo also carries _wasDrawing (IL test found it). The private authoring tool (its own repo): DLL capability checks
   memoized (2.46 ms + 7.6 MB/validation -> 0.06 ms + 0), image cache LRU 48.
3. Tests: tests/Smoker.Tests/IlNames.cs reads the client DLL's IL by name (no dependency loading); PreviewTests: preview never calls
   SmokeAudio/health/use/pack/switch code nor writes outside itself; CopyTo carries every field Reset/Update/TapAsh write.
GAME TEST: Overall tab while smoking unarmed (cigarette in hand, lit as yours, raises to mouth at your drags, breath; close/reopen;
finish/cancel with the tab open; then a normal smoke and an armed smoke after it (pooled prefab clean); no snack sounds; ModProfiler F11
for Smoker's per-frame cost if wanted.

## EARLIER (2026-12-06 ~09:50, home PC). CLIENT 23 INSTALLED (client 2526b6a6, bundle 8a72fd76), CONFIRMED IN GAME by Joel (~10:30): no first-smoke spike (setup 39 ms + worst frame 69 ms, was 304 + 762), cigarette visible after weapon up. Warm-up: 5.1 s, longest step 169 ms at raid start (the bundle finish), 8 pack kinds. Rollback: H:/SPTMods/_backups/smoker-installed-before-client23-2026-12-06 (client a0227267)
Joel's build 22 test (09:30): (1) shielded flame FIXED (confirmed). (2) toggle works, BUT after a weapon-up switch the cigarette was
invisible in the lips while its tip smoke went on; seen again when inspected (in the hand). (3) a large lag spike on the first smoke of a raid.
CAUSES + FIXES (client only; bundle 22 unchanged):
- Invisible after weapon up: ArmedSmoke.Start took the DRAG's angle (only the drag's position was checked, 12 mm). The drag's right hand
  angles it right, into the raised weapon's stock: hidden but for the tip. Now it settles (0.9 s ease) at the lips' own pose: the light-up
  handoff's pos+rot (RememberLips keeps the rot now), or after a weapon-down the armed copy's centre pose (ArmedSmoke.CentrePose), then
  ArmedSide.ToSide as before. Takeover log line adds "settles at the lips' own pose, N deg and M mm off the drag's".
  Also ArmedSmoke.Visible.cs: a 4 Hz guard re-shows Paper/Filter/FilterStain/Band if disabled / inactive / forceRenderingOff /
  ShadowsOnly / off the hands' layer / material destroyed, warning once with the cause; logs once if drawn but no camera saw it for 0.5 s.
- First-smoke spike (log: setup 304 ms incl. brand 141 / pack 57 / begin smoke 84, then a 762 ms frame: the 82 MB bundle was
  LoadFromFile'd synchronously before StartTimer even began, + 49 sounds): Start/SmokeWarmup.cs, started by RaidTracker.Begin (stopped at
  End): ClipLibrary.LoadAsync (LoadFromFileAsync + async asset loads; Load() mid-way takes the request's bundle), sounds + smoke/puff
  materials, waits for the matchbox donor, then per carried pack kind all 8 wears of its cigarette (GameFinish glossed textures, ~20 ms
  each: they were why every later smoke's "brand" step cost ~22 ms) + the pack, one step per frame. Logs "warm-up done ... (longest X ms)".
  NOT RUN IN GAME. If the first smoke still hitches, the StartTimer line shows what is left (shader compile on first draw is next suspect).
- client .work/pass20/client23/Smoker.Client.dll (3,757,056, sha256 2526b6a6). Tests 317/317. Install only on Joel's word, EFT + server
  closed; back up the installed client a0227267 first. Bundle stays 8a72fd76.
GAME TEST: first smoke of a raid (no spike; log "warm-up done" + "start setup took"); weapon up at a drag + weapon down then up again
(cigarette visible in the lips, at the armed corner angle); no "was hidden:" warnings expected.

## EARLIER (2026-12-06 ~03:00, home PC). BUILD 22 + CLIENT INSTALLED (Joel's word), NOT RUN IN GAME. PUSHED TO smoker main
INSTALLED 2026-12-06 (EFT + server closed, hashes checked): bundle 8a72fd76 (82,357,207) + client a0227267 (3,748,352); server unchanged.
Rollback: H:/SPTMods/_backups/smoker-installed-before-build22-2026-12-06 (client 39760c2c + bundle f8d8a7ad = build 21). Next: Joel's game test below.
Joel's build 21 test (2026-12-06 00:35): everything good except the shielded flame (SurvL press, regressions all fine). Then two jobs:
1. SHIELD vs FLAME (DONE, in build 22). His flame capture (H:/SPT4.1.X/BepInEx/SmokerFlameCapture, 5 light-ups; grid .work/pass19/flame_capture_b21.png):
   only "hands hidden" brought the flame back (shielded: x2 brightness), never shadows / lights / effects / the cigarette. Cause: the game draws
   the cigarette at true length, so tip + flame stand ~10% farther from the eye than the squashed hands (offline tip 15.4 cm, game 16.9); the
   shield's fingers were only ~8 mm behind the flame offline, so in game they are IN FRONT of it. Fix: shield.flame_cover (right-hand skin
   within 11 mm of the flame column, 15 mm under the tip to 40 mm over, not >= 2 cm behind it at GAME_DEPTH 1.10); shield.py constants moved
   3/-9/12 mm + 8 deg about up (fingers/curls unchanged; old values in the comment), cover 669 -> 0, no hands crossing on 7 gloves, wrist
   20/20/2; style_tools.cup_for pays 4 per covered point (cache key "cup_for v3"): Zibbo cup cover 0 (left 11.8 mm, tool 34.9, wrist 19/20/2),
   SurvL cover 0 (left 18.4, tool 50, wrist 21/19/2). The hand now sits ~4 cm from the flame (was ~2). Lab: .work/pass19/lab (c4.py search,
   c5.png old|new with the game flame column).
   NOTE: the offline flame renderer (fvis / fvis_game) draws a ~1.5 cm flame that never reaches the fingers, so its % did not move
   (40/38/62/38 b21 = b22): it can't judge this fix. The game is the judge.
2. TOGGLE KEY SWITCHES THE LIT CIGARETTE (Joel: "the switching would be the keybind they set to toggle"). Client only, NOT RUN IN GAME:
   SmokeSwitch.cs (coordination), SmokeEvents.Switch.cs (partial), ArmedSmoke RequestLower/ToCentre/GiveToHands, ArmedSide.ToSide/FromSide,
   PackRefund resume, SmokeDurationPatch resume, LighterRule lets the resume through, HandsSetup (no pack, armed grip). docs/armed-smoking.md
   "Switching mid-smoke" has the design. Up: before the light-up handoff -> armed at the handoff (no side move; lips ease to the corner);
   while smoking -> next drag with the cigarette within 12 mm of the handoff lips place (25 s, then 3 cm). Down: waits for the left hand
   home, uses a pack on the body as a "resume" (use = burn left + 1.5 s; residue forced interrupted + resource restored: no 2nd cigarette,
   no effects/drain twice), smoking clip entered on the Classic drag from off-screen, the armed copy eased to the middle of the lips, the
   hand takes it there (or after 4 s). Gives up after 9 s ("Couldn't lower the weapon"). Needs a pack on the body.

BUILT, NOT INSTALLED (install only on Joel's word, EFT + server closed, back up first, check hashes after):
- bundle .work/pass19/build22.bundle (82,357,207, sha256 8a72fd76) = build 21 + shield/cups clear of the flame. Checks: continuity worst
  0.54 cm / 79 (= b21), between keys = b21, frame_check (fc22.txt, 14 clips x 2 gloves) = fc21 within 0.1 mm. Previews old|new:
  .work/pass19/cmp_old_new.png, old_/new_*.png.
- client .work/pass19/client22/Smoker.Client.dll (3,748,352, sha256 a0227267, built from 758a8e5; the mode switch). Server unchanged 913b552d.
  Rollback after install = the installed build 21 pair (back it up first: client 39760c2c + bundle f8d8a7ad).
GAME TEST (Joel, once installed): (a) each lighter shielded: flame visible in front of the cupped hand, hand not floating too far
(it moved ~2 cm out); (b) toggle key mid light-up (weapon down -> up), mid smoke (at a drag), and weapon up -> down (hands come up, take
it from the lips; pack count unchanged, no second energy/stim); toggle with no pack on you; toggle while the left hand is out (waits).
Turn F12 Debug "Flame capture at the tip" OFF (still on from build 21's test).

## EARLIER (2026-12-06 ~00:30, home PC). BUILD 21 INSTALLED, GAME-TESTED BY JOEL 00:35 (all good but the shielded flame)
NEXT, when Joel has played build 21:
1. SurvL: thumb onto the button, presses it in (button travels, Lever.tx), click + flame on the press, natural release. Confirm or fix.
2. Flame vanishing at the cigarette (still open): Joel turns on F12 > Debug > "Flame capture at the tip", lights each lighter shielded +
   unshielded; read H:/SPT4.1.X/BepInEx/SmokerFlameCapture (F1 cig hidden, F2 lighter hidden, F3 hands hidden, F4 flame alone + FlameReport):
   whichever brings the flame back is the culprit. Fix that, keep flame luminous, no global shadow disable. Then remind him to turn it off.
3. Regression check (unchanged from build 20, all confirmed): armed drags, V grip, energy icon, mouth wrist, eat/med block, flea "cigs".
4. Zibbo: build 15's hold, final unless Joel reopens it (see ZIBBO DECISION).
Folder cleanup: done earlier (Joel approved; only unreferenced files dropped, referenced ones kept); .work is now 4.5 GB. Ask before deleting more.

BUILD 21 INSTALLED 2026-12-06 ~00:20 (Joel's word, EFT + server closed, hashes checked): bundle f8d8a7ad (82,355,175) + client 39760c2c
(3,738,112, built from 1d93779's code, -p:SptRoot=H:/SPT4.1.X); server unchanged. Rollback: H:/SPTMods/_backups/smoker-installed-before-build21-2026-12-06
(client 3e4f177d + bundle 4ee8dbaa = build 20). NOT RUN IN GAME. Test: SurvL press; flame capture (F12 Debug) per lighter shielded/unshielded.

ZIBBO DECISION (2026-12-06, Joel): REVERTED TO BUILD 15's HOLD. The contact-first attempt (tools/clips/zgrip3.py, ZIBBO_CONTACT, now default
OFF) and zgrip/zgrip2 never matched his mockup from the game camera. Do not ship any of them. Build 21 (.work/pass18/build21.bundle) already
carries build 15's Zibbo. Only revisit the Zibbo if Joel asks, and then hand-pose it (Blender/animimport) from the GAME CAMERA, never side views.

## EARLIER (2026-12-05 ~21:00, home PC). BUILD 20 INSTALLED, GAME-TESTED BY JOEL ~21:30

CONFIRMED IN GAME on build 20 (Joel, 2026-12-05): armed drags (every reach takes the cigarette out), V grip (fingertips + relaxed thumb), energy
icon, mouth-start wrist (build 15), eat/med block with a lit cigarette, flea "cigs". PRESERVE THESE.
ZIBBO (2026-12-05 late): the automated photo-grip search (zgrip2 + view_cost / arm_cost) kept producing unnatural poses (b20 in game: fist
filling the view, forearm from the right; lab zv3: palm-up hand, case tilted 45 deg: Joel "what the heck is going on here"). STOPPED that
approach: ZIBBO_PHOTO now defaults OFF (build 15's hold). NEXT: hand-pose the Zibbo WITH Joel like the shield (shield.py style constants:
case placement + finger curls set deliberately from his photo .work/pass18/ref/zibbo_grip_ref.png, game-camera stills each step, no search).
Remember: his photo is from IN FRONT of the holder; first person sees the case's near face, lid, wheel and thumb, the fist below/behind.
OPEN (Joel): (1) shielded lighting: the flame still DISAPPEARS when held to the cigarette ("almost looks as though the shadow inside the right
palm masks the flame's color"); visible on the approach. (2) SurvL: the thumb does not visibly press the button (needs approach, contact, a small
press, button travel if the model has it, ignition + click on the press, natural release). (3) Zibbo: his screenshot .work/pass18/ref (build 20):
left hand fills the view, back of the fist toward the eye, forearm in from the RIGHT, case hidden: zgrip2 view_cost / arm_cost in progress.

INSTALLED 2026-12-05 ~21:00 (Joel's word, EFT + server closed, hashes checked): bundle build 20 4ee8dbaa (82,426,318) + client 3e4f177d (3,731,456,
built from d885e76 = aa3ab92's code); server unchanged 913b552d. Rollback: H:/SPTMods/_backups/smoker-installed-before-build20-2026-12-05
(bundle ba1c12f1 = build 15, client c9370afa, server 913b552d). NEXT: Joel's game test (list below); local commits since 0bedfec not pushed.

INSTALL CANDIDATE (20:55): BUILD 20 = .work/pass18/build20.bundle (82,426,318, sha256 4ee8dbaa; from aa3ab92, split build: workers 38 min,
gather 41 total), dump20.npz. = build 18 + SurvL seat fix + Zibbo photo grip + its thumb resting on the lid by the wheel + the thumb off the case
top while the lid snaps shut. CHECKED vs build 15 (fc15 / fc20, fvis20, fingers20, light_audit20, tipin.py): SurvL finger-in-lighter gone (max
2.6 mm thickest, 0 frames over); Zibbo lid-through-thumb gone (b19 had 4.5-6.9 mm); flame light seen 42/64/41%; Zibbo tip in the flame 43/74 lit
frames = build 15 (the audit's 1.5 cm "at the tip" count misreads the sideways flame); Zibbo left thumb 0 frames > 60, wind cover 84% (b15 86).
Left, minor: Zibbo thumb base into its palm 3.7 mm (16 frames, b15 2.6), middle tip 3.0 mm on the case 3 frames (thickest), V index 3.2 mm
press 0.3 s in smoker_flick. Previews: previews/_new_zibbo.gif, _new_start.gif, grip_old_new.png, zibbo_photo_grip_stills.png; views20.
Builds from now: split_build.py WITHOUT --views/--light-audit (the gather refuses them: run light_audit.py / grip_views.py on the bundle);
after20.sh is the post-build pattern. zgrip2.fit is cached (the 10-min search ran 9x in one build before).
INSTALL (only on Joel's word, EFT + server closed): back up the installed client + bundle, copy the bundle (18b or 19) + a client built from
the same commit with -p:DeployToSpt=false, check hashes. The client is unchanged since a362d2c except match gating (981f862): build from HEAD.

DONE THIS PASS (all committed + pushed):
- Armed: every drag takes the cigarette out for the exhale (no empty hold at the lips). Energy icon: pulls up the auto-hidden health strip.
- Flame: lighter aimed beside the tip (Classic.flame_aside) + client bend from 0.6 of the height (FlameFx BendFrom): flame light seen
  27/39/14% -> 42/65/41% (disposable / Zibbo / SurvL, fvis.py).
- V grip to Joel's photo (grip_ref.py): middle phalanges, relaxed, thumb along the index (MCP/IP 35/25); squeeze balanced over gloves
  (default 1.5/1.7, thickest 2.1/0.5 mm). Matches never built unless asked (--with-matches). Zibbo/SurvL resting thumbs easy (Tools.easy_thumb).
- SurvL: wide seat + finger-wrap cost (fingers on it, thumb reach 15-25 mm vs 30-42) + no finger into it (b18 had 5.8 mm in the middle finger).
- .work cleanup 9.1 -> 3.7 GB (list .work/pass18/cleanup_deleted.txt).
ZIBBO PHOTO GRIP (Joel's photo .work/pass18/ref/zibbo_grip_ref.png; why: his b17 screenshot zibbo_floating_b17.png): build 15's seat held the
case up between thumb and index, the other three fingers closed to a full fist under it touching nothing, the index pressed on its base
(no knuckle bend fits). zgrip2.fit (lab .work/pass18/zlab, z5.py / z5.png): case upright in the curl of the fingers, WHEEL SIDE TOWARD THE
THUMB (the hinge-to-palm way left the wheel 25-38 mm from the thumb), lighter re-aimed by fit_light per candidate (else the wrist was 76 deg
sideways): fingers 0.9 / 0.9 / 7.2 / 0.6 mm off it, none clenched past it, index knuckle 40 (the seat's own; the old index wrap re-hooked it
to 17/100/75 so the photo path skips it), wrist -9/-6/-59, thumb to the wheel 8.6 / roll end 14 mm, BUT rest / lid 19-21 mm (watch the flick:
it may push air). ZIBBO_PHOTO=0 builds build 15's seat. Rejected on the way: wide thumb seat (b17 floated it), + finger-gap cost (case over the
index), + index-room cost, zgrip.py photo-curl search.
NOT CHASED (pre-existing in build 15, not reported): Zibbo/SurvL left wrist flips at the stow (542/427 deg/s); Zibbo/SurvL shield sits ~1 cm
deeper (wind cover 86->60 / 60->38%). Minor from frame_check: V index 3.3 mm press 0.3 s in smoker_flick; smoker_start_c index-in-hand 3 frames.
GAME TEST (Joel, once installed): armed drags; flame visible beside the tip while shielded (each lighter); V grip; SurvL held, thumb not hooked;
Zibbo (if 19) held in the fingers like the photo, flick + wheel; energy icon after a parisienne_mild; still owed from build 15: mouth-start
wrist, eat/med block with a lit cigarette, flea "cigs".

## PICK UP HERE (2026-12-05 day, home PC): JOEL'S 4-POINT POLISH PASS (armed hold, flame, V grip, energy icon). IN PROGRESS, NOT INSTALLED

Joel's brief (2026-12-05) + reference photo (cigarette across index/middle middle phalanges, thumb relaxed along the index). Work in .work/pass18.
1. ARMED HOLD (client, committed locally a8f7609): the plain "drag at the lips" gesture WAS the purposeless reach-and-hold (hand rests on the
   cigarette 1.0-1.4 s, nothing moves; the lips already draw alone via ArmedPuffs). ArmedSchedule.Pick now always DragOut (taken out for
   the exhale, put back); the two stance fallbacks (ash/look blocked) too; Begin maps a forced Drag to DragOut. Inspection plan untouched.
2. ENERGY ICON (client, a8f7609): the drain itself works (log: on x0.98 / over, parisienne_mild). Cause: the in-raid health strip auto-hides
   and the game only pulls it up for IEffectTriggersUIPanel effects / removals; ours raises no game event, so the icon sat in a hidden strip.
   Fix: drain start/end call EftBattleUIScreen.DecideHealthVisibility(true) (respects the HUD setting) and mark the panel; log lines
   "energy drain icon on the in-raid health strip" / "on the health screen (Head row)" once per dose. Only packs with energyDrain set
   (parisienne_mild so far) and only after the cigarette is finished (MedEffect end).
3. FLAME (clips, 6dc627d): measured (fvis.py, build 15, brightness): flame seen 100% while it is away from the tip, then 27% (disposable),
   30-35% (Zibbo), 10-15% (SurvL) once under the tip: the cigarette's own shaft hides it from the eye (flame straight behind the shaft).
   Not disabled, not clipped, no sorting issue. Fix: Classic.flame_aside: lighter aimed with the flame axis beside the tip, screen-left
   (away from the shield), r + 0.15 w (5.3 / 5.8 / 4.6 mm): tip still fully in the flame by FlameFx's contact test. Shield pose untouched.
4. V GRIP (clips, 6dc627d): tools/clips/grip_ref.py -> CIG_GRIP/CURLS/SPREAD (comment in style_classic.py has the old values): shaft on the
   middle phalanges (1.2/1.4, was 0.65/0.7), same point along the shaft (filter free, GripZ unchanged), relaxed curls, ring/little looser,
   thumb (60, 35, 25) y -65 along the index (was 45/50/40). The quick thumb-in-hand test gives false 5 mm hits: grip_ref ranks the nearest
   400 on the exact winding test. V_OPEN_THUMB (55, 28, 18) y -62.
   LEFT THUMB: SurvL held its lever hooked (MCP 44-54, IP 39-45 deg from rest, 3+ s), Zibbo strike 44/38: Zibbo/SurvL thumb_grip now
   WIDE_SHIFTS +-16 mm / WIDE_ROLLS +-40, bend_w 1.0 (Crickent unchanged). Zibbo seat at the search edge on two axes: miss 22-36 -> 5-12 mm.
   Shield fingers left as Joel picked (2026-11-30 photo).
CLEANUP (2026-12-05, Joel's go-ahead): .work 9.1 -> 3.7 GB. Removed only what no note, doc, tool or memory names: old frozen copies
(pass11-16, the pass16/head84 worktree), old dumps/bundles/GIFs/art copies, lab/clearance_cache.npz (clearance.py rebuilds it). The full list
is .work/pass18/cleanup_deleted.txt. Kept: every path named anywhere, lab/ (armed-grip data), _archive, dump15/dump12_split, pass13/art, art_flap2.
BUILD 16 (no matches) written to .work/pass18/frozen/unity/Build/smoker.bundle (82,452,238), dump .work/pass18/dump16.npz.
STATE (2026-12-05 ~14:00): BUILD 17 = .work/pass18/build17.bundle (82,457,174, sha256 168cb4cb; from a362d2c, no matches), dump17.npz,
views17, light_audit17.txt. Client to go with it: built from a362d2c (flame BendFrom 0.6). NOT INSTALLED. Build 16 superseded (its bundle was
lost with its worktree: copy the bundle out before refreezing). Measured vs build 15: flame light seen 27/39/14% -> 42/65/41% (disposable/
Zibbo/SurvL, fvis.py); right thumb held 37/55 -> 22/40 deg from rest; left thumb tip max 44 deg (b15 44-49, b16 63-74 from a bad rest fallback,
replaced by Tools.easy_thumb); Zibbo/SurvL left thumb j2 55 -> 49/48; no frame > 60. Zibbo/SurvL shield cup sits ~1 cm deeper (cleared the
re-seated left hand): wind cover 86 -> 60% / 60 -> 38%; pose unchanged. Pre-existing (b15 too, not reported): left wrist flips 542/427 deg/s at
the stow, stop 5.37-5.53 s. Previews: .work/pass18/previews (grip_old_new.png, lightup_start/zibbo_old_new.gif). frame_check fc15/fc17.txt.
NEXT: Joel looks at previews; install only on his word (EFT closed), bundle + client together.

## PICK UP HERE (2026-12-05 02:40, home PC): BUILD 15 (MOUTH WRIST) + ITEM BLOCK + FLEA SEARCH INSTALLED, NOT RUN IN GAME

STATE: INSTALLED 2026-12-05 02:39 (Joel's word, EFT + server closed, hashes checked): bundle ba1c12f1 (83,881,764; build 15) + client c9370afa; server unchanged 913b552d. Rollback: H:/SPTMods/_backups/smoker-installed-before-build15-2026-12-05 (client 784cd70d + bundle 66add35e). NOT RUN IN GAME. Build 15 checked: 154 clips, no errors, continuity worst 0.41 cm / 79 sign flips (= build 14), min |q| unchanged, left hand max deg/step lower (5.4 -> 3.5); frame_check old vs new on smoker_start, _zibbo, _surv, _last x default/thickest: identical (.work/pass17/fc_old.txt, fc_new.txt; it does not test pack vs hand: the lab did, 0.6 mm); left wrist fold at the mouth from the bundle 28-42 -> 17-32 deg. unity/Build/smoker.bundle = build 15.
Pushed to smoker main up to 50b58dd (+ this notes commit). Installed before this: client 784cd70d (flame + icon), bundle 66add35e (build 14),
server 913b552d. Rollback of that: H:/SPTMods/_backups/smoker-installed-before-flame-icon-2026-12-05 + the bundle backup named below.
- BUILD 15 = build 14 + pack.MOUTH_PITCH/ROLL 30/240 (971b493): .work/pass17/frozen (frozen copy of 971b493's tools/unity) -> build15.log,
  dump15.npz, bundle at .work/pass17/frozen/unity/Build/smoker.bundle. Joel picked 240 from .work/pass17/mouth_old_new.gif.
- CLIENT to go with it: c9370afa (3,730,944), built from 50b58dd: item block (afe1859) + flea "cigs" search (50b58dd).
- Flea search (FleaSearch.cs): BrowseCategoriesPanel's name predicate (found by shape: nested class with string "value" + a
  HandbookNode->bool method whose IL calls string.IndexOf) also accepts any Backend.PackIds item when the text is "cig".."cigs" or
  "cig".."cigarettes" (Joel: "just cigs / cigarette"). Not seen in game.
GAME TEST (Joel): mouth start: the left wrist coming up from below to the mouth; armed cigarette in the mouth: eating / quick-slot med /
UseLooseLoot item refused with "Toss your cigarette first ..."; flea search "cigs" lists custom packs; the flame pass + energy icon list
in the sections below (not yet reported on).
The private authoring tool (own repo): vanilla packs' effects window incl. "Save to all four packs", committed locally e08cea2, exe republished.

## PICK UP HERE (2026-12-05 later, home PC): INSTALLED FLAME + ICON; ITEM BLOCK BUILT; MOUTH WRIST IN PROGRESS

INSTALLED 2026-12-05 (Joel's word, EFT + server closed): client 784cd70d (3,727,872; flame pass ddb6da2 + energy icon e88787a), server and
bundle unchanged (913b552d, 66add35e). Rollback: H:/SPTMods/_backups/smoker-installed-before-flame-icon-2026-12-05 (90e5e286 + 913b552d).
ITEM BLOCK (afe1859, NOT installed): Joel found eating / meds possible with an armed cigarette in the mouth (DrakiaXYZ UseLooseLoot calls
HealthController.ApplyItem off the ground; the inventory too; both end in Player.Proceed(Meds|FoodDrink)). LighterRule now patches the
Meds overload as well and refuses any non-pack item while ArmedSmoke.HasCigarette (a burnt-out butt just falls: MakeWay), note
"Toss your cigarette first (KEY)." / "(use the pack again)." / "Wait until the cigarette is thrown away." 304 tests.
GAME TEST: armed smoke, cigarette in the lips: eat from the inventory, a quick-slot med, a loose item with UseLooseLoot: all refused with
the note; the put-out key then the item: works; normal (lowered) smoking unchanged.
MOUTH WRIST (Joel: "the left wrist when bringing the pack up to the mouth is bent at a weird angle"): measured from the bundle + pack lab
(.work/pass17/lab m1-m3.py, lab = .work/pass15/lab lab2.py): at pack.MOUTH_ROLL 195 / PITCH 0 the left hand comes OVER the pack, wrist
cocked down (fold 28-41 deg, twist 33). Candidate ROLL 225 / PITCH 30: forearm from below, wrist in line (fold 15-31, twist 18). Pending:
contact check, Joel's pick from the old|new GIF (.work/pass17/mouth_old_new.gif), then a FULL bundle rebuild (every mouth start).

## PICK UP HERE (2026-12-05, home PC): FLAME MEETS THE TIP. BUILT, COMMITTED LOCALLY, NOT INSTALLED, NOT PUSHED, NOT SEEN IN GAME

Joel: "only the very tip of the flame touches the cigarette"; wanted it to wrap the tobacco end while the PMC draws, not oversized, no
paper / filter / fingers in it, shield pose kept, lighting kept even. MEASURED first (.work/pass17/tipmeasure.py, installed bundle, every
light-up variant): the tip already sits in the upper flame (centre 1.73 cm over the disposable's root of a 2.4 cm flame, Zibbo 2.25 / 3.4,
SurvL 2.07 / 2.6; within 2.5 mm of its axis; cigarette pitched up 21-26 deg). So NO clip, lighter or shield change. The cause is the view:
the ribbon is a flat sheet through the root facing the eye and the cigarette's nearer body hides its upper part.
FIX (FlameFx.cs FlameContact + flame.py contact/bend, line for line; no tip = bit for bit the old flame, proven against HEAD's flame.py):
SmokeEvents.TouchFlame gives FlameFx the burning tip, axis, radius each frame, and the draw (lighting puffs once lit; the catching draw
before, only while the tip is in the flame). Near a tip: the line bends onto it; rows coming up widen past the cigarette's sides at the
flame's own depth (hidden where they cross the cigarette: never over the paper); rows at/above the tip come forward 0.75 r over the coal's
face and stay bright; a draw stretches it up to FlameStyle.Stretch (Gas 1.14, Petrol 1.06, Jet 1.10), straightens it, yellows it at the
tobacco, tugs it a little; pull in 0.1 s / out 0.2 s, gaps under DrawHold 0.08 s ignored (the catch -> first puff hand-over). Lights:
position unchanged, energy +<=8% while drawing (smoothed as before); still no shadows. Third person (ObservedSmoke) and matches: unchanged.
CHECKED OFFLINE: renders old|new from the game camera + 1080p real-pixel crops (.work/pass17/r3, r4: disposable a/b/c, Zibbo, Zibbo_b,
SurvL, SurvL_b, pinch, three goldens; flamelab.py BUNDLE OUT clips); clearance.py: shield glove to flame 1.25-2.1 cm on default + thickest
(within 1.5 mm of before); left thumb 0.7-2.8 mm from the flame's ROOT (at the wheel / gas lever), unchanged; hand glow 2.3-4.3 cm from any
skin, never inside a glove (not the black spots' cause). Timeline printout: pull follows catching draw -> ember -> puffs. 301 tests.
NOT CHECKABLE OFFLINE: how bright it reads with the game's HDR / bloom, the armed light-ups' look (same code path), Fika observers.
GAME TEST: each lighter (disposable, Zibbo, SurvL), with the shield (start, b) and without (c), a golden if it comes: during the draws the
flame wraps the coal end and licks up past it; between puffs it relaxes; paper, filter and fingers stay out of it; no flicker or jump as
the ember catches; the light on the hands stays even.

## PICK UP HERE (2026-12-05, home PC): ENERGY DRAIN STATUS ICON. BUILT, COMMITTED LOCALLY, NOT INSTALLED, NOT PUSHED

Joel picked bolt + hourglass, then "as close to vanilla as possible": tools/icons/energy_drain_icon.py builds it ON the game's Exhausted
icon (frame, slate ground, bolt kept pixel for pixel; the red empty-energy bar replaced by an hourglass, AMBER sand: Joel's pick). Source
texture exported to .work/icons/ref (not in the repo); comparison .work/icons/vanilla_variants.png. 24x22 like the game's, embedded
(Icons/energy_drain.png -> Smoker.Icons.energy_drain.png). EnergyDrainIcon.cs: filed in the game's icon table (StaticIcons.EffectIcons,
keyed by type) under ISmokerSlowerEnergyDrain; postfixes add our EffectDescription after the game builds its lists: CharacterHealthPanel.
UpdateActiveEffects (the in-raid health panel's strip) and EffectsPanel.UpdateEffects on the Head row only (where the game files
Exhaustion; filtered panels skipped). RaidTracker ticks it: panels marked for a rebuild when the dose starts / changes / ends. Hover:
"Energy drains 25% slower (252)" (the game's stimulator wording, seconds left). 285 tests (4 new). Decompiled 0.16.9: .work/decomp/asm.
GAME TEST: smoke a pack with energyDrain to the end: the icon in the in-raid health strip (bottom left, when it shows) and on the Head row
of the inventory health screen; hover: % and seconds counting down; it goes when the dose ends and at raid end; a delayed dose shows only
once it starts. Not seen in game: the icon's size/position in the strip.

## PICK UP HERE (2026-12-04 night, home PC): EXTRA EFFECTS + DESCRIPTION CLEANUP. BUILT, COMMITTED + PUSHED (Joel's word, 2026-12-04), INSTALLED 2026-12-04 23:50

INSTALLED 2026-12-04 ~23:50 (Joel's word, EFT + server closed, 281 tests): rebuilt from ae69339: server 913b552d (85,504) + client 90e5e286
(3,717,632), bundle 66add35e unchanged. Rollback: H:/SPTMods/_backups/smoker-installed-before-effects-2026-12-04 (8f2a1170 + 18b60664).
No installed variant has gameplay.effects yet: add some in the creator to test buffs. The "NOT INSTALLED" text below is history.

NOT INSTALLED (installed by mistake ~21:35 without Joel's word, then put back): installed is still server 8f2a1170 (2026-12-03) + client
18b60664 + bundle 66add35e. The new pair, when Joel says install (EFT + server closed): server 35706237 (85,504 bytes,
src/Smoker.Server/bin/Release/net10.0 Smoker.Server.dll + .pdb -> SPT_Runtime/user/mods/Smoker) + client a2ddb016 (3,717,632) -> BepInEx/plugins/
Smoker; bundle unchanged. Backup of the current pair already in H:/SPTMods/_backups/smoker-installed-before-effects-2026-12-04.
Until then the creator flags packs with effects as an error (the installed server doesn't know them): correct.
- gameplay.effects (SmokeEffects.cs): healthRate, energyRate, hydrationRate, skill, maxStamina, staminaRate, weightLimit, tremor,
  tunnelVision, stopBleeding = the game's stimulator buffs, registered in globals as Buffs_smoker_<variant id> (GlobalTable) and named
  in the item's StimulatorBuffs; cureContusion / cureIntoxication / cureRadiation = effects_damage keys; energyDrain = client only.
  Ranges validated (bad effect: the variant is skipped with a message). docs/variants.md has the table.
- WHY A CLIENT PATCH FOR BUFFS (StimStrength, Hands/SmokeBuffs.cs): MedEffect.Residue hands the stimulator the use's Amount (1/pack size)
  as strength and GetPersonalBuffSettings multiplies every buff's Duration by it (decompiled 0.16.9): a 5-min buff would last 15 s.
  Our stimulators (name prefix) are set to strength 1 in Added and UpdateWithSameOne: a repeat cigarette refreshes to one full duration
  (IncreaseBySameBuff caps at the original), never stacks. Buffs and cures only on an uninterrupted use (Residue's !_interrupted).
- energyDrain (EnergyDrain): postfix on Existence.GetEnergyDamage (53 IL bytes, not inlined) x (1 - strongest active dose), your
  ActiveHealthController only; dose given in RaidTracker's finished-use event; same pack restarts its time, different packs: strongest
  wins; clamp 90%; cleared at raid start/end. Granularity: the game drains once a minute, so min duration 60 s (server refuses less).
- PackDescription: the "Smokable: N cigarettes per pack..." line is GONE (all packs, at runtime: nothing was ever saved in a file).
  Added only: "Needs a lighter in your gear." when required, and the energyDrain line. A pack with nothing added keeps its text untouched.
- Verified: 281 tests (18 new: SmokeEffectsTests, PackDescriptionTests rewritten, ConfigMirror); a scratch SPT server copy (port 6979, only
  Smoker, Joel's 4 variant files + an e2e variant) started: buffs in /client/globals, StimulatorBuffs + RadExposure on the item,
  energyDrain in /smoker/config, descriptions without "Smokable" for all 10 packs, blank shortName -> name.
NEXT: Joel says install -> the pair above (hard gate on EFT / SPT.Server closed, hashes). Then the open hand-fit list (NOT FIXED, below): Joel
has not asked for it; the Zibbo needs a regrip he judges from previews; the other three need refits + a full rebuild (overnight).
GAME TEST: smoke a pack with effects to the end: the buffs show in the health screen with the set length (not 1/20 of it); a second
cigarette while they run: back to full length, not longer; cancel mid-smoke: no buffs, no "energy drains" log line; energyDrain log
lines ("energy drains X% slower", "slower energy drain on (x0.75)", "... over", "... cleared" at raid end); pack descriptions without
the Smokable line. Packs with effects come from the authoring tools (not in this repo).

## PICK UP HERE (2026-12-04 late night, home PC): CLEANUP / AUDIT PASS, COMMITTED + PUSHED + INSTALLED, NOT RUN IN GAME

INSTALLED 2026-12-04 ~21:05 (EFT closed, hashes checked): client 18b60664 (3,713,024 bytes, built from 5f36a44, DeployToSpt=false) +
bundle 66add35e (build 14, unchanged). Rollback: H:/SPTMods/_backups/smoker-installed-build14-2026-12-04-late (c9c335d7 + 66add35e).
BUILD 14 CONFIRMED IN GAME (Joel, 2026-12-04: "works as intended"). THIS PASS'S FIX LIST CONFIRMED IN GAME (Joel, 2026-12-04: all five tests "work as intended"). The note under this about "NOT installed" is history.


On top of build 14 (below): committed and pushed to smoker main (Joel's word, 2026-12-04), NOT installed: installed is still client
c9c335d7 + bundle 66add35e. Next: install this client (no new bundle needed: no clip changed; EFT closed, back up the installed pair to
_backups first, compile with -p:DeployToSpt=false and copy, check hashes), then Joel's game test of build 14 (list below) plus this
pass's list (end of this section).
BUILD 13 never finished: .work/pass16/build13.log stops at 18:13 mid light-ups, no bundle; build 14 (frozen2) replaced it. The pack lab
(.work/pass15/lab, lab2.py) was left running idle since 17:40 that evening: stop it, or reuse it (~12 min to start fresh).
No clip, bundle, timing, look or setting changed. 263 tests (8 new: PackRefundTests). The private authoring tool untouched (67 tests pass).
FIXED (confirmed from the game's decompiled code, not seen in game):
- PUT-BACK COST A CIGARETTE: MedEffect.Residue floors the pack's resource even for an interrupted use, so a cancel while the cigarette
  was still in the pack (shown going back in) cost a whole one. PackRefund: SmokePatch records the start, SmokeEvents.LeftPack says when
  it is out (Cig.out, the smoking state, or a light-up without the pack), a Residue prefix keeps the start for an interrupted use still
  in the pack. Only when our hands play the smoke (no bundle: the game's count). Log: "the cigarette went back in the pack: X -> Y left".
- ARMED HAND-OVER CLICK: a click in the ~0.6 s between SmokerHandoff and the use's natural end made the game cancel it 0.6 s later
  (MedsController.Remove -> RemoveWithDelay): an interrupted use, the cigarette's effects never given. PutOutPatch now skips the game's
  cancel once HandedOff (the use is ending anyway).
- SCOPE KEY: MedsInputTranslator sends ECommand.ChangeScope to MedsController.Remove too (the comment said only the clicks): the sight
  key threw a lowered smoke away. ScopeKeyPatch ignores that command while our smoke has the hands; the clicks still put it out.
SMALLER: the crumple's per-smoke crush meshes now go with the pack if the hands are destroyed (OwnedMeshes); ObservedSmoke's shoulder
diagnostics were cached across players on a pooled prefab; StanceMod made two argument arrays a frame; StartTimer kept keys with
diagnostics off. REMOVED (no caller anywhere, tools and .work lab scripts checked): ThrownPack.ClearAll, ArmedSmoke._lookedAt,
pack.py crush_mix / bottom_in / the pack_last.json reader + the file (the dropped two-handed crush), style_classic.cigarette_tip.
The Python edits are deletions only: the AST of each file equals the old one minus those nodes (no author.py run needed for that proof).
MEASURED (.NET, not Mono): PackFill arrange per start 0.12 ms (not the start spike); PackCrush.Fine 30.6 ms once per pack model per
session, on the first last-cigarette of a brand (a candidate hitch: cache or precompute only after a game log shows it); the crush maths
0.85 ms a frame through the ~0.8 s crumple (plus Unity's normals / tangents).
CLAUDE.md: builds 6-12's sections moved unchanged to docs/briefs/session-notes-2026-12-01-to-12-04.md.
GAME TEST for this pass: cancel during the pack start (click before the cigarette is out): the pack still holds as many (look at the
item: "Smoke info" only speaks after a finished cigarette), and the log line above; the same with the cigarette out: one fewer; armed light-up, click as the weapon comes
back: the cigarette still gives its effects; the change-scope key mid-smoke (lowered): nothing happens; a last cigarette, then leave the
raid: no error.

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

## Earlier notes

Builds 6 to 12 (2026-12-01 to 2026-12-04 afternoon): docs/briefs/session-notes-2026-12-01-to-12-04.md; before that
docs/briefs/session-notes-2026-11-29-to-12-01.md. Some of their game-test lists may still be open: Joel raided on builds 10 and 12 (logs of
2026-12-04 08:29 and 17:09), not on every item listed.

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
  CigaretteLook, tools, pack art, thrown cigarette, falling ash); Effects (flame, exhale, smoke, ember); Audio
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
- Winter snow (SnowWetRenderer, a G-buffer screen pass) skips stencil 2 = hands (_StencilType; hands + weapon LOD0 are 2, the matchbox,
  lighters and packs 1). Every p0 material in the hands goes through HandsStencil (Mark our clones, For = marked copy of an item's shared
  material). Ash and Ember: surface in p0 too (GameFinish.DressGlowing, Make + Offset 1,1), glow drawn by TipGlow: a CommandBuffer at
  AfterLighting on CameraManager.Camera (every cigarette copy must go through TipGlow.TrackCopy or it has no ember), Particles/Additive per part from its emission map, _TintColor from the part's
  MPB _EmissionColor, SOFTPARTICLES_ON off for those draws; the meshes need white vertex colours (ToMesh, BurnTip.Fill), without
  them the glow is black (first TipGlow build: no ember). The glow is DrawMesh'd 2% larger about the mesh centre; the surface has NO
  Offset: p0's _Factor/_Units ("Z Offset Forward") pull FORWARD for positive values here (reversed Z), which hid the +1 builds' glow.
- Cold breath: BreathCloud.Cold (ExhaleFx from Seasons.Controller.Status: Winter/Storm 1.6, AutumnLate/SpringEarly 1.25) scales size,
  growth, life (+50% per unit) and breath length (+25%). Armed lip puffs every 16-26 s (was 5-9.5; Joel 2026-12-11 "drags too much"). Standard kept with no matchbox. Failed 2026-12-11 (don't retry): forward
  queue (TAA static); stencil stamp under/after Standard; writing _DisableSnowMask (Hidden/Snowy: t0 depth, t1 _DisableSnowMask,
  t2 GBuffer0 copy; still snowed); additive second material on the part (soft particles: no ember). Not run in game.
- Smoke light: max(light probes, ambient) + sun by raycast; readings under 0.02 count as unknown (lit Factory reads 0.002).
- Faces layout: the game's front is -y; PackLayout.Frame turns the net 180 deg. Single-cigarette items were removed (Joel: packs only); a variant's
  cigaretteItem is ignored with one log line.

Known and accepted (contact, .work/pass5/cmp_b.txt): grazes <= 3.8 mm, hands 3.3 mm on one frame (1.27 s, V disposable light-ups), press <= 2.4 mm on
the thickest glove, thinnest glove's pinch <= 2 mm loose, wrists a little past comfort in some cupped start-ups and flicks.

Removed 2026-12-07 (Joel): MATCHES, everywhere (client, server lighter list, sounds, part file, clip pipeline, labs); git history has
them (last with matches: 00e8828). Kept on purpose: the matchbox item bundle still loads as GameFinish's material donor
(GameModels.FinishDonor; the cigarettes' look), and the server's Upgrade strips both match ids from an old config's lighterIds. The
Wilston Menthol variant is deleted from old configs too (no profile on Joel's server held one). F12: only Smoke info, Smoking sounds,
Default smoking mode, Lighter (General; was the hidden Debug "Force ignition tool", value carried over once) and the four keys are shown; every other entry is Browsable=false (SmokerPlugin.Hidden), still in the .cfg,
listed by BetterBepInEx's "Show hidden". The weapon-up cigarette angle is fixed at 25 (ArmedSmoke.ExtraAngle; no setting).
GUID (Joel 2026-12-07): com.mybutthasarash.smoker for both the client plugin and the server mod (were com.smoker.client /
com.smoker.server). Settings: BepInEx/config/com.mybutthasarash.smoker.cfg; the client copies com.smoker.client.cfg into it once
when the new file doesn't exist yet (SmokerPlugin.OwnSettingsFrom; the old file is left).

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
and push only when he asks. His private authoring tool is never named or shipped here.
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
  smoking styles, discards) and `style_tools.py` (Zibbo, SurvL); the bundle is
  only ever written by this script (bundle_clean.py then keeps only clips, shaders and the three carrier materials). Its `tools:` line reports any key past a comfortable wrist (`extreme keys`). Read its output: wrist ranges, motion, the `between keys` line (every curve
  evaluated as the game does between keys; it refuses to write if any rotation passes |q| < 0.9), the `shield`
  and `cup for` fits, and the `continuity` lines (every clip boundary the game or SmokeEvents crosses; keep the worst at a
  fraction of a cm and the opposite-sign count at 0). `--preview DIR` renders contact sheets from the game
  camera with the real hands mesh: look at them for any pose change.
- Art: `dotnet run -c Release --project tools/art -- OUT` then `python -I tools/art/view.py OUT` renders
  `CigaretteArt.cs` (textures, meshes) with Unity's winding rule, so a mis-wound face shows as a hole.
- Ignition tools from the game's own models: after the art step, `python -I tools/art/gameart.py --spt C:/HUH --art ART
  --bin src/Smoker.Client/Generated/toolparts.bin` cuts the Zibbo (lid, wheel) and SurvL (flip cap, bail, lever)
  into parts with the game's UVs, merges their geometry into `tools.json` (the
  clips need it) and writes the part file the client embeds. The game's meshes aren't CPU-readable at runtime, so the
  geometry ships in the DLL; materials never do (`GameModels.PreloadTools` takes the item prefabs' own). The
  part file is game geometry: gitignored, build it locally. Without it the tools fall back to the procedural models.
- Tool clips are fitted on the glove meshes, not the bones (`grasp.py`): the skin is 10-15 mm off a finger's bone line
  and varies by up to ~4.5 mm between tops (`handsurvey.py` measured all 76 hands meshes). Fit against
  `handset.FIT` (the thickest: no top may clip), check `handset.THIN` for the gap it leaves.
- Checks: `author.py ... --check --contact [--only CLIP]` measures clipping every frame (tool in hand, hand in tool,
  hands, cigarette) on several hands meshes; `--closeups DIR` writes contact sheets (penetration in red) and
  GIFs. `tools/clips/flamesheet.py DIR` renders the flames (`flame.py` mirrors `FlameFx.cs`: change both together).
- Build without installing: add `-p:DeployToSpt=false` (the default build copies into the SPT plugins folder).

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
- Release zip: build with `-p:DeployToSpt=false`, then `tools/release/pack.py --out ZIP` (runtime files only; refuses documents, dev
  exports, stray files, and a client DLL without the embedded game tool parts).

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
  (`Ignition.cs`); both are derived, so Fika clients agree. Tool clips (`smoker_start_zibbo/_surv`)
  carry a `SmokerTimeline` event (`timeline.py` writes it, `ToolTimeline.cs` reads it from the clip) that poses
  the tool's parts (lid, cap, lever). The game's lighter models are single static meshes: their moving parts are cut
  offline (gameart.py) or built in code (`ToolArt.cs`).
- The snack's own clips bind arms with Euler curves composed X, then Y, then Z (q = qz*qy*qx, verified palm on
  marker to 0.01 cm); Unity's documented ZXY order is off by 58 cm. Their collarbones equal Smoker's (rest).
- The segment table in the `SmokerSegment` event is `name:kind:start:end` (d drag, i busy idle, q quiet
  idle, h hold, p pad); SmokeEvents and `SmokeCycle` names follow `style_classic`'s DRAGS/IDLES/QUIET.

- Segment jumps use `Animator.Play` at normalized time; segments share one pose, so no blend.
  A fixed-time crossfade lands off by the clip speed (~1.49x) and snaps the hand toward the face.
- The hands prefab is pooled and reused for other items: per-smoke state resets in `BeginSmoke`, sizes come
  from the cigarette template (never the live parts), and cached objects must be rechecked against the
  current lighter/cigarette.
- The game's MedEffect.Residue floors a pack's resource whether the use finished or was interrupted, and MedsController.Remove cancels
  0.6 s after it is called (RemoveWithDelay). MedsInputTranslator calls Remove for both clicks AND ChangeScope. (PackRefund,
  PutOutPatch, ScopeKeyPatch.)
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
