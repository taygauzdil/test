// SLICE ARMY — the live slicing board: physics (BoardSim) + juicy fruit rendering and effects
// (port of class Board in js/board.js). Rendering is in board-view CSS pixels (y down).
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public sealed class Board : BoardSim
    {
        public System.Action<Piece, List<P2>, float> OnCollect;
        float acc, settleT, gearSpin, grindPulse;
        sealed class Grinding { public Piece Piece; public float X, Y, Angle, T; }
        readonly List<Grinding> grinding = new List<Grinding>();
        readonly List<Stain> stains = new List<Stain>();
        readonly List<Drop> drops = new List<Drop>();

        public Board() : base("SliceArmyBoard") { }

        public void NewRound()
        {
            Generate();
            grinding.Clear(); stains.Clear(); drops.Clear(); settleT = 0; acc = 0;
        }

        public void Update(float dt)
        {
            acc += Mathf.Min(dt, 0.1f);
            float h = Config.Board.FixedStep; int n = 0;
            while (acc >= h && n++ < 6) { acc -= h; foreach (var e in Step(h)) DoGrind(e); }
            if (IsSettledPhysics() && grinding.Count == 0) settleT += dt; else settleT = 0;
            foreach (var g in grinding) g.T += dt;
            grinding.RemoveAll(g => g.T >= Config.Board.GrindTime);
            foreach (var s in stains) s.T += dt;
            stains.RemoveAll(s => s.T >= s.Life);
            foreach (var d in drops) { d.T += dt; d.X += d.Vx * dt; d.Y += d.Vy * dt; d.Vy -= 14 * dt; }
            drops.RemoveAll(d => d.T >= d.Life);
            foreach (var p in Pieces) if (p.Fresh > 0) p.Fresh = Mathf.Max(0, p.Fresh - dt * 5);
            grindPulse = Mathf.Max(0, grindPulse - dt * 2.5f);
            gearSpin += dt * (1.2f + grindPulse * 14);
        }
        public bool IsSettled() => settleT >= Config.Board.SettleHoldTime;

        void DoGrind(GrindEvent e)
        {
            grinding.Add(new Grinding { Piece = e.Piece, X = e.X, Y = e.Y, Angle = e.Angle });
            var F = FruitArt.Fruits[e.Color];
            for (int k = 0; k < 3; k++) AddStain(e.X + (Rng.Value - 0.5f) * 1.6f, 1.0f + Rng.Value * 1.2f, F.Juice, 0.1f + Rng.Value * 0.22f);
            int n = Mathf.Min(30, 8 + Mathf.RoundToInt(e.Material / 4));
            for (int k = 0; k < n; k++) AddDrop(e.X + (Rng.Value - 0.5f) * 0.6f, 0.5f, Mathf.PI / 2 + (Rng.Value - 0.5f) * 1.6f, 3 + Rng.Value * 4, F.Juice, 0.07f + Rng.Value * 0.1f, 0.7f);
            grindPulse = 1;
            OnCollect?.Invoke(e.Piece, e.WorldPts, e.X);
        }

        void AddStain(float x, float y, Color c, float r)
        {
            stains.Add(new Stain { X = x, Y = y, Color = c, Rx = r * (0.8f + Rng.Value * 0.5f), Ry = r * (0.8f + Rng.Value * 0.5f), Rot = Rng.Value * 6, Life = 6 + Rng.Value * 3 });
            if (stains.Count > 70) stains.RemoveAt(0);
        }
        void AddDrop(float x, float y, float ang, float speed, Color c, float size, float life) =>
            drops.Add(new Drop { X = x, Y = y, Vx = Mathf.Cos(ang) * speed, Vy = Mathf.Sin(ang) * speed, Color = c, Size = size, Life = life * (0.6f + Rng.Value * 0.6f) });

        /// <summary>Juice spray + sparks along the blade after a slice.</summary>
        public void OnSlice(SliceResult res, P2 a, P2 b)
        {
            float dirx = b.X - a.X, diry = b.Y - a.Y, dl = M.Hypot(dirx, diry); if (dl == 0) dl = 1;
            float nAng = Mathf.Atan2(dirx / dl, -diry / dl);
            for (int i = 0; i < 10; i++) { float t = Rng.Value; AddDrop(a.X + dirx * t, a.Y + diry * t, Rng.Value * 6.28f, 1 + Rng.Value * 2.5f, Color.white, 0.05f, 0.3f); }
            foreach (var info in res.CutInfo)
            {
                var F = FruitArt.Fruits[info.color]; var inside = new List<P2>();
                for (int k = 0; k <= 24; k++) { float t = k / 24f; var p = new P2(a.X + dirx * t, a.Y + diry * t); if (Geom.PointInPoly(info.pts, p)) inside.Add(p); }
                if (inside.Count == 0) continue;
                float amount = Mathf.Min(40, 10 + info.area * 14);
                for (int k = 0; k < amount; k++)
                {
                    var p = inside[Rng.Int(inside.Count)];
                    float side = Rng.Value < 0.5f ? 0 : Mathf.PI;
                    AddDrop(p.X, p.Y, nAng + side + (Rng.Value - 0.5f) * 1.3f, 3.5f + Rng.Value * 3, F.Juice, 0.05f + Rng.Value * 0.06f, 0.55f);
                }
                for (int k = 0; k < 3 + Mathf.Min(5, info.area * 3); k++)
                {
                    var p = inside[Rng.Int(inside.Count)];
                    AddStain(p.X + (Rng.Value - 0.5f) * 1.2f, p.Y + (Rng.Value - 0.5f) * 1.0f, F.Juice, 0.08f + Rng.Value * 0.2f);
                }
            }
        }

        /// <summary>Per-frame visual snapshot for the pure renderer (BoardArt).</summary>
        public BoardVisual Visual()
        {
            vis.Statics = Statics; vis.W = W; vis.H = H; vis.GrinderTop = GrinderTop; vis.GearSpin = gearSpin; vis.GrindPulse = grindPulse;
            vis.Stains = stains; vis.Drops = drops; vis.Pieces.Clear();
            foreach (var g in grinding)
            {
                float k = g.T / Config.Board.GrindTime;
                vis.Pieces.Add(new PieceDraw { Piece = g.Piece, X = g.X + Mathf.Sin(g.T * 60) * 0.05f, Y = g.Y - k * 1.2f, Angle = g.Angle + g.T * 6, Sx = 1 - k * 0.7f, Sy = 1 - k, Alpha = 1 - k * 0.4f, Grinding = true });
            }
            foreach (var p in Pieces)
            {
                Vector2 pos = p.Rb.position; float pop = p.Fresh;
                vis.Pieces.Add(new PieceDraw { Piece = p, X = pos.x, Y = pos.y, Angle = p.Rb.rotation * Mathf.Deg2Rad, Sx = pop > 0 ? 1 + 0.12f * pop : 0, Sy = pop > 0 ? 1 - 0.08f * pop : 0, Alpha = 1 });
            }
            return vis;
        }
        readonly BoardVisual vis = new BoardVisual();

        public void Render(Painter ctx, TextLayer text, BoardCam cam) => BoardArt.Render(ctx, text, cam, Visual());
    }
}
