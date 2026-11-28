// Chunky stylized 3D fantasy warrior built from primitives. Each physics body
// part gets its own Object3D so the ragdoll drives the visuals directly.
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { BODY_DIMS, WEAPON_SHAPES } from './combat.js';
import { CONFIG } from './config.js';

let gradientMap = null;
export function toonGradient() {
  if (gradientMap) return gradientMap;
  const data = new Uint8Array([90, 90, 90, 255, 170, 170, 170, 255, 255, 255, 255, 255]);
  gradientMap = new THREE.DataTexture(data, 3, 1, THREE.RGBAFormat);
  gradientMap.minFilter = gradientMap.magFilter = THREE.NearestFilter;
  gradientMap.needsUpdate = true;
  return gradientMap;
}

const OUTLINE = new THREE.MeshBasicMaterial({ color: 0x1a1020, side: THREE.BackSide });
const TEAM = { blue: 0x2f7bff, red: 0xff3b3b };
const TEAM_DARK = { blue: 0x1b3f9a, red: 0x9a1f2a };
const SKIN = 0xffc995;

export const ARMOR_LOOK = [ // by rarity tier index
  { armor: 0x8a5a33, trim: 0x5b3a1f, helmet: 0x9aa4ad },   // Common – leather / iron
  { armor: 0x6f4a2c, trim: 0x4fd16b, helmet: 0xa9b3bc },   // Uncommon
  { armor: 0x9fb0c2, trim: 0x3aa3ff, helmet: 0xc4d0dc },   // Rare – steel
  { armor: 0x7f6aa8, trim: 0xb763ff, helmet: 0x9a86c8 },   // Epic
  { armor: 0xe0b44a, trim: 0xffae2b, helmet: 0xf2cd63 },   // Legendary – gold
];

export function rarityIndex(level) {
  const t = CONFIG.gear.rarityTiers; let i = 0;
  t.forEach((r, k) => { if (level >= r.minLevel) i = k; });
  return i;
}

export class FighterMesh {
  // look: { team, weapon, tiers: {weapon, helmet, armor, boots, accessory} }
  constructor(look) {
    this.look = look;
    this.materials = [];
    this.root = new THREE.Group();
    this.parts = {};
    this._build();
  }

  mat(color, opts = {}) {
    const m = new THREE.MeshToonMaterial(Object.assign({ color, gradientMap: toonGradient() }, opts));
    m.userData.baseEmissive = new THREE.Color(opts.emissive || 0x000000);
    m.userData.baseIntensity = opts.emissiveIntensity ?? 1;
    this.materials.push(m);
    return m;
  }

  add(parent, geom, material, x = 0, y = 0, z = 0, outline = true) {
    const m = new THREE.Mesh(geom, material);
    m.position.set(x, y, z);
    m.castShadow = true;
    parent.add(m);
    if (outline) {
      const o = new THREE.Mesh(geom, OUTLINE);
      o.scale.setScalar(1.07);
      m.add(o);
    }
    return m;
  }

  _part(name, z) {
    const outer = new THREE.Group();       // positioned/rotated by physics
    const inner = new THREE.Group();       // mirrored for facing
    inner.position.z = z;
    outer.add(inner);
    this.root.add(outer);
    this.parts[name] = { outer, inner };
    return inner;
  }

  _build() {
    const L = this.look, D = BODY_DIMS;
    const tiers = L.tiers || { weapon: 0, helmet: 0, armor: 0, boots: 0, accessory: 0 };
    const team = TEAM[L.team], teamDark = TEAM_DARK[L.team];
    const A = ARMOR_LOOK[tiers.armor], Hm = ARMOR_LOOK[tiers.helmet], Bt = ARMOR_LOOK[tiers.boots];
    const skin = this.mat(SKIN), tunic = this.mat(team), tunicDark = this.mat(teamDark);
    const armor = this.mat(A.armor), trim = this.mat(A.trim, tiers.armor > 0 ? { emissive: A.trim, emissiveIntensity: 0.25 } : {});
    const helmetM = this.mat(Hm.helmet), helmetTrim = this.mat(ARMOR_LOOK[tiers.helmet].trim);
    const pants = this.mat(0x3b3550), boot = this.mat(tiers.boots >= 2 ? 0x55606e : 0x6b4224), bootTrim = this.mat(Bt.trim);
    const leather = this.mat(0x5b3a1f), white = this.mat(0xffffff), black = this.mat(0x111111), gold = this.mat(0xffcf3d);

    // ---- torso
    let p = this._part('torso', 0);
    this.add(p, new RoundedBoxGeometry(D.torso.w, D.torso.h, 0.44, 3, 0.1), tunic);
    this.add(p, new RoundedBoxGeometry(D.torso.w + 0.06, 0.4, 0.5, 3, 0.1), armor, 0.01, 0.08, 0);
    this.add(p, new RoundedBoxGeometry(0.2, 0.18, 0.06, 2, 0.03), trim, 0.24, 0.1, 0.12, false).rotation.y = Math.PI / 2;
    this.add(p, new THREE.BoxGeometry(D.torso.w + 0.08, 0.09, 0.52), leather, 0, -0.17, 0);
    this.add(p, new THREE.BoxGeometry(0.06, 0.12, 0.14), gold, 0.3, -0.17, 0, false);
    const cape = this.add(p, new RoundedBoxGeometry(0.06, 0.78, 0.4, 2, 0.02), tunicDark, -0.3, -0.12, 0);
    cape.rotation.z = -0.12;

    // ---- head
    p = this._part('head', 0);
    const head = this.add(p, new THREE.SphereGeometry(D.head.r, 20, 16), skin);
    head.scale.set(1, 0.96, 1);
    for (const z of [0.12, -0.12]) {
      this.add(p, new THREE.SphereGeometry(0.075, 12, 10), white, 0.21, 0.04, z, false);
      this.add(p, new THREE.SphereGeometry(0.042, 10, 8), black, 0.272, 0.04, z * 1.08, false);
      const brow = this.add(p, new THREE.BoxGeometry(0.06, 0.03, 0.12), black, 0.25, 0.13, z, false);
      brow.rotation.x = z > 0 ? 0.35 : -0.35;
    }
    this.add(p, new THREE.SphereGeometry(0.06, 10, 8), this.mat(0xffb27f), 0.3, -0.04, 0, false);
    this.add(p, new THREE.BoxGeometry(0.03, 0.03, 0.14), this.mat(0x7a3324), 0.27, -0.14, 0, false);
    // helmet
    const dome = this.add(p, new THREE.SphereGeometry(D.head.r + 0.04, 20, 12, 0, Math.PI * 2, 0, Math.PI * 0.55), helmetM, -0.01, 0.0, 0);
    dome.rotation.z = 0.12;
    this.add(p, new THREE.TorusGeometry(D.head.r + 0.02, 0.04, 8, 24), helmetTrim, -0.0, 0.03, 0, false).rotation.x = Math.PI / 2;
    this.add(p, new THREE.BoxGeometry(0.05, 0.22, 0.06), helmetM, 0.33, 0.02, 0, false);
    const plume = this.add(p, new THREE.SphereGeometry(0.16, 12, 10), tunic, -0.06, 0.36, 0);
    plume.scale.set(1.5, 0.75, 0.45);

    // ---- limbs
    for (const side of ['B', 'F']) {
      const z = side === 'F' ? 0.27 : -0.27;
      p = this._part('uArm' + side, z);
      this.add(p, new THREE.CapsuleGeometry(0.085, 0.2, 4, 10), tunic);
      const pad = this.add(p, new THREE.SphereGeometry(0.15, 14, 10, 0, Math.PI * 2, 0, Math.PI * 0.6), armor, 0, 0.12, 0);
      pad.scale.set(1, 0.8, 1);
      p = this._part('fArm' + side, z);
      this.add(p, new THREE.CapsuleGeometry(0.075, 0.2, 4, 10), skin);
      this.add(p, new THREE.CylinderGeometry(0.09, 0.09, 0.14, 12), leather, 0, -0.06, 0);
      this.add(p, new THREE.SphereGeometry(0.115, 14, 10), skin, 0, -0.2, 0);
      if (side === 'F') {
        const rarityCol = new THREE.Color(CONFIG.gear.rarityTiers[tiers.accessory].color);
        const ring = this.add(p, new THREE.TorusGeometry(0.06, 0.022, 8, 16), this.mat(0xffd34d, { emissive: rarityCol, emissiveIntensity: 0.6 }), 0, -0.25, 0.04, false);
        ring.rotation.y = Math.PI / 2;
        this._weapon(p, tiers.weapon);
      }
      p = this._part('uLeg' + side, z * 0.6);
      this.add(p, new THREE.CapsuleGeometry(0.105, 0.24, 4, 10), pants);
      p = this._part('lLeg' + side, z * 0.6);
      this.add(p, new THREE.CapsuleGeometry(0.095, 0.24, 4, 10), pants);
      this.add(p, new RoundedBoxGeometry(0.34, 0.2, 0.22, 2, 0.06), boot, 0.06, -0.15, 0);
      this.add(p, new THREE.CylinderGeometry(0.12, 0.12, 0.07, 12), bootTrim, 0, -0.03, 0, false);
    }
  }

  _weapon(forearm, tier) {
    const type = this.look.weapon, ws = WEAPON_SHAPES[type];
    const g = ws.grip * Math.PI / 180;
    const d = { x: Math.sin(g), y: -Math.cos(g) };
    const grp = new THREE.Group();
    grp.position.set(0, -BODY_DIMS.fArm.h / 2 - 0.02, 0.08);
    grp.rotation.z = Math.atan2(d.y, d.x) - Math.PI / 2; // local +Y → grip dir
    forearm.add(grp);
    const rc = new THREE.Color(CONFIG.gear.rarityTiers[tier].color);
    const glow = tier > 0 ? { emissive: rc, emissiveIntensity: 0.18 + tier * 0.08 } : {};
    const steel = this.mat(0xdfe7ef, glow), wood = this.mat(0x8a5a2b), dark = this.mat(0x4a3a2a), gold = this.mat(0xffcf3d);
    if (type === 'sword') {
      this.add(grp, new THREE.CylinderGeometry(0.045, 0.045, 0.26, 10), dark, 0, -0.02, 0);
      this.add(grp, new THREE.SphereGeometry(0.07, 10, 8), gold, 0, -0.16, 0);
      this.add(grp, new RoundedBoxGeometry(0.42, 0.08, 0.12, 2, 0.03), gold, 0, 0.12, 0);
      this.add(grp, new THREE.BoxGeometry(0.17, 0.92, 0.05), steel, 0, 0.6, 0);
      const tip = this.add(grp, new THREE.CylinderGeometry(0, 0.12, 0.2, 4), steel, 0, 1.15, 0);
      tip.scale.z = 0.3; tip.rotation.y = Math.PI / 4;
      this.add(grp, new THREE.BoxGeometry(0.035, 0.85, 0.06), this.mat(0xa9b6c4), 0, 0.58, 0, false);
    } else if (type === 'hammer') {
      this.add(grp, new THREE.CylinderGeometry(0.05, 0.05, 1.2, 10), wood, 0, 0.42, 0);
      this.add(grp, new RoundedBoxGeometry(0.66, 0.42, 0.42, 3, 0.08), this.mat(0x8c96a3, glow), 0, 0.92, 0);
      this.add(grp, new THREE.BoxGeometry(0.7, 0.1, 0.46), gold, 0, 0.92, 0, false);
      this.add(grp, new THREE.SphereGeometry(0.07, 10, 8), dark, 0, -0.2, 0);
    } else {
      this.add(grp, new THREE.CylinderGeometry(0.04, 0.04, 2.2, 10), wood, 0, 0.5, 0);
      this.add(grp, new THREE.ConeGeometry(0.11, 0.38, 8), steel, 0, 1.78, 0);
      this.add(grp, new THREE.TorusGeometry(0.06, 0.025, 6, 12), gold, 0, 1.58, 0, false).rotation.x = Math.PI / 2;
      const tassel = this.add(grp, new THREE.ConeGeometry(0.07, 0.22, 6), this.mat(TEAM[this.look.team]), 0, 1.47, 0, false);
      tassel.rotation.x = Math.PI;
    }
  }

  // Sync with a physics Fighter
  sync(fighter, depth = 0) {
    const f = fighter.facing;
    const cx = fighter.x;
    const spin = fighter.spin || 0;
    for (const [name, b] of Object.entries(fighter.parts)) {
      const part = this.parts[name];
      if (!part) continue;
      const p = b.getPosition();
      part.outer.position.set(p.x, p.y, depth);
      part.outer.rotation.set(0, 0, b.getAngle());
      part.inner.scale.x = f;
      if (spin) {
        // visual spin around the vertical axis through the torso
        const dx = p.x - cx;
        part.outer.position.x = cx + dx * Math.cos(spin);
        part.outer.position.z = depth + dx * Math.sin(spin);
        part.outer.rotation.set(0, spin, b.getAngle());
      }
    }
  }

  setEmissive(color, k) {
    for (const m of this.materials) {
      if (k > 0.001) { m.emissive.copy(color); m.emissiveIntensity = k; }
      else { m.emissive.copy(m.userData.baseEmissive); m.emissiveIntensity = m.userData.baseIntensity; }
    }
  }

  dispose() {
    this.root.traverse(o => { if (o.geometry) o.geometry.dispose(); });
    for (const m of this.materials) m.dispose();
  }
}
