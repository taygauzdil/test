// SLICE ARMY — board layout plans (port of makePlan / assignColors in js/board.js). Pure C#.
// 4 tiers of fruit sitting on peg bridges, between gem pegs and on wall shelves, with toppers.
using System;
using System.Collections.Generic;

namespace SliceArmy
{
    public enum StaticKind { Box, Circle, Poly }

    public sealed class StaticDef
    {
        public StaticKind Kind; public float X, Y, W, H, Angle, R; public List<P2> Pts;
        public bool Wood, Frame, Funnel;
    }

    public sealed class BoardPlan
    {
        public List<StaticDef> Statics = new List<StaticDef>();
        public List<List<P2>> Pieces = new List<List<P2>>();
    }

    public static class BoardLayout
    {
        public static BoardPlan MakePlan(float W)
        {
            Func<float, float, float> R = (a, b) => a + Rng.Value * (b - a);
            var plan = new BoardPlan();
            var statics = plan.Statics; var pieces = plan.Pieces;
            const float PEG = 0.17f;

            List<P2> ShapeFor(float w, float h)
            {
                var k = Pick(new[] { "rect", "rect", "hexbar", "trap" });
                if (k == "rect") return Geom.Rect(w, h);
                if (k == "hexbar") { float c = h * 0.5f; return new List<P2> { new P2(-w / 2 + c, -h / 2), new P2(w / 2 - c, -h / 2), new P2(w / 2, 0), new P2(w / 2 - c, h / 2), new P2(-w / 2 + c, h / 2), new P2(-w / 2, 0) }; }
                float t = h * 0.45f; return new List<P2> { new P2(-w / 2, -h / 2), new P2(w / 2, -h / 2), new P2(w / 2 - t, h / 2), new P2(-w / 2 + t, h / 2) };
            }
            void Topper(float x, float y)
            {
                var k = Pick(new[] { "box", "round", "round", "tri", "hex" });
                if (k == "box") { float s = R(0.5f, 0.72f); pieces.Add(Geom.Tr(Geom.Rect(s, s), x, y + s / 2)); }
                else if (k == "round") { float r = R(0.32f, 0.46f); pieces.Add(Geom.Tr(Geom.Regular(10, r, (float)Math.PI / 10), x, y + r * 0.96f)); }
                else if (k == "hex") { float r = R(0.34f, 0.46f); pieces.Add(Geom.Tr(Geom.Regular(6, r, 0), x, y + r * 0.87f)); }
                else { float s = R(0.7f, 0.92f); pieces.Add(Geom.Tr(new List<P2> { new P2(-s / 2, 0), new P2(s / 2, 0), new P2(0, s * 0.8f) }, x, y)); }
            }
            void Bridge(float cx, float y, float gap, bool mid = false)
            {
                statics.Add(new StaticDef { Kind = StaticKind.Circle, X = cx - gap / 2, Y = y, R = PEG });
                statics.Add(new StaticDef { Kind = StaticKind.Circle, X = cx + gap / 2, Y = y, R = PEG });
                if (mid) statics.Add(new StaticDef { Kind = StaticKind.Circle, X = cx, Y = y, R = PEG });
                float w = gap + R(0.5f, 0.75f), h = R(0.45f, 0.68f);
                float top = y + PEG + h / 2 + 0.01f;
                pieces.Add(Geom.Tr(ShapeFor(w, h), cx, top));
                int sideA = Rng.Value < 0.5f ? -1 : 1;
                if (Rng.Value < 0.7f) Topper(cx + sideA * gap * R(0.22f, 0.32f), top + h / 2 + 0.01f);
                if (gap > 2.4f && Rng.Value < 0.6f) Topper(cx - sideA * gap * R(0.22f, 0.32f), top + h / 2 + 0.01f);
            }
            void Gem(float cx, float y)
            {
                float r = R(0.6f, 0.76f); int n = Pick(new[] { 6, 8, 10, 10 });
                float gap = r * R(1.5f, 1.7f);
                statics.Add(new StaticDef { Kind = StaticKind.Circle, X = cx - gap / 2, Y = y, R = PEG });
                statics.Add(new StaticDef { Kind = StaticKind.Circle, X = cx + gap / 2, Y = y, R = PEG });
                float inner = (float)(r * Math.Cos(Math.PI / n) + PEG);
                float yc = y + (float)Math.Sqrt(Math.Max(0.01f, inner * inner - (gap / 2) * (gap / 2))) + 0.02f;
                pieces.Add(Geom.Tr(Geom.Regular(n, r, (float)Math.PI / n), cx, yc));
            }
            void Shelf(bool left, float y)
            {
                float L = R(1.7f, 2.3f), th = 0.24f;
                float x = left ? L / 2 : W - L / 2;
                statics.Add(new StaticDef { Kind = StaticKind.Box, X = x, Y = y, W = L, H = th, Wood = true });
                float bw = R(1.8f, 2.4f), bh = R(0.5f, 0.72f);
                float edge = left ? L : W - L;
                float inset = R(0.2f, 0.32f); // centre of mass just inside the shelf edge → overhang
                float cx = left ? edge - inset : edge + inset;
                pieces.Add(Geom.Tr(Geom.Rect(bw, bh), cx, y + th / 2 + bh / 2 + 0.01f));
                if (Rng.Value < 0.7f) Topper(cx + (left ? -bw * 0.28f : bw * 0.28f), y + th / 2 + bh + 0.02f);
            }

            var tiers = new[] { R(9.45f, 9.7f), R(7.5f, 7.75f), R(5.55f, 5.8f), R(3.6f, 3.85f) };
            var patterns = new[] { "twoBridges", "wideBridge", "shelfBridge", "gemPair", "shelvesGem", "bridgeGem", "threeGems" };
            var used = new List<string>();
            foreach (var y in tiers)
            {
                var p = Pick(patterns); int guard = 0;
                while (used.Contains(p) && guard++ < 8) p = Pick(patterns);
                used.Add(p);
                bool flip = Rng.Value < 0.5f;
                switch (p)
                {
                    case "twoBridges": Bridge(R(2.3f, 2.7f), y, R(1.5f, 2.1f)); Bridge(R(7.3f, 7.7f), y, R(1.5f, 2.1f)); break;
                    case "wideBridge": Bridge(5 + R(-0.4f, 0.4f), y, R(3.2f, 4.2f), Rng.Value < 0.5f); break;
                    case "shelfBridge": Shelf(flip, y); Bridge(flip ? R(6.6f, 7.2f) : R(2.8f, 3.4f), y + R(-0.15f, 0.15f), R(1.6f, 2.2f)); break;
                    case "gemPair": Gem(R(2.4f, 2.9f), y); Gem(R(7.1f, 7.6f), y); break;
                    case "shelvesGem": Shelf(true, y); Shelf(false, y); Gem(5, y + R(-0.2f, 0.2f)); break;
                    case "threeGems": Gem(R(1.7f, 2.0f), y); Gem(5 + R(-0.2f, 0.2f), y); Gem(R(8.0f, 8.3f), y); break;
                    default: Bridge(flip ? R(2.6f, 3.2f) : R(6.8f, 7.4f), y, R(1.6f, 2.3f)); Gem(flip ? R(7.2f, 7.7f) : R(2.3f, 2.8f), y); break;
                }
            }
            if (Rng.Value < 0.6f) for (int i = 0; i < 2; i++) statics.Add(new StaticDef { Kind = StaticKind.Circle, X = 3.3f + i * 3.4f + R(-0.3f, 0.3f), Y = R(2.2f, 2.6f), R = 0.2f });
            return plan;
        }

        /// <summary>Balanced colour assignment, biggest pieces first.</summary>
        public static string[] AssignColors(IList<float> areas)
        {
            var order = new List<int>(); for (int i = 0; i < areas.Count; i++) order.Add(i);
            order.Sort((a, b) => areas[b].CompareTo(areas[a]));
            var sum = new Dictionary<string, float>(); foreach (var c in Config.ColorOrder) sum[c] = 0;
            var w = Config.Board.ColorWeights;
            var result = new string[areas.Count];
            foreach (var i in order)
            {
                var sorted = new List<string>(Config.ColorOrder);
                sorted.Sort((a, b) => (sum[a] / w[a]).CompareTo(sum[b] / w[b]));
                var pick = Rng.Value < 0.25f ? sorted[1] : sorted[0];
                result[i] = pick; sum[pick] += areas[i];
            }
            return result;
        }

        static T Pick<T>(T[] arr) => arr[Math.Min(arr.Length - 1, (int)Math.Floor(Rng.Value * arr.Length))];
    }
}
