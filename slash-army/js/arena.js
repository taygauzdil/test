// SLASH ARMY — arena renderer: battlefield, stylized cartoon units, projectiles and combat effects.
(function (root) {
  const CONFIG = root.CONFIG;
  const TEAM = {
    p: { main: '#3d8bff', dark: '#1a4fae', light: '#9cc6ff', ring: 'rgba(80,160,255,.85)' },
    e: { main: '#ff4b4b', dark: '#a8222a', light: '#ffaaa3', ring: 'rgba(255,90,80,.85)' },
  };
  const SKIN = '#f6c79a';

  function rr(ctx, x, y, w, h, r) { ctx.beginPath(); ctx.moveTo(x + r, y); ctx.arcTo(x + w, y, x + w, y + h, r); ctx.arcTo(x + w, y + h, x, y + h, r); ctx.arcTo(x, y + h, x, y, r); ctx.arcTo(x, y, x + w, y, r); ctx.closePath(); }
  function grad(ctx, y0, y1, a, b) { const g = ctx.createLinearGradient(0, y0, 0, y1); g.addColorStop(0, a); g.addColorStop(1, b); return g; }

  // Draws one unit at the origin, feet at (0,0), facing +x. Local units ~ pixels at k=1 (unit is ~44 tall).
  function drawUnitBody(ctx, type, team, o) {
    const T = TEAM[team];
    const walk = o.walk || 0, sw = Math.sin(walk) * (o.moving ? 1 : 0.15);
    const atk = o.atk || 0; // 0..1 progress of attack animation (1 = start of windup)
    const flash = o.flash || 0;
    ctx.lineJoin = 'round'; ctx.lineCap = 'round';
    const outline = 'rgba(25,15,30,.85)';
    const legs = (spread, len, w, col) => {
      ctx.fillStyle = col; ctx.strokeStyle = outline; ctx.lineWidth = 2;
      for (const s of [-1, 1]) { ctx.save(); ctx.translate(s * spread, -len); ctx.rotate(sw * 0.5 * s); rr(ctx, -w / 2, 0, w, len, w / 2.5); ctx.fill(); ctx.stroke(); ctx.restore(); }
    };
    const bob = o.moving ? Math.abs(Math.sin(walk)) * 2 : Math.sin(walk * 0.5) * 0.6;
    ctx.save(); ctx.translate(0, -bob);
    if (type === 'knight') {
      legs(5, 11, 7, '#4a4f5c');
      // shield (team colored) behind
      ctx.save(); ctx.translate(-8, -22); ctx.fillStyle = grad(ctx, -10, 12, T.light, T.dark); ctx.strokeStyle = outline; ctx.lineWidth = 2.2;
      ctx.beginPath(); ctx.moveTo(-8, -10); ctx.lineTo(8, -10); ctx.lineTo(8, 2); ctx.quadraticCurveTo(0, 14, -8, 2); ctx.closePath(); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#ffd34d'; ctx.fillRect(-1.5, -7, 3, 12); ctx.fillRect(-5, -3, 10, 3); ctx.restore();
      // body armor (red)
      ctx.fillStyle = grad(ctx, -32, -10, '#ff8a7a', '#b3202a'); ctx.strokeStyle = outline; ctx.lineWidth = 2.2;
      rr(ctx, -10, -33, 20, 23, 7); ctx.fill(); ctx.stroke();
      ctx.fillStyle = T.main; ctx.fillRect(-10, -16, 20, 4); // team belt
      // head + helmet
      ctx.fillStyle = grad(ctx, -50, -30, '#e6edf7', '#8792a6'); ctx.beginPath(); ctx.arc(1, -40, 10, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#2b2f3a'; ctx.fillRect(3, -42, 8, 3);
      ctx.fillStyle = '#ff4b4b'; ctx.beginPath(); ctx.moveTo(-4, -50); ctx.quadraticCurveTo(-12, -60, -14, -48); ctx.quadraticCurveTo(-8, -52, -4, -46); ctx.fill();
      // sword arm (oversized sword)
      const a = atk > 0 ? -1.9 + (1 - atk) * 3.0 : -0.5 + sw * 0.1;
      ctx.save(); ctx.translate(8, -26); ctx.rotate(a);
      ctx.fillStyle = '#e9eef5'; ctx.strokeStyle = outline; ctx.lineWidth = 2;
      ctx.beginPath(); ctx.moveTo(-3, -4); ctx.lineTo(28, -3); ctx.lineTo(33, 0); ctx.lineTo(28, 3); ctx.lineTo(-3, 4); ctx.closePath(); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#ffd34d'; ctx.fillRect(-2, -7, 4, 14); ctx.fillStyle = '#7a4f28'; ctx.fillRect(-9, -2.5, 7, 5);
      ctx.restore();
    } else if (type === 'archer') {
      legs(4, 10, 6, '#3c4a33');
      // quiver
      ctx.fillStyle = '#7a4f28'; ctx.strokeStyle = outline; ctx.lineWidth = 2; rr(ctx, -12, -36, 6, 18, 2); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#fff'; for (let i = 0; i < 3; i++) ctx.fillRect(-12 + i * 2, -40, 1.5, 5);
      // tunic (blue)
      ctx.fillStyle = grad(ctx, -30, -10, '#8cbcff', '#1d4fb3'); ctx.lineWidth = 2.2;
      ctx.beginPath(); ctx.moveTo(-8, -30); ctx.lineTo(8, -30); ctx.lineTo(11, -10); ctx.lineTo(-11, -10); ctx.closePath(); ctx.fill(); ctx.stroke();
      ctx.fillStyle = T.main; ctx.fillRect(-9, -18, 18, 3.5);
      // head + hood
      ctx.fillStyle = SKIN; ctx.beginPath(); ctx.arc(1, -37, 8, 0, 7); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#2c6b3a'; ctx.beginPath(); ctx.arc(0, -39, 9.5, Math.PI * 0.95, Math.PI * 2.05); ctx.quadraticCurveTo(-4, -50, -13, -34); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#222'; ctx.fillRect(4, -38, 2, 2.5);
      // bow
      const pull = atk > 0 ? Math.sin(Math.min(1, (1 - atk) * 1.5) * Math.PI) * 6 : 0;
      ctx.save(); ctx.translate(11, -25);
      ctx.strokeStyle = '#7a4f28'; ctx.lineWidth = 3.2; ctx.beginPath(); ctx.arc(-4, 0, 15, -1.15, 1.15); ctx.stroke();
      ctx.strokeStyle = '#f2f2f2'; ctx.lineWidth = 1; const bx = -4 + Math.cos(1.15) * 15, by = Math.sin(1.15) * 15;
      ctx.beginPath(); ctx.moveTo(bx, -by); ctx.lineTo(-pull, 0); ctx.lineTo(bx, by); ctx.stroke();
      if (atk > 0.3) { ctx.strokeStyle = '#d9b27c'; ctx.lineWidth = 1.6; ctx.beginPath(); ctx.moveTo(-pull, 0); ctx.lineTo(14, 0); ctx.stroke(); }
      ctx.restore();
    } else if (type === 'assassin') {
      legs(4, 10, 6, '#2a2238');
      // cloak (purple)
      ctx.fillStyle = grad(ctx, -34, -8, '#c48cff', '#4d1a8c'); ctx.strokeStyle = outline; ctx.lineWidth = 2.2;
      ctx.beginPath(); ctx.moveTo(-6, -32); ctx.lineTo(8, -32); ctx.lineTo(12, -9); ctx.lineTo(-14 - sw * 3, -7); ctx.closePath(); ctx.fill(); ctx.stroke();
      ctx.fillStyle = T.main; ctx.fillRect(-9, -19, 18, 3);
      // hood + mask
      ctx.fillStyle = '#5a2a99'; ctx.beginPath(); ctx.arc(1, -38, 9.5, 0, 7); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#1b1426'; rr(ctx, -1, -41, 11, 6, 3); ctx.fill();
      ctx.fillStyle = '#ffe14d'; ctx.fillRect(4, -39.5, 2.5, 2); ctx.fillRect(8, -39.5, 2, 2);
      // twin daggers
      const a = atk > 0 ? -1.2 + (1 - atk) * 2.4 : 0.3;
      for (const [dx, dy, s] of [[9, -24, 1], [-6, -22, -1]]) {
        ctx.save(); ctx.translate(dx, dy); ctx.rotate(a * s);
        ctx.fillStyle = '#e9eef5'; ctx.strokeStyle = outline; ctx.lineWidth = 1.6;
        ctx.beginPath(); ctx.moveTo(0, -2.5); ctx.lineTo(15, 0); ctx.lineTo(0, 2.5); ctx.closePath(); ctx.fill(); ctx.stroke();
        ctx.fillStyle = '#a858ff'; ctx.fillRect(-4, -2, 4, 4);
        ctx.restore();
      }
    } else if (type === 'giant') {
      legs(9, 16, 12, '#7a5a2e');
      // body
      ctx.fillStyle = grad(ctx, -62, -14, '#ffe68c', '#c48a00'); ctx.strokeStyle = outline; ctx.lineWidth = 3;
      ctx.beginPath(); ctx.ellipse(0, -38, 22, 25, 0, 0, 7); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#8a5a26'; rr(ctx, -21, -30, 42, 14, 6); ctx.fill(); ctx.stroke(); // loincloth/belt
      ctx.fillStyle = T.main; ctx.fillRect(-21, -25, 42, 4);
      // head
      ctx.fillStyle = '#f0b878'; ctx.beginPath(); ctx.arc(4, -66, 11, 0, 7); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#222'; ctx.fillRect(7, -69, 3, 3); ctx.fillRect(12, -69, 3, 3);
      ctx.strokeStyle = '#5a3a16'; ctx.lineWidth = 2.5; ctx.beginPath(); ctx.moveTo(5, -73); ctx.lineTo(16, -71); ctx.stroke();
      ctx.fillStyle = '#e6edf7'; ctx.beginPath(); ctx.moveTo(-6, -74); ctx.lineTo(-11, -84); ctx.lineTo(-2, -76); ctx.fill(); // horn
      // club: raised high during windup, slams down at release
      const a = atk > 0 ? (atk > 0.25 ? -2.4 + (1 - atk) * 0.6 : -1.9 + (0.25 - atk) * 4 * 2.6) : -0.4 + sw * 0.1;
      ctx.save(); ctx.translate(16, -46); ctx.rotate(a);
      ctx.fillStyle = grad(ctx, -12, 12, '#b07a45', '#5e3a1a'); ctx.strokeStyle = outline; ctx.lineWidth = 2.6;
      ctx.beginPath(); ctx.moveTo(0, -4); ctx.lineTo(30, -10); ctx.quadraticCurveTo(44, 0, 30, 10); ctx.lineTo(0, 4); ctx.closePath(); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#d8d8d8'; for (const [sx, sy] of [[30, -10], [38, -4], [38, 5], [30, 10]]) { ctx.beginPath(); ctx.moveTo(sx - 2, sy); ctx.lineTo(sx + 3, sy + (sy < 0 ? -5 : 5)); ctx.lineTo(sx + 3, sy); ctx.fill(); }
      ctx.restore();
      // fist
      ctx.fillStyle = '#f0b878'; ctx.strokeStyle = outline; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(-18, -36, 6, 0, 7); ctx.fill(); ctx.stroke();
    }
    ctx.restore();
  }

  // Sprite cache per (type, team) for the idle pose keeps large armies cheap; animated units draw live.
  class ArenaView {
    constructor(canvas) {
      this.canvas = canvas; this.ctx = canvas.getContext('2d');
      this.w = 1; this.h = 1; this.dpr = 1; this.tilt = 0.55; this.targetTilt = 0.55;
      this.particles = new FX.Particles(); this.floaters = new FX.Floaters();
      this.display = new Map(); // uid -> display unit (prep phase)
      this.battle = null; this.shake = 0; this.t = 0; this.mode = 'prep';
      this.groundCache = null;
      this.cam = { zoom: 1, cx: CONFIG.arena.width / 2, cy: CONFIG.arena.depth / 2 };
    }
    resize(w, h, dpr) {
      if (w === this.w && h === this.h && dpr === this.dpr) return;
      this.w = w; this.h = h; this.dpr = dpr;
      this.canvas.width = Math.round(w * dpr); this.canvas.height = Math.round(h * dpr);
      this.canvas.style.width = w + 'px'; this.canvas.style.height = h + 'px';
      this.groundCache = null;
    }
    // world -> screen (oblique top-down with a dynamic zoom camera that frames the armies)
    proj() {
      const A = CONFIG.arena, cam = this.cam;
      const top = this.topPad || 30, bot = this.botPad || 8; // keep units clear of the HUD overlays
      const s0 = Math.min(this.w / (A.width + 0.6), (this.h - top - bot) / (A.depth * this.tilt + 1.8));
      const s = s0 * cam.zoom;
      const midX = this.w / 2, midY = top + s * 1.4 + (this.h - bot - top - s * 1.4) / 2;
      return { s, X: (x) => midX + (x - cam.cx) * s, Y: (y, z) => midY + (y - cam.cy) * s * this.tilt - (z || 0) * s };
    }
    updateCamera(dt) {
      const A = CONFIG.arena, K = A.camera;
      let x0 = Infinity, x1 = -Infinity, y0 = Infinity, y1 = -Infinity, n = 0;
      const add = (u) => { x0 = Math.min(x0, u.x); x1 = Math.max(x1, u.x); y0 = Math.min(y0, u.y); y1 = Math.max(y1, u.y); n++; };
      if (this.mode === 'prep') for (const d of this.display.values()) add({ x: d.tx, y: d.ty });
      else if (this.battle) for (const u of this.battle.units) if (u.alive) add(u);
      let zoom = 1, cx = A.width / 2, cy = A.depth / 2;
      if (n) {
        x0 = Math.min(x0, A.width / 2 - 2.5); x1 = Math.max(x1, A.width / 2 + 2.5); // always keep the midline in view
        y0 = Math.min(y0, A.depth / 2 - 2); y1 = Math.max(y1, A.depth / 2 + 2);
        const bw = x1 - x0 + K.margin * 2, bd = y1 - y0 + K.margin * 2;
        zoom = Math.max(1, Math.min(K.maxZoom, A.width / bw, A.depth / bd));
        const hw = A.width / 2 / zoom, hd = A.depth / 2 / zoom;
        cx = Math.max(hw, Math.min(A.width - hw, (x0 + x1) / 2));
        cy = Math.max(hd, Math.min(A.depth - hd, (y0 + y1) / 2));
      }
      const k = Math.min(1, dt * 2.2);
      this.cam.zoom += (zoom - this.cam.zoom) * k; this.cam.cx += (cx - this.cam.cx) * k; this.cam.cy += (cy - this.cam.cy) * k;
    }

    // ---------------------------------------------------------------- prep-phase roster display
    syncRoster(team, roster, spawnNew) {
      const pos = Battle.formation(roster, team, CONFIG);
      const map = {}; for (const p of pos) map[p.uid] = p;
      for (const r of roster) {
        let d = this.display.get(r.uid);
        const p = map[r.uid];
        if (!d) {
          d = { uid: r.uid, team, type: r.type, level: r.level, x: p.x, y: p.y, tx: p.x, ty: p.y, z: spawnNew ? 4 : 0, vz: 0, spawnT: spawnNew ? 0 : 1, walk: Math.random() * 6, facing: team === 'p' ? 1 : -1 };
          this.display.set(r.uid, d);
          if (spawnNew) d.pendingFx = true;
        }
        d.tx = p.x; d.ty = p.y;
      }
    }
    clearDisplay() { this.display.clear(); }

    update(dt) {
      this.t += dt;
      this.tilt += (this.targetTilt - this.tilt) * Math.min(1, dt * 4);
      this.shake = Math.max(0, this.shake - dt * 2.5);
      this.updateCamera(dt);
      const P = this.proj();
      if (this.mode === 'prep') {
        for (const d of this.display.values()) {
          const dx = d.tx - d.x, dy = d.ty - d.y, dist = Math.hypot(dx, dy);
          d.moving = dist > 0.05;
          const k = Math.min(1, dt * 5); d.x += dx * k; d.y += dy * k;
          if (d.moving) d.walk += dt * 9; else d.walk += dt * 2;
          if (d.z > 0 || d.vz) { d.vz -= 30 * dt; d.z += d.vz * dt; if (d.z <= 0) { d.z = 0; if (d.vz < -4) { d.vz = -d.vz * 0.3; this.particles.burst(P.X(d.x), P.Y(d.y), ['#c9b48a', '#fff'], 6, { speed: 60, life: 0.4, gravity: 100 }); } else d.vz = 0; } }
          d.spawnT = Math.min(1, d.spawnT + dt * 2.5);
          if (d.pendingFx) {
            d.pendingFx = false;
            const col = CONFIG.colors[CONFIG.units[d.type].color];
            this.particles.ring(P.X(d.x), P.Y(d.y), col.hex, 34 * P.s / 20, 0.5);
            this.particles.burst(P.X(d.x), P.Y(d.y) - 15, [col.hex, col.light, '#fff'], 18, { speed: 140, life: 0.6, up: 60, size: 4 });
          }
        }
      }
      if (this.battle) this.consumeEvents(P);
      this.particles.update(dt); this.floaters.update(dt);
    }

    consumeEvents(P) {
      const st = this.battle;
      for (const e of st.events) {
        const x = P.X(e.x), y = P.Y(e.y, e.z || 0) - 14 * P.s / 22;
        if (e.type === 'hit') {
          this.particles.burst(x, y, e.heavy ? ['#fff', '#ffe68c', '#ff9b3d'] : ['#fff', '#ffd1d1'], e.heavy ? 12 : 5, { speed: e.heavy ? 220 : 120, life: 0.35, size: 3, shape: 'spark', gravity: 200 });
          FX.Sound.hit(e.heavy);
          if (e.dmg >= 40) this.floaters.add(x, y - 10, String(e.dmg), e.team === 'p' ? '#ffb3b3' : '#ffffff', { size: 12, life: 0.6, vy: -40 });
        } else if (e.type === 'slam') {
          const r = e.r * P.s;
          this.particles.ring(x, P.Y(e.y), '#ffe68c', r, 0.45);
          this.particles.ring(x, P.Y(e.y), '#ffffff', r * 0.7, 0.3);
          this.particles.burst(x, P.Y(e.y), ['#c9b48a', '#9b8660', '#fff'], 26, { speed: 200, life: 0.6, up: 120, size: 5, gravity: 500 });
          this.shake = Math.min(1, this.shake + 0.45);
          FX.Sound.hit(true);
        } else if (e.type === 'death') {
          this.particles.burst(x, y, ['#fff', '#ddd', e.team === 'p' ? TEAM.p.main : TEAM.e.main], 14, { speed: 160, life: 0.6, up: 80, size: 4 });
          this.floaters.add(x, y - 18, e.heavy ? 'SMASH!' : 'KO', '#fff3a0', { size: e.heavy ? 14 : 11, life: 0.7 });
          FX.Sound.death();
        } else if (e.type === 'shoot') FX.Sound.bow();
        else if (e.type === 'dash') this.particles.burst(x, y + 10, ['#c48cff', '#ffffff'], 8, { speed: 90, life: 0.35, size: 3 });
      }
      st.events.length = 0;
    }

    // ---------------------------------------------------------------- rendering
    drawGround(ctx, P) {
      const A = CONFIG.arena, w = this.w, h = this.h;
      const sky = ctx.createLinearGradient(0, 0, 0, P.Y(0));
      sky.addColorStop(0, '#7cc7ff'); sky.addColorStop(1, '#c9ecff');
      ctx.fillStyle = sky; ctx.fillRect(0, 0, w, P.Y(0) + 2);
      // distant hills + castle silhouettes
      ctx.fillStyle = '#86c66a';
      ctx.beginPath(); ctx.moveTo(0, P.Y(0)); for (let x = 0; x <= w; x += 20) ctx.lineTo(x, P.Y(0) - 10 - Math.sin(x * 0.02) * 8 - Math.sin(x * 0.05) * 4); ctx.lineTo(w, P.Y(0)); ctx.fill();
      const castle = (cx, col) => { ctx.fillStyle = col; const b = P.Y(0) - 6, s = P.s * 0.55; ctx.fillRect(cx - s * 2, b - s * 2.5, s * 4, s * 2.5); ctx.fillRect(cx - s * 2.6, b - s * 3.4, s * 1.2, s * 3.4); ctx.fillRect(cx + s * 1.4, b - s * 3.4, s * 1.2, s * 3.4); ctx.beginPath(); ctx.moveTo(cx - s * 2.8, b - s * 3.4); ctx.lineTo(cx - s * 2, b - s * 4.6); ctx.lineTo(cx - s * 1.2, b - s * 3.4); ctx.moveTo(cx + s * 1.2, b - s * 3.4); ctx.lineTo(cx + s * 2, b - s * 4.6); ctx.lineTo(cx + s * 2.8, b - s * 3.4); ctx.fill(); };
      castle(P.X(1.5), '#5d87b8'); castle(P.X(A.width - 1.5), '#b86a6a');
      // field
      const g = ctx.createLinearGradient(0, P.Y(0), 0, P.Y(A.depth));
      g.addColorStop(0, '#6fbf4f'); g.addColorStop(1, '#4e9e3a');
      ctx.fillStyle = g; ctx.fillRect(0, P.Y(0), w, h - P.Y(0));
      // mowing stripes
      ctx.fillStyle = 'rgba(255,255,255,.05)';
      for (let i = 0; i < A.width; i += 2) ctx.fillRect(P.X(i), P.Y(0), P.s, P.Y(A.depth) - P.Y(0));
      // team zones
      ctx.fillStyle = 'rgba(61,139,255,.10)'; ctx.fillRect(P.X(0), P.Y(0), P.s * A.width / 2, P.Y(A.depth) - P.Y(0));
      ctx.fillStyle = 'rgba(255,75,75,.10)'; ctx.fillRect(P.X(A.width / 2), P.Y(0), P.s * A.width / 2, P.Y(A.depth) - P.Y(0));
      ctx.strokeStyle = 'rgba(255,255,255,.35)'; ctx.setLineDash([6, 6]); ctx.lineWidth = 2;
      ctx.beginPath(); ctx.moveTo(P.X(A.width / 2), P.Y(0)); ctx.lineTo(P.X(A.width / 2), P.Y(A.depth)); ctx.stroke(); ctx.setLineDash([]);
      // banners
      const flag = (x, col) => { ctx.strokeStyle = '#5a3a16'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x, P.Y(0) + 4); ctx.lineTo(x, P.Y(0) - P.s * 2.2); ctx.stroke(); ctx.fillStyle = col; ctx.beginPath(); const wv = Math.sin(this.t * 3 + x) * 3; ctx.moveTo(x, P.Y(0) - P.s * 2.2); ctx.lineTo(x + (x < w / 2 ? 1 : -1) * P.s * 1.1, P.Y(0) - P.s * 1.9 + wv); ctx.lineTo(x, P.Y(0) - P.s * 1.5); ctx.fill(); };
      flag(P.X(0.4), TEAM.p.main); flag(P.X(A.width - 0.4), TEAM.e.main);
      // simple scattered tufts
      ctx.fillStyle = 'rgba(30,90,20,.35)';
      for (let i = 0; i < 26; i++) { const x = ((i * 7919) % 1000) / 1000 * A.width, y = ((i * 104729) % 1000) / 1000 * A.depth; ctx.beginPath(); ctx.ellipse(P.X(x), P.Y(y), 3, 1.5, 0, 0, 7); ctx.fill(); }
    }

    drawUnit(ctx, P, u, opt) {
      const big = u.type === 'giant';
      const base = P.s * (big ? 1.95 : 1.2) / 40; // local->screen
      const x = P.X(u.x), y = P.Y(u.y), z = (u.z || 0) * P.s;
      const alpha = opt.alpha == null ? 1 : opt.alpha;
      // shadow & team ring
      ctx.globalAlpha = alpha * Math.max(0.25, 1 - (u.z || 0) * 0.3);
      ctx.fillStyle = 'rgba(0,0,0,.28)'; ctx.beginPath(); ctx.ellipse(x, y, (big ? 0.85 : 0.45) * P.s, (big ? 0.85 : 0.45) * P.s * 0.42, 0, 0, 7); ctx.fill();
      if (!opt.dead) { ctx.strokeStyle = TEAM[u.team].ring; ctx.lineWidth = Math.max(1.5, P.s * 0.08); ctx.beginPath(); ctx.ellipse(x, y, (big ? 0.8 : 0.4) * P.s, (big ? 0.8 : 0.4) * P.s * 0.42, 0, 0, 7); ctx.stroke(); }
      ctx.globalAlpha = alpha;
      ctx.save();
      ctx.translate(x, y - z);
      const pop = opt.spawn != null && opt.spawn < 1 ? 0.3 + 0.7 * (1 - Math.pow(1 - opt.spawn, 3)) * (1 + Math.sin(opt.spawn * Math.PI) * 0.25) : 1;
      if (opt.dead) { ctx.rotate(u.rot * (u.facing || 1)); const k = Math.max(0, 1 - u.deadT / CONFIG.arena.corpseLifetime); ctx.scale(0.4 + 0.6 * k, 0.4 + 0.6 * k); }
      ctx.scale(base * pop * (u.facing || 1), base * pop);
      if (opt.flash > 0) ctx.scale(1 + opt.flash * 0.8, 1 - opt.flash * 0.8); // squash on hit
      drawUnitBody(ctx, u.type, u.team, { walk: u.walk, moving: opt.moving, atk: opt.atk });
      if (opt.flash > 0) { // additive white hit flash (canvas filters are far too slow on mobile)
        ctx.globalCompositeOperation = 'lighter'; ctx.globalAlpha = Math.min(1, opt.flash * 6) * 0.75; ctx.fillStyle = '#fff';
        ctx.beginPath(); ctx.ellipse(0, big ? -40 : -26, big ? 26 : 14, big ? 36 : 22, 0, 0, 7); ctx.fill();
        ctx.globalCompositeOperation = 'source-over'; ctx.globalAlpha = alpha;
      }
      ctx.restore();
      ctx.globalAlpha = 1;
    }

    render() {
      const ctx = this.ctx, P = this.proj();
      ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
      const sh = this.shake * 6;
      ctx.save(); ctx.translate((Math.random() - 0.5) * sh, (Math.random() - 0.5) * sh);
      this.drawGround(ctx, P);
      const items = [];
      if (this.mode === 'prep') {
        for (const d of this.display.values()) items.push({ y: d.y, draw: () => this.drawUnit(ctx, P, d, { moving: d.moving, spawn: d.spawnT }) });
      } else if (this.battle) {
        for (const u of this.battle.units) {
          if (!u.alive && u.deadT > CONFIG.arena.corpseLifetime) continue;
          const atk = u.atkT > 0 && u.pending ? u.atkT / (u.type === 'giant' ? 0.55 : u.type === 'archer' ? 0.28 : u.type === 'assassin' ? 0.14 : 0.3) : 0;
          items.push({ y: u.y + (u.alive ? 0 : -0.01), draw: () => {
            this.drawUnit(ctx, P, u, { moving: u.alive && Math.hypot(u.mx, u.my) > 0.05, atk, flash: u.alive ? u.hitFlash : 0, dead: !u.alive, alpha: u.alive ? 1 : Math.max(0, 1 - u.deadT / CONFIG.arena.corpseLifetime) });
            if (u.alive && u.hp < u.maxHp) this.drawHp(ctx, P, u);
          } });
        }
        for (const p of this.battle.projectiles) items.push({ y: p.sy + (p.ty - p.sy) * p.t, draw: () => this.drawArrow(ctx, P, p) });
      }
      items.sort((a, b) => a.y - b.y);
      for (const it of items) it.draw();
      this.particles.render(ctx); this.floaters.render(ctx);
      ctx.restore();
    }

    drawHp(ctx, P, u) {
      const big = u.type === 'giant', w = P.s * (big ? 1.4 : 0.8), h = Math.max(3, P.s * 0.13);
      const x = P.X(u.x) - w / 2, y = P.Y(u.y, u.z) - P.s * (big ? 3.4 : 1.85);
      ctx.fillStyle = 'rgba(0,0,0,.55)'; ctx.fillRect(x - 1, y - 1, w + 2, h + 2);
      ctx.fillStyle = u.team === 'p' ? '#5fb0ff' : '#ff5a5a'; ctx.fillRect(x, y, w * Math.max(0, u.hp / u.maxHp), h);
    }

    drawArrow(ctx, P, p) {
      const t = Math.min(1, p.t);
      const pos = (tt) => { const x = p.sx + (p.tx - p.sx) * tt, y = p.sy + (p.ty - p.sy) * tt, z = p.sz + (0.6 - p.sz) * tt + 4 * p.arc * tt * (1 - tt); return [P.X(x), P.Y(y, z)]; };
      const [x0, y0] = pos(Math.max(0, t - 0.06)), [x1, y1] = pos(t);
      const a = Math.atan2(y1 - y0, x1 - x0), L = P.s * 0.7;
      ctx.save(); ctx.translate(x1, y1); ctx.rotate(a);
      ctx.strokeStyle = '#6b4a2a'; ctx.lineWidth = Math.max(1.5, P.s * 0.07); ctx.beginPath(); ctx.moveTo(-L, 0); ctx.lineTo(0, 0); ctx.stroke();
      ctx.fillStyle = '#e9eef5'; ctx.beginPath(); ctx.moveTo(P.s * 0.18, 0); ctx.lineTo(-P.s * 0.05, -P.s * 0.09); ctx.lineTo(-P.s * 0.05, P.s * 0.09); ctx.fill();
      ctx.fillStyle = p.team === 'p' ? TEAM.p.light : TEAM.e.light; ctx.fillRect(-L, -P.s * 0.07, P.s * 0.18, P.s * 0.14);
      ctx.restore();
      // faint ground shadow of the arrow (sells the arc)
      const gx = P.X(p.sx + (p.tx - p.sx) * t), gy = P.Y(p.sy + (p.ty - p.sy) * t);
      ctx.fillStyle = 'rgba(0,0,0,.18)'; ctx.beginPath(); ctx.ellipse(gx, gy, P.s * 0.25, P.s * 0.06, 0, 0, 7); ctx.fill();
    }
  }

  root.ArenaView = ArenaView;
  root.drawUnitBody = drawUnitBody;
  root.TEAM_COLORS = TEAM;
})(this);
