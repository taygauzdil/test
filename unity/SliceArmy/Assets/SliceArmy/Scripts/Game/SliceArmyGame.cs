// SLICE ARMY — game flow: deck screen, match / round / turn state machine, input, HUD and render loop
// (port of js/game.js + the HTML/CSS layout of index.html). Built entirely from code at runtime.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SliceArmy
{
    public sealed partial class SliceArmyGame : MonoBehaviour
    {
        // ================================================================== state
        sealed class Timer { public float T; public Action Fn; }
        sealed class Drag { public Vector2 Start, Cur; public int Id; }
        sealed class BotSwipe { public P2 A, B; public float T, Dur; }
        sealed class Knife { public P2 A, B; public float T, Dur; public List<(int id, float t)> Plan; public int Cuts; }
        sealed class SlashLine { public P2 A, B; public float T; }
        sealed class TrailPt { public Vector2 P; public float T; }

        sealed class Match
        {
            public string Difficulty; public int Round; public int WinsP, WinsE; public string Phase = "idle";
            public PlayerState Pp, Pe;
            public List<char> Order = new List<char>(); public int TurnIdx; public char Active; // '\0' = none
            public List<Timer> Timers = new List<Timer>(); public char LastLoser; public BattleState Battle; public int Speed = 1;
            public List<TrailPt> Trail = new List<TrailPt>(); public Drag Drag; public SlashLine SlashLine; public BotSwipe BotSwipe; public Knife Knife;
            public float ResolveT, BotT; public IEnumerator BotGen; public Ref<CutChoice> BotCut; public bool BattleEnded;
            public (char cls, string text)? TurnLabel;
            public PlayerState Pl(char t) => t == 'p' ? Pp : Pe;
        }

        Profile profile;
        SoundFx sfx;
        Board board;
        readonly ArenaView arena = new ArenaView();
        readonly Particles boardFx = new Particles();
        readonly Floaters boardText = new Floaters();
        Match G;
        int uidSeq = 1;
        const string ProfileKey = "slice-army-profile-v1";

        // ================================================================== bootstrap
        public static SliceArmyGame Instance { get; private set; }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Physics2D.gravity = new Vector2(0, Config.Board.Gravity);
            Physics2D.velocityIterations = 8; Physics2D.positionIterations = 3;
            profile = LoadProfile();
            sfx = new SoundFx(gameObject);
            board = new Board();
            arena.OnEvent = e =>
            {
                if (e.Type == BattleEventType.Hit) sfx.Hit(e.Heavy);
                else if (e.Type == BattleEventType.Slam) sfx.Hit(true);
                else if (e.Type == BattleEventType.Death) sfx.Death();
                else if (e.Type == BattleEventType.Shoot) sfx.Bow();
            };
            EnsureCameraAndEvents();
            BuildUI();
            RenderDeck();
            Show("deck");
        }

        bool quitting;
        void OnApplicationQuit() => quitting = true;
        void OnDestroy()
        {
            if (!quitting) { try { board?.Dispose(); } catch (Exception) { /* scene already gone */ } }
            if (Instance == this) Instance = null;
        }

        void EnsureCameraAndEvents()
        {
            var cam = Camera.main;
            if (cam == null) { var go = new GameObject("Main Camera"); cam = go.AddComponent<Camera>(); go.tag = "MainCamera"; cam.orthographic = true; }
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Col.Hex("#07060c");
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var t = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (t != null) es.AddComponent(t); else es.AddComponent<StandaloneInputModule>();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        Profile LoadProfile()
        {
            try { var raw = PlayerPrefs.GetString(ProfileKey, ""); if (!string.IsNullOrEmpty(raw)) return Units.Sanitize(JsonUtility.FromJson<Profile>(raw)); }
            catch (Exception) { /* corrupt save: start fresh */ }
            return Units.DefaultProfile();
        }
        void SaveProfile() { try { PlayerPrefs.SetString(ProfileKey, JsonUtility.ToJson(profile)); PlayerPrefs.Save(); } catch (Exception) { } }

        // ================================================================== match flow
        void StartMatch()
        {
            Units.MakeBotDeck(profile, out var bdeck, out var blevels);
            G = new Match
            {
                Difficulty = profile.difficulty,
                Pp = new PlayerState(profile.DeckMap(), profile.LevelMap()),
                Pe = new PlayerState(bdeck, blevels),
            };
            arena.ClearDisplay(); arena.Mode = "prep"; arena.Battle = null; arena.Particles.Clear(); arena.Floaters.Clear();
            boardFx.Clear(); boardText.Clear();
            battleMode = false;
            resultOv.gameObject.SetActive(false); confirmOv.gameObject.SetActive(false);
            Show("game");
            BuildBars();
            StartRound();
        }

        void After(float sec, Action fn) => G.Timers.Add(new Timer { T = sec, Fn = fn });

        void StartRound()
        {
            G.Phase = "intro";
            G.TurnIdx = 0; G.Active = '\0'; G.Drag = null; G.Trail.Clear(); G.Order.Clear(); G.TurnLabel = null; G.Knife = null; G.BotSwipe = null;
            UpdateTurnUi();
            G.Pp.RoundMaterial = 0; G.Pe.RoundMaterial = 0;
            board.NewRound();
            board.OnCollect = OnCollect;
            // persistent armies return at full health in formation
            arena.Mode = "prep"; arena.Battle = null; arena.TargetTilt = 0.62f;
            arena.ClearDisplay();
            arena.SyncRoster('p', G.Pp.Roster, true); arena.SyncRoster('e', G.Pe.Roster, true);
            if (G.Pp.Roster.Count + G.Pe.Roster.Count > 0) sfx.Spawn(2);
            UpdateHud();
            if (G.Round == 0) CoinFlip(BeginSlicing);
            else
            {
                char first = G.LastLoser;
                Banner("FIRST SLASH ADVANTAGE", first == 'p' ? "You lost the last round — you slash first!" : "Enemy lost the last round — they slash first", first == 'p' ? "blue" : "red");
                After(1.7f, () => BeginSlicing(first));
            }
        }

        void BeginSlicing(char first)
        {
            char second = first == 'p' ? 'e' : 'p';
            G.Order.Clear();
            for (int i = 0; i < Config.SlicesPerPlayer; i++) { G.Order.Add(first); G.Order.Add(second); }
            G.TurnIdx = 0;
            NextTurn();
        }

        void NextTurn()
        {
            if (G.TurnIdx < G.Order.Count && !board.HasSliceable())
            {
                // nothing left worth slicing: remaining slices are skipped
                boardText.Add(bw / 2, bh * 0.45f, "BOARD CLEARED!", Col.Hex("#ffe066"), 22, 1.6f);
                G.TurnIdx = G.Order.Count;
            }
            if (G.TurnIdx >= G.Order.Count) { StartBattle(); return; }
            G.Active = G.Order[G.TurnIdx];
            G.Phase = "slicing";
            UpdateTurnUi();
            if (G.Active == 'p') hintOn = G.Round == 0 && G.TurnIdx < 2;
            else
            {
                hintOn = false;
                G.Phase = "botThink"; G.BotT = 0;
                G.BotCut = new Ref<CutChoice>();
                G.BotGen = BotSlicer.ChooseCut(board, G.Pe, G.Pp, G.Round, G.Difficulty, G.BotCut);
            }
        }

        // bot "thinks" (forward-simulates candidate cuts, spread over frames), then swipes visibly
        void BotThink(float dt)
        {
            G.BotT += dt;
            if (G.BotGen != null)
            {
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 0.006f) { if (!G.BotGen.MoveNext()) { G.BotGen = null; break; } }
            }
            if (G.BotGen == null && G.BotT >= Config.Bot.ThinkTime)
            {
                var cut = G.BotCut.Value;
                if (cut == null) { G.TurnIdx = G.Order.Count; NextTurn(); return; } // nothing cuttable
                G.BotSwipe = new BotSwipe { A = cut.A, B = cut.B, Dur = Config.Bot.SwipeDuration };
                G.Phase = "botSwipe"; sfx.Whoosh();
            }
        }

        // Start a slice: the knife sits at A and travels to B, cutting each fruit as it reaches it.
        void DoSlice(P2 A, P2 B)
        {
            float len = M.Hypot(B.X - A.X, B.Y - A.Y);
            float dx = (B.X - A.X) / len, dy = (B.Y - A.Y) / len;
            var plan = new List<(int, float)>();
            foreach (var p in board.Pieces)
            {
                if (Geom.SegmentCrossings(board.WorldPts(p), A, B) < 2) continue;
                Vector2 c = p.Rb.position;
                plan.Add((p.Id, Mathf.Clamp01(((c.x - A.X) * dx + (c.y - A.Y) * dy) / len)));
            }
            plan.Sort((x, y) => x.Item2.CompareTo(y.Item2));
            G.Knife = new Knife { A = A, B = B, Dur = Mathf.Clamp(len / Config.Bot.KnifeSpeed, 0.14f, 0.4f), Plan = plan };
            G.Phase = "knife";
            G.TurnIdx++;
            UpdateTurnUi(true);
            sfx.Slash();
        }

        void KnifeStep(float dt)
        {
            var K = G.Knife; var cam = BoardCamNow();
            K.T += dt;
            float k = Mathf.Min(1, K.T / K.Dur);
            float x = K.A.X + (K.B.X - K.A.X) * k, y = K.A.Y + (K.B.Y - K.A.Y) * k;
            G.Trail.Add(new TrailPt { P = new Vector2(cam.X(x), cam.Y(y)) });
            while (K.Plan.Count > 0 && K.Plan[0].t <= k)
            {
                int id = K.Plan[0].id; K.Plan.RemoveAt(0);
                var res = board.Slice(K.A, K.B, p => p.Id == id);
                if (res.Cuts == 0) continue;
                K.Cuts += res.Cuts;
                board.OnSlice(res, K.A, K.B);
                sfx.Cut();
                for (int i = 0; i < res.Created.Count; i += 2)
                {
                    var p = res.Created[i]; var col = Config.Colors[p.Color]; Vector2 pos = p.Rb.position;
                    boardFx.Burst(cam.X(pos.x), cam.Y(pos.y), new[] { Col.Hex(col.Hex), Col.Hex(col.Light), Color.white }, 16, new Particles.Opt { Speed = 220, Life = 0.5f, Size = 4, Shape = Particles.Shape.Spark, Gravity = 300 });
                }
            }
            if (k >= 1)
            {
                if (K.Cuts >= 2) boardText.Add(cam.X((K.A.X + K.B.X) / 2), cam.Y((K.A.Y + K.B.Y) / 2) - 10, K.Cuts >= 3 ? $"MULTI-SLASH x{K.Cuts}!" : "DOUBLE SLASH!", Color.white, 16);
                G.SlashLine = new SlashLine { A = K.A, B = K.B };
                G.Knife = null;
                G.Phase = "resolving"; G.ResolveT = 0;
            }
        }

        // grinder callback: material always belongs to the ACTIVE player
        void OnCollect(Piece piece, List<P2> verts, float x)
        {
            if (G == null || G.Active == '\0') return;
            char who = G.Active; var pl = G.Pl(who); string color = piece.Color; var col = Config.Colors[color];
            float amt = piece.Material;
            pl.Bars[color] += amt; pl.TotalMaterial += amt; pl.RoundMaterial += amt;
            var cam = BoardCamNow();
            float sx = cam.X(x), sy = cam.Y(board.GrinderTop);
            boardText.Add(sx, sy - 24, $"+{Mathf.Max(1, M.JsRound(amt))} {col.Name}", Col.Hex(col.Light), 15 + Mathf.Min(8, amt / 8));
            sfx.Grind(amt);
            FlyOrb(sx, sy, who, color);
            // spawn every unit the bar can afford, keep the remainder
            string type = pl.Deck[color]; int cost = pl.Costs[color]; int n = 0;
            while (pl.Bars[color] >= cost - 1e-6f)
            {
                pl.Bars[color] -= cost; if (pl.Bars[color] < 1e-6f) pl.Bars[color] = 0;
                pl.Roster.Add(new RosterUnit { Uid = uidSeq++, Type = type, Level = pl.Levels[type] });
                pl.Counts[color]++; pl.TotalUnits++; n++;
            }
            if (n > 0)
            {
                arena.SyncRoster(who, pl.Roster, true);
                var P = arena.P();
                string name = Config.Units[type].Name.ToUpper() + (n > 1 ? "S" : "");
                arena.Floaters.Add(P.X(who == 'p' ? Config.Arena.Width * 0.27f : Config.Arena.Width * 0.73f), P.Y(Config.Arena.Depth * 0.35f), $"+{n} {name}!", Col.Hex(col.Light), 20, 1.5f, -30);
                sfx.Spawn(n);
                Pulse(who, color);
            }
            UpdateHud();
        }

        // ================================================================== battle phase
        void StartBattle()
        {
            G.Phase = "battleIntro"; G.Active = '\0';
            UpdateTurnUi();
            hintOn = false;
            battleMode = true;
            arena.TargetTilt = 0.95f;
            int pN = G.Pp.Roster.Count, eN = G.Pe.Roster.Count;
            sfx.Horn();
            Banner("BATTLE!", $"{pN} vs {eN} units", null);
            After(1.4f, () =>
            {
                G.Battle = BattleSim.Create(G.Pp.Roster, G.Pe.Roster);
                arena.Battle = G.Battle; arena.Mode = "battle";
                G.Phase = "battle"; G.BattleEnded = false;
                if (pN == 0 || eN == 0)
                {
                    // an empty army cannot fight: the other side wins; if both empty, more material this round wins
                    char w = pN == 0 && eN == 0 ? (Mathf.Approximately(G.Pp.RoundMaterial, G.Pe.RoundMaterial) ? (Rng.Value < 0.5f ? 'p' : 'e') : G.Pp.RoundMaterial > G.Pe.RoundMaterial ? 'p' : 'e') : pN > 0 ? 'p' : 'e';
                    G.Battle.Winner = w; G.Battle.Forfeit = true;
                }
            });
        }

        void EndRound(char winner)
        {
            G.Phase = "roundEnd";
            if (winner == 'p') G.WinsP++; else G.WinsE++;
            G.LastLoser = winner == 'p' ? 'e' : 'p';
            UpdateHud();
            if (winner == 'p') { Banner("ROUND WON!", G.Battle.Timeout ? "Time up — more health remaining" : G.Battle.Forfeit ? "The enemy had no army" : "Your army stands victorious", "blue"); sfx.Win(); }
            else { Banner("ROUND LOST", G.Battle.Timeout ? "Time up — enemy had more health" : G.Battle.Forfeit ? "You had no army" : "Your army was defeated", "red"); sfx.Lose(); }
            After(2.4f, () =>
            {
                if (G.WinsP >= Config.RoundsToWin || G.WinsE >= Config.RoundsToWin || G.Round + 1 >= Config.MaxRounds) { EndMatch(); return; }
                G.Round++;
                battleMode = false;
                G.Battle = null;
                After(0.6f, StartRound);
            });
        }

        void EndMatch()
        {
            G.Phase = "over";
            bool won = G.WinsP > G.WinsE;
            int coins = (won ? Config.Progression.CoinsWinBase : Config.Progression.CoinsLossBase) + G.WinsP * Config.Progression.CoinsPerRoundWon;
            profile.coins += coins; if (won) profile.wins++; else profile.losses++;
            SaveProfile();
            ShowResult(won, coins);
            if (won) sfx.Win(); else sfx.Lose();
        }

        // ================================================================== frame loop
        void Update()
        {
            float rawDt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            Layout(rawDt);
            if (G != null) Tick(rawDt);
            if (gameRt.gameObject.activeSelf)
            {
                arena.W = arenaW; arena.H = arenaH;
                arena.TopPad = enemyBarsBottom + 4; arena.BotPad = 8;
                arena.Update(rawDt * (G != null && G.Phase == "battle" ? G.Speed : 1));
                boardFx.Update(rawDt); boardText.Update(rawDt);
                UpdateHudLive(rawDt);
            }
            AnimateOverlays(rawDt);
        }

        void Tick(float dt)
        {
            foreach (var t in G.Timers.ToArray()) { t.T -= dt; if (t.T <= 0) { G.Timers.Remove(t); t.Fn(); if (G == null) return; } }
            if (G.Phase != "battle" && G.Phase != "battleIntro" && G.Phase != "roundEnd") board.Update(dt);
            if (G.Phase == "botThink") BotThink(dt);
            else if (G.Phase == "botSwipe")
            {
                var s = G.BotSwipe; s.T += dt;
                if (s.T / s.Dur >= 1) { G.BotSwipe = null; DoSlice(s.A, s.B); } // aimed: now the knife cuts from A to B
            }
            else if (G.Phase == "knife") KnifeStep(dt);
            else if (G.Phase == "resolving")
            {
                G.ResolveT += dt;
                if ((G.ResolveT >= Config.Board.SettleMinTime && board.IsSettled()) || G.ResolveT >= Config.Board.SettleMaxTime)
                {
                    G.Phase = "handoff";
                    After(0.3f, () => { if (G != null && G.Phase == "handoff") NextTurn(); });
                }
            }
            else if (G.Phase == "battle" && G.Battle != null)
            {
                for (int i = 0; i < G.Speed; i++) if (G.Battle.Winner == '\0') BattleSim.Step(G.Battle, dt * Config.Arena.TimeScale);
                if (G.Battle.Winner != '\0' && !G.BattleEnded)
                {
                    G.BattleEnded = true;
                    char w = G.Battle.Winner;
                    if (w == 'd') w = Rng.Value < 0.5f ? 'p' : 'e'; // simultaneous wipe: coin flip
                    G.Battle.Winner = w;
                    After(G.Battle.Forfeit ? 0.6f : 1.4f, () => EndRound(w));
                }
            }
        }

        // ================================================================== input (swipe to slash)
        BoardCam BoardCamNow()
        {
            // fill (almost) the full width; only fall back to height-fit on very short screens
            float W = Config.Board.Width, top = Config.Board.Height + 0.3f, bot = -0.9f;
            float scale = Mathf.Min(bw / (W + 0.24f), bh / (top - bot));
            return new BoardCam { Scale = scale, Ox = (bw - W * scale) / 2, Oy = bh + bot * scale };
        }
        P2 ToWorld(Vector2 s) { var c = BoardCamNow(); return new P2((s.x - c.Ox) / c.Scale, (c.Oy - s.y) / c.Scale); }

        Vector2 BoardLocal(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRt, e.position, e.pressEventCamera, out var local);
            var r = boardRt.rect;
            return new Vector2(local.x - r.xMin, r.yMax - local.y);
        }

        void OnBoardDown(PointerEventData e)
        {
            if (G == null || G.Phase != "slicing" || G.Active != 'p') return;
            var p = BoardLocal(e);
            G.Drag = new Drag { Start = p, Cur = p, Id = e.pointerId };
            G.Trail.Clear();
            hintOn = false;
        }
        void OnBoardDrag(PointerEventData e) { if (G?.Drag != null && e.pointerId == G.Drag.Id) G.Drag.Cur = BoardLocal(e); }
        void OnBoardUp(PointerEventData e)
        {
            if (G?.Drag == null || e.pointerId != G.Drag.Id) return;
            var d = G.Drag; d.Cur = BoardLocal(e); G.Drag = null;
            if (G.Phase != "slicing" || G.Active != 'p') return;
            var A = ToWorld(d.Start); var B = ToWorld(d.Cur);
            if (M.Hypot(B.X - A.X, B.Y - A.Y) < Config.Board.MinSwipeLength) return; // a tap is not a slash
            if (board.CountCuts(A, B) == 0) // a miss does not use up the slice
            {
                G.SlashLine = new SlashLine { A = A, B = B, T = 0.12f }; sfx.Whoosh();
                boardText.Add(bw / 2, (d.Start.y + d.Cur.y) / 2, "MISS – slice through a fruit!", Color.white, 15);
                return;
            }
            DoSlice(A, B);
        }

        // ================================================================== board view rendering (game overlay part)
        void RenderBoardView(Painter ctx, TextLayer text)
        {
            ctx.SetFill(ctx.LinGrad(0, 0, 0, bh).Add(0, "#2b2350").Add(1, "#171230")); ctx.FillRect(0, 0, bw, bh);
            var cam = BoardCamNow();
            board.Render(ctx, text, cam);
            if (G != null)
            {
                // dotted aim line (the exact cut path) while dragging / while the bot aims
                if (G.Drag != null) DrawAim(ctx, text, G.Drag.Start, G.Drag.Cur, cam, false, null, false);
                if (G.BotSwipe != null)
                {
                    var s = G.BotSwipe; float k = Mathf.Min(1, s.T / s.Dur);
                    var a = new Vector2(cam.X(s.A.X), cam.Y(s.A.Y));
                    var b = new Vector2(a.x + (s.B.X - s.A.X) * k * cam.Scale, a.y - (s.B.Y - s.A.Y) * k * cam.Scale);
                    DrawAim(ctx, text, a, b, cam, true, new Vector2(cam.X(s.B.X), cam.Y(s.B.Y)), false);
                }
                if (G.Knife != null) // knife travelling along the line; dots ahead of it are still to be cut
                {
                    var K = G.Knife; float k = Mathf.Min(1, K.T / K.Dur);
                    var a = new Vector2(cam.X(K.A.X + (K.B.X - K.A.X) * k), cam.Y(K.A.Y + (K.B.Y - K.A.Y) * k));
                    var b = new Vector2(cam.X(K.B.X), cam.Y(K.B.Y));
                    DrawAim(ctx, text, a, b, cam, G.Active == 'e', b, true);
                }
                // swipe trail
                if (G.Trail.Count > 1)
                {
                    float dt = Time.unscaledDeltaTime;
                    foreach (var p in G.Trail) p.T += dt;
                    G.Trail.RemoveAll(p => p.T >= 0.28f);
                    var col = G.Active == 'e' ? Col.Rgba(255, 140, 140, 1) : Col.Rgba(170, 215, 255, 1);
                    for (int i = 1; i < G.Trail.Count; i++)
                    {
                        var a = G.Trail[i - 1]; var b = G.Trail[i]; float k = 1 - b.T / 0.28f;
                        ctx.Stroke = Col.A(col, k * 0.9f); ctx.LineWidth = 2 + k * 9; ctx.BeginPath(); ctx.MoveTo(a.P.x, a.P.y); ctx.LineTo(b.P.x, b.P.y); ctx.DoStroke();
                        ctx.Stroke = new Color(1, 1, 1, k); ctx.LineWidth = 1 + k * 3; ctx.BeginPath(); ctx.MoveTo(a.P.x, a.P.y); ctx.LineTo(b.P.x, b.P.y); ctx.DoStroke();
                    }
                }
                // bright slash line (the actual straight cut)
                if (G.SlashLine != null)
                {
                    var L = G.SlashLine; L.T += Time.unscaledDeltaTime;
                    float k = 1 - L.T / 0.3f;
                    if (k <= 0) G.SlashLine = null;
                    else
                    {
                        var a = new Vector2(cam.X(L.A.X), cam.Y(L.A.Y)); var b = new Vector2(cam.X(L.B.X), cam.Y(L.B.Y));
                        ctx.Stroke = new Color(1, 1, 1, k * 0.35f); ctx.LineWidth = 5 * k + 12 * k; ctx.BeginPath(); ctx.MoveTo(a.x, a.y); ctx.LineTo(b.x, b.y); ctx.DoStroke(); // glow
                        ctx.Stroke = new Color(1, 1, 1, k); ctx.LineWidth = 5 * k + 1; ctx.BeginPath(); ctx.MoveTo(a.x, a.y); ctx.LineTo(b.x, b.y); ctx.DoStroke();
                    }
                }
            }
            boardFx.Render(ctx);
            boardText.Render(text);
            // dim the board while it is not your turn
            if (G != null && G.Active == 'e' && G.Phase != "resolving") { ctx.SetFill(Col.Rgba(40, 0, 0, .12f)); ctx.FillRect(0, 0, bw, bh); }
        }

        // white dots along the cut path, with the knife at the START of the line pointing where it will cut
        void DrawAim(Painter ctx, TextLayer text, Vector2 a, Vector2 b, BoardCam cam, bool enemy, Vector2? dirTo, bool cutting)
        {
            var tgt = dirTo ?? b;
            float dx = b.x - a.x, dy = b.y - a.y, len = M.Hypot(dx, dy);
            float ang = Mathf.Atan2(tgt.y - a.y, tgt.x - a.x), s = Mathf.Max(0.8f, cam.Scale / 34);
            if (len < 4) { BoardArt.DrawKnife(ctx, a.x, a.y, ang, s, enemy); return; }
            float gap = Mathf.Max(9, cam.Scale * 0.26f), r = Mathf.Max(2.6f, cam.Scale * 0.075f);
            int hits = G != null ? board.CountCuts(ToWorld(a), ToWorld(b)) : 0;
            var dot = enemy ? Col.Hex("#ffd0d0") : Color.white;
            for (float d = 0; d <= len; d += gap)
            {
                float k = d / len;
                ctx.SetFill(new Color(0, 0, 0, .25f)); ctx.FillCircle(a.x + dx * k, a.y + dy * k + 1, r + 0.8f); // soft shadow
                ctx.SetFill(dot); ctx.FillCircle(a.x + dx * k, a.y + dy * k, r);
            }
            BoardArt.DrawKnife(ctx, a.x, a.y, ang, s, enemy);
            // how many fruits this cut would slice (shown at the far end of the line)
            if (!enemy && !cutting && hits > 0) text.Draw(hits == 1 ? "1 CUT" : $"{hits} CUTS", b.x, b.y - 14, 13, Color.white, 1, 0, 2.5f);
        }

        // ================================================================== automation hooks (play-mode tests)
        public string Phase => G?.Phase ?? "deck";
        public char ActivePlayer => G?.Active ?? '\0';
        public void DebugStartMatch() => StartMatch();
        public void DebugAutoPlayerCut() { var r = new Ref<CutChoice>(); var it = BotSlicer.ChooseCut(board, G.Pp, G.Pe, G.Round, "normal", r); while (it.MoveNext()) { } if (r.Value != null) DoSlice(r.Value.A, r.Value.B); else { G.TurnIdx = G.Order.Count; NextTurn(); } }
    }
}
