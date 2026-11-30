// SLICE ARMY — vector shapes used by the UI (rounded gradient panels, coin, diamonds, swords, unit portraits).
using UnityEngine;

namespace SliceArmy
{
    public static class PaintShapes
    {
        public static void RoundPanel(Painter p, float x, float y, float w, float h, float r, Grad fill, Color? border = null, float borderW = 0, Color? shadow = null, float shadowY = 0)
        {
            if (shadow.HasValue && shadowY > 0) { p.SetFill(shadow.Value); p.RoundRect(x, y + shadowY, w, h, r); p.DoFill(); }
            if (border.HasValue && borderW > 0) { p.SetFill(border.Value); p.RoundRect(x, y, w, h, r); p.DoFill(); x += borderW; y += borderW; w -= borderW * 2; h -= borderW * 2; r = Mathf.Max(0, r - borderW); }
            p.SetFill(fill); p.RoundRect(x, y, w, h, r); p.DoFill();
        }
        public static Grad VGrad(Painter p, float y0, float y1, Color a, Color b) => p.LinGrad(0, y0, 0, y1).Add(0, a).Add(1, b);
        public static Grad Solid(Painter p, Color c) => p.LinGrad(0, 0, 0, 1).Add(0, c).Add(1, c);

        public static void Coin(Painter p, float cx, float cy, float r)
        {
            p.SetFill(new RadialGrad { cx = cx - r * 0.3f, cy = cy - r * 0.3f, r = r * 1.4f, inner = Col.Hex("#fff3b0"), outer = Col.Hex("#c48a00") });
            p.FillCircle(cx, cy, r);
            p.Stroke = Col.Hex("#7a5200"); p.LineWidth = 1.5f; p.BeginPath(); p.Arc(cx, cy, r - 0.75f, 0, Mathf.PI * 2); p.ClosePath(); p.DoStroke();
        }
        public static void Diamond(Painter p, float cx, float cy, float s, Color c, bool filled = true, float bw = 2)
        {
            p.BeginPath(); p.MoveTo(cx, cy - s); p.LineTo(cx + s, cy); p.LineTo(cx, cy + s); p.LineTo(cx - s, cy); p.ClosePath();
            if (filled) { p.SetFill(c); p.DoFill(); }
            else { p.Stroke = c; p.LineWidth = bw; p.RoundJoin = false; p.DoStroke(); p.RoundJoin = true; }
        }
        /// <summary>Crossed swords icon (replaces the ⚔ glyph).</summary>
        public static void Swords(Painter p, float cx, float cy, float s, Color c)
        {
            p.Stroke = c; p.LineWidth = s * 0.18f;
            p.BeginPath(); p.MoveTo(cx - s * 0.5f, cy - s * 0.5f); p.LineTo(cx + s * 0.5f, cy + s * 0.5f); p.DoStroke();
            p.BeginPath(); p.MoveTo(cx + s * 0.5f, cy - s * 0.5f); p.LineTo(cx - s * 0.5f, cy + s * 0.5f); p.DoStroke();
            p.BeginPath(); p.MoveTo(cx - s * 0.5f, cy + s * 0.15f); p.LineTo(cx - s * 0.15f, cy + s * 0.5f); p.DoStroke();
            p.BeginPath(); p.MoveTo(cx + s * 0.5f, cy + s * 0.15f); p.LineTo(cx + s * 0.15f, cy + s * 0.5f); p.DoStroke();
        }
        /// <summary>Unit portrait (same framing as the HTML portrait()).</summary>
        public static void Portrait(Painter p, string type, char team, float size, float scale = 1)
        {
            bool big = type == "giant";
            float k = scale * size / (big ? 100 : 62);
            p.Save(); p.Translate(size / 2 - (big ? 4 : 2) * k, size - 6 * k / scale); p.Scale(k, k);
            UnitArt.Draw(p, type, team, 0, false, 0);
            p.Restore();
        }

    }
}
