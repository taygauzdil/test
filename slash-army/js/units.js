// SLASH ARMY — unit definitions, level scaling, deck power and the persistent player profile.
(function (root) {
  const CONFIG = root.CONFIG || (typeof require !== 'undefined' ? require('./config.js') : null);

  // Combat stats for a unit id at a level (pure function, used by battle + UI).
  function unitStats(id, level, cfg) {
    cfg = cfg || CONFIG;
    const d = cfg.units[id];
    const s = cfg.progression.statScaling;
    const L = Math.max(0, (level || 1) - 1);
    const scale = (k) => Math.pow(1 + (s[k] || 0), L);
    const cost = cfg.progression.changeCostOnUpgrade
      ? Math.round(d.spawnCost * (1 + cfg.progression.spawnCostPerLevel * L))
      : d.spawnCost;
    return Object.assign({}, d, {
      id, level: level || 1,
      hp: Math.round(d.hp * scale('hp')),
      dmg: Math.round(d.dmg * scale('dmg')),
      atkInterval: +(d.atkInterval * scale('atkInterval')).toFixed(3),
      moveSpeed: +(d.moveSpeed * scale('moveSpeed')).toFixed(2),
      range: +(d.range * scale('range')).toFixed(2),
      spawnCost: cost,
    });
  }

  // Single-number power score for progression feedback. Not used by combat.
  function unitPower(st) {
    const dps = st.dmg / st.atkInterval * (st.aoeRadius > 0 ? 1.8 : 1) * (st.range > 3 ? 1.25 : 1);
    return Math.round((Math.sqrt(st.hp * dps) * 2.2) / st.spawnCost * 40);
  }

  function deckPower(deck, levels, cfg) {
    cfg = cfg || CONFIG;
    let p = 0;
    for (const c of cfg.colorOrder) p += unitPower(unitStats(deck[c], levels[deck[c]] || 1, cfg));
    return p;
  }

  function upgradeCost(id, level, cfg) {
    cfg = cfg || CONFIG;
    const pr = cfg.progression;
    if (level >= pr.maxLevel) return null;
    return Math.round(pr.upgradeCost[cfg.units[id].rarity] * Math.pow(pr.upgradeCostGrowth, level - 1));
  }

  // ---------------------------------------------------------------- profile (localStorage, optional)
  const KEY = 'slash-army-profile-v1';
  function defaultProfile(cfg) {
    cfg = cfg || CONFIG;
    const deck = {}, levels = {};
    for (const c of cfg.colorOrder) deck[c] = cfg.deckSlots[c][0];
    for (const id in cfg.units) levels[id] = 1;
    return { coins: cfg.progression.startingCoins, deck, levels, difficulty: cfg.match.defaultDifficulty, wins: 0, losses: 0 };
  }
  function loadProfile(cfg) {
    const def = defaultProfile(cfg);
    try {
      const raw = root.localStorage && root.localStorage.getItem(KEY);
      if (!raw) return def;
      const p = JSON.parse(raw);
      const out = Object.assign(def, p);
      out.levels = Object.assign(defaultProfile(cfg).levels, p.levels || {});
      out.deck = Object.assign(defaultProfile(cfg).deck, p.deck || {});
      for (const c of (cfg || CONFIG).colorOrder) if (!(cfg || CONFIG).deckSlots[c].includes(out.deck[c])) out.deck[c] = (cfg || CONFIG).deckSlots[c][0];
      return out;
    } catch (e) { return def; }
  }
  function saveProfile(p) {
    try { root.localStorage && root.localStorage.setItem(KEY, JSON.stringify(p)); } catch (e) { /* storage unavailable */ }
  }

  // Bot deck: same slots, levels comparable to the player's (random +/- variance, average preserved).
  function makeBotDeck(profile, cfg, rng) {
    cfg = cfg || CONFIG; rng = rng || Math.random;
    const deck = {}, levels = {};
    const v = cfg.progression.botLevelVariance;
    const ids = cfg.colorOrder.map((c) => (deck[c] = cfg.deckSlots[c][Math.floor(rng() * cfg.deckSlots[c].length)]));
    const deltas = ids.map(() => Math.round((rng() * 2 - 1) * v));
    const mean = deltas.reduce((a, b) => a + b, 0) / deltas.length;
    ids.forEach((id, i) => {
      const base = profile.levels[profile.deck[cfg.colorOrder[i]]] || 1;
      levels[id] = Math.max(1, Math.min(cfg.progression.maxLevel, base + Math.round(deltas[i] - mean)));
    });
    return { deck, levels };
  }

  const api = { unitStats, unitPower, deckPower, upgradeCost, defaultProfile, loadProfile, saveProfile, makeBotDeck };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  else root.Units = api;
})(this);
