// SLASH ARMY — headless auto-battle simulation (no DOM). Also runs in node for balance tests.
// Arena coordinates: x in [0, width] (player on the left, enemy on the right), y in [0, depth], z = height.
(function (root) {
  const CONFIG = root.CONFIG || (typeof require !== 'undefined' ? require('./config.js') : null);
  const Units = root.Units || (typeof require !== 'undefined' ? require('./units.js') : null);

  const ROLE_ORDER = { knight: 0, giant: 1, assassin: 2, archer: 3 };

  // ------------------------------------------------------------------ FORMATION
  // Returns [{uid, x, y}] for a roster [{uid, type}] on team 'p' (left) or 'e' (right, mirrored).
  function formation(roster, team, cfg) {
    cfg = cfg || CONFIG;
    const A = cfg.arena, F = A.formation;
    const by = { tank: [], heavy: [], flank: [], back: [] };
    for (const u of roster) {
      const b = cfg.units[u.type].behavior;
      (b === 'tank' ? by.tank : b === 'giant' ? by.heavy : b === 'assassin' ? by.flank : b === 'ranged' ? by.back : by.tank).push(u);
    }
    const out = [];
    const band = by.flank.length ? 2.3 : 0.9; // keep flanks free for assassins
    const capFor = (sp) => Math.max(2, Math.floor((A.depth - band * 2) / sp) + 1);
    const cols = []; // {units, sp, gap}
    const pushCols = (list, sp, gap) => {
      const cap = capFor(sp);
      for (let i = 0; i < list.length; i += cap) cols.push({ units: list.slice(i, i + cap), sp, gap });
    };
    pushCols(by.tank, F.spacingY, F.spacingX);
    pushCols(by.heavy, F.spacingY * 1.7, F.spacingX * 1.9);
    pushCols(by.back, F.spacingY, F.spacingX);
    // x positions (player side, front first)
    let x = F.frontX, xs = [];
    cols.forEach((c, i) => { if (i > 0) x -= (c.gap + cols[i - 1].gap) / 2; xs.push(x); });
    const minX = 0.7;
    if (xs.length && xs[xs.length - 1] < minX) {
      const k = (F.frontX - minX) / Math.max(0.01, F.frontX - xs[xs.length - 1]);
      xs = xs.map((v) => F.frontX - (F.frontX - v) * k);
    }
    cols.forEach((c, i) => {
      const n = c.units.length;
      c.units.forEach((u, j) => {
        const stagger = (i % 2) * 0.12;
        out.push({ uid: u.uid, x: xs[i], y: A.depth / 2 + (j - (n - 1) / 2) * c.sp + stagger });
      });
    });
    // flanks: alternate top / bottom, stacking backwards from the front
    by.flank.forEach((u, k) => {
      const side = k % 2 === 0 ? 1 : -1, idx = Math.floor(k / 2);
      const row = idx % 2, col = Math.floor(idx / 2);
      const y = A.depth / 2 + side * (A.depth / 2 - 0.85 - row * 1.0);
      out.push({ uid: u.uid, x: Math.max(minX, F.frontX - 0.4 - col * 1.0), y });
    });
    if (team === 'e') for (const p of out) p.x = A.width - p.x;
    return out;
  }

  // ------------------------------------------------------------------ BATTLE STATE
  // rosters: [{uid, type, level}]
  function createBattle(pRoster, eRoster, cfg) {
    cfg = cfg || CONFIG;
    const st = { cfg, t: 0, units: [], projectiles: [], events: [], winner: null, nextId: 1 };
    const cap = Math.floor(cfg.arena.maxSimultaneousUnits / 2);
    for (const [team, roster] of [['p', pRoster], ['e', eRoster]]) {
      const list = roster.slice(0, cap);
      const pos = formation(list, team, cfg);
      const map = {}; for (const p of pos) map[p.uid] = p;
      for (const r of list) {
        const s = Units.unitStats(r.type, r.level, cfg);
        const p = map[r.uid];
        st.units.push({
          id: st.nextId++, srcUid: r.uid, team, type: r.type, st: s,
          hp: s.hp, maxHp: s.hp, x: p.x, y: p.y, z: 0, vx: 0, vy: 0, vz: 0,
          mx: 0, my: 0, facing: team === 'p' ? 1 : -1, radius: s.radius, mass: s.mass,
          alive: true, target: null, retarget: Math.random() * 0.2, cd: 0.25 + Math.random() * 0.5,
          atkT: 0, pending: null, hitFlash: 0, dashCd: 0.6 + Math.random(), dashT: 0, dashBuff: 0,
          deadT: 0, spin: 0, rot: 0, walk: Math.random() * 6, kills: 0,
        });
      }
    }
    return st;
  }

  const dist2 = (a, b) => (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);

  function pickTarget(st, u, enemies) {
    const b = u.st.behavior;
    let best = null, bestS = Infinity;
    for (const e of enemies) {
      const d = Math.sqrt(dist2(u, e));
      let s = d;
      if (b === 'assassin') {
        s += (u.st.targetBias && u.st.targetBias[e.type]) || 0;
        s += (e.hp / e.maxHp) * 1.5; // finish off weakened targets
      } else if (b === 'giant') {
        let cluster = 0;
        for (const o of enemies) if (o !== e && dist2(o, e) < u.st.aoeRadius * u.st.aoeRadius) cluster++;
        s -= cluster * 0.9;
      } else if (e.st.behavior === 'tank' && d < (e.st.tauntRadius || 0) + 1.2) {
        s -= 1.4; // knights draw attention ("protect")
      }
      if (b === 'ranged' && e.st.behavior === 'assassin' && d < 3) s -= 1.5; // shoot the threat
      if (s < bestS) { bestS = s; best = e; }
    }
    return best;
  }

  function applyHit(st, src, tgt, dmg, kb, dirx, diry, heavy) {
    if (!tgt.alive) return;
    const bonus = src.st.bonusVs && src.st.bonusVs[tgt.type];
    if (bonus) dmg = Math.round(dmg * bonus);
    tgt.hp -= dmg;
    tgt.hitFlash = 0.14;
    const m = Math.max(0.6, tgt.mass);
    const resist = tgt.st.behavior === 'tank' ? 0.6 : 1;
    const imp = (kb * resist) / Math.sqrt(m);
    tgt.vx += dirx * imp; tgt.vy += diry * imp;
    if (heavy) tgt.vz = Math.max(tgt.vz, imp * 0.8);
    st.events.push({ type: 'hit', x: tgt.x, y: tgt.y, z: tgt.z, team: tgt.team, heavy: !!heavy, dmg, src: src.type });
    if (tgt.hp <= 0) {
      tgt.hp = 0; tgt.alive = false; tgt.deadT = 0;
      src.kills++;
      const fly = 2.5 + kb * 0.9;
      tgt.vx = dirx * fly + (Math.random() - 0.5) * 1.5; tgt.vy = diry * fly + (Math.random() - 0.5) * 1.5;
      tgt.vz = 3.5 + kb * 0.7 + Math.random() * 2;
      tgt.spin = (Math.random() < 0.5 ? -1 : 1) * (6 + kb * 1.5);
      st.events.push({ type: 'death', x: tgt.x, y: tgt.y, team: tgt.team, unit: tgt.type, heavy: !!heavy });
    }
  }

  function resolveAttack(st, u, enemies) {
    const t = u.pending.target;
    const s = u.st;
    if (s.behavior === 'ranged') {
      if (!t.alive) return;
      const d = Math.sqrt(dist2(u, t));
      st.projectiles.push({ kind: 'arrow', src: u, target: t, sx: u.x + u.facing * 0.25, sy: u.y, sz: 0.7,
        tx: t.x, ty: t.y, t: 0, dur: Math.max(0.18, d / s.arrowSpeed), arc: 0.6 + d * s.arrowArc, dmg: s.dmg, kb: s.knockback, team: u.team });
      st.events.push({ type: 'shoot', x: u.x, y: u.y, team: u.team });
      return;
    }
    if (s.behavior === 'giant') {
      const cx = t.alive ? t.x : u.x + u.facing * s.range, cy = t.alive ? t.y : u.y;
      const ax = (u.x + cx) / 2 + (cx - u.x) * 0.3, ay = (u.y + cy) / 2 + (cy - u.y) * 0.3;
      st.events.push({ type: 'slam', x: ax, y: ay, r: s.aoeRadius, team: u.team });
      for (const e of enemies) {
        if (!e.alive) continue;
        const dx = e.x - ax, dy = e.y - ay, d = Math.hypot(dx, dy);
        if (d <= s.aoeRadius + e.radius) {
          const n = d > 0.01 ? 1 / d : 0;
          const fall = 1 - 0.35 * Math.min(1, d / (s.aoeRadius + e.radius));
          applyHit(st, u, e, Math.round(s.dmg * fall), s.knockback * fall, dx * n || u.facing, dy * n, true);
        }
      }
      return;
    }
    if (!t.alive) return;
    const d = Math.sqrt(dist2(u, t));
    if (d > s.range + u.radius + t.radius + 0.6) return; // target slipped away
    let dmg = s.dmg, kb = s.knockback, heavy = false;
    if (u.dashBuff > 0) { dmg = Math.round(dmg * s.dashDamageMult); kb *= 1.8; heavy = true; u.dashBuff = 0; }
    const n = d > 0.01 ? 1 / d : 0;
    applyHit(st, u, t, dmg, kb, (t.x - u.x) * n || u.facing, (t.y - u.y) * n, heavy);
    st.events.push({ type: 'swing', x: u.x, y: u.y, team: u.team, unit: u.type });
  }

  function step(st, dt) {
    if (st.winner) return;
    const cfg = st.cfg, A = cfg.arena;
    st.t += dt;
    const P = [], E = [];
    for (const u of st.units) if (u.alive) (u.team === 'p' ? P : E).push(u);

    // randomized update order keeps the simulation fair for both teams
    for (let i = st.units.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); const tmp = st.units[i]; st.units[i] = st.units[j]; st.units[j] = tmp; }
    for (const u of st.units) {
      if (!u.alive) {
        // ragdoll-ish corpse flight
        u.deadT += dt;
        u.x += u.vx * dt; u.y += u.vy * dt; u.z += u.vz * dt; u.vz -= 22 * dt;
        u.rot += u.spin * dt;
        if (u.z <= 0) {
          u.z = 0;
          if (u.vz < -2) { u.vz = -u.vz * 0.35; u.spin *= 0.5; } else u.vz = 0;
          const k = Math.exp(-4 * dt); u.vx *= k; u.vy *= k; u.spin *= Math.exp(-3 * dt);
        }
        continue;
      }
      const s = u.st;
      const enemies = u.team === 'p' ? E : P;
      u.cd -= dt; u.hitFlash = Math.max(0, u.hitFlash - dt); u.retarget -= dt; u.dashCd -= dt;
      if (u.dashBuff > 0) u.dashBuff -= dt;
      if (!enemies.length) { u.mx = u.my = 0; continue; }
      if (!u.target || !u.target.alive || u.retarget <= 0) {
        u.target = pickTarget(st, u, enemies);
        u.retarget = A.retargetInterval * (0.8 + Math.random() * 0.4);
      }
      const t = u.target;
      const dx = t.x - u.x, dy = t.y - u.y, d = Math.hypot(dx, dy) || 0.001;
      const reach = s.range + u.radius + t.radius;
      if (Math.abs(dx) > 0.05) u.facing = dx > 0 ? 1 : -1;
      let mx = 0, my = 0;

      // attack windup in progress
      if (u.atkT > 0) {
        u.atkT -= dt;
        if (u.pending && u.atkT <= u.pending.release && !u.pending.done) { u.pending.done = true; resolveAttack(st, u, enemies); }
        if (u.atkT <= 0) u.pending = null;
      } else if (u.dashT > 0) {
        u.dashT -= dt;
        mx = (dx / d) * s.dashSpeed; my = (dy / d) * s.dashSpeed;
        if (d <= reach) u.dashT = 0;
      } else {
        // positioning
        if (s.behavior === 'ranged') {
          let near = null, nd = Infinity;
          for (const e of enemies) { const q = dist2(u, e); if (q < nd && e.st.behavior !== 'ranged') { nd = q; near = e; } }
          nd = Math.sqrt(nd);
          if (near && nd < s.kiteDistance && u.cd > 0.15) {
            mx = ((u.x - near.x) / nd) * s.moveSpeed; my = ((u.y - near.y) / nd) * s.moveSpeed;
          } else if (d > reach * 0.95) { mx = (dx / d) * s.moveSpeed; my = (dy / d) * s.moveSpeed; }
        } else if (d > reach * 0.95) {
          if (s.behavior === 'assassin' && u.dashCd <= 0 && d < s.dashRange + reach) {
            u.dashT = 0.42; u.dashCd = s.dashCooldown; u.dashBuff = 0.9;
            st.events.push({ type: 'dash', x: u.x, y: u.y, team: u.team });
          }
          mx = (dx / d) * s.moveSpeed; my = (dy / d) * s.moveSpeed;
          // assassins swing wide around the frontline
          if (s.behavior === 'assassin' && d > 2.5) { const side = u.y < A.depth / 2 ? -1 : 1; my += side * s.moveSpeed * 0.35; }
        }
        if (d <= reach && u.cd <= 0) {
          const wind = s.behavior === 'giant' ? 0.55 : s.behavior === 'ranged' ? 0.28 : s.behavior === 'assassin' ? 0.14 : 0.3;
          const rel = s.behavior === 'giant' ? 0.08 : wind * 0.35;
          u.atkT = wind; u.pending = { target: t, release: rel, done: false };
          u.cd = s.atkInterval * (0.92 + Math.random() * 0.16);
        }
      }
      u.mx = mx; u.my = my;
    }

    // integrate + knockback damping + hop
    const fr = Math.exp(-A.friction * dt);
    for (const u of st.units) {
      if (!u.alive) continue;
      const moving = Math.hypot(u.mx, u.my) > 0.05;
      if (moving) u.walk += dt * (6 + Math.hypot(u.mx, u.my) * 2);
      u.x += (u.mx + u.vx) * dt; u.y += (u.my + u.vy) * dt;
      if (u.z > 0 || u.vz > 0) { u.z += u.vz * dt; u.vz -= 24 * dt; if (u.z <= 0) { u.z = 0; u.vz = 0; } }
      if (u.z <= 0) { u.vx *= fr; u.vy *= fr; }
    }
    // crowd separation (soft physics)
    const alive = st.units.filter((u) => u.alive);
    for (let i = 0; i < alive.length; i++) {
      const a = alive[i];
      for (let j = i + 1; j < alive.length; j++) {
        const b = alive[j];
        const dx = b.x - a.x, dy = b.y - a.y, rr = a.radius + b.radius;
        if (Math.abs(dx) > rr || Math.abs(dy) > rr) continue;
        const d = Math.hypot(dx, dy);
        if (d >= rr) continue;
        const nx = d > 0.0001 ? dx / d : Math.random() - 0.5, ny = d > 0.0001 ? dy / d : Math.random() - 0.5;
        const over = (rr - d) * Math.min(1, A.separationStrength * dt);
        const wa = b.mass / (a.mass + b.mass), wb = a.mass / (a.mass + b.mass);
        a.x -= nx * over * wa; a.y -= ny * over * wa; b.x += nx * over * wb; b.y += ny * over * wb;
      }
    }
    for (const u of st.units) {
      if (!u.alive) continue;
      u.x = Math.max(u.radius, Math.min(A.width - u.radius, u.x));
      u.y = Math.max(u.radius * 0.6, Math.min(A.depth - u.radius * 0.6, u.y));
    }
    // projectiles (curved arrows, home in on their target)
    for (const p of st.projectiles) {
      p.t += dt / p.dur;
      if (p.target.alive) { p.tx = p.target.x; p.ty = p.target.y; }
      if (p.t >= 1 && !p.done) {
        p.done = true;
        if (p.target.alive) {
          const dx = p.tx - p.sx, dy = p.ty - p.sy, d = Math.hypot(dx, dy) || 1;
          applyHit(st, p.src, p.target, p.dmg, p.kb, dx / d, dy / d, false);
        } else st.events.push({ type: 'miss', x: p.tx, y: p.ty });
      }
    }
    st.projectiles = st.projectiles.filter((p) => !p.done);

    // outcome
    let pa = 0, ea = 0;
    for (const u of st.units) if (u.alive) (u.team === 'p' ? pa++ : ea++);
    if (!pa || !ea) st.winner = !pa && !ea ? 'draw' : pa ? 'p' : 'e';
    else if (st.t >= A.maxBattleDuration) {
      const frac = (team) => { let h = 0, m = 0; for (const u of st.units) if (u.team === team) { m += u.maxHp; h += Math.max(0, u.hp); } return m ? h / m : 0; };
      const fp = frac('p'), fe = frac('e');
      st.winner = fp === fe ? 'draw' : fp > fe ? 'p' : 'e';
      st.timeout = true;
    }
  }

  const api = { formation, createBattle, step, ROLE_ORDER };
  if (typeof module !== 'undefined' && module.exports) module.exports = api;
  else root.Battle = api;
})(this);
