<!--
  The mod-page description. Paste everything below this comment into the listing.
  Check it in the Forge editor's preview before saving.

  Written the way Mercy's page is: "what does this mod do?" in the first lines, the flavour after.
  The Forge shows the word "Tarkov" as "T*****", so say "EFT". No emojis. Never name a cigarette brand:
  say "custom cigarette items" (Joel, 2026-12-04).

  Forge extras used (raw HTML is stripped):
    - a blockquote followed by a line "{.is-info}" / "{.is-danger}" becomes a coloured box; blockquote lines
      next to each other merge into one paragraph, so give each its own paragraph;
    - "## Title {.tabset}" turns the ### headings under it into tabs, up to the next ## heading (no closing marker).

  Art (docs/page/images), all from Joel's own in-game shots in H:/CIGS/smoker:
    logo.png        the SMOKER wordmark, transparent, cream for the dark theme: tools/page/make_logo.py
    lineup.jpg      four light-ups on four maps, stacked: tools/page/make_page_images.py
    armed.jpg, lobby.jpg, idea.jpg: the same script (cut above the SPT watermark line, resized only)
    take.webp, light.webp, smoke.webp: looping clips, tools/page/webp.py
    thumbnail.png   square, for the Forge thumbnail (the mural light-up with the logo)
  Images are served from the repository, so they show once pushed to main.
  Shots still to get (SHOTS.md): the finish, the grips, the golden cigarette, the crushed pack.

  Short-description field:
    "Smoke the cigarettes in your stash. Out of the pack, lit with whatever lighter you carry, smoked down to the filter, even with your gun up. No two cigarettes play out the same."

  Confirm before posting:
    - Version on the Forge, and a GitHub release with the zip (none yet; the plugin says 0.2.1).
    - Licence, and the Forge's "custom AI disclosure" field.
-->

![SMOKER](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/logo.png)

> **What this mod does:** it lets you smoke the cigarettes in your stash.
>
> - **Use a pack and your character smokes one, start to finish.** Out of the pack, lit, smoked down to the filter, and thrown away.
> - **Keep your gun up.** The cigarette stays in your lips while you move and fight, and your free hand takes a drag when it can.
> - **No two cigarettes play out the same.** Three grips, four lighters, fifteen different draws and idles, three ways to get rid of it.
>
> It's a small thing. You lean on a wall at the edge of a raid, the lighter clicks, the flame lights up your hands for a second, and the smoke drifts off. That's the mod.

{.is-info}

## What happens

![Four light-ups on four maps: a Zibbo at a factory mural, a Zibbo on a balcony, a SurvL under a NO AIR sign, a disposable lighter in a dark room](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/lineup.jpg)

- **Taking one out.** Flip the lid, tap one up, then either bring the pack to your lips or draw the cigarette out with your other hand. A pack holds 20. Take the last one and the empty pack gets crushed in your fist and thrown away.
- **Lighting it.** Whichever lighter you carry is the one you use: the disposable, the Zibbo, the Golden Zibbo or the SurvL. Each has its own moves, flame and sound. A couple of short draws while it catches.
- **Smoking it.** Between the fingers, pinched, or cupped with the lit end turned into your palm. A long draw with the elbow propped, a quick puff, a deep one held in. In between, your character taps the ash, looks at the ember, glances away.
- **It burns.** The cigarette burns down, the ash drops, and the coal brightens on every draw. The smoke is lit by the world around you: grey in daylight, almost gone in the dark.
- **Getting rid of it.** A flick, a drop, or a toss to the side. Click while you smoke to throw it away early.
- **One in a hundred is golden.** You'll know when you take it out.
- **It does something.** Each cigarette gives +3 energy, -0.5 hydration and three minutes of painkiller.

| **Take one out** | **Light up** | **Smoke** |
|---|---|---|
| ![Flipping the lid and tapping a cigarette up](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/take.webp) | ![Lighting up with a Zibbo](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/light.webp) | ![A drag, then the exhale rolling off the wall](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/smoke.webp) |

## Smoke with your weapon up

![A cigarette in the left hand, a rifle up in the right, in a forest](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/armed.jpg)

You don't have to choose between a cigarette and a gun. Light up, and the cigarette goes in your lips while your weapon comes back up.

| You're... | The cigarette... |
|---|---|
| **Holding a position or walking** | Stays in your lips. You draw on it every few seconds with both hands on the gun, and now and then your left hand comes off to take a drag or look at the ember |
| **Aiming, firing, leaning or moving off** | Goes straight back into your lips if it was in your hand. Nothing you press waits for it |
| **Reloading, opening a door or your inventory, switching weapons** | Drops, if it was in your hand at that moment |
| **Burnt down** | Gets thrown away by your left hand at the first safe moment |
| **Done with it early** | Goes when you use a pack again, or press **Throw away cigarette** |

![A cigarette held low beside a raised rifle in a ruined lobby](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/lobby.jpg)

Prefer it the old way? Set **Default smoking mode** to WeaponLowered and the weapon stays away for the whole cigarette. Without a gun in your hands, or with it on your left shoulder or mounted, you always smoke that way.

## The idea

![Hands lit by a lighter at the foot of a dark stairwell, a thread of smoke rising](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/idea.jpg)

I don't smoke, and I never have. But leaning on a wall in a quiet corner of a raid, waiting out the extract timer with a cigarette, is a vibe, and EFT never let you have it.

So I built it, and it turned into the biggest thing I've made for SPT. Every hand pose, lid flip, flame and puff of smoke was made for this mod and checked frame by frame, so it looks like a person smoking and not a canned animation.

> **Health warning:** this is the only safe way to smoke. In EFT a cigarette costs you half a point of hydration. In real life it costs a lot more.

{.is-danger}

## Field manual {.tabset}

### Install

**Requires:** SPT 4.1.x

Unzip into your SPT folder. There are two parts, and both are needed:

- `BepInEx\plugins\Smoker\` is the client. Every player needs it.
- `SPT_Runtime\user\mods\Smoker\` is the server part. Only the server needs it.

**Updating:** replace the whole `BepInEx\plugins\Smoker\` folder. The plugin and the `smoker.bundle` beside it belong together: an old bundle with a new plugin shows no cigarette or lighter.

### Controls

| Key | What it does |
|---|---|
| Use a pack | From your inventory or a quick slot, like any other item: lights a cigarette in your default smoking mode |
| Left click | While you smoke with the weapon lowered, throws the cigarette away early |
| **Smoke with weapon ready** | Lights up straight from your pockets, rig or backpack, and smokes with your weapon up. Unbound until you set it |
| **Smoke with weapon lowered** | The same, with the weapon away for the whole cigarette. Unbound until you set it |
| **Throw away cigarette** | Throws away the cigarette in your lips while your weapon is up. Unbound until you set it |

The keys are in F12 under **General**. The two smoke keys take the pack you used last; otherwise your pockets first, then your rig, then your backpack.

### Settings

In the F12 menu, under **Smoker**:

- **General:** how long a cigarette lasts, how fast the animation plays, how loud smoking is, your default smoking mode, the keys above, whether to see what's left in the pack after each cigarette, and whether the camera follows the animation's head movement (off lets your Head Bobbing setting scale it).
- **Visuals:** how bright the ember and the flame are, and how thick and bright the smoke is.
- **Compatibility:** masks and helmets the mod gets wrong (see Compatibility).
- **Debug:** for testing; leave it alone.

On the server, `SPT_Runtime\user\mods\Smoker\config.json` holds the effects, the smoke length, whether a lighter is required (it isn't by default), and the pack types. Restart SPT after changing it. Your values are kept when the mod updates.

### Custom cigarettes

Add cigarette items of your own, with no code: a name, pack art, rarity, where they spawn and sell, and their own effects if you like. Drop a file in `SPT_Runtime\user\mods\Smoker\variants\`. The [item guide](https://github.com/JoelHauser/Smoker/blob/main/docs/variants.md) covers the settings, and the [artwork guide](https://github.com/JoelHauser/Smoker/blob/main/docs/custom-cigarettes.md) covers the pack art, with templates.

### Compatibility

- **[Project Fika](https://sp-mod.com/mod/2326/project-fika):** supported, not fully tested yet. Other players see you smoke, with one hold for the whole cigarette, and don't see the cigarette while your weapon is up.
- **[SPT Stance Overhaul](https://sp-mod.com/mod/3136/spt-stance-overhaul):** supported, not yet tested in a raid. With your weapon up, your hand only leaves it in a relaxed stance (none, low ready or patrol), and changing stance puts the cigarette back in your lips. Smoker doesn't need it.
- **Masks and face shields:** you can't smoke with your mouth covered, so raise the shield or take the mask off. For a modded mask or helmet the mod gets wrong, add its item id under **Compatibility** in F12.

### Good to know

- **No lighter?** By default you can still smoke. The server's `config.json` can make a lighter required.
- **One at a time.** Use a pack while a cigarette is already in your lips and that one is thrown away first.
- **The pack's item card** shows what one cigarette does, in the game's own rows.
- **Found something odd?** Reports with your `BepInEx\LogOutput.log` are welcome.

### Uninstall

Delete `BepInEx\plugins\Smoker\` and `SPT_Runtime\user\mods\Smoker\`. To remove the client settings too, delete `BepInEx\config\com.smoker.client.cfg`.
