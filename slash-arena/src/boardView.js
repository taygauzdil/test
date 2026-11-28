// Renders the shared slicing board (BoardSim) in 3D with an orthographic
// camera: bevelled extruded pieces, wooden/metal obstacles, a gear grinder,
// swipe trails and particles.
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { offsetConvex, pointInPoly } from './geom.js';
import { toonGradient } from './charMesh.js';
import { Particles } from './fx.js';
import { CONFIG } from './config.js';

export const COLOR_HEX = { red: 0xff4757, blue: 0x3e8bff, yellow: 0xffc928 };
const UV_TILE = 0.95;

// Fruit theme per resource colour: watermelon (red), frost-berry (blue),
// lemon (yellow). Flesh is what a cut exposes; the peel only lines original edges.
export const FRUIT = {
  red:    { flesh: '#ff4b5c', fleshLight: '#ff8a95', seed: '#2a1418', peel: 0x2f9e44, pith: 0xeaf8d6, juice: 0xff3048 },
  blue:   { flesh: '#5aa6ff', fleshLight: '#a9d2ff', seed: '#183580', peel: 0x1d3a8f, pith: 0xb9dcff, juice: 0x3f8cff },
  yellow: { flesh: '#ffd84a', fleshLight: '#fff0a8', seed: '#fff7d6', peel: 0xf2a100, pith: 0xfff6cf, juice: 0xffcc1a },
};

function fleshTexture(color) {
  const F = FRUIT[color];
  const c = document.createElement('canvas'); c.width = c.height = 256;
  const g = c.getContext('2d');
  g.fillStyle = F.flesh; g.fillRect(0, 0, 256, 256);
  // juicy cell texture
  for (let i = 0; i < 90; i++) {
    g.fillStyle = Math.random() < 0.5 ? 'rgba(255,255,255,0.10)' : 'rgba(0,0,0,0.05)';
    const x = Math.random() * 256, y = Math.random() * 256, r = 8 + Math.random() * 22;
    g.beginPath(); g.ellipse(x, y, r, r * 0.7, Math.random() * 3, 0, 7); g.fill();
  }
  if (color === 'yellow') { // lemon segment fibres
    g.strokeStyle = 'rgba(255,255,255,0.35)'; g.lineWidth = 3;
    for (let i = 0; i < 6; i++) { g.beginPath(); g.moveTo(128, 128); g.lineTo(128 + Math.cos(i / 6 * 6.283) * 200, 128 + Math.sin(i / 6 * 6.283) * 200); g.stroke(); }
  }
  // seeds (wrap-safe: drawn on a 3x3 tile grid so edges match)
  const seeds = [];
  for (let i = 0; i < 7; i++) seeds.push([Math.random() * 256, Math.random() * 256, Math.random() * 3]);
  for (const [x, y, a] of seeds) for (const ox of [-256, 0, 256]) for (const oy of [-256, 0, 256]) {
    g.save(); g.translate(x + ox, y + oy); g.rotate(a); g.scale(2.3, 2.3);
    g.fillStyle = F.seed;
    if (color === 'red') { g.beginPath(); g.ellipse(0, 0, 8, 14, 0, 0, 7); g.fill(); g.fillStyle = 'rgba(255,255,255,0.4)'; g.beginPath(); g.ellipse(-2.5, -5, 2.5, 4.5, 0, 0, 7); g.fill(); }
    else if (color === 'blue') { g.beginPath(); g.arc(0, 0, 7, 0, 7); g.fill(); g.fillStyle = 'rgba(255,255,255,0.5)'; g.beginPath(); g.arc(-2, -2, 2.5, 0, 7); g.fill(); }
    else { g.strokeStyle = '#e0a400'; g.lineWidth = 2; g.beginPath(); g.ellipse(0, 0, 6, 11, 0, 0, 7); g.fill(); g.stroke(); }
    g.restore();
  }
  // faint stat icon so the colour → stat mapping stays readable
  g.save(); g.translate(128, 128); g.scale(1.6, 1.6);
  g.fillStyle = 'rgba(255,255,255,0.22)';
  if (color === 'red') { g.rotate(-Math.PI / 4); g.fillRect(-5, -30, 10, 42); g.beginPath(); g.moveTo(-5, -30); g.lineTo(0, -40); g.lineTo(5, -30); g.fill(); g.fillRect(-15, 12, 30, 6); g.fillRect(-3, 18, 6, 12); }
  else if (color === 'blue') { g.beginPath(); g.moveTo(0, 26); g.bezierCurveTo(-36, 2, -24, -30, 0, -12); g.bezierCurveTo(24, -30, 36, 2, 0, 26); g.fill(); }
  else { g.beginPath(); g.moveTo(8, -34); g.lineTo(-18, 6); g.lineTo(-2, 6); g.lineTo(-10, 34); g.lineTo(18, -8); g.lineTo(2, -8); g.closePath(); g.fill(); }
  g.restore();
  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

function boardBgTexture() {
  const c = document.createElement('canvas'); c.width = 64; c.height = 64;
  const g = c.getContext('2d');
  g.fillStyle = '#f6efe2'; g.fillRect(0, 0, 64, 64);
  g.fillStyle = '#eadfca';
  g.beginPath(); g.arc(32, 32, 3, 0, 7); g.fill();
  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(10, 13);
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export class BoardView {
  constructor() {
    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x24324a);
    this.camera = new THREE.OrthographicCamera(-1, 1, 1, -1, -20, 20);
    this.camera.position.set(0, 0, 10);
    this.view = { x0: -0.35, x1: 10.35, y0: -1.0, y1: 12.3 };
    this.meshes = new Map(); // piece id → mesh
    this.staticGroup = new THREE.Group();
    this.scene.add(this.staticGroup);
    this.grinding = [];
    this.trails = [];
    this.time = 0;
    this.grindPulse = 0;
    this.materials = {};
    for (const c of ['red', 'blue', 'yellow']) {
      this.materials[c] = [
        new THREE.MeshToonMaterial({ map: fleshTexture(c), gradientMap: toonGradient() }),
        new THREE.MeshToonMaterial({ color: FRUIT[c].peel, gradientMap: toonGradient() }),
      ];
    }
    this.outlineMat = new THREE.MeshBasicMaterial({ color: 0x1a1426 });
    this.rindMat = new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true });
    this.stains = [];
    this.stainGeo = new THREE.CircleGeometry(1, 14);
    const hemi = new THREE.HemisphereLight(0xffffff, 0x8888aa, 1.6);
    this.scene.add(hemi);
    const dl = new THREE.DirectionalLight(0xffffff, 1.6);
    dl.position.set(-3, 5, 8); this.scene.add(dl);
    this._buildFixed();
    this.particles = new Particles(this.scene, 520);
  }

  _buildFixed() {
    const S = this.scene, W = CONFIG.board.width, H = CONFIG.board.height;
    const bg = new THREE.Mesh(new THREE.PlaneGeometry(W, H + 1.5), new THREE.MeshBasicMaterial({ map: boardBgTexture() }));
    bg.position.set(W / 2, H / 2 - 0.25, -1); S.add(bg);
    const frameM = new THREE.MeshToonMaterial({ color: 0x5b3a22, gradientMap: toonGradient() });
    for (const sx of [-0.18, W + 0.18]) {
      const f = new THREE.Mesh(new RoundedBoxGeometry(0.36, H + 2.4, 0.6, 2, 0.1), frameM);
      f.position.set(sx, H / 2 - 0.2, 0); S.add(f);
    }
    // grinder housing
    const metal = new THREE.MeshToonMaterial({ color: 0x4a5160, gradientMap: toonGradient() });
    const housing = new THREE.Mesh(new RoundedBoxGeometry(W + 0.6, 1.6, 0.8, 2, 0.12), metal);
    housing.position.set(W / 2, -0.55, -0.6); S.add(housing);
    // hazard stripe lip
    const c = document.createElement('canvas'); c.width = 256; c.height = 16;
    const g = c.getContext('2d'); g.fillStyle = '#ffc928'; g.fillRect(0, 0, 256, 16); g.fillStyle = '#222';
    for (let x = -16; x < 256; x += 32) { g.beginPath(); g.moveTo(x, 16); g.lineTo(x + 16, 0); g.lineTo(x + 32, 0); g.lineTo(x + 16, 16); g.fill(); }
    const tex = new THREE.CanvasTexture(c); tex.wrapS = THREE.RepeatWrapping; tex.repeat.set(3, 1); tex.colorSpace = THREE.SRGBColorSpace;
    const lip = new THREE.Mesh(new THREE.BoxGeometry(W + 0.4, 0.16, 0.9), new THREE.MeshBasicMaterial({ map: tex }));
    lip.position.set(W / 2, -0.95, 0.1); S.add(lip);
    // gears
    this.gears = [];
    const gearM = new THREE.MeshToonMaterial({ color: 0x9aa3b2, gradientMap: toonGradient() });
    const gearD = new THREE.MeshToonMaterial({ color: 0x6b7385, gradientMap: toonGradient() });
    const n = 7;
    for (let i = 0; i < n; i++) {
      const gr = new THREE.Group();
      const r = 0.55;
      const disc = new THREE.Mesh(new THREE.CylinderGeometry(r, r, 0.35, 20), i % 2 ? gearM : gearD);
      disc.rotation.x = Math.PI / 2; gr.add(disc);
      for (let k = 0; k < 8; k++) {
        const tooth = new THREE.Mesh(new THREE.BoxGeometry(0.2, 0.26, 0.34), i % 2 ? gearM : gearD);
        const a = k / 8 * Math.PI * 2;
        tooth.position.set(Math.cos(a) * (r + 0.1), Math.sin(a) * (r + 0.1), 0); tooth.rotation.z = a;
        gr.add(tooth);
      }
      const hub = new THREE.Mesh(new THREE.CylinderGeometry(0.14, 0.14, 0.4, 10), new THREE.MeshToonMaterial({ color: 0x333a44, gradientMap: toonGradient() }));
      hub.rotation.x = Math.PI / 2; gr.add(hub);
      gr.position.set(0.95 + i * (W - 1.9) / (n - 1), -0.05, -0.2);
      S.add(gr);
      this.gears.push(gr);
    }
    this.housingY = housing.position.y;
  }

  setBoard(sim) {
    this.sim = sim;
    for (const m of this.meshes.values()) this._disposeMesh(m);
    this.meshes.clear();
    for (const g of this.grinding) this._disposeMesh(g.mesh);
    this.grinding = [];
    for (const st of this.stains) { this.scene.remove(st.m); st.m.material.dispose(); }
    this.stains = [];
    this.staticGroup.clear();
    const wood = new THREE.MeshToonMaterial({ color: 0xa8703c, gradientMap: toonGradient() });
    const woodEdge = new THREE.MeshToonMaterial({ color: 0x7a4b24, gradientMap: toonGradient() });
    const metal = new THREE.MeshToonMaterial({ color: 0x8792a3, gradientMap: toonGradient() });
    const bolt = new THREE.MeshToonMaterial({ color: 0x4b5364, gradientMap: toonGradient() });
    for (const s of sim.statics) {
      if (s.kind === 'circle') {
        const m = new THREE.Mesh(new THREE.CylinderGeometry(s.r, s.r, 0.5, 18), metal);
        m.rotation.x = Math.PI / 2; m.position.set(s.x, s.y, 0); this.staticGroup.add(m);
        const cap = new THREE.Mesh(new THREE.CylinderGeometry(s.r * 0.5, s.r * 0.5, 0.52, 6), bolt);
        cap.rotation.x = Math.PI / 2; cap.position.set(s.x, s.y, 0.01); this.staticGroup.add(cap);
      } else if (s.kind === 'box' && !s.frame) {
        const m = new THREE.Mesh(new RoundedBoxGeometry(s.w, s.h, 0.55, 2, Math.min(0.08, s.h / 2.2)), s.wood ? wood : metal);
        m.position.set(s.x, s.y, 0); m.rotation.z = s.angle || 0; this.staticGroup.add(m);
        const edge = new THREE.Mesh(new THREE.BoxGeometry(s.w + 0.04, s.h + 0.04, 0.4), woodEdge);
        edge.position.copy(m.position); edge.rotation.z = m.rotation.z; edge.position.z = -0.1; this.staticGroup.add(edge);
      } else if (s.kind === 'poly' && s.funnel) {
        const shape = new THREE.Shape(s.pts.map(p => new THREE.Vector2(p.x, p.y)));
        const m = new THREE.Mesh(new THREE.ExtrudeGeometry(shape, { depth: 0.5, bevelEnabled: false }), metal);
        m.position.z = -0.25; this.staticGroup.add(m);
      }
    }
    for (const p of sim.pieces.values()) this._ensureMesh(p);
  }

  _ensureMesh(piece) {
    if (this.meshes.has(piece.id)) return this.meshes.get(piece.id);
    // UV frame: keep the printed pattern continuous across cuts
    if (piece.uvAngle === undefined) {
      const par = piece.parentUV;
      if (par) { piece.uvAngle = par.angle; piece.uvOff = par.off; }
      else { piece.uvAngle = Math.random() * 0.5 - 0.25; piece.uvOff = { x: Math.random() * 2, y: Math.random() * 2 }; }
    }
    const depth = 0.32;
    const shape = new THREE.Shape(piece.local.map(p => new THREE.Vector2(p.x, p.y)));
    const geo = new THREE.ExtrudeGeometry(shape, { depth, bevelEnabled: false, curveSegments: 1 });
    geo.translate(0, 0, -depth / 2);
    // planar UVs in pattern space for the caps (texture stays continuous across cuts)
    const pos = geo.attributes.position, uv = geo.attributes.uv;
    const ca = Math.cos(piece.uvAngle), sa = Math.sin(piece.uvAngle);
    for (let i = 0; i < pos.count; i++) {
      const x = pos.getX(i), y = pos.getY(i);
      uv.setXY(i, (x * ca - y * sa + piece.uvOff.x) / UV_TILE, (x * sa + y * ca + piece.uvOff.y) / UV_TILE);
    }
    const mesh = new THREE.Mesh(geo, this.materials[piece.color]);
    const rind = this._rindGeometry(piece);
    if (rind) { const r = new THREE.Mesh(rind, this.rindMat); r.position.z = depth / 2 + 0.004; mesh.add(r); }
    const outline = new THREE.Mesh(new THREE.ShapeGeometry(new THREE.Shape(offsetConvex(piece.local, 0.055).map(p => new THREE.Vector2(p.x, p.y)))), this.outlineMat);
    outline.position.z = -0.3;
    mesh.add(outline);
    if (piece.parentUV) mesh.userData.pop = 1; // fresh slice: little squash pop
    this.scene.add(mesh);
    this.meshes.set(piece.id, mesh);
    this._place(piece, mesh);
    return mesh;
  }

  // Peel bands along original edges, glossy juice line along cut edges.
  _rindGeometry(piece) {
    const P = piece.local, n = P.length;
    const F = FRUIT[piece.color];
    const size = Math.sqrt(piece.area);
    const tPeel = Math.min(0.1, size * 0.09), tPith = Math.min(0.07, size * 0.06);
    const in1 = offsetConvex(P, -tPeel), in2 = offsetConvex(P, -(tPeel + tPith)), inCut = offsetConvex(P, -Math.min(0.06, size * 0.05));
    const pos = [], col = [];
    const cPeel = new THREE.Color(F.peel), cPith = new THREE.Color(F.pith), cJuice = new THREE.Color(F.fleshLight);
    const quad = (a, b, c, d, color, alpha) => {
      for (const v of [a, b, c, a, c, d]) { pos.push(v.x, v.y, 0); col.push(color.r, color.g, color.b, alpha); }
    };
    for (let i = 0; i < n; i++) {
      const j = (i + 1) % n;
      if (P[i].c) quad(P[i], P[j], inCut[j], inCut[i], cJuice, 0.75);
      else { quad(P[i], P[j], in1[j], in1[i], cPeel, 1); quad(in1[i], in1[j], in2[j], in2[i], cPith, 1); }
    }
    if (!pos.length) return null;
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    g.setAttribute('color', new THREE.Float32BufferAttribute(col, 4));
    return g;
  }

  // Juice stain on the board background (fades out)
  stain(x, y, color, r) {
    const m = new THREE.Mesh(this.stainGeo, new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.45, depthWrite: false }));
    m.position.set(x, y, -0.9);
    m.scale.set(r * (0.8 + Math.random() * 0.5), r * (0.8 + Math.random() * 0.5), 1);
    m.rotation.z = Math.random() * 6;
    this.scene.add(m);
    this.stains.push({ m, t: 0, life: 6 + Math.random() * 3 });
    if (this.stains.length > 70) { const o = this.stains.shift(); this.scene.remove(o.m); o.m.material.dispose(); }
  }

  _place(piece, mesh) {
    const p = piece.body.getPosition();
    mesh.position.set(p.x, p.y, 0.2);
    mesh.rotation.z = piece.body.getAngle();
  }

  _disposeMesh(m) {
    this.scene.remove(m);
    m.geometry.dispose();
    m.children.forEach(c => c.geometry && c.geometry.dispose());
  }

  // After BoardSim.slice: pass UV frames to children & swap meshes.
  onSlice(result, a, b, who) {
    for (const old of result.removed) {
      const m = this.meshes.get(old.id);
      if (m) { this._disposeMesh(m); this.meshes.delete(old.id); }
    }
    for (const np of result.created) this._ensureMesh(np);
    // spark burst along the cut line
    for (let i = 0; i < 10; i++) {
      const t = Math.random();
      this.particles.burst(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, 0.6, 0xffffff, 1, { speed: 3, size: 0.08, life: 0.3, gravity: -4 });
    }
    // juice: droplets spray from where the blade passed through each fruit, plus stains
    const dirx = b.x - a.x, diry = b.y - a.y, dl = Math.hypot(dirx, diry) || 1;
    const nAng = Math.atan2(dirx / dl, -diry / dl);
    for (const info of result.cutInfo || []) {
      const F = FRUIT[info.color];
      const inside = [];
      for (let k = 0; k <= 24; k++) { const t = k / 24, p = { x: a.x + dirx * t, y: a.y + diry * t }; if (pointInPoly(info.pts, p)) inside.push(p); }
      if (!inside.length) continue;
      const amount = Math.min(40, 10 + info.area * 14);
      for (let k = 0; k < amount; k++) {
        const p = inside[Math.floor(Math.random() * inside.length)];
        const side = Math.random() < 0.5 ? 0 : Math.PI;
        this.particles.burst(p.x, p.y, 0.7, F.juice, 1, { speed: 3.5 + Math.random() * 3, angle: nAng + side, spread: 1.3, size: 0.07 + Math.random() * 0.07, life: 0.55, gravity: -14, round: true });
      }
      this.particles.burst(inside[0].x, inside[0].y, 0.7, 0xffffff, 4, { speed: 2, size: 0.06, life: 0.3 });
      for (let k = 0; k < 3 + Math.min(5, info.area * 3); k++) {
        const p = inside[Math.floor(Math.random() * inside.length)];
        this.stain(p.x + (Math.random() - 0.5) * 1.2, p.y + (Math.random() - 0.5) * 1.0, F.juice, 0.08 + Math.random() * 0.2);
      }
    }
    this.addTrail(a, b, who, 0.35, true);
  }

  addTrail(a, b, who, life = 0.35, flash = false) {
    const col = who === 'enemy' ? 0xff6a6a : 0xffffff;
    const len = Math.hypot(b.x - a.x, b.y - a.y);
    const grp = new THREE.Group();
    const core = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ color: col, transparent: true, depthTest: false }));
    core.scale.set(len, 0.09, 1);
    const glow = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ color: who === 'enemy' ? 0xff2a2a : 0x7fd4ff, transparent: true, opacity: 0.45, depthTest: false }));
    glow.scale.set(len + 0.2, 0.32, 1);
    grp.add(glow, core);
    grp.position.set((a.x + b.x) / 2, (a.y + b.y) / 2, 1.5);
    grp.rotation.z = Math.atan2(b.y - a.y, b.x - a.x);
    grp.renderOrder = 10;
    this.scene.add(grp);
    const tr = { grp, t: 0, life, flash };
    this.trails.push(tr);
    return tr;
  }

  removeTrail(tr) {
    const i = this.trails.indexOf(tr);
    if (i >= 0) this.trails.splice(i, 1);
    this.scene.remove(tr.grp);
    tr.grp.children.forEach(c => { c.geometry.dispose(); c.material.dispose(); });
  }

  // Live drag preview
  setDrag(a, b, who = 'player') {
    if (this.dragTrail) { this.removeTrail(this.dragTrail); this.dragTrail = null; }
    if (a && b && Math.hypot(b.x - a.x, b.y - a.y) > 0.05) { this.dragTrail = this.addTrail(a, b, who, Infinity); this.dragTrail.grp.children[0].material.opacity = 0.3; }
  }

  // A piece entered the grinder
  onGrind(e, who) {
    const mesh = this.meshes.get(e.piece.id);
    if (mesh) {
      this.meshes.delete(e.piece.id);
      this.grinding.push({ mesh, t: 0, x0: mesh.position.x, y0: mesh.position.y, s0: 1 });
    }
    const col = FRUIT[e.color].juice;
    for (let k = 0; k < 3; k++) this.stain(e.x + (Math.random() - 0.5) * 1.6, 1.0 + Math.random() * 1.2, col, 0.1 + Math.random() * 0.22);
    const n = Math.min(30, 8 + Math.round(e.units));
    this.particles.burst(e.x, 0.4, 0.8, col, n, { speed: 6, angle: Math.PI / 2, spread: 1.6, size: 0.16, life: 0.7, gravity: -12, jitter: 0.6 });
    this.particles.burst(e.x, 0.3, 0.8, 0xffffff, 5, { speed: 4, angle: Math.PI / 2, spread: 1.2, size: 0.08, life: 0.4 });
    this.grindPulse = 1;
  }

  update(dt) {
    this.time += dt;
    if (this.sim) for (const p of this.sim.pieces.values()) {
      const m = this._ensureMesh(p); this._place(p, m);
      if (m.userData.pop > 0) { m.userData.pop = Math.max(0, m.userData.pop - dt * 5); const k = m.userData.pop; m.scale.set(1 + 0.12 * k, 1 - 0.08 * k, 1); }
    }
    for (let i = this.stains.length - 1; i >= 0; i--) {
      const st = this.stains[i]; st.t += dt;
      const k = st.t / st.life;
      if (k >= 1) { this.scene.remove(st.m); st.m.material.dispose(); this.stains.splice(i, 1); continue; }
      st.m.material.opacity = 0.45 * (1 - k * k);
    }
    const gt = CONFIG.board.grindTime;
    for (let i = this.grinding.length - 1; i >= 0; i--) {
      const g = this.grinding[i];
      g.t += dt;
      const k = g.t / gt;
      if (k >= 1) { this._disposeMesh(g.mesh); this.grinding.splice(i, 1); continue; }
      g.mesh.position.y = g.y0 - k * 1.2;
      g.mesh.position.x = g.x0 + Math.sin(g.t * 60) * 0.05;
      g.mesh.scale.set(1 - k * 0.7, 1 - k, 1);
      g.mesh.rotation.z += dt * 6;
    }
    this.grindPulse = Math.max(0, this.grindPulse - dt * 2.5);
    const spd = 1.2 + this.grindPulse * 14;
    this.gears.forEach((g, i) => {
      g.rotation.z += (i % 2 ? 1 : -1) * spd * dt;
      g.position.y = -0.05 + (Math.random() - 0.5) * 0.06 * this.grindPulse;
    });
    for (let i = this.trails.length - 1; i >= 0; i--) {
      const t = this.trails[i];
      if (t.life === Infinity) continue;
      t.t += dt;
      const k = t.t / t.life;
      if (k >= 1) { this.removeTrail(t); continue; }
      t.grp.children[1].material.opacity = 1 - k;
      t.grp.children[0].material.opacity = 0.45 * (1 - k);
      t.grp.scale.y = 1 + k * (t.flash ? 1.5 : 0);
    }
    this.particles.update(dt);
  }

  // Fit board view into rect (CSS px, top-left origin) keeping aspect.
  _fit(rect) {
    const v = this.view, bw = v.x1 - v.x0, bh = v.y1 - v.y0;
    const s = Math.min(rect.w / bw, rect.h / bh);
    const cx = (v.x0 + v.x1) / 2, cy = (v.y0 + v.y1) / 2;
    const hw = rect.w / s / 2, hh = rect.h / s / 2;
    // anchor to bottom so the grinder hugs the screen bottom
    const yBottom = v.y0;
    return { s, left: cx - hw, right: cx + hw, bottom: yBottom, top: yBottom + hh * 2 };
  }

  render(renderer, rect) {
    const f = this._fit(rect);
    this.fitInfo = { f, rect };
    const c = this.camera;
    c.left = f.left; c.right = f.right; c.top = f.top; c.bottom = f.bottom;
    c.updateProjectionMatrix();
    renderer.setViewport(rect.x, rect.gy, rect.w, rect.h);
    renderer.setScissor(rect.x, rect.gy, rect.w, rect.h);
    renderer.render(this.scene, c);
  }

  // CSS pixel (relative to canvas) → board world
  toWorld(px, py) {
    if (!this.fitInfo) return null;
    const { f, rect } = this.fitInfo;
    return { x: f.left + (px - rect.x) / f.s, y: f.top - (py - rect.y) / f.s };
  }
  toScreen(x, y) {
    if (!this.fitInfo) return { x: 0, y: 0 };
    const { f, rect } = this.fitInfo;
    return { x: rect.x + (x - f.left) * f.s, y: rect.y + (f.top - y) * f.s };
  }
}
