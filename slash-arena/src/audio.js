// Tiny WebAudio synth – all sounds are generated, no asset files.
let ctx = null, master = null, noiseBuf = null;
let muted = false;

function init() {
  if (ctx) return ctx;
  const AC = window.AudioContext || window.webkitAudioContext;
  if (!AC) return null;
  ctx = new AC();
  master = ctx.createGain();
  master.gain.value = 0.55;
  const comp = ctx.createDynamicsCompressor();
  master.connect(comp); comp.connect(ctx.destination);
  noiseBuf = ctx.createBuffer(1, ctx.sampleRate * 1.5, ctx.sampleRate);
  const d = noiseBuf.getChannelData(0);
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  return ctx;
}
export function unlockAudio() { const c = init(); if (c && c.state === 'suspended') c.resume(); }
export function setMuted(m) { muted = m; if (master) master.gain.value = m ? 0 : 0.55; }
export function isMuted() { return muted; }

function env(g, t, a, peak, d) {
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(peak, t + a);
  g.gain.exponentialRampToValueAtTime(0.0001, t + a + d);
}
function tone(type, f0, f1, dur, vol = 0.3, delay = 0) {
  if (!init() || muted) return;
  const t = ctx.currentTime + delay;
  const o = ctx.createOscillator(), g = ctx.createGain();
  o.type = type; o.frequency.setValueAtTime(f0, t);
  if (f1) o.frequency.exponentialRampToValueAtTime(f1, t + dur);
  env(g, t, 0.005, vol, dur);
  o.connect(g); g.connect(master); o.start(t); o.stop(t + dur + 0.05);
}
function noise(dur, vol, type, f0, f1, q = 1, delay = 0) {
  if (!init() || muted) return;
  const t = ctx.currentTime + delay;
  const s = ctx.createBufferSource(); s.buffer = noiseBuf;
  const f = ctx.createBiquadFilter(); f.type = type; f.Q.value = q;
  f.frequency.setValueAtTime(f0, t);
  if (f1) f.frequency.exponentialRampToValueAtTime(f1, t + dur);
  const g = ctx.createGain(); env(g, t, 0.005, vol, dur);
  s.connect(f); f.connect(g); g.connect(master);
  s.start(t, Math.random() * 0.5); s.stop(t + dur + 0.05);
}

export const SFX = {
  click() { tone('triangle', 660, 880, 0.06, 0.15); },
  swipe() { noise(0.18, 0.25, 'bandpass', 1200, 5000, 2); },
  slice(n = 1) { noise(0.22, 0.35, 'highpass', 3000, 9000, 0.7); tone('sine', 1800, 2600, 0.12, 0.12); for (let i = 1; i < Math.min(n, 4); i++) tone('sine', 1500 + i * 300, 2400, 0.08, 0.08, i * 0.04); },
  squish(n = 1) { noise(0.16, 0.4, 'lowpass', 1400, 300, 3); noise(0.25, 0.18, 'bandpass', 700, 2200, 4, 0.03); for (let i = 0; i < Math.min(n, 3); i++) tone('sine', 520 + i * 90, 180, 0.09, 0.08, 0.02 + i * 0.05); },
  miss() { tone('square', 220, 160, 0.12, 0.08); },
  grind(color) {
    noise(0.45, 0.35, 'lowpass', 900, 200, 4);
    noise(0.3, 0.18, 'bandpass', 300, 120, 6, 0.05);
    tone('sawtooth', 70, 45, 0.35, 0.15);
    const base = { red: 523, blue: 392, yellow: 659 }[color] || 440;
    tone('triangle', base, base * 1.5, 0.18, 0.12, 0.08);
  },
  bump() { noise(0.06, 0.08, 'lowpass', 600, 200, 1); },
  hit(sev) {
    const v = sev === 'light' ? 0.35 : 0.6;
    noise(0.12, v, 'lowpass', 2500, 300, 1);
    tone('sine', sev === 'light' ? 160 : 110, 50, 0.18, v * 0.8);
    if (sev !== 'light') { tone('square', 1200, 600, 0.1, 0.06); noise(0.3, 0.3, 'bandpass', 800, 200, 3, 0.02); }
    if (sev === 'finisher' || sev === 'knockdown') tone('sawtooth', 90, 30, 0.5, 0.3);
  },
  clang() { tone('square', 1900, 1500, 0.15, 0.08); tone('triangle', 2800, 2400, 0.25, 0.06); },
  whoosh() { noise(0.2, 0.15, 'bandpass', 600, 2000, 1.5); },
  thud() { noise(0.15, 0.4, 'lowpass', 400, 80, 1); tone('sine', 80, 40, 0.2, 0.3); },
  special() { tone('sawtooth', 220, 880, 0.35, 0.18); tone('triangle', 440, 1320, 0.4, 0.15, 0.05); },
  shockwave() { noise(0.6, 0.6, 'lowpass', 1500, 60, 1); tone('sine', 60, 25, 0.6, 0.5); },
  coin() { tone('triangle', 1320, 1320, 0.08, 0.15); tone('triangle', 1760, 1760, 0.2, 0.15, 0.08); },
  flip() { for (let i = 0; i < 8; i++) tone('sine', 900 + (i % 2) * 300, 0, 0.04, 0.06, i * 0.12); },
  fight() { tone('sawtooth', 196, 196, 0.5, 0.15); tone('sawtooth', 247, 247, 0.5, 0.12); tone('sawtooth', 294, 294, 0.6, 0.12); noise(0.4, 0.2, 'bandpass', 500, 2500, 1); },
  turn() { tone('triangle', 784, 988, 0.12, 0.12); },
  power(color) { const b = { red: 330, blue: 262, yellow: 392 }[color] || 300; tone('sine', b, b * 2, 0.25, 0.12); },
  win() { [523, 659, 784, 1047].forEach((f, i) => tone('triangle', f, f, 0.25, 0.18, i * 0.12)); },
  lose() { [392, 330, 262, 196].forEach((f, i) => tone('triangle', f, f * 0.98, 0.3, 0.16, i * 0.16)); },
  upgrade() { [660, 880, 1100, 1320].forEach((f, i) => tone('sine', f, f * 1.02, 0.15, 0.14, i * 0.05)); },
  deny() { tone('square', 200, 150, 0.15, 0.1); },
};
