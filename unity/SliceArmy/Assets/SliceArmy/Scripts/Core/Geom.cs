// SLICE ARMY — 2D convex polygon helpers (port of the geometry in js/board.js). Pure C#.
// Points may carry C = true: the edge from this vertex to the next is a CUT edge (flesh), else peel.
using System;
using System.Collections.Generic;

namespace SliceArmy
{
    public struct P2
    {
        public float X, Y; public bool C;
        public P2(float x, float y, bool c = false) { X = x; Y = y; C = c; }
        public override string ToString() => $"({X:F2},{Y:F2}{(C ? ",cut" : "")})";
    }

    public static class Geom
    {
        public static float Area(IList<P2> pts)
        {
            float a = 0; int n = pts.Count;
            for (int i = 0; i < n; i++) { var p = pts[i]; var q = pts[(i + 1) % n]; a += p.X * q.Y - q.X * p.Y; }
            return a / 2;
        }

        public static P2 Centroid(IList<P2> pts)
        {
            double cx = 0, cy = 0, a = 0; int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                var p = pts[i]; var q = pts[(i + 1) % n]; double c = (double)p.X * q.Y - (double)q.X * p.Y;
                a += c; cx += (p.X + q.X) * c; cy += (p.Y + q.Y) * c;
            }
            a *= 0.5;
            if (Math.Abs(a) < 1e-9) { float sx = 0, sy = 0; foreach (var p in pts) { sx += p.X; sy += p.Y; } return new P2(sx / n, sy / n); }
            return new P2((float)(cx / (6 * a)), (float)(cy / (6 * a)));
        }

        public static List<P2> EnsureCCW(List<P2> pts)
        {
            if (Area(pts) >= 0) return pts;
            int n = pts.Count; var o = new List<P2>(n);
            for (int k = 0; k < n; k++) o.Add(new P2(pts[n - 1 - k].X, pts[n - 1 - k].Y, pts[(2 * n - 2 - k) % n].C));
            return o;
        }

        /// <summary>Split a convex polygon by the infinite line through a→b. Returns left, right.</summary>
        public static void Split(IList<P2> pts, P2 a, P2 b, out List<P2> L, out List<P2> R)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float Side(P2 p) => dx * (p.Y - a.Y) - dy * (p.X - a.X);
            L = new List<P2>(); R = new List<P2>(); int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                var p = pts[i]; var q = pts[(i + 1) % n]; float sp = Side(p), sq = Side(q);
                if (sp > 0) L.Add(new P2(p.X, p.Y, p.C));
                else if (sp < 0) R.Add(new P2(p.X, p.Y, p.C));
                else { L.Add(new P2(p.X, p.Y, sq < 0 || p.C)); R.Add(new P2(p.X, p.Y, sq > 0 || p.C)); }
                if ((sp > 0 && sq < 0) || (sp < 0 && sq > 0))
                {
                    float t = sp / (sp - sq), mx = p.X + (q.X - p.X) * t, my = p.Y + (q.Y - p.Y) * t;
                    if (sp > 0) { L.Add(new P2(mx, my, true)); R.Add(new P2(mx, my, p.C)); }
                    else { L.Add(new P2(mx, my, p.C)); R.Add(new P2(mx, my, true)); }
                }
            }
        }

        public static bool SegIntersect(P2 p1, P2 p2, P2 p3, P2 p4)
        {
            float d = (p2.X - p1.X) * (p4.Y - p3.Y) - (p2.Y - p1.Y) * (p4.X - p3.X);
            if (Math.Abs(d) < 1e-12) return false;
            float t = ((p3.X - p1.X) * (p4.Y - p3.Y) - (p3.Y - p1.Y) * (p4.X - p3.X)) / d;
            float u = ((p3.X - p1.X) * (p2.Y - p1.Y) - (p3.Y - p1.Y) * (p2.X - p1.X)) / d;
            return t >= 0 && t <= 1 && u >= 0 && u <= 1;
        }

        public static int SegmentCrossings(IList<P2> pts, P2 a, P2 b)
        {
            int c = 0, n = pts.Count;
            for (int i = 0; i < n; i++) if (SegIntersect(a, b, pts[i], pts[(i + 1) % n])) c++;
            return c;
        }

        public static bool PointInPoly(IList<P2> pts, P2 p)
        {
            bool inside = false;
            for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
            {
                var a = pts[i]; var b = pts[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
            }
            return inside;
        }

        /// <summary>Remove near-duplicate / collinear vertices and cap the vertex count.</summary>
        public static List<P2> Simplify(IList<P2> pts, int maxVerts = 12)
        {
            var o = new List<P2>();
            foreach (var p0 in pts)
            {
                if (o.Count == 0) { o.Add(p0); continue; }
                var last = o[o.Count - 1];
                if (M.Hypot(p0.X - last.X, p0.Y - last.Y) > 0.02f) o.Add(p0);
                else { last.C = last.C || p0.C; o[o.Count - 1] = last; }
            }
            if (o.Count > 1)
            {
                var f = o[0]; var l = o[o.Count - 1];
                if (M.Hypot(f.X - l.X, f.Y - l.Y) <= 0.02f) { o.RemoveAt(o.Count - 1); var pl = o[o.Count - 1]; pl.C = pl.C || l.C; o[o.Count - 1] = pl; }
            }
            float Tri(P2 a, P2 b, P2 c) => Math.Abs((b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y)) / 2;
            bool changed = true;
            while (o.Count > 3 && changed)
            {
                changed = false;
                int best = -1; float bestA = float.PositiveInfinity;
                for (int i = 0; i < o.Count; i++)
                {
                    float ar = Tri(o[(i - 1 + o.Count) % o.Count], o[i], o[(i + 1) % o.Count]);
                    if (ar < bestA) { bestA = ar; best = i; }
                }
                if (bestA < 0.0015f || o.Count > maxVerts)
                {
                    int pi = (best - 1 + o.Count) % o.Count; var prev = o[pi]; prev.C = prev.C || o[best].C; o[pi] = prev;
                    o.RemoveAt(best); changed = true;
                }
            }
            return o;
        }

        /// <summary>Offset a convex CCW polygon by d (negative = inward). Used for peel bands and outlines.</summary>
        public static List<P2> OffsetConvex(IList<P2> pts, float d)
        {
            int n = pts.Count; var o = new List<P2>(n);
            for (int i = 0; i < n; i++)
            {
                var a = pts[(i - 1 + n) % n]; var b = pts[i]; var c = pts[(i + 1) % n];
                var n1 = Norm(b.Y - a.Y, a.X - b.X); var n2 = Norm(c.Y - b.Y, b.X - c.X);
                float mx = n1.X + n2.X, my = n1.Y + n2.Y, ml = M.Hypot(mx, my); if (ml == 0) ml = 1; mx /= ml; my /= ml;
                float cos = mx * n1.X + my * n1.Y;
                float k = d / Math.Max(0.35f, cos);
                o.Add(new P2(b.X + mx * k, b.Y + my * k));
            }
            return o;
        }
        static P2 Norm(float x, float y) { float l = M.Hypot(x, y); if (l == 0) l = 1; return new P2(x / l, y / l); }

        public static List<P2> Regular(int n, float r, float rot = 0)
        {
            var o = new List<P2>(n);
            for (int i = 0; i < n; i++) { double a = rot + (double)i / n * Math.PI * 2; o.Add(new P2((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r))); }
            return o;
        }
        public static List<P2> Rect(float w, float h) => new List<P2> { new P2(-w / 2, -h / 2), new P2(w / 2, -h / 2), new P2(w / 2, h / 2), new P2(-w / 2, h / 2) };
        public static P2 Rot(P2 p, float a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new P2(p.X * c - p.Y * s, p.X * s + p.Y * c, p.C); }
        public static List<P2> Tr(IList<P2> pts, float x, float y, float a = 0) { var o = new List<P2>(pts.Count); foreach (var p in pts) { var r = Rot(p, a); o.Add(new P2(r.X + x, r.Y + y)); } return o; }
    }
}
