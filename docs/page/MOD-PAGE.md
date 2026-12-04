<!--
  The Forge mod-page description. Paste everything below this comment into the listing.

  Written to answer "what does this mod do?" in the first lines; the flavour comes after that, not before.
  The Forge allows no styling of its own (raw HTML is stripped), so the look comes from moving pictures, plus Forge extras:
    - a blockquote followed by a line "{.is-info}" / "{.is-warning}" / "{.is-danger}" becomes a coloured box;
      blockquote lines next to each other merge into one paragraph, so give each line its own paragraph;
    - "## Title {.tabset}" turns the ### headings under it into tabs, up to the next ## heading
      (no closing marker: a stray "{.endtabset}" shows as text), so the tabs come last;
    - a YouTube link on a line of its own embeds a player.
  Check it in the Forge editor's preview before saving. The Forge shows the word "Tarkov" as "T*****", so say "EFT".
  No emojis.

  Images are served from the repository (docs/page/images), so they show only once pushed to main. Every picture is
  an in-game capture: SHOTS.md lists them and the shots still to get; tools/page/webp.py turns a recording into the
  animated WebP. Add a picture's line back here only once its file is pushed, or the page shows a broken image.

  Thumbnail: thumbnail.png, square; the Forge crops to 1:1.

  Short-description field:
    "Smoke the cigarettes in your stash: a full first-person animation from pack to butt, four lighters, three grips, smoking with your weapon up, custom cigarette items, and Fika support."
-->

![Smoker: lighting up in cupped hands at dusk](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/hero.webp)

> **What this mod does:** it lets you smoke the cigarettes in your stash, with a full first-person animation from the pack to the butt.
>
> - **Every pack holds 20 cigarettes.** Use the pack and your character takes one out, lights it, smokes it and throws it away.
> - **Smoke with your weapon up.** The cigarette stays in your lips while your gun comes back, and your free hand takes a drag when it can.
> - **Works in Fika.** Other players see you smoke.
>
> Each cigarette gives +3 energy, -0.5 hydration and 3 minutes of painkiller.

{.is-info}

## One cigarette, start to finish

| **Take one out** | **Light up** | **Smoke** |
|---|---|---|
| ![Flipping the lid and tapping a cigarette up](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/take.webp) | ![Lighting up with a Zibbo](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/light.webp) | ![A drag, then the exhale rolling off the wall](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/smoke.webp) |

- **Take one out.** Flip the lid, tap one up, then bring the pack to your lips or pull it out with the other hand.
- **Light up** with whatever lighter you carry. A few short draws while it catches.
- **Smoke.** The cigarette burns down, drops ash, and the ember glows brighter on every draw. The smoke you exhale is lit by the world around you, so it hangs grey in daylight and almost disappears in the dark.
- **Finish** with a flick, a drop or a toss to the side. Click while you smoke to throw it away early.

## Never the same smoke twice

Every cigarette rolls its own way through the animation, and nothing repeats twice in a row.

| | |
|---|---|
| **Out of the pack** | Brought to the lips, or pulled out by the other hand |
| **Grips** | Between the fingers, pinched, or cupped with the lit end turned into the hand |
| **Draws** | Classic, long with the elbow propped, double, low with the arm hanging, quick, side-on, deep with the breath held, forearm across the body |
| **Between draws** | Tap the ash, look at it, adjust it, glance away, rest, hold still, hold it out |
| **Finishes** | Flick, drop, toss to the side |

## Smoke with your weapon up

![A cigarette in one hand, the rifle up in the other, in a ruined lobby](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/armed.jpg)

By default you light up and the cigarette stays in your lips while your weapon comes back. You can aim, move and shoot with it. When your left hand is free it takes the odd drag or a look at the ember, and it throws the butt away at the end.

Prefer the old way? Set **Default smoking mode** to WeaponLowered and the weapon stays away for the whole cigarette. Two keys, unbound until you set them, light up straight from your pockets, rig or backpack, one for each mode.

## Four lighters, your own cigarettes

![Lighting up with a Zibbo, a disposable lighter and a SurvL](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/lighters.jpg)

Whichever lighter you carry is the one you use: the **disposable lighter**, the **Zibbo**, the **Golden Zibbo** or the **SurvL**. Each has its own moves, flame and sound.

Every pack in the game is smokable, and each has its own cigarette, down to the filter. You can also add **custom cigarette items** of your own: a pack, its art, where it spawns and sells, and what it does. It's all data, no code (see **Custom cigarettes** below).

## One in a hundred

> **One cigarette in a hundred is golden.** You'll know when you take it out.

{.is-warning}

## The last one

When you take a pack's last cigarette, the empty pack gets crushed in your fist and thrown away. After every other cigarette, a note tells you how many are left.

## Why a smoking mod

I don't smoke, and I never have. But leaning on a wall in a quiet corner of a raid, rain on the roof, waiting out the extract timer with a cigarette, is a vibe, and EFT never let you have it.

So I built it, and it turned into the biggest thing I've made for SPT. Every hand pose, lid flip, flame and puff of smoke was made for this mod and checked frame by frame, so it looks like a person smoking and not a canned animation.

> **Health warning:** this is the only safe way to smoke. In EFT a cigarette costs you half a point of hydration. In real life it costs a lot more.

{.is-danger}

## Field manual {.tabset}

### Install

Unzip into your SPT folder. It has two parts, and both are needed:

- `BepInEx\plugins\Smoker\` is the client. Every player needs it.
- `SPT_Runtime\user\mods\Smoker\` is the server part. Only the server needs it.

**Updating:** replace the whole `BepInEx\plugins\Smoker\` folder. The plugin and `smoker.bundle` beside it belong together, and an old bundle with a new plugin shows no cigarette or lighter.

For SPT 4.1.x.

### Settings

In the F12 menu, under **Smoker**:

- **General:** how long a cigarette lasts, how fast the animation plays, how loud smoking is, and whether to see what's left in the pack after each cigarette.
- **How you smoke:** **Default smoking mode** (WeaponReady or WeaponLowered), **Smoke with weapon ready** and **Smoke with weapon lowered** to light up from a key, and **Throw away cigarette** to get rid of it early with your weapon up.
- **Visuals:** how bright the ember and the flame are, and how thick and bright the smoke is.
- **Look down while smoking** follows the animation's full head movement (on by default). Off lets your Head Bobbing setting scale it.

On the server, `SPT_Runtime\user\mods\Smoker\config.json` holds the effects, the smoke length, whether a lighter is required (it isn't by default), and the pack types. Restart SPT after changing it. Your values are kept when the mod updates.

### Custom cigarettes

New cigarette items are made from data, with no code: a name, pack art, rarity, where they spawn and sell, and their own effects if you like. Drop a file in `SPT_Runtime\user\mods\Smoker\variants\`. The [item guide](https://github.com/JoelHauser/Smoker/blob/main/docs/variants.md) covers the settings, and the [artwork guide](https://github.com/JoelHauser/Smoker/blob/main/docs/custom-cigarettes.md) covers the pack art, with templates.

### Compatibility

- [Project Fika](https://sp-mod.com/mod/2326/project-fika): other players see you smoke. While your weapon is up, they don't see the cigarette.
- [SPT Stance Overhaul](https://sp-mod.com/mod/3136/spt-stance-overhaul): smoking with your weapon up follows your stance. Smoker doesn't need it.
- **Masks and face shields:** you can't smoke with your mouth covered, so raise the shield or take the mask off. For modded masks and helmets the mod gets wrong, list them under **Compatibility** in F12.

### Good to know

- **No lighter?** By default you can still smoke. The server's `config.json` can make a lighter required.
- **Does it change balance?** Only by what a cigarette does: +3 energy, -0.5 hydration, 3 minutes of painkiller. All three are in the server config.
- The pack's item card shows a cigarette's effects in the game's own rows.

### Uninstall

Delete `BepInEx\plugins\Smoker\` and `SPT_Runtime\user\mods\Smoker\`. To remove the client settings too, delete `BepInEx\config\com.smoker.client.cfg`.
