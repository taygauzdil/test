// SLASH ARMY — shared physics slicing board (same system as Slash Arena, extended to 4 colours).
// BoardSim: real 2D rigid-body physics (planck.js / Box2D), polygon slicing that creates new bodies,
// cut halves briefly pass through each other so they fall instead of jamming, ONE grinder sensor
// fed by a funnel, stability-tested board generation, and snapshot/clone for bot look-ahead.
// Board (extends BoardSim): 2D canvas rendering in the juicy-fruit style (flesh/peel/juice, stains,
// shrink-into-grinder animation, spinning gears).
(function (root) {
  const G = typeof globalThis !== 'undefined' ? globalThis : root;
  const pl = root.planck || G.planck;
  const CONFIG = root.CONFIG || G.CONFIG;
  const COLORS = CONFIG.colorOrder;
  let NEXT_ID = 1;

  // ------------------------------------------------------------------ geometry
  // Points may carry `c: true`: the edge from this vertex to the next is a CUT edge (flesh), else peel.
  function polyArea(pts) { let a = 0; for (let i = 0, n = pts.length; i < n; i++) { const p = pts[i], q = pts[(i + 1) % n]; a += p.x * q.y - q.x * p.y; } return a / 2; }
  function polyCentroid(pts) {
    let cx = 0, cy = 0, a = 0;
    for (let i = 0, n = pts.length; i < n; i++) { const p = pts[i], q = pts[(i + 1) % n], c = p.x * q.y - q.x * p.y; a += c; cx += (p.x + q.x) * c; cy += (p.y + q.y) * c; }
    a *= 0.5;
    if (Math.abs(a) < 1e-9) { let sx = 0, sy = 0; for (const p of pts) { sx += p.x; sy += p.y; } return { x: sx / pts.length, y: sy / pts.length }; }
    return { x: cx / (6 * a), y: cy / (6 * a) };
  }
  function ensureCCW(pts) {
    if (polyArea(pts) >= 0) return pts;
    const n = pts.length;
    return pts.map((_, k) => ({ x: pts[n - 1 - k].x, y: pts[n - 1 - k].y, c: pts[(2 * n - 2 - k) % n].c }));
  }
  function splitPolygon(pts, a, b) {
    const dx = b.x - a.x, dy = b.y - a.y, side = (p) => dx * (p.y - a.y) - dy * (p.x - a.x);
    const L = [], R = [], n = pts.length;
    for (let i = 0; i < n; i++) {
      const p = pts[i], q = pts[(i + 1) % n], sp = side(p), sq = side(q);
      if (sp > 0) L.push({ x: p.x, y: p.y, c: p.c });
      else if (sp < 0) R.push({ x: p.x, y: p.y, c: p.c });
      else { L.push({ x: p.x, y: p.y, c: sq < 0 ? true : p.c }); R.push({ x: p.x, y: p.y, c: sq > 0 ? true : p.c }); }
      if ((sp > 0 && sq < 0) || (sp < 0 && sq > 0)) {
        const t = sp / (sp - sq), mx = p.x + (q.x - p.x) * t, my = p.y + (q.y - p.y) * t;
        if (sp > 0) { L.push({ x: mx, y: my, c: true }); R.push({ x: mx, y: my, c: p.c }); }
        else { L.push({ x: mx, y: my, c: p.c }); R.push({ x: mx, y: my, c: true }); }
      }
    }
    return [L, R];
  }
  function segIntersect(p1, p2, p3, p4) {
    const d = (p2.x - p1.x) * (p4.y - p3.y) - (p2.y - p1.y) * (p4.x - p3.x);
    if (Math.abs(d) < 1e-12) return false;
    const t = ((p3.x - p1.x) * (p4.y - p3.y) - (p3.y - p1.y) * (p4.x - p3.x)) / d;
    const u = ((p3.x - p1.x) * (p2.y - p1.y) - (p3.y - p1.y) * (p2.x - p1.x)) / d;
    return t >= 0 && t <= 1 && u >= 0 && u <= 1;
  }
  function segmentCrossings(pts, a, b) { let c = 0; for (let i = 0, n = pts.length; i < n; i++) if (segIntersect(a, b, pts[i], pts[(i + 1) % n])) c++; return c; }
  function pointInPoly(pts, p) {
    let inside = false;
    for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) { const a = pts[i], b = pts[j]; if ((a.y > p.y) !== (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside; }
    return inside;
  }
  function simplify(pts, maxVerts) {
    maxVerts = maxVerts || 12;
    let out = [];
    for (const p0 of pts) { const p = { x: p0.x, y: p0.y, c: p0.c }, last = out[out.length - 1]; if (!last || Math.hypot(p.x - last.x, p.y - last.y) > 0.02) out.push(p); else last.c = last.c || p.c; }
    if (out.length > 1) { const f = out[0], l = out[out.length - 1]; if (Math.hypot(f.x - l.x, f.y - l.y) <= 0.02) { out.pop(); out[out.length - 1].c = out[out.length - 1].c || l.c; } }
    const tri = (a, b, c) => Math.abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / 2;
    let changed = true;
    while (out.length > 3 && changed) {
      changed = false;
      let best = -1, bestA = Infinity;
      for (let i = 0; i < out.length; i++) { const ar = tri(out[(i - 1 + out.length) % out.length], out[i], out[(i + 1) % out.length]); if (ar < bestA) { bestA = ar; best = i; } }
      if (bestA < 0.0015 || out.length > maxVerts) { const prev = out[(best - 1 + out.length) % out.length]; prev.c = prev.c || out[best].c; out.splice(best, 1); changed = true; }
    }
    return out;
  }
  function regularPoly(n, r, rot) { const out = []; for (let i = 0; i < n; i++) { const a = (rot || 0) + (i / n) * Math.PI * 2; out.push({ x: Math.cos(a) * r, y: Math.sin(a) * r }); } return out; }
  function rectPoly(w, h) { return [{ x: -w / 2, y: -h / 2 }, { x: w / 2, y: -h / 2 }, { x: w / 2, y: h / 2 }, { x: -w / 2, y: h / 2 }]; }
  function rot(p, a) { const c = Math.cos(a), s = Math.sin(a); return { x: p.x * c - p.y * s, y: p.x * s + p.y * c }; }
  const tr = (pts, x, y, a) => pts.map((p) => { const r = rot(p, a || 0); return { x: r.x + x, y: r.y + y }; });

  // ================================================================== physics
  class BoardSim {
    constructor(layout) {
      this.W = CONFIG.board.width; this.H = CONFIG.board.height;
      this.grinderRect = { x0: 0.9, x1: this.W - 0.9, y0: -0.4, y1: 0.75 };
      this.grinderTop = this.grinderRect.y1;
      this._reset();
      if (layout) for (const s of layout) this.addStatic(s);
    }

    // fresh physics world with the fixed frame (walls, funnel, grinder sensor)
    _reset() {
      this.world = new pl.World({ gravity: pl.Vec2(0, CONFIG.board.gravity) });
      this.pieces = [];             // live pieces (array, insertion ordered)
      this.byId = new Map();
      this.statics = [];
      this.pendingGrind = new Set();
      this.time = 0; this.cutCounter = 0;
      this.world.on('begin-contact', (c) => this._onContact(c));
      // fresh halves of the same cut pass through each other briefly so they don't jam into an arch
      this.world.on('pre-solve', (c) => {
        const pa = c.getFixtureA().getBody().getUserData(), pb = c.getFixtureB().getBody().getUserData();
        if (pa && pb && pa.cutGroup && pa.cutGroup === pb.cutGroup && this.time < pa.cutUntil) c.setEnabled(false);
      });
      this._buildFrame();
    }

    _buildFrame() {
      const W = this.W, H = this.H;
      this._static({ kind: 'box', x: -0.25, y: H / 2, w: 0.5, h: H + 2, frame: true });
      this._static({ kind: 'box', x: W + 0.25, y: H / 2, w: 0.5, h: H + 2, frame: true });
      this._static({ kind: 'box', x: W / 2, y: H + 0.6, w: W + 1, h: 0.5, frame: true });
      this._static({ kind: 'poly', pts: [{ x: 0, y: 0.6 }, { x: 0.95, y: 0.6 }, { x: 0, y: 2.0 }], frame: true, funnel: true });
      this._static({ kind: 'poly', pts: [{ x: W, y: 0.6 }, { x: W, y: 2.0 }, { x: W - 0.95, y: 0.6 }], frame: true, funnel: true });
      this._static({ kind: 'box', x: W / 2, y: -1.0, w: W, h: 0.5, frame: true });
      const g = this.grinderRect;
      const gb = this.world.createBody({ type: 'static' });
      gb.createFixture({ shape: pl.Polygon([pl.Vec2(g.x0, g.y0), pl.Vec2(g.x1, g.y0), pl.Vec2(g.x1, g.y1), pl.Vec2(g.x0, g.y1)]), isSensor: true, userData: { grinder: true } });
    }

    _static(s) {
      const body = this.world.createBody({ type: 'static' });
      const fx = { friction: 0.6, restitution: 0.05, userData: { static: true } };
      if (s.kind === 'box') {
        const pts = rectPoly(s.w, s.h).map((p) => rot(p, s.angle || 0));
        body.setPosition(pl.Vec2(s.x, s.y));
        body.createFixture(Object.assign({ shape: pl.Polygon(pts.map((p) => pl.Vec2(p.x, p.y))) }, fx));
      } else if (s.kind === 'circle') {
        body.setPosition(pl.Vec2(s.x, s.y));
        body.createFixture(Object.assign({ shape: pl.Circle(s.r) }, fx));
      } else if (s.kind === 'poly') {
        body.createFixture(Object.assign({ shape: pl.Polygon(s.pts.map((p) => pl.Vec2(p.x, p.y))) }, fx));
      }
      this.statics.push(s);
      return body;
    }
    addStatic(s) { if (!s.frame) this._static(s); }
    layout() { return this.statics.filter((s) => !s.frame); }

    // worldPts: polygon in world coordinates. material: explicit value (keeps totals exact across cuts)
    addPiece(color, worldPts, vel, angVel, id, material) {
      let pts = simplify(ensureCCW(worldPts), 12);
      if (pts.length < 3) return null;
      const area = polyArea(pts);
      if (area < 1e-4) return null;
      const c = polyCentroid(pts);
      const local = pts.map((p) => ({ x: p.x - c.x, y: p.y - c.y, c: p.c }));
      const body = this.world.createBody({ type: 'dynamic', position: pl.Vec2(c.x, c.y), angularDamping: 0.15, linearDamping: 0.02 });
      try {
        body.createFixture({ shape: pl.Polygon(local.map((p) => pl.Vec2(p.x, p.y))), density: 1, friction: 0.5, restitution: 0.12 });
      } catch (e) { this.world.destroyBody(body); return null; }
      if (vel) body.setLinearVelocity(pl.Vec2(vel.x, vel.y));
      body.setAngularVelocity(angVel || 0);
      const piece = { id: id != null ? id : NEXT_ID++, color, local, area, material: material != null ? material : area * CONFIG.board.materialPerArea, body };
      body.setUserData(piece);
      this.pieces.push(piece); this.byId.set(piece.id, piece);
      return piece;
    }

    worldPts(piece) {
      const b = piece.body, p = b.getPosition(), a = b.getAngle(), c = Math.cos(a), s = Math.sin(a);
      return piece.local.map((v) => ({ x: p.x + v.x * c - v.y * s, y: p.y + v.x * s + v.y * c, c: v.c }));
    }
    worldVerts(piece) { return this.worldPts(piece); }

    removePiece(piece) {
      if (!this.byId.has(piece.id)) return;
      this.byId.delete(piece.id);
      this.pieces.splice(this.pieces.indexOf(piece), 1);
      this.world.destroyBody(piece.body);
    }

    // Cut every piece that segment a→b fully crosses.
    slice(a, b, filter) {
      const B = CONFIG.board;
      const result = { cut: [], created: [], removed: [], cutInfo: [], pieces: [], cuts: 0 };
      const dx = b.x - a.x, dy = b.y - a.y, len = Math.hypot(dx, dy);
      if (len < 1e-3) return result;
      const nrm = { x: -dy / len, y: dx / len };
      const group = ++this.cutCounter;
      for (const piece of this.pieces.slice()) {
        if (filter && !filter(piece)) continue;
        const wp = this.worldPts(piece);
        if (segmentCrossings(wp, a, b) < 2) continue;
        const [L, R] = splitPolygon(wp, a, b);
        if (L.length < 3 || R.length < 3) continue;
        const aL = polyArea(ensureCCW(L)), aR = polyArea(ensureCCW(R));
        if (aL < B.minPieceArea || aR < B.minPieceArea) continue;
        const body = piece.body, w = body.getAngularVelocity(), th = body.getAngle(), cp = body.getPosition().clone();
        const mL = piece.material * aL / (aL + aR); // material is preserved exactly
        const make = (pts, dir, mat) => {
          const c = polyCentroid(pts);
          const v = body.getLinearVelocityFromWorldPoint(pl.Vec2(c.x, c.y));
          const np = this.addPiece(piece.color, pts, { x: v.x, y: v.y }, w, null, mat);
          if (np) {
            np.cutGroup = group; np.cutUntil = this.time + B.cutPassThrough;
            if (piece.uvAngle !== undefined) { // keep the printed fruit texture continuous across cuts
              const ang = piece.uvAngle - th, ca = Math.cos(ang), sa = Math.sin(ang);
              const cn = np.body.getPosition(), ddx = cn.x - cp.x, ddy = cn.y - cp.y;
              np.uvAngle = ang; np.uvOff = { x: ddx * ca - ddy * sa + piece.uvOff.x, y: ddx * sa + ddy * ca + piece.uvOff.y };
            }
            np.fresh = 1;
            const imp = B.slicingImpulse * np.body.getMass();
            np.body.applyLinearImpulse(pl.Vec2(nrm.x * imp * dir, nrm.y * imp * dir), np.body.getWorldCenter(), true);
            result.created.push(np);
          }
          return np;
        };
        result.cutInfo.push({ color: piece.color, pts: wp, area: piece.area });
        this.removePiece(piece);
        result.removed.push(piece);
        make(L, 1, mL); make(R, -1, piece.material - mL);
        result.cut.push(piece);
      }
      if (result.cut.length) for (const p of this.pieces) p.body.setAwake(true);
      result.cuts = result.cut.length; result.pieces = result.created;
      return result;
    }

    countCuts(a, b) { let n = 0; for (const p of this.pieces) if (segmentCrossings(this.worldPts(p), a, b) >= 2) n++; return n; }

    _onContact(c) {
      const fa = c.getFixtureA(), fb = c.getFixtureB(), ua = fa.getUserData(), ub = fb.getUserData();
      let other = null;
      if (ua && ua.grinder) other = fb; else if (ub && ub.grinder) other = fa;
      if (!other) return;
      const piece = other.getBody().getUserData();
      if (piece && piece.material !== undefined) this.pendingGrind.add(piece);
    }

    // one physics step; returns grinder events
    step(dt) {
      this.world.step(dt, 8, 3);
      this.time += dt;
      const out = [];
      if (this.pendingGrind.size) {
        for (const piece of this.pendingGrind) {
          if (!this.byId.has(piece.id)) continue; // never collected twice
          const pos = piece.body.getPosition();
          out.push({ piece, color: piece.color, material: piece.material, x: pos.x, y: pos.y, angle: piece.body.getAngle(), worldPts: this.worldPts(piece) });
          this.removePiece(piece);
        }
        this.pendingGrind.clear();
      }
      return out;
    }

    isSettledPhysics() {
      const B = CONFIG.board;
      for (const p of this.pieces) {
        const b = p.body;
        if (!b.isAwake()) continue;
        const v = b.getLinearVelocity();
        if (Math.hypot(v.x, v.y) > B.settleLinear || Math.abs(b.getAngularVelocity()) > B.settleAngular) return false;
      }
      return true;
    }

    hasSliceable() { for (const p of this.pieces) if (p.area > CONFIG.board.minPieceArea * 2.2) return true; return false; }

    snapshot() {
      return {
        layout: this.layout(),
        pieces: this.pieces.map((p) => { const b = p.body, v = b.getLinearVelocity(); return { id: p.id, color: p.color, worldPts: this.worldPts(p), vx: v.x, vy: v.y, w: b.getAngularVelocity(), awake: b.isAwake(), material: p.material }; }),
      };
    }
    static fromSnapshot(snap) {
      const s = new BoardSim(snap.layout);
      for (const p of snap.pieces) {
        const np = s.addPiece(p.color, p.worldPts, { x: p.vx, y: p.vy }, p.w, p.id, p.material);
        if (np && !p.awake) np.body.setAwake(false);
      }
      return s;
    }

    // stability-tested generation: tries several plans, keeps one in the material target that doesn't move
    generate(roundIdx, rng) {
      rng = rng || Math.random;
      const B = CONFIG.board;
      const target = B.totalMaterialTarget;
      let best = null;
      for (let attempt = 0; attempt < 14; attempt++) {
        const plan = makePlan(rng, this.W);
        const total = plan.pieces.reduce((s, p) => s + Math.abs(polyArea(p.pts)) * B.materialPerArea, 0);
        const score = total < target[0] ? target[0] - total : total > target[1] ? total - target[1] : 0;
        const test = new BoardSim(plan.statics);
        plan.pieces.forEach((p, i) => test.addPiece('red', p.pts, null, 0, i));
        let lost = 0;
        for (let i = 0; i < 90; i++) lost += test.step(1 / 30).length;
        let moved = 0;
        for (const tp of test.pieces) { const c = polyCentroid(plan.pieces[tp.id].pts), q = tp.body.getPosition(); moved = Math.max(moved, Math.hypot(c.x - q.x, c.y - q.y)); }
        const s2 = score + lost * 100 + (moved > 0.35 ? 50 : 0);
        if (!best || s2 < best.s) best = { s: s2, plan, settled: test };
        if (s2 === 0) break;
      }
      for (const s of best.plan.statics) this.addStatic(s);
      const settled = best.settled;
      const list = settled.pieces.map((p) => ({ pts: settled.worldPts(p), area: p.area }));
      assignColors(list, rng);
      for (const it of list) { const p = this.addPiece(it.color, it.pts); if (p) p.body.setAwake(false); }
      this.totalMaterial = this.pieces.reduce((s, p) => s + p.material, 0);
      return this;
    }
  }

  function assignColors(list, rng) {
    const order = list.map((_, i) => i).sort((a, b) => list[b].area - list[a].area);
    const sum = {}; for (const c of COLORS) sum[c] = 0;
    const weight = CONFIG.board.colorWeights;
    for (const i of order) {
      const sorted = COLORS.slice().sort((a, b) => sum[a] / weight[a] - sum[b] / weight[b]);
      const pick = rng() < 0.25 ? sorted[1] : sorted[0];
      list[i].color = pick; sum[pick] += list[i].area;
    }
  }

  // ---------------------------------------------------------------- layout (Slash Arena patterns)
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
    const bridge = (cx, y, gap, mid) => {
      statics.push({ kind: 'circle', x: cx - gap / 2, y, r: PEG });
      statics.push({ kind: 'circle', x: cx + gap / 2, y, r: PEG });
      if (mid) statics.push({ kind: 'circle', x: cx, y, r: PEG });
      const w = gap + R(0.5, 0.75), h = R(0.45, 0.68);
      const top = y + PEG + h / 2 + 0.01;
      pieces.push({ pts: tr(shapeFor(w, h), cx, top) });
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
    const tiers = [R(9.45, 9.7), R(7.5, 7.75), R(5.55, 5.8), R(3.6, 3.85)];
    const patterns = ['twoBridges', 'wideBridge', 'shelfBridge', 'gemPair', 'shelvesGem', 'bridgeGem', 'threeGems'];
    const used = [];
    for (const y of tiers) {
      let p = pick(patterns), guard = 0;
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
    if (rng() < 0.6) for (let i = 0; i < 2; i++) statics.push({ kind: 'circle', x: 3.3 + i * 3.4 + R(-0.3, 0.3), y: R(2.2, 2.6), r: 0.2 });
    return { statics, pieces };
  }

  // ================================================================== rendering (2D canvas, fruit style)
  // Fruit theme per colour. Flesh is what a cut exposes; the peel only lines original edges.
  const FRUIT = {
    red:    { flesh: '#ff4b5c', fleshLight: '#ff8a95', seed: '#2a1418', peel: '#2f9e44', pith: '#eaf8d6', juice: '#ff3048' }, // watermelon
    blue:   { flesh: '#5aa6ff', fleshLight: '#a9d2ff', seed: '#183580', peel: '#1d3a8f', pith: '#b9dcff', juice: '#3f8cff' }, // frost-berry
    purple: { flesh: '#b768ff', fleshLight: '#dcb6ff', seed: '#3b1060', peel: '#4a1580', pith: '#efdcff', juice: '#a24cff' }, // plum
    yellow: { flesh: '#ffd84a', fleshLight: '#fff0a8', seed: '#fff7d6', peel: '#f2a100', pith: '#fff6cf', juice: '#ffcc1a' }, // lemon
  };
  const UV_TILE = 0.95; // metres covered by one texture tile

  function fleshCanvas(color) {
    const F = FRUIT[color];
    const c = document.createElement('canvas'); c.width = c.height = 128;
    const g = c.getContext('2d');
    g.fillStyle = F.flesh; g.fillRect(0, 0, 128, 128);
    for (let i = 0; i < 45; i++) {
      g.fillStyle = Math.random() < 0.5 ? 'rgba(255,255,255,0.10)' : 'rgba(0,0,0,0.05)';
      const x = Math.random() * 128, y = Math.random() * 128, r = 4 + Math.random() * 11;
      g.beginPath(); g.ellipse(x, y, r, r * 0.7, Math.random() * 3, 0, 7); g.fill();
    }
    if (color === 'yellow') { g.strokeStyle = 'rgba(255,255,255,0.35)'; g.lineWidth = 2; for (let i = 0; i < 6; i++) { g.beginPath(); g.moveTo(64, 64); g.lineTo(64 + Math.cos(i / 6 * 6.283) * 100, 64 + Math.sin(i / 6 * 6.283) * 100); g.stroke(); } }
    const seeds = []; for (let i = 0; i < 6; i++) seeds.push([Math.random() * 128, Math.random() * 128, Math.random() * 3]);
    for (const [x, y, a] of seeds) for (const ox of [-128, 0, 128]) for (const oy of [-128, 0, 128]) {
      g.save(); g.translate(x + ox, y + oy); g.rotate(a); g.scale(1.15, 1.15); g.fillStyle = F.seed;
      if (color === 'red') { g.beginPath(); g.ellipse(0, 0, 8, 14, 0, 0, 7); g.fill(); g.fillStyle = 'rgba(255,255,255,0.4)'; g.beginPath(); g.ellipse(-2.5, -5, 2.5, 4.5, 0, 0, 7); g.fill(); }
      else if (color === 'blue') { g.beginPath(); g.arc(0, 0, 7, 0, 7); g.fill(); g.fillStyle = 'rgba(255,255,255,0.5)'; g.beginPath(); g.arc(-2, -2, 2.5, 0, 7); g.fill(); }
      else if (color === 'purple') { g.beginPath(); g.ellipse(0, 0, 6, 10, 0, 0, 7); g.fill(); g.fillStyle = 'rgba(255,255,255,0.35)'; g.beginPath(); g.arc(-1.5, -3, 2, 0, 7); g.fill(); }
      else { g.strokeStyle = '#e0a400'; g.lineWidth = 2; g.beginPath(); g.ellipse(0, 0, 6, 11, 0, 0, 7); g.fill(); g.stroke(); }
      g.restore();
    }
    return c;
  }

  class Board extends BoardSim {
    constructor(cfg) {
      super(null);
      this.cfg = cfg || CONFIG;
      this.onCollect = null; this.acc = 0; this.settleT = 0;
      this.grinding = []; this.stains = []; this.drops = [];
      this.gearSpin = 0; this.grindPulse = 0;
      this.patterns = null; this.totalMaterial = 0;
    }
    // new round: rebuild the physics world, then generate a fresh stable board
    generate(roundIdx, rng) {
      this._reset();
      BoardSim.prototype.generate.call(this, roundIdx, rng);
      this.grinding = []; this.stains = []; this.drops = []; this.settleT = 0; this.acc = 0;
      return this;
    }

    update(dt) {
      this.acc += Math.min(dt, 0.1);
      const h = this.cfg.board.fixedStep;
      let n = 0;
      while (this.acc >= h && n++ < 6) {
        this.acc -= h;
        for (const e of this.step(h)) this._grind(e);
      }
      if (this.isSettledPhysics() && this.grinding.length === 0) this.settleT += dt; else this.settleT = 0;
      // effects
      const gt = this.cfg.board.grindTime;
      for (const g of this.grinding) g.t += dt;
      this.grinding = this.grinding.filter((g) => g.t < gt);
      for (const s of this.stains) s.t += dt;
      this.stains = this.stains.filter((s) => s.t < s.life);
      for (const d of this.drops) { d.t += dt; d.x += d.vx * dt; d.y += d.vy * dt; d.vy -= 14 * dt; }
      this.drops = this.drops.filter((d) => d.t < d.life);
      for (const p of this.pieces) if (p.fresh) p.fresh = Math.max(0, p.fresh - dt * 5);
      this.grindPulse = Math.max(0, this.grindPulse - dt * 2.5);
      this.gearSpin += dt * (1.2 + this.grindPulse * 14);
    }
    isSettled() { return this.settleT >= this.cfg.board.settleHoldTime; }

    _grind(e) {
      this.grinding.push({ piece: e.piece, pts: e.worldPts, x: e.x, y: e.y, t: 0 });
      const F = FRUIT[e.color];
      for (let k = 0; k < 3; k++) this.stain(e.x + (Math.random() - 0.5) * 1.6, 1.0 + Math.random() * 1.2, F.juice, 0.1 + Math.random() * 0.22);
      const n = Math.min(30, 8 + Math.round(e.material / 4));
      for (let k = 0; k < n; k++) this.drop(e.x + (Math.random() - 0.5) * 0.6, 0.5, Math.PI / 2 + (Math.random() - 0.5) * 1.6, 3 + Math.random() * 4, F.juice, 0.07 + Math.random() * 0.1, 0.7);
      this.grindPulse = 1;
      if (this.onCollect) this.onCollect(e.piece, e.worldPts, e.x);
    }

    stain(x, y, color, r) {
      this.stains.push({ x, y, color, rx: r * (0.8 + Math.random() * 0.5), ry: r * (0.8 + Math.random() * 0.5), rot: Math.random() * 6, t: 0, life: 6 + Math.random() * 3 });
      if (this.stains.length > 70) this.stains.shift();
    }
    drop(x, y, ang, speed, color, size, life) { this.drops.push({ x, y, vx: Math.cos(ang) * speed, vy: Math.sin(ang) * speed, color, size, t: 0, life: life * (0.6 + Math.random() * 0.6) }); }

    // juice spray + sparks along the blade after a slice
    onSlice(res, a, b) {
      const dirx = b.x - a.x, diry = b.y - a.y, dl = Math.hypot(dirx, diry) || 1;
      const nAng = Math.atan2(dirx / dl, -diry / dl);
      for (let i = 0; i < 10; i++) { const t = Math.random(); this.drop(a.x + dirx * t, a.y + diry * t, Math.random() * 6.28, 1 + Math.random() * 2.5, '#ffffff', 0.05, 0.3); }
      for (const info of res.cutInfo) {
        const F = FRUIT[info.color], inside = [];
        for (let k = 0; k <= 24; k++) { const t = k / 24, p = { x: a.x + dirx * t, y: a.y + diry * t }; if (pointInPoly(info.pts, p)) inside.push(p); }
        if (!inside.length) continue;
        const amount = Math.min(40, 10 + info.area * 14);
        for (let k = 0; k < amount; k++) {
          const p = inside[Math.floor(Math.random() * inside.length)];
          const side = Math.random() < 0.5 ? 0 : Math.PI;
          this.drop(p.x, p.y, nAng + side + (Math.random() - 0.5) * 1.3, 3.5 + Math.random() * 3, F.juice, 0.05 + Math.random() * 0.06, 0.55);
        }
        for (let k = 0; k < 3 + Math.min(5, info.area * 3); k++) {
          const p = inside[Math.floor(Math.random() * inside.length)];
          this.stain(p.x + (Math.random() - 0.5) * 1.2, p.y + (Math.random() - 0.5) * 1.0, F.juice, 0.08 + Math.random() * 0.2);
        }
      }
    }

    _pattern(ctx, color) {
      if (!this.patterns) { this.patterns = {}; for (const c of COLORS) this.patterns[c] = ctx.createPattern(fleshCanvas(c), 'repeat'); }
      return this.patterns[color];
    }

    // draw one fruit piece. local pts (meters), body pos/angle, uv frame
    _drawPiece(ctx, cam, piece, pts, px, py, ang, scaleX, scaleY, alpha) {
      const S = cam.scale, F = FRUIT[piece.color];
      if (piece.uvAngle === undefined) { piece.uvAngle = Math.random() * 0.5 - 0.25; piece.uvOff = { x: Math.random() * 2, y: Math.random() * 2 }; }
      ctx.save();
      ctx.globalAlpha = alpha == null ? 1 : alpha;
      ctx.translate(cam.ox + px * S, cam.oy - py * S);
      ctx.scale(S, -S); ctx.rotate(ang);
      if (scaleX) ctx.scale(scaleX, scaleY);
      const path = () => { ctx.beginPath(); pts.forEach((p, i) => (i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y))); ctx.closePath(); };
      // outline
      path(); ctx.lineJoin = 'round'; ctx.strokeStyle = '#1a1426'; ctx.lineWidth = 0.11; ctx.stroke();
      // flesh (texture continuous across cuts)
      const pat = this._pattern(ctx, piece.color);
      if (pat && pat.setTransform && typeof DOMMatrix !== 'undefined') {
        pat.setTransform(new DOMMatrix().rotateSelf((-piece.uvAngle * 180) / Math.PI).translateSelf(-piece.uvOff.x, -piece.uvOff.y).scaleSelf(UV_TILE / 128));
        ctx.fillStyle = pat;
      } else ctx.fillStyle = F.flesh;
      path(); ctx.fill();
      // peel bands along original edges, juicy line along cut edges
      ctx.save(); path(); ctx.clip();
      const size = Math.sqrt(piece.area), tPeel = Math.min(0.1, size * 0.09), tPith = Math.min(0.07, size * 0.06);
      ctx.lineCap = 'round';
      for (let i = 0, n = pts.length; i < n; i++) {
        const p = pts[i], q = pts[(i + 1) % n];
        ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.lineTo(q.x, q.y);
        if (p.c) { ctx.strokeStyle = F.fleshLight; ctx.globalAlpha = (alpha == null ? 1 : alpha) * 0.75; ctx.lineWidth = Math.min(0.12, size * 0.1); ctx.stroke(); ctx.globalAlpha = alpha == null ? 1 : alpha; }
        else { ctx.strokeStyle = F.pith; ctx.lineWidth = (tPeel + tPith) * 2; ctx.stroke(); }
      }
      for (let i = 0, n = pts.length; i < n; i++) {
        const p = pts[i], q = pts[(i + 1) % n];
        if (p.c) continue;
        ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.lineTo(q.x, q.y); ctx.strokeStyle = F.peel; ctx.lineWidth = tPeel * 2; ctx.stroke();
      }
      // soft top highlight
      ctx.restore();
      ctx.restore();
    }

    render(ctx, cam) {
      const S = cam.scale, X = (x) => cam.ox + x * S, Y = (y) => cam.oy - y * S;
      const W = this.W, H = this.H;
      // board background (cream paper, like Slash Arena)
      ctx.fillStyle = '#f6efe2'; ctx.fillRect(X(0), Y(H + 0.35), W * S, (H + 0.35 - 0.6) * S + 2);
      ctx.fillStyle = '#eadfca';
      for (let y = 0.8; y < H + 0.3; y += 0.92) for (let x = 0.4; x < W; x += 0.77) { ctx.beginPath(); ctx.arc(X(x), Y(y), Math.max(1, S * 0.045), 0, 7); ctx.fill(); }
      // juice stains
      for (const s of this.stains) {
        const k = s.t / s.life;
        ctx.globalAlpha = 0.45 * (1 - k * k); ctx.fillStyle = s.color;
        ctx.beginPath(); ctx.ellipse(X(s.x), Y(s.y), s.rx * S, s.ry * S, s.rot, 0, 7); ctx.fill();
      }
      ctx.globalAlpha = 1;
      // wooden frame sides
      ctx.fillStyle = '#5b3a22'; ctx.fillRect(X(-0.36), Y(H + 0.6), 0.36 * S, (H + 2.2) * S); ctx.fillRect(X(W), Y(H + 0.6), 0.36 * S, (H + 2.2) * S);
      ctx.fillStyle = 'rgba(255,255,255,.12)'; ctx.fillRect(X(-0.3), Y(H + 0.6), 0.08 * S, (H + 2.2) * S); ctx.fillRect(X(W + 0.06), Y(H + 0.6), 0.08 * S, (H + 2.2) * S);
      // obstacles
      for (const s of this.statics) {
        if (s.kind === 'circle') {
          const g = ctx.createRadialGradient(X(s.x) - s.r * S * 0.35, Y(s.y) - s.r * S * 0.35, 1, X(s.x), Y(s.y), s.r * S);
          g.addColorStop(0, '#d9dfe8'); g.addColorStop(1, '#6f7b8e');
          ctx.fillStyle = g; ctx.beginPath(); ctx.arc(X(s.x), Y(s.y), s.r * S, 0, 7); ctx.fill();
          ctx.strokeStyle = '#3b4352'; ctx.lineWidth = 1.5; ctx.stroke();
          ctx.fillStyle = '#4b5364'; ctx.beginPath();
          for (let k = 0; k < 6; k++) { const a = (k / 6) * Math.PI * 2; ctx.lineTo(X(s.x) + Math.cos(a) * s.r * S * 0.45, Y(s.y) + Math.sin(a) * s.r * S * 0.45); }
          ctx.fill();
        } else if (s.kind === 'box' && !s.frame) {
          ctx.save(); ctx.translate(X(s.x), Y(s.y)); ctx.rotate(-(s.angle || 0));
          const w = s.w * S, h = s.h * S;
          ctx.fillStyle = '#7a4b24'; ctx.fillRect(-w / 2 - 1, -h / 2 - 1, w + 2, h + 2);
          const g = ctx.createLinearGradient(0, -h / 2, 0, h / 2); g.addColorStop(0, s.wood ? '#c98d52' : '#9aa5b6'); g.addColorStop(1, s.wood ? '#8f5a2c' : '#5f6a7c');
          ctx.fillStyle = g; ctx.fillRect(-w / 2, -h / 2, w, h);
          ctx.strokeStyle = 'rgba(90,50,20,.45)'; ctx.lineWidth = 1;
          ctx.beginPath(); ctx.moveTo(-w / 2 + 3, 0); ctx.lineTo(w / 2 - 3, 0); ctx.stroke();
          ctx.restore();
        } else if (s.kind === 'poly' && s.funnel) {
          ctx.beginPath(); s.pts.forEach((p, i) => (i ? ctx.lineTo(X(p.x), Y(p.y)) : ctx.moveTo(X(p.x), Y(p.y)))); ctx.closePath();
          ctx.fillStyle = '#8792a3'; ctx.fill(); ctx.strokeStyle = '#3b4352'; ctx.lineWidth = 1.5; ctx.stroke();
        }
      }
      // grinder housing + gears (behind grinding pieces' lower half)
      this._renderGrinder(ctx, cam);
      // pieces being ground: sink, shrink, shake
      const gt = this.cfg.board.grindTime;
      for (const g of this.grinding) {
        const k = g.t / gt, p = g.piece;
        const local = p.local;
        this._drawPiece(ctx, cam, p, local, g.x + Math.sin(g.t * 60) * 0.05, g.y - k * 1.2, p.body.getAngle() + g.t * 6, 1 - k * 0.7, 1 - k, 1 - k * 0.4);
      }
      // live pieces
      for (const p of this.pieces) {
        const pos = p.body.getPosition();
        const pop = p.fresh || 0;
        this._drawPiece(ctx, cam, p, p.local, pos.x, pos.y, p.body.getAngle(), pop ? 1 + 0.12 * pop : 0, pop ? 1 - 0.08 * pop : 0);
        if (p.area > 0.28) {
          const fs = Math.max(9, Math.min(14, S * 0.3));
          ctx.font = `900 ${fs}px system-ui,sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
          ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(0,0,0,.55)'; ctx.strokeText(Math.round(p.material), X(pos.x), Y(pos.y));
          ctx.fillStyle = '#fff'; ctx.fillText(Math.round(p.material), X(pos.x), Y(pos.y));
        }
      }
      // hazard lip over the grinder mouth
      const lipY = Y(this.grinderTop + 0.02), lipH = Math.max(5, 0.16 * S);
      ctx.save(); ctx.beginPath(); ctx.rect(X(0.85), lipY - lipH / 2, (W - 1.7) * S, lipH); ctx.clip();
      ctx.fillStyle = '#ffc928'; ctx.fillRect(X(0.85), lipY - lipH / 2, (W - 1.7) * S, lipH);
      ctx.fillStyle = '#222';
      for (let x = X(0.85) - 20; x < X(W - 0.85) + 20; x += 16) { ctx.beginPath(); ctx.moveTo(x, lipY + lipH / 2); ctx.lineTo(x + 8, lipY - lipH / 2); ctx.lineTo(x + 16, lipY - lipH / 2); ctx.lineTo(x + 8, lipY + lipH / 2); ctx.fill(); }
      ctx.restore();
      // juice droplets
      for (const d of this.drops) {
        ctx.globalAlpha = Math.max(0, 1 - d.t / d.life); ctx.fillStyle = d.color;
        ctx.beginPath(); ctx.arc(X(d.x), Y(d.y), Math.max(1, d.size * S), 0, 7); ctx.fill();
      }
      ctx.globalAlpha = 1;
    }

    _renderGrinder(ctx, cam) {
      const S = cam.scale, X = (x) => cam.ox + x * S, Y = (y) => cam.oy - y * S, W = this.W;
      const top = Y(this.grinderTop), bot = Y(-1.25);
      const shake = (Math.random() - 0.5) * this.grindPulse * 0.06 * S;
      const hg = ctx.createLinearGradient(0, top, 0, bot); hg.addColorStop(0, '#2d323d'); hg.addColorStop(1, '#4a5160');
      ctx.fillStyle = hg; ctx.fillRect(X(-0.36), top, (W + 0.72) * S, bot - top + 2);
      if (this.grindPulse > 0) { ctx.fillStyle = `rgba(255,220,120,${this.grindPulse * 0.25})`; ctx.fillRect(X(0.85), top, (W - 1.7) * S, bot - top); }
      const n = 7, r = 0.55 * S;
      for (let i = 0; i < n; i++) {
        const cx = X(0.95 + (i * (W - 1.9)) / (n - 1)), cy = Y(-0.05) + shake;
        ctx.save(); ctx.translate(cx, cy); ctx.rotate(this.gearSpin * (i % 2 ? 1 : -1));
        ctx.fillStyle = i % 2 ? '#9aa3b2' : '#6b7385'; ctx.strokeStyle = '#222833'; ctx.lineWidth = 1.2;
        ctx.beginPath();
        for (let k = 0; k < 16; k++) { const a = (k / 16) * Math.PI * 2, rr = k % 2 ? r * 0.82 : r * 1.12; ctx.lineTo(Math.cos(a) * rr, Math.sin(a) * rr); }
        ctx.closePath(); ctx.fill(); ctx.stroke();
        ctx.fillStyle = '#333a44'; ctx.beginPath(); ctx.arc(0, 0, r * 0.26, 0, 7); ctx.fill();
        ctx.restore();
      }
      ctx.fillStyle = 'rgba(255,255,255,.5)'; ctx.font = `900 ${Math.max(8, S * 0.2)}px system-ui,sans-serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'alphabetic';
      ctx.fillText('G R I N D E R', X(W / 2), bot - 3);
    }
  }

  root.BoardSim = BoardSim;
  root.Board = Board;
  root.FRUIT = FRUIT;
  root.BoardGeom = { area: polyArea, centroid: polyCentroid, splitPoly: splitPolygon, segCrossings: segmentCrossings, pointInPoly };
})(this);
