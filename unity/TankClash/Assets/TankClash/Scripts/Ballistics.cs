using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    public enum HitType { None, Ground, Tank, Cover, Void }

    public struct Shot
    {
        public Vector3 origin, vel;
        public float delay;
        public int index;
    }

    public struct TraceResult
    {
        public HitType type;
        public Vector3 point;
        public float t;
        public Tank tank;
        public Cover cover;
    }

    /// <summary>Analytic projectile motion shared by the aim preview, real shells and the bot.</summary>
    public static class Ballistics
    {
        public const float PMIN = .12f, DT = 1f / 120f, MAXT = 9f;

        public static Vector3 Dir(float yaw, float pitch) =>
            new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));

        public static float Speed(UnitDef d, float power) => d.speed * Mathf.Sqrt(Mathf.Clamp(power, PMIN, 1));

        public static Vector3 PosAt(Vector3 p0, Vector3 v0, float t) =>
            new Vector3(p0.x + v0.x * t, p0.y + v0.y * t - .5f * World.G * t * t, p0.z + v0.z * t);

        public static Vector3 VelAt(Vector3 v0, float t) => new Vector3(v0.x, v0.y - World.G * t, v0.z);

        /// <summary>Flat-ground range for a unit at its default angle and a power.</summary>
        public static float Range(UnitDef d, float power)
        {
            float sp = Speed(d, power), a = d.defAngle * Mathf.Deg2Rad;
            return sp * sp * Mathf.Sin(2 * a) / World.G;
        }

        /// <summary>Power that reaches a flat distance at the default angle.</summary>
        public static float PowerFor(UnitDef d, float dist)
        {
            float a = d.defAngle * Mathf.Deg2Rad;
            return Mathf.Clamp(dist * World.G / Mathf.Sin(2 * a) / (d.speed * d.speed), PMIN, 1);
        }

        /// <summary>All shells of one trigger pull. Index 0..n-1 spread around the aim line.</summary>
        public static List<Shot> Compute(Tank t, float yaw, float pitch, float power, Vector3? originOverride = null)
        {
            var d = t.def;
            var list = new List<Shot>();
            int n = Mathf.Max(1, d.shots);
            float sp = Speed(d, power);
            for (int i = 0; i < n; i++)
            {
                float f = n > 1 ? i / (float)(n - 1) * 2 - 1 : 0;
                float y = yaw + d.spY * f * Mathf.Deg2Rad;
                float p = pitch + d.spP * (n > 1 ? Mathf.Sin(i * 2.4f) * .5f + (i % 2) * .5f : 0) * Mathf.Deg2Rad;
                var o = originOverride ?? t.Muzzle(i, n);
                list.Add(new Shot { origin = o, vel = Dir(y, p) * sp, delay = i * d.gap, index = i });
            }
            return list;
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Checks one segment of flight. ghost = ignore cover and rising terrain (aim preview).</summary>
        public static bool Segment(Vector3 a, Vector3 b, float vy, Tank shooter, bool ghost, out TraceResult res)
        {
            res = default;
            var d = b - a;
            float len = d.magnitude;
            if (len > 1e-5f)
            {
                int mask = ghost ? U.MaskTank : (U.MaskTank | U.MaskCover);
                int n = Physics.RaycastNonAlloc(a, d / len, hits, len, mask, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var h = hits[i];
                    if (shooter != null && h.collider.transform.IsChildOf(shooter.transform)) continue;
                    var tk = h.collider.GetComponentInParent<Tank>();
                    if (tk != null && tk.dead) continue;
                    if (h.distance < best)
                    {
                        best = h.distance;
                        res.point = h.point;
                        res.tank = tk;
                        res.cover = tk == null ? h.collider.GetComponentInParent<Cover>() : null;
                        res.type = tk != null ? HitType.Tank : HitType.Cover;
                    }
                }
                if (best < float.MaxValue)
                {
                    // ground might come first along the segment
                    if (GroundBetween(a, a + d / len * best, vy, ghost, out var gp)) { res = new TraceResult { type = HitType.Ground, point = gp }; }
                    return true;
                }
            }
            if (GroundBetween(a, b, vy, ghost, out var g)) { res = new TraceResult { type = HitType.Ground, point = g }; return true; }
            if (b.y < -6 || Mathf.Abs(b.x) > World.GX + 20 || Mathf.Abs(b.z) > World.GZ + 20) { res = new TraceResult { type = HitType.Void, point = b }; return true; }
            return false;
        }

        static bool GroundBetween(Vector3 a, Vector3 b, float vy, bool ghost, out Vector3 p)
        {
            p = b;
            if (ghost && vy > 0) return false;
            if (b.y >= World.H(b.x, b.z)) return false;
            if (a.y < World.H(a.x, a.z)) { p = a; return true; }
            float lo = 0, hi = 1;
            for (int i = 0; i < 12; i++)
            {
                float m = (lo + hi) / 2;
                var q = Vector3.Lerp(a, b, m);
                if (q.y < World.H(q.x, q.z)) hi = m; else lo = m;
            }
            p = Vector3.Lerp(a, b, hi);
            p.y = World.H(p.x, p.z);
            return true;
        }

        /// <summary>Simulates a full flight. Optional path collects points every step.</summary>
        public static TraceResult Trace(Vector3 o, Vector3 v, Tank shooter, bool ghost, List<Vector3> path = null, float maxT = MAXT)
        {
            Physics.SyncTransforms();
            var prev = o;
            path?.Add(o);
            for (float t = DT; t <= maxT; t += DT)
            {
                var p = PosAt(o, v, t);
                if (Segment(prev, p, v.y - World.G * t, shooter, ghost, out var r))
                {
                    r.t = t;
                    path?.Add(r.point);
                    return r;
                }
                path?.Add(p);
                prev = p;
            }
            return new TraceResult { type = HitType.Void, point = prev, t = maxT };
        }
    }

    /// <summary>A flying shell. Moves on the exact same curve as the preview and checks collisions every frame.</summary>
    public class Projectile : MonoBehaviour
    {
        public static int Live;
        public Tank shooter;
        public Vector3 p0, v0;
        public float t, wait;
        public float dmgMul = 1;
        public System.Action<Projectile> onDone;
        Vector3 prev;
        TrailRenderer trail;
        float smokeT;
        bool started;

        public static Projectile Fire(Tank s, Shot sh, float dmgMul)
        {
            var go = new GameObject("shell");
            var p = go.AddComponent<Projectile>();
            p.shooter = s; p.p0 = sh.origin; p.v0 = sh.vel; p.wait = sh.delay; p.dmgMul = dmgMul;
            go.transform.position = sh.origin;
            p.prev = sh.origin;
            Live++;
            p.BuildLook();
            go.SetActive(true);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.enabled = sh.delay <= 0;
            return p;
        }

        void BuildLook()
        {
            var d = shooter.def;
            Color c = U.C(0x2b2d31), tc = U.C(0xffffff, .5f);
            float s = .22f, tw = .16f;
            switch (d.proj)
            {
                case "heavy": s = .3f; tc = U.C(0xfff2c8, .55f); break;
                case "sniper": s = .14f; tc = U.C(0xffe08a, .8f); tw = .07f; break;
                case "rocket": s = .2f; c = U.C(0xd8d8d8); tc = U.C(0xbdbdbd, .6f); tw = .22f; break;
                case "mortar": s = .34f; tc = U.C(0xffffff, .35f); break;
                case "fire": s = .32f; c = U.C(0xff8a2e); tc = U.C(0xff6a1a, .6f); tw = .3f; break;
                case "pellet": s = .1f; c = U.C(0x1e1f22); tc = U.C(0xffe08a, .5f); tw = .05f; break;
                case "rail": s = .16f; c = U.C(0x9be8ff); tc = U.C(0x58d0ff, .9f); tw = .12f; break;
            }
            if (d.proj == "rocket")
            {
                U.Part(transform, U.PrimMesh(PrimitiveType.Capsule), Vector3.zero, new Vector3(s, s * 2.2f, s), c, new Vector3(90, 0, 0), false);
            }
            else U.Part(transform, U.PrimMesh(PrimitiveType.Sphere), Vector3.zero, Vector3.one * s, c, default, false);
            if (d.proj == "fire" || d.proj == "rail")
            {
                var l = gameObject.AddComponent<Light>();
                l.color = tc; l.range = 3; l.intensity = 2;
            }
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = d.proj == "rail" ? .35f : .45f;
            trail.startWidth = tw; trail.endWidth = 0;
            trail.sharedMaterial = FX.TrailMat(Color.white);
            trail.startColor = tc;
            var e = tc; e.a = 0;
            trail.endColor = e;
            trail.minVertexDistance = .1f;
            trail.emitting = false;
        }

        public Vector3 Vel => Ballistics.VelAt(v0, t);

        void Update()
        {
            float dt = Time.deltaTime;
            if (wait > 0)
            {
                wait -= dt;
                if (wait > 0) return;
                dt = -wait;
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
                Game.I.OnShellLaunch(this);
            }
            if (!started) { started = true; trail.emitting = true; }
            Physics.SyncTransforms();
            float target = t + dt;
            while (t < target)
            {
                float step = Mathf.Min(Ballistics.DT, target - t);
                t += step;
                var p = Ballistics.PosAt(p0, v0, t);
                if (Ballistics.Segment(prev, p, v0.y - World.G * t, shooter, false, out var res))
                {
                    transform.position = res.point;
                    Combat.Impact(shooter, res, dmgMul);
                    Finish();
                    return;
                }
                prev = p;
            }
            transform.position = prev;
            var v = Vel;
            if (v.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(v);
            if (shooter.def.proj == "rocket" || shooter.def.proj == "fire")
            {
                smokeT -= dt;
                if (smokeT <= 0) { smokeT = .04f; FX.Smoke(prev, shooter.def.proj == "fire" ? .3f : .22f, shooter.def.proj == "fire" ? U.C(0xff8a2e, .5f) : U.C(0xcfcfcf, .45f), .6f); }
            }
            if (t > Ballistics.MAXT) Finish();
        }

        void Finish()
        {
            Live--;
            onDone?.Invoke(this);
            if (trail != null) { trail.transform.SetParent(null); trail.emitting = false; Destroy(trail.gameObject, trail.time + .1f); }
            enabled = false;
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
            var l = GetComponent<Light>();
            if (l) l.enabled = false;
            Destroy(gameObject, 1);
        }
    }

    /// <summary>Damage, splash, craters, cover damage and hit statistics.</summary>
    public static class Combat
    {
        public static float TurnDamage; // damage the current shooter dealt to enemies this turn
        public static System.Action<Vector3, string, Color> OnFloat;
        static readonly Collider[] buf = new Collider[32];

        public static float Impact(Tank shooter, TraceResult r, float dmgMul)
        {
            var d = shooter.def;
            float dmg = d.dmg * dmgMul;
            float total = 0;
            var p = r.point;
            Color[] debris;
            if (r.type == HitType.Tank && r.tank != null) debris = new[] { Tank.TeamCol[r.tank.team], Tank.TeamDark[r.tank.team], U.C(0x3b4046) };
            else if (r.type == HitType.Cover && r.cover != null) debris = r.cover.palette;
            else debris = new[] { World.biome.ground, World.biome.ground2, World.biome.ground * .8f };
            if (r.type != HitType.Void)
            {
                FX.Explosion(p, d.radius, debris);
                Sfx.Play(d.radius >= 1.5f ? "boom" : "small", Mathf.Clamp01(.45f + d.radius * .25f), d.radius >= 2 ? .85f : 1.05f);
                Game.I?.Cam.Shake(Mathf.Clamp(.12f + d.radius * .1f, .1f, .45f));
            }
            if (r.type == HitType.Ground) World.AddCrater(p.x, p.z, d.craterR, d.craterD);

            // direct tank hit
            if (r.type == HitType.Tank && r.tank != null && r.tank.team != shooter.team)
            {
                float real = r.tank.Damage(dmg);
                total += real;
                OnFloat?.Invoke(r.tank.Top, "-" + Mathf.RoundToInt(dmg) + (real > 0 ? "" : ""), U.C(0xffd24a));
                if (r.tank.dead) shooter.kills++;
                Sfx.Play("hit", .7f);
            }
            // splash on enemy tanks
            foreach (var t in Tank.All.ToArray())
            {
                if (t.dead || t.team == shooter.team || t == r.tank) continue;
                var cp = t.col.ClosestPoint(p);
                float dist = Vector3.Distance(cp, p);
                if (dist >= d.radius) continue;
                float sd = dmg * .7f * (1 - dist / d.radius);
                if (sd < .5f) continue;
                float real = t.Damage(sd);
                total += real;
                OnFloat?.Invoke(t.Top, "-" + Mathf.RoundToInt(sd), U.C(0xffa34a));
                if (t.dead) shooter.kills++;
            }
            // cover
            if (r.type == HitType.Cover && r.cover != null) r.cover.Damage(dmg, p);
            int n = Physics.OverlapSphereNonAlloc(p, d.radius, buf, U.MaskCover);
            for (int i = 0; i < n; i++)
            {
                var c = buf[i].GetComponentInParent<Cover>();
                if (c == null || c == r.cover || c.hp <= 0) continue;
                float dist = Vector3.Distance(buf[i].ClosestPoint(p), p);
                c.Damage(dmg * .7f * (1 - dist / Mathf.Max(.01f, d.radius)), p);
            }
            if (total <= 0 && r.type != HitType.Void && r.type != HitType.Tank) OnFloat?.Invoke(p + Vector3.up, "MISS", U.C(0xffffff));
            shooter.dealt += total;
            TurnDamage += total;
            return total;
        }

        /// <summary>Airstrike bomb: area damage around a point against one team.</summary>
        public static float Bomb(Vector3 p, int victimTeam, float dmg, float radius)
        {
            float total = 0;
            FX.Explosion(p, radius, new[] { World.biome.ground, World.biome.ground2, World.biome.ground * .8f });
            Sfx.Play("boom", .8f, Random.Range(.85f, 1.05f));
            World.AddCrater(p.x, p.z, radius * .55f, .45f);
            foreach (var t in Tank.All.ToArray())
            {
                if (t.dead || t.team != victimTeam) continue;
                float dist = Vector3.Distance(t.col.ClosestPoint(p), p);
                if (dist >= radius) continue;
                float sd = dmg * (1 - .7f * dist / radius);
                total += t.Damage(sd);
                OnFloat?.Invoke(t.Top, "-" + Mathf.RoundToInt(sd), U.C(0xffa34a));
            }
            int n = Physics.OverlapSphereNonAlloc(p, radius, buf, U.MaskCover);
            for (int i = 0; i < n; i++)
            {
                var c = buf[i].GetComponentInParent<Cover>();
                if (c != null && c.hp > 0) c.Damage(dmg * .8f, p);
            }
            return total;
        }
    }
}
