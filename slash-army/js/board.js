// SLASH ARMY — shared physics slicing board: generation, polygon slicing, grinder collection, rendering.
// World units are meters, y-up. Uses planck.js (Box2D port) for rigid body physics.
(function (root) {
  const G = typeof globalThis !== 'undefined' ? globalThis : root;
  const pl = root.planck || G.planck;
  const CONFIG = root.CONFIG || G.CONFIG;

  // ------------------------------------------------------------------ polygon helpers
  function area(vs) { let a = 0; for (let i = 0, n = vs.length; i < n; i++) { const p = vs[i], q = vs[(i + 1) % n]; a += p.x * q.y - q.x * p.y; } return a / 2; }
  function centroid(vs) {
    let a = 0, cx = 0, cy = 0;
    for (let i = 0, n = vs.length; i < n; i++) {
      const p = vs[i], q = vs[(i + 1) % n], c = p.x * q.y - q.x * p.y;
      a += c; cx += (p.x + q.x) * c; cy += (p.y + q.y) * c;
    }
    a /= 2; return { x: cx / (6 * a), y: cy / (6 * a) };
  }
  // keep polygon CCW, drop near-duplicate and collinear points, cap vertex count
  function clean(vs, maxV) {
    let out = [];
    for (const v of vs) { const l = out[out.length - 1]; if (!l || Math.hypot(v.x - l.x, v.y - l.y) > 0.02) out.push(v); }
    if (out.length > 1 && Math.hypot(out[0].x - out[out.length - 1].x, out[0].y - out[out.length - 1].y) <= 0.02) out.pop();
    if (area(out) < 0) out.reverse();
    const triA = (a, b, c) => Math.abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) / 2;
    let changed = true;
    while (out.length > 3 && changed) {
      changed = false;
      for (let i = 0; i < out.length; i++) {
        const a = out[(i - 1 + out.length) % out.length], b = out[i], c = out[(i + 1) % out.length];
        if (triA(a, b, c) < 0.0008) { out.splice(i, 1); changed = true; break; }
      }
    }
    while (out.length > maxV) {
      let bi = 0, ba = Infinity;
      for (let i = 0; i < out.length; i++) {
        const t = triA(out[(i - 1 + out.length) % out.length], out[i], out[(i + 1) % out.length]);
        if (t < ba) { ba = t; bi = i; }
      }
      out.splice(bi, 1);
    }
    return out;
  }
  // split convex polygon by infinite line through p with direction d -> [left, right]
  function splitPoly(vs, p, d) {
    const side = (v) => d.x * (v.y - p.y) - d.y * (v.x - p.x);
    const L = [], R = [];
    for (let i = 0, n = vs.length; i < n; i++) {
      const a = vs[i], b = vs[(i + 1) % n], sa = side(a), sb = side(b);
      if (sa >= 0) L.push(a); if (sa <= 0) R.push(a);
      if ((sa > 0 && sb < 0) || (sa < 0 && sb > 0)) {
        const t = sa / (sa - sb), q = { x: a.x + (b.x - a.x) * t, y: a.y + (b.y - a.y) * t };
        L.push(q); R.push(q);
      }
    }
    return [L, R];
  }
  // number of polygon edges crossed by segment AB
  function segCrossings(vs, A, B) {
    let n = 0;
    for (let i = 0; i < vs.length; i++) {
      const c = vs[i], d = vs[(i + 1) % vs.length];
      const r = { x: B.x - A.x, y: B.y - A.y }, s = { x: d.x - c.x, y: d.y - c.y };
      const den = r.x * s.y - r.y * s.x; if (Math.abs(den) < 1e-9) continue;
      const t = ((c.x - A.x) * s.y - (c.y - A.y) * s.x) / den, u = ((c.x - A.x) * r.y - (c.y - A.y) * r.x) / den;
      if (t >= 0 && t <= 1 && u >= 0 && u < 1) n++;
    }
    return n;
  }
  function regular(n, r, rot) { const o = []; for (let i = 0; i < n; i++) { const a = rot + (i / n) * Math.PI * 2; o.push({ x: Math.cos(a) * r, y: Math.sin(a) * r }); } return o; }

  // ------------------------------------------------------------------ Board
  class Board {
    constructor(cfg) {
      this.cfg = cfg || CONFIG;
      this.B = this.cfg.board;
      this.world = null; this.obstacles = []; this.pieces = []; this.nextId = 1;
      this.onCollect = null; this.acc = 0; this.quiet = 0; this.time = 0;
      this.grinderTop = this.B.grinderHeight;
      this.grinderSpin = 0; this.grinderShake = 0; this.grinderGlow = 0; this.grinderGlowColor = '#fff';
      this.totalMaterial = 0;
    }

    generate(roundIdx, rng) {
      rng = rng || Math.random;
      const B = this.B, W = B.width;
      this.world = new pl.World({ gravity: pl.Vec2(0, B.gravity) });
      this.obstacles = []; this.pieces = []; this.totalMaterial = 0;
      const ground = this.world.createBody();
      const addBox = (cx, cy, hw, hh, ang, kind) => {
        ground.createFixture({ shape: pl.Box(hw, hh, pl.Vec2(cx, cy), ang || 0), friction: B.obstacleFriction });
        const c = Math.cos(ang || 0), s = Math.sin(ang || 0);
        const pts = [[-hw, -hh], [hw, -hh], [hw, hh], [-hw, hh]].map(([x, y]) => ({ x: cx + x * c - y * s, y: cy + x * s + y * c }));
        this.obstacles.push({ kind: kind || 'box', verts: pts, cx, cy });
      };
      const addPeg = (cx, cy, r) => {
        ground.createFixture({ shape: pl.Circle(pl.Vec2(cx, cy), r), friction: B.obstacleFriction });
        this.obstacles.push({ kind: 'peg', cx, cy, r });
      };
      // side walls
      addBox(-0.3, B.height / 2 + 1, 0.3, B.height / 2 + 2, 0, 'wall');
      addBox(W + 0.3, B.height / 2 + 1, 0.3, B.height / 2 + 2, 0, 'wall');
      // grinder side lips funnel everything inward
      addBox(0.15, this.grinderTop + 0.35, 0.5, 0.09, -0.75, 'lip');
      addBox(W - 0.15, this.grinderTop + 0.35, 0.5, 0.09, 0.75, 'lip');

      const nObj = B.objectsPerRound[Math.min(roundIdx, B.objectsPerRound.length - 1)];
      // color bag (weighted, balanced)
      const bag = [];
      const cw = B.colorWeights, tot = this.cfg.colorOrder.reduce((s, c) => s + cw[c], 0);
      for (const c of this.cfg.colorOrder) for (let i = 0; i < Math.round((nObj * cw[c]) / tot); i++) bag.push(c);
      while (bag.length < nObj) bag.push(this.cfg.colorOrder[Math.floor(rng() * 4)]);
      for (let i = bag.length - 1; i > 0; i--) { const j = Math.floor(rng() * (i + 1)); [bag[i], bag[j]] = [bag[j], bag[i]]; }

      const tiers = B.tiers.slice();
      const slotsPerTier = [];
      let remaining = nObj;
      // decide supports per tier (2-3 slots), stacked objects fill the rest
      const alt = rng() < 0.5 ? 0 : 1; // alternate 2/3 slots so shelves don't sit directly above each other
      for (let t = 0; t < tiers.length; t++) slotsPerTier.push((t + alt) % 2 ? 3 : 2);
      const S = B.objectSize;
      const placements = [];
      tiers.forEach((ty, t) => {
        const n = slotsPerTier[t], slotW = (W - 0.6) / n;
        for (let i = 0; i < n; i++) {
          const cx = 0.3 + slotW * (i + 0.5) + (rng() - 0.5) * slotW * 0.18;
          const maxW = Math.min(S.max, slotW - 0.35);
          const ow = S.min + rng() * Math.max(0.05, maxW - S.min);
          const type = rng() < B.ledgeChance ? 'ledge' : 'pegs';
          if (type === 'ledge') {
            const lw = Math.max(0.36, ow * (B.ledgeWidth[0] + rng() * (B.ledgeWidth[1] - B.ledgeWidth[0])));
            const off = (rng() - 0.5) * lw * 0.3;
            addBox(cx + off, ty - 0.13, lw / 2, 0.13, 0, 'ledge');
          } else {
            const gap = ow * (0.5 + rng() * 0.2);
            addPeg(cx - gap / 2, ty - 0.18, 0.18); addPeg(cx + gap / 2, ty - 0.18, 0.18);
          }
          placements.push({ cx, ty, ow, type });
        }
      });
      // bumpers between tiers (deflect falling pieces, rarely hold them)
      for (let t = 0; t < tiers.length; t++) {
        const y = (t === 0 ? this.grinderTop + 0.95 : (tiers[t - 1] + tiers[t]) / 2 - 0.45);
        const k = 1 + Math.floor(rng() * 2);
        for (let i = 0; i < k; i++) addPeg(1.2 + rng() * (W - 2.4), y + (rng() - 0.5) * 0.4, 0.14 + rng() * 0.08);
      }

      // objects
      const shapes = ['box', 'gem', 'round', 'crystal', 'plank', 'box', 'gem'];
      let ci = 0;
      for (const p of placements) {
        if (remaining <= 0) break;
        let shape = shapes[Math.floor(rng() * shapes.length)];
        if (shape === 'plank' && p.type !== 'pegs') shape = 'box';
        const w = p.ow, h = shape === 'plank' ? 0.45 + rng() * 0.15 : Math.min(1.35, w * (0.5 + rng() * 0.35));
        const vs = this._shapeVerts(shape, w, h, rng);
        const base = p.ty + (p.type === 'pegs' ? 0.0 : 0) - Math.min(...vs.map((v) => v.y)) + 0.01;
        this._addPiece(vs, p.cx, base, 0, bag[ci++ % bag.length], null);
        remaining--;
        // occasional stack
        if (remaining > 0 && remaining > placements.length - placements.indexOf(p) - 1 && rng() < 0.75) {
          const sw = w * (0.45 + rng() * 0.2), sh = Math.min(0.8, sw * 0.7);
          const svs = this._shapeVerts(rng() < 0.5 ? 'box' : 'gem', sw, sh, rng);
          const topY = base + h / 2 + 0.02;
          const sbase = topY - Math.min(...svs.map((v) => v.y)) + 0.02;
          this._addPiece(svs, p.cx + (rng() - 0.5) * (w - sw) * 0.4, sbase, 0, bag[ci++ % bag.length], null);
          remaining--;
        }
      }
      // silent prewarm so the board starts settled; anything that falls is discarded (no owner)
      const save = this.onCollect; this.onCollect = null;
      for (let t = 0; t < B.prewarmSeconds / B.fixedStep; t++) this._fixedStep(true);
      this.onCollect = save;
      this.totalMaterial = this.pieces.reduce((s, p) => s + p.material, 0);
      this.quiet = 0;
    }

    _shapeVerts(shape, w, h, rng) {
      let vs;
      if (shape === 'box') vs = [{ x: -w / 2, y: -h / 2 }, { x: w / 2, y: -h / 2 }, { x: w / 2, y: h / 2 }, { x: -w / 2, y: h / 2 }];
      else if (shape === 'plank') vs = [{ x: -w / 2, y: -h / 2 }, { x: w / 2, y: -h / 2 }, { x: w / 2, y: h / 2 }, { x: -w / 2, y: h / 2 }];
      else if (shape === 'gem') { const n = rng() < 0.5 ? 6 : 8; vs = regular(n, 1, Math.PI / n - Math.PI / 2).map((v) => ({ x: (v.x * w) / 2, y: (v.y * h) / 2 / Math.cos(Math.PI / n) })); }
      else if (shape === 'round') { vs = regular(10, 1, Math.PI / 10 - Math.PI / 2).map((v) => ({ x: (v.x * w) / 2, y: (v.y * h) / 2 })); }
      else { // crystal: flat bottom, pointy top
        vs = [{ x: -w / 2, y: -h / 2 }, { x: w / 2, y: -h / 2 }, { x: w / 2 * 0.9, y: h * 0.15 }, { x: w * 0.12, y: h / 2 }, { x: -w * 0.2, y: h * 0.42 }, { x: -w / 2 * 0.95, y: h * 0.1 }];
      }
      vs = clean(vs, this.B.maxPolygonVerts);
      const c = centroid(vs);
      return vs.map((v) => ({ x: v.x - c.x, y: v.y - c.y }));
    }

    // verts are local to (x, y) which should be the centroid
    _addPiece(verts, x, y, angle, color, material, vel, angVel, fresh) {
      const B = this.B;
      const a = area(verts);
      const body = this.world.createBody({ type: 'dynamic', position: pl.Vec2(x, y), angle: angle || 0, angularDamping: 0.25, linearDamping: 0.02 });
      body.createFixture({ shape: pl.Polygon(verts.map((v) => pl.Vec2(v.x, v.y))), density: B.objectDensity, friction: B.friction, restitution: B.restitution });
      if (vel) body.setLinearVelocity(pl.Vec2(vel.x, vel.y));
      if (angVel) body.setAngularVelocity(angVel);
      const piece = { id: this.nextId++, body, verts, area: a, color, material: material == null ? a * B.materialPerArea : material, cutFlash: fresh ? 1 : 0, born: this.time };
      body.setUserData(piece);
      this.pieces.push(piece);
      return piece;
    }

    worldVerts(piece) {
      const b = piece.body, p = b.getPosition(), an = b.getAngle(), c = Math.cos(an), s = Math.sin(an);
      return piece.verts.map((v) => ({ x: p.x + v.x * c - v.y * s, y: p.y + v.x * s + v.y * c }));
    }

    // Plan a cut without modifying the world. Returns [{piece, halves:[{verts(world), area, material}]}]
    planCut(A, B) {
      const res = [];
      const d = { x: B.x - A.x, y: B.y - A.y };
      if (Math.hypot(d.x, d.y) < 1e-3) return res;
      for (const piece of this.pieces) {
        const wv = this.worldVerts(piece);
        if (segCrossings(wv, A, B) < 2) continue;
        let [L, R] = splitPoly(wv, A, d);
        L = clean(L, this.B.maxPolygonVerts); R = clean(R, this.B.maxPolygonVerts);
        if (L.length < 3 || R.length < 3) continue;
        const aL = area(L), aR = area(R);
        if (aL < this.B.minPieceArea || aR < this.B.minPieceArea) continue; // sliver: no cut, material stays whole
        const mL = piece.material * aL / (aL + aR); // exact material preservation
        res.push({ piece, halves: [{ verts: L, area: aL, material: mL, side: 1 }, { verts: R, area: aR, material: piece.material - mL, side: -1 }] });
      }
      return res;
    }

    // Execute a slice along segment A->B. Returns the list of new pieces.
    slice(A, B) {
      const plan = this.planCut(A, B);
      const d = { x: B.x - A.x, y: B.y - A.y }, len = Math.hypot(d.x, d.y) || 1;
      const n = { x: -d.y / len, y: d.x / len }; // left normal
      const made = [];
      for (const cut of plan) {
        const pb = cut.piece.body;
        const v0 = pb.getLinearVelocity(), w0 = pb.getAngularVelocity(), c0 = pb.getWorldCenter();
        const ang = pb.getAngle();
        this.world.destroyBody(pb);
        this.pieces.splice(this.pieces.indexOf(cut.piece), 1);
        for (const h of cut.halves) {
          const c = centroid(h.verts);
          // store verts in body-local frame keeping the parent's rotation (so textures/edges stay consistent)
          const cs = Math.cos(-ang), sn = Math.sin(-ang);
          const local = h.verts.map((v) => { const x = v.x - c.x, y = v.y - c.y; return { x: x * cs - y * sn, y: x * sn + y * cs }; });
          const rx = c.x - c0.x, ry = c.y - c0.y;
          const imp = this.B.cutImpulse * h.side;
          const vel = { x: v0.x - w0 * ry + n.x * imp, y: v0.y + w0 * rx + n.y * imp + 0.6 };
          const np = this._addPiece(local, c.x, c.y, ang, cut.piece.color, h.material, vel, w0 + h.side * this.B.cutSpin * (0.5 + Math.random() * 0.5), true);
          np.parentId = cut.piece.id;
          made.push(np);
        }
      }
      this.quiet = 0;
      return { cuts: plan.length, pieces: made };
    }

    // ------------------------------------------------------------------ simulation
    update(dt) {
      this.acc += Math.min(dt, 0.1);
      const h = this.B.fixedStep;
      while (this.acc >= h) { this.acc -= h; this._fixedStep(false); }
      this.grinderSpin += dt * (2 + this.grinderGlow * 10);
      this.grinderShake = Math.max(0, this.grinderShake - dt * 1.2);
      this.grinderGlow = Math.max(0, this.grinderGlow - dt * 2.5);
      for (const p of this.pieces) p.cutFlash = Math.max(0, p.cutFlash - dt * 3);
    }

    _fixedStep(silent) {
      const h = this.B.fixedStep;
      this.world.step(h, 8, 3);
      this.time += h;
      const lineY = this.grinderTop - this.cfg.grinder.collectLineOffset;
      let moving = false;
      for (let i = this.pieces.length - 1; i >= 0; i--) {
        const p = this.pieces[i], b = p.body, pos = b.getPosition();
        if (pos.y < lineY || pos.x < -2 || pos.x > this.B.width + 2) {
          const wv = this.worldVerts(p);
          this.world.destroyBody(b); this.pieces.splice(i, 1);
          if (!silent && this.onCollect && pos.y < lineY) {
            this.grinderShake = Math.min(1, this.grinderShake + this.cfg.grinder.shakeOnCollect + p.material / 200);
            this.grinderGlow = 1; this.grinderGlowColor = this.cfg.colors[p.color].hex;
            this.onCollect(p, wv, pos.x);
          }
          continue;
        }
        const v = b.getLinearVelocity();
        if (Math.hypot(v.x, v.y) > this.B.settleSpeed || Math.abs(b.getAngularVelocity()) > 0.35) moving = true;
      }
      this.quiet = moving ? 0 : this.quiet + h;
    }

    isSettled() { return this.quiet >= this.B.settleQuietTime; }

    // ------------------------------------------------------------------ bot evaluation
    _rayHit(p1, p2, ignoreBody) {
      let best = null;
      this.world.rayCast(pl.Vec2(p1.x, p1.y), pl.Vec2(p2.x, p2.y), (fix, point, normal, frac) => {
        if (fix.getBody() === ignoreBody) return -1;
        best = { body: fix.getBody(), static: fix.getBody().isStatic(), nx: normal.x, ny: normal.y, frac, y: point.y };
        return frac;
      });
      return best;
    }
    // probability that a polygon (world verts) ends up in the grinder if released here
    fallChance(verts, ignoreBody) {
      const c = centroid(verts);
      let minY = Infinity, minX = Infinity, maxX = -Infinity;
      for (const v of verts) { minY = Math.min(minY, v.y); minX = Math.min(minX, v.x); maxX = Math.max(maxX, v.x); }
      const probe = (x) => this._rayHit({ x, y: c.y }, { x, y: minY - 0.25 }, ignoreBody);
      if (probe(c.x)) return 0; // centroid supported: stays
      let left = false, right = false;
      const span = maxX - minX;
      for (let k = 1; k <= 6; k++) {
        const x = minX + (span * k) / 7;
        // check bottom-ish near this x: use lowest boundary point under x
        if (probe(x)) { if (x < c.x) left = true; else right = true; }
      }
      if (left && right) return 0.05; // bridged across supports
      const tip = left || right ? 0.75 : 1; // tipping off one side vs free fall
      // what lies below? sample three columns under the piece
      let k = 0;
      for (const x of [c.x, minX + span * 0.2, maxX - span * 0.2]) {
        const below = this._rayHit({ x, y: minY - 0.05 }, { x, y: this.grinderTop }, ignoreBody);
        k += !below ? 1 : below.static ? (below.ny > 0.8 ? this.cfg.bot.fallFloorProbability : 0.8) : 0.45;
      }
      return tip * k / 3;
    }
    // expected material reaching the grinder per color for cut A->B
    evaluateCut(A, B) {
      const plan = this.planCut(A, B);
      const gain = { red: 0, blue: 0, purple: 0, yellow: 0 };
      let cutMat = 0;
      for (const cut of plan) {
        cutMat += cut.piece.material;
        for (const h of cut.halves) gain[cut.piece.color] += h.material * this.fallChance(h.verts, cut.piece.body);
      }
      return { gain, cuts: plan.length, cutMat };
    }

    // ------------------------------------------------------------------ rendering
    render(ctx, cam, colors) {
      const S = cam.scale, X = (x) => cam.ox + x * S, Y = (y) => cam.oy - y * S;
      const W = this.B.width;
      // obstacles
      for (const o of this.obstacles) {
        if (o.kind === 'wall') continue;
        if (o.kind === 'peg') {
          const g = ctx.createRadialGradient(X(o.cx) - o.r * S * 0.4, Y(o.cy) - o.r * S * 0.4, 1, X(o.cx), Y(o.cy), o.r * S);
          g.addColorStop(0, '#e6ecf5'); g.addColorStop(1, '#6c7a90');
          ctx.fillStyle = g; ctx.beginPath(); ctx.arc(X(o.cx), Y(o.cy), o.r * S, 0, Math.PI * 2); ctx.fill();
          ctx.strokeStyle = '#3a4456'; ctx.lineWidth = 1.5; ctx.stroke();
          continue;
        }
        ctx.beginPath(); o.verts.forEach((v, i) => (i ? ctx.lineTo(X(v.x), Y(v.y)) : ctx.moveTo(X(v.x), Y(v.y)))); ctx.closePath();
        const top = Math.min(...o.verts.map((v) => Y(v.y))), bot = Math.max(...o.verts.map((v) => Y(v.y)));
        const g = ctx.createLinearGradient(0, top, 0, bot + 1);
        if (o.kind === 'ledge') { g.addColorStop(0, '#c9935a'); g.addColorStop(1, '#7a4f28'); }
        else { g.addColorStop(0, '#9aa6b8'); g.addColorStop(1, '#4b5568'); }
        ctx.fillStyle = g; ctx.fill(); ctx.strokeStyle = '#2b2118'; ctx.lineWidth = 1.5; ctx.stroke();
        if (o.kind === 'ledge') { // little bolts
          ctx.fillStyle = '#3d2814';
          const l = Math.min(...o.verts.map((v) => X(v.x))), r = Math.max(...o.verts.map((v) => X(v.x)));
          ctx.beginPath(); ctx.arc(l + 5, (top + bot) / 2, 1.6, 0, 7); ctx.arc(r - 5, (top + bot) / 2, 1.6, 0, 7); ctx.fill();
        }
      }
      // pieces
      for (const p of this.pieces) {
        const wv = this.worldVerts(p);
        const col = colors[p.color];
        let minY = Infinity, maxY = -Infinity;
        ctx.beginPath();
        wv.forEach((v, i) => { const sx = X(v.x), sy = Y(v.y); minY = Math.min(minY, sy); maxY = Math.max(maxY, sy); i ? ctx.lineTo(sx, sy) : ctx.moveTo(sx, sy); });
        ctx.closePath();
        const g = ctx.createLinearGradient(0, minY, 0, maxY);
        g.addColorStop(0, col.light); g.addColorStop(0.35, col.hex); g.addColorStop(1, col.dark);
        ctx.fillStyle = g; ctx.fill();
        ctx.lineJoin = 'round'; ctx.strokeStyle = 'rgba(20,10,30,.75)'; ctx.lineWidth = 2; ctx.stroke();
        // inner bevel highlight
        const c = centroid(wv);
        ctx.save(); ctx.clip();
        ctx.beginPath(); wv.forEach((v, i) => { const x = X(c.x + (v.x - c.x) * 0.72), y = Y(c.y + (v.y - c.y) * 0.72) - 2; i ? ctx.lineTo(x, y) : ctx.moveTo(x, y); }); ctx.closePath();
        ctx.strokeStyle = 'rgba(255,255,255,.28)'; ctx.lineWidth = 2; ctx.stroke();
        if (p.cutFlash > 0) { ctx.fillStyle = `rgba(255,255,255,${p.cutFlash * 0.7})`; ctx.fillRect(X(c.x) - 200, minY - 2, 400, maxY - minY + 4); }
        ctx.restore();
        if (p.area > 0.45) {
          ctx.font = `800 ${Math.max(10, Math.min(15, S * 0.32))}px system-ui,sans-serif`;
          ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
          ctx.fillStyle = 'rgba(0,0,0,.35)'; ctx.fillText(Math.round(p.material), X(c.x) + 1, Y(c.y) + 1);
          ctx.fillStyle = 'rgba(255,255,255,.92)'; ctx.fillText(Math.round(p.material), X(c.x), Y(c.y));
        }
      }
      this.renderGrinder(ctx, cam);
    }

    renderGrinder(ctx, cam) {
      const S = cam.scale, X = (x) => cam.ox + x * S, Y = (y) => cam.oy - y * S;
      const W = this.B.width, top = Y(this.grinderTop), bot = Y(-0.35);
      const shx = (Math.random() - 0.5) * this.grinderShake * 5, shy = (Math.random() - 0.5) * this.grinderShake * 3;
      ctx.save(); ctx.translate(shx, shy);
      // mouth glow
      if (this.grinderGlow > 0) {
        const g = ctx.createLinearGradient(0, top - 30, 0, top + 10);
        g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, this.grinderGlowColor);
        ctx.globalAlpha = this.grinderGlow * 0.6; ctx.fillStyle = g; ctx.fillRect(X(0), top - 30, W * S, 40); ctx.globalAlpha = 1;
      }
      // housing
      const hg = ctx.createLinearGradient(0, top, 0, bot);
      hg.addColorStop(0, '#3b4252'); hg.addColorStop(1, '#171b24');
      ctx.fillStyle = hg; ctx.fillRect(X(-0.2), top, (W + 0.4) * S, bot - top);
      // rollers with teeth
      const rows = 2, r = (bot - top) * 0.3;
      const n = Math.ceil((W * S) / (r * 2.1));
      for (let row = 0; row < rows; row++) {
        const cy = top + (bot - top) * (row === 0 ? 0.36 : 0.74);
        for (let i = 0; i < n; i++) {
          const cx = X(0) + (i + 0.5) * (W * S / n) + (row ? r * 0.5 : 0);
          const ang = this.grinderSpin * (row ? -1 : 1) * (i % 2 ? 1 : -1);
          ctx.save(); ctx.translate(cx, cy); ctx.rotate(ang);
          ctx.fillStyle = row ? '#79849a' : '#9aa5ba';
          ctx.beginPath();
          for (let k = 0; k < 16; k++) { const a = (k / 16) * Math.PI * 2, rr = k % 2 ? r * 0.78 : r; ctx.lineTo(Math.cos(a) * rr, Math.sin(a) * rr); }
          ctx.closePath(); ctx.fill(); ctx.strokeStyle = '#222833'; ctx.lineWidth = 1.2; ctx.stroke();
          ctx.fillStyle = '#2b313d'; ctx.beginPath(); ctx.arc(0, 0, r * 0.28, 0, 7); ctx.fill();
          ctx.restore();
        }
      }
      // hazard stripe rim
      const rimH = Math.max(6, S * 0.16);
      ctx.save(); ctx.beginPath(); ctx.rect(X(-0.2), top - rimH / 2, (W + 0.4) * S, rimH); ctx.clip();
      ctx.fillStyle = '#ffcc2e'; ctx.fillRect(X(-0.2), top - rimH / 2, (W + 0.4) * S, rimH);
      ctx.fillStyle = '#1b1b1b';
      for (let x = X(-0.2) - 20; x < X(W + 0.2) + 20; x += 18) { ctx.beginPath(); ctx.moveTo(x, top + rimH / 2); ctx.lineTo(x + 9, top - rimH / 2); ctx.lineTo(x + 18, top - rimH / 2); ctx.lineTo(x + 9, top + rimH / 2); ctx.fill(); }
      ctx.restore();
      ctx.fillStyle = 'rgba(255,255,255,.65)'; ctx.font = `900 ${Math.max(9, S * 0.22)}px system-ui,sans-serif`; ctx.textAlign = 'center';
      ctx.fillText('G R I N D E R', X(W / 2), bot - 4);
      // lips
      ctx.restore();
    }
  }

  root.Board = Board;
  root.BoardGeom = { area, centroid, splitPoly, segCrossings, clean };
})(this);
