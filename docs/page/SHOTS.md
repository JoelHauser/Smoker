# Mod-page captures

Every picture on the page (MOD-PAGE.md) is an in-game capture. This lists each one and how to get it on demand. The renders in docs/previews are lab views: never put them on the page.

## Setup for every capture

- **Record** at 1440p, 60 fps, high bitrate (ShadowPlay or OBS). On the 3440x1440 screen, crop to 16:9 when converting:
  `--crop 2560:1440:440:0` (centre), or move the X to frame the hands.
- **Clean screen:** no HUD, no notifications, BetterBepInEx closed, F12 menu closed before the take. Weapon and gear that
  look good in first person (gloves on; the default bare hand looks plain).
- **Settings:** Animation pace 0.9 (default). Turn **Smoke info** off so the "cigarettes left" note doesn't show.
- **Force what you want** in F12 > Debug (hidden: tick BetterBepInEx's "Show hidden"), and set each back to Auto afterwards: Force grip, Force ignition tool,
  Force pack start, Force cigarette brand, Force golden cigarette, Force golden sequence, Force smoking cycle,
  Force discard variant, Force cigarettes left (1 = the last cigarette), Force pack crumple.
- **Light** sells it: dusk or night for the flame and ember, overcast daylight for the smoke. Rain is a bonus.
  Shoreline or Woods at dusk, a Customs dorm room, the Lighthouse at night.
- Record a few takes of each. Pick the one where the camera holds still; the pictures loop, so a calm start and end loop best.

## Status (2026-12-04)

The page follows Mercy's layout: logo, then thin letterboxed strips (single or stacked) cut from Joel's Camera Mode
stills (H:/CIGS/smoker) and raid recordings by tools/page/make_page_images.py, two of them moving. Add a strip by
adding a band to that script. **Still to capture** (each on a different map, so no two strips share a scene): the V grip and the cupped grip
(the page has only the pinch), an exhale in daylight or rain, the finish (flick / drop / toss), weapon up on a second
map (both weapon-up shots are the Streets lobby), the golden cigarette, the crushed pack, a Golden Zibbo light-up. The recordings carry a performance overlay top-left: keep bands below y=140, or turn the overlay off.

Never name a cigarette brand on the page, and keep custom packs that copy real brands out of the pictures: the page
only says custom cigarette items exist (Joel, 2026-12-04).

## The pictures

| File | Shot | Force | Length | Convert |
|---|---|---|---|---|
| `hero.webp` | The cupped light-up in the dark: the flame lights the hands, first drag, the exhale drifting up. Leaning in a doorway or under a roof edge, rain outside. | Grip Cupped, tool Zibbo, pack start ToTheMouth | 7-8 s | `--title SMOKER --fade 0.6` |
| `take.webp` | Lid flip, tap one up, to the lips | Pack start ToTheMouth | 3-4 s | |
| `light.webp` | The Zibbo light-up, close | Tool Zibbo | 3-4 s | |
| `smoke.webp` | A long drag, then the exhale against a lit window or sky | Cycle Long or Deep | 4-5 s | |
| `finish.webp` | The flick, butt tumbling away | Discard Flick | 2-3 s | |
| `grips.png` | Three stills side by side: V, Pinch, Cupped, same spot and light | Force grip, one each | stills | make three `--at` stills, then put them side by side (ask Claude) |
| `armed.webp` | Weapon up and aiming down a street with the cigarette in the lips, then the left hand takes a drag | Default mode WeaponReady | 5-6 s | |
| `lighters.webp` | The four light-ups cut together: disposable, Zibbo, Golden Zibbo, SurvL, same spot | Force ignition tool, one each | 2 s each | record four, then join them (ask Claude) |
| `golden.webp` | The golden reveal, in good light | Golden cigarette Golden, golden sequence CatchTheLight, pack start ToTheMouth | 5-6 s | |
| `crumple.webp` | The last cigarette out, the pack crushed and thrown | Cigarettes left 1, pack crumple FirmSqueeze | 4-5 s | |
| `thumbnail.png` | The best hero frame: flame on the cigarette tip, face-side lighting | | still | `--at T --square --title SMOKER` |
| optional `fika.webp` | A friend smoking in third person | | 4 s | |

Convert with (keep each under ~6 MB):

```
python -I tools/page/webp.py CLIP.mp4 docs/page/images/NAME.webp --start S --end E --crop 2560:1440:440:0
```
