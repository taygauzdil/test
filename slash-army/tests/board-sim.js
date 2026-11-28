// Headless slicing-board simulation (Slash Arena board system): generates boards and lets two bots
// alternate 3 cuts each, reporting how much material each side collects per round.
// Run: node slash-army/tests/board-sim.js [boards] [difficulty]
globalThis.planck = require('../vendor/planck.min.js');
globalThis.CONFIG = require('../js/config.js');
const BM = require('../js/board.js');
globalThis.BoardSim = BM.BoardSim; globalThis.BoardGeom = BM.BoardGeom;
const { Bot } = require('../js/bot.js');
const C = globalThis.CONFIG;
const N = +(process.argv[2] || 10), diff = process.argv[3] || 'normal';
const mkP = () => ({ roster: [], bars: { red: 0, blue: 0, purple: 0, yellow: 0 }, costs: { red: 40, blue: 30, purple: 35, yellow: 80 } });
const st = { mat: 0, got: [0, 0], perCut: [], misses: 0, preserved: 0 };
for (let r = 0; r < N; r++) {
  const b = new BM.BoardSim().generate(r % 5);
  const total0 = b.pieces.reduce((s, p) => s + p.material, 0);
  st.mat += total0;
  const got = [0, 0];
  for (let t = 0; t < 6; t++) {
    const who = t % 2, before = got[who];
    const cut = Bot.chooseCut(b, mkP(), mkP(), r % 5, diff, C);
    if (!cut) { st.misses++; continue; }
    b.slice(cut.A, cut.B);
    let T = 0, quiet = 0;
    while (T < C.board.settleMaxTime) {
      for (const e of b.step(1 / 60)) got[who] += e.material;
      T += 1 / 60; quiet = b.isSettledPhysics() ? quiet + 1 / 60 : 0;
      if (T > C.board.settleMinTime && quiet > C.board.settleHoldTime) break;
    }
    st.perCut.push(got[who] - before);
  }
  // material conservation check: collected + remaining == generated
  const left = b.pieces.reduce((s, p) => s + p.material, 0);
  st.preserved = Math.max(st.preserved, Math.abs(total0 - left - got[0] - got[1]));
  st.got[0] += got[0]; st.got[1] += got[1];
}
const avg = (a) => (a.reduce((s, x) => s + x, 0) / Math.max(1, a.length)).toFixed(1);
console.log(`boards=${N} (${diff}) material/board=${(st.mat / N).toFixed(0)}  collected/round: first=${(st.got[0] / N).toFixed(0)} second=${(st.got[1] / N).toFixed(0)}`);
console.log(`avg per cut=${avg(st.perCut)}  zero-gain cuts=${st.perCut.filter((x) => x < 1).length}/${st.perCut.length}  max material drift=${st.preserved.toExponential(1)}`);
