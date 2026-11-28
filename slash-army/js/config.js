// SLASH ARMY — all balancing / tuning values live here.
// Edit freely; every system reads from this object (nothing is hard-coded elsewhere).
(function (root) {
  const CONFIG = {
    // ---------------------------------------------------------------- MATCH
    match: {
      roundsToWin: 3,          // best of 5
      maxRounds: 5,
      slicesPerPlayer: 3,      // per round
      defaultDifficulty: 'normal', // 'easy' | 'normal' | 'hard'
    },

    // ---------------------------------------------------------------- COLORS
    colors: {
      red:    { name: 'RED',    hex: '#ff4b4b', dark: '#b3202a', light: '#ff9b8f' },
      blue:   { name: 'BLUE',   hex: '#3d8bff', dark: '#1d4fb3', light: '#96c2ff' },
      purple: { name: 'PURPLE', hex: '#a858ff', dark: '#6a24b8', light: '#d4a8ff' },
      yellow: { name: 'YELLOW', hex: '#ffcc2e', dark: '#c48a00', light: '#ffe68c' },
    },
    colorOrder: ['red', 'blue', 'purple', 'yellow'],

    // ---------------------------------------------------------------- UNITS
    // Base stats at level 1. atkInterval in seconds, speeds / ranges in arena meters.
    // knockback = impulse applied to the target (m/s), aoeRadius > 0 => area damage.
    units: {
      knight: {
        name: 'Knight', color: 'red', rarity: 'common', role: 'Frontline Tank',
        hp: 280, dmg: 26, atkInterval: 1.0, moveSpeed: 2.1, range: 0.75,
        knockback: 1.6, aoeRadius: 0, radius: 0.42, mass: 1.6, spawnCost: 40,
        special: 'Guards the line: taunts nearby enemies and shrugs off knockback.',
        behavior: 'tank', tauntRadius: 2.2,
        bonusVs: { assassin: 1.9 }, // damage multipliers vs unit types (role counters)
      },
      archer: {
        name: 'Archer', color: 'blue', rarity: 'common', role: 'Ranged Damage',
        hp: 105, dmg: 26, atkInterval: 1.1, moveSpeed: 1.8, range: 6.5,
        knockback: 0.7, aoeRadius: 0, radius: 0.36, mass: 0.9, spawnCost: 30,
        special: 'Fires arcing arrows from long range and backs away from melee.',
        bonusVs: { knight: 1.35, giant: 1.3 },
        behavior: 'ranged', kiteDistance: 2.4, arrowSpeed: 9.5, arrowArc: 0.32,
      },
      assassin: {
        name: 'Assassin', color: 'purple', rarity: 'rare', role: 'Fast Melee Burst',
        hp: 140, dmg: 18, atkInterval: 0.6, moveSpeed: 3.8, range: 0.7,
        knockback: 1.0, aoeRadius: 0, radius: 0.36, mass: 0.9, spawnCost: 35,
        special: 'Dashes to backline targets (Archers first). Dash strike deals x2.5 damage.',
        bonusVs: { archer: 1.5 },
        behavior: 'assassin', dashRange: 4.5, dashSpeed: 11, dashCooldown: 3.5, dashDamageMult: 2.5,
        targetBias: { archer: -6, assassin: -1, knight: 1.5, giant: 3 },
      },
      giant: {
        name: 'Giant', color: 'yellow', rarity: 'epic', role: 'Heavy Area Tank',
        hp: 650, dmg: 50, atkInterval: 2.4, moveSpeed: 1.15, range: 1.25,
        knockback: 6.5, aoeRadius: 1.75, radius: 0.78, mass: 6, spawnCost: 80,
        special: 'Ground-pound slams damage every enemy in a wide radius and send them flying.',
        behavior: 'giant',
      },
    },

    // Deck slots: each color slot lists the unit ids that can be equipped there.
    // Add more ids per color to unlock alternatives later.
    deckSlots: {
      red: ['knight'],
      blue: ['archer'],
      purple: ['assassin'],
      yellow: ['giant'],
    },

    // ---------------------------------------------------------------- PROGRESSION
    progression: {
      startingCoins: 600,
      maxLevel: 10,
      // multiplicative growth per level above 1
      statScaling: { hp: 0.12, dmg: 0.10, atkInterval: -0.015, moveSpeed: 0.0, range: 0.0 },
      upgradeCost: { common: 60, rare: 80, epic: 110 }, // cost to go from level 1 -> 2
      upgradeCostGrowth: 1.45,                        // multiplier per further level
      rarityColors: { common: '#9fb4c8', rare: '#4fa8ff', epic: '#c16bff', legendary: '#ffb02e' },
      coinsWinBase: 160, coinsLossBase: 60, coinsPerRoundWon: 30,
      botLevelVariance: 1,   // bot unit levels = player levels +/- this (avg kept comparable)
      changeCostOnUpgrade: false, // spawn cost stays fixed with level unless set true
      spawnCostPerLevel: 0,
    },

    // ---------------------------------------------------------------- SLICING BOARD (meters, y-up)
    board: {
      width: 10, height: 11.2,
      grinderHeight: 1.25,       // grinder occupies the bottom strip
      gravity: -22,
      materialPerArea: 72,       // material units per m^2 of object (material density)
      objectDensity: 1.0,        // physics density
      friction: 0.42, restitution: 0.1,
      obstacleFriction: 0.45,
      minPieceArea: 0.035,       // smaller fragments merge their material into their sibling
      maxPolygonVerts: 12,
      cutImpulse: 1.6,           // separation impulse along the cut normal (per kg)
      cutSpin: 1.2,
      minSwipeLength: 0.6,
      // board generation
      objectsPerRound: [12, 12, 13, 13, 14],
      objectSize: { min: 1.3, max: 2.5 },
      ledgeWidth: [0.2, 0.3],    // support ledge width as a fraction of the object width
      ledgeChance: 0.4,          // else the object bridges two pegs
      tiers: [3.45, 6.05, 8.6],  // shelf heights
      prewarmSeconds: 1.6,       // silent settling before the board is shown
      colorWeights: { red: 1, blue: 1, purple: 1, yellow: 1.15 },
      // physics settling between turns
      settleMinTime: 1.1, settleMaxTime: 5.0, settleSpeed: 0.12, settleQuietTime: 0.45,
      fixedStep: 1 / 60,
    },

    grinder: {
      collectLineOffset: 0.15,   // body centroid below grinderTop - offset => collected
      shakeOnCollect: 0.18,
    },

    // ---------------------------------------------------------------- ARENA / BATTLE (meters)
    arena: {
      width: 14, depth: 12,
      maxBattleDuration: 75,     // seconds; then the team with more remaining HP % wins
      maxSimultaneousUnits: 60,  // hard cap of rendered/simulated units per battle
      friction: 6.0,             // knockback velocity damping
      separationStrength: 9,
      retargetInterval: 0.45,
      formation: { frontX: 5.1, spacingX: 1.2, spacingY: 1.15 },
      camera: { maxZoom: 1.8, margin: 1.6 },
      corpseLifetime: 3.2,
      timeScale: 1.0,
    },

    // ---------------------------------------------------------------- BOT
    bot: {
      easy:   { candidates: 18,  pickFromTop: 0.6, noise: 0.5, useComposition: false, thinkTime: 0.7 },
      normal: { candidates: 70,  pickFromTop: 0.0, noise: 0.15, useComposition: true, compositionStrength: 0.5, thinkTime: 0.8 },
      hard:   { candidates: 180, pickFromTop: 0.0, noise: 0.03, useComposition: true, compositionStrength: 1.0, thinkTime: 0.9 },
      fallFloorProbability: 0.35, // chance a piece that would land on a lower shelf still reaches the grinder
      swipeDuration: 0.32,
    },
  };

  if (typeof module !== 'undefined' && module.exports) module.exports = CONFIG;
  else root.CONFIG = CONFIG;
})(this);
