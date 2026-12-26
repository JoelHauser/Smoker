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

  Art (docs/page/images): thin letterboxed strips like Mercy's, single or stacked, all from Joel's own shots
  (H:/CIGS/smoker) and raid recordings, built by tools/page/make_page_images.py; two strips move (beam.webp,
  sign.webp). cigars.gif: tools/page/cigar_gif.py. logo2.png is the SMOKER wordmark (tools/page/make_logo.py). thumbnail.png: square, for the Forge.
  Images are served from the repository, so they show once pushed to main.

  Short-description field:
    "Smoke the cigarettes in your stash, and now cigars. Out of the pack or the box, lit with whatever lighter you carry, even with your gun up. No two cigarettes play out the same."

  Confirm before posting:
    - Version on the Forge: 2.1.0, one post with both zips. Update notes: UPDATE-2.1.0.md.
    - The cigar boxes are in both zips, and the images are on main.
    - Licence, and the Forge's "custom AI disclosure" field.
-->

![SMOKER](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/logo2.png)

> **What this mod does:** it lets you smoke the cigarettes in your stash, and cigars.
>
> - **Use a pack and your character smokes one, start to finish.** Out of the pack, lit, smoked down to the filter, and thrown away.
> - **Keep your gun up.** The cigarette stays in your lips while you move and fight, and your free hand takes a drag when it can.
> - **Open a box of cigars.** Take one out, toast it over the flame and smoke it for ten minutes.
> - **No two cigarettes play out the same.** Three grips, four lighters, fifteen different draws and idles, three ways to get rid of it.
>
> It's a small thing. The lighter clicks, the flame lights up your hands for a second, and the smoke drifts off. That's the mod.

{.is-info}

![Hands lit by a lighter at the foot of a dark stairwell](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/idea.jpg)

EFT has always had cigarettes. You find them in jackets, drawers and dead men's pockets, traders sell them, and they've sat in our stashes for years. You've never been able to smoke a single one.

Now you can. Smoker turned into the biggest thing I've made for SPT: every hand pose, lid flip, flame and puff of smoke was made for this mod and checked frame by frame, so it looks like a person smoking and not a canned animation.

## What happens

![Four light-ups: a Zibbo by an oil lamp in a tin shack, a Zibbo over a sunlit courtyard, a SurvL under a NO AIR sign, a disposable lighter in a dark room](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/lineup2.jpg)

- **Taking one out.** Flip the lid, tap one up, then either bring the pack to your lips or draw the cigarette out with your other hand. A pack holds 20. Take the last one and the empty pack gets crushed in your fist and thrown away.

![An open pack in the woods, one cigarette tapped up](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/pack2.jpg)

- **Lighting it.** Whichever lighter you carry is the one you use (or pick one in F12): the disposable, the Zibbo, the Golden Zibbo or the SurvL. Each has its own moves, flame and sound. A couple of short draws while it catches.

![A Zibbo flares in a dark room, then the exhale drifts through a beam of light](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/beam.webp)

- **Smoking it.** Between the fingers, pinched, or cupped with the lit end turned into your palm. A long draw with the elbow propped, a quick puff, a deep one held in. In between, your character taps the ash, looks at the ember, glances away.

![A cigarette pinched between gloved fingers, rifle in the other hand, in a forest](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/grip.jpg)

- **It burns.** The cigarette burns down, the ash drops, and the coal brightens on every draw. The smoke is lit by the world around you: grey in daylight, almost gone in the dark.

- **Getting rid of it.** A flick, a drop, or a toss to the side. Click while you smoke to throw it away early.
- **One in a hundred is golden.** You'll know when you take it out.
- **Every pack does something different.** Depending on the pack, a cigarette can give energy, hydration and pain relief, regenerate health, energy or hydration over time, boost skills, max stamina, stamina recovery or carry weight, slow down how fast you get hungry, stop bleeding or cure a contusion, intoxication or radiation, and some come with a drawback like shaky hands or tunnel vision. The pack's item card shows what one cigarette does.
- **11 new cigarette packs.** I made custom cigarettes for the mod, added to the game as new items. You find them in containers, lying around and on bots, and you can buy and sell them on the flea market. The rarer the pack, the harder it is to find, the more it's worth and the stronger its effects.

![Three custom packs: one with its patterned cigarette, one drawn from at a sunny window, one opened in a locker room](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/custom.jpg)

- **Its own sounds.** The tap of the pack, the lid snapping open, every lighter's click, flick and catch, each draw and exhale, the empty pack crushed in your fist. All of it is heard by anyone close by, and bots never hear it.
- **Mouth covered?** Raise your face shield or take off your mask first. Balaclavas and shemaghs are fine. Or turn on **Smoke through masks and face shields** in F12.

## Cigars

![Three cigar boxes opened in one motion, then a cigar is taken out, lit and smoked](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/cigars.gif)

For when a cigarette is over too soon. Cigar boxes are items like the packs: use one and your character opens the lid, takes a cigar out, shuts the box and toasts the end over the flame before drawing on it.

- **Five new cigar boxes.** Two shapes, a narrow one of 10 and a wide one of 20, each with its own art and bands. You can see how many are left when the lid goes up.
- **Finding them.** In containers, lying around, on bots for some of them, and on the flea market. The rarer the box, the more it's worth and the stronger the skill boosts you get, for ten minutes.
- **A long, slow smoke.** A cigar burns for ten minutes. Set it anywhere from 1 to 30 in F12.
- **Everything a cigarette does.** All four lighters, weapon up or down, its own sounds, and one in a hundred is golden.

![Lighting a cigar by a control panel, beside two red trucks, and in a dark corridor](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/cigar_light.jpg)

## Smoke with your weapon up

![A cigarette in the lips with the rifle up in a ruined lobby, held in the hand beside the rifle at a window, and over an ashtray on a counter](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/armed2.jpg)

You don't have to choose between a cigarette and a gun. Light up, and the cigarette goes in your lips while your weapon comes back up.

| You're... | The cigarette... |
|---|---|
| **Holding a position or walking** | Stays in your lips. You draw on it every few seconds with both hands on the gun, and now and then your left hand comes off to take a drag or look at the ember |
| **Aiming, firing, leaning or moving off** | Goes straight back into your lips if it was in your hand. Nothing you press waits for it |
| **Reloading, opening a door or your inventory, switching weapons** | Drops, if it was in your hand at that moment |
| **Burnt down** | Gets thrown away by your left hand at the first safe moment |
| **Done with it early** | Goes when you use a pack again, or press **Throw away cigarette** |

![A cigarette in hand under a NO AIR sign](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/noair.jpg)

Rather put the gun away while you smoke? Switch **Default smoking mode** to WeaponLowered in F12, or bind **Toggle smoking mode** to switch between the two whenever you like, even mid-cigarette: your hands come up and take it from your lips (with a pack on you; no cigarette is taken from it), or it goes back in them and the gun comes up.

## Anywhere you like

![A cigar held up over its closed box, a snowman watching](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/cigar.jpg)

![Five more light-ups: a Zibbo in a tunnel, a Zibbo by a factory lamp, a disposable lighter in a forest, on cracked concrete, and over a fallen PMC](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/anywhere.jpg)

![Smoke drifting past boxes toward a NO SMOKING sign](https://raw.githubusercontent.com/JoelHauser/Smoker/main/docs/page/images/sign.webp)

> **Health warning:** this is the only safe way to smoke. In EFT the worst a cigarette does is a little thirst or shaky hands. In real life it costs a lot more.

{.is-danger}

## Field manual {.tabset}

### Install

**Requires:** SPT 4.1.x or SPT 5.0. Each has its own zip, so take the one that matches yours.

Unzip into your SPT folder. There are two parts, and both are needed:

- `BepInEx\plugins\Smoker\` is the client. Every player needs it.
- `SPT_Runtime\user\mods\Smoker\` is the server part. Only the server needs it.

**Updating:** replace the whole `BepInEx\plugins\Smoker\` folder. The plugin and the `.bundle` files beside it belong together: an old bundle with a new plugin shows no cigarette, cigar or lighter.

### Controls

| Key | What it does |
|---|---|
| Use a pack | From your inventory or a quick slot, like any other item: lights a cigarette (or a cigar, from its box) in your default smoking mode |
| Left click | While you smoke with the weapon lowered, throws the cigarette away early |
| **Smoke with weapon ready** | Lights up straight from your pockets, rig or backpack, and smokes with your weapon up. Unbound until you set it |
| **Smoke with weapon lowered** | The same, with the weapon away for the whole cigarette. Unbound until you set it |
| **Toggle smoking mode** | Switches between weapon up and weapon down, also for the cigarette you're smoking. Unbound until you set it |
| **Throw away cigarette** | Throws away the cigarette in your lips while your weapon is up. Unbound until you set it |

The keys are in F12 under **General**. The two smoke keys take the pack you used last; otherwise your pockets first, then your rig, then your backpack.

### Settings

In the F12 menu, under **Smoker**:

- **General:** which lighter you use (Auto picks the first one you carry), how loud smoking is, how long a cigar burns, your default smoking mode, the keys above, and whether to see what's left in the pack after each cigarette.

Everything else is kept out of the menu. It is still in `BepInEx\config\com.mybutthasarash.smoker.cfg` if you want to change it.

On the server, `SPT_Runtime\user\mods\Smoker\config.json` holds the effects, the smoke length, whether a lighter is required (it isn't by default), and the pack types. Restart SPT after changing it. Your values are kept when the mod updates.

### Compatibility

- **[Project Fika](https://sp-mod.com/mod/2326/project-fika):** supported, not fully tested yet. Other players see you smoke, with one hold for the whole cigarette, and don't see the cigarette while your weapon is up.
- **[SPT Stance Overhaul](https://sp-mod.com/mod/3136/spt-stance-overhaul):** supported and tested in a raid. With your weapon up, your hand only leaves it in a relaxed stance (none, low ready or patrol), and changing stance puts the cigarette back in your lips. Smoker doesn't need it.

### Good to know

- **No lighter?** By default you can still smoke. The server's `config.json` can make a lighter required.
- **One at a time.** Use a pack while a cigarette is already in your lips and that one is thrown away first.
- **The pack's item card** shows what one cigarette does, in the game's own rows.
- **Found something odd?** Reports with your `BepInEx\LogOutput.log` are welcome.

### Uninstall

Delete `BepInEx\plugins\Smoker\` and `SPT_Runtime\user\mods\Smoker\`. To remove the client settings too, delete `BepInEx\config\com.mybutthasarash.smoker.cfg`.
