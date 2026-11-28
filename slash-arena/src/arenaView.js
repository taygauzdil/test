// Medieval training-arena scene + fighter visuals + combat VFX.
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { FighterMesh, toonGradient } from './charMesh.js';
import { Particles } from './fx.js';
import { CONFIG } from './config.js';

function stoneTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 256;
  const g = c.getContext('2d');
  g.fillStyle = '#8d8478'; g.fillRect(0, 0, 256, 256);
  const rows = 4;
  for (let r = 0; r < rows; r++) {
    const off = (r % 2) * 32;
    for (let k = -1; k < 5; k++) {
      const x = k * 64 + off, y = r * 64;
      const v = 120 + Math.floor(Math.random() * 30);
      g.fillStyle = `rgb(${v + 22},${v + 14},${v})`;
      g.fillRect(x + 3, y + 3, 58, 58);
      g.fillStyle = 'rgba(255,255,255,0.08)'; g.fillRect(x + 3, y + 3, 58, 6);
      g.fillStyle = 'rgba(0,0,0,0.10)'; g.fillRect(x + 3, y + 55, 58, 6);
    }
  }
  const t = new THREE.CanvasTexture(c);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export class ArenaView {
  constructor() {
    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x3a2a4a);
    this.scene.fog = new THREE.Fog(0x3a2a4a, 14, 30);
    this.camera = new THREE.PerspectiveCamera(30, 1, 0.1, 100);
    this.camBase = { x: 0, y: 2.0, z: 11.5 };
    this.camTarget = new THREE.Vector3(0, 1.1, 0);
    this.camHalfWidth = 5.0;
    this.shake = 0;
    this.time = 0;
    this.meshes = { player: null, enemy: null };
    this._build();
    this.particles = new Particles(this.scene, 220);
  }

  _build() {
    const S = this.scene, toon = (c, o = {}) => new THREE.MeshToonMaterial(Object.assign({ color: c, gradientMap: toonGradient() }, o));
    const hemi = new THREE.HemisphereLight(0xffe2b8, 0x4a3426, 1.4);
    S.add(hemi);
    const key = new THREE.DirectionalLight(0xffd6a0, 2.2);
    key.position.set(-4, 9, 7);
    key.castShadow = true;
    key.shadow.mapSize.set(1024, 1024);
    Object.assign(key.shadow.camera, { left: -7, right: 7, top: 6, bottom: -3, near: 1, far: 30 });
    S.add(key);
    // floor
    const tex = stoneTexture(); tex.repeat.set(7, 3);
    tex.repeat.set(7, 6);
    const floor = new THREE.Mesh(new THREE.PlaneGeometry(14, 12), new THREE.MeshLambertMaterial({ map: tex }));
    floor.rotation.x = -Math.PI / 2; floor.position.set(0, 0, 3.5);
    floor.receiveShadow = true;
    S.add(floor);
    // circular sand ring in the middle
    const ring = new THREE.Mesh(new THREE.CircleGeometry(3.6, 48), new THREE.MeshLambertMaterial({ color: 0xc9a46c, transparent: true, opacity: 0.35 }));
    ring.rotation.x = -Math.PI / 2; ring.position.set(0, 0.01, 0.3); ring.scale.set(1.25, 0.5, 1); ring.receiveShadow = true;
    S.add(ring);
    // back wall: wooden palisade
    const wood = toon(0x9a6435), woodDark = toon(0x6e4423), iron = toon(0x55585e);
    for (let i = -8; i <= 8; i++) {
      const h = 2.3 + (i % 2 ? 0.25 : 0);
      const post = new THREE.Mesh(new THREE.CylinderGeometry(0.28, 0.3, h, 8), i % 3 ? wood : woodDark);
      post.position.set(i * 0.6, h / 2, -2.4);
      post.receiveShadow = true;
      S.add(post);
      const tip = new THREE.Mesh(new THREE.ConeGeometry(0.28, 0.35, 8), woodDark);
      tip.position.set(i * 0.6, h + 0.17, -2.4); S.add(tip);
    }
    const beam = new THREE.Mesh(new THREE.BoxGeometry(11, 0.18, 0.2), iron);
    beam.position.set(0, 1.3, -2.1); S.add(beam);
    // side barriers (fence)
    for (const sx of [-1, 1]) {
      const x = sx * (CONFIG.combat.arenaHalfWidth + 0.45);
      for (const z of [-2, -0.6, 0.8, 2.2]) {
        const post = new THREE.Mesh(new RoundedBoxGeometry(0.22, 1.2, 0.22, 2, 0.04), woodDark);
        post.position.set(x, 0.6, z); post.castShadow = true; S.add(post);
      }
      for (const y of [0.4, 0.9]) {
        const rail = new THREE.Mesh(new RoundedBoxGeometry(0.14, 0.16, 4.6, 2, 0.04), wood);
        rail.position.set(x, y, 0.1); rail.castShadow = true; S.add(rail);
      }
      // banner
      const banner = new THREE.Mesh(new THREE.BoxGeometry(0.9, 1.4, 0.05), toon(sx < 0 ? 0x2f7bff : 0xff3b3b));
      banner.position.set(sx * 3.2, 2.25, -2.12); S.add(banner);
      const emblem = new THREE.Mesh(new THREE.CircleGeometry(0.25, 20), toon(0xffd34d));
      emblem.position.set(sx * 3.2, 2.35, -2.08); S.add(emblem);
      const tri = new THREE.Mesh(new THREE.ConeGeometry(0.45, 0.4, 3), toon(sx < 0 ? 0x2f7bff : 0xff3b3b));
      tri.rotation.z = Math.PI; tri.position.set(sx * 3.2, 1.38, -2.12); tri.scale.z = 0.1; S.add(tri);
      // torch
      const torch = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.04, 0.6, 6), woodDark);
      torch.position.set(sx * 1.6, 2.0, -2.0); S.add(torch);
      const flame = new THREE.Mesh(new THREE.SphereGeometry(0.16, 10, 8), new THREE.MeshBasicMaterial({ color: 0xffa531 }));
      flame.position.set(sx * 1.6, 2.4, -2.0); flame.scale.y = 1.6; S.add(flame);
      const light = new THREE.PointLight(0xff9a3c, 4, 7, 1.6);
      light.position.set(sx * 1.6, 2.5, -1.6); S.add(light);
      (this.torches ||= []).push({ flame, light, seed: Math.random() * 10 });
    }
    // distant stands / sky
    const sky = new THREE.Mesh(new THREE.PlaneGeometry(40, 14), new THREE.MeshBasicMaterial({ color: 0x5c3f63 }));
    sky.position.set(0, 5, -6); S.add(sky);
    const moon = new THREE.Mesh(new THREE.CircleGeometry(0.7, 24), new THREE.MeshBasicMaterial({ color: 0xffe9b0 }));
    moon.position.set(3.5, 4.8, -5.9); S.add(moon);
  }

  setFighters(battle, playerLook, enemyLook) {
    for (const k of ['player', 'enemy']) if (this.meshes[k]) { this.scene.remove(this.meshes[k].root); this.meshes[k].dispose(); }
    this.battle = battle;
    this.meshes.player = new FighterMesh(playerLook);
    this.meshes.enemy = new FighterMesh(enemyLook);
    this.scene.add(this.meshes.player.root, this.meshes.enemy.root);
    this.sync();
  }

  sync() {
    if (!this.battle) return;
    const P = this.battle.player, E = this.battle.enemy;
    this.meshes.player.sync(P, 0.15);
    this.meshes.enemy.sync(E, -0.15);
    for (const [f, m] of [[P, this.meshes.player], [E, this.meshes.enemy]]) {
      if (f.flash > 0.01) m.setEmissive(new THREE.Color(0xffffff), f.flash * 0.9);
      else if (f.power > 0.01) m.setEmissive(new THREE.Color(f.powerColor || 0xffd34d), f.power * 0.7 * (0.6 + 0.4 * Math.sin(this.time * 30)));
      else m.setEmissive(null, 0);
    }
  }

  // Combat event → VFX
  onEvent(e) {
    const ps = this.particles;
    if (e.type === 'hit') {
      const z = 0.3;
      const col = e.crit ? 0xffe14d : e.severity === 'light' ? 0xffffff : 0xffb13d;
      ps.burst(e.x, e.y, z, col, e.severity === 'light' ? 10 : 22, { speed: e.severity === 'light' ? 4 : 7, size: 0.09, life: 0.35, gravity: -6 });
      ps.burst(e.x, e.y, z, e.target.team === 'blue' ? 0x7fb2ff : 0xff8080, 6, { speed: 3, size: 0.12, life: 0.4 });
      this.shake = Math.max(this.shake, e.severity === 'light' ? 0.08 : e.severity === 'heavy' ? 0.18 : 0.32);
      if (e.severity !== 'light') ps.ring(e.x, e.y, z + 0.2, 0xffffff, 1.3, 0.25, 'z');
    } else if (e.type === 'shockwave') {
      ps.ring(e.x, 0.08, 0.2, 0xffd34d, 3.2, 0.5);
      ps.ring(e.x, 0.1, 0.2, 0xffffff, 2.2, 0.35);
      ps.burst(e.x, 0.1, 0.2, 0xb59a74, 30, { speed: 6, angle: Math.PI / 2, spread: 2.4, size: 0.16, life: 0.7, jitter: 1.2 });
      this.shake = 0.45;
    } else if (e.type === 'special') {
      const f = e.fighter;
      ps.burst(f.x, f.y + 0.4, 0.3, 0xffd34d, 26, { speed: 5, size: 0.1, life: 0.6, gravity: 2 });
      ps.ring(f.x, f.y, 0.3, 0xffd34d, 1.6, 0.4, 'z');
    } else if (e.type === 'dust') {
      ps.burst(e.x, 0.1, 0.3, 0xb59a74, 14, { speed: 3, angle: Math.PI / 2, spread: 2.8, size: 0.14, life: 0.55, jitter: 0.6 });
    }
  }

  update(dt, mode) {
    this.time += dt;
    this.particles.update(dt);
    for (const t of this.torches) {
      const k = 0.8 + 0.2 * Math.sin(this.time * 13 + t.seed) + 0.1 * Math.sin(this.time * 31 + t.seed);
      t.light.intensity = 4 * k; t.flame.scale.set(k, 1.6 * k, k);
    }
    // dynamic camera: frame both fighters (zoom in during fights)
    let cx = 0, hw = 5.0;
    if (this.battle && mode === 'fight') {
      const a = this.battle.player.x, b = this.battle.enemy.x;
      cx = (a + b) / 2;
      hw = Math.max(3.3, Math.abs(a - b) / 2 + 2.0);
      cx = Math.max(-CONFIG.combat.arenaHalfWidth + hw * 0.8, Math.min(CONFIG.combat.arenaHalfWidth - hw * 0.8, cx));
      if (hw > 4.8) cx *= 0.5;
    }
    const k = 1 - Math.exp(-dt * 3);
    this.camTarget.x += (cx - this.camTarget.x) * k;
    this.camHalfWidth += (hw - this.camHalfWidth) * k;
    this.shake = Math.max(0, this.shake - dt * 1.6);
  }

  render(renderer, rect) {
    const aspect = rect.w / Math.max(1, rect.h);
    const cam = this.camera;
    const dist = this.camBase.z;
    // keep the horizontal framing constant; vertical FOV follows the viewport
    const hfov = 2 * Math.atan(this.camHalfWidth / dist);
    cam.fov = THREE.MathUtils.radToDeg(2 * Math.atan(Math.tan(hfov / 2) / aspect));
    cam.fov = Math.min(cam.fov, 70);
    cam.aspect = aspect;
    // tall viewports: aim a bit higher so the fighters sit in the lower-middle
    const ty = 1.45 + Math.max(0, 1 / aspect - 0.8) * 0.6;
    const s = this.shake;
    cam.position.set(this.camTarget.x + (Math.random() - 0.5) * s, this.camBase.y + ty - 1.1 + (Math.random() - 0.5) * s, dist);
    cam.lookAt(this.camTarget.x, ty, 0);
    cam.updateProjectionMatrix();
    renderer.setViewport(rect.x, rect.gy, rect.w, rect.h);
    renderer.setScissor(rect.x, rect.gy, rect.w, rect.h);
    renderer.render(this.scene, cam);
  }
}
