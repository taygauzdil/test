// Shared slicing board: real 2D rigid-body physics (planck.js / Box2D) with
// polygon slicing that creates new physical bodies, and ONE grinder sensor.
// No rendering here, so it can also run headless for bot look-ahead & tests.
import { World, Vec2, Polygon, Circle } from 'planck';
import { CONFIG } from './config.js';
import { polyArea, polyCentroid, ensureCCW, splitPolygon, segmentCrossings, simplify, regularPoly, rectPoly } from './geom.js';

const COLORS = ['red', 'blue', 'yellow'];
let NEXT_ID = 1;

export class BoardSim {
  constructor(layout = null) {
    const B = CONFIG.board;
    this.W = B.width; this.H = B.height;
    this.world = new World({ gravity: new Vec2(0, B.gravity) });
    this.pieces = new Map();       // id → piece
    this.statics = [];             // render descriptions
    this.pendingGrind = new Set();
    this.events = [];
    this.time = 0;
    this.grinderRect = { x0: 0.9, x1: this.W - 0.9, y0: -0.4, y1: 0.75 };
    this.world.on('begin-contact', (c) => this._onContact(c));
    // Fresh halves of the same cut pass through each other briefly so they
    // don't jam into an arch (they still collide with everything else).
    this.world.on('pre-solve', (c) => {
      const pa = c.getFixtureA().getBody().getUserData(), pb = c.getFixtureB().getBody().getUserData();
      if (pa && pb && pa.cutGroup && pa.cutGroup === pb.cutGroup && this.time < pa.cutUntil) c.setEnabled(false);
    });
    this.cutCounter = 0;
    this._buildFrame();
    if (layout) for (const s of layout) this.addStatic(s);
  }

  // ------------------------------------------------------------- frame ----
  _buildFrame() {
    const W = this.W, H = this.H;
    // walls, ceiling, funnel and grinder housing are part of the frame
    this._static({ kind: 'box', x: -0.25, y: H / 2, w: 0.5, h: H + 2, frame: true });
    this._static({ kind: 'box', x: W + 0.25, y: H / 2, w: 0.5, h: H + 2, frame: true });
    this._static({ kind: 'box', x: W / 2, y: H + 0.6, w: W + 1, h: 0.5, frame: true });
    this._static({ kind: 'poly', pts: [{ x: 0, y: 0.6 }, { x: 0.95, y: 0.6 }, { x: 0, y: 2.0 }], frame: true, funnel: true });
    this._static({ kind: 'poly', pts: [{ x: W, y: 0.6 }, { x: W, y: 2.0 }, { x: W - 0.95, y: 0.6 }], frame: true, funnel: true });
    this._static({ kind: 'box', x: W / 2, y: -1.0, w: W, h: 0.5, frame: true });
    const g = this.grinderRect;
    const gb = this.world.createBody({ type: 'static' });
    gb.createFixture({ shape: new Polygon([new Vec2(g.x0, g.y0), new Vec2(g.x1, g.y0), new Vec2(g.x1, g.y1), new Vec2(g.x0, g.y1)]), isSensor: true, userData: { grinder: true } });
  }

  _static(s) {
    const body = this.world.createBody({ type: 'static' });
    const fx = { friction: 0.6, restitution: 0.05, userData: { static: true } };
    if (s.kind === 'box') {
      const pts = rectPoly(s.w, s.h).map(p => rot(p, s.angle || 0));
      body.setPosition(new Vec2(s.x, s.y));
      body.createFixture(Object.assign({ shape: new Polygon(pts.map(p => new Vec2(p.x, p.y))) }, fx));
    } else if (s.kind === 'circle') {
      body.setPosition(new Vec2(s.x, s.y));
      body.createFixture(Object.assign({ shape: new Circle(s.r) }, fx));
    } else if (s.kind === 'poly') {
      body.createFixture(Object.assign({ shape: new Polygon(s.pts.map(p => new Vec2(p.x, p.y))) }, fx));
    }
    this.statics.push(s);
    return body;
  }
  addStatic(s) { if (!s.frame) this._static(s); }
  layout() { return this.statics.filter(s => !s.frame); }

  // ------------------------------------------------------------ pieces ----
  // worldPts: polygon in world coordinates
  addPiece(color, worldPts, vel = { x: 0, y: 0 }, angVel = 0, id = null) {
    let pts = simplify(ensureCCW(worldPts), 12);
    if (pts.length < 3) return null;
    const area = polyArea(pts);
    if (area < 1e-4) return null;
    const c = polyCentroid(pts);
    const local = pts.map(p => ({ x: p.x - c.x, y: p.y - c.y, c: p.c }));
    const body = this.world.createBody({ type: 'dynamic', position: new Vec2(c.x, c.y), angularDamping: 0.15, linearDamping: 0.02 });
    try {
      body.createFixture({ shape: new Polygon(local.map(p => new Vec2(p.x, p.y))), density: 1, friction: 0.5, restitution: 0.12 });
    } catch (e) { this.world.destroyBody(body); return null; }
    body.setLinearVelocity(new Vec2(vel.x, vel.y));
    body.setAngularVelocity(angVel);
    const piece = { id: id ?? NEXT_ID++, color, local, area, units: area * CONFIG.resources.unitsPerArea, body };
    body.setUserData(piece);
    this.pieces.set(piece.id, piece);
    return piece;
  }

  worldPts(piece) {
    const b = piece.body, p = b.getPosition(), a = b.getAngle();
    const c = Math.cos(a), s = Math.sin(a);
    return piece.local.map(v => ({ x: p.x + v.x * c - v.y * s, y: p.y + v.x * s + v.y * c, c: v.c }));
  }

  removePiece(piece) {
    if (!this.pieces.has(piece.id)) return;
    this.pieces.delete(piece.id);
    this.world.destroyBody(piece.body);
  }

  // ----------------------------------------------------------- slicing ----
  // Cut every piece that the segment a→b fully crosses. Returns info.
  slice(a, b) {
    const B = CONFIG.board;
    const result = { cut: [], created: [], removed: [], cutInfo: [] };
    const dx = b.x - a.x, dy = b.y - a.y, len = Math.hypot(dx, dy);
    if (len < 1e-3) return result;
    const nrm = { x: -dy / len, y: dx / len }; // left normal
    const group = ++this.cutCounter;
    for (const piece of [...this.pieces.values()]) {
      const wp = this.worldPts(piece);
      if (segmentCrossings(wp, a, b) < 2) continue;
      const [L, R] = splitPolygon(wp, a, b);
      if (L.length < 3 || R.length < 3) continue;
      if (polyArea(ensureCCW(L)) < B.minPieceArea || polyArea(ensureCCW(R)) < B.minPieceArea) continue;
      const body = piece.body;
      const w = body.getAngularVelocity();
      const th = body.getAngle(), cp = body.getPosition().clone();
      const make = (pts, dir) => {
        const c = polyCentroid(pts);
        const v = body.getLinearVelocityFromWorldPoint(new Vec2(c.x, c.y));
        const np = this.addPiece(piece.color, pts, { x: v.x, y: v.y }, w);
        if (np) {
          np.cutGroup = group; np.cutUntil = this.time + 0.7;
          if (piece.uvAngle !== undefined) {
            // keep the printed texture continuous: uv(q) = R(angle)·q + off
            const ang = piece.uvAngle - th, ca = Math.cos(ang), sa = Math.sin(ang);
            const cn = np.body.getPosition(), dx = cn.x - cp.x, dy = cn.y - cp.y;
            np.parentUV = { angle: ang, off: { x: dx * ca - dy * sa + piece.uvOff.x, y: dx * sa + dy * ca + piece.uvOff.y } };
          }
          const m = np.body.getMass();
          const imp = B.slicingImpulse * m;
          np.body.applyLinearImpulse(new Vec2(nrm.x * imp * dir, nrm.y * imp * dir), np.body.getWorldCenter(), true);
          result.created.push(np);
        }
        return np;
      };
      result.cutInfo.push({ color: piece.color, pts: wp, area: piece.area });
      this.removePiece(piece);
      result.removed.push(piece);
      make(L, 1); make(R, -1);
      result.cut.push(piece);
    }
    if (result.cut.length) for (const p of this.pieces.values()) p.body.setAwake(true);
    return result;
  }

  // Would this segment cut anything? (cheap test for input & bot)
  countCuts(a, b) {
    let n = 0;
    for (const piece of this.pieces.values()) if (segmentCrossings(this.worldPts(piece), a, b) >= 2) n++;
    return n;
  }

  // ----------------------------------------------------------- grinder ----
  _onContact(c) {
    const fa = c.getFixtureA(), fb = c.getFixtureB();
    const ua = fa.getUserData(), ub = fb.getUserData();
    let other = null;
    if (ua && ua.grinder) other = fb; else if (ub && ub.grinder) other = fa;
    if (!other) return;
    const piece = other.getBody().getUserData();
    if (piece && piece.units !== undefined) this.pendingGrind.add(piece);
  }

  step(dt) {
    this.world.step(dt, 8, 3);
    this.time += dt;
    const out = [];
    if (this.pendingGrind.size) {
      for (const piece of this.pendingGrind) {
        if (!this.pieces.has(piece.id)) continue; // never collected twice
        const pos = piece.body.getPosition();
        out.push({ type: 'grind', piece, color: piece.color, units: piece.units, x: pos.x, y: pos.y, angle: piece.body.getAngle(), worldPts: this.worldPts(piece) });
        this.removePiece(piece);
      }
      this.pendingGrind.clear();
    }
    return out;
  }

  isSettled() {
    const B = CONFIG.board;
    for (const p of this.pieces.values()) {
      const b = p.body;
      if (!b.isAwake()) continue;
      const v = b.getLinearVelocity();
      if (Math.hypot(v.x, v.y) > B.settleLinear || Math.abs(b.getAngularVelocity()) > B.settleAngular) return false;
    }
    return true;
  }

  totals() {
    const t = { red: 0, blue: 0, yellow: 0 };
    for (const p of this.pieces.values()) t[p.color] += p.units;
    return t;
  }

  // ---------------------------------------------------- snapshot / clone --
  snapshot() {
    return {
      layout: this.layout(),
      pieces: [...this.pieces.values()].map(p => {
        const b = p.body, pos = b.getPosition(), v = b.getLinearVelocity();
        return { id: p.id, color: p.color, worldPts: this.worldPts(p), vx: v.x, vy: v.y, w: b.getAngularVelocity(), awake: b.isAwake() };
      }),
    };
  }
  static fromSnapshot(snap) {
    const s = new BoardSim(snap.layout);
    for (const p of snap.pieces) {
      const np = s.addPiece(p.color, p.worldPts, { x: p.vx, y: p.vy }, p.w, p.id);
      if (np && !p.awake) np.body.setAwake(false);
    }
    return s;
  }

  // ------------------------------------------------------- generation -----
  generate(rng = Math.random) {
    const target = CONFIG.board.totalMaterialTarget;
    let best = null;
    for (let attempt = 0; attempt < 14; attempt++) {
      const plan = makePlan(rng, this.W);
      const total = plan.pieces.reduce((s, p) => s + Math.abs(polyArea(p.pts)) * CONFIG.resources.unitsPerArea, 0);
      const score = total < target[0] ? target[0] - total : total > target[1] ? total - target[1] : 0;
      // stability test
      const test = new BoardSim(plan.statics);
      plan.pieces.forEach((p, i) => test.addPiece('red', p.pts, undefined, 0, i));
      let lost = 0;
      for (let i = 0; i < 90; i++) lost += test.step(1 / 30).length;
      let moved = 0;
      for (const [i, tp] of test.pieces) { const c = polyCentroid(plan.pieces[i].pts); const q = tp.body.getPosition(); moved = Math.max(moved, Math.hypot(c.x - q.x, c.y - q.y)); }
      const s2 = score + lost * 100 + (moved > 0.35 ? 50 : 0);
      if (!best || s2 < best.s) best = { s: s2, plan, settled: test };
      if (s2 === 0) break;
    }
    // Build from the settled positions of the test so the board starts at rest
    for (const s of best.plan.statics) this.addStatic(s);
    const settled = best.settled;
    const list = [...settled.pieces.values()].map(p => ({ pts: settled.worldPts(p), area: p.area }));
    assignColors(list, rng);
    for (const it of list) { const p = this.addPiece(it.color, it.pts); if (p) p.body.setAwake(false); }
    return this;
  }
}

function rot(p, a) { const c = Math.cos(a), s = Math.sin(a); return { x: p.x * c - p.y * s, y: p.x * s + p.y * c }; }
const tr = (pts, x, y, a = 0) => pts.map(p => { const r = rot(p, a); return { x: r.x + x, y: r.y + y }; });

function assignColors(list, rng) {
  const order = list.map((_, i) => i).sort((a, b) => list[b].area - list[a].area);
  const sum = { red: 0, blue: 0, yellow: 0 };
  // slightly favour blue/yellow volume since their caps are higher
  const weight = { red: 0.9, blue: 1.05, yellow: 1.05 };
  for (const i of order) {
    const sorted = COLORS.slice().sort((a, b) => sum[a] / weight[a] - sum[b] / weight[b]);
    const pick = rng() < 0.25 ? sorted[1] : sorted[0];
    list[i].color = pick; sum[pick] += list[i].area;
  }
}

// ---------------------------------------------------------------- layout --
function makePlan(rng, W) {
  const R = (a, b) => a + rng() * (b - a);
  const pick = (arr) => arr[Math.floor(rng() * arr.length)];
  const statics = [], pieces = [];
  const PEG = 0.17;

  const shapeFor = (w, h) => {
    const k = pick(['rect', 'rect', 'hexbar', 'trap']);
    if (k === 'rect') return rectPoly(w, h);
    if (k === 'hexbar') { const c = h * 0.5; return [{ x: -w / 2 + c, y: -h / 2 }, { x: w / 2 - c, y: -h / 2 }, { x: w / 2, y: 0 }, { x: w / 2 - c, y: h / 2 }, { x: -w / 2 + c, y: h / 2 }, { x: -w / 2, y: 0 }]; }
    const t = h * 0.45; return [{ x: -w / 2, y: -h / 2 }, { x: w / 2, y: -h / 2 }, { x: w / 2 - t, y: h / 2 }, { x: -w / 2 + t, y: h / 2 }];
  };
  const topper = (x, y) => {
    const k = pick(['box', 'round', 'round', 'tri', 'hex']);
    if (k === 'box') { const s = R(0.5, 0.72); pieces.push({ pts: tr(rectPoly(s, s), x, y + s / 2) }); }
    else if (k === 'round') { const r = R(0.32, 0.46); pieces.push({ pts: tr(regularPoly(10, r, Math.PI / 10), x, y + r * 0.96) }); }
    else if (k === 'hex') { const r = R(0.34, 0.46); pieces.push({ pts: tr(regularPoly(6, r, 0), x, y + r * 0.87) }); }
    else { const s = R(0.7, 0.92); pieces.push({ pts: tr([{ x: -s / 2, y: 0 }, { x: s / 2, y: 0 }, { x: 0, y: s * 0.8 }], x, y) }); }
  };
  const bridge = (cx, y, gap, mid = false) => {
    statics.push({ kind: 'circle', x: cx - gap / 2, y, r: PEG });
    statics.push({ kind: 'circle', x: cx + gap / 2, y, r: PEG });
    if (mid) statics.push({ kind: 'circle', x: cx, y, r: PEG });
    const w = gap + R(0.5, 0.75), h = R(0.45, 0.68);
    const top = y + PEG + h / 2 + 0.01;
    pieces.push({ pts: tr(shapeFor(w, h), cx, top) });
    // stack fruit on top: one or two toppers
    const sideA = rng() < 0.5 ? -1 : 1;
    if (rng() < 0.7) topper(cx + sideA * gap * R(0.22, 0.32), top + h / 2 + 0.01);
    if (gap > 2.4 && rng() < 0.6) topper(cx - sideA * gap * R(0.22, 0.32), top + h / 2 + 0.01);
  };
  const gem = (cx, y) => {
    const r = R(0.6, 0.76), n = pick([6, 8, 10, 10]);
    const gap = r * R(1.5, 1.7);
    statics.push({ kind: 'circle', x: cx - gap / 2, y, r: PEG });
    statics.push({ kind: 'circle', x: cx + gap / 2, y, r: PEG });
    const yc = y + Math.sqrt(Math.max(0.01, (r * Math.cos(Math.PI / n) + PEG) ** 2 - (gap / 2) ** 2)) + 0.02;
    pieces.push({ pts: tr(regularPoly(n, r, Math.PI / n), cx, yc) });
  };
  const shelf = (left, y) => {
    const L = R(1.7, 2.3), th = 0.24;
    const x = left ? L / 2 : W - L / 2;
    statics.push({ kind: 'box', x, y, w: L, h: th, wood: true });
    const bw = R(1.8, 2.4), bh = R(0.5, 0.72);
    const edge = left ? L : W - L;
    const inset = R(0.2, 0.32); // centre of mass just inside the shelf edge → overhang
    const cx = left ? edge - inset : edge + inset;
    pieces.push({ pts: tr(rectPoly(bw, bh), cx, y + th / 2 + bh / 2 + 0.01) });
    if (rng() < 0.7) topper(cx + (left ? -bw * 0.28 : bw * 0.28), y + th / 2 + bh + 0.02);
  };
  const deflector = (x, y, ang) => statics.push({ kind: 'box', x, y, w: R(1.3, 1.8), h: 0.2, angle: ang, wood: true });

  // four tiers for a busy, layered board
  const tiers = [R(10.0, 10.3), R(7.9, 8.2), R(5.8, 6.1), R(3.7, 4.0)];
  const patterns = ['twoBridges', 'wideBridge', 'shelfBridge', 'gemPair', 'shelvesGem', 'bridgeGem', 'threeGems'];
  let used = [];
  for (const y of tiers) {
    let p = pick(patterns); let guard = 0;
    while (used.includes(p) && guard++ < 8) p = pick(patterns);
    used.push(p);
    const flip = rng() < 0.5;
    if (p === 'twoBridges') { bridge(R(2.3, 2.7), y, R(1.5, 2.1)); bridge(R(7.3, 7.7), y, R(1.5, 2.1)); }
    else if (p === 'wideBridge') { bridge(5 + R(-0.4, 0.4), y, R(3.2, 4.2), rng() < 0.5); }
    else if (p === 'shelfBridge') { shelf(flip, y); bridge(flip ? R(6.6, 7.2) : R(2.8, 3.4), y + R(-0.15, 0.15), R(1.6, 2.2)); }
    else if (p === 'gemPair') { gem(R(2.4, 2.9), y); gem(R(7.1, 7.6), y); }
    else if (p === 'shelvesGem') { shelf(true, y); shelf(false, y); gem(5, y + R(-0.2, 0.2)); }
    else if (p === 'threeGems') { gem(R(1.7, 2.0), y); gem(5 + R(-0.2, 0.2), y); gem(R(8.0, 8.3), y); }
    else { bridge(flip ? R(2.6, 3.2) : R(6.8, 7.4), y, R(1.6, 2.3)); gem(flip ? R(7.2, 7.7) : R(2.3, 2.8), y); }
  }
  // a few pinball pegs above the grinder
  if (rng() < 0.6) for (let i = 0; i < 2; i++) statics.push({ kind: 'circle', x: 3.3 + i * 3.4 + R(-0.3, 0.3), y: R(2.2, 2.6), r: 0.2 });
  return { statics, pieces };
}
