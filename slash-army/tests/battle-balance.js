// Headless balance check: cost-equal armies of each unit type vs each other, plus mixed armies.
// Run: node slash-army/tests/battle-balance.js
const CONFIG = require('../js/config.js');
const B = require('../js/battle.js');
let uid = 0;
const army = (spec) => Object.entries(spec).flatMap(([t, n]) => Array.from({ length: n }, () => ({ uid: ++uid, type: t, level: 1 })));
function fight(a, b, n = 200) {
  let w = 0, d = 0, T = 0, surv = 0;
  for (let i = 0; i < n; i++) {
    const st = B.createBattle(army(a), army(b), CONFIG);
    let k = 0; while (!st.winner && k++ < 6000) B.step(st, 1 / 30);
    if (st.winner === 'p') w++; else if (st.winner === 'draw') d++;
    T += st.t; surv += st.units.filter(u => u.alive).length;
  }
  return { win: Math.round(100 * w / n), draw: d, avgT: (T / n).toFixed(1), surv: (surv / n).toFixed(1) };
}
// ~240 material per side
const pure = { knight: { knight: 6 }, archer: { archer: 8 }, assassin: { assassin: 7 }, giant: { giant: 3 } };
const ids = Object.keys(pure);
console.log('Cost-equal pure armies (row win% vs column):');
console.log('          ' + ids.map(s => s.padStart(9)).join(''));
for (const a of ids) console.log(a.padEnd(10) + ids.map(b => String(fight(pure[a], pure[b], 80).win).padStart(9)).join(''));
const mixes = {
  balanced: { knight: 3, archer: 2, assassin: 1, giant: 1 },
  tankArch: { knight: 4, archer: 3 },
  assassinRush: { assassin: 5, knight: 2 },
  giants: { giant: 2, archer: 2, knight: 1 },
  archerSpam: { archer: 8 },
};
console.log('\nMixed (~same cost) row vs column:');
const mk = Object.keys(mixes);
const cost = m => Object.entries(m).reduce((s, [t, n]) => s + CONFIG.units[t].spawnCost * n, 0);
for (const m of mk) console.log(m.padEnd(13), 'cost', cost(mixes[m]));
console.log('             ' + mk.map(s => s.slice(0, 9).padStart(10)).join(''));
for (const a of mk) console.log(a.padEnd(13) + mk.map(b => String(fight(mixes[a], mixes[b], 60).win).padStart(10)).join(''));
console.log('\nBig battle 25v25 timing:', fight({ knight: 8, archer: 8, assassin: 5, giant: 4 }, { knight: 8, archer: 8, assassin: 5, giant: 4 }, 20));
