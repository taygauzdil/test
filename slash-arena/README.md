# Slash Arena – PvP Ragdoll Action RPG prototype

Portrait (9:16) mobile web prototype. **Play it:** open `../slash-arena.html` (a single self-contained file, no server needed) on a phone or in a desktop browser.

Loop: **Equip & upgrade → Match → alternating slices → grind resources → ragdoll fight → rewards → upgrade**

## How it works

| System | Implementation |
| --- | --- |
| Slicing board | `src/boardSim.js` – real 2D rigid bodies (planck.js / Box2D). A swipe splits every convex polygon it fully crosses into two **new physical bodies** (area-exact, velocities inherited, small separation impulse). Fresh halves ignore each other for 0.7 s so they don't jam. |
| Grinder | One sensor across the bottom. Reward = piece **area** × `unitsPerArea`, so splitting never multiplies value. Each piece is destroyed on entry, so it can never be collected twice. Colour alone decides the stat. |
| Turns | 3 slices each, alternating, board persists for the whole round. Each turn waits for physics to settle, and anything that hits the grinder during a turn goes to the player whose turn it is. Round 1 starts with a coin flip, after that the previous round's loser slices first. |
| Bot slicing | `src/botSlicer.js` – samples candidate cut lines, forward-simulates each on a cloned physics world and scores the material against its current caps. Hard also simulates the opponent's best reply. The chosen cut is then swiped visibly and goes through the same physics and grinder code as the player's. |
| Combat | `src/combat.js` – active ragdoll: 10 jointed bodies per fighter. Joint motors drive the poses, and an upright torque plus a hover spring keep balance. Hits apply impulses at the struck part. Light hits shove, heavy hits stagger, knockdowns switch balance off for 0.8–1.2 s and then the fighter gets back up. A finishing hit leaves a full ragdoll with a launch. The physics runs side-on and is rendered in 3D (`src/charMesh.js`, `src/arenaView.js`). |
| Specials | At 100 Energy: Sword **Spinning Slash** (3 hits), Hammer **Ground Smash** (shockwave, upward launch), Spear **Charge Attack**. One per round. |
| Progression | `src/gear.js` – 5 slots. The sword, hammer and spear are levelled separately. Rarity rises with item level, Hero Power is shown, and progress is saved to localStorage. Bot gear is matched to within ±8 % of the player's Hero Power. |

**Final battle stats = permanent gear stats + temporary grinder bonuses.** Bonuses reset every round. Red adds Damage, which also raises knockback. Blue adds Health and Stability. Yellow adds starting Energy.

## Balancing

Every number is in **`src/config.js`**: health, damage, attack speed, range, knockback, stability, knockdown threshold and duration, energy cost, special damage, resource conversion and caps, upgrade costs, stat scaling, bot difficulty, battle duration, settle thresholds and slicing impulse. In the browser you can also change `window.SLASH_CONFIG` live.

## Develop

```bash
npm install
npm run build   # → ../slash-arena.html
npm test        # headless rule checks (area conservation, grinder, bot cuts, fights, gear)
```

Debug hooks: `SLASH.timeScale = 3`, `SLASH.autoCut()` (lets the AI take the player's slice).
