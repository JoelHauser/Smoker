# Smoker

Smoke the cigarettes in your stash. A mod for SPT 4.1 (EFT 0.16.9) that works with Fika.

Every pack holds 20 cigarettes: Apollo Soyuz, Malboro, Wilston and Strike. Each smoke has a full first-person animation:

- **Light up** with whatever lighter you carry: a disposable lighter, Zibbo, Golden Zibbo or SurvL. Each one has its own moves, flame and sound.
- **Smoke** in one of three grips (between the fingers, pinched or cupped). Drags and idles vary, the cigarette burns down and drops ash, and you exhale real smoke.
- **Finish** with a flick, a drop or a toss to the side. Click while you smoke to throw it away early.
- One cigarette in a hundred is **golden**.

In Fika, other players see you smoke.

## What a cigarette does

- **Item:** +3 energy, -0.5 hydration, 3 minutes of painkiller.
- **Calm:** heals 60 HP over a minute. Stress Resistance goes up 15 and Attention, Perception and Endurance go up 10 for 4 minutes, then a 1-minute comedown. Another cigarette within 90 seconds has half the effect.
- **Relief:** stops hand tremor and tunnel vision, shortens contusion and stun, and softens other stimulants' side effects. Positive buffs already running last a little longer.
- **Too many:** a 4th cigarette within 2 minutes starts a coughing fit.

## Addiction

Every cigarette adds to your addiction. Above 20%, going without one brings cravings, then withdrawal: restlessness, shakes, headaches, tunnel vision and worse, getting stronger over the raid. A smoke ends it. Stay off them and the addiction fades.

## Install

Copy into your SPT folder:

- `BepInEx/plugins/Smoker/` (every player)
- `SPT_Runtime/user/mods/Smoker/` (the server)

## Settings

- **In game (F12):** smoke duration, animation pace, how loud smoking sounds, how bright the ember, flame and smoke are, and whether the camera follows the animation's full head movement (on by default; off lets your Head Bobbing setting scale it).
- **Experimental (F12, off by default):** smoke with your weapon up. The cigarette stays in your lips after you light it, the weapon comes back, and your left hand takes the odd drag, or a look at it, when it's free. Use a pack again to throw it away. Only you see it. Works with Fontaine's Stance Overhaul, which it doesn't need.
- **Server:** `SPT_Runtime/user/mods/Smoker/config.json` holds every number above. SPT creates it on first start; restart SPT after you change it.

## Building from source

You need the .NET SDK and an SPT 4.1 install:

```
dotnet build Smoker.sln -c Release -p:SptRoot=<SPT folder>
```

This copies the plugin, `unity/Build/smoker.bundle` and the server mod into that install. Add `-p:DeployToSpt=false` to build without copying.

The lighters use the game's own models, cut from your install, so they aren't in the repo. Generate them once before building, or the plugin falls back to simpler models (the build warns you):

```
dotnet run -c Release --project tools/art -- .work/art
python -I tools/art/gameart.py --spt <SPT folder> --art .work/art --bin src/Smoker.Client/Generated/toolparts.bin
```

The animations are written in Python (`tools/clips`, needs numpy and UnityPy). `tools/clips/author.py` writes them into the bundle. `CLAUDE.md` covers the full workflow.
