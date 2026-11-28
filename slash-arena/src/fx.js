// Particle bursts (three.js, pooled) and DOM floating text.
import * as THREE from 'three';

const BOX = new THREE.BoxGeometry(1, 1, 1);
const ICO = new THREE.IcosahedronGeometry(0.6, 0);

export class Particles {
  constructor(scene, max = 260) {
    this.scene = scene;
    this.pool = [];
    this.live = [];
    this.mats = new Map();
    for (let i = 0; i < max; i++) {
      const m = new THREE.Mesh(i % 2 ? BOX : ICO, this.mat(0xffffff));
      m.visible = false;
      m.frustumCulled = false;
      scene.add(m);
      this.pool.push(m);
    }
    this.rings = [];
  }
  mat(color) {
    const key = color + '';
    if (!this.mats.has(key)) this.mats.set(key, new THREE.MeshBasicMaterial({ color, transparent: true }));
    return this.mats.get(key);
  }
  burst(x, y, z, color, n, o = {}) {
    for (let i = 0; i < n; i++) {
      const m = this.pool.pop();
      if (!m) return;
      m.material = this.mat(color);
      if (o.round) m.geometry = ICO;
      m.visible = true;
      const sp = (o.speed || 4) * (0.4 + Math.random() * 0.8);
      const ang = o.angle !== undefined ? o.angle + (Math.random() - 0.5) * (o.spread ?? Math.PI * 2) : Math.random() * Math.PI * 2;
      const size = (o.size || 0.12) * (0.5 + Math.random());
      m.position.set(x + (Math.random() - 0.5) * (o.jitter || 0), y + (Math.random() - 0.5) * (o.jitterY ?? o.jitter ?? 0), z + (Math.random() - 0.5) * (o.depth || 0.3));
      m.scale.setScalar(size);
      m.rotation.set(Math.random() * 6, Math.random() * 6, Math.random() * 6);
      this.live.push({ m, vx: Math.cos(ang) * sp, vy: Math.sin(ang) * sp, vz: (Math.random() - 0.5) * (o.vz || 1.5), life: (o.life || 0.6) * (0.6 + Math.random() * 0.6), t: 0, size, g: o.gravity ?? -9, spin: (Math.random() - 0.5) * 12 });
    }
  }
  ring(x, y, z, color, maxR = 2.5, life = 0.45, axis = 'y') {
    const geo = new THREE.TorusGeometry(1, 0.06, 6, 40);
    const mat = new THREE.MeshBasicMaterial({ color, transparent: true });
    const m = new THREE.Mesh(geo, mat);
    m.position.set(x, y, z);
    if (axis === 'y') m.rotation.x = Math.PI / 2;
    this.scene.add(m);
    this.rings.push({ m, t: 0, life, maxR });
  }
  update(dt) {
    for (let i = this.live.length - 1; i >= 0; i--) {
      const p = this.live[i];
      p.t += dt;
      if (p.t >= p.life) { p.m.visible = false; this.pool.push(p.m); this.live.splice(i, 1); continue; }
      p.vy += p.g * dt;
      p.m.position.x += p.vx * dt; p.m.position.y += p.vy * dt; p.m.position.z += p.vz * dt;
      p.m.rotation.x += p.spin * dt; p.m.rotation.y += p.spin * dt;
      p.m.scale.setScalar(p.size * (1 - p.t / p.life));
    }
    for (let i = this.rings.length - 1; i >= 0; i--) {
      const r = this.rings[i];
      r.t += dt;
      const k = r.t / r.life;
      if (k >= 1) { this.scene.remove(r.m); r.m.geometry.dispose(); r.m.material.dispose(); this.rings.splice(i, 1); continue; }
      r.m.scale.setScalar(0.2 + k * r.maxR);
      r.m.material.opacity = 1 - k;
    }
  }
}

// Floating DOM text layer
export class FloatText {
  constructor(layer) { this.layer = layer; }
  spawn(text, sx, sy, o = {}) {
    const el = document.createElement('div');
    el.className = 'float ' + (o.cls || '');
    el.textContent = text;
    el.style.left = sx + 'px';
    el.style.top = sy + 'px';
    if (o.color) el.style.color = o.color;
    if (o.size) el.style.fontSize = o.size + 'px';
    this.layer.appendChild(el);
    setTimeout(() => el.remove(), o.life || 1100);
    return el;
  }
}

// Project a world point through a camera into a pixel position inside a viewport rect.
export function project(camera, x, y, z, rect) {
  const v = new THREE.Vector3(x, y, z).project(camera);
  return { x: rect.x + (v.x + 1) / 2 * rect.w, y: rect.y + (1 - v.y) / 2 * rect.h };
}
