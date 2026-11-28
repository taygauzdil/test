// Bot slicing AI. It chooses a real cut line on the shared board; the cut is
// then executed through exactly the same physics/grinder path as the player's.
// Candidate cuts are scored by forward-simulating a cloned physics world.
import { CONFIG } from './config.js';
import { BoardSim } from './boardSim.js';

// Value of material for a player given their current temporary bonuses.
export function utility(units, bonus) {
  const R = CONFIG.resources;
  let v = 0;
  const w = { red: 1.25, blue: 1.0, yellow: 0.85 };
  for (const c of ['red', 'blue', 'yellow']) {
    const cur = bonus[R[c].stat] || 0;
    const gain = Math.min(Math.max(0, R[c].cap - cur), (units[c] || 0) * R[c].perUnit);
    v += (gain / R[c].cap) * w[c];
  }
  return v;
}

function randomCandidate(board, rng) {
  const pieces = [...board.pieces.values()];
  if (!pieces.length) return null;
  const total = pieces.reduce((s, p) => s + p.area, 0);
  let r = rng() * total, piece = pieces[0];
  for (const p of pieces) { r -= p.area; if (r <= 0) { piece = p; break; } }
  const pts = board.worldPts(piece);
  const xs = pts.map(p => p.x), ys = pts.map(p => p.y);
  const c = piece.body.getPosition();
  const px = c.x + (rng() - 0.5) * (Math.max(...xs) - Math.min(...xs)) * 0.7;
  const py = c.y + (rng() - 0.5) * (Math.max(...ys) - Math.min(...ys)) * 0.5;
  const k = rng();
  let ang = k < 0.5 ? Math.PI / 2 + (rng() - 0.5) * 0.8 : k < 0.8 ? Math.PI / 4 * (rng() < 0.5 ? 1 : 3) + (rng() - 0.5) * 0.5 : rng() * Math.PI;
  const L = 2.2 + rng() * (CONFIG.bot.maxCutLength - 2.2);
  const dx = Math.cos(ang) * L / 2, dy = Math.sin(ang) * L / 2;
  const clamp = (p) => ({ x: Math.min(board.W - 0.1, Math.max(0.1, p.x)), y: Math.min(board.H - 0.1, Math.max(1.2, p.y)) });
  // swipe direction: top → bottom reads naturally
  let a = clamp({ x: px - dx, y: py - dy }), b = clamp({ x: px + dx, y: py + dy });
  if (a.y < b.y) [a, b] = [b, a];
  if (board.countCuts(a, b) < 1) return null;
  return { a, b };
}

function simulate(snapOrBoard, cut, seconds) {
  const sim = snapOrBoard instanceof BoardSim ? snapOrBoard : BoardSim.fromSnapshot(snapOrBoard);
  if (cut) sim.slice(cut.a, cut.b);
  const units = { red: 0, blue: 0, yellow: 0 };
  const steps = Math.round(seconds * 30);
  for (let i = 0; i < steps; i++) for (const e of sim.step(1 / 30)) units[e.color] += e.units;
  return { units, sim };
}

// Generator so the work can be spread over frames: yields between sims.
export function* chooseCut(board, myBonus, oppBonus, difficulty = 'normal', rng = Math.random) {
  const D = CONFIG.bot.difficulties[difficulty] || CONFIG.bot.difficulties.normal;
  const snap = board.snapshot();
  const cands = [];
  for (let tries = 0; cands.length < D.candidates && tries < D.candidates * 25; tries++) {
    const c = randomCandidate(board, rng);
    if (c) cands.push(c);
  }
  if (!cands.length) return fallbackCut(board);
  if (rng() > D.smartChance) return cands[0]; // easy: random valid cut
  let best = null;
  for (const c of cands) {
    const { units, sim } = simulate(snap, c, CONFIG.bot.simSeconds);
    let v = utility(units, myBonus) + rng() * 0.01;
    yield;
    if (D.lookahead) {
      // consider what this leaves for the opponent
      const after = sim.snapshot();
      let oppBest = 0;
      for (let i = 0; i < D.lookahead; i++) {
        const oc = randomCandidate(sim, rng);
        if (!oc) continue;
        const r = simulate(after, oc, CONFIG.bot.simSeconds * 0.8);
        oppBest = Math.max(oppBest, utility(r.units, oppBonus));
        yield;
      }
      v -= (D.lookaheadWeight || 0.5) * oppBest;
    }
    c.value = v; c.units = units;
    if (!best || v > best.value) best = c;
  }
  return best;
}

function fallbackCut(board) {
  // guarantee a valid cut if any piece exists: vertical line through a piece
  for (const p of board.pieces.values()) {
    const pts = board.worldPts(p), c = p.body.getPosition();
    const ys = pts.map(q => q.y);
    const a = { x: c.x, y: Math.max(...ys) + 0.3 }, b = { x: c.x + 0.01, y: Math.min(...ys) - 0.3 };
    if (board.countCuts(a, b)) return { a, b };
  }
  return null;
}

// Run a generator to completion synchronously (tests / node).
export function runSync(gen) { let r; do { r = gen.next(); } while (!r.done); return r.value; }
