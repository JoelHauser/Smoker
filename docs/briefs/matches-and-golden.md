# Matches and the golden cigarette: Joel's briefs

Joel's briefs and decisions for the deferred match light-ups and the golden cigarette, newest first, and how to set up a
machine. The current state of the work is in CLAUDE.md; the superseded 2026-11-24 brief and older status are in git history.

## Joel's matchbox-reach brief, 2026-11-26 (later the same day; from smoker_start_match_moments.png)

> 1. REWORK THE APPROACH: APPROXIMATELY 1.39-1.69 SECONDS
> The right hand presents a broad, open palm across the foreground, with an exaggerated bend between the hand and
> forearm. It obscures the matchbox and looks like a sweeping gesture rather than preparation to pick up a small match.
> Replace this with a purposeful reach: approach with the thumb and index finger already forming a loose precision
> pinch; keep the other fingers softly curled; align the forearm with the direction of the reach; use elbow movement
> and forearm rotation; keep the wrist comfortably aligned; leave the tray opening and left thumb's action readable.
> Do not just straighten the wrist in isolation. Reposition the arm and, if needed, slightly adjust how the left hand
> presents the box so the contact is naturally reachable.
>
> 2. DEVELOP THE EXISTING EXTRACTION POSE (~1.98-2.14 s): approach the exposed match, contact its shaft with opposing
> thumb/index pads, close the pinch, withdraw through the tray opening, clear the supporting hand before rotating
> toward the striker. The match must not float beside the index finger, pass through the wrist, or jump into the grip.
>
> 3. CHECK THE ROTATION INTO STRIKING (~2.62-2.84 s): the right hand becomes very upright and crowds the box. Keep the
> pinch stable while orienting the head to the striker; keep clearance from the left fingers and box edges. Do not
> fix the extraction pose while leaving a wrist kink in the next phase.
>
> 4. PRESERVE CORRECT FIRST-PERSON PERSPECTIVE: do not rotate the mouth-held cigarette to fix its screen angle;
> preserve filter-to-mouth placement and verify flame-to-tip contact in 3D; no global FOV change or forced tilt.
>
> 5. VERIFY THE ENTIRE TRANSITION on the glove mesh: wrist shape and forearm alignment, thumb/index contact, tray
> visibility, clearance between hands, continuous match movement, smooth extraction-to-strike. Provide matching
> first-person and external previews across 1.39-2.84 s; separate offline improvements from in-game checks.

## Joel's brief, 2026-11-26 (matches: deferred; golden framing and smoke: done)

From Joel's in-game test of 150e0a0 (raid log 2026-11-25 23:15: every tool forced in turn, golden on and off; no errors).
Priorities: 1 hunting-match extraction, 2 matchbox finger poses, 3 first-person framing, 4 smoke; 7 (the match pinch)
applies to both match types. Verbatim:

> 1. HUNTING MATCHES: EXTRACTION STILL LOOKS WRONG
> There is no visible pop-out from the back of the package. The match appears through the packaging instead of being
> physically extracted.
>
> Rework this so:
> - The match visibly emerges from the intended opening in the back of the card/package.
> - The supporting hand presents that opening clearly.
> - The right thumb and index finger visibly pinch the match.
> - The match follows a continuous extraction path without passing through the packaging or either hand.
> - Any attachment or visibility change happens without a noticeable pop or teleport.
>
> Verify the actual package geometry and mechanism. If the model needs an opening or movable part to support the
> action, address that rather than hiding the problem with animation.
>
> 2. MATCHBOX: PRESERVE THE SEQUENCE, FIX THE FINGER POSES
> The matchbox animation is almost right now. Preserve its overall choreography and timing.
>
> The remaining visible problems are:
> - The left thumb looks unnaturally bent while operating the tray.
> - The right hand looks awkward and contorted when reaching in to retrieve the match.
>
> Inspect individual finger joints, thumb opposition, wrist rotation, and the approach to the match. Give the left
> thumb a believable pushing motion and the right hand a natural thumb/index pinch.
>
> Do not compensate for an unreachable contact point by over-bending fingers. Adjust the supporting pose or approach
> path where needed.
>
> Also revisit the previously reported palm penetration during the strike, but distinguish what remains measurable
> offline from what I actually observed in game.
>
> 3. RAISE THE VISIBLE ACTIONS — ESPECIALLY THE GOLDEN INSPECTION
> The golden-cigarette animation plays, but it is too low in the normal first-person view. I have to freelook downward
> to see it properly.
>
> Review the framing of all the smoking animations and raise the important visible actions where necessary. The
> golden reveal, SPT stamp inspection, and finger twirl should be clearly readable while looking straight ahead.
>
> For the golden sequence:
> - Present the cigarette within the lower-middle portion of the screen.
> - Turn the SPT stamp toward the camera and hold it long enough to read.
> - Keep the twirl visible without fingers crowding the lens.
> - Blend naturally back into mouth placement and lighting.
>
> Do not apply a blanket upward offset to the entire rig. Preserve the mouth anchor, finger grips, flame-to-tip
> contact, and natural wrist/elbow poses. Adjust the presentation poses and their transitions individually.
>
> Do not force camera tilt or rely on freelook. Check the result at the current test settings and across supported
> FOV/aspect-ratio settings. Keep first-person framing adjustments from distorting third-person poses.
>
> 4. SMOKE STILL LOOKS UNNATURAL
> The new smoke still does not look convincing in game. Reassess the effect as a whole rather than simply increasing
> particle count or opacity.
>
> Review both mouth exhale and cigarette-tip smoke for:
> - Visible particle shapes, repetitive patterns, or obvious separate blobs.
> - Unnatural speed, direction, expansion, or dissipation.
> - Flat-looking rendering, harsh edges, and excessive brightness.
> - Incorrect emission placement or particles moving rigidly with the hands.
>
> The exhale should begin as a coherent breath, expand into soft irregular wisps, and gradually disperse. The
> cigarette should produce a thinner continuous trail from the current burning tip.
>
> Use suitable real smoke references to guide motion and appearance. Keep previously emitted smoke independent of hand
> movement, and verify it against bright and dark backgrounds. Maintain reasonable performance.
>
> 5. DEEPER-V GRIP: KEEP IT
> The deeper-V cigarette grip looks okay in game. Preserve it unless a specific adjustment is required for the fixes
> above. Do not unnecessarily redesign this part.
>
> 6. ITEMS NOT YET CONFIRMED BY MY FEEDBACK
> I have not provided a separate verdict on lighting puffs, the reported Zibbo flame offset, or the reported
> first-frame right-hand jump.
>
> Do not mark those as passed or failed based on this message. Investigate the logged ~2 cm flame offset and ~40 cm
> first-frame jump, checking whether they represent real rendered problems or sampling/setup artifacts. Give me a
> targeted test if visual confirmation is still needed.
>
> 7. FIX THE MATCH PINCH FOR BOTH MATCH TYPES
> The matches still look like they are floating beside the hand or glued to the index finger instead of being held.
> This needs to be corrected for both hunting matches and the standard matchbox.
>
> Create a believable thumb-and-index pinch:
> - Position the match shaft between the thumb pad and index-finger pad.
> - Bring both fingers into visible contact with opposite sides of the shaft.
> - Use natural finger bends without crushing the match into the mesh.
> - Keep the remaining fingers relaxed and clear of the match.
> - Leave enough shaft exposed to strike and light the cigarette safely and convincingly.
>
> Maintain this grip throughout extraction, striking, lighting, and withdrawal. The match must not slide across the
> index finger, float away from the thumb, or change position abruptly when attachment ownership changes.
>
> Author the finger poses and match attachment together. Parenting the match to a finger is only an implementation
> detail—it does not establish a convincing grip.
>
> Inspect close-ups from the first-person camera and a side angle, including intermediate frames. Verify contact
> against the actual glove meshes, not just bone positions. Preserve the match head's correct alignment with the
> striker and cigarette tip while fixing the grip.
>
> IMPLEMENTATION AND VERIFICATION
> Prioritize:
> 1. Physically correct hunting-match extraction.
> 2. Natural matchbox finger poses.
> 3. Readable first-person framing.
> 4. More convincing smoke.
>
> Preserve the working matchbox choreography, golden sequence structure, and deeper-V grip.
>
> Inspect full motion paths, not only key poses. Provide before/after previews from the normal FPS camera, with side
> views for extraction and finger contact. Clearly distinguish offline checks from in-game verification.
>
> Implement the changes, briefly explain the confirmed causes and fixes, and give me a short test checklist focused on
> the remaining uncertainties.

## Set up on another machine

The art in `.work/` is gitignored, so regenerate it, in a NEW folder (use your SPT path: `C:/HUH` on the work laptop, `H:/SPT4.1.X` at home):

    dotnet run -c Release --project tools/art -- .work/art
    python -I tools/art/gameart.py --spt <SPT> --art .work/art --bin src/Smoker.Client/Generated/toolparts.bin

Builds: add `--skip-matches --stall-minutes 20` to author.py (matches are debug only). It strips audio from the bundle; sounds are
WAVs in the DLL (tools/audio). The rest of `.work/` (armed fits, sound sources) exists only on the home PC: see CLAUDE.md.

Check one tool (each run ~10-40 min; run the four in parallel):

    python -I -u tools/clips/author.py --spt <SPT> --art .work/art --check --contact --only smoker_start_<zibbo|surv|match|hunt> --closeups .work/closeups

Quick motion-only check (a few minutes): drop `--contact --closeups`. Read: `motion` (cm/frame), `between keys`
(it refuses to write below |q| 0.9), `R/L wrist past comfort at N frames`, `extreme keys`, `opposite-sign` (must be
0), `clipping` (default / thickest / thinnest glove), `hold at` (clip vs fitter fingers: they must agree).
Close-ups: `<clip>_moments.png`, `<clip>.gif` (zoomed, FOV 26, aimed at the hands) and `<clip>_firstperson.png/.gif`
(the real game camera, FOV 65: judge framing and readability on these, not on the zoomed ones).

## Joel's decisions, 2026-11-25 evening (they supersede the dropped 2026-11-24 brief)

- Hunting matches: variant A, the card held back out (striker band toward the eye, struck without turning the card,
  `HUNT_BACK=1`). The matches are individually sealed: the PMC pops one out through the BACK of the card (pushed
  through its seal toward the right hand), takes it, strikes it on the band. Not slid out sideways.
- Golden cigarette: the 2026-11-24 brief's "special smoking style" is replaced by Joel's prompt below. Keep the 1% roll and
  the gold look (done: `Ignition.IsGolden`, `ToolLook.ApplyGolden`, F12 "Force golden cigarette").

Joel's golden prompt, verbatim:

> Rework the 1-in-100 golden-cigarette animation into a distinctive surprise moment with this exact sequence:
>
> 1. NORMAL START — The PMC brings the golden cigarette to their lips normally and prepares the selected lighter or
>    matches. Begin like an ordinary smoking interaction so the surprise is not immediately telegraphed.
> 2. PAUSE BEFORE IGNITION — Just before lighting the cigarette, the PMC notices something unusual and stops. Use a
>    short, deliberate hesitation rather than an abrupt animation freeze. The cigarette must remain unlit. Hold or
>    lower the ignition tool naturally while transitioning into the inspection.
> 3. REMOVE AND SHOW THE CIGARETTE — The PMC takes the cigarette out of their mouth and holds it in the lower-middle
>    foreground where the player can clearly see its gold finish. Give it a slight wrist turn so the material catches
>    the light. Keep the movement readable from the normal FPS camera without forcing a camera turn or pushing the
>    hand too close to the lens.
> 4. A UNIQUE FINGER TWIRL — Create a short, polished flourish: roll or twirl the cigarette between the index and
>    middle fingers, briefly supported by the thumb, then catch it back in a proper smoking grip. It should feel
>    confident and playful—an unmistakable rare animation—but remain physically believable. Author the finger
>    choreography and cigarette motion together: clear contact points throughout the roll; coordinate finger curls,
>    spread, thumb support, and wrist movement; preserve continuity when the supporting finger changes; no floating
>    cigarette, spinning in place independently of the fingers, mesh penetration, teleportation, or sudden rotation
>    flips; end with the filter correctly oriented for returning to the lips. Prefer one excellent, clearly readable
>    twirl over several complicated tricks. If the proposed finger roll cannot look convincing on this rig, use a
>    simpler controlled roll-and-catch with the same distinctive character.
> 5. RETURN AND LIGHT — After a brief final look, the PMC puts the filter back between their lips, resumes the
>    selected ignition sequence, and lights the cigarette. Ensure the lighter or match props remain accounted for
>    throughout the flourish. The twirling hand must be free. Lighters: pause before the actual strike/ignition, then
>    resume naturally. Matches: preferably pause before extracting or striking the match so the PMC is not awkwardly
>    juggling a burning match during the trick. Keep lids, trays, props, sounds, and events consistent with the phase
>    where the interruption occurs. Do not blindly resume a clip at a pose that no longer matches the hands.
> 6. SMOKE NORMALLY AFTERWARD — Once lit, return to the normal smoking animations, idle variations, burn-down, smoke,
>    and discard behavior. This replaces the earlier idea of a special golden smoking style: the unique moment is the
>    interrupted light-up and finger flourish. Keep the golden appearance, but do not repeat the trick during later
>    drags or add special buffs.
>
> IMPLEMENTATION REQUIREMENTS — Preserve the existing independent 1% selection chance. Trigger the reveal/flourish
> exactly once per golden cigarette. Keep normal cigarettes' animation behavior unchanged. Extend the action lifecycle
> to accommodate the flourish; don't let the game finish the item use while the animation continues. Prevent premature
> ignition, duplicate consumption, or repeated effect application. Support clean cancellation at every phase. Preserve
> golden appearance and state through burn-down and discard. Keep observed-player/Fika behavior consistent where
> supported.
>
> VALIDATION — Use the debug option to force a golden cigarette and test every ignition tool. Review the flourish at
> normal speed and frame by frame from first-person and side views. Check finger contact, prop ownership, mouth
> transfers, transition continuity, and cleanup. Implement the animation and provide an animated preview, clearly
> stating what has been verified in game versus offline.
>
> The goal is a memorable little "wait—what did I just find?" moment, followed by a confident finger trick and a smooth
> return to ordinary smoking.
