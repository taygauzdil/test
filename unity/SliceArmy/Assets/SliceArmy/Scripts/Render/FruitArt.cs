// SLICE ARMY — juicy fruit pieces (port of _drawPiece in js/board.js): outline, flesh with a pattern that stays
// continuous across cuts, peel/pith bands along original edges and a juicy line along cut edges.
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public static class FruitArt
    {
        // Fruit theme per colour. Flesh is what a cut exposes; the peel only lines original edges.
        public sealed class Fruit { public Color Flesh, FleshLight, Seed, Peel, Pith, Juice; }
        public static readonly Dictionary<string, Fruit> Fruits = new Dictionary<string, Fruit>
        {
            { "red",    new Fruit { Flesh = Col.Hex("#ff4b5c"), FleshLight = Col.Hex("#ff8a95"), Seed = Col.Hex("#2a1418"), Peel = Col.Hex("#2f9e44"), Pith = Col.Hex("#eaf8d6"), Juice = Col.Hex("#ff3048") } }, // watermelon
            { "blue",   new Fruit { Flesh = Col.Hex("#5aa6ff"), FleshLight = Col.Hex("#a9d2ff"), Seed = Col.Hex("#183580"), Peel = Col.Hex("#1d3a8f"), Pith = Col.Hex("#b9dcff"), Juice = Col.Hex("#3f8cff") } }, // frost-berry
            { "purple", new Fruit { Flesh = Col.Hex("#b768ff"), FleshLight = Col.Hex("#dcb6ff"), Seed = Col.Hex("#3b1060"), Peel = Col.Hex("#4a1580"), Pith = Col.Hex("#efdcff"), Juice = Col.Hex("#a24cff") } }, // plum
            { "yellow", new Fruit { Flesh = Col.Hex("#ffd84a"), FleshLight = Col.Hex("#fff0a8"), Seed = Col.Hex("#fff7d6"), Peel = Col.Hex("#f2a100"), Pith = Col.Hex("#fff6cf"), Juice = Col.Hex("#ffcc1a") } }, // lemon
        };
        const float UvTile = 0.95f; // metres covered by one pattern tile

        // ------------------------------------------------------------------ flesh pattern (pattern space, per colour)
        struct Feature { public float X, Y, Rx, Ry, Rot, R; public int Kind; } // Kind 0 blob light, 1 blob dark, 2 seed
        static Dictionary<string, Feature[]> patterns;
        static Feature[] PatternFor(string color)
        {
            if (patterns == null)
            {
                patterns = new Dictionary<string, Feature[]>();
                var rnd = new System.Random(1234);
                foreach (var c in Config.ColorOrder)
                {
                    var l = new List<Feature>();
                    float px = UvTile / 128f; // texture pixel → metres (the JS texture was 128 px per tile)
                    for (int i = 0; i < 14; i++) { float r = (4 + (float)rnd.NextDouble() * 11) * px; l.Add(new Feature { X = (float)rnd.NextDouble() * UvTile, Y = (float)rnd.NextDouble() * UvTile, Rx = r, Ry = r * 0.7f, Rot = (float)rnd.NextDouble() * 3, R = r, Kind = rnd.NextDouble() < 0.5 ? 0 : 1 }); }
                    for (int i = 0; i < 6; i++)
                    {
                        float rx, ry;
                        if (c == "red") { rx = 8 * 1.15f * px; ry = 14 * 1.15f * px; } else if (c == "blue") { rx = ry = 7 * 1.15f * px; } else if (c == "purple") { rx = 6 * 1.15f * px; ry = 10 * 1.15f * px; } else { rx = 6 * 1.15f * px; ry = 11 * 1.15f * px; }
                        l.Add(new Feature { X = (float)rnd.NextDouble() * UvTile, Y = (float)rnd.NextDouble() * UvTile, Rx = rx, Ry = ry, Rot = (float)rnd.NextDouble() * 3, R = Mathf.Max(rx, ry), Kind = 2 });
                    }
                    patterns[c] = l.ToArray();
                }
            }
            return patterns[color];
        }

        /// <summary>Draws one fruit piece in its local frame (painter already transformed to the piece).</summary>
        public static void Draw(Painter ctx, Piece piece)
        {
            var F = Fruits[piece.Color];
            if (!piece.HasUv) { piece.HasUv = true; piece.UvAngle = Rng.Value * 0.5f - 0.25f; piece.UvOff = new Vector2(Rng.Value * 2, Rng.Value * 2); }
            var P = piece.Local;
            // outline
            var outline = Geom.OffsetConvex(P, 0.055f);
            ctx.SetFill("#1a1426"); ctx.BeginPath(); for (int i = 0; i < outline.Count; i++) { if (i == 0) ctx.MoveTo(outline[i].X, outline[i].Y); else ctx.LineTo(outline[i].X, outline[i].Y); } ctx.ClosePath(); ctx.DoFill();
            // flesh base
            ctx.SetFill(F.Flesh); ctx.BeginPath(); for (int i = 0; i < P.Count; i++) { if (i == 0) ctx.MoveTo(P[i].X, P[i].Y); else ctx.LineTo(P[i].X, P[i].Y); } ctx.ClosePath(); ctx.DoFill();
            // pattern features (continuous across cuts): pattern uv = R(uvAngle)·local + uvOff
            float ca = Mathf.Cos(piece.UvAngle), sa = Mathf.Sin(piece.UvAngle);
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (var p in P) { float u = p.X * ca - p.Y * sa + piece.UvOff.x, v = p.X * sa + p.Y * ca + piece.UvOff.y; u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v); }
            var feats = PatternFor(piece.Color);
            var inner = Geom.OffsetConvex(P, -0.03f);
            List<P2> seedInset = null; float seedR = -1;
            for (int ty = Mathf.FloorToInt(v0 / UvTile) - 1; ty <= Mathf.FloorToInt(v1 / UvTile); ty++)
                for (int tx = Mathf.FloorToInt(u0 / UvTile) - 1; tx <= Mathf.FloorToInt(u1 / UvTile); tx++)
                    foreach (var f in feats)
                    {
                        float u = tx * UvTile + f.X, v = ty * UvTile + f.Y;
                        if (u < u0 - f.R || u > u1 + f.R || v < v0 - f.R || v > v1 + f.R) continue;
                        // back to local: local = R(-a)·(uv - off)
                        float du = u - piece.UvOff.x, dv = v - piece.UvOff.y;
                        float lx = du * ca + dv * sa, ly = -du * sa + dv * ca;
                        if (f.Kind == 2 && f.R != seedR) { seedR = f.R; seedInset = Geom.OffsetConvex(P, -f.R); }
                        if (!Geom.PointInPoly(f.Kind == 2 ? seedInset : inner, new P2(lx, ly))) continue;
                        float rot = f.Rot - piece.UvAngle;
                        if (f.Kind == 0) { ctx.SetFill(new Color(1, 1, 1, 0.10f)); ctx.FillEllipse(lx, ly, f.Rx, f.Ry, rot); }
                        else if (f.Kind == 1) { ctx.SetFill(new Color(0, 0, 0, 0.05f)); ctx.FillEllipse(lx, ly, f.Rx, f.Ry, rot); }
                        else
                        {
                            ctx.SetFill(F.Seed); ctx.FillEllipse(lx, ly, f.Rx, f.Ry, rot);
                            if (piece.Color != "yellow") { ctx.SetFill(new Color(1, 1, 1, piece.Color == "blue" ? 0.5f : 0.38f)); ctx.FillEllipse(lx - f.Rx * 0.3f, ly + f.Ry * 0.3f, f.Rx * 0.32f, f.Ry * 0.32f, rot); }
                            else { ctx.Stroke = Col.Hex("#e0a400"); ctx.LineWidth = 0.015f; ctx.BeginPath(); ctx.Ellipse(lx, ly, f.Rx, f.Ry, rot, 0, Mathf.PI * 2); ctx.ClosePath(); ctx.DoStroke(); }
                        }
                    }
            // peel bands along original edges, juicy line along cut edges
            float size = Mathf.Sqrt(piece.Area);
            float tPeel = Mathf.Min(0.1f, size * 0.09f), tPith = Mathf.Min(0.07f, size * 0.06f);
            var in1 = Geom.OffsetConvex(P, -tPeel); var in2 = Geom.OffsetConvex(P, -(tPeel + tPith)); var inCut = Geom.OffsetConvex(P, -Mathf.Min(0.06f, size * 0.05f));
            var juice = F.FleshLight; juice.a = 0.75f;
            for (int i = 0, n = P.Count; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 pi = V(P[i]), pj = V(P[j]);
                if (P[i].C) ctx.Quad(pi, pj, V(inCut[j]), V(inCut[i]), juice);
                else { ctx.Quad(pi, pj, V(in1[j]), V(in1[i]), F.Peel); ctx.Quad(V(in1[i]), V(in1[j]), V(in2[j]), V(in2[i]), F.Pith); }
            }
        }
        static Vector2 V(P2 p) => new Vector2(p.X, p.Y);

    }
}
