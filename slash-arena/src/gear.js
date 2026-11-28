// Gear catalog, stat computation, Hero Power, persistence and bot gear.
import { CONFIG } from './config.js';

// Base stats at level 1 (before rarity). Helmet/Armor → health & stability,
// Boots → move speed, Accessory → energy efficiency.
export const CATALOG = {
  sword:  { slot: 'weapon', weapon: 'sword',  name: 'Iron Sword',     base: { damage: 10 } },
  hammer: { slot: 'weapon', weapon: 'hammer', name: 'Stone Hammer',   base: { damage: 10 } },
  spear:  { slot: 'weapon', weapon: 'spear',  name: 'Iron Spear',     base: { damage: 10 } },
  helmet: { slot: 'helmet', name: 'Iron Helmet',   base: { health: 30, stability: 4 } },
  armor:  { slot: 'armor',  name: 'Leather Armor', base: { health: 50, stability: 6 } },
  boots:  { slot: 'boots',  name: 'Leather Boots', base: { moveSpeed: 0.3, stability: 2 } },
  ring:   { slot: 'accessory', name: 'Basic Ring', base: { energyBonus: 10, health: 10 } },
};

export const SLOTS = ['weapon', 'helmet', 'armor', 'boots', 'accessory'];
export const SLOT_LABEL = { weapon: 'Weapon', helmet: 'Helmet', armor: 'Armor', boots: 'Boots', accessory: 'Accessory' };
export const STAT_LABEL = { damage: 'Damage', health: 'Health', stability: 'Stability', moveSpeed: 'Speed', energyBonus: 'Energy Bonus' };

export function rarityFor(level) {
  const tiers = CONFIG.gear.rarityTiers;
  let r = tiers[0];
  for (const t of tiers) if (level >= t.minLevel) r = t;
  return r;
}

export function itemStats(id, level) {
  const def = CATALOG[id];
  const r = rarityFor(level);
  const out = {};
  for (const [k, v] of Object.entries(def.base)) {
    const raw = v * r.mult * (1 + CONFIG.gear.linearGrowth * (level - 1));
    out[k] = k === 'moveSpeed' ? Math.round(raw * 100) / 100 : Math.round(raw);
  }
  return out;
}

export function upgradeCost(level) {
  return Math.round(CONFIG.gear.upgradeCostBase * Math.pow(CONFIG.gear.upgradeCostGrowth, level - 1) / 5) * 5;
}

export function slotItemId(profile, slot) {
  if (slot === 'weapon') return profile.weapon;
  return { helmet: 'helmet', armor: 'armor', boots: 'boots', accessory: 'ring' }[slot];
}

// Permanent (gear-based) stats for a profile {weapon, levels:{id:lvl}, heroLevel}
export function computeStats(profile) {
  const H = CONFIG.hero;
  const s = { damage: H.baseDamage, health: H.baseHealth, stability: H.baseStability, moveSpeed: H.baseMoveSpeed, energyBonus: H.baseEnergyBonus };
  for (const slot of SLOTS) {
    const id = slotItemId(profile, slot);
    const st = itemStats(id, profile.levels[id] || 1);
    for (const [k, v] of Object.entries(st)) s[k] += v;
  }
  const lvlMult = 1 + H.statBonusPerHeroLevel * ((profile.heroLevel || 1) - 1);
  s.damage = Math.round(s.damage * lvlMult);
  s.health = Math.round(s.health * lvlMult);
  s.moveSpeed = Math.round(s.moveSpeed * 100) / 100;
  s.weapon = profile.weapon;
  return s;
}

export function heroPower(stats) {
  const w = CONFIG.heroPowerWeights;
  return Math.round(stats.damage * w.damage + stats.health * w.health + stats.stability * w.stability + stats.moveSpeed * w.moveSpeed + stats.energyBonus * w.energyBonus);
}

// ------------------------------------------------------------ SAVE --------
const KEY = 'slashArena.save.v1';
export function defaultSave() {
  return {
    coins: CONFIG.hero.startingCoins,
    xp: 0,
    heroLevel: 1,
    weapon: 'sword',
    levels: { sword: 1, hammer: 1, spear: 1, helmet: 1, armor: 1, boots: 1, ring: 1 },
    difficulty: CONFIG.bot.defaultDifficulty,
    matches: 0, wins: 0,
  };
}
export function loadSave() {
  try {
    const raw = localStorage.getItem(KEY);
    if (raw) return Object.assign(defaultSave(), JSON.parse(raw));
  } catch (e) { /* storage unavailable */ }
  return defaultSave();
}
export function storeSave(save) {
  try { localStorage.setItem(KEY, JSON.stringify(save)); } catch (e) { /* ignore */ }
}

export function addXp(save, xp) {
  save.xp += xp;
  let leveled = false;
  while (save.xp >= CONFIG.hero.xpForLevel(save.heroLevel)) {
    save.xp -= CONFIG.hero.xpForLevel(save.heroLevel);
    save.heroLevel++;
    leveled = true;
  }
  return leveled;
}

// ------------------------------------------------------------ BOT GEAR ----
// Comparable gear: start from the player's levels, jitter ±1, and nudge until
// Hero Power is within tolerance.
export function makeBotProfile(playerProfile) {
  const weapons = ['sword', 'hammer', 'spear'];
  const target = heroPower(computeStats(playerProfile));
  const tol = CONFIG.bot.gearPowerTolerance;
  const weapon = weapons[Math.floor(Math.random() * 3)];
  const wl = playerProfile.levels[playerProfile.weapon];
  const levels = {};
  for (const id of Object.keys(CATALOG)) {
    const base = CATALOG[id].slot === 'weapon' ? wl : playerProfile.levels[id];
    levels[id] = Math.max(1, base + Math.floor(Math.random() * 3) - 1);
  }
  const prof = { weapon, levels, heroLevel: playerProfile.heroLevel };
  const ids = ['helmet', 'armor', 'boots', 'ring', weapon];
  for (let i = 0; i < 40; i++) {
    const p = heroPower(computeStats(prof));
    if (Math.abs(p - target) <= target * tol) break;
    const id = ids[Math.floor(Math.random() * ids.length)];
    if (p > target && levels[id] > 1) levels[id]--;
    else if (p < target) levels[id]++;
  }
  return prof;
}
