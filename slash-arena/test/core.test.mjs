// Headless rule checks: node --test test/
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { BoardSim } from '../src/boardSim.js';
import { chooseCut, runSync, utility } from '../src/botSlicer.js';
import { Battle } from '../src/combat.js';
import { computeStats, heroPower, defaultSave, itemStats, makeBotProfile } from '../src/gear.js';
import { CONFIG } from '../src/config.js';

const sum = (t) => t.red + t.blue + t.yellow;

test('slicing conserves material area exactly (splitting never multiplies reward)', () => {
  const b = new BoardSim().generate();
  const before = sum(b.totals());
  let cuts = 0;
  for (const p of [...b.pieces.values()]) {
    const c = p.body.getPosition();
    cuts += b.slice({ x: c.x - 0.03, y: c.y + 2 }, { x: c.x + 0.03, y: c.y - 2 }).cut.length;
  }
  assert.ok(cuts > 0);
  let ground = 0;
  for (let i = 0; i < 600; i++) for (const e of b.step(1 / 60)) ground += e.units;
  const diff = sum(b.totals()) + ground - before;
  assert.ok(diff <= 1e-6 && diff > -0.01 * before, `remaining + ground ≈ original (diff ${diff})`);
});

test('a piece is collected at most once and removed after grinding', () => {
  const b = new BoardSim();
  const p = b.addPiece('red', [{ x: 4, y: 3 }, { x: 6, y: 3 }, { x: 6, y: 4 }, { x: 4, y: 4 }]);
  const units = p.units;
  const events = [];
  for (let i = 0; i < 300; i++) events.push(...b.step(1 / 60));
  assert.equal(events.length, 1);
  assert.equal(events[0].color, 'red');
  assert.ok(Math.abs(events[0].units - units) < 1e-9);
  assert.equal(b.pieces.size, 0);
  // units proportional to area
  assert.ok(Math.abs(units - 2 * CONFIG.resources.unitsPerArea) < 1e-6);
});

test('cut into ten pieces yields the same total as one piece', () => {
  const mk = () => { const b = new BoardSim(); b.addPiece('blue', [{ x: 2, y: 5 }, { x: 8, y: 5 }, { x: 8, y: 6 }, { x: 2, y: 6 }]); return b; };
  const one = mk(); let u1 = 0; for (let i = 0; i < 400; i++) for (const e of one.step(1 / 60)) u1 += e.units;
  const ten = mk();
  for (let k = 1; k < 10; k++) { const x = 2 + k * 0.6; ten.slice({ x, y: 7 }, { x: x + 0.001, y: 4 }); }
  assert.ok(ten.pieces.size >= 8);
  let u10 = 0; for (let i = 0; i < 600; i++) for (const e of ten.step(1 / 60)) u10 += e.units;
  assert.ok(Math.abs(u1 - u10) < 1e-6, `${u1} vs ${u10}`);
});

test('generated boards start at rest and contain all three colours', () => {
  for (let k = 0; k < 4; k++) {
    const b = new BoardSim().generate();
    const t = b.totals();
    assert.ok(t.red > 0 && t.blue > 0 && t.yellow > 0);
    let lost = 0;
    for (let i = 0; i < 120; i++) lost += b.step(1 / 60).length;
    assert.equal(lost, 0, 'nothing falls into the grinder before the first slice');
  }
});

test('bot picks a valid cut that actually slices on the shared board', () => {
  const b = new BoardSim().generate();
  const z = { damage: 0, health: 0, energy: 0 };
  for (const d of ['easy', 'normal', 'hard']) {
    const cut = runSync(chooseCut(b, z, z, d));
    assert.ok(cut && b.countCuts(cut.a, cut.b) >= 1, d);
  }
});

test('utility respects temporary caps', () => {
  assert.equal(utility({ red: 100 }, { damage: CONFIG.resources.red.cap }), 0);
  assert.ok(utility({ red: 10 }, { damage: 0 }) > 0);
});

test('ragdoll fights always produce exactly one winner and nobody stays stuck', () => {
  const base = computeStats(defaultSave());
  for (const w of ['sword', 'hammer', 'spear']) {
    const B = new Battle(Object.assign({}, base, { weapon: w, energy: 100 }), Object.assign({}, base, { weapon: 'sword', damage: base.damage + 20 }));
    B.start();
    let t = 0;
    while (B.phase !== 'over' && t < 40) { B.step(1 / 30); t += 1 / 30; B.events.length = 0; }
    assert.equal(B.phase, 'over');
    assert.ok(B.winner === 'player' || B.winner === 'enemy');
    assert.ok(t <= CONFIG.match.battleDuration + CONFIG.match.suddenDeathDuration + 0.5);
  }
});

test('gear upgrades raise stats and Hero Power; bot gear is comparable', () => {
  assert.deepEqual([1, 2, 3].map(l => itemStats('sword', l).damage), [10, 12, 14]);
  const s = defaultSave();
  const p0 = heroPower(computeStats(s));
  s.levels.armor = 5;
  const p1 = heroPower(computeStats(s));
  assert.ok(p1 > p0);
  for (let i = 0; i < 20; i++) {
    const bot = makeBotProfile(s);
    const bp = heroPower(computeStats(bot));
    assert.ok(Math.abs(bp - p1) <= p1 * 0.2, `${bp} vs ${p1}`);
  }
});
