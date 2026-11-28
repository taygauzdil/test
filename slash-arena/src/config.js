// ============================================================================
// SLASH ARENA – CENTRAL BALANCING CONFIGURATION
// Every gameplay / balancing number lives here. Gameplay systems only read
// from this object, so tuning never requires touching game logic.
// (In the browser you can also live-edit `window.SLASH_CONFIG` from devtools.)
// ============================================================================

export const CONFIG = {
  // ---------------------------------------------------------------- MATCH --
  match: {
    roundsToWin: 3,          // Best of 5 → first to 3
    maxRounds: 5,
    slicesPerPlayer: 3,      // per round, per player (6 total)
    battleDuration: 20,      // seconds before the HP% decision
    suddenDeathDuration: 6,  // sudden-death window; next landed hit wins
    coinFlipTime: 1.6,
  },

  // ------------------------------------------------------------- REWARDS --
  rewards: {
    coinsWin: 150,
    coinsLoss: 50,
    coinsPerRoundWon: 25,
    xpWin: 60,
    xpLoss: 25,
  },

  // ----------------------------------------------------- HERO BASE STATS --
  hero: {
    baseHealth: 240,
    baseDamage: 8,
    baseStability: 10,
    baseMoveSpeed: 2.0,        // m/s
    baseEnergyBonus: 0,        // % energy efficiency
    statBonusPerHeroLevel: 0.02, // +2% hp & damage per hero level above 1
    xpForLevel: (lvl) => Math.round(100 * Math.pow(1.25, lvl - 1)),
    startingCoins: 450,
  },

  // Hero Power is a progression indicator only (combat uses raw stats).
  heroPowerWeights: { damage: 6, health: 0.8, stability: 3, moveSpeed: 20, energyBonus: 2 },

  // ----------------------------------------------------------- GEAR -------
  gear: {
    // value(level) = round(base * rarityMult * (1 + linearGrowth * (level-1)))
    // e.g. Iron Sword damage base 10 → 10, 12, 14, 16 …
    linearGrowth: 0.2,
    maxLevel: 20,
    upgradeCostBase: 60,
    upgradeCostGrowth: 1.32,   // cost(level) = base * growth^(level-1)
    // Rarity is earned by levelling an item up.
    rarityTiers: [
      { name: 'Common',    minLevel: 1,  mult: 1.00, color: '#b8c4cf' },
      { name: 'Uncommon',  minLevel: 4,  mult: 1.08, color: '#4fd16b' },
      { name: 'Rare',      minLevel: 7,  mult: 1.16, color: '#3aa3ff' },
      { name: 'Epic',      minLevel: 10, mult: 1.26, color: '#b763ff' },
      { name: 'Legendary', minLevel: 14, mult: 1.40, color: '#ffae2b' },
    ],
  },

  // ---------------------------------------------------------- WEAPONS -----
  // damageMult: per-hit multiplier on final Damage. cooldown: seconds between
  // attacks (attack speed). range: torso-to-torso distance to start a swing.
  // knockback: base knockback velocity (m/s) before Damage/Stability scaling.
  weapons: {
    sword:  { name: 'Sword',  damageMult: 1.0, cooldown: 0.85, windup: 0.22, strike: 0.16, recover: 0.25, range: 1.45, knockback: 3.0, knockdownBonus: 0.0, critChance: 0.12 },
    hammer: { name: 'Hammer', damageMult: 1.75, cooldown: 1.6, windup: 0.42, strike: 0.18, recover: 0.4, range: 1.55, knockback: 4.8, knockdownBonus: 0.12, critChance: 0.12 },
    spear:  { name: 'Spear',  damageMult: 1.0, cooldown: 0.9, windup: 0.22, strike: 0.16, recover: 0.25, range: 2.25, knockback: 2.0, knockdownBonus: 0.0, critChance: 0.12 },
  },

  // ----------------------------------------------------------- COMBAT -----
  combat: {
    gravity: -16,
    arenaHalfWidth: 4.3,
    startX: 2.0,
    damageKnockbackScale: 0.008,  // knockback *= 1 + finalDamage * this
    stabilityScale: 45,           // knockback /= 1 + stability / this
    heavyHitThreshold: 4.0,       // knockback velocity above → heavy hit (+ knockdown chance)
    knockdownThreshold: 6.0,      // knockback velocity above → guaranteed knockdown
    knockdownDuration: [0.8, 1.2],// seconds on the floor (random range)
    recoverTime: 0.55,            // get-up blend time
    heavyStagger: 0.35,           // seconds of reduced balance on heavy hit
    critMultiplier: 1.5,
    critKnockbackMult: 1.6,
    headDamageMult: 1.15,
    finisherLaunch: 9,            // m/s launch on finishing hit
    hitStop: 0.06,                // freeze-frame seconds on hit
    hitStopHeavy: 0.1,
    finisherSlowMo: 0.3,          // time scale during finishing blow
    finisherSlowMoTime: 0.9,
    energyPerHitDealt: 6,         // in-combat energy gain (× energy efficiency)
    energyPerHitTaken: 4,
    balanceStiffness: 180,        // upright torque spring
    balanceDamping: 22,
    hoverStiffness: 90,           // standing height spring
    hoverDamping: 14,
    moveAccel: 14,
  },

  // --------------------------------------------------------- SPECIALS -----
  specials: {
    energyCost: 100,
    maxEnergy: 100,
    maxPerRound: 1,
    sword:  { name: 'Spinning Slash', damageMult: 0.9, hits: 3, radius: 2.1, knockback: 3.6, duration: 0.75 },
    hammer: { name: 'Ground Smash',   damageMult: 2.1, radius: 2.8, knockback: 7.5, upward: 0.95, windup: 0.5 },
    spear:  { name: 'Charge Attack',  damageMult: 1.9, range: 4.5, chargeSpeed: 9, duration: 0.55, knockback: 6.5 },
  },

  // --------------------------------------------------------- RESOURCES ----
  // Material units are proportional to polygon AREA, so splitting an object
  // never multiplies its value.
  resources: {
    unitsPerArea: 14,                 // material units per m² of board area
    red:    { stat: 'damage', perUnit: 1, cap: 30,  label: 'DAMAGE' },
    blue:   { stat: 'health', perUnit: 3, cap: 150, label: 'HEALTH' },
    yellow: { stat: 'energy', perUnit: 2, cap: 100, label: 'ENERGY' },
    stabilityPerBlueUnit: 0.25,       // Health material also adds Stability
  },

  // ------------------------------------------------------- SLICING BOARD --
  board: {
    width: 10,
    height: 12,
    gravity: -14,
    slicingImpulse: 0.9,          // separation impulse (per kg) after a cut
    minPieceArea: 0.035,          // slivers smaller than this are not split off
    minSwipeLength: 0.8,          // world units
    settleLinear: 0.12,           // physics settling threshold (m/s)
    settleAngular: 0.25,          // rad/s
    settleHoldTime: 0.45,         // must stay settled this long
    minResolveTime: 0.8,
    maxResolveTime: 6.0,
    totalMaterialTarget: [170, 240], // material units per generated board
    grindTime: 0.4,
  },

  // ------------------------------------------------------------- BOT -----
  bot: {
    defaultDifficulty: 'normal',
    thinkTime: 0.9,
    swipeTime: 0.25,
    maxCutLength: 7.5,
    simSeconds: 3.0,              // forward-simulation horizon per candidate
    difficulties: {
      easy:   { candidates: 4,  smartChance: 0.3, lookahead: 0 },
      normal: { candidates: 12, smartChance: 1.0, lookahead: 0 },
      hard:   { candidates: 18, smartChance: 1.0, lookahead: 4, lookaheadWeight: 0.6 },
    },
    gearPowerTolerance: 0.08,     // bot Hero Power within ±8% of player
  },
};

if (typeof window !== 'undefined') window.SLASH_CONFIG = CONFIG;
