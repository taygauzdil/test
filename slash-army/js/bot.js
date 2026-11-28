// SLASH ARMY — bot slicing AI (Slash Arena system). It picks a real cut line on the shared board;
// the cut then runs through exactly the same physics/grinder path as the player's.
// Each candidate cut is scored by forward-simulating a cloned physics world.
(function (root) {
  const G = typeof globalThis !== 'undefined' ? globalThis : root;
  const CONFIG = root.CONFIG || G.CONFIG;
  const BoardSim = () => root.BoardSim || G.BoardSim;

  // Colour priorities from army composition (the bot "wants" certain units).
  function colorWeights(me, foe, round, cfg) {
    const beh = (u) => cfg.units[u.type].behavior;
    const total = Math.max(1, me.roster.length);
    const w = { red: 1, blue: 1, purple: 1, yellow: 1 };
    const front = me.roster.filter((u) => beh(u) === 'tank' || beh(u) === 'giant').length;
    if (front / total < 0.35 || me.roster.length < 2) w.red *= 1.6; // lacks frontline
    else w.blue *= 1.35;                                              // has frontline: add damage
    const foeArchers = foe.roster.filter((u) => beh(u) === 'ranged').length;
    const myAssassins = me.roster.filter((u) => beh(u) === 'assassin').length;
    if (foeArchers >= 3 && foeArchers > myAssassins * 2) w.purple *= 1.6; // counter archers
    if (foe.roster.filter((u) => beh(u) === 'assassin').length >= 3) w.red *= 1.25;
    if (round >= 2) w.yellow *= 1.2 + 0.12 * round;                   // giants for late rounds
    for (const c of cfg.colorOrder) if (me.bars[c] / me.costs[c] > 0.6) w[c] *= 1.2; // finish a nearly full bar
    return w;
  }

  // value of collected material for the bot
  function utility(mat, w) { let v = 0; for (const c in mat) v += mat[c] * (w[c] || 1); return v; }

  function randomCandidate(board, rng) {
    const pieces = board.pieces;
    if (!pieces.length) return null;
    const total = pieces.reduce((s, p) => s + p.area, 0);
    let r = rng() * total, piece = pieces[0];
    for (const p of pieces) { r -= p.area; if (r <= 0) { piece = p; break; } }
    const pts = board.worldPts(piece), xs = pts.map((p) => p.x), ys = pts.map((p) => p.y);
    const c = piece.body.getPosition();
    const px = c.x + (rng() - 0.5) * (Math.max(...xs) - Math.min(...xs)) * 0.7;
    const py = c.y + (rng() - 0.5) * (Math.max(...ys) - Math.min(...ys)) * 0.5;
    const k = rng();
    const ang = k < 0.5 ? Math.PI / 2 + (rng() - 0.5) * 0.8 : k < 0.8 ? Math.PI / 4 * (rng() < 0.5 ? 1 : 3) + (rng() - 0.5) * 0.5 : rng() * Math.PI;
    const L = 2.2 + rng() * (CONFIG.bot.maxCutLength - 2.2);
    const dx = Math.cos(ang) * L / 2, dy = Math.sin(ang) * L / 2;
    const clamp = (p) => ({ x: Math.min(board.W - 0.1, Math.max(0.1, p.x)), y: Math.min(board.H - 0.1, Math.max(1.2, p.y)) });
    let a = clamp({ x: px - dx, y: py - dy }), b = clamp({ x: px + dx, y: py + dy });
    if (a.y < b.y) [a, b] = [b, a]; // swipe top → bottom reads naturally
    if (board.countCuts(a, b) < 1) return null;
    return { a, b };
  }

  function simulate(snapOrBoard, cut, seconds) {
    const sim = snapOrBoard.world ? snapOrBoard : BoardSim().fromSnapshot(snapOrBoard);
    if (cut) sim.slice(cut.a, cut.b);
    const mat = { red: 0, blue: 0, purple: 0, yellow: 0 };
    const steps = Math.round(seconds * 30);
    for (let i = 0; i < steps; i++) for (const e of sim.step(1 / 30)) mat[e.color] += e.material;
    return { mat, sim };
  }

  function fallbackCut(board) {
    for (const p of board.pieces) {
      const pts = board.worldPts(p), c = p.body.getPosition(), ys = pts.map((q) => q.y);
      const a = { x: c.x, y: Math.max(...ys) + 0.3 }, b = { x: c.x + 0.01, y: Math.min(...ys) - 0.3 };
      if (board.countCuts(a, b)) return { a, b };
    }
    return null;
  }

  // Generator so the search can be spread over frames: yields between simulations.
  // Returns { A, B, expected } (A/B in board coordinates) or null when nothing can be cut.
  function* chooseCutGen(board, me, foe, round, difficulty, cfg, rng) {
    cfg = cfg || CONFIG; rng = rng || Math.random;
    const D = cfg.bot[difficulty] || cfg.bot.normal;
    let w = { red: 1, blue: 1, purple: 1, yellow: 1 };
    if (D.useComposition) { w = colorWeights(me, foe, round, cfg); for (const c in w) w[c] = 1 + (w[c] - 1) * (D.compositionStrength || 1); }
    const wFoe = { red: 1, blue: 1, purple: 1, yellow: 1 };
    const snap = board.snapshot();
    const cands = [];
    for (let tries = 0; cands.length < D.candidates && tries < D.candidates * 25; tries++) { const c = randomCandidate(board, rng); if (c) cands.push(c); }
    const out = (c) => (c ? { A: c.a, B: c.b, expected: c.expected || 0 } : null);
    if (!cands.length) return out(fallbackCut(board));
    if (rng() > D.smartChance) return out(cands[0]); // easy: random valid cut
    let best = null;
    for (const c of cands) {
      const { mat, sim } = simulate(snap, c, cfg.bot.simSeconds);
      let v = utility(mat, w) + rng() * 0.5;
      yield;
      if (D.lookahead) { // consider what this leaves for the opponent
        const after = sim.snapshot();
        let oppBest = 0;
        for (let i = 0; i < D.lookahead; i++) {
          const oc = randomCandidate(sim, rng);
          if (!oc) continue;
          oppBest = Math.max(oppBest, utility(simulate(after, oc, cfg.bot.simSeconds * 0.8).mat, wFoe));
          yield;
        }
        v -= (D.lookaheadWeight || 0.5) * oppBest;
      }
      c.value = v; c.expected = Object.values(mat).reduce((s, x) => s + x, 0);
      if (!best || v > best.value) best = c;
    }
    return out(best);
  }

  function runSync(gen) { let r; do { r = gen.next(); } while (!r.done); return r.value; }
  function chooseCut(board, me, foe, round, difficulty, cfg, rng) { return runSync(chooseCutGen(board, me, foe, round, difficulty, cfg, rng)); }

  root.Bot = { chooseCut, chooseCutGen, runSync, colorWeights };
})(this);
