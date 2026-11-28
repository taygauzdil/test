// SLASH ARMY — particles, floating text and procedural (WebAudio) sound effects.
(function (root) {
  class Particles {
    constructor() { this.list = []; }
    burst(x, y, color, n, o) {
      o = o || {};
      for (let i = 0; i < n; i++) {
        const a = o.angle != null ? o.angle + (Math.random() - 0.5) * (o.spread || Math.PI * 2) : Math.random() * Math.PI * 2;
        const sp = (o.speed || 160) * (0.35 + Math.random() * 0.8);
        this.list.push({
          x, y, vx: Math.cos(a) * sp, vy: Math.sin(a) * sp - (o.up || 0), g: o.gravity == null ? 420 : o.gravity,
          life: (o.life || 0.6) * (0.6 + Math.random() * 0.6), t: 0, size: (o.size || 4) * (0.6 + Math.random() * 0.8),
          color: Array.isArray(color) ? color[Math.floor(Math.random() * color.length)] : color, shape: o.shape || 'sq', rot: Math.random() * 6, vr: (Math.random() - 0.5) * 12,
        });
      }
    }
    ring(x, y, color, r, life) { this.list.push({ x, y, ring: true, r0: 4, r1: r, life: life || 0.4, t: 0, color, vx: 0, vy: 0, g: 0 }); }
    update(dt) {
      for (const p of this.list) { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vy += p.g * dt; if (p.vr) p.rot += p.vr * dt; p.vx *= 0.985; }
      this.list = this.list.filter((p) => p.t < p.life);
    }
    render(ctx) {
      for (const p of this.list) {
        const k = 1 - p.t / p.life;
        ctx.globalAlpha = Math.max(0, k);
        if (p.ring) {
          ctx.strokeStyle = p.color; ctx.lineWidth = 4 * k + 1;
          ctx.beginPath(); ctx.ellipse(p.x, p.y, p.r0 + (p.r1 - p.r0) * (1 - k), (p.r0 + (p.r1 - p.r0) * (1 - k)) * 0.45, 0, 0, 7); ctx.stroke();
          continue;
        }
        ctx.fillStyle = p.color;
        const s = p.size * (0.4 + k * 0.6);
        if (p.shape === 'spark') { ctx.save(); ctx.translate(p.x, p.y); ctx.rotate(Math.atan2(p.vy, p.vx)); ctx.fillRect(-s * 1.8, -s * 0.3, s * 3.6, s * 0.6); ctx.restore(); }
        else if (p.shape === 'circle') { ctx.beginPath(); ctx.arc(p.x, p.y, s, 0, 7); ctx.fill(); }
        else { ctx.save(); ctx.translate(p.x, p.y); ctx.rotate(p.rot); ctx.fillRect(-s / 2, -s / 2, s, s); ctx.restore(); }
      }
      ctx.globalAlpha = 1;
    }
  }

  class Floaters {
    constructor() { this.list = []; }
    add(x, y, text, color, o) { o = o || {}; this.list.push({ x, y, text, color, t: 0, life: o.life || 1.1, size: o.size || 18, vy: o.vy || -55 }); }
    update(dt) { for (const f of this.list) { f.t += dt; f.y += f.vy * dt; } this.list = this.list.filter((f) => f.t < f.life); }
    render(ctx) {
      ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
      for (const f of this.list) {
        const k = f.t / f.life, pop = k < 0.12 ? 0.6 + (k / 0.12) * 0.6 : k < 0.2 ? 1.2 - ((k - 0.12) / 0.08) * 0.2 : 1;
        ctx.globalAlpha = k > 0.7 ? 1 - (k - 0.7) / 0.3 : 1;
        ctx.font = `900 ${f.size * pop}px system-ui,sans-serif`;
        ctx.lineWidth = 4; ctx.strokeStyle = 'rgba(0,0,0,.65)'; ctx.strokeText(f.text, f.x, f.y);
        ctx.fillStyle = f.color; ctx.fillText(f.text, f.x, f.y);
      }
      ctx.globalAlpha = 1;
    }
  }

  // ------------------------------------------------------------------ audio (synthesized, no assets)
  const Sound = {
    ctx: null, master: null, enabled: true, last: {},
    init() {
      if (this.ctx) { if (this.ctx.state === 'suspended') this.ctx.resume(); return; }
      try {
        const AC = root.AudioContext || root.webkitAudioContext; if (!AC) return;
        this.ctx = new AC(); this.master = this.ctx.createGain(); this.master.gain.value = 0.5; this.master.connect(this.ctx.destination);
        this.noiseBuf = this.ctx.createBuffer(1, this.ctx.sampleRate, this.ctx.sampleRate);
        const d = this.noiseBuf.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
      } catch (e) { this.ctx = null; }
    },
    _ok(key, gap) { if (!this.ctx || !this.enabled) return false; const t = this.ctx.currentTime; if (gap && this.last[key] && t - this.last[key] < gap) return false; this.last[key] = t; return true; },
    _noise(dur, f0, f1, q, vol, type) {
      const c = this.ctx, t = c.currentTime, s = c.createBufferSource(); s.buffer = this.noiseBuf;
      const f = c.createBiquadFilter(); f.type = type || 'bandpass'; f.Q.value = q || 1; f.frequency.setValueAtTime(f0, t); f.frequency.exponentialRampToValueAtTime(Math.max(30, f1), t + dur);
      const g = c.createGain(); g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(0.001, t + dur);
      s.connect(f); f.connect(g); g.connect(this.master); s.start(t, Math.random() * 0.5); s.stop(t + dur + 0.02);
    },
    _tone(freq, dur, type, vol, slide, delay) {
      const c = this.ctx, t = c.currentTime + (delay || 0), o = c.createOscillator(), g = c.createGain();
      o.type = type || 'sine'; o.frequency.setValueAtTime(freq, t); if (slide) o.frequency.exponentialRampToValueAtTime(Math.max(20, freq * slide), t + dur);
      g.gain.setValueAtTime(0.0001, t); g.gain.exponentialRampToValueAtTime(vol, t + 0.01); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
      o.connect(g); g.connect(this.master); o.start(t); o.stop(t + dur + 0.05);
    },
    slash() { if (!this._ok('slash', 0.05)) return; this._noise(0.22, 5000, 900, 1.2, 0.55, 'bandpass'); this._tone(1400, 0.12, 'triangle', 0.08, 0.4); },
    cut() { if (!this._ok('cut', 0.03)) return; this._noise(0.09, 3000, 2000, 4, 0.35, 'highpass'); this._tone(2600, 0.07, 'square', 0.04, 0.6); },
    grind(size) {
      if (!this._ok('grind', 0.06)) return;
      const v = Math.min(0.5, 0.2 + size * 0.004);
      this._noise(0.35, 400, 120, 2, v, 'lowpass');
      this._tone(70, 0.3, 'sawtooth', v * 0.4, 0.7); this._tone(110, 0.22, 'square', v * 0.15, 0.6, 0.05);
    },
    spawn(n) { if (!this._ok('spawn', 0.08)) return; [523, 659, 784, 1046].slice(0, 2 + Math.min(2, n)).forEach((f, i) => this._tone(f, 0.18, 'triangle', 0.13, 1.01, i * 0.06)); },
    hit(heavy) { if (!this._ok('hit' + heavy, heavy ? 0.05 : 0.035)) return; this._noise(heavy ? 0.22 : 0.08, heavy ? 600 : 1800, heavy ? 80 : 400, 1, heavy ? 0.45 : 0.18, 'lowpass'); if (heavy) this._tone(90, 0.25, 'sine', 0.35, 0.4); },
    bow() { if (!this._ok('bow', 0.05)) return; this._tone(420, 0.1, 'triangle', 0.06, 1.6); this._noise(0.12, 2500, 5000, 3, 0.07); },
    death() { if (!this._ok('death', 0.06)) return; this._tone(380, 0.25, 'square', 0.05, 0.4); },
    coin() { if (!this._ok('coin', 0.03)) return; this._tone(1320, 0.08, 'square', 0.06); this._tone(1760, 0.16, 'square', 0.06, 1, 0.07); },
    whoosh() { if (!this._ok('whoosh', 0.1)) return; this._noise(0.4, 300, 2400, 0.8, 0.25); },
    horn() { if (!this._ok('horn', 0.5)) return; [196, 262, 330].forEach((f, i) => this._tone(f, 0.6, 'sawtooth', 0.07, 1.0, i * 0.02)); },
    win() { [523, 659, 784, 1046, 1318].forEach((f, i) => this._tone(f, 0.3, 'triangle', 0.14, 1, i * 0.11)); },
    lose() { [392, 330, 262, 196].forEach((f, i) => this._tone(f, 0.38, 'triangle', 0.12, 0.98, i * 0.16)); },
    click() { if (!this._ok('click', 0.03)) return; this._tone(880, 0.05, 'square', 0.05); },
    upgrade() { [660, 880, 1100, 1320].forEach((f, i) => this._tone(f, 0.14, 'square', 0.06, 1, i * 0.05)); },
  };

  root.FX = { Particles, Floaters, Sound };
})(this);
