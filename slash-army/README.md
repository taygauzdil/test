# Slash Army — PvP Deck Battler Prototype

A playable, portrait (9:16) mobile prototype: **build a deck → slice a shared physics board → grind colored
material → spawn units → watch the armies auto-battle → keep growing your army over a best-of-5 match.**

It is a dependency-free HTML5 game (Canvas 2D + [planck.js](https://github.com/piqnt/planck.js), a Box2D port,
vendored in `vendor/`). It runs in any mobile or desktop browser, and you can wrap it for iOS/Android with
Capacitor or Cordova without changing the code.

## Run

Open `slash-army/index.html` in a browser, or serve the folder:

```bash
cd slash-army && python3 -m http.server 8000
```

Then open http://localhost:8000 on a phone, or use browser devtools in a portrait device mode. Swipe on the
lower board to slash.

## How a match plays

1. **Deck screen.** There are 4 colour slots (Red Knight, Blue Archer, Purple Assassin, Yellow Giant). Spend coins
   to upgrade units (this is permanent). Deck Power is shown, and you pick the bot difficulty here. Press **PLAY**.
2. **Round 1 coin flip.** After round 1, the loser of the previous round always slashes first
   (*FIRST SLASH ADVANTAGE*).
3. **Preparation.** Players alternate turns until each has made 3 slashes (6 in total). The board uses the same
   system as **Slash Arena**: fruit pieces sit on peg bridges, between gem pegs and on wall shelves, stacked over
   4 tiers. A funnel feeds a single grinder at the bottom. Each slash is a straight cut. Every fruit it fully crosses
   splits into real physics polygons, and material is preserved exactly. The two halves pass through each other
   briefly so they fall instead of jamming. Pieces that drop into the grinder shrink into the gears with a juice
   spray. While you drag, a dotted line shows the exact cut with the knife at its start. On release the knife travels along the line and cuts each fruit as it reaches it. The bot aims and cuts the same way. A swipe that misses doesn't use up the slice. The turn passes once the board settles. Everything ground
   during your turn is yours, whoever cut it. If the board is cleared, the remaining slices are skipped.
4. **Spawn bars.** Each colour fills its unit's bar. Costs are 20 / 15 / 18 / 40 (Knight / Archer / Assassin / Giant). Your bars sit above the board and the enemy's bars sit at the top of the arena. Overflow is kept, several units can spawn at once, and
   unfinished bars carry over between rounds.
5. **Battle.** The arena expands and both full persistent rosters fight automatically. Dead units come back at full
   health next round, and new units add to the roster. Units that die in battle vanish with a puff.
6. First to 3 round wins. The result screen shows the score, units generated, material collected and coins earned.

## Files

| File | Purpose |
|---|---|
| `js/config.js` | **All balancing values**: unit stats, spawn costs, upgrade scaling and costs, material density, board generation, slicing physics, settle times, grinder, battle duration, unit cap, bot difficulty |
| `js/units.js` | Level-scaled stats, Deck Power, upgrade cost, bot deck generation, profile save (localStorage) |
| `js/battle.js` | Headless auto-battle simulation (targeting, kiting, dashes, AoE, knockback, ragdoll deaths) and army formation |
| `js/board.js` | Slash Arena board system: `BoardSim` (planck physics, stability-tested 4-tier generation, polygon slicing with cut/peel edges, funnel + grinder sensor, snapshot/clone) and `Board` (2D fruit rendering: flesh/peel/juice, stains, grind animation, gears) |
| `js/bot.js` | Bot cut search: each candidate is forward-simulated on a cloned board (Hard also looks ahead at the opponent's reply), weighted by army-composition colour priorities |
| `js/arena.js` | Battle arena rendering: cartoon units, arcing arrows, hit/slam/death effects, dynamic camera |
| `js/fx.js` | Particles, floating text, synthesized WebAudio sound effects |
| `js/game.js` | Screens, match/round/turn state machine, input, HUD |
| `tests/battle-balance.js` | `node slash-army/tests/battle-balance.js`: unit matchup win-rate matrix |
| `tests/board-sim.js` | `node slash-army/tests/board-sim.js 10 normal`: bot-vs-bot board yield per round plus a material-conservation check |

## Adding units later

Add a unit to `CONFIG.units` with a `color`, and list its id under that colour in `CONFIG.deckSlots`. The deck
screen then lets you tap the card to swap units in that slot. Combat behaviour is chosen by `behavior`
(`tank`, `ranged`, `assassin`, `giant`).

## Notes and limits

- The art is procedural Canvas 2D with a chunky cartoon style. There are no 3D assets yet.
- The bot uses the same board and rules. It forward-simulates candidate cuts on a copy of the board, and it never
  gets free units or material.
- The game exposes `window.SlashArmy` for automated smoke tests.
