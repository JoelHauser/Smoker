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
| `gameplay` | pack size, cigarette length, effect profile |
| `loot` / `trade` / `item` | how often it spawns, who sells it, its weight, size and value |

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
     tipping, mouth end and band, over that brand's. `look.tobaccoTexture` is the cut tobacco in the unlit end, and
     `look.cigaretteGloss` reads the cigarette art's alpha as gloss (shiny print).
4. **Choose the effects.**
   - `cigarettes`, `smokeSeconds`, `energyPerCigarette`, `hydrationPerCigarette` and `painReliefSeconds` override the
     shared `packs` values.
5. **Set rarity and how to get it.**
   - `loot.rarity`: the spawn rate relative to the base pack, wherever that pack spawns. 0.25 is a quarter as often,
     0 never. The base pack's own chances are untouched.
   - `trade` (optional): sold by a trader (`trader`, `price`, `currency` RUB/USD/EUR, `loyaltyLevel`, `stock`, where
     0 is unlimited). `handbookPrice` and `fleaPrice` default to the base pack's.
6. **Validate and test.**
   - Start the server. A mistake prints `[Smoker] Variant '<id>' skipped: ...` with what to fix; the other variants
     still load. A good start prints `N cigarette pack type(s) are now smokable (M new brand(s))`.
   - Development only: `"dev": { "testOffer": true, "trader": "therapist" }` sells the pack for 1
     rouble at that trader (the server logs a warning while it's on). Never ship it: `tools/release/pack.py` refuses it.
   - In game, the BepInEx log lists the pack kinds the client received (`Smoker: N pack kind(s) from the server`).
     A missing art file is reported once, and that pack falls back to the base artwork.
   - Spawn or buy one: check its name, icon, inspect view, a smoke, and that the pack count survives a restart.

## Every field

| Field | Meaning |
|---|---|
| `gameplay.cigarettes`, `smokeSeconds` | pack size; seconds per cigarette when the client's 'Smoke duration' (com.mybutthasarash.smoker.cfg) is 0 |
| `gameplay.durationScale` | 0.25-4, x the smoke's length whichever sets it (0.8 burns 20% faster; the burn-down follows) |
| `gameplay.requireLighter` | overrides `packs.requireLighter` |
| `gameplay.energyPerCigarette`, `hydrationPerCigarette`, `painReliefSeconds` | override the shared `packs` values |
| `gameplay.effects` | extra effects of a cigarette smoked to the end (below); none by default |

### Extra effects (`gameplay.effects`)

A list of `{ "type", "value", "delay", "duration", "skill" }`. Each starts `delay` seconds after a cigarette is **finished**
(one put out or cancelled gives none) and lasts `duration` seconds. At most 16, one of each type (one per skill).
Another cigarette of the same pack while they last starts them again at one full duration: they never add up.

| type | value | what it is |
|---|---|---|
| `healthRate` | -2 to 5 HP a second | health regeneration over time (the game's stim effect) |
| `energyRate`, `hydrationRate` | -1 to 1 a second | energy / hydration restored (or lost) over time |
| `skill` + `skill` | -10 to 10 levels, whole | a temporary skill boost: Attention, Charisma, Endurance, Health, Immunity, Intellect, MagDrills, Memory, Metabolism, Perception, Strength, StressResistance, Vitality |
| `maxStamina` | -50 to 50 points | more (or less) stamina |
| `staminaRate` | -3 to 3 a second | faster (or slower) stamina recovery |
| `weightLimit` | -0.5 to 0.5 | carry weight limit, as a fraction (0.15 = 15% more) |
| `energyDrain` | 1 to 90 % | energy drains this much slower (60-3600 s). Done by the client, not a game effect: the strongest one in effect applies |
| `tremor`, `tunnelVision` | none | side effects for `duration` seconds |
| `stopBleeding` | none | stops every bleeding at once (after `delay`) |
| `cureContusion`, `cureIntoxication`, `cureRadiation` | none | removed when the cigarette is finished |

All but `energyDrain` and the cures are the game's own stimulator buffs, so the item lists them like a drink's or a stim's.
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

## Example

Not shipped: save it as `variants/strike_blue.json` to try it.

```json
{
  "id": "strike_blue",
  "itemId": "6c1a8e2f4b7d9035e1f2a3b4",
  "cloneFrom": "5734770f24597738025ee254",
  "name": "Strike Blue cigarettes",
  "shortName": "Blue",
  "description": "Strike in a blue pack. Same smoke, harder to come by.",
  "look": { "cigarette": "Strike", "packTint": "#6FA8DC" },
  "loot": { "rarity": 0.25 }
}
```

The example uses existing assets only: the Strike model, tinted. For real new artwork see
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
