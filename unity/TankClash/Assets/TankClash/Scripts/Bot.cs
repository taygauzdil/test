using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    /// <summary>Enemy AI: searches shots with the real ballistics, may drive to a better spot, may call an airstrike.</summary>
    public static class Bot
    {
        public class Plan
        {
            public Tank t;
            public float yaw, power, score;
            public Vector3? moveTo;
            public bool air;
            public Vector3 a, b;
        }

        const float STEP = 1f / 40f;
        public static float YawError = .035f, PowerError = .05f;

        /// <summary>Expected damage of a traced shot (direct + splash) against the other team.</summary>
        static float Score(Tank s, TraceResult r)
        {
            if (r.type == HitType.Void) return 0;
            float sc = 0;
            var d = s.def;
            foreach (var t in Tank.All)
            {
                if (t.dead) continue;
                if (r.type == HitType.Tank && r.tank == t)
                {
                    if (t.team == s.team) return -5;
                    sc += d.dmg * d.shots * (t.hp <= d.dmg * d.shots ? 1.5f : 1);
                    continue;
                }
                if (t.team == s.team) continue;
                float dist = Vector3.Distance(t.col.ClosestPoint(r.point), r.point);
                if (dist < d.radius) sc += d.dmg * .7f * (1 - dist / d.radius) * Mathf.Max(1, d.shots * .7f);
            }
            if (r.type == HitType.Cover) sc *= .6f;
            return sc;
        }

        static Tank Nearest(Vector3 p, int team)
        {
            Tank best = null; float bd = float.MaxValue;
            foreach (var t in Tank.All) if (!t.dead && t.team == team) { float d = (t.Pos - p).sqrMagnitude; if (d < bd) { bd = d; best = t; } }
            return best;
        }

        /// <summary>Best shot from a position (or the tank's current one).</summary>
        static Plan BestFrom(Tank s, Vector3 pos, int powerSteps, ref int traces)
        {
            Plan best = null;
            float pitch = s.def.defAngle * Mathf.Deg2Rad;
            foreach (var e in Tank.All)
            {
                if (e.dead || e.team == s.team) continue;
                var dv = e.Pos - pos;
                float dist = new Vector2(dv.x, dv.z).magnitude;
                float y0 = Mathf.Atan2(dv.x, dv.z);
                float p0 = Ballistics.PowerFor(s.def, dist);
                for (int i = 0; i < powerSteps; i++)
                {
                    float pw = Mathf.Clamp(p0 * (1 + (i - (powerSteps - 1) / 2f) * .045f), Ballistics.PMIN, 1);
                    var o = s.MuzzleAt(pos, y0, pitch);
                    var v = Ballistics.Dir(y0, pitch) * Ballistics.Speed(s.def, pw);
                    var r = TraceCoarse(o, v, s);
                    traces++;
                    float sc = Score(s, r);
                    if (best == null || sc > best.score) best = new Plan { t = s, yaw = y0, power = pw, score = sc };
                }
            }
            return best;
        }

        static TraceResult TraceCoarse(Vector3 o, Vector3 v, Tank shooter)
        {
            var prev = o;
            for (float t = STEP; t <= Ballistics.MAXT; t += STEP)
            {
                var p = Ballistics.PosAt(o, v, t);
                if (Ballistics.Segment(prev, p, v.y - World.G * t, shooter, false, out var r)) { r.t = t; return r; }
                prev = p;
            }
            return new TraceResult { type = HitType.Void, point = prev };
        }

        static bool PathClear(Tank t, Vector3 to)
        {
            var from = t.Pos + Vector3.up * .6f;
            var dst = to + Vector3.up * .6f;
            var d = dst - from;
            var hits = Physics.SphereCastAll(from, Mathf.Max(t.def.hx, t.def.hz) * .9f, d.normalized, d.magnitude, U.MaskCover | U.MaskTank);
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(t.transform)) continue;
                var tk = h.collider.GetComponentInParent<Tank>();
                if (tk != null && tk.dead) continue;
                return false;
            }
            return World.EdgeSD(to.x, to.z) < -1.6f;
        }

        public static IEnumerator Think(int[] streak, Action<Plan> done)
        {
            Physics.SyncTransforms();
            var mine = Tank.All.FindAll(t => t.team == 1 && !t.dead);
            var foes = Tank.All.FindAll(t => t.team == 0 && !t.dead);
            if (mine.Count == 0 || foes.Count == 0) { done(null); yield break; }

            // airstrike when the streak is full
            if (streak[1] >= 3 && UnityEngine.Random.value < .85f)
            {
                Plan ap = null;
                foreach (var f in foes)
                    for (int k = 0; k < 8; k++)
                    {
                        float ang = k * Mathf.PI / 8;
                        var dir = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                        var a = f.Pos - dir * 5.5f; var b = f.Pos + dir * 5.5f;
                        int n = 0;
                        foreach (var g in foes) { var cp = ClosestOnSeg(g.Pos, a, b); if (Vector3.Distance(cp, g.Pos) < 2) n++; }
                        if (ap == null || n > ap.score) ap = new Plan { air = true, a = a, b = b, score = n };
                    }
                if (ap != null)
                {
                    var j = new Vector3(UnityEngine.Random.Range(-.8f, .8f), 0, UnityEngine.Random.Range(-.8f, .8f));
                    ap.a += j; ap.b += j;
                    done(ap);
                    yield break;
                }
            }

            int traces = 0;
            Plan best = null;
            foreach (var s in mine)
            {
                var p = BestFrom(s, s.Pos, 5, ref traces);
                if (p != null && (best == null || p.score > best.score)) best = p;
                if (traces > 30) { traces = 0; yield return null; }
            }

            // try driving somewhere better (usually), like the prototype bot
            bool wantMove = best == null || best.score < 25 || UnityEngine.Random.value < .65f;
            if (wantMove)
            {
                Plan moveBest = null;
                foreach (var s in mine)
                {
                    var target = Nearest(s.Pos, 0);
                    if (target == null) continue;
                    for (int k = 0; k < 7; k++)
                    {
                        var toward = (target.Pos - s.Pos); toward.y = 0; toward.Normalize();
                        float ang = UnityEngine.Random.Range(-1.4f, 1.4f);
                        var dir = Quaternion.Euler(0, ang * Mathf.Rad2Deg, 0) * toward;
                        float len = s.def.move * UnityEngine.Random.Range(.45f, .95f);
                        var to = s.Pos + dir * len;
                        to.y = World.H(to.x, to.z);
                        if (!PathClear(s, to)) continue;
                        var p = BestFrom(s, to, 3, ref traces);
                        if (p == null) continue;
                        p.moveTo = to;
                        p.score += .5f;
                        if (moveBest == null || p.score > moveBest.score) moveBest = p;
                        if (traces > 24) { traces = 0; yield return null; }
                    }
                }
                if (moveBest != null && (best == null || moveBest.score >= best.score * .9f)) best = moveBest;
            }

            if (best == null)
            {
                var s = mine[UnityEngine.Random.Range(0, mine.Count)];
                var e = Nearest(s.Pos, 0);
                var dv = e.Pos - s.Pos;
                best = new Plan { t = s, yaw = Mathf.Atan2(dv.x, dv.z), power = Ballistics.PowerFor(s.def, new Vector2(dv.x, dv.z).magnitude) };
            }
            // aiming error
            best.yaw += UnityEngine.Random.Range(-YawError, YawError);
            best.power = Mathf.Clamp(best.power * (1 + UnityEngine.Random.Range(-PowerError, PowerError)), Ballistics.PMIN, 1);
            done(best);
        }

        public static Vector3 ClosestOnSeg(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; ab.y = 0;
            var ap = p - a; ap.y = 0;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            var c = a + ab * t;
            c.y = p.y;
            return c;
        }
    }
}
