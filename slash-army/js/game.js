// SLASH ARMY — game flow: deck screen, match/round/turn state machine, input, HUD and render loop.
(function () {
  const C = CONFIG;
  const $ = (id) => document.getElementById(id);
  const S = FX.Sound;
  const UNIT_ICON = {}; // `${type}-${team}` -> canvas

  // ================================================================== profile & deck screen
  let profile = Units.loadProfile(C);

  function portrait(type, team, size, scale) {
    const key = `${type}-${team}-${size}`;
    if (UNIT_ICON[key]) return UNIT_ICON[key];
    const cv = document.createElement('canvas'); const d = 2;
    cv.width = size * d; cv.height = size * d;
    const ctx = cv.getContext('2d'); ctx.scale(d, d);
    const big = type === 'giant';
    const k = (scale || 1) * size / (big ? 100 : 62);
    ctx.translate(size / 2 - (big ? 4 : 2) * k, size - 6 * k / (scale || 1)); ctx.scale(k, k);
    drawUnitBody(ctx, type, team, { walk: 0 });
    UNIT_ICON[key] = cv; return cv;
  }
  function blit(target, src) { const ctx = target.getContext('2d'); target.width = src.width; target.height = src.height; ctx.drawImage(src, 0, 0); }

  function renderDeck() {
    $('coins').textContent = profile.coins;
    $('deckPower').textContent = Units.deckPower(profile.deck, profile.levels, C);
    $('record').textContent = `Record: ${profile.wins}W – ${profile.losses}L`;
    const wrap = $('cards'); wrap.innerHTML = '';
    const maxes = { hp: 0, dps: 0, moveSpeed: 0, range: 0 };
    for (const id in C.units) { const s = Units.unitStats(id, C.progression.maxLevel, C); maxes.hp = Math.max(maxes.hp, s.hp); maxes.dps = Math.max(maxes.dps, s.dmg / s.atkInterval); maxes.moveSpeed = Math.max(maxes.moveSpeed, s.moveSpeed); maxes.range = Math.max(maxes.range, s.range); }
    for (const color of C.colorOrder) {
      const id = profile.deck[color], lv = profile.levels[id], st = Units.unitStats(id, lv, C), nx = lv < C.progression.maxLevel ? Units.unitStats(id, lv + 1, C) : null;
      const col = C.colors[color], cost = Units.upgradeCost(id, lv, C);
      const card = document.createElement('div'); card.className = 'card'; card.style.setProperty('--c', col.hex);
      const statRow = (lab, v, max, nv, fmt) => `<div class="stat"><b>${lab}</b><span class="sb"><i style="width:${Math.min(100, (v / max) * 100)}%"></i></span><span>${fmt(v)}${nv != null && fmt(nv) !== fmt(v) ? `<span class="up">▲</span>` : ''}</span></div>`;
      const f0 = (v) => String(Math.round(v)), f1 = (v) => v.toFixed(1);
      card.innerHTML = `<div class="slot">${col.name}</div><div class="rar" style="color:${C.progression.rarityColors[st.rarity]}">${st.rarity.toUpperCase()}</div>
        <canvas></canvas><div class="nm">${st.name}</div><div class="lv">LEVEL ${lv}${lv >= C.progression.maxLevel ? ' (MAX)' : ''}</div><div class="role">${st.role}</div>
        ${statRow('HP', st.hp, maxes.hp, nx && nx.hp, f0)}
        ${statRow('DPS', st.dmg / st.atkInterval, maxes.dps, nx && nx.dmg / nx.atkInterval, f0)}
        ${statRow('DMG', st.dmg, 120, nx && nx.dmg, f0)}
        ${statRow('SPD', st.moveSpeed, maxes.moveSpeed, null, f1)}
        ${statRow('RNG', st.range, maxes.range, null, f1)}
        <div class="cost"><i></i>Spawn: ${st.spawnCost} ${col.name}</div>
        <div class="sp">${st.special}</div>
        <button class="gold-btn">${cost == null ? 'MAXED' : `UPGRADE <span class="coin"></span>${cost}`}</button>
        <div class="alt">${C.deckSlots[color].length > 1 ? 'Tap to swap unit' : 'More ' + col.name.toLowerCase() + ' units coming soon'}</div>`;
      blit(card.querySelector('canvas'), portrait(id, 'p', 84, 1));
      const b = card.querySelector('button');
      b.disabled = cost == null || profile.coins < cost;
      b.onclick = () => {
        S.init();
        if (cost == null || profile.coins < cost) return;
        profile.coins -= cost; profile.levels[id] = lv + 1; Units.saveProfile(profile); S.upgrade(); renderDeck();
      };
      // future: alternative units per color slot
      if (C.deckSlots[color].length > 1) card.onclick = (e) => { if (e.target.closest('button')) return; const l = C.deckSlots[color]; profile.deck[color] = l[(l.indexOf(id) + 1) % l.length]; Units.saveProfile(profile); renderDeck(); };
      wrap.appendChild(card);
    }
    for (const b of $('diff').querySelectorAll('button')) b.classList.toggle('on', b.dataset.d === profile.difficulty);
  }
  $('diff').onclick = (e) => { const d = e.target.dataset && e.target.dataset.d; if (!d) return; profile.difficulty = d; Units.saveProfile(profile); S.click(); renderDeck(); };
  $('playBtn').onclick = () => { S.init(); S.click(); startMatch(); };

  function show(id) { for (const s of document.querySelectorAll('.screen')) s.classList.toggle('on', s.id === id); }

  // ================================================================== match state
  const arena = new ArenaView($('arena'));
  const board = new Board(C);
  const boardFx = new FX.Particles(), boardText = new FX.Floaters();
  let G = null;
  let uidSeq = 1;

  function makePlayer(deck, levels) {
    const bars = {}, costs = {}, counts = {};
    for (const c of C.colorOrder) { bars[c] = 0; costs[c] = Units.unitStats(deck[c], levels[deck[c]], C).spawnCost; counts[c] = 0; }
    return { deck, levels, roster: [], bars, costs, counts, totalUnits: 0, totalMaterial: 0, roundMaterial: 0 };
  }

  function startMatch() {
    const bot = Units.makeBotDeck(profile, C);
    G = {
      difficulty: profile.difficulty, round: 0, wins: { p: 0, e: 0 }, phase: 'idle',
      P: { p: makePlayer(Object.assign({}, profile.deck), Object.assign({}, profile.levels)), e: makePlayer(bot.deck, bot.levels) },
      order: [], turnIdx: 0, active: null, timers: [], lastLoser: null, battle: null, speed: 1,
      trail: [], drag: null, slashLine: null, botSwipe: null, resolveT: 0,
    };
    arena.clearDisplay(); arena.mode = 'prep'; arena.battle = null;
    $('game').classList.remove('battle');
    $('resultOv').classList.remove('on');
    show('game');
    buildBars();
    startRound();
  }

  // simple timer queue driven by the game loop (pauses with the tab)
  function after(sec, fn) { G.timers.push({ t: sec, fn }); }

  function startRound() {
    G.phase = 'intro';
    G.turnIdx = 0; G.active = null; G.drag = null; G.trail = []; G.order = []; G.turnLabel = null; G.knife = null;
    updateTurnUi();
    for (const k of ['p', 'e']) G.P[k].roundMaterial = 0;
    board.generate(G.round);
    board.onCollect = onCollect;
    // persistent armies return at full health in formation
    arena.mode = 'prep'; arena.battle = null; arena.targetTilt = 0.62;
    arena.clearDisplay();
    arena.syncRoster('p', G.P.p.roster, true); arena.syncRoster('e', G.P.e.roster, true);
    if (G.P.p.roster.length + G.P.e.roster.length) S.spawn(2);
    updateHud();
    if (G.round === 0) coinFlip((first) => beginSlicing(first));
    else {
      const first = G.lastLoser;
      banner('FIRST SLASH ADVANTAGE', first === 'p' ? 'You lost the last round — you slash first!' : 'Enemy lost the last round — they slash first', first === 'p' ? 'blue' : 'red');
      after(1.7, () => beginSlicing(first));
    }
  }

  function coinFlip(cb) {
    const first = Math.random() < 0.5 ? 'p' : 'e';
    const ov = $('coinOv'), coin = $('coin3d'), res = $('coinRes');
    res.textContent = ''; coin.style.transition = 'none'; coin.style.transform = 'rotateY(0deg)';
    ov.classList.add('on');
    void coin.offsetWidth;
    coin.style.transition = '';
    S.whoosh();
    requestAnimationFrame(() => { coin.style.transform = `rotateY(${1800 + (first === 'e' ? 180 : 0)}deg)`; });
    after(2.1, () => { res.textContent = first === 'p' ? 'YOU SLASH FIRST!' : 'ENEMY SLASHES FIRST!'; res.style.color = first === 'p' ? '#7ab8ff' : '#ff8080'; S.coin(); });
    after(3.2, () => { ov.classList.remove('on'); cb(first); });
  }

  function beginSlicing(first) {
    const second = first === 'p' ? 'e' : 'p';
    G.order = [];
    for (let i = 0; i < C.match.slicesPerPlayer; i++) G.order.push(first, second);
    G.turnIdx = 0;
    nextTurn();
  }

  function nextTurn() {
    if (G.turnIdx < G.order.length && !board.hasSliceable()) {
      // nothing left worth slicing: remaining slices are skipped
      boardText.add(bw / 2, bh * 0.45, 'BOARD CLEARED!', '#ffe066', { size: 22, life: 1.6 });
      G.turnIdx = G.order.length;
    }
    if (G.turnIdx >= G.order.length) { startBattle(); return; }
    G.active = G.order[G.turnIdx];
    G.phase = 'slicing';
    updateTurnUi();
    if (G.active === 'p') {
      $('hint').classList.toggle('on', G.round === 0 && G.turnIdx < 2);
    } else {
      $('hint').classList.remove('on');
      G.phase = 'botThink'; G.botT = 0;
      G.botGen = Bot.chooseCutGen(board, G.P.e, G.P.p, G.round, G.difficulty, C);
    }
  }

  // bot "thinks" (forward-simulates candidate cuts, spread over frames), then swipes visibly
  function botThink(dt) {
    G.botT += dt;
    if (G.botGen) {
      const t0 = performance.now();
      while (performance.now() - t0 < 6) { const r = G.botGen.next(); if (r.done) { G.botCut = r.value; G.botGen = null; break; } }
    }
    if (!G.botGen && G.botT >= C.bot.thinkTime) {
      const cut = G.botCut; G.botCut = null;
      if (!cut) { G.turnIdx = G.order.length; nextTurn(); return; } // nothing cuttable
      G.botSwipe = { A: cut.A, B: cut.B, t: 0, dur: C.bot.swipeDuration };
      G.phase = 'botSwipe'; S.whoosh();
    }
  }

  // Start a slice: the knife sits at A and travels to B, cutting each fruit as it reaches it.
  function doSlice(A, B) {
    const len = Math.hypot(B.x - A.x, B.y - A.y);
    const d = { x: (B.x - A.x) / len, y: (B.y - A.y) / len };
    // order the fruits along the blade path (parameter t in 0..1 at the piece centre)
    const plan = board.pieces.filter((p) => BoardGeom.segCrossings(board.worldPts(p), A, B) >= 2).map((p) => {
      const c = p.body.getPosition();
      return { id: p.id, t: Math.max(0, Math.min(1, ((c.x - A.x) * d.x + (c.y - A.y) * d.y) / len)) };
    }).sort((x, y) => x.t - y.t);
    G.knife = { A, B, t: 0, dur: Math.max(0.14, Math.min(0.4, len / C.bot.knifeSpeed)), plan, cuts: 0 };
    G.phase = 'knife';
    G.turnIdx++;
    updateTurnUi(true);
    S.slash();
  }

  function knifeStep(dt) {
    const K = G.knife, cam = boardCam();
    K.t += dt;
    const k = Math.min(1, K.t / K.dur);
    const x = K.A.x + (K.B.x - K.A.x) * k, y = K.A.y + (K.B.y - K.A.y) * k;
    G.trail.push({ x: cam.ox + x * cam.scale, y: cam.oy - y * cam.scale, t: 0 });
    while (K.plan.length && K.plan[0].t <= k) {
      const id = K.plan.shift().id;
      const res = board.slice(K.A, K.B, (p) => p.id === id);
      if (!res.cuts) continue;
      K.cuts += res.cuts;
      board.onSlice(res, K.A, K.B);
      S.cut();
      for (let i = 0; i < res.pieces.length; i += 2) {
        const p = res.pieces[i], col = C.colors[p.color], pos = p.body.getPosition();
        boardFx.burst(cam.ox + pos.x * cam.scale, cam.oy - pos.y * cam.scale, [col.hex, col.light, '#ffffff'], 16, { speed: 220, life: 0.5, size: 4, shape: 'spark', gravity: 300 });
      }
    }
    if (k >= 1) {
      const A = K.A, B = K.B;
      if (K.cuts >= 2) boardText.add(cam.ox + ((A.x + B.x) / 2) * cam.scale, cam.oy - ((A.y + B.y) / 2) * cam.scale - 10, K.cuts >= 3 ? `MULTI-SLASH x${K.cuts}!` : 'DOUBLE SLASH!', '#ffffff', { size: 16 });
      G.slashLine = { A, B, t: 0 };
      G.knife = null;
      G.phase = 'resolving'; G.resolveT = 0;
    }
  }

  // grinder callback: material always belongs to the ACTIVE player
  function onCollect(piece, verts, x) {
    if (!G || !G.active) return;
    const who = G.active, pl = G.P[who], color = piece.color, col = C.colors[color];
    const amt = piece.material;
    pl.bars[color] += amt; pl.totalMaterial += amt; pl.roundMaterial += amt;
    const cam = boardCam();
    const sx = cam.ox + x * cam.scale, sy = cam.oy - board.grinderTop * cam.scale;
    boardText.add(sx, sy - 24, `+${Math.max(1, Math.round(amt))} ${col.name}`, col.light, { size: 15 + Math.min(8, amt / 8) });
    S.grind(amt);
    flyOrb(sx, sy, who, color);
    // spawn every unit the bar can afford, keep the remainder
    const type = pl.deck[color], cost = pl.costs[color];
    let n = 0;
    while (pl.bars[color] >= cost - 1e-6) {
      pl.bars[color] -= cost; if (pl.bars[color] < 1e-6) pl.bars[color] = 0;
      pl.roster.push({ uid: uidSeq++, type, level: pl.levels[type] });
      pl.counts[color]++; pl.totalUnits++; n++;
    }
    if (n) {
      arena.syncRoster(who, pl.roster, true);
      const P = arena.proj();
      const name = C.units[type].name.toUpperCase() + (n > 1 ? 'S' : '');
      arena.floaters.add(P.X(who === 'p' ? C.arena.width * 0.27 : C.arena.width * 0.73), P.Y(C.arena.depth * 0.35), `+${n} ${name}!`, col.light, { size: 20, life: 1.5, vy: -30 });
      S.spawn(n);
      { const el = barEls[who === 'p' ? color : 'e-' + color]; el.root.classList.remove('pulse'); void el.root.offsetWidth; el.root.classList.add('pulse'); }
    }
    updateHud();
  }

  function flyOrb(sx, sy, who, color) {
    const app = $('app').getBoundingClientRect(), bw = $('boardWrap').getBoundingClientRect();
    const target = (who === 'p' ? barEls[color] : barEls['e-' + color]).root.getBoundingClientRect();
    const o = document.createElement('div'); o.className = 'orb';
    o.style.background = C.colors[color].hex; o.style.color = C.colors[color].hex;
    o.style.left = bw.left - app.left + sx - 7 + 'px'; o.style.top = bw.top - app.top + sy - 7 + 'px';
    $('game').appendChild(o);
    requestAnimationFrame(() => requestAnimationFrame(() => {
      o.style.transform = `translate(${target.left + target.width / 2 - (bw.left + sx)}px,${target.top + target.height / 2 - (bw.top + sy)}px) scale(.6)`;
      o.style.opacity = '0.2';
    }));
    setTimeout(() => o.remove(), 650);
  }

  // ================================================================== battle phase
  function startBattle() {
    G.phase = 'battleIntro'; G.active = null;
    updateTurnUi();
    $('hint').classList.remove('on');
    $('game').classList.add('battle');
    arena.targetTilt = 0.95;
    const pN = G.P.p.roster.length, eN = G.P.e.roster.length;
    S.horn();
    banner('BATTLE!', `${pN} vs ${eN} units`, null);
    after(1.4, () => {
      G.battle = Battle.createBattle(G.P.p.roster, G.P.e.roster, C);
      arena.battle = G.battle; arena.mode = 'battle';
      G.phase = 'battle'; G.battleEnd = null;
      if (!pN || !eN) {
        // an empty army cannot fight: the other side wins; if both empty, more material this round wins
        let w = !pN && !eN ? (G.P.p.roundMaterial === G.P.e.roundMaterial ? (Math.random() < 0.5 ? 'p' : 'e') : G.P.p.roundMaterial > G.P.e.roundMaterial ? 'p' : 'e') : pN ? 'p' : 'e';
        G.battle.winner = w; G.battle.forfeit = true;
      }
    });
  }

  function endRound(winner) {
    G.phase = 'roundEnd';
    G.wins[winner]++;
    G.lastLoser = winner === 'p' ? 'e' : 'p';
    updateHud();
    if (winner === 'p') { banner('ROUND WON!', G.battle.timeout ? 'Time up — more health remaining' : G.battle.forfeit ? 'The enemy had no army' : 'Your army stands victorious', 'blue'); S.win(); }
    else { banner('ROUND LOST', G.battle.timeout ? 'Time up — enemy had more health' : G.battle.forfeit ? 'You had no army' : 'Your army was defeated', 'red'); S.lose(); }
    after(2.4, () => {
      if (G.wins.p >= C.match.roundsToWin || G.wins.e >= C.match.roundsToWin || G.round + 1 >= C.match.maxRounds) { endMatch(); return; }
      G.round++;
      $('game').classList.remove('battle');
      G.battle = null;
      after(0.6, startRound);
    });
  }

  function endMatch() {
    G.phase = 'over';
    const won = G.wins.p > G.wins.e;
    const pr = C.progression;
    const coins = (won ? pr.coinsWinBase : pr.coinsLossBase) + G.wins.p * pr.coinsPerRoundWon;
    profile.coins += coins; if (won) profile.wins++; else profile.losses++;
    Units.saveProfile(profile);
    const P = G.P.p, E = G.P.e;
    const ov = $('resultOv');
    const byType = (pl) => C.colorOrder.map((c) => `${pl.counts[c]}`).join(' / ');
    ov.innerHTML = `<div class="result ${won ? 'win' : 'lose'}"><h1>${won ? 'VICTORY!' : 'DEFEAT!'}</h1>
      <div class="score"><span class="p">${G.wins.p}</span> – <span class="e">${G.wins.e}</span></div>
      <table><tr><th></th><th style="color:#7ab8ff">YOU</th><th style="color:#ff8080">ENEMY</th></tr>
      <tr><td>Units generated</td><td>${P.totalUnits}</td><td>${E.totalUnits}</td></tr>
      <tr><td>Kn / Ar / As / Gi</td><td>${byType(P)}</td><td>${byType(E)}</td></tr>
      <tr><td>Material collected</td><td>${Math.round(P.totalMaterial)}</td><td>${Math.round(E.totalMaterial)}</td></tr></table>
      <div class="coins"><span class="coin" style="width:22px;height:22px"></span>+${coins} coins</div>
      <div class="btns"><button class="green-btn" id="againBtn">PLAY AGAIN</button><button class="blue-btn" id="backBtn">BACK TO DECK</button></div></div>`;
    ov.classList.add('on');
    if (won) S.win(); else S.lose();
    $('againBtn').onclick = () => { S.click(); startMatch(); };
    $('backBtn').onclick = () => { S.click(); G = null; renderDeck(); show('deck'); };
  }

  $('quitBtn').onclick = () => { if (!G || !confirm('Quit this match?')) return; G = null; $('coinOv').classList.remove('on'); renderDeck(); show('deck'); };
  $('speedBtn').onclick = () => { if (!G) return; G.speed = G.speed === 1 ? 2 : G.speed === 2 ? 3 : 1; $('speedBtn').textContent = `▶▶ x${G.speed}`; };

  // ================================================================== HUD
  const barEls = {};
  function buildBars() {
    const wrap = $('bars'); wrap.innerHTML = '';
    const ebars = $('eBars'); ebars.innerHTML = '';
    for (const c of C.colorOrder) {
      const col = C.colors[c], type = G.P.p.deck[c];
      const el = document.createElement('div'); el.className = 'bar';
      el.style.setProperty('--c', col.hex); el.style.setProperty('--l', col.light);
      el.innerHTML = `<div class="row"><div class="ic"><canvas></canvas><div class="cnt">x0</div></div><div class="nm">${C.units[type].name}<small><span style="color:${col.hex}">◆</span>${G.P.p.costs[c]}</small></div></div><div class="track"><div class="fill"></div></div><div class="val">0/${G.P.p.costs[c]}</div>`;
      blit(el.querySelector('canvas'), portrait(type, 'p', 28, 1.05));
      wrap.appendChild(el);
      barEls[c] = { root: el, fill: el.querySelector('.fill'), val: el.querySelector('.val'), cnt: el.querySelector('.cnt') };
      const etype = G.P.e.deck[c];
      const m = document.createElement('div'); m.className = 'eb';
      m.style.setProperty('--c', col.hex); m.style.setProperty('--l', col.light);
      m.innerHTML = `<div class="row"><div class="ic"><canvas></canvas><div class="cnt">x0</div></div><div class="nm">${C.units[etype].name}</div><div class="val">0/${G.P.e.costs[c]}</div></div><div class="track"><div class="fill"></div></div>`;
      blit(m.querySelector('canvas'), portrait(etype, 'e', 22, 1.05));
      ebars.appendChild(m);
      barEls['e-' + c] = { root: m, fill: m.querySelector('.fill'), val: m.querySelector('.val'), cnt: m.querySelector('.cnt') };
    }
  }
  function updateHud() {
    if (!G) return;
    const P = G.P.p, E = G.P.e;
    for (const c of C.colorOrder) {
      const b = barEls[c];
      b.fill.style.width = Math.min(100, (P.bars[c] / P.costs[c]) * 100) + '%';
      b.val.textContent = `${Math.floor(P.bars[c])}/${P.costs[c]}`;
      b.cnt.textContent = 'x' + P.counts[c];
      const m = barEls['e-' + c];
      m.cnt.textContent = 'x' + E.counts[c];
      m.val.textContent = `${Math.floor(E.bars[c])}/${E.costs[c]}`;
      m.fill.style.width = Math.min(100, (E.bars[c] / E.costs[c]) * 100) + '%';
    }
    const alive = (t) => (G.battle ? G.battle.units.filter((u) => u.team === t && u.alive).length + '/' : '');
    $('pCount').textContent = `⚔ ${alive('p')}${P.roster.length}`;
    $('eCount').textContent = `⚔ ${alive('e')}${E.roster.length}`;
    [...$('pWins').children].forEach((i, k) => i.classList.toggle('on', k < G.wins.p));
    [...$('eWins').children].forEach((i, k) => i.classList.toggle('on', k < G.wins.e));
    const ph = G.phase === 'battle' || G.phase === 'battleIntro' ? 'BATTLE' : G.phase === 'roundEnd' ? 'RESULT' : 'PREPARATION';
    const tl = G.turnLabel && (G.phase === 'slicing' || G.phase === 'botThink' || G.phase === 'botSwipe' || G.phase === 'knife' || G.phase === 'resolving' || G.phase === 'handoff') ? G.turnLabel : null;
    $('roundBox').className = 'round' + (tl ? ' ' + tl.cls : '');
    $('roundBox').innerHTML = `ROUND ${G.round + 1}<small class="${tl ? tl.cls : ''}">${tl ? tl.text : ph}</small>`;
  }
  function updateTurnUi(resolving) {
    if (!G) return;
    const used = { p: 0, e: 0 };
    for (let i = 0; i < Math.min(G.turnIdx, G.order.length); i++) used[G.order[i]]++;
    for (const t of ['p', 'e']) $(t + 'Slices').innerHTML = G.order.length ? [0, 1, 2].slice(0, C.match.slicesPerPlayer).map((i) => `<i class="${i >= used[t] ? 'on' : ''}"></i>`).join('') : '';
    const a = G.active;
    G.turnLabel = a ? { cls: a, text: resolving ? (a === 'p' ? 'GRINDING…' : 'ENEMY GRINDING…') : a === 'p' ? `YOUR SLASH ${used.p + 1}/${C.match.slicesPerPlayer}` : `ENEMY SLASH ${used.e + 1}/${C.match.slicesPerPlayer}` } : null;
    updateHud();
  }

  let bannerTimer = null;
  function banner(text, sub, cls) {
    const b = $('banner');
    b.className = 'banner' + (cls ? ' ' + cls : '');
    b.querySelector('.t').textContent = text; b.querySelector('.s').textContent = sub || '';
    void b.offsetWidth; b.classList.add('on');
    clearTimeout(bannerTimer); bannerTimer = setTimeout(() => b.classList.remove('on'), 1700);
  }

  // ================================================================== input (swipe to slash)
  const boardCanvas = $('board'), bctx = boardCanvas.getContext('2d');
  let bw = 1, bh = 1, dpr = 1;
  function boardCam() {
    // fill (almost) the full width; only fall back to height-fit on very short screens
    const W = C.board.width, top = C.board.height + 0.3, bot = -0.9;
    const scale = Math.min(bw / (W + 0.24), bh / (top - bot));
    return { scale, ox: (bw - W * scale) / 2, oy: bh + bot * scale };
  }
  const toWorld = (sx, sy) => { const c = boardCam(); return { x: (sx - c.ox) / c.scale, y: (c.oy - sy) / c.scale }; };
  const evPos = (e) => { const r = boardCanvas.getBoundingClientRect(); return { x: e.clientX - r.left, y: e.clientY - r.top }; };
  boardCanvas.addEventListener('pointerdown', (e) => {
    S.init();
    if (!G || G.phase !== 'slicing' || G.active !== 'p') return;
    boardCanvas.setPointerCapture && boardCanvas.setPointerCapture(e.pointerId);
    const p = evPos(e);
    G.drag = { start: p, cur: p, id: e.pointerId };
    G.trail = [];
    $('hint').classList.remove('on');
  });
  boardCanvas.addEventListener('pointermove', (e) => {
    if (!G || !G.drag || e.pointerId !== G.drag.id) return;
    G.drag.cur = evPos(e);
  });
  const endDrag = (e) => {
    if (!G || !G.drag || e.pointerId !== G.drag.id) return;
    const d = G.drag; G.drag = null;
    if (G.phase !== 'slicing' || G.active !== 'p') return;
    const A = toWorld(d.start.x, d.start.y), B = toWorld(d.cur.x, d.cur.y);
    if (Math.hypot(B.x - A.x, B.y - A.y) < C.board.minSwipeLength) return; // a tap is not a slash
    if (board.countCuts(A, B) === 0) { // a miss does not use up the slice
      G.slashLine = { A, B, t: 0.12 }; S.whoosh();
      boardText.add(bw / 2, (d.start.y + d.cur.y) / 2, 'MISS – slice through a fruit!', '#ffffff', { size: 15 });
      return;
    }
    doSlice(A, B);
  };
  boardCanvas.addEventListener('pointerup', endDrag);
  boardCanvas.addEventListener('pointercancel', (e) => { if (G && G.drag && e.pointerId === G.drag.id) G.drag = null; });

  // ================================================================== loop
  function fit(canvas, wrap) {
    const r = wrap.getBoundingClientRect(); dpr = Math.min(2, window.devicePixelRatio || 1);
    return { w: Math.max(1, Math.round(r.width)), h: Math.max(1, Math.round(r.height)) };
  }

  function renderBoard(dt) {
    const s = fit(boardCanvas, $('boardWrap'));
    if (s.w !== bw || s.h !== bh || boardCanvas.width !== Math.round(s.w * dpr)) {
      bw = s.w; bh = s.h; boardCanvas.width = Math.round(bw * dpr); boardCanvas.height = Math.round(bh * dpr);
      boardCanvas.style.width = bw + 'px'; boardCanvas.style.height = bh + 'px';
    }
    const ctx = bctx; ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    // backdrop
    const g = ctx.createLinearGradient(0, 0, 0, bh); g.addColorStop(0, '#2b2350'); g.addColorStop(1, '#171230');
    ctx.fillStyle = g; ctx.fillRect(0, 0, bw, bh);
    const cam = boardCam();
    if (board.world) board.render(ctx, cam);
    // dotted aim line (the exact cut path) while dragging / while the bot aims
    if (G && G.drag) drawAim(ctx, G.drag.start, G.drag.cur, cam, false);
    if (G && G.botSwipe) {
      const s = G.botSwipe, k = Math.min(1, s.t / s.dur);
      const a = { x: cam.ox + s.A.x * cam.scale, y: cam.oy - s.A.y * cam.scale };
      const b = { x: a.x + (s.B.x - s.A.x) * k * cam.scale, y: a.y - (s.B.y - s.A.y) * k * cam.scale };
      drawAim(ctx, a, b, cam, true, { x: cam.ox + s.B.x * cam.scale, y: cam.oy - s.B.y * cam.scale });
    }
    if (G && G.knife) { // knife travelling along the line; dots ahead of it are still to be cut
      const K = G.knife, k = Math.min(1, K.t / K.dur);
      const a = { x: cam.ox + (K.A.x + (K.B.x - K.A.x) * k) * cam.scale, y: cam.oy - (K.A.y + (K.B.y - K.A.y) * k) * cam.scale };
      const b = { x: cam.ox + K.B.x * cam.scale, y: cam.oy - K.B.y * cam.scale };
      drawAim(ctx, a, b, cam, G.active === 'e', b, true);
    }
    // swipe trail (after release)
    if (G && G.trail.length > 1) {
      for (const p of G.trail) p.t += dt;
      G.trail = G.trail.filter((p) => p.t < 0.28);
      const col = G.active === 'e' ? '255,140,140' : '170,215,255';
      for (let i = 1; i < G.trail.length; i++) {
        const a = G.trail[i - 1], b = G.trail[i], k = 1 - b.t / 0.28;
        ctx.strokeStyle = `rgba(${col},${k * 0.9})`; ctx.lineWidth = 2 + k * 9; ctx.lineCap = 'round';
        ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
        ctx.strokeStyle = `rgba(255,255,255,${k})`; ctx.lineWidth = 1 + k * 3;
        ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
      }
    }
    // bright slash line (the actual straight cut)
    if (G && G.slashLine) {
      const L = G.slashLine; L.t += dt;
      const k = 1 - L.t / 0.3;
      if (k <= 0) G.slashLine = null;
      else {
        const a = { x: cam.ox + L.A.x * cam.scale, y: cam.oy - L.A.y * cam.scale }, b = { x: cam.ox + L.B.x * cam.scale, y: cam.oy - L.B.y * cam.scale };
        ctx.save(); ctx.shadowColor = '#fff'; ctx.shadowBlur = 16 * k;
        ctx.strokeStyle = `rgba(255,255,255,${k})`; ctx.lineWidth = 5 * k + 1; ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke(); ctx.restore();
      }
    }
    boardFx.update(dt); boardText.update(dt);
    boardFx.render(ctx); boardText.render(ctx);
    // dim the board while it is not your turn
    if (G && G.active === 'e' && G.phase !== 'resolving') { ctx.fillStyle = 'rgba(40,0,0,.12)'; ctx.fillRect(0, 0, bw, bh); }
  }

  // white dots along the cut path, with the knife at the START of the line pointing where it will cut
  function drawAim(ctx, a, b, cam, enemy, dirTo, cutting) {
    const tgt = dirTo || b;
    const dx = b.x - a.x, dy = b.y - a.y, len = Math.hypot(dx, dy);
    const ang = Math.atan2(tgt.y - a.y, tgt.x - a.x), s = Math.max(0.8, cam.scale / 34);
    if (len < 4) { drawKnife(ctx, a.x, a.y, ang, s, enemy); return; }
    const gap = Math.max(9, cam.scale * 0.26), r = Math.max(2.6, cam.scale * 0.075);
    const hits = G ? board.countCuts(toWorld(a.x, a.y), toWorld(b.x, b.y)) : 0;
    ctx.save();
    ctx.shadowColor = 'rgba(0,0,0,.35)'; ctx.shadowBlur = 3; ctx.shadowOffsetY = 1;
    ctx.fillStyle = enemy ? '#ffd0d0' : '#ffffff';
    for (let d = 0; d <= len; d += gap) {
      const k = d / len;
      ctx.beginPath(); ctx.arc(a.x + dx * k, a.y + dy * k, r, 0, 7); ctx.fill();
    }
    ctx.restore();
    drawKnife(ctx, a.x, a.y, ang, s, enemy);
    // how many fruits this cut would slice (shown at the far end of the line)
    if (!enemy && !cutting && hits) {
      ctx.font = '900 13px system-ui,sans-serif'; ctx.textAlign = 'center';
      ctx.lineWidth = 3; ctx.strokeStyle = 'rgba(0,0,0,.6)'; ctx.strokeText(`✂ ${hits}`, b.x, b.y - 12);
      ctx.fillStyle = '#fff'; ctx.fillText(`✂ ${hits}`, b.x, b.y - 12);
    }
  }

  // knife with its blade tip at (x, y), pointing along `ang`; the handle trails behind
  function drawKnife(ctx, x, y, ang, s, enemy) {
    ctx.save(); ctx.translate(x, y); ctx.rotate(ang + Math.PI / 2); ctx.scale(s, s);
    ctx.fillStyle = 'rgba(0,0,0,.18)'; ctx.beginPath(); ctx.ellipse(8, 32, 12, 26, 0.3, 0, 7); ctx.fill();
    ctx.fillStyle = '#f4f6fa'; ctx.strokeStyle = '#9aa3b2'; ctx.lineWidth = 1.5;
    ctx.beginPath(); ctx.moveTo(0, -2); ctx.quadraticCurveTo(13, 8, 9, 30); ctx.lineTo(-7, 30); ctx.lineTo(-7, 6); ctx.closePath(); ctx.fill(); ctx.stroke();
    ctx.fillStyle = '#ff9f1a'; ctx.beginPath(); ctx.ellipse(1, 32, 11, 4.5, 0, 0, 7); ctx.fill();
    ctx.fillStyle = enemy ? '#7a1d1d' : '#d8262f'; ctx.fillRect(-6, 35, 13, 17);
    ctx.fillStyle = '#ffcf4a'; ctx.beginPath(); ctx.arc(0.5, 43, 2.6, 0, 7); ctx.fill();
    ctx.restore();
  }

  let last = performance.now(), hudT = 0;
  function frame(now) {
    const rawDt = Math.min(0.05, (now - last) / 1000); last = now;
    if (G) tick(rawDt);
    if ($('game').classList.contains('on')) {
      // give the slicing board enough height to fill the screen width; the arena takes the rest (24–36%)
      const app = $('app'), H = app.clientHeight, Wd = app.clientWidth, barsH = $('bars').offsetHeight;
      const need = Wd * (C.board.height + 1.2) / (C.board.width + 0.24);
      const arenaPx = Math.max(H * 0.24, Math.min(H * 0.36, H - barsH - need));
      if (Math.abs(arenaPx - (G && G._arenaPx || 0)) > 1) { app.style.setProperty('--arena', Math.round(arenaPx) + 'px'); if (G) G._arenaPx = arenaPx; }
      const s = fit($('arena'), $('arenaWrap'));
      arena.resize(s.w, s.h, dpr);
      const eb = $('eBars');
      arena.topPad = eb.offsetTop + eb.offsetHeight + 4;
      arena.botPad = 8;
      arena.update(rawDt * (G && G.phase === 'battle' ? G.speed : 1));
      arena.render();
      renderBoard(rawDt);
    }
    requestAnimationFrame(frame);
  }

  function tick(dt) {
    // timers
    for (const t of G.timers.slice()) { t.t -= dt; if (t.t <= 0) { G.timers.splice(G.timers.indexOf(t), 1); t.fn(); if (!G) return; } }
    if (G.phase !== 'battle' && G.phase !== 'battleIntro' && G.phase !== 'roundEnd' && board.world) board.update(dt);
    if (G.phase === 'botThink') botThink(dt);
    else if (G.phase === 'botSwipe') {
      const s = G.botSwipe; s.t += dt;
      const k = Math.min(1, s.t / s.dur), cam = boardCam();
      const x = s.A.x + (s.B.x - s.A.x) * k, y = s.A.y + (s.B.y - s.A.y) * k;
      if (k >= 1) { G.botSwipe = null; doSlice(s.A, s.B); } // aimed: now the knife cuts from A to B
    } else if (G.phase === 'knife') {
      knifeStep(dt);
    } else if (G.phase === 'resolving') {
      G.resolveT += dt;
      const B = C.board;
      if ((G.resolveT >= B.settleMinTime && board.isSettled()) || G.resolveT >= B.settleMaxTime) {
        G.phase = 'handoff';
        after(0.3, () => { if (G && G.phase === 'handoff') nextTurn(); });
      }
    } else if (G.phase === 'battle' && G.battle) {
      const steps = G.speed;
      for (let i = 0; i < steps; i++) { if (!G.battle.winner) Battle.step(G.battle, dt * C.arena.timeScale); }
      $('battleTimer').textContent = `${Math.floor(G.battle.t)}s / ${C.arena.maxBattleDuration}s`;
      if (G.battle.winner && G.battleEnd == null) {
        G.battleEnd = 0;
        let w = G.battle.winner;
        if (w === 'draw') w = Math.random() < 0.5 ? 'p' : 'e'; // simultaneous wipe: coin flip
        G.battle.winner = w;
        after(G.battle.forfeit ? 0.6 : 1.4, () => endRound(w));
      }
    }
    hudT -= dt; if (hudT <= 0) { hudT = 0.15; if (G.phase === 'battle') updateHud(); }
  }

  // debug / automation hooks (used by headless smoke tests)
  window.SlashArmy = {
    get state() { return G; }, board, arena,
    toScreen(x, y) { const c = boardCam(); return { x: c.ox + x * c.scale, y: c.oy - y * c.scale }; }, startMatch, doSlice: (A, B) => doSlice(A, B),
    debugArmies(n) { // fill both rosters with a mixed army and jump to battle (testing only)
      const types = ['knight', 'knight', 'archer', 'archer', 'assassin', 'giant'];
      for (const t of ['p', 'e']) { for (let i = 0; i < n; i++) { const ty = types[i % types.length]; G.P[t].roster.push({ uid: uidSeq++, type: ty, level: 1 }); } arena.syncRoster(t, G.P[t].roster, true); }
      G.timers.length = 0; G.turnIdx = G.order.length = 6; startBattle();
    },
    autoPlayerCut() { const c = Bot.chooseCut(board, G.P.p, G.P.e, G.round, 'normal', C); if (c) doSlice(c.A, c.B); else { G.turnIdx = G.order.length; nextTurn(); } },
  };

  renderDeck();
  requestAnimationFrame(frame);
})();
