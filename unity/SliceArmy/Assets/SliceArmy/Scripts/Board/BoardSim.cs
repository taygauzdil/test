// SLICE ARMY — shared physics slicing board (port of BoardSim in js/board.js) on Unity Physics2D (Box2D).
// Each board lives in its own physics scene and is stepped manually with a fixed step, so the main board,
// the board-generation stability test and the bot's forward simulations never interfere.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SliceArmy
{
    public struct GrindEvent { public Piece Piece; public string Color; public float Material; public float X, Y, Angle; public List<P2> WorldPts; }

    public sealed class SliceResult
    {
        public List<Piece> Created = new List<Piece>(); public List<Piece> Removed = new List<Piece>();
        public List<(string color, List<P2> pts, float area)> CutInfo = new List<(string, List<P2>, float)>();
        public int Cuts => Removed.Count;
    }

    public sealed class BoardSnapshot
    {
        public List<StaticDef> Layout;
        public List<(int id, string color, List<P2> worldPts, Vector2 v, float w, bool awake, float material)> Pieces = new List<(int, string, List<P2>, Vector2, float, bool, float)>();
    }

    public class BoardSim : IDisposable
    {
        static int NextId = 1;
        static Scene _simScene; static bool _simSceneMade;
        static PhysicsMaterial2D _pieceMat, _staticMat;

        public readonly float W = Config.Board.Width, H = Config.Board.Height;
        public readonly Rect GrinderRect; // x0..x1, y0..y1
        public float GrinderTop => GrinderRect.yMax;
        public List<Piece> Pieces = new List<Piece>();
        public Dictionary<int, Piece> ById = new Dictionary<int, Piece>();
        public List<StaticDef> Statics = new List<StaticDef>();
        public float Time; public float TotalMaterial;
        protected int cutCounter;
        protected Scene scene; protected PhysicsScene2D phys; protected GameObject root;
        readonly List<(Collider2D a, Collider2D b, float until)> ignored = new List<(Collider2D, Collider2D, float)>();
        readonly bool isSim;

        /// <summary>Creates a board in its own physics scene. Sim boards share one scratch scene.</summary>
        public BoardSim(string sceneName, IList<StaticDef> layout = null, bool sim = false)
        {
            isSim = sim;
            GrinderRect = Rect.MinMaxRect(0.9f, -0.4f, W - 0.9f, 0.75f);
            if (_pieceMat == null)
            {
                _pieceMat = new PhysicsMaterial2D("SliceArmyPiece") { friction = 0.5f, bounciness = 0.12f };
                _staticMat = new PhysicsMaterial2D("SliceArmyStatic") { friction = 0.6f, bounciness = 0.05f };
            }
            if (sim)
            {
                if (!_simSceneMade || !_simScene.IsValid()) { _simScene = SceneManager.CreateScene("SliceArmySim", new CreateSceneParameters(LocalPhysicsMode.Physics2D)); _simSceneMade = true; }
                scene = _simScene;
            }
            else scene = SceneManager.CreateScene(sceneName + "_" + NextId++, new CreateSceneParameters(LocalPhysicsMode.Physics2D));
            phys = scene.GetPhysicsScene2D();
            Reset();
            if (layout != null) foreach (var s in layout) AddStatic(s);
        }

        /// <summary>Fresh physics content with the fixed frame (walls, funnel, floor).</summary>
        public void Reset()
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            root = new GameObject(isSim ? "BoardSim" : "Board");
            SceneManager.MoveGameObjectToScene(root, scene);
            Pieces.Clear(); ById.Clear(); Statics.Clear(); ignored.Clear(); Time = 0; cutCounter = 0;
            BuildFrame();
        }

        void BuildFrame()
        {
            StaticRaw(new StaticDef { Kind = StaticKind.Box, X = -0.25f, Y = H / 2, W = 0.5f, H = H + 2, Frame = true });
            StaticRaw(new StaticDef { Kind = StaticKind.Box, X = W + 0.25f, Y = H / 2, W = 0.5f, H = H + 2, Frame = true });
            StaticRaw(new StaticDef { Kind = StaticKind.Box, X = W / 2, Y = H + 0.6f, W = W + 1, H = 0.5f, Frame = true });
            StaticRaw(new StaticDef { Kind = StaticKind.Poly, Pts = new List<P2> { new P2(0, 0.6f), new P2(0.95f, 0.6f), new P2(0, 2.0f) }, Frame = true, Funnel = true });
            StaticRaw(new StaticDef { Kind = StaticKind.Poly, Pts = new List<P2> { new P2(W, 0.6f), new P2(W, 2.0f), new P2(W - 0.95f, 0.6f) }, Frame = true, Funnel = true });
            StaticRaw(new StaticDef { Kind = StaticKind.Box, X = W / 2, Y = -1.0f, W = W, H = 0.5f, Frame = true });
        }

        void StaticRaw(StaticDef s)
        {
            var go = new GameObject(s.Frame ? "Frame" : "Obstacle");
            go.transform.SetParent(root.transform, false);
            if (s.Kind == StaticKind.Box)
            {
                go.transform.localPosition = new Vector3(s.X, s.Y, 0);
                go.transform.localRotation = Quaternion.Euler(0, 0, s.Angle * Mathf.Rad2Deg);
                var bc = go.AddComponent<BoxCollider2D>(); bc.size = new Vector2(s.W, s.H); bc.sharedMaterial = _staticMat;
            }
            else if (s.Kind == StaticKind.Circle)
            {
                go.transform.localPosition = new Vector3(s.X, s.Y, 0);
                var cc = go.AddComponent<CircleCollider2D>(); cc.radius = s.R; cc.sharedMaterial = _staticMat;
            }
            else
            {
                var pc = go.AddComponent<PolygonCollider2D>(); pc.points = ToV2(s.Pts); pc.sharedMaterial = _staticMat;
            }
            Statics.Add(s);
        }
        public void AddStatic(StaticDef s) { if (!s.Frame) StaticRaw(s); }
        public List<StaticDef> Layout() { var l = new List<StaticDef>(); foreach (var s in Statics) if (!s.Frame) l.Add(s); return l; }

        static Vector2[] ToV2(IList<P2> pts) { var a = new Vector2[pts.Count]; for (int i = 0; i < a.Length; i++) a[i] = new Vector2(pts[i].X, pts[i].Y); return a; }

        // ------------------------------------------------------------ pieces
        /// <summary>worldPts: polygon in world coordinates. material: explicit value keeps totals exact across cuts.</summary>
        public Piece AddPiece(string color, List<P2> worldPts, Vector2 vel, float angVelRad, int id = -1, float material = -1)
        {
            var pts = Geom.Simplify(Geom.EnsureCCW(worldPts), 12);
            if (pts.Count < 3) return null;
            float area = Geom.Area(pts);
            if (area < 1e-4f) return null;
            var c = Geom.Centroid(pts);
            var local = new List<P2>(pts.Count);
            foreach (var p in pts) local.Add(new P2(p.X - c.X, p.Y - c.Y, p.C));
            var go = new GameObject("Piece");
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(c.X, c.Y, 0);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.useAutoMass = true;
            Compat.SetDamping(rb, 0.02f, 0.15f);
            var col = go.AddComponent<PolygonCollider2D>();
            col.points = ToV2(local);
            col.density = 1; col.sharedMaterial = _pieceMat;
            rb.position = new Vector2(c.X, c.Y); rb.rotation = 0;
            Compat.SetVelocity(rb, vel);
            rb.angularVelocity = angVelRad * Mathf.Rad2Deg;
            var piece = new Piece { Id = id >= 0 ? id : NextId++, Color = color, Local = local, Area = area, Material = material >= 0 ? material : area * Config.Board.MaterialPerArea, Go = go, Rb = rb, Col = col };
            Pieces.Add(piece); ById[piece.Id] = piece;
            return piece;
        }

        public List<P2> WorldPts(Piece piece)
        {
            Vector2 p = piece.Rb.position; float a = piece.Rb.rotation * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var o = new List<P2>(piece.Local.Count);
            foreach (var v in piece.Local) o.Add(new P2(p.x + v.X * c - v.Y * s, p.y + v.X * s + v.Y * c, v.C));
            return o;
        }

        public void RemovePiece(Piece piece)
        {
            if (!ById.ContainsKey(piece.Id)) return;
            ById.Remove(piece.Id); Pieces.Remove(piece);
            UnityEngine.Object.DestroyImmediate(piece.Go);
        }

        /// <summary>Cut every piece that segment a→b fully crosses (optionally only those passing the filter).</summary>
        public SliceResult Slice(P2 a, P2 b, Func<Piece, bool> filter = null)
        {
            var result = new SliceResult();
            float dx = b.X - a.X, dy = b.Y - a.Y, len = M.Hypot(dx, dy);
            if (len < 1e-3f) return result;
            var nrm = new Vector2(-dy / len, dx / len);
            int group = ++cutCounter;
            foreach (var piece in Pieces.ToArray())
            {
                if (filter != null && !filter(piece)) continue;
                var wp = WorldPts(piece);
                if (Geom.SegmentCrossings(wp, a, b) < 2) continue;
                Geom.Split(wp, a, b, out var L, out var R);
                if (L.Count < 3 || R.Count < 3) continue;
                float aL = Geom.Area(Geom.EnsureCCW(L)), aR = Geom.Area(Geom.EnsureCCW(R));
                if (aL < Config.Board.MinPieceArea || aR < Config.Board.MinPieceArea) continue;
                var rb = piece.Rb;
                float w = rb.angularVelocity * Mathf.Deg2Rad, th = rb.rotation * Mathf.Deg2Rad; Vector2 cp = rb.position;
                float mL = piece.Material * aL / (aL + aR); // material is preserved exactly
                var velL = rb.GetPointVelocity(ToVec(Geom.Centroid(L)));
                var velR = rb.GetPointVelocity(ToVec(Geom.Centroid(R)));
                result.CutInfo.Add((piece.Color, wp, piece.Area));
                RemovePiece(piece);
                result.Removed.Add(piece);
                var made = new List<Piece>();
                foreach (var (pts, dir, mat, vel) in new[] { (L, 1f, mL, velL), (R, -1f, piece.Material - mL, velR) })
                {
                    var np = AddPiece(piece.Color, pts, vel, w, -1, mat);
                    if (np == null) continue;
                    np.CutGroup = group; np.CutUntil = Time + Config.Board.CutPassThrough;
                    if (piece.HasUv) // keep the printed fruit texture continuous across cuts
                    {
                        float ang = piece.UvAngle - th, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                        Vector2 cn = np.Rb.position; float ddx = cn.x - cp.x, ddy = cn.y - cp.y;
                        np.HasUv = true; np.UvAngle = ang; np.UvOff = new Vector2(ddx * ca - ddy * sa + piece.UvOff.x, ddx * sa + ddy * ca + piece.UvOff.y);
                    }
                    np.Fresh = 1;
                    float imp = Config.Board.SlicingImpulse * np.Area; // density 1 → mass == area (Rb.mass may not be refreshed yet)
                    np.Rb.AddForce(nrm * imp * dir, ForceMode2D.Impulse);
                    made.Add(np); result.Created.Add(np);
                }
                // fresh halves of the same cut pass through each other briefly so they don't jam into an arch
                if (made.Count == 2) { Physics2D.IgnoreCollision(made[0].Col, made[1].Col, true); ignored.Add((made[0].Col, made[1].Col, Time + Config.Board.CutPassThrough)); }
            }
            if (result.Cuts > 0) foreach (var p in Pieces) p.Rb.WakeUp();
            return result;
        }

        static Vector2 ToVec(P2 p) => new Vector2(p.X, p.Y);

        public int CountCuts(P2 a, P2 b) { int n = 0; foreach (var p in Pieces) if (Geom.SegmentCrossings(WorldPts(p), a, b) >= 2) n++; return n; }

        /// <summary>One physics step; returns grinder events (each piece is collected only once).</summary>
        public List<GrindEvent> Step(float dt)
        {
            phys.Simulate(dt);
            Time += dt;
            for (int i = ignored.Count - 1; i >= 0; i--)
            {
                var g = ignored[i];
                if (Time >= g.until) { if (g.a != null && g.b != null) Physics2D.IgnoreCollision(g.a, g.b, false); ignored.RemoveAt(i); }
                else if (g.a == null || g.b == null) ignored.RemoveAt(i);
            }
            List<GrindEvent> output = null;
            var gr = GrinderRect;
            foreach (var piece in Pieces.ToArray())
            {
                var wp = WorldPts(piece);
                bool touch = false;
                foreach (var v in wp) if (v.X >= gr.xMin && v.X <= gr.xMax && v.Y >= gr.yMin && v.Y <= gr.yMax) { touch = true; break; }
                if (!touch) continue;
                Vector2 pos = piece.Rb.position;
                (output ??= new List<GrindEvent>()).Add(new GrindEvent { Piece = piece, Color = piece.Color, Material = piece.Material, X = pos.x, Y = pos.y, Angle = piece.Rb.rotation * Mathf.Deg2Rad, WorldPts = wp });
                RemovePiece(piece);
            }
            return output ?? Empty;
        }
        static readonly List<GrindEvent> Empty = new List<GrindEvent>();

        public bool IsSettledPhysics()
        {
            foreach (var p in Pieces)
            {
                var rb = p.Rb;
                if (!rb.IsAwake()) continue;
                if (Compat.GetVelocity(rb).magnitude > Config.Board.SettleLinear || Mathf.Abs(rb.angularVelocity * Mathf.Deg2Rad) > Config.Board.SettleAngular) return false;
            }
            return true;
        }

        public bool HasSliceable() { foreach (var p in Pieces) if (p.Area > Config.Board.MinPieceArea * 2.2f) return true; return false; }

        public BoardSnapshot Snapshot()
        {
            var s = new BoardSnapshot { Layout = Layout() };
            foreach (var p in Pieces) s.Pieces.Add((p.Id, p.Color, WorldPts(p), Compat.GetVelocity(p.Rb), p.Rb.angularVelocity * Mathf.Deg2Rad, p.Rb.IsAwake(), p.Material));
            return s;
        }

        /// <summary>Clone a snapshot into the shared scratch physics scene (for the bot / generation tests).</summary>
        public static BoardSim FromSnapshot(BoardSnapshot snap)
        {
            var s = new BoardSim("sim", snap.Layout, true);
            foreach (var p in snap.Pieces)
            {
                var np = s.AddPiece(p.color, p.worldPts, p.v, p.w, p.id, p.material);
                if (np != null && !p.awake) np.Rb.Sleep();
            }
            return s;
        }

        // ------------------------------------------------------------ generation
        /// <summary>Stability-tested generation: tries several plans, keeps one in the material target that doesn't move.</summary>
        public void Generate()
        {
            Reset();
            var target = Config.Board.TotalMaterialTarget;
            BoardPlan bestPlan = null; List<(List<P2> pts, float area)> bestSettled = null; float bestS = float.PositiveInfinity;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                var plan = BoardLayout.MakePlan(W);
                float total = 0; foreach (var p in plan.Pieces) total += Mathf.Abs(Geom.Area(p)) * Config.Board.MaterialPerArea;
                float score = total < target[0] ? target[0] - total : total > target[1] ? total - target[1] : 0;
                float s2; List<(List<P2>, float)> settled;
                using (var test = new BoardSim("sim", plan.Statics, true))
                {
                    for (int i = 0; i < plan.Pieces.Count; i++) test.AddPiece("red", plan.Pieces[i], Vector2.zero, 0, i);
                    int lost = 0;
                    for (int i = 0; i < 90; i++) lost += test.Step(1f / 30).Count;
                    float moved = 0;
                    foreach (var tp in test.Pieces) { var c = Geom.Centroid(plan.Pieces[tp.Id]); var q = tp.Rb.position; moved = Mathf.Max(moved, M.Hypot(c.X - q.x, c.Y - q.y)); }
                    s2 = score + lost * 100 + (moved > 0.35f ? 50 : 0);
                    settled = new List<(List<P2>, float)>();
                    foreach (var tp in test.Pieces) settled.Add((test.WorldPts(tp), tp.Area));
                }
                if (bestPlan == null || s2 < bestS) { bestS = s2; bestPlan = plan; bestSettled = settled; }
                if (s2 == 0) break;
            }
            foreach (var s in bestPlan.Statics) AddStatic(s);
            var areas = new List<float>(); foreach (var it in bestSettled) areas.Add(it.area);
            var colors = BoardLayout.AssignColors(areas);
            for (int i = 0; i < bestSettled.Count; i++) { var p = AddPiece(colors[i], bestSettled[i].pts, Vector2.zero, 0); if (p != null) p.Rb.Sleep(); }
            TotalMaterial = 0; foreach (var p in Pieces) TotalMaterial += p.Material;
        }

        public virtual void Dispose()
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            root = null; Pieces.Clear(); ById.Clear();
            if (!isSim && scene.IsValid()) SceneManager.UnloadSceneAsync(scene);
        }
    }

    /// <summary>API differences between Unity 2021/2022 and Unity 6.</summary>
    public static class Compat
    {
        public static void SetVelocity(Rigidbody2D rb, Vector2 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }
        public static Vector2 GetVelocity(Rigidbody2D rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }
        public static void SetDamping(Rigidbody2D rb, float linear, float angular)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = linear; rb.angularDamping = angular;
#else
            rb.drag = linear; rb.angularDrag = angular;
#endif
        }
    }
}
