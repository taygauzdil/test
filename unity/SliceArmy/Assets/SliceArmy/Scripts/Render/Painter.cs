// SLICE ARMY — a small HTML-canvas-like vector painter that builds vertex-coloured triangles.
// It lets the JS canvas drawing code (units, fruit, grinder, knife, effects) be ported almost 1:1.
// Coordinates are "CSS pixels" with y pointing DOWN (like canvas); the output transform maps them to UI space.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SliceArmy
{
    public struct Aff
    {
        public float a, b, c, d, e, f; // x' = a*x + c*y + e ; y' = b*x + d*y + f  (canvas convention)
        public static readonly Aff Identity = new Aff { a = 1, d = 1 };
        public Vector2 Apply(float x, float y) => new Vector2(a * x + c * y + e, b * x + d * y + f);
        public Aff Mul(Aff m) => new Aff // this * m
        {
            a = a * m.a + c * m.b, b = b * m.a + d * m.b,
            c = a * m.c + c * m.d, d = b * m.c + d * m.d,
            e = a * m.e + c * m.f + e, f = b * m.e + d * m.f + f,
        };
        public float ScaleEstimate => Mathf.Sqrt(Mathf.Abs(a * d - b * c));
    }

    public sealed class Grad
    {
        public float x0, y0, x1, y1; public List<(float t, Color c)> Stops = new List<(float, Color)>();
        public Grad(float x0, float y0, float x1, float y1) { this.x0 = x0; this.y0 = y0; this.x1 = x1; this.y1 = y1; }
        public Grad Add(float t, Color c) { Stops.Add((t, c)); return this; }
        public Grad Add(float t, string hex) => Add(t, Col.Hex(hex));
        public Color At(float x, float y)
        {
            float dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy;
            float t = l2 > 1e-9f ? ((x - x0) * dx + (y - y0) * dy) / l2 : 0;
            t = Mathf.Clamp01(t);
            if (Stops.Count == 0) return Color.white;
            if (t <= Stops[0].t) return Stops[0].c;
            for (int i = 1; i < Stops.Count; i++)
                if (t <= Stops[i].t) { var s0 = Stops[i - 1]; var s1 = Stops[i]; return Color.Lerp(s0.c, s1.c, (t - s0.t) / Mathf.Max(1e-6f, s1.t - s0.t)); }
            return Stops[Stops.Count - 1].c;
        }
    }

    /// <summary>Radial gradient approximated as centre colour → edge colour.</summary>
    public sealed class RadialGrad { public float cx, cy, r; public Color inner, outer; }

    public static class Col
    {
        static readonly Dictionary<string, Color> cache = new Dictionary<string, Color>();
        public static Color Hex(string hex)
        {
            if (cache.TryGetValue(hex, out var c)) return c;
            // #rgb, #rrggbb, #rrggbbaa (managed parser: no native call, works in edit-mode tests too)
            string h = hex.TrimStart('#');
            if (h.Length == 3) h = new string(new[] { h[0], h[0], h[1], h[1], h[2], h[2] });
            int V(int i) => System.Convert.ToInt32(h.Substring(i, 2), 16);
            c = h.Length >= 6 ? new Color(V(0) / 255f, V(2) / 255f, V(4) / 255f, h.Length >= 8 ? V(6) / 255f : 1f) : Color.magenta;
            cache[hex] = c; return c;
        }
        public static Color A(Color c, float a) { c.a *= a; return c; }
        public static Color Rgba(float r, float g, float b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);
    }

    public sealed class Painter
    {
        // indexed output (in output space)
        public readonly List<UIVertex> Verts = new List<UIVertex>(8192);
        public readonly List<int> Idx = new List<int>(16384);
        public Aff Output = Aff.Identity; // maps canvas px → UI local space
        public Aff T = Aff.Identity;
        public float Alpha = 1;
        readonly Stack<(Aff t, float alpha)> stack = new Stack<(Aff, float)>();

        // path (user space)
        readonly List<List<Vector2>> subpaths = new List<List<Vector2>>();
        readonly List<bool> closed = new List<bool>();
        List<Vector2> cur;

        // fill/stroke style
        public Color Fill = Color.white; public Grad FillGrad; public RadialGrad FillRad;
        public Color Stroke = Color.black; public float LineWidth = 1; public bool RoundCap = true, RoundJoin = true;

        public void Clear() { Verts.Clear(); Idx.Clear(); stack.Clear(); T = Aff.Identity; Alpha = 1; BeginPath(); }
        public void Save() => stack.Push((T, Alpha));
        public void Restore() { if (stack.Count > 0) { var s = stack.Pop(); T = s.t; Alpha = s.alpha; } }
        public void Translate(float x, float y) => T = T.Mul(new Aff { a = 1, d = 1, e = x, f = y });
        public void Rotate(float r) { float c = Mathf.Cos(r), s = Mathf.Sin(r); T = T.Mul(new Aff { a = c, b = s, c = -s, d = c }); }
        public void Scale(float x, float y) => T = T.Mul(new Aff { a = x, d = y });
        public void SetFill(Color c) { Fill = c; FillGrad = null; FillRad = null; }
        public void SetFill(string hex) => SetFill(Col.Hex(hex));
        public void SetFill(Grad g) { FillGrad = g; FillRad = null; }
        public void SetFill(RadialGrad g) { FillRad = g; FillGrad = null; }
        public Grad LinGrad(float x0, float y0, float x1, float y1) => new Grad(x0, y0, x1, y1);

        // ------------------------------------------------------------ path building
        public void BeginPath() { subpaths.Clear(); closed.Clear(); cur = null; }
        public void MoveTo(float x, float y) { cur = new List<Vector2> { new Vector2(x, y) }; subpaths.Add(cur); closed.Add(false); }
        public void LineTo(float x, float y) { if (cur == null) MoveTo(x, y); else cur.Add(new Vector2(x, y)); }
        public void ClosePath() { if (cur != null) { closed[closed.Count - 1] = true; var first = cur[0]; cur = new List<Vector2> { first }; subpaths.Add(cur); closed.Add(false); } }
        Vector2 Last => cur != null && cur.Count > 0 ? cur[cur.Count - 1] : Vector2.zero;
        int Segs(float rPx, float sweep) { float r = rPx * T.ScaleEstimate * OutScale; return Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(sweep) / (Mathf.PI * 2) * Mathf.Clamp(r * 0.9f, 10, 40)), 3, 64); }
        public float OutScale = 1;

        public void QuadTo(float cx, float cy, float x, float y)
        {
            var p0 = Last; int n = 10;
            for (int i = 1; i <= n; i++) { float t = i / (float)n, u = 1 - t; LineTo(u * u * p0.x + 2 * u * t * cx + t * t * x, u * u * p0.y + 2 * u * t * cy + t * t * y); }
        }
        public void BezierTo(float c1x, float c1y, float c2x, float c2y, float x, float y)
        {
            var p0 = Last; int n = 14;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n, u = 1 - t;
                LineTo(u * u * u * p0.x + 3 * u * u * t * c1x + 3 * u * t * t * c2x + t * t * t * x, u * u * u * p0.y + 3 * u * u * t * c1y + 3 * u * t * t * c2y + t * t * t * y);
            }
        }
        /// <summary>canvas arc(x, y, r, a0, a1, ccw)</summary>
        public void Arc(float x, float y, float r, float a0, float a1, bool ccw = false) => Ellipse(x, y, r, r, 0, a0, a1, ccw);
        public void Ellipse(float x, float y, float rx, float ry, float rot, float a0, float a1, bool ccw = false)
        {
            float sweep = a1 - a0;
            if (!ccw) { if (sweep < 0) sweep = sweep % (Mathf.PI * 2) + Mathf.PI * 2; if (a1 - a0 >= Mathf.PI * 2) sweep = Mathf.PI * 2; }
            else { if (sweep > 0) sweep = sweep % (Mathf.PI * 2) - Mathf.PI * 2; if (a0 - a1 >= Mathf.PI * 2) sweep = -Mathf.PI * 2; }
            if (Mathf.Abs(sweep) > Mathf.PI * 2) sweep = Mathf.Sign(sweep) * Mathf.PI * 2;
            int n = Segs(Mathf.Max(rx, ry), sweep);
            float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            for (int i = 0; i <= n; i++)
            {
                float a = a0 + sweep * i / n, px = Mathf.Cos(a) * rx, py = Mathf.Sin(a) * ry;
                float X = x + px * cr - py * sr, Y = y + px * sr + py * cr;
                if (i == 0 && cur == null) MoveTo(X, Y); else LineTo(X, Y);
            }
        }
        /// <summary>canvas arcTo for rounded rectangles.</summary>
        public void ArcTo(float x1, float y1, float x2, float y2, float r)
        {
            var p0 = Last; var p1 = new Vector2(x1, y1); var p2 = new Vector2(x2, y2);
            var v0 = (p0 - p1).normalized; var v2 = (p2 - p1).normalized;
            float ang = Mathf.Acos(Mathf.Clamp(Vector2.Dot(v0, v2), -1, 1));
            if (r <= 0 || ang < 1e-3f || Mathf.PI - ang < 1e-3f) { LineTo(x1, y1); return; }
            float dist = r / Mathf.Tan(ang / 2);
            var t0 = p1 + v0 * dist; var t2 = p1 + v2 * dist;
            var bis = (v0 + v2).normalized; var center = p1 + bis * (r / Mathf.Sin(ang / 2));
            float a0 = Mathf.Atan2(t0.y - center.y, t0.x - center.x), a1 = Mathf.Atan2(t2.y - center.y, t2.x - center.x);
            float cross = v0.x * v2.y - v0.y * v2.x; // orientation
            LineTo(t0.x, t0.y);
            float sweep = a1 - a0;
            bool ccw = cross > 0;
            if (!ccw) { while (sweep < 0) sweep += Mathf.PI * 2; } else { while (sweep > 0) sweep -= Mathf.PI * 2; }
            int n = Segs(r, sweep);
            for (int i = 1; i <= n; i++) { float a = a0 + sweep * i / n; LineTo(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r); }
        }
        public void RoundRect(float x, float y, float w, float h, float r)
        {
            BeginPath();
            MoveTo(x + r, y); ArcTo(x + w, y, x + w, y + h, r); ArcTo(x + w, y + h, x, y + h, r); ArcTo(x, y + h, x, y, r); ArcTo(x, y, x + w, y, r); ClosePath();
        }
        public void RectPath(float x, float y, float w, float h) { MoveTo(x, y); LineTo(x + w, y); LineTo(x + w, y + h); LineTo(x, y + h); ClosePath(); }

        // ------------------------------------------------------------ shapes shortcuts
        public void FillRect(float x, float y, float w, float h) { BeginPath(); RectPath(x, y, w, h); DoFill(); }
        public void FillCircle(float x, float y, float r) { BeginPath(); Arc(x, y, r, 0, Mathf.PI * 2); DoFill(); }
        public void FillEllipse(float x, float y, float rx, float ry, float rot = 0) { BeginPath(); Ellipse(x, y, rx, ry, rot, 0, Mathf.PI * 2); DoFill(); }

        // ------------------------------------------------------------ fill
        Color ColorAt(Vector2 user)
        {
            Color c;
            if (FillGrad != null) c = FillGrad.At(user.x, user.y);
            else if (FillRad != null) { float t = Mathf.Clamp01(Vector2.Distance(user, new Vector2(FillRad.cx, FillRad.cy)) / Mathf.Max(1e-4f, FillRad.r)); c = Color.Lerp(FillRad.inner, FillRad.outer, t); }
            else c = Fill;
            c.a *= Alpha; return c;
        }

        int V(Vector2 user, Color c) { var dv = T.Apply(user.x, user.y); var o = Output.Apply(dv.x, dv.y); Verts.Add(new UIVertex { position = new Vector3(o.x, o.y, 0), color = c, uv0 = new Vector4(0.5f, 0.5f, 0, 0) }); return Verts.Count - 1; }
        int VPre(Vector2 dev, Color c) { var o = Output.Apply(dev.x, dev.y); Verts.Add(new UIVertex { position = new Vector3(o.x, o.y, 0), color = c, uv0 = new Vector4(0.5f, 0.5f, 0, 0) }); return Verts.Count - 1; }
        void T3(int a, int b, int c) { Idx.Add(a); Idx.Add(b); Idx.Add(c); }

        public void DoFill()
        {
            for (int s = 0; s < subpaths.Count; s++)
            {
                var poly = subpaths[s];
                if (poly.Count < 3) continue;
                var pts = CleanPoly(poly);
                if (pts.Count < 3) continue;
                if (IsConvex(pts)) // fan from centroid keeps gradients smooth (shared vertices)
                {
                    var cen = Vector2.zero; foreach (var p in pts) cen += p; cen /= pts.Count;
                    int ci = V(cen, ColorAt(cen)), first = Verts.Count;
                    foreach (var p in pts) V(p, ColorAt(p));
                    for (int i = 0; i < pts.Count; i++) T3(ci, first + i, first + (i + 1) % pts.Count);
                }
                else foreach (var tri in EarClip(pts)) T3(V(tri.a, ColorAt(tri.a)), V(tri.b, ColorAt(tri.b)), V(tri.c, ColorAt(tri.c)));
            }
        }

        static List<Vector2> CleanPoly(List<Vector2> poly)
        {
            var o = new List<Vector2>(poly.Count);
            foreach (var p in poly) if (o.Count == 0 || (o[o.Count - 1] - p).sqrMagnitude > 1e-8f) o.Add(p);
            if (o.Count > 1 && (o[0] - o[o.Count - 1]).sqrMagnitude < 1e-8f) o.RemoveAt(o.Count - 1);
            return o;
        }
        static float SignedArea(List<Vector2> p) { float a = 0; for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; } return a / 2; }
        static bool IsConvex(List<Vector2> p)
        {
            int sign = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count]; var c = p[(i + 2) % p.Count];
                float cr = (b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x);
                if (Mathf.Abs(cr) < 1e-7f) continue;
                int s = cr > 0 ? 1 : -1;
                if (sign == 0) sign = s; else if (s != sign) return false;
            }
            return true;
        }
        static List<(Vector2 a, Vector2 b, Vector2 c)> EarClip(List<Vector2> input)
        {
            var res = new List<(Vector2, Vector2, Vector2)>();
            var p = new List<Vector2>(input);
            if (SignedArea(p) < 0) p.Reverse();
            int guard = 0;
            while (p.Count > 3 && guard++ < 4000)
            {
                bool clipped = false;
                for (int i = 0; i < p.Count; i++)
                {
                    var a = p[(i - 1 + p.Count) % p.Count]; var b = p[i]; var c = p[(i + 1) % p.Count];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 0) continue; // reflex
                    bool inside = false;
                    for (int j = 0; j < p.Count; j++)
                    {
                        var q = p[j]; if (q == a || q == b || q == c) continue;
                        if (InTri(q, a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add((a, b, c)); p.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break; // degenerate: give up gracefully
            }
            if (p.Count == 3) res.Add((p[0], p[1], p[2]));
            return res;
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        // ------------------------------------------------------------ stroke (user-space width, transformed)
        public void DoStroke()
        {
            var col = Stroke; col.a *= Alpha;
            float hw = LineWidth / 2;
            for (int s = 0; s < subpaths.Count; s++)
            {
                var poly = CleanPoly(subpaths[s]);
                if (poly.Count < 2) { continue; }
                bool cl = closed[s];
                int segCount = cl ? poly.Count : poly.Count - 1;
                for (int i = 0; i < segCount; i++) StrokeSeg(poly[i], poly[(i + 1) % poly.Count], hw, col);
                if (RoundJoin || RoundCap)
                {
                    for (int i = 0; i < poly.Count; i++)
                    {
                        bool end = !cl && (i == 0 || i == poly.Count - 1);
                        if (end) { if (RoundCap) Dot(poly[i], hw, col); continue; }
                        if (!RoundJoin) continue;
                        // only sharp corners need a round join (keeps tessellated arcs cheap)
                        var a = poly[(i - 1 + poly.Count) % poly.Count]; var b = poly[i]; var c = poly[(i + 1) % poly.Count];
                        var d0 = (b - a).normalized; var d1 = (c - b).normalized;
                        if (Vector2.Dot(d0, d1) < 0.93f) Dot(b, hw, col);
                    }
                }
            }
        }
        void StrokeSeg(Vector2 a, Vector2 b, float hw, Color col)
        {
            var d = b - a; float l = d.magnitude; if (l < 1e-6f) return;
            var n = new Vector2(-d.y, d.x) / l * hw;
            int i0 = V(a + n, col), i1 = V(b + n, col), i2 = V(b - n, col), i3 = V(a - n, col);
            T3(i0, i1, i2); T3(i0, i2, i3);
        }
        void Dot(Vector2 c, float r, Color col)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(r * T.ScaleEstimate * OutScale * 1.2f), 6, 20);
            int ci = V(c, col), first = Verts.Count;
            for (int i = 0; i < n; i++) { float a0 = i * Mathf.PI * 2 / n; V(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, col); }
            for (int i = 0; i < n; i++) T3(ci, first + i, first + (i + 1) % n);
        }

        /// <summary>Line segment in device space (already transformed coords) – used by trails.</summary>
        public void DeviceLine(Vector2 a, Vector2 b, float width, Color col)
        {
            var d = b - a; float l = d.magnitude; if (l < 1e-6f) return;
            var n = new Vector2(-d.y, d.x) / l * width / 2;
            col.a *= Alpha;
            int i0 = VPre(a + n, col), i1 = VPre(b + n, col), i2 = VPre(b - n, col), i3 = VPre(a - n, col);
            T3(i0, i1, i2); T3(i0, i2, i3);
        }

        /// <summary>Raw triangle in user space with per-vertex colours (used by fruit rind bands).</summary>
        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            ca.a *= Alpha; cb.a *= Alpha; cc.a *= Alpha; T3(V(a, ca), V(b, cb), V(c, cc));
        }
        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            col.a *= Alpha; int i0 = V(a, col), i1 = V(b, col), i2 = V(c, col), i3 = V(d, col); T3(i0, i1, i2); T3(i0, i2, i3);
        }

        public int TriangleCount => Idx.Count / 3;
        public const int MaxVertsPerMesh = 60000; // uGUI VertexHelper limit is 65000

        /// <summary>Writes triangles [startTri, …) into vh until the vertex budget is used; returns the next triangle.</summary>
        public int WriteChunk(VertexHelper vh, int startTri)
        {
            vh.Clear();
            var map = new Dictionary<int, int>();
            int t = startTri, tris = Idx.Count / 3;
            for (; t < tris; t++)
            {
                if (map.Count > MaxVertsPerMesh - 3) break;
                int a = Remap(vh, map, Idx[t * 3]), b = Remap(vh, map, Idx[t * 3 + 1]), c = Remap(vh, map, Idx[t * 3 + 2]);
                vh.AddTriangle(a, b, c);
            }
            return t;
        }
        /// <summary>Triangle index where a chunk starting at startTri ends (same budget rule as WriteChunk).</summary>
        public int ChunkEnd(int startTri)
        {
            var seen = new HashSet<int>();
            int t = startTri, tris = Idx.Count / 3;
            for (; t < tris; t++) { if (seen.Count > MaxVertsPerMesh - 3) break; seen.Add(Idx[t * 3]); seen.Add(Idx[t * 3 + 1]); seen.Add(Idx[t * 3 + 2]); }
            return t;
        }
        int Remap(VertexHelper vh, Dictionary<int, int> map, int src)
        {
            if (map.TryGetValue(src, out var d)) return d;
            d = map.Count; map[src] = d; vh.AddVert(Verts[src]); return d;
        }
        public void WriteTo(VertexHelper vh) => WriteChunk(vh, 0);
    }
}
