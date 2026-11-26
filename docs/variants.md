# Cigarette variants

Every kind of cigarette pack is an entry in `variants` in the server config
(`SPT_Runtime/user/mods/Smoker/config.json`), or a file of its own in `SPT_Runtime/user/mods/Smoker/variants/`
(one variant per `<id>.json`, the same fields; read after config.json's entries and never rewritten by the server).
The four vanilla packs are entries too. A new brand reuses a vanilla pack's model, size, sounds and loot spots, and only
differs where you say so.

A variant file that doesn't parse is reported by name (`[Smoker] Variant file skipped: ...`); a variant whose id or item
ids are already taken is skipped like any other duplicate, so the same variant never registers twice.

Each entry has three separate parts. A rare pack is not automatically a strong one:

| Part | What it decides |
|---|---|
| `look` | the pack's artwork or colour, and which cigarette appears in your hands |
| `gameplay` | pack size, cigarette length, nicotine strength, effect profile |
| `loot` / `trade` / `item` | how often it spawns, who sells it, its weight, size and value |
| `cigaretteItem` | an optional single cigarette of the variant, as an item of its own |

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
6. **Optional: a single cigarette.** `cigaretteItem` makes a second item, one cigarette of this variant: same look in the
   hands, same effects and nicotine, smoked once. It needs its own unused `itemId` and a `name`, and has its own `loot`
   (default: never spawns), `trade` and `item`. In the inventory and the world it is drawn as that cigarette on the base
   pack's item (the client swaps the model's mesh and texture), so it keeps the pack's 1x1 slot and pickup box. Smoking
   from the pack always smokes the variant's own cigarette, with or without this item.
7. **Validate and test.**
   - Start the server. A mistake prints `[Smoker] Variant '<id>' skipped: ...` with what to fix; the other variants
     still load. A good start prints `N cigarette pack type(s) are now smokable (M new brand(s))`.
   - Development only: `"dev": { "testOffer": true, "trader": "therapist" }` sells the pack and its cigarette for 1
     rouble at that trader (the server logs a warning while it's on). Never ship it: `tools/release/pack.py` refuses it.
   - In game, the BepInEx log lists the pack kinds the client received (`Smoker: N pack kind(s) from the server`).
     A missing art file is reported once, and that pack falls back to the base artwork.
   - Spawn or buy one: check its name, icon, inspect view, a smoke, and that the pack count survives a restart.

## Every field

| Field | Meaning |
|---|---|
| `gameplay.cigarettes`, `smokeSeconds` | pack size; seconds per cigarette when the client's F12 'Smoke duration' is 0 |
| `gameplay.durationScale` | 0.25-4, x the smoke's length whichever sets it (0.8 burns 20% faster; the burn-down follows) |
| `gameplay.nicotine` | 0-3, how fast the habit builds |
| `gameplay.effectProfile` / `gameplay.buffs` | a named profile, or the variant's own buzz (`HealthRate`, `EnergyRate`, `HydrationRate`, `SkillRate`, `MaxStamina`, `StaminaRate`; registered as `Buffs_Smoker_V_<id>`) |
| `gameplay.requireLighter` | overrides `packs.requireLighter` |
| `gameplay.energyPerCigarette`, `hydrationPerCigarette`, `painReliefSeconds` | override the shared `packs` values |
| `loot.rarity`, `loot.looseLootRarity` | container / loose-loot weight relative to the base pack at the same spot (loose defaults to `rarity`) |
| `loot.containers`, `loot.looseLoot` | on/off |
| `loot.maps` | database map names (`bigmap`, `factory4_day`...); empty = all |
| `loot.containerTypes` | container template ids; empty = every container the base pack spawns in |
| `loot.bots` | `{ enabled, rarity, types, slots }`: bot types (`assault`...) and pools (`Pockets`, `Backpack`, `TacticalVest`, `SecuredContainer`) that already carry the base pack get it at `rarity` x its weight |
| `trade.buyLimit` | most a player may buy per restock (0 = none); restock timing is the trader's |
| `item.weight`, `width`, `height`, `handbookPrice`, `fleaPrice`, `canSellOnFlea` | item stats; empty = the base pack's |
| `retired` | items stay registered (profiles holding them keep working) but nothing spawns, sells or appears on bots |

Weights are relative, not percentages: each item a container rolls is picked in proportion to the weights in its list.
Every addition is made once per spot, so restarting or rebuilding never multiplies them. The server log says how many
bot pools got each new item at start-up, and how many container types per map when loot is generated.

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
- **Bots:** only when `loot.bots` is on, in the pools that already hold the base pack.
- **Releases:** `tools/release/pack.py --variants EXPORT` puts finished variant files and their art into a release zip and
  refuses anything else (a variant with its test offer on, stray files, documents).
