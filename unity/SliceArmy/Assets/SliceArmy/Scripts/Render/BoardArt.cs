// SLICE ARMY — board renderer (port of Board.render / renderGrinder in js/board.js): cream board, juice stains,
// frame, pegs, shelves, funnel, grinder with spinning gears, fruit pieces, hazard lip and juice droplets.
// Pure drawing code: it renders a BoardVisual snapshot, so it also runs in offline render tests.
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public struct BoardCam { public float Scale, Ox, Oy; public float X(float x) => Ox + x * Scale; public float Y(float y) => Oy - y * Scale; }
    public sealed class Stain { public float X, Y, Rx, Ry, Rot, T, Life; public Color Color; }
    public sealed class Drop { public float X, Y, Vx, Vy, Size, T, Life; public Color Color; }
    public struct PieceDraw { public Piece Piece; public float X, Y, Angle, Sx, Sy, Alpha; public bool Grinding; }
    public sealed class BoardVisual
    {
        public List<StaticDef> Statics = new List<StaticDef>(); public List<PieceDraw> Pieces = new List<PieceDraw>();
        public List<Stain> Stains = new List<Stain>(); public List<Drop> Drops = new List<Drop>();
        public float W = Config.Board.Width, H = Config.Board.Height, GrinderTop = 0.75f, GearSpin, GrindPulse;
    }

    public static class BoardArt
    {
        static void DrawPieceAt(Painter ctx, BoardCam cam, Piece piece, float px, float py, float ang, float scaleX, float scaleY, float alpha)
        {
            ctx.Save();
            ctx.Alpha = alpha;
            ctx.Translate(cam.X(px), cam.Y(py));
            ctx.Scale(cam.Scale, -cam.Scale); ctx.Rotate(ang);
            if (scaleX != 0) ctx.Scale(scaleX, scaleY);
            FruitArt.Draw(ctx, piece);
            ctx.Restore();
        }

        static List<Vector2> ClipX(List<Vector2> poly, float x0, float x1)
        {
            List<Vector2> Clip(List<Vector2> pts, float xc, bool keepGreater)
            {
                var o = new List<Vector2>();
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                    bool ina = keepGreater ? a.x >= xc : a.x <= xc, inb = keepGreater ? b.x >= xc : b.x <= xc;
                    if (ina) o.Add(a);
                    if (ina != inb) { float t = (xc - a.x) / (b.x - a.x); o.Add(new Vector2(xc, a.y + (b.y - a.y) * t)); }
                }
                return o;
            }
            return Clip(Clip(poly, x0, true), x1, false);
        }

        public static void Render(Painter ctx, TextLayer text, BoardCam cam, BoardVisual v)
        {
            float S = cam.Scale, W = v.W, H = v.H;
            // board background (cream paper)
            ctx.SetFill("#f6efe2"); ctx.FillRect(cam.X(0), cam.Y(H + 0.35f), W * S, (H + 0.35f - 0.6f) * S + 2);
            ctx.SetFill("#eadfca");
            for (float y = 0.8f; y < H + 0.3f; y += 0.92f) for (float x = 0.4f; x < W; x += 0.77f) ctx.FillCircle(cam.X(x), cam.Y(y), Mathf.Max(1, S * 0.045f));
            // juice stains
            foreach (var s in v.Stains)
            {
                float k = s.T / s.Life; var c = s.Color; c.a = 0.45f * (1 - k * k);
                ctx.SetFill(c); ctx.FillEllipse(cam.X(s.X), cam.Y(s.Y), s.Rx * S, s.Ry * S, s.Rot);
            }
            // wooden frame sides
            ctx.SetFill("#5b3a22"); ctx.FillRect(cam.X(-0.36f), cam.Y(H + 0.6f), 0.36f * S, (H + 2.2f) * S); ctx.FillRect(cam.X(W), cam.Y(H + 0.6f), 0.36f * S, (H + 2.2f) * S);
            ctx.SetFill(new Color(1, 1, 1, .12f)); ctx.FillRect(cam.X(-0.3f), cam.Y(H + 0.6f), 0.08f * S, (H + 2.2f) * S); ctx.FillRect(cam.X(W + 0.06f), cam.Y(H + 0.6f), 0.08f * S, (H + 2.2f) * S);
            // obstacles
            foreach (var s in v.Statics)
            {
                if (s.Kind == StaticKind.Circle)
                {
                    ctx.SetFill(new RadialGrad { cx = cam.X(s.X) - s.R * S * 0.35f, cy = cam.Y(s.Y) - s.R * S * 0.35f, r = s.R * S * 1.3f, inner = Col.Hex("#d9dfe8"), outer = Col.Hex("#6f7b8e") });
                    ctx.FillCircle(cam.X(s.X), cam.Y(s.Y), s.R * S);
                    ctx.Stroke = Col.Hex("#3b4352"); ctx.LineWidth = 1.5f; ctx.BeginPath(); ctx.Arc(cam.X(s.X), cam.Y(s.Y), s.R * S, 0, Mathf.PI * 2); ctx.ClosePath(); ctx.DoStroke();
                    ctx.SetFill("#4b5364"); ctx.BeginPath();
                    for (int k = 0; k < 6; k++) { float a = k / 6f * Mathf.PI * 2; float x = cam.X(s.X) + Mathf.Cos(a) * s.R * S * 0.45f, y = cam.Y(s.Y) + Mathf.Sin(a) * s.R * S * 0.45f; if (k == 0) ctx.MoveTo(x, y); else ctx.LineTo(x, y); }
                    ctx.ClosePath(); ctx.DoFill();
                }
                else if (s.Kind == StaticKind.Box && !s.Frame)
                {
                    ctx.Save(); ctx.Translate(cam.X(s.X), cam.Y(s.Y)); ctx.Rotate(-s.Angle);
                    float w = s.W * S, h = s.H * S;
                    ctx.SetFill("#7a4b24"); ctx.FillRect(-w / 2 - 1, -h / 2 - 1, w + 2, h + 2);
                    ctx.SetFill(ctx.LinGrad(0, -h / 2, 0, h / 2).Add(0, s.Wood ? "#c98d52" : "#9aa5b6").Add(1, s.Wood ? "#8f5a2c" : "#5f6a7c")); ctx.FillRect(-w / 2, -h / 2, w, h);
                    ctx.Stroke = Col.Rgba(90, 50, 20, .45f); ctx.LineWidth = 1; ctx.BeginPath(); ctx.MoveTo(-w / 2 + 3, 0); ctx.LineTo(w / 2 - 3, 0); ctx.DoStroke();
                    ctx.Restore();
                }
                else if (s.Kind == StaticKind.Poly && s.Funnel)
                {
                    ctx.BeginPath(); for (int i = 0; i < s.Pts.Count; i++) { float x = cam.X(s.Pts[i].X), y = cam.Y(s.Pts[i].Y); if (i == 0) ctx.MoveTo(x, y); else ctx.LineTo(x, y); } ctx.ClosePath();
                    ctx.SetFill("#8792a3"); ctx.DoFill(); ctx.Stroke = Col.Hex("#3b4352"); ctx.LineWidth = 1.5f; ctx.DoStroke();
                }
            }
            RenderGrinder(ctx, text, cam, v);
            // pieces being ground (sink, shrink, shake) then live pieces
            foreach (var d in v.Pieces)
            {
                DrawPieceAt(ctx, cam, d.Piece, d.X, d.Y, d.Angle, d.Sx, d.Sy, d.Alpha);
                if (!d.Grinding && d.Piece.Area > 0.28f && text != null) text.Draw(M.JsRound(d.Piece.Material).ToString(), cam.X(d.X), cam.Y(d.Y), Mathf.Max(9, Mathf.Min(14, S * 0.3f)), Color.white, 1, 0, 2.2f, new Color(0, 0, 0, .55f));
            }
            // hazard lip over the grinder mouth
            float lipY = cam.Y(v.GrinderTop + 0.02f), lipH = Mathf.Max(5, 0.16f * S), lx0 = cam.X(0.85f), lx1 = cam.X(W - 0.85f);
            ctx.SetFill("#ffc928"); ctx.FillRect(lx0, lipY - lipH / 2, lx1 - lx0, lipH);
            ctx.SetFill("#222222");
            for (float x = lx0 - 20; x < lx1 + 20; x += 16)
            {
                var poly = ClipX(new List<Vector2> { new Vector2(x, lipY + lipH / 2), new Vector2(x + 8, lipY - lipH / 2), new Vector2(x + 16, lipY - lipH / 2), new Vector2(x + 8, lipY + lipH / 2) }, lx0, lx1);
                if (poly.Count < 3) continue;
                ctx.BeginPath(); for (int i = 0; i < poly.Count; i++) { if (i == 0) ctx.MoveTo(poly[i].x, poly[i].y); else ctx.LineTo(poly[i].x, poly[i].y); } ctx.ClosePath(); ctx.DoFill();
            }
            // juice droplets
            foreach (var d in v.Drops)
            {
                ctx.Save(); ctx.Alpha = Mathf.Max(0, 1 - d.T / d.Life); ctx.SetFill(d.Color);
                ctx.FillCircle(cam.X(d.X), cam.Y(d.Y), Mathf.Max(1, d.Size * S)); ctx.Restore();
            }
        }

        static void RenderGrinder(Painter ctx, TextLayer text, BoardCam cam, BoardVisual v)
        {
            float S = cam.Scale, W = v.W, top = cam.Y(v.GrinderTop), bot = cam.Y(-1.25f), grindPulse = v.GrindPulse, gearSpin = v.GearSpin;
            float shake = (Rng.Value - 0.5f) * grindPulse * 0.06f * S;
            ctx.SetFill(ctx.LinGrad(0, top, 0, bot).Add(0, "#2d323d").Add(1, "#4a5160")); ctx.FillRect(cam.X(-0.36f), top, (W + 0.72f) * S, bot - top + 2);
            if (grindPulse > 0) { ctx.SetFill(new Color(1, 220 / 255f, 120 / 255f, grindPulse * 0.25f)); ctx.FillRect(cam.X(0.85f), top, (W - 1.7f) * S, bot - top); }
            int n = 7; float r = 0.55f * S;
            for (int i = 0; i < n; i++)
            {
                float cx = cam.X(0.95f + i * (W - 1.9f) / (n - 1)), cy = cam.Y(-0.05f) + shake;
                ctx.Save(); ctx.Translate(cx, cy); ctx.Rotate(gearSpin * (i % 2 == 1 ? 1 : -1));
                ctx.SetFill(i % 2 == 1 ? "#9aa3b2" : "#6b7385"); ctx.Stroke = Col.Hex("#222833"); ctx.LineWidth = 1.2f;
                ctx.BeginPath();
                for (int k = 0; k < 16; k++) { float a = k / 16f * Mathf.PI * 2, rr = k % 2 == 1 ? r * 0.82f : r * 1.12f; if (k == 0) ctx.MoveTo(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr); else ctx.LineTo(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr); }
                ctx.ClosePath(); ctx.DoFill(); ctx.DoStroke();
                ctx.SetFill("#333a44"); ctx.FillCircle(0, 0, r * 0.26f);
                ctx.Restore();
            }
            text?.Draw("G R I N D E R", cam.X(W / 2), bot - 3 - Mathf.Max(8, S * 0.2f) / 2, Mathf.Max(8, S * 0.2f), new Color(1, 1, 1, .5f), 1, 0, 0);
        }

        // knife with its blade tip at (x, y), pointing along `ang`; the handle trails behind
        public static void DrawKnife(Painter ctx, float x, float y, float ang, float s, bool enemy)
        {
            ctx.Save(); ctx.Translate(x, y); ctx.Rotate(ang + Mathf.PI / 2); ctx.Scale(s, s);
            ctx.SetFill(new Color(0, 0, 0, .18f)); ctx.FillEllipse(8, 32, 12, 26, 0.3f);
            ctx.SetFill("#f4f6fa"); ctx.Stroke = Col.Hex("#9aa3b2"); ctx.LineWidth = 1.5f;
            ctx.BeginPath(); ctx.MoveTo(0, -2); ctx.QuadTo(13, 8, 9, 30); ctx.LineTo(-7, 30); ctx.LineTo(-7, 6); ctx.ClosePath(); ctx.DoFill(); ctx.DoStroke();
            ctx.SetFill("#ff9f1a"); ctx.FillEllipse(1, 32, 11, 4.5f);
            ctx.SetFill(enemy ? "#7a1d1d" : "#d8262f"); ctx.FillRect(-6, 35, 13, 17);
            ctx.SetFill("#ffcf4a"); ctx.FillCircle(0.5f, 43, 2.6f);
            ctx.Restore();
        }

    }
}
