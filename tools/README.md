# Tools

Offline tools for building and checking Smoker. Full commands and what to read in their output: `CLAUDE.md`
("Build, install, author"). Python scripts run with `python -I`; they find their neighbours by folder, so run them by path
from anywhere.

## What to run

| For | Run | Notes |
|---|---|---|
| The clips (rebuild `unity/Build/smoker.bundle`) | `clips/author.py` | Needs an ART folder (`art/` below). `--check` builds without writing; `--preview`, `--closeups`, `--contact`, `--audit`, `--views`, `--framing`, `--light-audit` add checks. Ends with `bundle_clean.py`. |
| Clean or check a bundle by hand | `clips/bundle_clean.py IN OUT` | Keeps only clips, shaders and the three carrier materials. |
| Every frame of a built bundle, every glove | `clips/frame_check.py` | ~10 min at 12 jobs. |
| The flames, offline | `clips/flamesheet.py DIR` | `clips/flame.py` mirrors `FlameFx.cs`: change both together. |
| Contact sheets from the game camera | `clips/preview.py` | Also used by `author.py --preview`. |
| One-off grip fits (dated briefs) | `clips/grip_v.py`, `grip_deep.py`, `grip_fit.py`, `grip_ref.py`, `grip_v_thumb.py`, `grip_views.py`, `mouth_probe.py`, `light_audit.py` | Their output fed the style files; kept to refit. |
| The Zibbo grip experiments (off) | `clips/zgrip.py`, `zgrip2.py`, `zgrip3.py` | Only with `ZIBBO_PHOTO=1` / `ZIBBO_CONTACT=1` (`style_tools.py`); Joel kept build 15's hold (2026-12-06). Not shipped. |
| Every hands mesh the game has | `clips/handsurvey.py` | |
| The art the client draws (ART folder) | `dotnet run --project art -- OUT`, then `art/view.py OUT` | Compiles the client's own `CigaretteArt.cs`, `ToolArt.cs`, `PackLayout.cs`, `SmokeSim.cs` (`art/Program.cs`, `SmokeScenes.cs`). |
| The tools' moving parts from the game's models | `art/gameart.py` | Writes `src/Smoker.Client/Generated/toolparts.bin` (never committed). |
| Pack and cigarette art templates | `art/packtemplates.py` | See `docs/custom-cigarettes.md`. |
| The golden cigarette, the smoke | `art/golden_render.py`, `art/smokeview.py` | Offline looks. |
| The smoking sounds | `audio/master.py SOURCES CURRENT OUT`, then `audio/apply_picks.py OUT ...` | Joel picks by ear on the page `master.py` writes. Credits: `audio/CREDITS.md`. |
| A release zip | `release/pack.py` | Runtime files only; refuses a client built without the game tool parts. |
| Every Harmony patch of a built client resolves | `dotnet run --project patchcheck -- DLL MANAGED BEPINEX_CORE` | Before every install: must say `bad 0`. |
| Split a bundle build by grip | `clips/split_build.py` | One `author.py` worker per grip, then one `--gather` that runs every check. |
| A thumb or finger inside its own hand | `clips/self_check.py` | What `frame_check.py` can't see (it tests one hand against the other). |
| The mod page's pictures | `page/make_page_images.py`, `page/webp.py`, `page/make_logo.py` | Write `docs/page/images`. |
| The energy-drain status icon | `icons/energy_drain_icon.py` (`icons/energy_icons.py`: the candidates it was picked from) | |
| Sound takes by hand | `audio/crumple.py` (the pack crumple), `audio/onsets.py` (transients in a source) | |

## Support modules (`clips/`, imported by the scripts above)

- **The rig and the clips:** `rigfk.py` (the snack prefab's hands rig), `cliplib.py` (read/write the bundle's clips),
  `build.py` (timelines to curves, with checks), `timeline.py` (the light-ups' prop timelines), `overrides.py` (hand edits).
- **Poses:** `choreo.py` (pose authoring), `style_classic.py` (cigarette, lighter, drags, discards), `style_tools.py` (Zibbo,
  SurvL, matches), `golden.py` (the golden reveal), `shield.py` (the shield hand),
  `pack.py` (the pack startup in front of every light-up: the pack in the left hand, the lid, the draw, the turn into the grip).
  `packfit.py` (whole-hand pack grips on the glove skin; its poses are kept in `pack_poses.json`), `packcrush.py` (mirrors
  `PackCrush.cs`: the empty pack crumpled in the fist; `PackCrushTests` compares them).
- **Fitting on the game's gloves:** `grasp.py`, `fit.py`, `handset.py`.
- **Checks and pictures:** `lab.py`, `contact.py`, `tool_checks.py`, `grip_audit.py`, `framing.py`, `previews.py`,
  `closeups.py`, `gameview.py`, `toolview.py`, `raster.py`.
- **Shared numbers:** `proplayout.py` (mirrors `PropLayout.cs`; `PropLayoutTests` checks they agree).
- **Long runs:** `stall.py` (the watchdog `author.py` uses).

The pose labs' scripts (`clips/packlab/`) are run inside a long-lived lab process (write `cmd.py`, read `out.txt`); they
import what the lab needs, not what each snippet uses.
