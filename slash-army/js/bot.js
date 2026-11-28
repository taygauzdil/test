// SLASH ARMY — enemy bot: chooses a physical cut on the shared board (same rules as the player).
(function (root) {
  const G = typeof globalThis !== 'undefined' ? globalThis : root;
  const CONFIG = root.CONFIG || G.CONFIG;
  const BoardGeom = root.BoardGeom || G.BoardGeom;

  // Color priorities from army composition (the bot "wants" certain units).
  function colorWeights(me, foe, round, cfg) {
    const total = Math.max(1, me.roster.length);
    const w = { red: 1, blue: 1, purple: 1, yellow: 1 };
    const front = me.roster.filter((u) => ['tank', 'giant'].includes(cfg.units[u.type].behavior)).length;
    if (front / total < 0.35 || me.roster.length < 2) w.red *= 1.6;
    else w.blue *= 1.35;
    const foeArchers = foe.roster.filter((u) => cfg.units[u.type].behavior === 'ranged').length;
    const myAssassins = me.roster.filter((u) => cfg.units[u.type].behavior === 'assassin').length;
    if (foeArchers >= 3 && foeArchers > myAssassins * 2) w.purple *= 1.6;
    const foeAssassins = foe.roster.filter((u) => cfg.units[u.type].behavior === 'assassin').length;
    if (foeAssassins >= 3) w.red *= 1.25;
    if (round >= 2) w.yellow *= 1.2 + 0.12 * round;
    // finishing a nearly-full bar is worth extra
    for (const c of cfg.colorOrder) {
      const cost = me.costs[c], have = me.bars[c];
      if (have / cost > 0.6) w[c] *= 1.2;
    }
    return w;
  }

  function candidateCuts(board, n, rng) {
    const out = [];
    const pieces = board.pieces;
    if (!pieces.length) return out;
    // systematic near-vertical cuts across every piece, then random ones
    for (const p of pieces) {
      const wv = board.worldVerts(p);
      let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
      for (const v of wv) { minX = Math.min(minX, v.x); maxX = Math.max(maxX, v.x); minY = Math.min(minY, v.y); maxY = Math.max(maxY, v.y); }
      const k = Math.max(2, Math.round(n / pieces.length / 3));
      for (let i = 1; i <= k; i++) {
        const x = minX + ((maxX - minX) * i) / (k + 1), tilt = (rng() - 0.5) * 0.5, h = (maxY - minY) / 2 + 0.6;
        out.push({ A: { x: x - tilt * h, y: (minY + maxY) / 2 + h }, B: { x: x + tilt * h, y: (minY + maxY) / 2 - h } });
      }
    }
    for (let i = out.length; i < n; i++) {
      const p = pieces[Math.floor(rng() * pieces.length)];
      const wv = board.worldVerts(p);
      let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
      for (const v of wv) { minX = Math.min(minX, v.x); maxX = Math.max(maxX, v.x); minY = Math.min(minY, v.y); maxY = Math.max(maxY, v.y); }
      const cx = minX + (maxX - minX) * (0.1 + rng() * 0.8), cy = minY + (maxY - minY) * (0.2 + rng() * 0.6);
      const r = rng();
      // mostly vertical-ish cuts, some diagonal / horizontal
      const ang = r < 0.6 ? Math.PI / 2 + (rng() - 0.5) * 0.6 : r < 0.85 ? Math.PI / 4 * (rng() < 0.5 ? 1 : 3) + (rng() - 0.5) * 0.4 : (rng() - 0.5) * 0.4;
      const len = Math.max(maxX - minX, maxY - minY) * (1.3 + rng() * 1.4) + 0.6;
      const dx = Math.cos(ang) * len / 2, dy = Math.sin(ang) * len / 2;
      out.push({ A: { x: cx - dx, y: cy - dy }, B: { x: cx + dx, y: cy + dy } });
    }
    return out;
  }

  // Returns { A, B, score, expected } in board coordinates.
  function chooseCut(board, me, foe, round, difficulty, cfg, rng) {
    cfg = cfg || CONFIG; rng = rng || Math.random;
    const D = cfg.bot[difficulty] || cfg.bot.normal;
    const cw = D.useComposition ? colorWeights(me, foe, round, cfg) : { red: 1, blue: 1, purple: 1, yellow: 1 };
    if (D.useComposition && D.compositionStrength < 1) for (const c in cw) cw[c] = 1 + (cw[c] - 1) * D.compositionStrength;
    const cands = candidateCuts(board, D.candidates, rng);
    const scored = [];
    for (const c of cands) {
      const ev = board.evaluateCut(c.A, c.B);
      if (!ev.cuts) continue;
      let score = 0, expected = 0;
      for (const col of cfg.colorOrder) { score += ev.gain[col] * cw[col]; expected += ev.gain[col]; }
      score += ev.cutMat * 0.04; // slight preference for cutting more stuff (loosens the board)
      score *= 1 + (rng() * 2 - 1) * D.noise;
      scored.push({ A: c.A, B: c.B, score, expected, cuts: ev.cuts });
    }
    if (!scored.length) {
      // nothing cuttable: slash across whatever is left (or the air) — still a visible, valid action
      const p = board.pieces[0];
      if (p) { const c = BoardGeom.centroid(board.worldVerts(p)); return { A: { x: c.x, y: c.y + 2 }, B: { x: c.x + 0.05, y: c.y - 2 }, score: 0, expected: 0 }; }
      return { A: { x: 2, y: 7 }, B: { x: 8, y: 7.4 }, score: 0, expected: 0 };
    }
    scored.sort((a, b) => b.score - a.score);
    if (D.pickFromTop > 0) {
      const k = Math.max(1, Math.ceil(scored.length * D.pickFromTop));
      return scored[Math.floor(rng() * k)];
    }
    return scored[0];
  }

  root.Bot = { chooseCut, colorWeights };
})(this);
