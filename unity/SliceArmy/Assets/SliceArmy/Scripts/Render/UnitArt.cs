// SLICE ARMY — stylized cartoon units (line-by-line port of drawUnitBody in js/arena.js).
// Draws one unit at the origin, feet at (0,0), facing +x, canvas coordinates (y down), ~44 px tall at scale 1.
using UnityEngine;

namespace SliceArmy
{
    public static class UnitArt
    {
        public sealed class TeamColors { public Color Main, Dark, Light, Ring; }
        public static readonly TeamColors P = new TeamColors { Main = Col.Hex("#3d8bff"), Dark = Col.Hex("#1a4fae"), Light = Col.Hex("#9cc6ff"), Ring = Col.Rgba(80, 160, 255, .85f) };
        public static readonly TeamColors E = new TeamColors { Main = Col.Hex("#ff4b4b"), Dark = Col.Hex("#a8222a"), Light = Col.Hex("#ffaaa3"), Ring = Col.Rgba(255, 90, 80, .85f) };
        public static TeamColors Team(char t) => t == 'p' ? P : E;
        static readonly Color Skin = Col.Hex("#f6c79a");
        static readonly Color Outline = Col.Rgba(25, 15, 30, 1f);

        static void RR(Painter c, float x, float y, float w, float h, float r) => c.RoundRect(x, y, w, h, r);
        static Grad G(Painter c, float y0, float y1, string a, string b) => c.LinGrad(0, y0, 0, y1).Add(0, a).Add(1, b);
        static Grad G(Painter c, float y0, float y1, Color a, Color b) => c.LinGrad(0, y0, 0, y1).Add(0, a).Add(1, b);
        static void FillStroke(Painter c) { c.DoFill(); c.DoStroke(); }

        /// <param name="atk">0..1 progress of the attack animation (1 = start of windup), 0 = not attacking</param>
        public static void Draw(Painter ctx, string type, char team, float walk, bool moving, float atk)
        {
            var T = Team(team);
            float sw = Mathf.Sin(walk) * (moving ? 1 : 0.15f);
            ctx.RoundCap = true; ctx.RoundJoin = true;
            void Legs(float spread, float len, float w, string col)
            {
                ctx.SetFill(col); ctx.Stroke = Outline; ctx.LineWidth = 2;
                foreach (var s in new[] { -1f, 1f }) { ctx.Save(); ctx.Translate(s * spread, -len); ctx.Rotate(sw * 0.5f * s); RR(ctx, -w / 2, 0, w, len, w / 2.5f); FillStroke(ctx); ctx.Restore(); }
            }
            float bob = moving ? Mathf.Abs(Mathf.Sin(walk)) * 2 : Mathf.Sin(walk * 0.5f) * 0.6f;
            ctx.Save(); ctx.Translate(0, -bob);
            if (type == "knight")
            {
                Legs(5, 11, 7, "#4a4f5c");
                // shield (team colored) behind
                ctx.Save(); ctx.Translate(-8, -22); ctx.SetFill(G(ctx, -10, 12, T.Light, T.Dark)); ctx.Stroke = Outline; ctx.LineWidth = 2.2f;
                ctx.BeginPath(); ctx.MoveTo(-8, -10); ctx.LineTo(8, -10); ctx.LineTo(8, 2); ctx.QuadTo(0, 14, -8, 2); ctx.ClosePath(); FillStroke(ctx);
                ctx.SetFill("#ffd34d"); ctx.FillRect(-1.5f, -7, 3, 12); ctx.FillRect(-5, -3, 10, 3); ctx.Restore();
                // body armor (red)
                ctx.SetFill(G(ctx, -32, -10, "#ff8a7a", "#b3202a")); ctx.Stroke = Outline; ctx.LineWidth = 2.2f;
                RR(ctx, -10, -33, 20, 23, 7); FillStroke(ctx);
                ctx.SetFill(T.Main); ctx.FillRect(-10, -16, 20, 4); // team belt
                // head + helmet
                ctx.SetFill(G(ctx, -50, -30, "#e6edf7", "#8792a6")); ctx.BeginPath(); ctx.Arc(1, -40, 10, 0, Mathf.PI * 2); FillStroke(ctx);
                ctx.SetFill("#2b2f3a"); ctx.FillRect(3, -42, 8, 3);
                ctx.SetFill("#ff4b4b"); ctx.BeginPath(); ctx.MoveTo(-4, -50); ctx.QuadTo(-12, -60, -14, -48); ctx.QuadTo(-8, -52, -4, -46); ctx.DoFill();
                // sword arm (oversized sword)
                float a = atk > 0 ? -1.9f + (1 - atk) * 3.0f : -0.5f + sw * 0.1f;
                ctx.Save(); ctx.Translate(8, -26); ctx.Rotate(a);
                ctx.SetFill("#e9eef5"); ctx.Stroke = Outline; ctx.LineWidth = 2;
                ctx.BeginPath(); ctx.MoveTo(-3, -4); ctx.LineTo(28, -3); ctx.LineTo(33, 0); ctx.LineTo(28, 3); ctx.LineTo(-3, 4); ctx.ClosePath(); FillStroke(ctx);
                ctx.SetFill("#ffd34d"); ctx.FillRect(-2, -7, 4, 14); ctx.SetFill("#7a4f28"); ctx.FillRect(-9, -2.5f, 7, 5);
                ctx.Restore();
            }
            else if (type == "archer")
            {
                Legs(4, 10, 6, "#3c4a33");
                // quiver
                ctx.SetFill("#7a4f28"); ctx.Stroke = Outline; ctx.LineWidth = 2; RR(ctx, -12, -36, 6, 18, 2); FillStroke(ctx);
                ctx.SetFill("#ffffff"); for (int i = 0; i < 3; i++) ctx.FillRect(-12 + i * 2, -40, 1.5f, 5);
                // tunic (blue)
                ctx.SetFill(G(ctx, -30, -10, "#8cbcff", "#1d4fb3")); ctx.LineWidth = 2.2f;
                ctx.BeginPath(); ctx.MoveTo(-8, -30); ctx.LineTo(8, -30); ctx.LineTo(11, -10); ctx.LineTo(-11, -10); ctx.ClosePath(); FillStroke(ctx);
                ctx.SetFill(T.Main); ctx.FillRect(-9, -18, 18, 3.5f);
                // head + hood
                ctx.SetFill(Skin); ctx.BeginPath(); ctx.Arc(1, -37, 8, 0, Mathf.PI * 2); FillStroke(ctx);
                ctx.SetFill("#2c6b3a"); ctx.BeginPath(); ctx.Arc(0, -39, 9.5f, Mathf.PI * 0.95f, Mathf.PI * 2.05f); ctx.QuadTo(-4, -50, -13, -34); FillStroke(ctx);
                ctx.SetFill("#222222"); ctx.FillRect(4, -38, 2, 2.5f);
                // bow
                float pull = atk > 0 ? Mathf.Sin(Mathf.Min(1, (1 - atk) * 1.5f) * Mathf.PI) * 6 : 0;
                ctx.Save(); ctx.Translate(11, -25);
                ctx.Stroke = Col.Hex("#7a4f28"); ctx.LineWidth = 3.2f; ctx.BeginPath(); ctx.Arc(-4, 0, 15, -1.15f, 1.15f); ctx.DoStroke();
                ctx.Stroke = Col.Hex("#f2f2f2"); ctx.LineWidth = 1; float bx = -4 + Mathf.Cos(1.15f) * 15, by = Mathf.Sin(1.15f) * 15;
                ctx.BeginPath(); ctx.MoveTo(bx, -by); ctx.LineTo(-pull, 0); ctx.LineTo(bx, by); ctx.DoStroke();
                if (atk > 0.3f) { ctx.Stroke = Col.Hex("#d9b27c"); ctx.LineWidth = 1.6f; ctx.BeginPath(); ctx.MoveTo(-pull, 0); ctx.LineTo(14, 0); ctx.DoStroke(); }
                ctx.Restore();
            }
            else if (type == "assassin")
            {
                Legs(4, 10, 6, "#2a2238");
                // cloak (purple)
                ctx.SetFill(G(ctx, -34, -8, "#c48cff", "#4d1a8c")); ctx.Stroke = Outline; ctx.LineWidth = 2.2f;
                ctx.BeginPath(); ctx.MoveTo(-6, -32); ctx.LineTo(8, -32); ctx.LineTo(12, -9); ctx.LineTo(-14 - sw * 3, -7); ctx.ClosePath(); FillStroke(ctx);
                ctx.SetFill(T.Main); ctx.FillRect(-9, -19, 18, 3);
                // hood + mask
                ctx.SetFill("#5a2a99"); ctx.BeginPath(); ctx.Arc(1, -38, 9.5f, 0, Mathf.PI * 2); FillStroke(ctx);
                ctx.SetFill("#1b1426"); RR(ctx, -1, -41, 11, 6, 3); ctx.DoFill();
                ctx.SetFill("#ffe14d"); ctx.FillRect(4, -39.5f, 2.5f, 2); ctx.FillRect(8, -39.5f, 2, 2);
                // twin daggers
                float a = atk > 0 ? -1.2f + (1 - atk) * 2.4f : 0.3f;
                foreach (var (dx, dy, s) in new[] { (9f, -24f, 1f), (-6f, -22f, -1f) })
                {
                    ctx.Save(); ctx.Translate(dx, dy); ctx.Rotate(a * s);
                    ctx.SetFill("#e9eef5"); ctx.Stroke = Outline; ctx.LineWidth = 1.6f;
                    ctx.BeginPath(); ctx.MoveTo(0, -2.5f); ctx.LineTo(15, 0); ctx.LineTo(0, 2.5f); ctx.ClosePath(); FillStroke(ctx);
                    ctx.SetFill("#a858ff"); ctx.FillRect(-4, -2, 4, 4);
                    ctx.Restore();
                }
            }
            else if (type == "giant")
            {
                Legs(9, 16, 12, "#7a5a2e");
                // body
                ctx.SetFill(G(ctx, -62, -14, "#ffe68c", "#c48a00")); ctx.Stroke = Outline; ctx.LineWidth = 3;
                ctx.BeginPath(); ctx.Ellipse(0, -38, 22, 25, 0, 0, Mathf.PI * 2); FillStroke(ctx);
                ctx.SetFill("#8a5a26"); RR(ctx, -21, -30, 42, 14, 6); FillStroke(ctx); // loincloth/belt
                ctx.SetFill(T.Main); ctx.FillRect(-21, -25, 42, 4);
                // head
                ctx.SetFill("#f0b878"); ctx.BeginPath(); ctx.Arc(4, -66, 11, 0, Mathf.PI * 2); FillStroke(ctx);
                ctx.SetFill("#222222"); ctx.FillRect(7, -69, 3, 3); ctx.FillRect(12, -69, 3, 3);
                ctx.Stroke = Col.Hex("#5a3a16"); ctx.LineWidth = 2.5f; ctx.BeginPath(); ctx.MoveTo(5, -73); ctx.LineTo(16, -71); ctx.DoStroke();
                ctx.SetFill("#e6edf7"); ctx.BeginPath(); ctx.MoveTo(-6, -74); ctx.LineTo(-11, -84); ctx.LineTo(-2, -76); ctx.DoFill(); // horn
                // club: raised high during windup, slams down at release
                float a = atk > 0 ? (atk > 0.25f ? -2.4f + (1 - atk) * 0.6f : -1.9f + (0.25f - atk) * 4 * 2.6f) : -0.4f + sw * 0.1f;
                ctx.Save(); ctx.Translate(16, -46); ctx.Rotate(a);
                ctx.SetFill(G(ctx, -12, 12, "#b07a45", "#5e3a1a")); ctx.Stroke = Outline; ctx.LineWidth = 2.6f;
                ctx.BeginPath(); ctx.MoveTo(0, -4); ctx.LineTo(30, -10); ctx.QuadTo(44, 0, 30, 10); ctx.LineTo(0, 4); ctx.ClosePath(); FillStroke(ctx);
                ctx.SetFill("#d8d8d8");
                foreach (var (sx, sy) in new[] { (30f, -10f), (38f, -4f), (38f, 5f), (30f, 10f) }) { ctx.BeginPath(); ctx.MoveTo(sx - 2, sy); ctx.LineTo(sx + 3, sy + (sy < 0 ? -5 : 5)); ctx.LineTo(sx + 3, sy); ctx.DoFill(); }
                ctx.Restore();
                // fist
                ctx.SetFill("#f0b878"); ctx.Stroke = Outline; ctx.LineWidth = 2; ctx.BeginPath(); ctx.Arc(-18, -36, 6, 0, Mathf.PI * 2); FillStroke(ctx);
            }
            ctx.Restore();
        }
    }
}
