# Armed smoking ("weapon ready")

The default since 2026-12-03 (F12 General "Default smoking mode"; keys "Smoke with weapon ready" / "Smoke with weapon lowered",
unbound; `src/Smoker.Client/Start`). Code: `src/Smoker.Client/Armed/ArmedSmoke.cs`, with hooks
in `SmokeEvents.SmokerHandoff`, `LighterRule` (plan / one at a time), `SmokeDurationPatch` (use time), and the
`SmokerHandoff` clip event written by `tools/clips/build.py`.

## What the game gives us (EFT 0.16.9, decompiled 2026-11-27)

- **Left-hand IK on a weapon.** `Player.VisualPass` → `IkProcess` sets each arm's `LimbIK` target to the weapon
  animator's marker (`_markers[i]`), blended toward a foregrip target (`_ikTargets`) by distance, then
  `IkApply` solves and `HandPosers[i].ManualUpdate` poses the fingers. The game's own "left hand leaves the weapon"
  hook is `LeftHandInteractionTarget` + `ThirdIkWeight` (used by `DoorInteractState` via
  `MovementContext.SetIKInteraction`). We **don't** use that field (doors own it); a postfix on `IkProcess` blends the
  solver's target, which already holds this frame's live weapon grip, toward our pose. So the hand always leaves from
  and returns to the current weapon's own grip, and the right hand is never touched.
- **When the game lets the left hand go.** `MovementContext.SetInteractInHands` refuses when mounted, sprinting, on a
  stationary weapon, or when `FirearmsAnimator.IsIdling()` is false (reload, malfunction, check, switch...).
  `ArmedSmoke.CanGesture` uses the same rules, plus aiming, trigger, inventory, lean, left stance, door IK, animated
  interactions, movement states other than Idle/Run, a destroyed left arm, and the left IK weight below 0.95.
- **Fingers.** The game writes the finger bones every frame, so a `VisualPass` postfix lays the session's grip over them (the
  bind and swing table from Mercy's `Fingers.cs`: child along -X, flexion about +Z).
- **Ending the use naturally.** `MedEffect.AddWorkTime(t, reset: true)` while Started sets the work time to "now +
  t". The use then completes without `_interrupted`, so `Residue` applies the effects once. The pack's resource drops by one cigarette (`SmokePatch` amount) and
  the game re-draws the weapon itself. Energy and hydration still due are rescaled into the shorter rest.
- **The camera.** `ProceduralWeaponAnimation.HandsContainer.CameraTransform` ("Cam") is found again for each
  weapon prefab and moves toward the sight when aiming. The cigarette's lips pose lives in its frame, read every
  frame.

## Flow

1. `Player.Proceed(FoodDrink)` prefix (`LighterRule`): the weapon is still in hand. If the mode is weapon ready and the
   state is supported (a firearm, right shoulder, not mounted), the pack is planned armed. If one is already in the
   lips, the new smoke is refused ("Finish the cigarette in your mouth first.").
2. `SmokeDurationPatch`: an armed use only needs to outlast the light-up (6.5 clip s at the pace, plus 1.5 s).
3. The normal light-up plays (any supported lighter, golden included). At `SmokerHandoff` (0.1 s after the flame
   goes out, cigarette alone in the lips) `ArmedSmoke.Start` copies the dressed cigarette and carries its burn over
   (`CigaretteBurn.MoveTo`: same ash, coal, char and canoe). Until the handoff the burn is budgeted over the armed
   cigarette's whole time, not the cut-short use. The hands-prefab cigarette's renderers are hidden, the
   hands lower (ABORT 0), and the use ends in about 1 s. If the use isn't Started yet, or anything is missing, the
   smoke goes on the normal way.
4. While it burns (the F12 smoke duration x the variant's durationScale, from the handoff): tip smoke, coal, burn down.
   Breathing (`ArmedPuffs`) needs no hand: a draw on the cigarette in the lips every 5-9.5 s, let out 0.45-0.9 s later, both
   hands on the weapon. Separately (`ArmedSchedule`) the left hand comes up 4.5-7.5 s after the handoff and then every 9-16 s: an
   inspection until one has got into view, then a drag at the lips, a drag taken out for the exhale or another inspection. Only
   when `CanGesture` has held for 0.6 s; deferred otherwise, never forced. A hand at the lips asks the breathing for its draw, so
   there is one draw and one exhale at a time; the strand at the tip goes on, thinner, through a draw. F12 Debug "Force armed
   gesture" and "Inspect now".
   The way there (`ArmedGrip.ReachAt`): to a place standing off the cigarette, the hand open; onto it; then the fingers
   close. Back the same way round. Never through the cigarette.
   Stances (Fontaine's Stance Overhaul, optional, `StanceMod`): drags and inspections only in none, low ready and patrol; a change
   of stance puts the cigarette back. The final toss isn't held back.
5. Burnt down: the discard waits for a safe moment. The ember dies 4 s after the end (no burning on). If there's no
   safe moment it stays in the lips until there is one. See Discards. It happens once, and the session
   ends when the hand is home.
6. Interruptions: any gate failure (or a stance change) mid-gesture sends the hand back to the live grip in 0.15 s. With the
   cigarette in the hand: aiming, firing, a lean or a step leave it 0.26 s to go back in the lips first (no input waits for
   it), and so do a door, a pickup and the inventory (HandsWatch; the hand already taken by the game's animation: straight back to
   the lips); a reload or another weapon drop it. Death drops it. The raid ending or the player vanishing cleans
   everything up (copy, smoke, exhale, IK and finger override).

## The light-up at the side of the mouth (2026-12-03, ArmedSide)

Everything the clip carries hangs from the hands prefab's "weapon" bone. Armed, that bone is moved about the mouth (34 mm left, not turned: the cigarette keeps its 7 deg to the right) before the
arm IK reads the markers, easing in while the pack is opened, so hands, lighter, flame and cigarette stay as they are against each other, and the
cigarette is left where it stays. The left hand goes back to the weapon once. If the side was never reached, the left hand moves it over (Adjust).
Of 191 weapon containers it is inside 6 to 8 when aiming (straight ahead: 72).

The cupped hand turns to the mouth by way of a fixed pose (ArmedGrip.Via): the shortest turn twisted the forearm the wrong way round on 125 of 154 firearms.

## Discards

Three, matching the ordinary ones (`ArmedToss`: flick, roll, side), never the same one twice running; F12 "Force discard
variant" picks one. Reach, a short pinch (0.16 s), carried out to where a drag is held (0.46 s; `ArmedGrip.OutAt`), thrown there
with a few centimetres of hand, then home in 0.62 s. With the weapon raised in front of the face (`StanceMod.ShowsCigarette`)
it is made nearer the lips (0.35 of the way). The hand goes left or ahead, never toward the weapon.
The mouth covered meanwhile (docs/mouth-gear.md): it falls from where it is, the hand goes back in 0.15 s. The cigarette leaves with the palm's
speed, what the wrist's turn adds at the cigarette, and the fingers' push.

## Weapon states

- Smokes the ordinary way (checked in `SupportedWeapon` as the smoke starts): no firearm in the hands, mounted, a stationary
  weapon, left shoulder.
- Cigarette stays in the lips, gestures wait (`CanGesture`): weapon busy, trigger held, aiming, inventory, door, sprinting,
  leaning, mounted, left shoulder, any state but standing or moving normally, an interaction, a destroyed left arm.
- Clearance, estimated from the game's files for 191 weapon containers, about 150 of them firearms (each container's base mesh in its rest pose, the rig's camera at
  the hip and at the weapon's aim point; no attachments, sway, recoil or procedural offsets): at the hip the cigarette is
  88 mm or more from every weapon. Aiming, 3 come within 2 mm (AUG A1, AUG A3, one M60E4: up to 0.6 mm in), all beside the
  filter. Stocks (.work/lab/stocks.py: 1966 pairs the item database allows, 86 weapons, 188 stocks, at their anchors; 433 more
  had no readable mesh): at the hip 93 mm or more; aiming, 5 pairs come within 2 mm and 4 of them touch or clip, by up to
  2.8 mm: the MPX/MCX brace on the MCX and the MPX, the early MPX/MCX stock on the MCX, the wood stock on the SV-98. Not
  measured: 14 containers with no usable mesh (RPDN, M3, AUG A3 black and others), optics and other attachments, folded
  stocks, and the left hand's way to the weapon.

## The hand (2026-11-29, ArmedGrip.cs)

- Frame order (decompiled): the arm IK runs unsquashed; `FirstPersonStrategy.ApplyFovAdjustments` squashes the hands right after
  it in the same LateUpdate and takes it off at the end of the frame. Clip events, Update and the IK never see the squash;
  `Application.onBeforeRender` does. Poses are worked out as drawn and un-squashed about the camera for the IK. Before this the
  palm was 16 / 9 / 1.5 mm off (V / pinch / cupped), the thumb never touched, and the copy was 25% too long.
- Grips fitted on the left glove (three meshes): skin 1.9 mm in to 1.1 mm off at squash 1 to 0.65. The rig's left and right bones
  mirror but their rest rotations don't (up to 45 deg): shapes made on the left rest pose can't match the right hand's.
- The way there and back, measured against 154 firearms' base meshes at the hip (default and thickest glove, forearm as a
  3.3 cm capsule; .work/lab/path_final.py): past the first third of the reach, the trip out and all three discards: none touched
  in any grip (before: V 48, pinch 5, cupped 41). Within the first third the hand is still leaving the grip. Not measured:
  attachments, sway, recoil, the game's own finger pose on each weapon, its elbow goal.

## The hand as drawn, and the black spots

- The game squashes the arm about the ribcage and the camera about the hands prefab, which leaves a constant offset along the view (5.2 mm in
  the raids). `MeasureError` measures it every steered frame and takes it off: 0.0 mm at every take since, but see CLAUDE.md (a camera
  that turns by itself, as in free look, spoils it).
- Before the approach was fitted the glove went through the cigarette on every reach; now 0.2 mm in at most before the fingers close.
- The dark spots on the paper are neither the glove nor its shadow (captures of 2026-11-29: the paper is white with the arms hidden and still casting
  shadow, black with them shown and casting none): a screen-space effect. Not fixed.
- A shot puts the cigarette back in the lips; only a reload or another weapon drops it (doors, pickups and the inventory put it back since 2026-12-11). Putting it out: use a
  pack again, or the F12 key (`CancelByPlayer`).

## Switching mid-smoke (2026-12-06, SmokeSwitch)

The "Toggle smoking mode" key changes the lit cigarette over too. Weapon up: before the light-up's handoff, the smoke becomes armed and
hands over there (no side move: the lips take it to the corner afterwards, ArmedSide.ToSide); while smoking, at the next drag with the
cigarette within 12 mm of where the lips held it (`SmokeEvents.StepSwitchArmed`), through the same takeover as the handoff. Weapon down:
the pack is used again as a "resume" (`ArmedSmoke.RequestLower`, after the left hand is home): no light-up, the smoking clip is entered on
a drag from the off-screen pose, the armed cigarette eased to the middle of the lips, and the drag's hand takes it there (burn and look
moved over, `GiveToHands`). That use lasts the burn left + 1.5 s, and counts as interrupted at its residue (no second cigarette, no
effects twice). Needs a pack on the body. Confirmed in game 2026-12-06 (client 23).

A cigarette taken over at a drag settles (0.9 s) at the pose the lips held it in, position and angle, not the drag's: the light-up
handoff's (`SmokeEvents.RememberLips`) or, after a weapon down, the armed centre (`ArmedSmoke.CentrePose`). The drag's right hand angles it
into the raised weapon's stock, where it was hidden but for its tip smoke (fixed in client 23). `ArmedSmoke.Visible.cs` re-shows the
cigarette in the lips if anything switches it off, and says what did.

## Not done / not known (prototype)

- The elbow's path and whether the IK reaches the lips from every weapon pose have only been seen with a few weapons.
- Other players (Fika) don't see the armed cigarette or the gestures. The third-person body isn't involved.
- The golden cigarette keeps its look but not its live reflection probe after the handoff.
- Underbarrel launcher mode, bipods and one-handed states are untested; the prototype only checks the states above.
- An old bundle (no `SmokerHandoff` event) with the setting on gives a short normal smoke with a discard.
