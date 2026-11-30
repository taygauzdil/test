// SLICE ARMY — particles, floating text and a pooled text layer (port of js/fx.js).
// All coordinates are view-local CSS pixels (y down), like the canvas version.
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public sealed class Particles
    {
        public enum Shape { Square, Spark, Circle }
        sealed class P { public float x, y, vx, vy, g, life, t, size, rot, vr, r0, r1; public Color color; public Shape shape; public bool ring; }
        readonly List<P> list = new List<P>();
        public int Count => list.Count;

        public struct Opt
        {
            public float? Angle; public float Spread, Speed, Up, Life, Size; public float? Gravity; public Shape Shape;
            public static Opt Default => new Opt { Spread = Mathf.PI * 2, Speed = 160, Life = 0.6f, Size = 4, Shape = Shape.Square };
        }

        public void Burst(float x, float y, Color[] colors, int n, Opt o)
        {
            if (o.Speed == 0) o.Speed = 160; if (o.Life == 0) o.Life = 0.6f; if (o.Size == 0) o.Size = 4; if (o.Spread == 0) o.Spread = Mathf.PI * 2;
            for (int i = 0; i < n; i++)
            {
                float a = o.Angle.HasValue ? o.Angle.Value + (Rng.Value - 0.5f) * o.Spread : Rng.Value * Mathf.PI * 2;
                float sp = o.Speed * (0.35f + Rng.Value * 0.8f);
                list.Add(new P
                {
                    x = x, y = y, vx = Mathf.Cos(a) * sp, vy = Mathf.Sin(a) * sp - o.Up, g = o.Gravity ?? 420,
                    life = o.Life * (0.6f + Rng.Value * 0.6f), size = o.Size * (0.6f + Rng.Value * 0.8f),
                    color = colors[Mathf.Min(colors.Length - 1, (int)(Rng.Value * colors.Length))], shape = o.Shape, rot = Rng.Value * 6, vr = (Rng.Value - 0.5f) * 12,
                });
            }
            if (list.Count > 1500) list.RemoveRange(0, list.Count - 1500);
        }
        public void Ring(float x, float y, Color color, float r, float life) => list.Add(new P { x = x, y = y, ring = true, r0 = 4, r1 = r, life = life <= 0 ? 0.4f : life, color = color });

        public void Update(float dt)
        {
            foreach (var p in list) { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vy += p.g * dt; p.rot += p.vr * dt; p.vx *= 0.985f; }
            list.RemoveAll(p => p.t >= p.life);
        }

        public void Render(Painter ctx)
        {
            foreach (var p in list)
            {
                float k = 1 - p.t / p.life;
                ctx.Save(); ctx.Alpha *= Mathf.Max(0, k);
                if (p.ring)
                {
                    float r = p.r0 + (p.r1 - p.r0) * (1 - k);
                    ctx.Stroke = p.color; ctx.LineWidth = 4 * k + 1; ctx.RoundJoin = false; ctx.RoundCap = false;
                    ctx.BeginPath(); ctx.Ellipse(p.x, p.y, r, r * 0.45f, 0, 0, Mathf.PI * 2); ctx.ClosePath(); ctx.DoStroke();
                    ctx.RoundJoin = true; ctx.RoundCap = true;
                    ctx.Restore(); continue;
                }
                ctx.SetFill(p.color);
                float s = p.size * (0.4f + k * 0.6f);
                if (p.shape == Shape.Spark) { ctx.Translate(p.x, p.y); ctx.Rotate(Mathf.Atan2(p.vy, p.vx)); ctx.FillRect(-s * 1.8f, -s * 0.3f, s * 3.6f, s * 0.6f); }
                else if (p.shape == Shape.Circle) ctx.FillCircle(p.x, p.y, s);
                else { ctx.Translate(p.x, p.y); ctx.Rotate(p.rot); ctx.FillRect(-s / 2, -s / 2, s, s); }
                ctx.Restore();
            }
        }
        public void Clear() => list.Clear();
    }

    public sealed class Floaters
    {
        sealed class F { public float x, y, t, life, size, vy; public string text; public Color color; }
        readonly List<F> list = new List<F>();
        public void Add(float x, float y, string text, Color color, float size = 18, float life = 1.1f, float vy = -55) => list.Add(new F { x = x, y = y, text = text, color = color, size = size, life = life, vy = vy });
        public void Update(float dt) { foreach (var f in list) { f.t += dt; f.y += f.vy * dt; } list.RemoveAll(f => f.t >= f.life); }
        public void Render(TextLayer tl)
        {
            if (tl == null) return;
            foreach (var f in list)
            {
                float k = f.t / f.life, pop = k < 0.12f ? 0.6f + k / 0.12f * 0.6f : k < 0.2f ? 1.2f - (k - 0.12f) / 0.08f * 0.2f : 1;
                float a = k > 0.7f ? 1 - (k - 0.7f) / 0.3f : 1;
                tl.Draw(f.text, f.x, f.y, f.size * pop, f.color, a, 0, 2.5f);
            }
        }
        public void Clear() => list.Clear();
    }
}
