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
- **Buzz:** heals 60 HP over a minute. Stress Resistance goes up 15 and Attention, Perception and Endurance go up 10 for 4 minutes, then a 1-minute comedown. Another cigarette while it lasts adds nothing to it.

The pack's description in game lists the same numbers for one cigarette.

## Install

Copy into your SPT folder:

- `BepInEx/plugins/Smoker/` (every player)
- `SPT_Runtime/user/mods/Smoker/` (the server)

Updating: replace the whole `BepInEx/plugins/Smoker/` folder. The plugin and `smoker.bundle` in it belong together; an old
bundle with a new plugin shows no cigarette or lighter.

## Settings

- **In game (F12):** smoke duration, animation pace, how loud smoking sounds, how bright the ember, flame and smoke are, whether to show what's left in the pack after each cigarette, and whether the camera follows the animation's full head movement (on by default; off lets your Head Bobbing setting scale it).
- **Experimental (F12, off by default):** smoke with your weapon up. The cigarette stays in your lips after you light it, the weapon comes back, and your left hand takes the odd drag, or a look at it, when it's free. Use a pack again (or bind "Throw away cigarette") to throw it away. Only you see it. Works with Fontaine's Stance Overhaul, which it doesn't need.
- **Server:** `SPT_Runtime/user/mods/Smoker/config.json` holds every number above, whether a lighter is required, and the pack types. SPT creates it on first start and brings it up to date after an update (your values are kept; the previous file is saved as `config.json.bak`). Restart SPT after you change it.

## Your own brands

New brands are made from data, no code: a name, pack art, rarity, where they spawn and sell, and their own effects if you
like. Drop a file in `SPT_Runtime/user/mods/Smoker/variants/`. See [docs/variants.md](docs/variants.md) for the settings and
[docs/custom-cigarettes.md](docs/custom-cigarettes.md) for the artwork (templates in `docs/templates`).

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

Tests (they never copy anything into the install):

```
dotnet test tests/Smoker.Tests -p:SptRoot=<SPT folder>
```

The animations are written in Python (`tools/clips`, needs numpy and UnityPy). `tools/clips/author.py` writes them into the
bundle; [tools/README.md](tools/README.md) lists every tool and `CLAUDE.md` covers the full workflow.

## What's where

| Folder | |
|---|---|
| `src/Smoker.Client` | The BepInEx plugin, by area: `Core`, `Hands` (setting up the hands for a smoke), `Smoking`, `Armed` (weapon-up smoking), `Props` (cigarette, lighters, pack art), `Effects` (flame, smoke, ember), `Audio` |
| `src/Smoker.Server` | The SPT server mod: makes the packs smokable, adds the brands, writes `config.json` |
| `tests/Smoker.Tests` | Checks that run outside the game |
| `tools` | Clip authoring, art, audio and release tools ([tools/README.md](tools/README.md)) |
| `unity` | The shipped bundle (`Build`) and the base the clips are built on (`Source`) |
| `docs` | Brands, custom art, armed smoking, and design briefs (`docs/briefs`) |

The smoking sounds are CC0 recordings, credited in `tools/audio/CREDITS.md`.
