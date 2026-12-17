# Gear and the mouth

You can smoke in a balaclava or a shemagh, but not through a mask, a half-mask or a lowered face shield, unless **Smoke through masks and face shields** is on in the F12 menu (off by default; on, none of the rules below apply). The rules, first match wins (`src/Smoker.Client/Start/MouthRules.cs`):

1. **Your own lists** (`BepInEx/config/com.mybutthasarash.smoker.cfg`, `[Compatibility]`; not shown in the F12 menu): item ids that
   leave the mouth free, and item ids that cover it.
2. **The built-in exceptions**, by item id:
   - leave it free: every balaclava (with or without a mouth hole), the shemaghs, the beards and mustaches, the Crye AirFrame
     chops;
   - cover it: the DevTac Ronin helmets, the pumpkin.
3. **Face shields**: cover the mouth when they are down *and* protect the jaw. Raised, or a half visor, they don't. One
   without a hinge is always down (the welding masks). This is the game's own rule for muffling your voice.
4. **Anything else in the face slot** covers it: half-masks, neoprene masks, armored masks, gas masks, respirators,
   toy and costume masks.
5. **A helmet attachment that protects the jaw** (a mandible) covers it.
6. Everything else (glasses, helmets, hats, headsets, night vision) leaves it free.

Everything worn is checked: raising the shield doesn't help with a mask under it.

## Modded gear

Rules 3 to 6 apply to it. An unknown item in the face slot counts as covering; an unknown hat as free. If that's wrong, put the
item's id in one of the two lists in the config file. A copy of a game item has its own id, so it needs its own entry.

## How the exceptions were found

73 items have a worn model in the same space as the game's head model; each was measured with 15 rays at the mouth. The rules
agree with all 73. The rest (hard masks, beards, shields, mandibles, most helmets) are mounted models without that, and go by the
game's data and what they are. Not measured, and only a judgement: beards and mustaches free, Big Pipe's pipe covering (it is in
the mouth), the toy masks covering, mandibles covering.
