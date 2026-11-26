# Joel's systems brief, 2026-11-26 (variants, effects, addiction, audio)

Queued behind the animation brief in HANDOFF.md: start once the current animation build has been installed and
tested in game. Verbatim below.

## Joel's decisions (2026-11-26, before stage 1)

- Pack artwork: runtime PNG swap. A variant names a PNG in the mod folder; the client puts it on a per-variant material
  copy (inventory icon, inspect, world model). No game assets shipped, no per-variant bundles.
- Relief that touches effects the mod doesn't own (tremor, tunnel vision, concussion, stun, stim side effects, extending
  other positive buffs): KEEP as a feature behind an explicit config switch, on by default, described plainly; the only
  place the mod touches foreign effects. Everything else is owned-only.
- Time model: raid time as now, PLUS out-of-raid time (menus, hideout, game closed) at a configurable rate, capped per
  gap (default about 2 h of catch-up), so long breaks give bounded recovery.

---

Work on the existing smoking mod in its new repository:

https://github.com/JoelHauser/Smoker.git

This is the same smoking mod moved to a different repository. Inspect the code, repository instructions, current SPT version, item definitions, animation system, audio handling, and existing effects before implementing changes. Preserve the working smoking experience.

GOAL

Expand the mod into a configurable smoking system with:
- Easily added cigarette brands and variants.
- Different pack artwork and rarities.
- A coherent overhaul of smoking effects and addiction.
- Detailed audio synchronized with ignition, drags, and exhaling.

Implement the changes rather than stopping at a design proposal.

1. DATA-DRIVEN CIGARETTE VARIANTS

Create a shared configuration system for cigarette types so adding a new variant does not require copying behavior code.

Most variants will reuse the existing cigarette and pack models, with different pack artwork, names, and rarity.

Support:
- Stable item/variant identifier.
- Display name and description.
- Shared model reference.
- Pack artwork/material overrides.
- Optional cigarette appearance overrides.
- Cigarettes per pack.
- Smoking duration and consumption settings.
- Nicotine strength.
- Effect profile.
- Relative rarity and supported acquisition settings.
- Optional price and trader settings where applicable.

Separate the visual identity, gameplay effects, and loot distribution settings. A rare cigarette should not automatically be more powerful.

Reuse shared meshes and animations. Changing one pack's artwork must not change every pack through a shared material instance.

Inspect how the current mod represents packs and individual cigarettes, then extend that structure consistently. Ensure the correct cigarette variant and remaining quantity survive inventory moves, stacking rules, saving, and loading.

Provide a documented example variant using existing assets. If new artwork or compiled asset bundles require external authoring, clearly explain that workflow and provide the necessary configuration hooks without claiming missing assets are complete.

Do not invent or reuse conflicting item IDs.

2. OVERHAUL SMOKING EFFECTS

Review the current effects and replace scattered or conflicting logic with a centralized, configurable system.

Support distinct phases:
- Ignition.
- Active smoking and individual drags.
- Short-lived aftereffects.
- Effects wearing off.

Separate immediate smoking effects from accumulated nicotine exposure and withdrawal relief.

Allow configurable benefits and drawbacks using mechanics actually supported by the target game version. Consider effects related to stress, tremor, stamina, hydration, or other relevant game systems, but verify available APIs before choosing the implementation.

Design principles:
- Balanced and readable gameplay.
- No unlimited buff stacking through repeated smoking.
- Clear duration, intensity, stacking, and cooldown rules.
- Partial smoking produces proportional exposure and effects.
- Cancelling or interrupting a cigarette handles effects cleanly.
- Different nicotine strengths can matter without making every brand a separate behavior implementation.
- Descriptions explain gameplay effects without presenting smoking as healthy.

Do not overwrite unrelated vanilla or other-mod effects. Track and remove only effects owned by this mod.

3. CONFIGURABLE ADDICTION AND WITHDRAWAL

Add an optional nicotine dependence system with persistent progression.

Track separately:
- Recent nicotine exposure.
- Longer-term dependence.
- Tolerance, if implemented.
- Time since nicotine use.
- Withdrawal state.

Repeated use should gradually increase dependence. Withdrawal should develop after an appropriate period without nicotine, and dependence should gradually recover with abstinence.

Smoking can temporarily relieve withdrawal, but relief should not become an additional stackable super-buff.

Provide configuration for:
- Enabling/disabling addiction.
- Dependence gain and recovery.
- Withdrawal onset and severity.
- Tolerance behavior.
- Maximum penalties.
- Whether progression occurs outside raids.
- Overall effect strength.

Define the time model explicitly: raid time, game time, or elapsed real time. Handle save/load and offline gaps predictably, with bounded calculations.

Keep the default balance moderate and configurable. Do not assume exact timing or severity is medically realistic; this is a gameplay system.

Persist state per profile using the project's supported persistence mechanism. Prevent state leaking between profiles. Handle death, raid transitions, cancelled actions, and disabling the feature without leaving stuck penalties.

Expose a concise status through the existing settings/debug interface. Avoid intrusive HUD clutter.

4. DETAILED, SYNCHRONIZED AUDIO

Build an audio sequence tied to the actual smoking and ignition states.

Support appropriate sounds for the selected ignition source, including:
- Opening or handling a match package.
- Pulling or popping a Hunter match out of its package.
- Striking a match against the striker.
- Successful ignition.
- Match flame/burning.
- Extinguishing or discarding the match.
- Lighter opening, striking, flame, and closing where applicable.
- Subtle cigarette crackling during a drag.
- Inhaling.
- Exhaling.
- Final extinguishing or flicking, where supported by the existing animation.

Match sounds must correspond to match animations; lighter sounds must correspond to lighter animations.

Synchronize audio with animation events or the existing action timeline, rather than unrelated timers. Avoid duplicate playback when animations transition or restart.

For cigarette crackling:
- Use subtle, short layers during actual drags.
- Support several variations.
- Allow restrained pitch and volume variation.
- Stop or fade cleanly when a drag ends or smoking is interrupted.

For exhaling:
- Align the sound with the actual exhale and visible smoke.
- Avoid excessive volume or repetitive identical playback.
- Allow separate controls for breathing and combustion sounds.

Provide independent volume controls for:
- Package handling.
- Ignition devices.
- Cigarette crackle.
- Inhaling/exhaling.

Determine whether these sounds are local cosmetic audio or can be heard by AI/other players. Preserve existing behavior unless deliberately changed, and document it. Do not accidentally make subtle cosmetic sounds trigger AI hearing.

5. AUDIO ASSETS AND FALLBACKS

Inspect existing audio assets before adding dependencies.

- Reuse appropriate existing or legally distributable assets.
- Do not download or redistribute unlicensed audio.
- Support a documented custom-audio directory and configuration mapping.
- Provide sensible fallbacks when optional clips are absent.
- Missing sounds must not break the smoking action.
- Do not claim the audio overhaul is complete if the playback hooks exist but the required clips are missing.

Document required filenames, supported formats, intended sound events, and how to add alternate clips.

6. PRESERVE AND IMPROVE THE EXISTING EXPERIENCE

Ensure the new systems work with the current:
- First-person hand animations.
- Cigarette positioning and scale.
- Lighting sequence.
- Smoke and exhale effects.
- Cigarette shortening or consumption.
- End-of-cigarette flick/disposal.
- Supported ignition items.

Check for regressions such as cigarette scale increasing across uses, duplicate props, floating effects, clipped hands, missing end animations, and sounds continuing after interruption.

Handle weapon changes, inventory actions, death, raid exit, and other supported interruptions consistently.

Cache shared assets and avoid repeated disk loads during smoking. Keep ongoing addiction/effect updates lightweight rather than scanning every frame.

7. SETTINGS AND AUTHORING DOCUMENTATION

Organize settings into clear groups:
- Cigarette Variants.
- Gameplay Effects.
- Addiction.
- Audio.
- Advanced / Debug.

Provide concise instructions for adding a new cigarette variant:
1. Create a variant entry with a unique ID.
2. Reference the shared model.
3. Assign pack artwork.
4. Choose an effect profile and nicotine strength.
5. Configure rarity/acquisition.
6. Validate and test the item.

Include configuration validation with actionable errors. One invalid optional variant should not crash the entire mod.

8. VERIFICATION AND DELIVERY

Verify:
- Two variants sharing a model but using separate artwork assignments.
- Correct quantities and variant identity after saving/loading.
- Full and partial cigarette consumption.
- Repeated use without uncontrolled effect stacking.
- Dependence growth, withdrawal, relief, and recovery.
- Disabling addiction without residual penalties.
- Match and lighter audio sequences.
- Crackle and exhale synchronization.
- Interruption cleanup.
- Missing optional audio assets.
- Repeated smoking without accumulating props, audio sources, or effects.

Use the repository's actual build and test tools. Clearly distinguish automated checks from in-game validation, and identify anything that still requires testing inside SPT.

Implement in reviewable stages. Finish with:
- What changed.
- How to add a cigarette variant.
- Default gameplay behavior and tuning controls.
- Audio assets included versus still needed.
- Build/test results.
- Remaining compatibility or in-game testing requirements.
