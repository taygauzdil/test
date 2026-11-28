// Active ragdoll combat. Each fighter is a jointed rigid-body ragdoll
// (torso, head, 2×upper/lower arms, 2×upper/lower legs) simulated in a
// side-on physics plane and rendered in 3D. "Active" = joint motors drive
// animation poses, an upright torque + hover spring keep balance, and hits
// apply procedural impulses at the impact point. Balance is scaled down on
// heavy hits and switched off on knockdowns / finishing blows.
import { World, Vec2, Box, Circle, Polygon, RevoluteJoint, Edge } from 'planck';
import { CONFIG } from './config.js';

const DEG = Math.PI / 180;
const CAT = { GROUND: 1, BODY: 2, ARM: 4, WEAPON: 8 };

// Joint poses in degrees for a right-facing fighter. S = shoulder, E = elbow.
const POSES = {
  sword: {
    guard:  { S: 35, E: 75 },
    windup: { S: 165, E: 35 },
    strike: { S: -5, E: 5 },
    special:{ S: 75, E: 0 },
  },
  hammer: {
    guard:  { S: 30, E: 60 },
    windup: { S: 185, E: 15 },
    strike: { S: 15, E: 0 },
    special:{ S: 195, E: 10 },
  },
  spear: {
    guard:  { S: 55, E: 35 },
    windup: { S: 20, E: 70 },
    strike: { S: 92, E: 0 },
    special:{ S: 92, E: 0 },
  },
};

// Weapon hit-box in forearm local space (forearm points from elbow (0,+h/2)
// down to the hand (0,-h/2)). gripAngle rotates the weapon relative to it.
export const WEAPON_SHAPES = {
  sword:  { grip: 90, from: 0.1, to: 1.25, width: 0.18 },
  hammer: { grip: 90, from: 0.68, to: 1.15, width: 0.66 },
  spear:  { grip: 0,  from: 0.3,  to: 1.95, width: 0.14 },
};

export const BODY_DIMS = {
  torso: { w: 0.52, h: 0.62, y: 1.14 },
  head: { r: 0.3, y: 1.78 },
  uArm: { w: 0.16, h: 0.36, y: 1.22 },
  fArm: { w: 0.15, h: 0.34, y: 0.87 },
  uLeg: { w: 0.2, h: 0.42, y: 0.63 },
  lLeg: { w: 0.19, h: 0.42, y: 0.21 },
};

export class Fighter {
  constructor(battle, opts) {
    this.battle = battle;
    this.world = battle.world;
    this.facing = opts.facing;      // +1 faces right, -1 faces left
    this.team = opts.team;          // 'blue' | 'red'
    this.weapon = opts.weapon;
    this.stats = opts.stats;        // final battle stats
    this.maxHp = opts.stats.health;
    this.hp = this.maxHp;
    this.energy = Math.min(CONFIG.specials.maxEnergy, opts.stats.energy || 0);
    this.group = opts.group;
    this.state = 'idle';
    this.balance = 1;
    this.stateT = 0;
    this.cooldown = 0.4 + Math.random() * 0.3;
    this.walkPhase = Math.random() * 6;
    this.attack = null;
    this.specialsUsed = 0;
    this.kdImmune = 0;
    this.flash = 0;
    this.spin = 0;          // visual spin angle (sword special)
    this.power = 0;         // visual power-up glow
    this.stats_ = { damageDealt: 0, hits: 0, knockdowns: 0, specials: 0, crits: 0 };
    this._build(opts.x);
  }

  // ------------------------------------------------------------ build ----
  _build(x0) {
    const f = this.facing, D = BODY_DIMS, w = this.world;
    const mk = (name, x, y, shape, cat, extra = {}) => {
      const b = w.createBody({ type: 'dynamic', position: new Vec2(x0 + f * x, y), angularDamping: 2, linearDamping: 0.1 });
      b.createFixture({ shape, density: extra.density ?? 2, friction: extra.friction ?? 0.7, restitution: 0.05,
        filterGroupIndex: -this.group, filterCategoryBits: cat, filterMaskBits: cat === CAT.ARM ? CAT.GROUND : (CAT.GROUND | CAT.BODY | CAT.WEAPON),
        userData: { fighter: this, part: name } });
      b.setUserData({ fighter: this, part: name });
      return b;
    };
    const P = this.parts = {};
    P.torso = mk('torso', 0, D.torso.y, new Box(D.torso.w / 2, D.torso.h / 2), CAT.BODY, { density: 3 });
    P.head = mk('head', 0.03, D.head.y, new Circle(D.head.r), CAT.BODY, { density: 1.4 });
    for (const side of ['B', 'F']) {
      const lx = side === 'F' ? 0.08 : -0.08;
      P['uLeg' + side] = mk('uLeg' + side, lx, D.uLeg.y, new Box(D.uLeg.w / 2, D.uLeg.h / 2), CAT.BODY);
      P['lLeg' + side] = mk('lLeg' + side, lx, D.lLeg.y, new Box(D.lLeg.w / 2, D.lLeg.h / 2), CAT.BODY, { friction: 1.0 });
      const ax = side === 'F' ? 0.05 : -0.05;
      P['uArm' + side] = mk('uArm' + side, ax, D.uArm.y, new Box(D.uArm.w / 2, D.uArm.h / 2), CAT.ARM, { density: 1.5 });
      P['fArm' + side] = mk('fArm' + side, ax, D.fArm.y, new Box(D.fArm.w / 2, D.fArm.h / 2), CAT.ARM, { density: 1.5 });
    }
    // weapon hit-box: sensor fixture on the front forearm
    const ws = WEAPON_SHAPES[this.weapon];
    const g = ws.grip * DEG * f, hy = -D.fArm.h / 2;
    const dir = { x: Math.sin(g), y: -Math.cos(g) };       // grip direction in forearm space
    const nrm = { x: -dir.y, y: dir.x };
    const pts = [];
    for (const [t, s] of [[ws.from, -1], [ws.to, -1], [ws.to, 1], [ws.from, 1]]) {
      pts.push(new Vec2(dir.x * t + nrm.x * s * ws.width / 2, hy + dir.y * t + nrm.y * s * ws.width / 2));
    }
    this.weaponFixture = P.fArmF.createFixture({ shape: new Polygon(pts), density: 0, isSensor: true,
      filterGroupIndex: -this.group, filterCategoryBits: CAT.WEAPON, filterMaskBits: CAT.BODY, userData: { fighter: this, weapon: true } });
    this.weaponDir = dir; this.weaponTipLocal = { x: dir.x * ws.to, y: hy + dir.y * ws.to };

    const J = this.joints = {};
    const joint = (name, a, b, ax, ay, lo, hi, torque) => {
      const [l, u] = f > 0 ? [lo * DEG, hi * DEG] : [-hi * DEG, -lo * DEG];
      J[name] = w.createJoint(new RevoluteJoint({ enableLimit: true, lowerAngle: l, upperAngle: u, enableMotor: true, maxMotorTorque: torque, motorSpeed: 0 },
        a, b, new Vec2(x0 + f * ax, ay)));
      J[name].baseTorque = torque;
    };
    joint('neck', P.torso, P.head, 0.02, D.torso.y + D.torso.h / 2, -25, 25, 30);
    for (const side of ['B', 'F']) {
      const lx = side === 'F' ? 0.08 : -0.08, ax = side === 'F' ? 0.05 : -0.05;
      joint('hip' + side, P.torso, P['uLeg' + side], lx, D.uLeg.y + D.uLeg.h / 2, -70, 100, 60);
      joint('knee' + side, P['uLeg' + side], P['lLeg' + side], lx, D.lLeg.y + D.lLeg.h / 2, -130, 2, 45);
      joint('shoulder' + side, P.torso, P['uArm' + side], ax, D.uArm.y + D.uArm.h / 2 - 0.02, -60, 215, side === 'F' ? 60 : 25);
      joint('elbow' + side, P['uArm' + side], P['fArm' + side], ax, D.fArm.y + D.fArm.h / 2, -5, 150, side === 'F' ? 40 : 15);
    }
    this.totalMass = Object.values(P).reduce((s, b) => s + b.getMass(), 0);
  }

  destroy() {
    for (const b of Object.values(this.parts)) this.world.destroyBody(b);
  }

  get x() { return this.parts.torso.getPosition().x; }
  get y() { return this.parts.torso.getPosition().y; }
  get alive() { return this.hp > 0; }
  weaponTipWorld() { return this.parts.fArmF.getWorldPoint(new Vec2(this.weaponTipLocal.x, this.weaponTipLocal.y)); }

  // ---------------------------------------------------------- control ----
  _drive(name, targetDeg, gain = 14, torqueMult = 1) {
    const j = this.joints[name];
    const target = targetDeg * DEG * this.facing;
    const err = target - j.getJointAngle();
    j.setMotorSpeed(Math.max(-25, Math.min(25, err * gain)));
    const tone = Math.max(0.12, this.balance);
    j.setMaxMotorTorque(j.baseTorque * torqueMult * tone);
  }

  _groundDist() {
    const p = this.parts.torso.getPosition();
    let frac = 1;
    const len = 3;
    this.world.rayCast(p, new Vec2(p.x, p.y - len), (fix, pt, n, fr) => {
      const ud = fix.getUserData();
      if (!ud || !ud.ground) return -1;
      frac = fr; return fr;
    });
    return frac * len;
  }

  _balanceForces(dt, lean = 0) {
    const C = CONFIG.combat, T = this.parts.torso;
    const b = this.balance;
    if (b <= 0.001) return;
    // upright torque (shortest angle to target)
    let ang = T.getAngle() - lean * this.facing;
    ang = Math.atan2(Math.sin(ang), Math.cos(ang));
    const I = this.totalMass * 0.35;
    const torque = (-C.balanceStiffness * ang - C.balanceDamping * T.getAngularVelocity()) * I * b;
    T.applyTorque(torque, true);
    // hover spring keeps the hips at standing height
    const h = this._groundDist();
    const target = BODY_DIMS.torso.y - 0.02;
    if (h < target + 0.5) {
      const vy = T.getLinearVelocity().y;
      const g = -C.gravity;
      const acc = g * 0.92 + C.hoverStiffness * (target - h) - C.hoverDamping * vy;
      T.applyForceToCenter(new Vec2(0, Math.max(0, acc) * this.totalMass * b), true);
    }
    // keep the head upright too
    const H = this.parts.head;
    H.applyTorque((-40 * Math.atan2(Math.sin(H.getAngle()), Math.cos(H.getAngle())) - 4 * H.getAngularVelocity()) * 0.05 * b, true);
  }

  _move(vTarget) {
    const T = this.parts.torso, C = CONFIG.combat;
    const vx = T.getLinearVelocity().x;
    const f = (vTarget - vx) * C.moveAccel * this.totalMass * this.balance;
    T.applyForceToCenter(new Vec2(f, 0), true);
  }

  _legs(dt, speed) {
    const moving = Math.abs(speed) > 0.15;
    this.walkPhase += dt * (moving ? 9 + Math.abs(speed) * 2.5 : 0);
    const dirSign = Math.sign(speed * this.facing) || 1;
    if (moving) {
      const s = Math.sin(this.walkPhase) * dirSign;
      this._drive('hipF', 10 + s * 32); this._drive('hipB', 10 - s * 32);
      this._drive('kneeF', -12 - Math.max(0, -Math.cos(this.walkPhase)) * 45);
      this._drive('kneeB', -12 - Math.max(0, Math.cos(this.walkPhase)) * 45);
    } else {
      this._drive('hipF', 18); this._drive('hipB', -14);
      this._drive('kneeF', -10); this._drive('kneeB', -6);
    }
  }

  _arms(pose, gain = 14, torqueMult = 1) {
    this._drive('shoulderF', pose.S, gain, torqueMult);
    this._drive('elbowF', pose.E, gain, torqueMult);
  }

  // ------------------------------------------------------------ update ---
  update(dt, opp) {
    const C = CONFIG.combat, W = CONFIG.weapons[this.weapon], P = POSES[this.weapon];
    this.stateT += dt;
    this.cooldown -= dt;
    this.kdImmune -= dt;
    this.flash = Math.max(0, this.flash - dt * 4);
    this.power = Math.max(0, this.power - dt * 1.5);
    const dist = (opp.x - this.x) * this.facing;
    let speed = 0, lean = 0.05;

    switch (this.state) {
      case 'idle': {
        // breathing idle during slicing
        this.balance = 1;
        const br = Math.sin(this.battle.time * 2.2 + this.group) * 6;
        this._arms({ S: P.guard.S + br, E: P.guard.E });
        this._drive('shoulderB', -15 + br); this._drive('elbowB', 50);
        this._move(0); this._legs(dt, 0);
        // stay near the start position
        const home = this.homeX ?? this.x;
        this._move((home - this.x) * 2);
        break;
      }
      case 'fight': {
        this.balance = Math.min(1, this.balance + dt * 2.5);
        const range = W.range;
        const sp = CONFIG.specials[this.weapon];
        const canSpecial = this.energy >= CONFIG.specials.energyCost && this.specialsUsed < CONFIG.specials.maxPerRound && this.cooldown <= 0 && opp.alive;
        const specialRange = this.weapon === 'spear' ? sp.range : this.weapon === 'hammer' ? 2.1 : 1.8;
        if (canSpecial && dist < specialRange && (this.weapon !== 'spear' || dist > 1.3)) { this._startSpecial(); break; }
        if (dist > range * 0.92) speed = this.stats.moveSpeed;
        else if (this.weapon === 'spear' && dist < range * 0.6) speed = -this.stats.moveSpeed * 0.7; // keep distance
        else if (dist < 0.75) speed = -this.stats.moveSpeed * 0.5;
        if (dist < range && this.cooldown <= 0 && opp.alive) this._startAttack();
        this._arms(P.guard);
        this._drive('shoulderB', -10 + Math.sin(this.walkPhase) * 20); this._drive('elbowB', 40);
        this._move(speed * this.facing);
        this._legs(dt, speed * this.facing);
        lean = speed > 0 ? 0.12 : 0.02;
        break;
      }
      case 'attack': {
        this.balance = Math.min(1, this.balance + dt * 2.5);
        const a = this.attack;
        a.t += dt;
        if (a.t < W.windup) {
          this._arms(P.windup, 12, 1.2);
          lean = this.weapon === 'hammer' ? -0.15 : -0.05;
        } else if (a.t < W.windup + W.strike) {
          this._arms(P.strike, 30, 2.4);
          lean = 0.25;
          if (this.weapon === 'spear' && !a.lunged) { a.lunged = true; this._impulse(this.facing * 2.2, 0); }
          if (this.weapon !== 'spear' && !a.lunged) { a.lunged = true; this._impulse(this.facing * 0.9, 0); }
          if (!a.hit) this._checkWeaponHit(opp, null);
        } else if (a.t < W.windup + W.strike + W.recover) {
          this._arms(P.guard, 10);
        } else { this.state = 'fight'; this.attack = null; }
        this._drive('shoulderB', -30); this._drive('elbowB', 60);
        this._move(0); this._legs(dt, 0);
        break;
      }
      case 'special': this._updateSpecial(dt, opp); lean = 0.1; break;
      case 'stagger': {
        this.balance = Math.min(1, 0.25 + this.stateT / C.heavyStagger * 0.75);
        this._arms({ S: 120, E: 40 }, 6, 0.5);
        this._legs(dt, 0);
        if (this.stateT >= C.heavyStagger) this.state = 'fight';
        break;
      }
      case 'knockdown': {
        this.balance = 0;
        this._limp();
        if (this.stateT >= this.kdTime) { this.state = 'recover'; this.stateT = 0; }
        break;
      }
      case 'recover': {
        const k = Math.min(1, this.stateT / C.recoverTime);
        this.balance = 0.15 + 0.85 * k;
        // springy get-up: extra lift while rising
        if (this.stateT < C.recoverTime) {
          const T = this.parts.torso;
          T.applyForceToCenter(new Vec2(0, this.totalMass * 12 * (1 - k)), true);
        }
        this._arms({ S: 60, E: 60 }, 10);
        this._drive('shoulderB', 40); this._drive('elbowB', 40);
        this._legs(dt, 0);
        if (this.stateT >= C.recoverTime + 0.15) { this.state = 'fight'; this.kdImmune = 1.0; this.cooldown = Math.max(this.cooldown, 0.25); }
        break;
      }
      case 'dead': this.balance = 0; this._limp(0.02); break;
      case 'victory': {
        this.balance = 1;
        const t = this.stateT;
        this._arms({ S: 180 + Math.sin(t * 8) * 15, E: 10 }, 10);
        this._drive('shoulderB', 170 + Math.sin(t * 8 + 1) * 15); this._drive('elbowB', 10);
        this._legs(dt, 0); this._move(0);
        if (Math.floor(t / 0.7) !== this._hop && this._groundDist() < 1.25) { this._hop = Math.floor(t / 0.7); this._impulse(0, 3.2); }
        break;
      }
    }
    this._balanceForces(dt, lean);
    this._antiStuck(dt);
  }

  _limp(t = 0.12) {
    for (const j of Object.values(this.joints)) { j.setMotorSpeed(0); j.setMaxMotorTorque(j.baseTorque * t); }
  }

  _antiStuck(dt) {
    // never stay stuck lying down while supposed to be fighting
    if (this.state === 'fight' || this.state === 'attack') {
      const a = Math.abs(Math.atan2(Math.sin(this.parts.torso.getAngle()), Math.cos(this.parts.torso.getAngle())));
      this.badPose = a > 1.0 || this._groundDist() < 0.6 ? (this.badPose || 0) + dt : 0;
      if (this.badPose > 1.2) { this.state = 'recover'; this.stateT = 0; this.badPose = 0; this.attack = null; }
    }
  }

  _impulse(vx, vy, parts = null) {
    for (const b of parts || Object.values(this.parts)) b.applyLinearImpulse(new Vec2(vx * b.getMass(), vy * b.getMass()), b.getWorldCenter(), true);
  }

  _startAttack() {
    const W = CONFIG.weapons[this.weapon];
    this.state = 'attack';
    this.attack = { t: 0, hit: false };
    this.cooldown = W.cooldown * (0.9 + Math.random() * 0.2);
  }

  // Weapon sensor overlap with opponent body parts.
  _checkWeaponHit(opp, special) {
    for (let ce = this.parts.fArmF.getContactList(); ce; ce = ce.next) {
      const c = ce.contact;
      if (!c.isTouching()) continue;
      const fa = c.getFixtureA(), fb = c.getFixtureB();
      let other = null;
      if (fa === this.weaponFixture) other = fb; else if (fb === this.weaponFixture) other = fa;
      if (!other) continue;
      const ud = other.getUserData();
      if (!ud || ud.fighter !== opp || !opp.alive) continue;
      if (this.attack) this.attack.hit = true;
      this.battle.resolveHit(this, opp, ud.part, special);
      return true;
    }
    return false;
  }

  // ---------------------------------------------------------- specials ---
  _startSpecial() {
    this.state = 'special';
    this.stateT = 0;
    this.energy -= CONFIG.specials.energyCost;
    this.specialsUsed++;
    this.stats_.specials++;
    this.sp = { hits: 0, done: false, hopped: false };
    this.battle.emit({ type: 'special', fighter: this, name: CONFIG.specials[this.weapon].name });
  }

  _updateSpecial(dt, opp) {
    const S = CONFIG.specials[this.weapon], P = POSES[this.weapon], t = this.stateT;
    const dist = Math.abs(opp.x - this.x);
    this.balance = 1;
    if (this.weapon === 'sword') {
      this._arms(P.special, 16, 1.5);
      this._drive('shoulderB', 80); this._drive('elbowB', 10);
      this._legs(dt, 0);
      this._move(this.facing * 1.2);
      this.spin = (t / S.duration) * Math.PI * 4 * this.facing;
      const due = Math.floor((t / S.duration) * S.hits + 0.35);
      if (this.sp.hits < Math.min(due, S.hits)) {
        this.sp.hits++;
        if (dist < S.radius && opp.alive) this.battle.resolveHit(this, opp, 'torso', { mult: S.damageMult, knockback: S.knockback * (this.sp.hits === S.hits ? 1.5 : 0.7), dir: { x: this.facing, y: 0.4 } });
      }
      if (t >= S.duration) { this.spin = 0; this.state = 'fight'; this.cooldown = 0.5; }
    } else if (this.weapon === 'hammer') {
      if (t < S.windup) {
        this._arms(P.special, 12, 1.5);
        this._drive('shoulderB', 150); this._drive('elbowB', 30);
        if (!this.sp.hopped && t > S.windup * 0.4) { this.sp.hopped = true; this._impulse(this.facing * 1.0, 5.5); }
      } else {
        this._arms({ S: 5, E: 0 }, 40, 3);
        this._drive('shoulderB', 0); this._drive('elbowB', 0);
        if (!this.sp.done && t > S.windup + 0.12) {
          this.sp.done = true;
          const tip = this.weaponTipWorld();
          this.battle.emit({ type: 'shockwave', x: tip.x, y: 0.05, fighter: this });
          if (Math.abs(opp.x - tip.x) < S.radius && opp.alive) {
            this.battle.resolveHit(this, opp, 'torso', { mult: S.damageMult, knockback: S.knockback, dir: { x: this.facing * 0.55, y: S.upward } });
          }
        }
        if (t > S.windup + 0.6) { this.state = 'fight'; this.cooldown = 0.6; }
      }
      this._legs(dt, 0);
    } else if (this.weapon === 'spear') {
      this._arms(P.special, 24, 2);
      this._drive('shoulderB', -40); this._drive('elbowB', 20);
      const T = this.parts.torso;
      if (t < S.duration && !this.sp.done) {
        const vx = T.getLinearVelocity().x;
        T.applyForceToCenter(new Vec2((this.facing * S.chargeSpeed - vx) * 30 * this.totalMass, 0), true);
        this._legs(dt, this.facing * 6);
        if (this._checkWeaponHit(opp, { mult: S.damageMult, knockback: S.knockback, dir: { x: this.facing, y: 0.28 } })) this.sp.done = true;
      } else {
        this._legs(dt, 0); this._move(0);
      }
      if (t > S.duration + 0.25) { this.state = 'fight'; this.cooldown = 0.4; }
    }
  }

  // --------------------------------------------------------- reactions ---
  receiveHit(severity, dir, K, part) {
    const C = CONFIG.combat;
    this.flash = 1;
    const target = this.parts[part] || this.parts.torso;
    // whole-body shove + extra on the struck part (procedural hit impulse)
    const shove = severity === 'light' ? 0.4 : 0.75;
    this._impulse(dir.x * K * shove, dir.y * K * shove);
    target.applyLinearImpulse(new Vec2(dir.x * K * 0.6 * target.getMass() * 3, dir.y * K * 0.6 * target.getMass() * 3), target.getWorldCenter(), true);
    const T = this.parts.torso;
    if (severity === 'light') {
      this.balance = Math.min(this.balance, 0.7);
      T.applyAngularImpulse(-this.facing * 0.02 * K * this.totalMass, true);
    } else if (severity === 'heavy') {
      this.state = 'stagger'; this.stateT = 0; this.attack = null; this.spin = 0;
      T.applyAngularImpulse(this.facing * 0.06 * K * this.totalMass, true);
    } else if (severity === 'knockdown' || severity === 'finisher') {
      this.state = severity === 'finisher' ? 'dead' : 'knockdown';
      this.stateT = 0; this.attack = null; this.spin = 0;
      this.kdTime = C.knockdownDuration[0] + Math.random() * (C.knockdownDuration[1] - C.knockdownDuration[0]);
      T.applyAngularImpulse(this.facing * 0.12 * K * this.totalMass, true);
      if (severity === 'knockdown') this.stats_.knockdowns++;
    }
  }
}

// Knockdown probability rises from 0 at the heavy-hit threshold to certain
// at the knockdown threshold; heavier weapons add a flat bonus.
export function knockdownChance(K, W) {
  const C = CONFIG.combat;
  if (K < C.heavyHitThreshold) return 0;
  if (K >= C.knockdownThreshold) return 1;
  return Math.min(1, (K - C.heavyHitThreshold) / (C.knockdownThreshold - C.heavyHitThreshold) * 0.6 + (W.knockdownBonus || 0));
}

// ============================================================== BATTLE ====
export class Battle {
  constructor(playerStats, enemyStats) {
    const C = CONFIG.combat;
    this.world = new World({ gravity: new Vec2(0, C.gravity) });
    this.time = 0;
    this.fightTime = 0;
    this.events = [];
    this.phase = 'idle';      // idle → fight → (sudden) → over
    this.timeScale = 1;
    this.hitStop = 0;
    this.slowMo = 0;
    const ground = this.world.createBody({ type: 'static' });
    const gfx = { friction: 0.9, userData: { ground: true }, filterCategoryBits: CAT.GROUND, filterMaskBits: 0xffff };
    ground.createFixture(Object.assign({ shape: new Box(20, 0.5, new Vec2(0, -0.5), 0) }, gfx));
    const hw = C.arenaHalfWidth;
    ground.createFixture(Object.assign({ shape: new Box(0.3, 4, new Vec2(-hw - 0.3, 3), 0) }, gfx, { userData: { wall: true } }));
    ground.createFixture(Object.assign({ shape: new Box(0.3, 4, new Vec2(hw + 0.3, 3), 0) }, gfx, { userData: { wall: true } }));
    this.player = new Fighter(this, { x: -C.startX, facing: 1, team: 'blue', weapon: playerStats.weapon, stats: playerStats, group: 1 });
    this.enemy = new Fighter(this, { x: C.startX, facing: -1, team: 'red', weapon: enemyStats.weapon, stats: enemyStats, group: 2 });
    this.player.homeX = -C.startX; this.enemy.homeX = C.startX;
    this.winner = null;
  }

  emit(e) { this.events.push(e); }

  // live update of temporary stats during slicing (fighters are idle)
  applyStats(who, stats) {
    const f = who === 'player' ? this.player : this.enemy;
    const ratio = f.hp / f.maxHp;
    f.stats = stats; f.maxHp = stats.health; f.hp = f.maxHp * ratio;
    f.energy = Math.min(CONFIG.specials.maxEnergy, stats.energy || 0);
    f.power = 1;
  }

  start() {
    this.phase = 'fight'; this.fightTime = 0;
    for (const f of [this.player, this.enemy]) { f.hp = f.maxHp; f.state = 'fight'; f.stateT = 0; }
  }

  resolveHit(att, def, part, special) {
    if (this.phase === 'over' || !def.alive) return;
    const C = CONFIG.combat, W = CONFIG.weapons[att.weapon];
    const crit = !special && Math.random() < W.critChance;
    let dmg = att.stats.damage * (special ? special.mult : W.damageMult);
    if (crit) dmg *= C.critMultiplier;
    if (part === 'head') dmg *= C.headDamageMult;
    dmg = Math.max(1, Math.round(dmg));
    let K = (special ? special.knockback : W.knockback) * (1 + att.stats.damage * C.damageKnockbackScale);
    if (crit) K *= C.critKnockbackMult;
    K /= 1 + def.stats.stability / C.stabilityScale;
    const sudden = this.phase === 'sudden';
    if (sudden) dmg = Math.max(dmg, Math.ceil(def.hp));
    def.hp = Math.max(0, def.hp - dmg);
    att.stats_.damageDealt += dmg; att.stats_.hits++; if (crit) att.stats_.crits++;
    const eff = 1 + (att.stats.energyBonus || 0) / 100, effD = 1 + (def.stats.energyBonus || 0) / 100;
    if (att.state !== 'special') att.energy = Math.min(CONFIG.specials.maxEnergy, att.energy + C.energyPerHitDealt * eff);
    def.energy = Math.min(CONFIG.specials.maxEnergy, def.energy + C.energyPerHitTaken * effD);

    let severity = 'light';
    if (def.hp <= 0) severity = 'finisher';
    else if (def.kdImmune <= 0 && def.state !== 'knockdown' && Math.random() < knockdownChance(K, W)) severity = 'knockdown';
    else if (K >= C.heavyHitThreshold || crit) severity = 'heavy';

    const dir0 = special?.dir || { x: att.facing, y: severity === 'light' ? 0.15 : 0.35 };
    const dl = Math.hypot(dir0.x, dir0.y);
    const dir = { x: dir0.x / dl, y: dir0.y / dl };
    if (severity === 'finisher') K = Math.max(K, C.finisherLaunch);
    def.receiveHit(severity, dir, K, part);
    const p = def.parts[part] ? def.parts[part].getPosition() : def.parts.torso.getPosition();
    this.hitStop = severity === 'light' ? C.hitStop : C.hitStopHeavy;
    if (severity === 'finisher') { this.slowMo = C.finisherSlowMoTime; this.end(att === this.player ? 'player' : 'enemy', 'ko'); }
    this.emit({ type: 'hit', attacker: att, target: def, severity, crit, damage: dmg, x: p.x, y: p.y, special: !!special, part });
  }

  end(winner, reason) {
    if (this.phase === 'over') return;
    this.phase = 'over'; this.winner = winner; this.endReason = reason;
    const w = winner === 'player' ? this.player : this.enemy, l = winner === 'player' ? this.enemy : this.player;
    if (reason !== 'ko') { l.state = 'dead'; l.hp = Math.min(l.hp, l.hp); l.receiveHit('finisher', { x: w.facing * 0.7, y: 0.7 }, 6, 'torso'); }
    this.overT = 0;
    this.emit({ type: 'end', winner, reason });
  }

  step(dt) {
    // dt is real time; hit stop & slow-mo shape simulation time
    if (this.hitStop > 0) { this.hitStop -= dt; dt *= 0.05; }
    if (this.slowMo > 0) { this.slowMo -= dt; dt *= CONFIG.combat.finisherSlowMo; }
    const h = 1 / 120;
    this._acc = (this._acc || 0) + dt;
    let n = 0;
    while (this._acc >= h && n++ < 12) {
      this._acc -= h;
      this._tick(h);
    }
  }

  _tick(h) {
    this.time += h;
    const M = CONFIG.match;
    if (this.phase === 'fight' || this.phase === 'sudden') {
      this.fightTime += h;
      if (this.phase === 'fight' && this.fightTime >= M.battleDuration) {
        const pp = this.player.hp / this.player.maxHp, ep = this.enemy.hp / this.enemy.maxHp;
        if (Math.abs(pp - ep) < 1e-9) { this.phase = 'sudden'; this.suddenT = 0; this.emit({ type: 'sudden' }); }
        else this.end(pp > ep ? 'player' : 'enemy', 'time');
      } else if (this.phase === 'sudden') {
        this.suddenT += h;
        if (this.suddenT >= M.suddenDeathDuration) {
          const a = this.player.stats_.damageDealt, b = this.enemy.stats_.damageDealt;
          this.end(a === b ? (Math.random() < 0.5 ? 'player' : 'enemy') : a > b ? 'player' : 'enemy', 'time');
        }
      }
    }
    if (this.phase === 'over') {
      this.overT += h;
      const w = this.winner === 'player' ? this.player : this.enemy;
      if (this.overT > 0.9 && w.state !== 'victory' && w.state !== 'knockdown') { w.state = 'victory'; w.stateT = 0; }
    }
    this.player.update(h, this.enemy);
    this.enemy.update(h, this.player);
    this._separate();
    this.world.step(h, 10, 4);
  }

  // Keep the fighters on their own side (no passing through each other).
  _separate() {
    const p = this.player, e = this.enemy;
    const gap = e.x - p.x;
    if (gap < 0.6) {
      const f = (0.6 - gap) * 60;
      for (const b of [p.parts.torso]) b.applyForceToCenter(new Vec2(-f * p.totalMass, 0), true);
      for (const b of [e.parts.torso]) b.applyForceToCenter(new Vec2(f * e.totalMass, 0), true);
    }
  }

  destroy() { this.player.destroy(); this.enemy.destroy(); }
}
