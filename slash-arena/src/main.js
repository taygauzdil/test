// SLASH ARENA – app bootstrap, screens, match flow and HUD.
import * as THREE from 'three';
import { World, Vec2, Box } from 'planck';
import { CONFIG } from './config.js';
import { CATALOG, SLOTS, SLOT_LABEL, STAT_LABEL, itemStats, upgradeCost, rarityFor, slotItemId, computeStats, heroPower, loadSave, storeSave, defaultSave, addXp, makeBotProfile } from './gear.js';
import { BoardSim } from './boardSim.js';
import { BoardView, COLOR_HEX } from './boardView.js';
import { chooseCut } from './botSlicer.js';
import { Battle, Fighter } from './combat.js';
import { ArenaView } from './arenaView.js';
import { FighterMesh, toonGradient, rarityIndex } from './charMesh.js';
import { FloatText, project } from './fx.js';
import { SFX, unlockAudio, setMuted, isMuted } from './audio.js';

const $ = (id) => document.getElementById(id);
const app = $('app'), canvas = $('gl');
const floats = new FloatText($('fx'));
const RES = CONFIG.resources;
const SLOT_ICON = { weapon: '⚔️', helmet: '🪖', armor: '🛡️', boots: '👢', accessory: '💍' };
const WEAPON_ICON = { sword: '🗡️', hammer: '🔨', spear: '🔱' };
const ease = (t) => t < 0 ? 0 : t > 1 ? 1 : 1 - Math.pow(1 - t, 3);

// ----------------------------------------------------------------- render --
const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true, powerPreference: 'high-performance' });
renderer.setPixelRatio(Math.min(2, window.devicePixelRatio || 1));
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFShadowMap;
renderer.setScissorTest(true);
renderer.outputColorSpace = THREE.SRGBColorSpace;
let W = 0, H = 0;
function resize() {
  const r = app.getBoundingClientRect();
  W = Math.round(r.width); H = Math.round(r.height);
  renderer.setSize(W, H, false);
}
window.addEventListener('resize', resize);
resize();
const rect = (x, y, w, h) => ({ x, y, w, h, gy: H - y - h });

let save = loadSave();
const look = (profile, team) => ({
  team, weapon: profile.weapon,
  tiers: {
    weapon: rarityIndex(profile.levels[profile.weapon]), helmet: rarityIndex(profile.levels.helmet), armor: rarityIndex(profile.levels.armor),
    boots: rarityIndex(profile.levels.boots), accessory: rarityIndex(profile.levels.ring),
  },
});

// ============================================================ HERO VIEW ====
// A single active-ragdoll hero standing on a pedestal (tap to poke!).
class HeroView {
  constructor() {
    this.scene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(30, 1, 0.1, 50);
    this.scene.add(new THREE.HemisphereLight(0xffe8d0, 0x4a3a6a, 1.6));
    const key = new THREE.DirectionalLight(0xfff0dd, 2.2); key.position.set(3, 6, 6); key.castShadow = true;
    key.shadow.mapSize.set(1024, 1024); Object.assign(key.shadow.camera, { left: -3, right: 3, top: 4, bottom: -1 });
    this.scene.add(key);
    const rim = new THREE.DirectionalLight(0xb08cff, 1.5); rim.position.set(-4, 3, -4); this.scene.add(rim);
    const ped = new THREE.Mesh(new THREE.CylinderGeometry(1.25, 1.4, 0.35, 32), new THREE.MeshToonMaterial({ color: 0x5b4a8a, gradientMap: toonGradient() }));
    ped.position.y = -0.175; ped.receiveShadow = true; this.scene.add(ped);
    const top = new THREE.Mesh(new THREE.CylinderGeometry(1.15, 1.15, 0.04, 32), new THREE.MeshToonMaterial({ color: 0x8b74d0, gradientMap: toonGradient() }));
    top.position.y = 0.0; top.receiveShadow = true; this.scene.add(top);
    const glow = new THREE.Mesh(new THREE.RingGeometry(1.2, 1.6, 40), new THREE.MeshBasicMaterial({ color: 0xffcf3d, transparent: true, opacity: 0.25, side: THREE.DoubleSide }));
    glow.rotation.x = -Math.PI / 2; glow.position.y = 0.03; this.scene.add(glow);
    this.glow = glow;
    this.time = 0;
    this.rebuild();
  }
  rebuild() {
    if (this.mesh) { this.scene.remove(this.mesh.root); this.mesh.dispose(); }
    this.world = new World({ gravity: new Vec2(0, CONFIG.combat.gravity) });
    const g = this.world.createBody({ type: 'static' });
    g.createFixture({ shape: new Box(10, 0.5, new Vec2(0, -0.5), 0), friction: 0.9, userData: { ground: true }, filterCategoryBits: 1, filterMaskBits: 0xffff });
    const stats = computeStats(save);
    const stub = { world: this.world, time: 0, emit() {}, resolveHit() {} };
    this.stub = stub;
    this.fighter = new Fighter(stub, { x: 0, facing: 1, team: 'blue', weapon: save.weapon, stats: Object.assign({ energy: 0 }, stats), group: 1 });
    this.fighter.homeX = 0;
    this.mesh = new FighterMesh(look(save, 'blue'));
    this.scene.add(this.mesh.root);
    this.dummy = { x: 50, alive: false };
    for (let i = 0; i < 60; i++) this._step(1 / 60);
  }
  poke() {
    const f = this.fighter;
    f.receiveHit('heavy', { x: Math.random() < 0.5 ? 1 : -1, y: 0.5 }, 3, 'torso');
    f.power = 1; f.powerColor = 0xffcf3d;
  }
  celebrate() { this.fighter.power = 1; this.fighter.powerColor = 0x3ddc84; this.fighter._impulse(0, 4); }
  _step(dt) {
    this.stub.time += dt;
    if (this.fighter.state === 'stagger' && this.fighter.stateT > 0.5) this.fighter.state = 'idle';
    if (this.fighter.state === 'fight') this.fighter.state = 'idle';
    this.fighter.update(dt, this.dummy);
    this.world.step(dt, 8, 3);
  }
  update(dt) {
    this.time += dt;
    this._acc = (this._acc || 0) + dt;
    while (this._acc > 1 / 120) { this._acc -= 1 / 120; this._step(1 / 120); }
    this.mesh.sync(this.fighter, 0);
    const f = this.fighter;
    if (f.flash > 0.01) this.mesh.setEmissive(new THREE.Color(0xffffff), f.flash * 0.6);
    else if (f.power > 0.01) this.mesh.setEmissive(new THREE.Color(f.powerColor || 0xffcf3d), f.power * 0.5);
    else this.mesh.setEmissive(null, 0);
    this.glow.material.opacity = 0.18 + 0.1 * Math.sin(this.time * 2.5);
  }
  render(r) {
    const cam = this.camera;
    cam.aspect = r.w / r.h;
    const fitH = 3.9;  // world height to show
    const dist = 8;
    cam.fov = THREE.MathUtils.radToDeg(2 * Math.atan(Math.max(fitH / 2, 2.2 / cam.aspect) / dist));
    const a = 0.55;
    cam.position.set(Math.sin(a) * dist, 2.0, Math.cos(a) * dist);
    cam.lookAt(0, 1.3, 0);
    cam.updateProjectionMatrix();
    renderer.setViewport(r.x, r.gy, r.w, r.h);
    renderer.setScissor(r.x, r.gy, r.w, r.h);
    renderer.render(this.scene, cam);
  }
}

// ========================================================== HERO SCREEN ====
let selectedSlot = 'weapon';
let heroView = null;
let lastPower = 0;

function renderHero(animate = false) {
  const stats = computeStats(save);
  const pw = heroPower(stats);
  $('coins').textContent = save.coins;
  $('heroLvl').textContent = save.heroLevel;
  const need = CONFIG.hero.xpForLevel(save.heroLevel);
  $('xpFill').style.width = Math.min(100, save.xp / need * 100) + '%';
  $('xpTxt').textContent = `${save.xp} / ${need} XP`;
  const pEl = $('power');
  pEl.textContent = pw;
  if (animate && pw !== lastPower) { pEl.classList.remove('pop'); void pEl.offsetWidth; pEl.classList.add('pop'); }
  lastPower = pw;
  // slots
  const slotHtml = (slot) => {
    const id = slotItemId(save, slot), lvl = save.levels[id], r = rarityFor(lvl);
    const icon = slot === 'weapon' ? WEAPON_ICON[save.weapon] : SLOT_ICON[slot];
    return `<button class="slot ${slot === selectedSlot ? 'sel' : ''}" data-slot="${slot}" style="--rc:${r.color}"><span class="nm">${SLOT_LABEL[slot].toUpperCase()}</span>${icon}<span class="lv">Lv ${lvl}</span></button>`;
  };
  $('slotsL').innerHTML = ['weapon', 'helmet', 'armor'].map(slotHtml).join('');
  $('slotsR').innerHTML = ['boots', 'accessory'].map(slotHtml).join('');
  // stats
  const rows = [
    ['Damage', stats.damage, 'var(--dmg)'], ['Health', stats.health, 'var(--hp)'], ['Stability', stats.stability, 'var(--stab)'],
    ['Energy Bonus', '+' + stats.energyBonus + '%', 'var(--en)'], ['Speed', stats.moveSpeed.toFixed(2), 'var(--spd)'], ['Weapon', CONFIG.weapons[save.weapon].name, 'var(--gold)'],
  ];
  const prev = renderHero.prev || {};
  $('statGrid').innerHTML = rows.map(([k, v, c]) => `<div class="stat" style="--c:${c}"><div class="k">${k}</div><div class="v ${animate && prev[k] !== undefined && prev[k] !== v ? 'up' : ''}">${v}</div></div>`).join('');
  renderHero.prev = Object.fromEntries(rows.map(r => [r[0], r[1]]));
  // detail
  const id = slotItemId(save, selectedSlot), lvl = save.levels[id], r = rarityFor(lvl), def = CATALOG[id];
  const cur = itemStats(id, lvl), nxt = itemStats(id, lvl + 1);
  const cost = upgradeCost(lvl), maxed = lvl >= CONFIG.gear.maxLevel, afford = save.coins >= cost;
  const statLine = Object.keys(cur).map(k => `<span>${STAT_LABEL[k]} <b>+${cur[k]}</b>${maxed ? '' : ` <span class="nx">→ +${nxt[k]}</span>`}</span>`).join('');
  let html = `<div class="drow"><div class="dicon" style="--rc:${r.color}">${selectedSlot === 'weapon' ? WEAPON_ICON[save.weapon] : SLOT_ICON[selectedSlot]}</div>
    <div><div class="dname">${def.name}</div><div class="drar" style="--rc:${r.color}">Lv ${lvl} · ${r.name}</div></div>
    <button class="upbtn ${maxed ? 'max' : afford ? '' : 'no'}" id="upBtn">${maxed ? 'MAX' : `UPGRADE<small><span class="ic coin-ic" style="display:inline-block;width:12px;height:12px;border-radius:50%;vertical-align:-1px"></span> ${cost}</small>`}</button></div>
    <div class="dstats">${statLine}</div>`;
  if (selectedSlot === 'weapon') {
    const bars = { sword: [3, 3, 3, 2], hammer: [1, 5, 5, 2], spear: [3, 3, 1, 5] };
    const bar = (n) => `<div class="bar5">${[0, 1, 2, 3, 4].map(i => `<i class="${i < n ? 'f' : ''}"></i>`).join('')}</div>`;
    html += `<div class="wpick">${['sword', 'hammer', 'spear'].map(w => {
      const b = bars[w];
      return `<button class="wcard ${save.weapon === w ? 'on' : ''}" data-w="${w}"><div class="wn">${WEAPON_ICON[w]} ${CONFIG.weapons[w].name} <span style="font-size:10px;color:var(--mute)">Lv${save.levels[w]}</span></div>
      <div class="bars"><span>SPD</span>${bar(b[0])}<span>DMG</span>${bar(b[1])}<span>KNOCK</span>${bar(b[2])}<span>RANGE</span>${bar(b[3])}</div>
      <div style="font-size:9px;color:var(--gold);margin-top:2px">★ ${CONFIG.specials[w].name}</div></button>`;
    }).join('')}</div>`;
  }
  $('detail').innerHTML = html;
  $('diff').innerHTML = ['easy', 'normal', 'hard'].map(d => `<button data-d="${d}" class="${save.difficulty === d ? 'on' : ''}">${d.toUpperCase()}</button>`).join('');
}

$('hero').addEventListener('click', (ev) => {
  unlockAudio();
  const slot = ev.target.closest('[data-slot]');
  if (slot) { selectedSlot = slot.dataset.slot; SFX.click(); renderHero(); return; }
  const wc = ev.target.closest('[data-w]');
  if (wc) {
    if (save.weapon !== wc.dataset.w) { save.weapon = wc.dataset.w; storeSave(save); heroView.rebuild(); SFX.click(); renderHero(true); }
    return;
  }
  const d = ev.target.closest('[data-d]');
  if (d) { save.difficulty = d.dataset.d; storeSave(save); SFX.click(); renderHero(); return; }
  if (ev.target.closest('#upBtn')) {
    const id = slotItemId(save, selectedSlot), lvl = save.levels[id], cost = upgradeCost(lvl);
    if (lvl >= CONFIG.gear.maxLevel) return;
    if (save.coins < cost) { SFX.deny(); const b = $('upBtn'); b.classList.remove('shake'); void b.offsetWidth; b.classList.add('shake'); return; }
    const oldTier = rarityIndex(lvl);
    save.coins -= cost; save.levels[id]++;
    storeSave(save);
    SFX.upgrade();
    if (rarityIndex(save.levels[id]) !== oldTier) heroView.rebuild();
    heroView.celebrate();
    renderHero(true);
    const st = $('heroStage').getBoundingClientRect(), ar = app.getBoundingClientRect();
    floats.spawn(`${CATALOG[id].name} Lv ${save.levels[id]}!`, st.left - ar.left + st.width / 2, st.top - ar.top + st.height * 0.55, { color: '#3ddc84', cls: 'big' });
    return;
  }
  if (ev.target.closest('#playBtn')) { SFX.click(); startMatch(); return; }
  if (ev.target.closest('#resetBtn')) {
    ev.preventDefault();
    if (confirm('Reset all progress?')) { save = defaultSave(); storeSave(save); heroView.rebuild(); renderHero(true); }
    return;
  }
  // tap the hero
  const st = $('heroStage').getBoundingClientRect();
  if (ev.clientY > st.top && ev.clientY < st.bottom && !ev.target.closest('.ui')) { heroView.poke(); SFX.hit('light'); }
});

// ============================================================ MATCH ========
const boardView = new BoardView();
const arenaView = new ArenaView();
let screen = 'hero';
let M = null; // current match state

function showScreen(name) {
  screen = name;
  for (const s of ['hero', 'battle', 'result']) $(s).classList.toggle('on', s === name || (name === 'result' && s === 'battle'));
  app.classList.toggle('heroBg', name === 'hero');
  if (name === 'hero') renderHero();
}

function zeroBonus() { return { units: { red: 0, blue: 0, yellow: 0 }, damage: 0, health: 0, energy: 0, stability: 0 }; }
function recomputeBonus(b) {
  b.damage = Math.min(RES.red.cap, b.units.red * RES.red.perUnit);
  b.health = Math.min(RES.blue.cap, b.units.blue * RES.blue.perUnit);
  b.energy = Math.min(RES.yellow.cap, b.units.yellow * RES.yellow.perUnit);
  b.stability = (b.health / RES.blue.perUnit) * RES.stabilityPerBlueUnit;
}
function finalStats(who) {
  const base = M.base[who], b = M.bonus[who];
  return {
    weapon: base.weapon,
    damage: base.damage + Math.round(b.damage),
    health: base.health + Math.round(b.health),
    stability: Math.round((base.stability + b.stability) * 10) / 10,
    moveSpeed: base.moveSpeed,
    energy: Math.round(b.energy),
    energyBonus: base.energyBonus,
  };
}

function startMatch() {
  unlockAudio();
  const botProfile = makeBotProfile(save);
  M = {
    round: 0, score: { player: 0, enemy: 0 }, lastLoser: null,
    profiles: { player: JSON.parse(JSON.stringify(save)), enemy: botProfile },
    base: { player: computeStats(save), enemy: computeStats(botProfile) },
    difficulty: save.difficulty,
    stats: { player: { damageDealt: 0, hits: 0, crits: 0, knockdowns: 0, specials: 0, red: 0, blue: 0, yellow: 0 }, enemy: { damageDealt: 0, hits: 0, crits: 0, knockdowns: 0, specials: 0, red: 0, blue: 0, yellow: 0 } },
    arenaFrac: 0.4, arenaTarget: 0.4,
    firstEver: !save.matches,
  };
  $('pWeapon').textContent = WEAPON_ICON[M.base.player.weapon];
  $('eWeapon').textContent = WEAPON_ICON[M.base.enemy.weapon];
  showScreen('battle');
  startRound();
}

function startRound() {
  M.round++;
  M.bonus = { player: zeroBonus(), enemy: zeroBonus() };
  M.slicesLeft = { player: CONFIG.match.slicesPerPlayer, enemy: CONFIG.match.slicesPerPlayer };
  M.board = new BoardSim().generate();
  boardView.setBoard(M.board);
  if (M.battle) M.battle.destroy();
  M.battle = new Battle(finalStats('player'), finalStats('enemy'));
  arenaView.setFighters(M.battle, look(M.profiles.player, 'blue'), look(M.profiles.enemy, 'red'));
  M.arenaTarget = 0.4;
  M.active = null;
  M.boardAcc = 0;
  M.fightOverT = 0;
  M.phaseT = 0;
  $('fightPanel').classList.remove('on');
  $('timer').style.display = 'none';
  $('vs').classList.remove('on');
  updateHud();
  if (M.round === 1) {
    M.starter = Math.random() < 0.5 ? 'player' : 'enemy';
    setPhase('coinflip');
    coinFlip(M.starter);
  } else {
    M.starter = M.lastLoser;
    setPhase('advantage');
    banner('FIRST SLASH<br>ADVANTAGE', M.starter === 'player' ? '#7fb2ff' : '#ff8080', M.starter === 'player' ? 'Your opponent won – you slice first!' : 'You won – the bot slices first');
    highlight(M.starter);
    SFX.turn();
  }
}

function setPhase(p) { M.phase = p; M.phaseT = 0; }

function coinFlip(result) {
  const coin = $('coin'), c = coin.querySelector('.c');
  coin.style.display = 'block';
  coin.style.top = (H * 0.4 * 0.5 - 30) + 'px';
  const turns = 6 + (result === 'player' ? 0 : 0.5);
  c.animate([{ transform: 'rotateY(0deg) translateY(0)' }, { transform: `rotateY(${turns * 180}deg) translateY(-30px)`, offset: 0.5 }, { transform: `rotateY(${turns * 360}deg) translateY(0)` }], { duration: CONFIG.match.coinFlipTime * 1000, easing: 'cubic-bezier(.2,.7,.3,1)', fill: 'forwards' });
  banner('COIN FLIP', '#ffcf3d', null, true, 0.62);
  SFX.flip();
}

let bannerEl = null;
function banner(text, color = '#fff', sub = null, hold = false, yFrac = null) {
  if (bannerEl) bannerEl.remove();
  const el = document.createElement('div');
  el.className = 'banner' + (hold ? ' hold' : '');
  el.innerHTML = text + (sub ? `<small>${sub}</small>` : '');
  el.style.color = color;
  el.style.top = ((yFrac ?? (M ? M.arenaFrac * 0.55 : 0.3)) * H - 30) + 'px';
  $('battle').appendChild(el);
  bannerEl = el;
  if (!hold) setTimeout(() => el.remove(), 1500);
  return el;
}
function clearBanner() { if (bannerEl) { bannerEl.remove(); bannerEl = null; } }

function highlight(who) {
  $('cardP').classList.toggle('active', who === 'player');
  $('cardE').classList.toggle('active', who === 'enemy');
}

function hasCuttable() {
  for (const p of M.board.pieces.values()) if (p.area > CONFIG.board.minPieceArea * 2.2) return true;
  return false;
}

function beginTurn(who) {
  if (!hasCuttable()) {
    // nothing left worth slicing: remaining slices are skipped
    floats.spawn('BOARD CLEARED!', W / 2, H * 0.6, { color: '#ffcf3d', cls: 'big' });
    M.slicesLeft.player = M.slicesLeft.enemy = 0;
    startFightTransition();
    return;
  }
  M.active = who;
  setPhase('turn');
  highlight(who);
  M.bot = null;
  if (who === 'enemy') {
    M.bot = { gen: chooseCut(M.board, M.bonus.enemy, M.bonus.player, M.difficulty), cut: null, swipeT: -1 };
  }
  const pill = $('turnPill');
  pill.className = 'turnpill ' + (who === 'player' ? 'p' : 'e');
  pill.textContent = who === 'player' ? 'YOUR TURN' : 'ENEMY TURN';
  pill.animate([{ transform: 'scale(1.4)' }, { transform: 'scale(1)' }], { duration: 250, easing: 'ease-out' });
  SFX.turn();
  $('hint').style.opacity = who === 'player' && (M.firstEver && M.round === 1) ? 1 : 0;
  updateHud();
}

function doCut(who, a, b) {
  const res = M.board.slice(a, b);
  if (!res.cut.length && who === 'player') return false; // nothing actually split → not a turn
  boardView.onSlice(res, a, b, who);
  SFX.slice(res.cut.length);
  SFX.squish(res.cut.length);
  $('hint').style.opacity = 0;
  M.turnGain = { red: 0, blue: 0, yellow: 0 };
  setPhase('resolve');
  M.settleT = 0;
  return true;
}

function endTurn() {
  const who = M.active, other = who === 'player' ? 'enemy' : 'player';
  M.slicesLeft[who]--;
  if (M.slicesLeft[other] > 0) beginTurn(other);
  else if (M.slicesLeft[who] > 0) beginTurn(who);
  else startFightTransition();
}

function applyGrind(e) {
  const who = M.active || M.starter;
  const b = M.bonus[who];
  const stat = RES[e.color].stat;
  const before = b[stat];
  b.units[e.color] += e.units;
  M.stats[who][e.color] += e.units;
  recomputeBonus(b);
  const gain = b[stat] - before;
  boardView.onGrind(e, who);
  SFX.grind(e.color);
  const sp = boardView.toScreen(e.x, 1.0);
  const col = '#' + COLOR_HEX[e.color].toString(16).padStart(6, '0');
  const label = RES[e.color].label;
  floats.spawn(gain >= 0.5 ? `+${Math.round(gain)} ${label}` : `${label} MAX`, Math.max(60, Math.min(W - 60, sp.x)), sp.y - 20, { color: col, cls: 'big' });
  // power-up reaction on the character above
  const f = who === 'player' ? M.battle.player : M.battle.enemy;
  M.battle.applyStats(who, finalStats(who));
  f.powerColor = COLOR_HEX[e.color];
  const head = f.parts.head.getPosition();
  const ar = arenaRect();
  const hp = project(arenaView.camera, head.x, head.y + 0.6, 0, ar);
  if (gain >= 0.5) floats.spawn(`+${Math.round(gain)}`, hp.x, hp.y, { color: col, size: 20 });
  arenaView.particles.burst(f.x, f.y, 0.3, COLOR_HEX[e.color], 12, { speed: 2.5, angle: Math.PI / 2, spread: 2, size: 0.1, life: 0.7, gravity: 3, jitter: 0.5 });
  SFX.power(e.color);
  const chip = document.querySelector(`#${who === 'player' ? 'p' : 'e'}Chips .chip[data-c="${e.color}"]`);
  if (chip) { chip.classList.remove('pulse'); void chip.offsetWidth; chip.classList.add('pulse'); }
  updateHud();
}

function startFightTransition() {
  setPhase('toFight');
  M.active = null;
  highlight(null);
  M.arenaTarget = 0.8;
  SFX.whoosh();
}

function showVs() {
  const p = finalStats('player'), e = finalStats('enemy'), bp = M.base.player, be = M.base.enemy;
  const row = (k, v, add) => `<div class="r"><span>${k}</span><b>${v}${add ? `<em>+${add}</em>` : ''}</b></div>`;
  const col = (cls, name, s, b, bon) => `<div class="col ${cls}"><h3>${name} ${WEAPON_ICON[s.weapon]}</h3>
    ${row('DMG', s.damage, Math.round(bon.damage))}${row('HP', s.health, Math.round(bon.health))}${row('STAB', Math.round(s.stability), Math.round(bon.stability))}${row('ENERGY', s.energy, 0)}</div>`;
  const vs = $('vs');
  vs.innerHTML = col('p', 'YOU', p, bp, M.bonus.player) + '<div class="mid">VS</div>' + col('e', 'BOT', e, be, M.bonus.enemy);
  vs.style.top = (H * 0.8 + 6) + 'px';
  vs.style.bottom = 'auto';
  vs.classList.add('on');
}

function startFight() {
  $('vs').classList.remove('on');
  M.battle.applyStats('player', finalStats('player'));
  M.battle.applyStats('enemy', finalStats('enemy'));
  M.battle.start();
  setPhase('fight');
  banner('FIGHT!', '#ffcf3d');
  SFX.fight();
  $('timer').style.display = 'block';
  buildFightPanel();
}

function buildFightPanel() {
  const fp = $('fightPanel');
  const card = (cls, name, s) => `<div class="fp ${cls}"><div class="t">${name} · ${CONFIG.weapons[s.weapon].name}</div>
    <div class="g"><span>DMG</span><b>${s.damage}</b><span>HP</span><b>${s.health}</b><span>STAB</span><b>${Math.round(s.stability)}</b><span>SPEED</span><b>${s.moveSpeed}</b></div>
    <div class="sp" id="sp${cls}">★ ${CONFIG.specials[s.weapon].name}</div></div>`;
  fp.innerHTML = card('p', 'YOU', finalStats('player')) + card('e', 'BOT', finalStats('enemy'));
  fp.classList.add('on');
}

function onBattleEvent(e) {
  arenaView.onEvent(e);
  const ar = arenaRect();
  if (e.type === 'hit') {
    SFX.hit(e.severity);
    const p = project(arenaView.camera, e.x, e.y + 0.5, 0.3, ar);
    floats.spawn(`-${e.damage}`, p.x, p.y, { cls: e.crit ? 'crit' : 'dmg' });
    if (e.crit) floats.spawn('CRITICAL!', p.x, p.y - 26, { color: '#ffcf3d', cls: 'label' });
    if (e.severity === 'knockdown') { floats.spawn('KNOCKDOWN!', p.x, p.y - 26, { color: '#ff9a3c', cls: 'label' }); setTimeout(() => { SFX.thud(); arenaView.onEvent({ type: 'dust', x: e.target.x }); }, 350); }
    const who = e.attacker === M.battle.player ? 'player' : 'enemy';
    M.stats[who].damageDealt += e.damage; M.stats[who].hits++; if (e.crit) M.stats[who].crits++;
    if (e.severity === 'knockdown') M.stats[who].knockdowns++;
  } else if (e.type === 'special') {
    SFX.special();
    const who = e.fighter === M.battle.player ? 'player' : 'enemy';
    M.stats[who].specials++;
    const p = project(arenaView.camera, e.fighter.x, e.fighter.y + 1.3, 0.3, ar);
    floats.spawn(e.name.toUpperCase() + '!', Math.max(80, Math.min(W - 80, p.x)), p.y, { color: '#ffcf3d', size: 24, life: 1300 });
  } else if (e.type === 'shockwave') {
    SFX.shockwave();
  } else if (e.type === 'sudden') {
    banner('SUDDEN DEATH!', '#ff6b6b', 'Next hit wins');
  } else if (e.type === 'end') {
    SFX.hit('finisher');
    if (e.reason === 'time') banner('TIME!', '#fff', e.winner === 'player' ? 'You had more HP' : 'Bot had more HP');
  }
}

function endRound() {
  const w = M.battle.winner, l = w === 'player' ? 'enemy' : 'player';
  M.score[w]++;
  M.lastLoser = l;
  updateHud();
  if (M.score[w] >= CONFIG.match.roundsToWin) {
    setPhase('matchEnd');
    banner(w === 'player' ? 'ROUND WON!' : 'ROUND LOST', w === 'player' ? '#ffcf3d' : '#ff6b6b');
    (w === 'player' ? SFX.win : SFX.lose)();
    setTimeout(() => showResult(w === 'player'), 1500);
  } else {
    setPhase('roundEnd');
    banner(w === 'player' ? 'ROUND WON!' : 'ROUND LOST', w === 'player' ? '#ffcf3d' : '#ff6b6b', `${M.score.player} - ${M.score.enemy}`);
    (w === 'player' ? SFX.win : SFX.lose)();
  }
}

function showResult(win) {
  const R = CONFIG.rewards;
  const coins = (win ? R.coinsWin : R.coinsLoss) + M.score.player * R.coinsPerRoundWon;
  const xp = win ? R.xpWin : R.xpLoss;
  save.coins += coins; save.matches++; if (win) save.wins++;
  const leveled = addXp(save, xp);
  storeSave(save);
  const s = M.stats;
  const row = (k, a, b) => `<tr><td>${k}</td><td class="p">${a}</td><td class="e">${b}</td></tr>`;
  $('resultBox').innerHTML = `<h1 class="${win ? 'win' : 'lose'}">${win ? 'VICTORY!' : 'DEFEAT!'}</h1>
    <div class="fs"><span class="p">${M.score.player}</span> - <span class="e">${M.score.enemy}</span></div>
    ${leveled ? `<div class="lvup">HERO LEVEL UP! Lv ${save.heroLevel}</div>` : ''}
    <div class="reward"><div class="rb">COINS<b>+${coins}</b></div><div class="rb xp">XP<b>+${xp}</b></div></div>
    <table class="bst"><tr><th></th><th class="p">YOU</th><th class="e">BOT</th></tr>
    ${row('Damage dealt', s.player.damageDealt, s.enemy.damageDealt)}${row('Hits', s.player.hits, s.enemy.hits)}${row('Critical hits', s.player.crits, s.enemy.crits)}
    ${row('Knockdowns', s.player.knockdowns, s.enemy.knockdowns)}${row('Specials', s.player.specials, s.enemy.specials)}
    ${row('<span style="color:var(--dmg)">■</span> Red ground', Math.round(s.player.red), Math.round(s.enemy.red))}${row('<span style="color:var(--hp)">■</span> Blue ground', Math.round(s.player.blue), Math.round(s.enemy.blue))}${row('<span style="color:var(--en)">■</span> Yellow ground', Math.round(s.player.yellow), Math.round(s.enemy.yellow))}</table>
    <div class="rbtns"><button class="btn-gold" id="againBtn">PLAY AGAIN</button><button class="btn-blue" id="heroBtn">HERO EQUIPMENT</button></div>`;
  showScreen('result');
  setPhase('done');
}
$('result').addEventListener('click', (ev) => {
  if (ev.target.closest('#againBtn')) { SFX.click(); startMatch(); }
  else if (ev.target.closest('#heroBtn')) { SFX.click(); leaveMatch(); }
});
function leaveMatch() {
  clearBanner();
  if (M && M.battle) { M.battle.destroy(); }
  M = null;
  heroView.rebuild();
  showScreen('hero');
}
$('quitBtn').addEventListener('click', () => { if (confirm('Leave the match? (counts as nothing)')) { SFX.click(); leaveMatch(); } });
$('muteBtn').addEventListener('click', () => { setMuted(!isMuted()); $('muteBtn').textContent = isMuted() ? '🔇' : '🔊'; });

// ------------------------------------------------------------------ HUD ---
function updateHud() {
  if (!M) return;
  const B = M.battle;
  for (const [who, f, k] of [['player', B.player, 'p'], ['enemy', B.enemy, 'e']]) {
    const s = finalStats(who), b = M.bonus[who];
    const hpPct = Math.max(0, f.hp / f.maxHp * 100);
    $(k + 'Hp').style.width = hpPct + '%';
    $(k + 'Hp').style.background = hpPct > 50 ? '' : hpPct > 25 ? 'linear-gradient(#ffe066,#e0a800)' : 'linear-gradient(#ff8a8a,#d83030)';
    $(k + 'HpT').textContent = `${Math.ceil(f.hp)} / ${Math.round(f.maxHp)}`;
    const en = M.phase === 'fight' || M.phase === 'fightOver' ? f.energy : s.energy;
    $(k + 'En').style.width = Math.min(100, en) + '%';
    $(k + 'EnBar').classList.toggle('full', en >= CONFIG.specials.energyCost && f.specialsUsed < CONFIG.specials.maxPerRound);
    const chip = (c, icon, val, add) => `<div class="chip" data-c="${c}" style="--c:${COLOR_HEX[c] ? '#' + COLOR_HEX[c].toString(16).padStart(6, '0') : '#fff'}">${icon}${val}${add >= 1 ? `<em>+${Math.round(add)}</em>` : ''}</div>`;
    const html = chip('red', '⚔', s.damage, b.damage) + chip('blue', '❤', s.health, b.health) + chip('yellow', '⚡', Math.round(en), 0);
    const el = $(k + 'Chips');
    if (el.dataset.h !== html) { // keep pulse animations alive
      if (el.children.length === 3) {
        const tmp = document.createElement('div'); tmp.innerHTML = html;
        [...tmp.children].forEach((c, i) => { el.children[i].innerHTML = c.innerHTML; });
      } else el.innerHTML = html;
      el.dataset.h = html;
    }
  }
  $('rndT').textContent = 'ROUND ' + M.round;
  $('scoreT').textContent = `${M.score.player} - ${M.score.enemy}`;
  const pips = (n) => [0, 1, 2].map(i => `<i class="${i < n ? 'f' : ''}"></i>`).join('');
  $('pipsP').innerHTML = pips(M.score.player); $('pipsE').innerHTML = pips(M.score.enemy);
  const sp = (n, k, label) => `<span>${label}</span>` + [0, 1, 2].map(i => `<i class="${i < n ? 'f' : ''}"></i>`).join('');
  $('spP').innerHTML = sp(M.slicesLeft.player, 'p', 'YOU');
  $('spE').innerHTML = sp(M.slicesLeft.enemy, 'e', 'BOT');
  $('spP').classList.toggle('dim', M.active !== 'player');
  $('spE').classList.toggle('dim', M.active !== 'enemy');
  if (M.phase === 'fight' || M.phase === 'fightOver') {
    const t = Math.max(0, CONFIG.match.battleDuration - B.fightTime);
    $('timer').textContent = B.phase === 'sudden' ? 'SD' : Math.ceil(t);
    $('timer').classList.toggle('low', t < 5 && B.phase === 'fight');
    for (const [f, k] of [[B.player, 'p'], [B.enemy, 'e']]) {
      const el = $('sp' + k); if (!el) continue;
      const used = f.specialsUsed >= CONFIG.specials.maxPerRound;
      el.className = 'sp ' + (used ? 'used' : f.energy >= CONFIG.specials.energyCost ? 'ready' : '');
      el.textContent = used ? `★ ${CONFIG.specials[f.weapon].name} USED` : `★ ${CONFIG.specials[f.weapon].name} ${Math.floor(f.energy)}%`;
    }
  }
}

// ---------------------------------------------------------------- layout --
function arenaRect() { return rect(0, 0, W, Math.round(H * M.arenaFrac)); }
function boardRect() { const ah = Math.round(H * M.arenaFrac); return rect(0, ah, W, H - ah); }

// ------------------------------------------------------------------ input --
let drag = null;
function localXY(ev) { const r = canvas.getBoundingClientRect(); return { x: ev.clientX - r.left, y: ev.clientY - r.top }; }
canvas.addEventListener('pointerdown', (ev) => {
  unlockAudio();
  if (screen !== 'battle' || !M || M.phase !== 'turn' || M.active !== 'player') return;
  const p = localXY(ev);
  if (p.y < H * M.arenaFrac) return;
  const w = boardView.toWorld(p.x, p.y);
  drag = { a: w, b: w, id: ev.pointerId };
  canvas.setPointerCapture(ev.pointerId);
});
canvas.addEventListener('pointermove', (ev) => {
  if (!drag || ev.pointerId !== drag.id) return;
  const p = localXY(ev);
  drag.b = boardView.toWorld(p.x, p.y);
  boardView.setDrag(drag.a, drag.b, 'player');
});
const endDrag = (ev) => {
  if (!drag || ev.pointerId !== drag.id) return;
  const { a, b } = drag; drag = null;
  boardView.setDrag(null);
  if (!M || M.phase !== 'turn' || M.active !== 'player') return;
  if (Math.hypot(b.x - a.x, b.y - a.y) < CONFIG.board.minSwipeLength) return;
  if (M.board.countCuts(a, b) === 0 || !doCut('player', a, b)) {
    SFX.miss();
    boardView.addTrail(a, b, 'player', 0.25);
    const sp = boardView.toScreen((a.x + b.x) / 2, (a.y + b.y) / 2);
    floats.spawn('MISS – slice through an object!', W / 2, sp.y, { color: '#fff', size: 15 });
    return;
  }
};
canvas.addEventListener('pointerup', endDrag);
canvas.addEventListener('pointercancel', (ev) => { drag = null; boardView.setDrag(null); });

// ------------------------------------------------------------- game loop --
function updateMatch(dt) {
  if (!M) return;
  M.phaseT += dt;
  M.arenaFrac += (M.arenaTarget - M.arenaFrac) * (1 - Math.exp(-dt * 7));
  const slicing = ['coinflip', 'advantage', 'turn', 'resolve', 'toFight'].includes(M.phase);

  // board physics (fixed step). Grinder events always go to the active player.
  if (slicing) {
    M.boardAcc += dt;
    let n = 0;
    while (M.boardAcc >= 1 / 60 && n++ < 4) {
      M.boardAcc -= 1 / 60;
      for (const e of M.board.step(1 / 60)) applyGrind(e);
    }
    boardView.update(dt);
  }
  if (M.phase !== 'fight' && M.phase !== 'fightOver') M.battle.step(dt);

  switch (M.phase) {
    case 'coinflip':
      if (M.phaseT > CONFIG.match.coinFlipTime + 0.1 && !M.flipShown) {
        M.flipShown = true;
        SFX.coin();
        banner(M.starter === 'player' ? 'YOU START!' : 'ENEMY STARTS!', M.starter === 'player' ? '#7fb2ff' : '#ff8080', null, false, 0.62);
        highlight(M.starter);
      }
      if (M.phaseT > CONFIG.match.coinFlipTime + 1.3) { $('coin').style.display = 'none'; M.flipShown = false; beginTurn(M.starter); }
      break;
    case 'advantage':
      if (M.phaseT > 1.6) beginTurn(M.starter);
      break;
    case 'turn':
      if (M.active === 'enemy' && M.bot) {
        const bot = M.bot;
        if (!bot.cut) {
          const t0 = performance.now();
          while (performance.now() - t0 < 8) { const r = bot.gen.next(); if (r.done) { bot.cut = r.value || 'none'; break; } }
        } else if (bot.cut === 'none') { endTurn(); }
        else if (M.phaseT > CONFIG.bot.thinkTime) {
          if (bot.swipeT < 0) { bot.swipeT = 0; SFX.swipe(); }
          bot.swipeT += dt;
          const k = Math.min(1, bot.swipeT / CONFIG.bot.swipeTime);
          const { a, b } = bot.cut;
          boardView.setDrag(a, { x: a.x + (b.x - a.x) * k, y: a.y + (b.y - a.y) * k }, 'enemy');
          if (k >= 1) { boardView.setDrag(null); doCut('enemy', a, b); }
        }
      }
      break;
    case 'resolve': {
      const B = CONFIG.board;
      if (M.board.isSettled() && boardView.grinding.length === 0) M.settleT += dt; else M.settleT = 0;
      if ((M.phaseT > B.minResolveTime && M.settleT > B.settleHoldTime) || M.phaseT > B.maxResolveTime) endTurn();
      break;
    }
    case 'toFight':
      if (M.phaseT > 0.55 && !$('vs').classList.contains('on') && M.phaseT < 1.0) showVs();
      if (M.phaseT > 2.3) startFight();
      break;
    case 'fight':
      M.battle.step(dt);
      for (const e of M.battle.events) onBattleEvent(e);
      M.battle.events.length = 0;
      if (M.battle.phase === 'over') { setPhase('fightOver'); }
      break;
    case 'fightOver':
      M.battle.step(dt);
      for (const e of M.battle.events) onBattleEvent(e);
      M.battle.events.length = 0;
      if (M.phaseT > 2.4) endRound();
      break;
    case 'roundEnd':
      M.battle.step(dt);
      if (M.phaseT > 1.7) startRound();
      break;
    case 'matchEnd': case 'done':
      M.battle.step(dt);
      break;
  }
  arenaView.update(dt, M.phase === 'fight' || M.phase === 'fightOver' || M.phase === 'roundEnd' || M.phase === 'matchEnd' || M.phase === 'done' ? 'fight' : 'slice');
  arenaView.sync();
  if (M.phase === 'fight' || M.phase === 'fightOver' || slicing) updateHud();
}

function layoutHud() {
  if (!M) return;
  const ah = H * M.arenaFrac;
  const tb = $('turnbar');
  tb.style.top = ah + 'px';
  tb.style.opacity = ['turn', 'resolve'].includes(M.phase) ? 1 : 0;
  $('hint').style.top = (H - 150) + 'px';
  $('muteBtn').style.top = (ah - 44) + 'px';
  $('quitBtn').style.top = (ah - 44) + 'px';
}

let last = performance.now();
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000) * (window.SLASH ? SLASH.timeScale : 1);
  last = now;
  renderer.setScissor(0, 0, W, H); renderer.setViewport(0, 0, W, H);
  renderer.setClearColor(0x000000, 0); renderer.clear();
  if (screen === 'hero') {
    heroView.update(dt);
    const st = $('heroStage').getBoundingClientRect(), ar = app.getBoundingClientRect();
    heroView.render(rect(Math.round(st.left - ar.left), Math.round(st.top - ar.top), Math.round(st.width), Math.round(st.height)));
  } else if (M) {
    updateMatch(dt);
    if (!M) { requestAnimationFrame(frame); return; }
    layoutHud();
    const ar = arenaRect();
    arenaView.render(renderer, ar);
    const br = boardRect();
    if (br.h > 4 && M.arenaFrac < 0.78) boardView.render(renderer, br);
  }
  requestAnimationFrame(frame);
}

// ----------------------------------------------------------------- boot ---
heroView = new HeroView();
showScreen('hero');
renderHero();
$('loading').remove();
requestAnimationFrame(frame);

// debug / automation hooks
window.SLASH = {
  timeScale: 1, get M() { return M; }, CONFIG, boardView, arenaView, startMatch, leaveMatch, get save() { return save; },
  // automation: let the AI pick a cut for the human player
  autoCut() {
    if (!M || M.phase !== 'turn' || M.active !== 'player') return false;
    const g = chooseCut(M.board, M.bonus.player, M.bonus.enemy, 'normal'); let r; do { r = g.next(); } while (!r.done);
    if (r.value) doCut('player', r.value.a, r.value.b); return !!r.value;
  },
};
