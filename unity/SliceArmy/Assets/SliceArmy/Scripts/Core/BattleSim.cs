// SLICE ARMY — headless auto-battle simulation (port of js/battle.js). Pure C#, no UnityEngine.
// Arena coordinates: x in [0, width] (player on the left, enemy on the right), y in [0, depth], z = height.
using System;
using System.Collections.Generic;

namespace SliceArmy
{
    public sealed class RosterUnit { public int Uid; public string Type; public int Level; }

    public struct FormationPos { public int Uid; public float X, Y; }

    public sealed class PendingAttack { public BattleUnit Target; public float Release; public bool Done; }

    public sealed class BattleUnit
    {
        public int Id, SrcUid; public char Team; public string Type; public UnitStats St;
        public float Hp, MaxHp, X, Y, Z, Vx, Vy, Vz, Mx, My, Facing, Radius, Mass;
        public bool Alive = true; public BattleUnit Target;
        public float Retarget, Cd, AtkT, HitFlash, DashCd, DashT, DashBuff, DeadT, Spin, Rot, Walk;
        public PendingAttack Pending; public int Kills;
    }

    public sealed class Projectile
    {
        public BattleUnit Src, Target; public float Sx, Sy, Sz, Tx, Ty, T, Dur, Arc, Dmg, Kb; public char Team; public bool Done;
    }

    public enum BattleEventType { Hit, Death, Shoot, Slam, Swing, Dash, Miss }

    public struct BattleEvent
    {
        public BattleEventType Type; public float X, Y, Z, R, Dmg; public char Team; public bool Heavy; public string Unit;
    }

    public sealed class BattleState
    {
        public float T; public List<BattleUnit> Units = new List<BattleUnit>(); public List<Projectile> Projectiles = new List<Projectile>();
        public List<BattleEvent> Events = new List<BattleEvent>(); public char Winner = '\0'; // 'p','e','d'(draw)
        public bool Timeout, Forfeit; public int NextId = 1;
    }

    public static class BattleSim
    {
        // ------------------------------------------------------------------ FORMATION
        // Positions for a roster on team 'p' (left) or 'e' (right, mirrored).
        public static List<FormationPos> Formation(IList<RosterUnit> roster, char team)
        {
            var tank = new List<RosterUnit>(); var heavy = new List<RosterUnit>(); var flank = new List<RosterUnit>(); var back = new List<RosterUnit>();
            foreach (var u in roster)
            {
                var b = Config.Units[u.Type].Behavior;
                (b == Behavior.Tank ? tank : b == Behavior.Giant ? heavy : b == Behavior.Assassin ? flank : b == Behavior.Ranged ? back : tank).Add(u);
            }
            var output = new List<FormationPos>();
            float depth = Config.Arena.Depth, frontX = Config.Arena.FormationFrontX, spX = Config.Arena.FormationSpacingX, spY = Config.Arena.FormationSpacingY;
            float band = flank.Count > 0 ? 2.3f : 0.9f; // keep flanks free for assassins
            Func<float, int> capFor = sp => Math.Max(2, (int)Math.Floor((depth - band * 2) / sp) + 1);
            var cols = new List<(List<RosterUnit> units, float sp, float gap)>();
            void PushCols(List<RosterUnit> list, float sp, float gap)
            {
                int cap = capFor(sp);
                for (int i = 0; i < list.Count; i += cap) cols.Add((list.GetRange(i, Math.Min(cap, list.Count - i)), sp, gap));
            }
            PushCols(tank, spY, spX);
            PushCols(heavy, spY * 1.7f, spX * 1.9f);
            PushCols(back, spY, spX);
            float x = frontX; var xs = new List<float>();
            for (int i = 0; i < cols.Count; i++) { if (i > 0) x -= (cols[i].gap + cols[i - 1].gap) / 2; xs.Add(x); }
            const float minX = 0.7f;
            if (xs.Count > 0 && xs[xs.Count - 1] < minX)
            {
                float k = (frontX - minX) / Math.Max(0.01f, frontX - xs[xs.Count - 1]);
                for (int i = 0; i < xs.Count; i++) xs[i] = frontX - (frontX - xs[i]) * k;
            }
            for (int i = 0; i < cols.Count; i++)
            {
                int n = cols[i].units.Count;
                for (int j = 0; j < n; j++)
                {
                    float stagger = (i % 2) * 0.12f;
                    output.Add(new FormationPos { Uid = cols[i].units[j].Uid, X = xs[i], Y = depth / 2 + (j - (n - 1) / 2f) * cols[i].sp + stagger });
                }
            }
            // flanks: alternate top / bottom, stacking backwards from the front
            for (int k = 0; k < flank.Count; k++)
            {
                int side = k % 2 == 0 ? 1 : -1, idx = k / 2;
                int row = idx % 2, col = idx / 2;
                float y = depth / 2 + side * (depth / 2 - 0.85f - row * 1.0f);
                output.Add(new FormationPos { Uid = flank[k].Uid, X = Math.Max(minX, frontX - 0.4f - col * 1.0f), Y = y });
            }
            if (team == 'e') for (int i = 0; i < output.Count; i++) { var p = output[i]; p.X = Config.Arena.Width - p.X; output[i] = p; }
            return output;
        }

        // ------------------------------------------------------------------ BATTLE STATE
        public static BattleState Create(IList<RosterUnit> pRoster, IList<RosterUnit> eRoster)
        {
            var st = new BattleState();
            int cap = Config.Arena.MaxSimultaneousUnits / 2;
            foreach (var (team, roster) in new[] { ('p', pRoster), ('e', eRoster) })
            {
                var list = new List<RosterUnit>(); for (int i = 0; i < roster.Count && i < cap; i++) list.Add(roster[i]);
                var map = new Dictionary<int, FormationPos>(); foreach (var p in Formation(list, team)) map[p.Uid] = p;
                foreach (var r in list)
                {
                    var s = Units.Stats(r.Type, r.Level);
                    var p = map[r.Uid];
                    st.Units.Add(new BattleUnit
                    {
                        Id = st.NextId++, SrcUid = r.Uid, Team = team, Type = r.Type, St = s,
                        Hp = s.Hp, MaxHp = s.Hp, X = p.X, Y = p.Y, Facing = team == 'p' ? 1 : -1, Radius = s.Radius, Mass = s.Mass,
                        Retarget = Rng.Value * 0.2f, Cd = 0.25f + Rng.Value * 0.5f, DashCd = 0.6f + Rng.Value, Walk = Rng.Value * 6,
                    });
                }
            }
            return st;
        }

        static float Dist2(BattleUnit a, BattleUnit b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

        static BattleUnit PickTarget(BattleUnit u, List<BattleUnit> enemies)
        {
            var b = u.St.Behavior;
            BattleUnit best = null; float bestS = float.PositiveInfinity;
            foreach (var e in enemies)
            {
                float d = (float)Math.Sqrt(Dist2(u, e));
                float s = d;
                if (b == Behavior.Assassin)
                {
                    if (u.St.Def.TargetBias.TryGetValue(e.Type, out var bias)) s += bias;
                    s += e.Hp / e.MaxHp * 1.5f; // finish off weakened targets
                }
                else if (b == Behavior.Giant)
                {
                    int cluster = 0;
                    foreach (var o in enemies) if (o != e && Dist2(o, e) < u.St.AoeRadius * u.St.AoeRadius) cluster++;
                    s -= cluster * 0.9f;
                }
                else if (e.St.Behavior == Behavior.Tank && d < e.St.Def.TauntRadius + 1.2f)
                {
                    s -= 1.4f; // knights draw attention ("protect")
                }
                if (b == Behavior.Ranged && e.St.Behavior == Behavior.Assassin && d < 3) s -= 1.5f; // shoot the threat
                if (s < bestS) { bestS = s; best = e; }
            }
            return best;
        }

        static void ApplyHit(BattleState st, BattleUnit src, BattleUnit tgt, float dmg, float kb, float dirx, float diry, bool heavy)
        {
            if (!tgt.Alive) return;
            if (src.St.Def.BonusVs.TryGetValue(tgt.Type, out var bonus)) dmg = M.JsRound(dmg * bonus);
            tgt.Hp -= dmg;
            tgt.HitFlash = 0.14f;
            float m = Math.Max(0.6f, tgt.Mass);
            float resist = tgt.St.Behavior == Behavior.Tank ? 0.6f : 1;
            float imp = kb * resist / (float)Math.Sqrt(m);
            tgt.Vx += dirx * imp; tgt.Vy += diry * imp;
            if (heavy) tgt.Vz = Math.Max(tgt.Vz, imp * 0.8f);
            st.Events.Add(new BattleEvent { Type = BattleEventType.Hit, X = tgt.X, Y = tgt.Y, Z = tgt.Z, Team = tgt.Team, Heavy = heavy, Dmg = dmg, Unit = src.Type });
            if (tgt.Hp <= 0)
            {
                tgt.Hp = 0; tgt.Alive = false; tgt.DeadT = 0;
                src.Kills++;
                float fly = 2.5f + kb * 0.9f;
                tgt.Vx = dirx * fly + (Rng.Value - 0.5f) * 1.5f; tgt.Vy = diry * fly + (Rng.Value - 0.5f) * 1.5f;
                tgt.Vz = 3.5f + kb * 0.7f + Rng.Value * 2;
                tgt.Spin = (Rng.Value < 0.5f ? -1 : 1) * (6 + kb * 1.5f);
                st.Events.Add(new BattleEvent { Type = BattleEventType.Death, X = tgt.X, Y = tgt.Y, Team = tgt.Team, Unit = tgt.Type, Heavy = heavy });
            }
        }

        static float OrFacing(float v, float facing) => v != 0 && !float.IsNaN(v) ? v : facing; // JS `v || facing`

        static void ResolveAttack(BattleState st, BattleUnit u, List<BattleUnit> enemies)
        {
            var t = u.Pending.Target;
            var s = u.St;
            if (s.Behavior == Behavior.Ranged)
            {
                if (!t.Alive) return;
                float d = (float)Math.Sqrt(Dist2(u, t));
                st.Projectiles.Add(new Projectile
                {
                    Src = u, Target = t, Sx = u.X + u.Facing * 0.25f, Sy = u.Y, Sz = 0.7f, Tx = t.X, Ty = t.Y,
                    Dur = Math.Max(0.18f, d / s.Def.ArrowSpeed), Arc = 0.6f + d * s.Def.ArrowArc, Dmg = s.Dmg, Kb = s.Knockback, Team = u.Team,
                });
                st.Events.Add(new BattleEvent { Type = BattleEventType.Shoot, X = u.X, Y = u.Y, Team = u.Team });
                return;
            }
            if (s.Behavior == Behavior.Giant)
            {
                float cx = t.Alive ? t.X : u.X + u.Facing * s.Range, cy = t.Alive ? t.Y : u.Y;
                float ax = (u.X + cx) / 2 + (cx - u.X) * 0.3f, ay = (u.Y + cy) / 2 + (cy - u.Y) * 0.3f;
                st.Events.Add(new BattleEvent { Type = BattleEventType.Slam, X = ax, Y = ay, R = s.AoeRadius, Team = u.Team });
                foreach (var e in enemies)
                {
                    if (!e.Alive) continue;
                    float dx = e.X - ax, dy = e.Y - ay, d = M.Hypot(dx, dy);
                    if (d <= s.AoeRadius + e.Radius)
                    {
                        float n = d > 0.01f ? 1 / d : 0;
                        float fall = 1 - 0.35f * Math.Min(1, d / (s.AoeRadius + e.Radius));
                        ApplyHit(st, u, e, M.JsRound(s.Dmg * fall), s.Knockback * fall, OrFacing(dx * n, u.Facing), dy * n, true);
                    }
                }
                return;
            }
            if (!t.Alive) return;
            float dist = (float)Math.Sqrt(Dist2(u, t));
            if (dist > s.Range + u.Radius + t.Radius + 0.6f) return; // target slipped away
            float dmg = s.Dmg, kb = s.Knockback; bool heavy = false;
            if (u.DashBuff > 0) { dmg = M.JsRound(dmg * s.Def.DashDamageMult); kb *= 1.8f; heavy = true; u.DashBuff = 0; }
            float nn = dist > 0.01f ? 1 / dist : 0;
            ApplyHit(st, u, t, dmg, kb, OrFacing((t.X - u.X) * nn, u.Facing), (t.Y - u.Y) * nn, heavy);
            st.Events.Add(new BattleEvent { Type = BattleEventType.Swing, X = u.X, Y = u.Y, Team = u.Team, Unit = u.Type });
        }

        public static float WindupFor(Behavior b) => b == Behavior.Giant ? 0.55f : b == Behavior.Ranged ? 0.28f : b == Behavior.Assassin ? 0.14f : 0.3f;

        public static void Step(BattleState st, float dt)
        {
            if (st.Winner != '\0') return;
            float width = Config.Arena.Width, depth = Config.Arena.Depth;
            st.T += dt;
            var P = new List<BattleUnit>(); var E = new List<BattleUnit>();
            foreach (var u in st.Units) if (u.Alive) (u.Team == 'p' ? P : E).Add(u);

            // randomized update order keeps the simulation fair for both teams
            for (int i = st.Units.Count - 1; i > 0; i--) { int j = (int)Math.Floor(Rng.Value * (i + 1)); if (j > i) j = i; var tmp = st.Units[i]; st.Units[i] = st.Units[j]; st.Units[j] = tmp; }
            foreach (var u in st.Units)
            {
                if (!u.Alive)
                {
                    // ragdoll-ish corpse flight
                    u.DeadT += dt;
                    u.X += u.Vx * dt; u.Y += u.Vy * dt; u.Z += u.Vz * dt; u.Vz -= 22 * dt;
                    u.Rot += u.Spin * dt;
                    if (u.Z <= 0)
                    {
                        u.Z = 0;
                        if (u.Vz < -2) { u.Vz = -u.Vz * 0.35f; u.Spin *= 0.5f; } else u.Vz = 0;
                        float kk = (float)Math.Exp(-4 * dt); u.Vx *= kk; u.Vy *= kk; u.Spin *= (float)Math.Exp(-3 * dt);
                    }
                    continue;
                }
                var s = u.St;
                var enemies = u.Team == 'p' ? E : P;
                u.Cd -= dt; u.HitFlash = Math.Max(0, u.HitFlash - dt); u.Retarget -= dt; u.DashCd -= dt;
                if (u.DashBuff > 0) u.DashBuff -= dt;
                if (enemies.Count == 0) { u.Mx = u.My = 0; continue; }
                if (u.Target == null || !u.Target.Alive || u.Retarget <= 0)
                {
                    u.Target = PickTarget(u, enemies);
                    u.Retarget = Config.Arena.RetargetInterval * (0.8f + Rng.Value * 0.4f);
                }
                var t = u.Target;
                float dx = t.X - u.X, dy = t.Y - u.Y, d = M.Hypot(dx, dy); if (d == 0) d = 0.001f;
                float reach = s.Range + u.Radius + t.Radius;
                if (Math.Abs(dx) > 0.05f) u.Facing = dx > 0 ? 1 : -1;
                float mx = 0, my = 0;

                if (u.AtkT > 0) // attack windup in progress
                {
                    u.AtkT -= dt;
                    if (u.Pending != null && u.AtkT <= u.Pending.Release && !u.Pending.Done) { u.Pending.Done = true; ResolveAttack(st, u, enemies); }
                    if (u.AtkT <= 0) u.Pending = null;
                }
                else if (u.DashT > 0)
                {
                    u.DashT -= dt;
                    mx = dx / d * s.Def.DashSpeed; my = dy / d * s.Def.DashSpeed;
                    if (d <= reach) u.DashT = 0;
                }
                else
                {
                    if (s.Behavior == Behavior.Ranged)
                    {
                        BattleUnit near = null; float nd = float.PositiveInfinity;
                        foreach (var e in enemies) { float q = Dist2(u, e); if (q < nd && e.St.Behavior != Behavior.Ranged) { nd = q; near = e; } }
                        nd = (float)Math.Sqrt(nd);
                        if (near != null && nd < s.Def.KiteDistance && u.Cd > 0.15f) { mx = (u.X - near.X) / nd * s.MoveSpeed; my = (u.Y - near.Y) / nd * s.MoveSpeed; }
                        else if (d > reach * 0.95f) { mx = dx / d * s.MoveSpeed; my = dy / d * s.MoveSpeed; }
                    }
                    else if (d > reach * 0.95f)
                    {
                        if (s.Behavior == Behavior.Assassin && u.DashCd <= 0 && d < s.Def.DashRange + reach)
                        {
                            u.DashT = 0.42f; u.DashCd = s.Def.DashCooldown; u.DashBuff = 0.9f;
                            st.Events.Add(new BattleEvent { Type = BattleEventType.Dash, X = u.X, Y = u.Y, Team = u.Team });
                        }
                        mx = dx / d * s.MoveSpeed; my = dy / d * s.MoveSpeed;
                        // assassins swing wide around the frontline
                        if (s.Behavior == Behavior.Assassin && d > 2.5f) { float side = u.Y < depth / 2 ? -1 : 1; my += side * s.MoveSpeed * 0.35f; }
                    }
                    if (d <= reach && u.Cd <= 0)
                    {
                        float wind = WindupFor(s.Behavior);
                        float rel = s.Behavior == Behavior.Giant ? 0.08f : wind * 0.35f;
                        u.AtkT = wind; u.Pending = new PendingAttack { Target = t, Release = rel };
                        u.Cd = s.AtkInterval * (0.92f + Rng.Value * 0.16f);
                    }
                }
                u.Mx = mx; u.My = my;
            }

            // integrate + knockback damping + hop
            float fr = (float)Math.Exp(-Config.Arena.Friction * dt);
            foreach (var u in st.Units)
            {
                if (!u.Alive) continue;
                float sp = M.Hypot(u.Mx, u.My);
                if (sp > 0.05f) u.Walk += dt * (6 + sp * 2);
                u.X += (u.Mx + u.Vx) * dt; u.Y += (u.My + u.Vy) * dt;
                if (u.Z > 0 || u.Vz > 0) { u.Z += u.Vz * dt; u.Vz -= 24 * dt; if (u.Z <= 0) { u.Z = 0; u.Vz = 0; } }
                if (u.Z <= 0) { u.Vx *= fr; u.Vy *= fr; }
            }
            // crowd separation (soft physics)
            var alive = new List<BattleUnit>(); foreach (var u in st.Units) if (u.Alive) alive.Add(u);
            float sepK = Math.Min(1, Config.Arena.SeparationStrength * dt);
            for (int i = 0; i < alive.Count; i++)
            {
                var a = alive[i];
                for (int j = i + 1; j < alive.Count; j++)
                {
                    var b = alive[j];
                    float dx = b.X - a.X, dy = b.Y - a.Y, rr = a.Radius + b.Radius;
                    if (Math.Abs(dx) > rr || Math.Abs(dy) > rr) continue;
                    float d = M.Hypot(dx, dy);
                    if (d >= rr) continue;
                    float nx = d > 0.0001f ? dx / d : Rng.Value - 0.5f, ny = d > 0.0001f ? dy / d : Rng.Value - 0.5f;
                    float over = (rr - d) * sepK;
                    float wa = b.Mass / (a.Mass + b.Mass), wb = a.Mass / (a.Mass + b.Mass);
                    a.X -= nx * over * wa; a.Y -= ny * over * wa; b.X += nx * over * wb; b.Y += ny * over * wb;
                }
            }
            foreach (var u in st.Units)
            {
                if (!u.Alive) continue;
                u.X = Math.Max(u.Radius, Math.Min(width - u.Radius, u.X));
                u.Y = Math.Max(u.Radius * 0.6f, Math.Min(depth - u.Radius * 0.6f, u.Y));
            }
            // projectiles (curved arrows, home in on their target)
            foreach (var p in st.Projectiles)
            {
                p.T += dt / p.Dur;
                if (p.Target.Alive) { p.Tx = p.Target.X; p.Ty = p.Target.Y; }
                if (p.T >= 1 && !p.Done)
                {
                    p.Done = true;
                    if (p.Target.Alive)
                    {
                        float dx = p.Tx - p.Sx, dy = p.Ty - p.Sy, d = M.Hypot(dx, dy); if (d == 0) d = 1;
                        ApplyHit(st, p.Src, p.Target, p.Dmg, p.Kb, dx / d, dy / d, false);
                    }
                    else st.Events.Add(new BattleEvent { Type = BattleEventType.Miss, X = p.Tx, Y = p.Ty });
                }
            }
            st.Projectiles.RemoveAll(p => p.Done);

            // outcome
            int pa = 0, ea = 0;
            foreach (var u in st.Units) if (u.Alive) { if (u.Team == 'p') pa++; else ea++; }
            if (pa == 0 || ea == 0) st.Winner = pa == 0 && ea == 0 ? 'd' : pa > 0 ? 'p' : 'e';
            else if (st.T >= Config.Arena.MaxBattleDuration)
            {
                float Frac(char team) { float h = 0, m = 0; foreach (var u in st.Units) if (u.Team == team) { m += u.MaxHp; h += Math.Max(0, u.Hp); } return m > 0 ? h / m : 0; }
                float fp = Frac('p'), fe = Frac('e');
                st.Winner = fp == fe ? 'd' : fp > fe ? 'p' : 'e';
                st.Timeout = true;
            }
        }
    }
}
