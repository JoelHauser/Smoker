# Cigarette variants

Every kind of cigarette pack is an entry in `variants` in the server config
(`SPT_Runtime/user/mods/Smoker/config.json`). The four vanilla packs are entries too. A new brand reuses a vanilla
pack's model, size, sounds and loot spots, and only differs where you say so.

Each entry has three separate parts. A rare pack is not automatically a strong one:

| Part | What it decides |
|---|---|
| `look` | the pack's artwork or colour, and which cigarette appears in your hands |
| `gameplay` | pack size, cigarette length, nicotine strength, effect profile |
| `loot` / `trade` | how often it spawns, and who sells it |

## Adding a variant

1. **Make an entry with a unique id.** Add it to `variants`. `id` is a short key (`a-z`, `0-9`, `_`, `-`).
   `itemId` is a new 24-character hex id that no other item uses. Generate one and search the game's `items.json`
   and your mods for it first. Never change it afterwards: profiles store it.
2. **Point it at the shared model.** Set `cloneFrom` to the vanilla pack to copy:
   - Apollo: `573475fb24597737fb1379e1`
   - Malboro: `573476d324597737da2adc13`
   - Wilston: `573476f124597737e04bf328`
   - Strike: `5734770f24597738025ee254`

   Give it a `name`, and optionally a `shortName` and `description`.
3. **Assign the artwork.** [custom-cigarettes.md](custom-cigarettes.md) has the exact image requirements, templates
   and a checklist. In short:
   - `look.packTexture` + `look.packLayout: "faces"`: one PNG drawn on Smoker's six-face template, this variant only.
     (The default `"atlas"` layout needs a full copy of the game's shared 2048 px atlas instead.) Optional
     `look.packNormal` and `look.packGloss`.
   - `look.packTint`: `#RRGGBB`, multiplied over the artwork. Works with or without a texture.
   - `look.cigarette`: one of `Generic`, `Apollo`, `Malboro`, `Wilston`, `Strike`. Leave it empty to use the base
     pack's cigarette.
   - `look.paperTexture`, `look.filterTexture`, `look.filterEndTexture`, `look.bandColor`: the cigarette's own paper,
     tipping, mouth end and band, over that brand's.
4. **Choose the effects.**
   - `gameplay.effectProfile`: a name from `effectProfiles`.
   - `gameplay.nicotine`: 1 is a standard cigarette, 0.5 a light one, 1.5 a strong one. It scales how fast the habit
     builds, not how long the buzz lasts.
   - `cigarettes` and `smokeSeconds` override the shared `packs` values.
5. **Set rarity and how to get it.**
   - `loot.rarity`: the spawn rate relative to the base pack, wherever that pack spawns. 0.25 is a quarter as often,
     0 never. The base pack's own chances are untouched.
   - `trade` (optional): sold by a trader (`trader`, `price`, `currency` RUB/USD/EUR, `loyaltyLevel`, `stock`, where
     0 is unlimited). `handbookPrice` and `fleaPrice` default to the base pack's.
6. **Validate and test.**
   - Start the server. A mistake prints `[Smoker] Variant '<id>' skipped: ...` with what to fix; the other variants
     still load. A good start prints `N cigarette pack type(s) are now smokable (M new brand(s))`.
   - In game, the BepInEx log lists the pack kinds the client received (`Smoker: N pack kind(s) from the server`).
     A missing art file is reported once, and that pack falls back to the base artwork.
   - Spawn or buy one: check its name, icon, inspect view, a smoke, and that the pack count survives a restart.

## Example (included, enabled)

```json
{
  "id": "wilston_menthol",
  "itemId": "6b08abfe0e966668cdd164a1",
  "cloneFrom": "573476f124597737e04bf328",
  "name": "Wilston Menthol cigarettes",
  "shortName": "Menthol",
  "description": "A pack of Wilston menthols. Same smoke, greener pack, harder to come by.",
  "look": { "cigarette": "Wilston", "packTint": "#8FE0B0" },
  "gameplay": { "nicotine": 0.8 },
  "loot": { "rarity": 0.25 }
}
```

The example uses existing assets only: the Wilston model, tinted. For real new artwork see
[custom-cigarettes.md](custom-cigarettes.md). No finished artwork ships with the mod; the templates are in `docs/templates`.

## How it works

- **Identity:** each variant is its own item template, so the brand and the cigarettes left survive moving,
  stacking rules (packs don't stack), saving and loading the way any item does.
- **Art:** the client draws the artwork through a per-renderer property block, so models shared with other packs
  never change. Icons are cached by template, and a changed art file gets a fresh icon.
- **Load order:** new items are created during server Preload, before SPT's item cutoff. The client asks for the
  variant list at start-up, so new packs work in the menus as well as in raids.
- **Bots:** they don't carry new variants. New variants spawn in containers and loose loot wherever their base pack
  does.
