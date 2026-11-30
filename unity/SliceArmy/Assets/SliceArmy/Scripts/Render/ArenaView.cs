// SLICE ARMY — arena renderer: battlefield, cartoon units, projectiles and combat effects (port of ArenaView in js/arena.js).
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public sealed class DisplayUnit
    {
        public int Uid; public char Team; public string Type; public int Level;
        public float X, Y, Tx, Ty, Z, Vz, SpawnT, Walk, Facing; public bool Moving, PendingFx;
    }

    public sealed class ArenaView
    {
        public float W = 1, H = 1, Tilt = 0.55f, TargetTilt = 0.55f, Shake, T;
        public float TopPad = 30, BotPad = 8;
        public string Mode = "prep";
        public BattleState Battle;
        public readonly Particles Particles = new Particles();
        public readonly Floaters Floaters = new Floaters();
        public readonly Dictionary<int, DisplayUnit> Display = new Dictionary<int, DisplayUnit>();
        float camZoom = 1, camCx = Config.Arena.Width / 2, camCy = Config.Arena.Depth / 2;
        public System.Action<BattleEvent> OnEvent; // sounds

        public struct Proj
        {
            public float s, midX, midY, cx, cy, tilt;
            public float X(float x) => midX + (x - cx) * s;
            public float Y(float y, float z = 0) => midY + (y - cy) * s * tilt - z * s;
        }

        // world -> screen (oblique top-down with a dynamic zoom camera that frames the armies)
        public Proj P()
        {
            float top = TopPad, bot = BotPad;
            float s0 = Mathf.Min(W / (Config.Arena.Width + 0.6f), (H - top - bot) / (Config.Arena.Depth * Tilt + 1.8f));
            float s = s0 * camZoom;
            return new Proj { s = s, midX = W / 2, midY = top + s * 1.4f + (H - bot - top - s * 1.4f) / 2, cx = camCx, cy = camCy, tilt = Tilt };
        }

        void UpdateCamera(float dt)
        {
            float AW = Config.Arena.Width, AD = Config.Arena.Depth;
            float x0 = float.PositiveInfinity, x1 = float.NegativeInfinity, y0 = float.PositiveInfinity, y1 = float.NegativeInfinity; int n = 0;
            void Add(float x, float y) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); n++; }
            if (Mode == "prep") foreach (var d in Display.Values) Add(d.Tx, d.Ty);
            else if (Battle != null) foreach (var u in Battle.Units) if (u.Alive) Add(u.X, u.Y);
            float zoom = 1, cx = AW / 2, cy = AD / 2;
            if (n > 0)
            {
                x0 = Mathf.Min(x0, AW / 2 - 2.5f); x1 = Mathf.Max(x1, AW / 2 + 2.5f); // always keep the midline in view
                y0 = Mathf.Min(y0, AD / 2 - 2); y1 = Mathf.Max(y1, AD / 2 + 2);
                float bw = x1 - x0 + Config.Arena.CameraMargin * 2, bd = y1 - y0 + Config.Arena.CameraMargin * 2;
                zoom = Mathf.Max(1, Mathf.Min(Config.Arena.CameraMaxZoom, Mathf.Min(AW / bw, AD / bd)));
                float hw = AW / 2 / zoom, hd = AD / 2 / zoom;
                cx = Mathf.Max(hw, Mathf.Min(AW - hw, (x0 + x1) / 2));
                cy = Mathf.Max(hd, Mathf.Min(AD - hd, (y0 + y1) / 2));
            }
            float k = Mathf.Min(1, dt * 2.2f);
            camZoom += (zoom - camZoom) * k; camCx += (cx - camCx) * k; camCy += (cy - camCy) * k;
        }

        // ---------------------------------------------------------------- prep-phase roster display
        public void SyncRoster(char team, List<RosterUnit> roster, bool spawnNew)
        {
            var map = new Dictionary<int, FormationPos>(); foreach (var p in BattleSim.Formation(roster, team)) map[p.Uid] = p;
            foreach (var r in roster)
            {
                var p = map[r.Uid];
                if (!Display.TryGetValue(r.Uid, out var d))
                {
                    d = new DisplayUnit { Uid = r.Uid, Team = team, Type = r.Type, Level = r.Level, X = p.X, Y = p.Y, Tx = p.X, Ty = p.Y, Z = spawnNew ? 4 : 0, SpawnT = spawnNew ? 0 : 1, Walk = Rng.Value * 6, Facing = team == 'p' ? 1 : -1, PendingFx = spawnNew };
                    Display[r.Uid] = d;
                }
                d.Tx = p.X; d.Ty = p.Y;
            }
        }
        public void ClearDisplay() => Display.Clear();

        static readonly Color[] Dust = { Col.Hex("#c9b48a"), Color.white };

        public void Update(float dt)
        {
            T += dt;
            Tilt += (TargetTilt - Tilt) * Mathf.Min(1, dt * 4);
            Shake = Mathf.Max(0, Shake - dt * 2.5f);
            UpdateCamera(dt);
            var P = this.P();
            if (Mode == "prep")
            {
                foreach (var d in Display.Values)
                {
                    float dx = d.Tx - d.X, dy = d.Ty - d.Y, dist = M.Hypot(dx, dy);
                    d.Moving = dist > 0.05f;
                    float k = Mathf.Min(1, dt * 5); d.X += dx * k; d.Y += dy * k;
                    d.Walk += d.Moving ? dt * 9 : dt * 2;
                    if (d.Z > 0 || d.Vz != 0)
                    {
                        d.Vz -= 30 * dt; d.Z += d.Vz * dt;
                        if (d.Z <= 0) { d.Z = 0; if (d.Vz < -4) { d.Vz = -d.Vz * 0.3f; Particles.Burst(P.X(d.X), P.Y(d.Y), Dust, 6, new Particles.Opt { Speed = 60, Life = 0.4f, Gravity = 100 }); } else d.Vz = 0; }
                    }
                    d.SpawnT = Mathf.Min(1, d.SpawnT + dt * 2.5f);
                    if (d.PendingFx)
                    {
                        d.PendingFx = false;
                        var col = Config.Colors[Config.Units[d.Type].Color];
                        Particles.Ring(P.X(d.X), P.Y(d.Y), Col.Hex(col.Hex), 34 * P.s / 20, 0.5f);
                        Particles.Burst(P.X(d.X), P.Y(d.Y) - 15, new[] { Col.Hex(col.Hex), Col.Hex(col.Light), Color.white }, 18, new Particles.Opt { Speed = 140, Life = 0.6f, Up = 60, Size = 4 });
                    }
                }
            }
            if (Battle != null) ConsumeEvents(P);
            Particles.Update(dt); Floaters.Update(dt);
        }

        void ConsumeEvents(Proj P)
        {
            foreach (var e in Battle.Events)
            {
                float x = P.X(e.X), y = P.Y(e.Y, e.Z) - 14 * P.s / 22;
                switch (e.Type)
                {
                    case BattleEventType.Hit:
                        Particles.Burst(x, y, e.Heavy ? new[] { Color.white, Col.Hex("#ffe68c"), Col.Hex("#ff9b3d") } : new[] { Color.white, Col.Hex("#ffd1d1") }, e.Heavy ? 12 : 5,
                            new Particles.Opt { Speed = e.Heavy ? 220 : 120, Life = 0.35f, Size = 3, Shape = Particles.Shape.Spark, Gravity = 200 });
                        if (e.Dmg >= 40) Floaters.Add(x, y - 10, ((int)e.Dmg).ToString(), e.Team == 'p' ? Col.Hex("#ffb3b3") : Color.white, 12, 0.6f, -40);
                        break;
                    case BattleEventType.Slam:
                        float r = e.R * P.s;
                        Particles.Ring(x, P.Y(e.Y), Col.Hex("#ffe68c"), r, 0.45f);
                        Particles.Ring(x, P.Y(e.Y), Color.white, r * 0.7f, 0.3f);
                        Particles.Burst(x, P.Y(e.Y), new[] { Col.Hex("#c9b48a"), Col.Hex("#9b8660"), Color.white }, 26, new Particles.Opt { Speed = 200, Life = 0.6f, Up = 120, Size = 5, Gravity = 500 });
                        Shake = Mathf.Min(1, Shake + 0.45f);
                        break;
                    case BattleEventType.Death:
                        Particles.Burst(x, y, new[] { Color.white, Col.Hex("#dddddd"), UnitArt.Team(e.Team).Main }, 14, new Particles.Opt { Speed = 160, Life = 0.6f, Up = 80, Size = 4 });
                        Floaters.Add(x, y - 18, e.Heavy ? "SMASH!" : "KO", Col.Hex("#fff3a0"), e.Heavy ? 14 : 11, 0.7f);
                        break;
                    case BattleEventType.Dash:
                        Particles.Burst(x, y + 10, new[] { Col.Hex("#c48cff"), Color.white }, 8, new Particles.Opt { Speed = 90, Life = 0.35f, Size = 3 });
                        break;
                }
                OnEvent?.Invoke(e);
            }
            Battle.Events.Clear();
        }

        // ---------------------------------------------------------------- rendering
        void DrawGround(Painter ctx, Proj P)
        {
            float AW = Config.Arena.Width, AD = Config.Arena.Depth, w = W, h = H;
            ctx.SetFill(ctx.LinGrad(0, 0, 0, P.Y(0)).Add(0, "#7cc7ff").Add(1, "#c9ecff")); ctx.FillRect(0, 0, w, P.Y(0) + 2);
            // distant hills + castle silhouettes
            ctx.SetFill("#86c66a");
            ctx.BeginPath(); ctx.MoveTo(0, P.Y(0)); for (float x = 0; x <= w; x += 20) ctx.LineTo(x, P.Y(0) - 10 - Mathf.Sin(x * 0.02f) * 8 - Mathf.Sin(x * 0.05f) * 4); ctx.LineTo(w, P.Y(0)); ctx.DoFill();
            void Castle(float cx, string col)
            {
                ctx.SetFill(col); float b = P.Y(0) - 6, s = P.s * 0.55f;
                ctx.FillRect(cx - s * 2, b - s * 2.5f, s * 4, s * 2.5f); ctx.FillRect(cx - s * 2.6f, b - s * 3.4f, s * 1.2f, s * 3.4f); ctx.FillRect(cx + s * 1.4f, b - s * 3.4f, s * 1.2f, s * 3.4f);
                ctx.BeginPath(); ctx.MoveTo(cx - s * 2.8f, b - s * 3.4f); ctx.LineTo(cx - s * 2, b - s * 4.6f); ctx.LineTo(cx - s * 1.2f, b - s * 3.4f); ctx.DoFill();
                ctx.BeginPath(); ctx.MoveTo(cx + s * 1.2f, b - s * 3.4f); ctx.LineTo(cx + s * 2, b - s * 4.6f); ctx.LineTo(cx + s * 2.8f, b - s * 3.4f); ctx.DoFill();
            }
            Castle(P.X(1.5f), "#5d87b8"); Castle(P.X(AW - 1.5f), "#b86a6a");
            // field
            ctx.SetFill(ctx.LinGrad(0, P.Y(0), 0, P.Y(AD)).Add(0, "#6fbf4f").Add(1, "#4e9e3a")); ctx.FillRect(0, P.Y(0), w, h - P.Y(0));
            // mowing stripes
            ctx.SetFill(new Color(1, 1, 1, .05f));
            for (int i = 0; i < AW; i += 2) ctx.FillRect(P.X(i), P.Y(0), P.s, P.Y(AD) - P.Y(0));
            // team zones
            ctx.SetFill(Col.Rgba(61, 139, 255, .10f)); ctx.FillRect(P.X(0), P.Y(0), P.s * AW / 2, P.Y(AD) - P.Y(0));
            ctx.SetFill(Col.Rgba(255, 75, 75, .10f)); ctx.FillRect(P.X(AW / 2), P.Y(0), P.s * AW / 2, P.Y(AD) - P.Y(0));
            // dashed midline
            ctx.Stroke = new Color(1, 1, 1, .35f); ctx.LineWidth = 2; ctx.RoundCap = false;
            float mx = P.X(AW / 2);
            for (float yy = P.Y(0); yy < P.Y(AD); yy += 12) { ctx.BeginPath(); ctx.MoveTo(mx, yy); ctx.LineTo(mx, Mathf.Min(P.Y(AD), yy + 6)); ctx.DoStroke(); }
            ctx.RoundCap = true;
            // banners
            void Flag(float x, Color col)
            {
                ctx.Stroke = Col.Hex("#5a3a16"); ctx.LineWidth = 2; ctx.BeginPath(); ctx.MoveTo(x, P.Y(0) + 4); ctx.LineTo(x, P.Y(0) - P.s * 2.2f); ctx.DoStroke();
                ctx.SetFill(col); ctx.BeginPath(); float wv = Mathf.Sin(T * 3 + x) * 3;
                ctx.MoveTo(x, P.Y(0) - P.s * 2.2f); ctx.LineTo(x + (x < w / 2 ? 1 : -1) * P.s * 1.1f, P.Y(0) - P.s * 1.9f + wv); ctx.LineTo(x, P.Y(0) - P.s * 1.5f); ctx.DoFill();
            }
            Flag(P.X(0.4f), UnitArt.P.Main); Flag(P.X(AW - 0.4f), UnitArt.E.Main);
            // simple scattered tufts
            ctx.SetFill(Col.Rgba(30, 90, 20, .35f));
            for (int i = 0; i < 26; i++) { float x = (i * 7919 % 1000) / 1000f * AW, y = (i * 104729 % 1000) / 1000f * AD; ctx.FillEllipse(P.X(x), P.Y(y), 3, 1.5f); }
        }

        void DrawUnit(Painter ctx, Proj P, string type, char team, float ux, float uy, float uz, float facing, float walk, bool moving, float atk, float flash, bool dead, float rot, float deadT, float spawn, float alpha)
        {
            bool big = type == "giant";
            float b = P.s * (big ? 1.95f : 1.2f) / 40; // local->screen
            float x = P.X(ux), y = P.Y(uy), z = uz * P.s;
            // shadow & team ring
            ctx.Save();
            ctx.Alpha = alpha * Mathf.Max(0.25f, 1 - uz * 0.3f);
            ctx.SetFill(new Color(0, 0, 0, .28f)); ctx.FillEllipse(x, y, (big ? 0.85f : 0.45f) * P.s, (big ? 0.85f : 0.45f) * P.s * 0.42f);
            if (!dead) { ctx.Stroke = UnitArt.Team(team).Ring; ctx.LineWidth = Mathf.Max(1.5f, P.s * 0.08f); ctx.BeginPath(); ctx.Ellipse(x, y, (big ? 0.8f : 0.4f) * P.s, (big ? 0.8f : 0.4f) * P.s * 0.42f, 0, 0, Mathf.PI * 2); ctx.ClosePath(); ctx.DoStroke(); }
            ctx.Alpha = alpha;
            ctx.Translate(x, y - z);
            float pop = spawn < 1 ? 0.3f + 0.7f * (1 - Mathf.Pow(1 - spawn, 3)) * (1 + Mathf.Sin(spawn * Mathf.PI) * 0.25f) : 1;
            if (dead) { ctx.Rotate(rot * facing); float k = Mathf.Max(0, 1 - deadT / Config.Arena.CorpseLifetime); ctx.Scale(0.4f + 0.6f * k, 0.4f + 0.6f * k); }
            ctx.Scale(b * pop * facing, b * pop);
            if (flash > 0) ctx.Scale(1 + flash * 0.8f, 1 - flash * 0.8f); // squash on hit
            UnitArt.Draw(ctx, type, team, walk, moving, atk);
            if (flash > 0) // white hit flash
            {
                ctx.Alpha = Mathf.Min(1, flash * 6) * 0.75f * alpha; ctx.SetFill(Color.white);
                ctx.FillEllipse(0, big ? -40 : -26, big ? 26 : 14, big ? 36 : 22);
            }
            ctx.Restore();
        }

        void DrawHp(Painter ctx, Proj P, BattleUnit u)
        {
            bool big = u.Type == "giant"; float w = P.s * (big ? 1.4f : 0.8f), h = Mathf.Max(3, P.s * 0.13f);
            float x = P.X(u.X) - w / 2, y = P.Y(u.Y, u.Z) - P.s * (big ? 3.4f : 1.85f);
            ctx.SetFill(new Color(0, 0, 0, .55f)); ctx.FillRect(x - 1, y - 1, w + 2, h + 2);
            ctx.SetFill(u.Team == 'p' ? "#5fb0ff" : "#ff5a5a"); ctx.FillRect(x, y, w * Mathf.Max(0, u.Hp / u.MaxHp), h);
        }

        void DrawArrow(Painter ctx, Proj P, Projectile p)
        {
            float t = Mathf.Min(1, p.T);
            Vector2 Pos(float tt) { float x = p.Sx + (p.Tx - p.Sx) * tt, y = p.Sy + (p.Ty - p.Sy) * tt, z = p.Sz + (0.6f - p.Sz) * tt + 4 * p.Arc * tt * (1 - tt); return new Vector2(P.X(x), P.Y(y, z)); }
            var a0 = Pos(Mathf.Max(0, t - 0.06f)); var a1 = Pos(t);
            float a = Mathf.Atan2(a1.y - a0.y, a1.x - a0.x), L = P.s * 0.7f;
            ctx.Save(); ctx.Translate(a1.x, a1.y); ctx.Rotate(a);
            ctx.Stroke = Col.Hex("#6b4a2a"); ctx.LineWidth = Mathf.Max(1.5f, P.s * 0.07f); ctx.BeginPath(); ctx.MoveTo(-L, 0); ctx.LineTo(0, 0); ctx.DoStroke();
            ctx.SetFill("#e9eef5"); ctx.BeginPath(); ctx.MoveTo(P.s * 0.18f, 0); ctx.LineTo(-P.s * 0.05f, -P.s * 0.09f); ctx.LineTo(-P.s * 0.05f, P.s * 0.09f); ctx.DoFill();
            ctx.SetFill(p.Team == 'p' ? UnitArt.P.Light : UnitArt.E.Light); ctx.FillRect(-L, -P.s * 0.07f, P.s * 0.18f, P.s * 0.14f);
            ctx.Restore();
            // faint ground shadow of the arrow (sells the arc)
            float gx = P.X(p.Sx + (p.Tx - p.Sx) * t), gy = P.Y(p.Sy + (p.Ty - p.Sy) * t);
            ctx.SetFill(new Color(0, 0, 0, .18f)); ctx.FillEllipse(gx, gy, P.s * 0.25f, P.s * 0.06f);
        }

        readonly List<(float y, int kind, object o)> items = new List<(float, int, object)>();

        public void Render(Painter ctx, TextLayer text)
        {
            var P = this.P();
            float sh = Shake * 6;
            ctx.Save(); ctx.Translate((Rng.Value - 0.5f) * sh, (Rng.Value - 0.5f) * sh);
            DrawGround(ctx, P);
            items.Clear();
            if (Mode == "prep") foreach (var d in Display.Values) items.Add((d.Y, 0, d));
            else if (Battle != null)
            {
                foreach (var u in Battle.Units) { if (!u.Alive && u.DeadT > Config.Arena.CorpseLifetime) continue; items.Add((u.Y + (u.Alive ? 0 : -0.01f), 1, u)); }
                foreach (var p in Battle.Projectiles) items.Add((p.Sy + (p.Ty - p.Sy) * p.T, 2, p));
            }
            items.Sort((a, b) => a.y.CompareTo(b.y));
            foreach (var it in items)
            {
                if (it.kind == 0) { var d = (DisplayUnit)it.o; DrawUnit(ctx, P, d.Type, d.Team, d.X, d.Y, d.Z, d.Facing, d.Walk, d.Moving, 0, 0, false, 0, 0, d.SpawnT, 1); }
                else if (it.kind == 1)
                {
                    var u = (BattleUnit)it.o;
                    float atk = u.AtkT > 0 && u.Pending != null ? u.AtkT / BattleSim.WindupFor(u.St.Behavior) : 0;
                    DrawUnit(ctx, P, u.Type, u.Team, u.X, u.Y, u.Z, u.Facing, u.Walk, u.Alive && M.Hypot(u.Mx, u.My) > 0.05f, atk, u.Alive ? u.HitFlash : 0, !u.Alive, u.Rot, u.DeadT, 1, u.Alive ? 1 : Mathf.Max(0, 1 - u.DeadT / Config.Arena.CorpseLifetime));
                    if (u.Alive && u.Hp < u.MaxHp) DrawHp(ctx, P, u);
                }
                else DrawArrow(ctx, P, (Projectile)it.o);
            }
            Particles.Render(ctx);
            ctx.Restore();
            Floaters.Render(text);
        }
    }
}
