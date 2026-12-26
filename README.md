![SMOKER](docs/page/images/logo2.png)

Smoke the cigarettes in your stash, and cigars. A mod for SPT 4.1.x and SPT 5.0 that works with Fika.

- **Use a pack and your character smokes one, start to finish.** Out of the pack, lit, smoked down to the filter, and thrown away.
- **Keep your gun up.** The cigarette stays in your lips while you move and fight, and your free hand takes a drag when it can.
- **No two cigarettes play out the same.** Three grips, four lighters, fifteen different draws and idles, three ways to get rid of it.

![Four light-ups: a Zibbo by an oil lamp, a Zibbo over a sunlit courtyard, a SurvL, a disposable lighter in the dark](docs/page/images/lineup2.jpg)

## What happens

- **Taking one out.** Flip the lid, tap one up, then either bring the pack to your lips or draw the cigarette out with your other hand. A pack holds 20. Take the last one and the empty pack is crushed in your fist and thrown away.
- **Lighting it.** Whichever lighter you carry is the one you use (or pick one in F12): the disposable, the Zibbo, the Golden Zibbo or the SurvL. Each has its own moves, flame and sound.
- **Smoking it.** Between the fingers, pinched, or cupped with the lit end turned into your palm. Long draws, quick puffs, deep ones held in; in between, your character taps the ash, looks at the ember, glances away.
- **It burns.** The cigarette burns down, the ash drops, and the coal brightens on every draw. The smoke is lit by the world around you.
- **Getting rid of it.** A flick, a drop, or a toss to the side. Click while you smoke to throw it away early.
- **One in a hundred is golden.**
- **Every pack does something different.** Depending on the pack, a cigarette can give energy, hydration and pain relief, regenerate health, energy or hydration over time, boost skills, max stamina, stamina recovery or carry weight, slow down how fast you get hungry, stop bleeding or cure a contusion, intoxication or radiation, and some come with a drawback like shaky hands or tunnel vision. The pack's item card shows what one cigarette does.
- **11 new cigarette packs.** Added to the game as new items: in containers, lying around and on bots, and on the flea market. The rarer the pack, the harder it is to find, the more it's worth and the stronger its effects.
- **Its own sounds.** The pack, the lid, every lighter's click, flick and catch, each draw and exhale, the empty pack crushed in your fist. Heard by anyone close by; bots never hear them.
- **Mouth covered?** Raise your face shield or take off your mask first. Balaclavas and shemaghs are fine. Or turn on **Smoke through masks and face shields** in F12. Modded gear: [docs/mouth-gear.md](docs/mouth-gear.md).

## Cigars

![Three cigar boxes opened in one motion, then a cigar is taken out, lit and smoked](docs/page/images/cigars.gif)

For when a cigarette is over too soon. Cigar boxes are items like the packs: use one and your character opens the lid, takes a cigar out, shuts the box and toasts the end over the flame before drawing on it.

- **Five new cigar boxes.** Two shapes, a narrow one of 10 and a wide one of 20, each with its own art and bands. You can see how many are left when the lid goes up.
- **Finding them.** In containers, lying around, on bots for some of them, and on the flea market. The rarer the box, the more it's worth and the stronger the skill boosts you get, for ten minutes.
- **A long, slow smoke.** A cigar burns for ten minutes. Set it anywhere from 1 to 30 in F12.
- **Everything a cigarette does.** All four lighters, weapon up or down, its own sounds, and one in a hundred is golden.

## Smoke with your weapon up

Light up, and the cigarette goes in your lips while your weapon comes back up. You draw on it every few seconds with both hands on the gun, and now and then your left hand comes off to take a drag or look at the ember. Aim, fire, lean or move off and it goes straight back into your lips. When it's burnt down, your left hand throws it away at the first safe moment.

Rather put the gun away while you smoke? Set **Default smoking mode** to WeaponLowered in F12, or bind **Toggle smoking mode** to switch between the two whenever you like, even mid-cigarette. Smoking with the weapon lowered, your character in the inventory's Overall tab smokes along.

## Install

**Requires:** SPT 4.1.x or SPT 5.0. Each has its own zip, so take the one that matches yours.

Unzip into your SPT folder. Both parts are needed:

- `BepInEx/plugins/Smoker/`: the client. Every player needs it.
- `SPT_Runtime/user/mods/Smoker/`: the server part.

**Updating:** replace the whole `BepInEx/plugins/Smoker/` folder. The plugin and the `.bundle` files beside it belong together.

**Uninstall:** delete both folders, and `BepInEx/config/com.mybutthasarash.smoker.cfg` for the settings.

## Controls

| Key | What it does |
|---|---|
| Use a pack | From your inventory or a quick slot: lights a cigarette (or a cigar, from its box) in your default smoking mode |
| Left click | While you smoke with the weapon lowered, throws the cigarette away early |
| **Smoke with weapon ready** | Lights up straight from your pockets, rig or backpack, weapon up. Unbound until you set it |
| **Smoke with weapon lowered** | The same, with the weapon away for the whole cigarette. Unbound until you set it |
| **Toggle smoking mode** | Switches between the two, also for the cigarette you're smoking. Unbound until you set it |
| **Throw away cigarette** | Throws away the cigarette in your lips while your weapon is up. Unbound until you set it |

## Settings

In F12, under **Smoker**: which lighter you use (Auto picks the first one you carry), how loud smoking is, how long a cigar burns, your default smoking mode, the keys above, and whether to see what's left in the pack after each cigarette. Everything else is kept out of the menu; it is still in `BepInEx/config/com.mybutthasarash.smoker.cfg`.

On the server, `SPT_Runtime/user/mods/Smoker/config.json` holds the effects, the smoke length and whether a lighter is required (it isn't by default). SPT creates it on first start and keeps your values when the mod updates. Restart SPT after changing it.

## Compatibility

- **[Project Fika](https://sp-mod.com/mod/2326/project-fika):** supported. Other players see you smoke, with one hold for the whole cigarette, and don't see the cigarette while your weapon is up.
- **[SPT Stance Overhaul](https://sp-mod.com/mod/3136/spt-stance-overhaul):** supported. With your weapon up, your hand only leaves it in a relaxed stance, and changing stance puts the cigarette back in your lips. Smoker doesn't need it.

Found something odd? Reports with your `BepInEx/LogOutput.log` are welcome.

## Building from source

This branch builds the SPT 4.1.x version; the SPT 5.0 one is on the `spt-5.0` branch. You need the .NET SDK and an SPT 4.1 install. Build without copying anything into it:

```
dotnet build Smoker.sln -c Release -p:SptRoot=<SPT folder> -p:DeployToSpt=false
```

Leave out `-p:DeployToSpt=false` to copy the plugin, the bundle and the server mod into that install.

The lighters use the game's own models, cut from your install, so they aren't in the repo. Generate them once before building (Python 3 with numpy and UnityPy), or the plugin falls back to simpler models and the build warns you:

```
dotnet run -c Release --project tools/art -- .work/art
python -I tools/art/gameart.py --spt <SPT folder> --art .work/art --bin src/Smoker.Client/Generated/toolparts.bin
```

Tests (they never copy anything into the install):

```
dotnet test tests/Smoker.Tests -p:SptRoot=<SPT folder>
```

A release zip (runtime files only):

```
python -I tools/release/pack.py --out Smoker-<version>.zip
```

The animations are written in Python (`tools/clips`); `tools/clips/author.py` builds them into the bundle. [tools/README.md](tools/README.md) lists every tool.

| Folder | |
|---|---|
| `src/Smoker.Client` | The BepInEx plugin |
| `src/Smoker.Server` | The SPT server mod: makes the packs smokable, adds the custom cigarettes, writes `config.json` |
| `tests/Smoker.Tests` | Checks that run outside the game |
| `tools` | Animation, art, audio and release tools |
| `unity` | The shipped bundle (`Build`) and the base the animations are built on (`Source`) |
| `docs` | Gear rules, armed smoking, the mod page and design notes |

The smoking sounds are CC0 recordings, credited in [tools/audio/CREDITS.md](tools/audio/CREDITS.md).

## License

[MIT](LICENSE).
