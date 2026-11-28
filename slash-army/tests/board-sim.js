// Headless slicing-board simulation: generates boards and lets two bots alternate 3 cuts each,
// reporting how much material each side collects per round (used to tune board generation).
// Run: node slash-army/tests/board-sim.js [rounds] [difficulty]
globalThis.planck = require('../vendor/planck.min.js');
globalThis.CONFIG = require('../js/config.js');
const { Board, BoardGeom } = require('../js/board.js');
globalThis.BoardGeom = BoardGeom;
const { Bot } = require('../js/bot.js');
const C = globalThis.CONFIG;
const N = +(process.argv[2] || 20), diff = process.argv[3] || 'normal';
const mkP = () => ({ roster: [], deck: { red: 'knight', blue: 'archer', purple: 'assassin', yellow: 'giant' }, bars: { red: 0, blue: 0, purple: 0, yellow: 0 }, costs: { red: 40, blue: 30, purple: 35, yellow: 80 } });
let stats = { gen: 0, survived: 0, material: 0, got: { p: 0, e: 0 }, perCut: [], leftover: 0 };
for (let r = 0; r < N; r++) {
  const b = new Board(C);
  const planned = C.board.objectsPerRound[r % 5];
  b.generate(r % 5);
  stats.gen += planned; stats.survived += b.pieces.length; stats.material += b.totalMaterial;
  let active = 'p'; const got = { p: 0, e: 0 };
  b.onCollect = (piece) => { got[active] += piece.material; };
  const P = { p: mkP(), e: mkP() };
  for (let t = 0; t < 6; t++) {
    active = t % 2 ? 'e' : 'p';
    const before = got[active];
    const cut = Bot.chooseCut(b, P[active], P[active === 'p' ? 'e' : 'p'], r % 5, diff, C);
    b.slice(cut.A, cut.B);
    let T = 0; while (T < C.board.settleMaxTime && !(T > C.board.settleMinTime && b.isSettled())) { b.update(1 / 60); T += 1 / 60; }
    stats.perCut.push(got[active] - before);
  }
  stats.got.p += got.p; stats.got.e += got.e; stats.leftover += b.pieces.reduce((s, p) => s + p.material, 0);
}
const avg = (a) => (a.reduce((s, x) => s + x, 0) / a.length).toFixed(1);
console.log(`boards=${N} objects planned/board=${(stats.gen / N).toFixed(1)} surviving prewarm=${(stats.survived / N).toFixed(1)}`);
console.log(`material on board=${(stats.material / N).toFixed(0)}  collected/round: first=${(stats.got.p / N).toFixed(0)} second=${(stats.got.e / N).toFixed(0)}  leftover=${(stats.leftover / N).toFixed(0)}`);
console.log(`avg per cut=${avg(stats.perCut)}  zero-gain cuts=${stats.perCut.filter((x) => x < 1).length}/${stats.perCut.length}`);
