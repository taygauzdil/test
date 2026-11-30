// SLICE ARMY — UI construction and layout (port of index.html + its CSS and the HUD code of js/game.js).
// Units are "CSS pixels": the canvas scale factor maps the 390-wide iPhone layout onto the real screen.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SliceArmy
{
    public sealed partial class SliceArmyGame
    {
        // layout state (CSS px)
        Canvas canvas; CanvasScaler scaler; RectTransform rootRt, appRt, deckRt, gameRt;
        float appW = 390, appH = 844, safeTop, safeBot; bool framed;
        float arenaW, arenaH, curArenaH = -1, bw = 1, bh = 1, enemyBarsBottom = 80;
        bool battleMode, hintOn; float hintT;
        PainterGraphic bgGraphic, frameGraphic;

        // game screen nodes
        RectTransform arenaRt, barsRt, boardRt, hudRt, eBarsRt;
        PainterGraphic arenaGraphic, boardGraphic, hudGraphic;
        TextLayer arenaText, boardTextLayer;
        CanvasGroup boardGroup, barsGroup;
        Text pTag, eTag, pCount, eCount, roundTitle, roundSub, timerText, hintText;
        UIKit.Btn quitBtn, speedBtn;
        readonly Dictionary<string, BarUi> bars = new Dictionary<string, BarUi>();
        sealed class BarUi { public RectTransform Rt; public PainterGraphic G; public Text Name, Cost, Val, Cnt; public float Pulse; public bool Enemy; public string Color, Type; }

        // overlays
        RectTransform bannerRt, coinOv, resultOv, confirmOv;
        Text bannerTitle, bannerSub, coinRes; PainterGraphic bannerBg, coinGraphic;
        float bannerT = -1; string bannerCls; CanvasGroup bannerGroup; float coinT = -1; float coinTarget; char coinFirst;
        sealed class Orb { public RectTransform Rt; public Vector2 From, To; public float T; }
        readonly List<Orb> orbs = new List<Orb>();

        // deck screen nodes
        Text coinsText, powerText, recordText; RectTransform cardsContent, cardsViewport; ScrollRect cardsScroll;
        readonly List<UIKit.Btn> diffBtns = new List<UIKit.Btn>(); UIKit.Btn playBtn;
        RectTransform deckTop, deckBottom;

        static readonly Color Ink = Col.Hex("#fff8ec"), Mute = Col.Hex("#b9acd9"), Gold = Col.Hex("#ffcc2e");

        // ================================================================== build
        void BuildUI()
        {
            var cgo = new GameObject("SliceArmyUI", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100; canvas.pixelPerfect = false;
            scaler = cgo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            cgo.AddComponent<GraphicRaycaster>();
            rootRt = (RectTransform)cgo.transform;

            bgGraphic = UIKit.Paint(rootRt, "Background", (p, w, h) => DrawBackground(p, w, h)); UIKit.Fill(bgGraphic.rectTransform);
            appRt = UIKit.Node(rootRt, "App");
            appRt.gameObject.AddComponent<RectMask2D>();
            var appBg = UIKit.Paint(appRt, "AppBg", (p, w, h) => { p.SetFill(new RadialGrad { cx = w / 2, cy = 0, r = Mathf.Max(w, h) * 0.85f, inner = Col.Hex("#3a2a6e"), outer = Col.Hex("#1b1430") }); p.FillRect(0, 0, w, h); });
            UIKit.Fill(appBg.rectTransform);
            deckRt = UIKit.Node(appRt, "DeckScreen"); UIKit.Fill(deckRt);
            gameRt = UIKit.Node(appRt, "GameScreen"); UIKit.Fill(gameRt);
            BuildDeckScreen();
            BuildGameScreen();
            BuildOverlays();
            frameGraphic = UIKit.Paint(rootRt, "PhoneFrame", (p, w, h) => DrawFrame(p, w, h)); UIKit.Fill(frameGraphic.rectTransform);
        }

        void DrawBackground(Painter p, float w, float h)
        {
            p.SetFill(new RadialGrad { cx = w / 2, cy = h * 0.4f, r = Mathf.Max(w, h) * 0.7f, inner = Col.Hex("#2a2440"), outer = Col.Hex("#07060c") });
            p.FillRect(0, 0, w, h);
        }

        // phone bezel, rounded screen corners, dynamic island and home indicator (desktop / tablet preview)
        void DrawFrame(Painter p, float w, float h)
        {
            if (!framed) return;
            float x = appRt.anchoredPosition.x, y = -appRt.anchoredPosition.y, aw = appW, ah = appH, r = 54;
            // mask the square corners of the app with the bezel colour
            p.SetFill(Col.Hex("#111111"));
            foreach (var (cx, cy, sx, sy) in new[] { (x, y, 1, 1), (x + aw, y, -1, 1), (x + aw, y + ah, -1, -1), (x, y + ah, 1, -1) })
            {
                p.BeginPath(); p.MoveTo(cx, cy);
                for (int i = 0; i <= 10; i++) { float a = Mathf.PI * 0.5f * i / 10; p.LineTo(cx + sx * (r - Mathf.Cos(a) * r), cy + sy * (r - Mathf.Sin(a) * r)); }
                p.ClosePath(); p.DoFill();
            }
            p.Stroke = Col.Hex("#111111"); p.LineWidth = 22; p.RoundRect(x - 5.5f, y - 5.5f, aw + 11, ah + 11, r + 5.5f); p.DoStroke();
            p.Stroke = Col.Hex("#3a3a44"); p.LineWidth = 2; p.RoundRect(x - 12, y - 12, aw + 24, ah + 24, r + 12); p.DoStroke();
            p.SetFill(Color.black); p.RoundRect(x + aw / 2 - 59, y + 11, 118, 34, 17); p.DoFill();
            p.SetFill(new Color(1, 1, 1, .75f)); p.RoundRect(x + aw / 2 - 66, y + ah - 12, 132, 5, 2.5f); p.DoFill();
        }

        // ------------------------------------------------------------------ deck screen
        void BuildDeckScreen()
        {
            deckTop = UIKit.Node(deckRt, "Top");
            var logo = UIKit.Label(deckTop, "Logo", "SLASH ARMY", 38, Col.Hex("#ffd34d"));
            var o = logo.gameObject.AddComponent<Outline>(); o.effectColor = Col.Hex("#6a2a00"); o.effectDistance = new Vector2(2, -2);
            var sh = logo.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .5f); sh.effectDistance = new Vector2(0, -5);
            UIKit.Place(logo.rectTransform, 0, 0, 362, 46); logo.rectTransform.localRotation = Quaternion.Euler(0, 0, 3);
            var tag = UIKit.Label(deckTop, "Tagline", "SLICE · GRIND · SPAWN · CONQUER", 12, Mute, TextAnchor.MiddleCenter, false);
            UIKit.Place(tag.rectTransform, 0, 50, 362, 18);
            var coinPill = UIKit.Paint(deckTop, "CoinPill", (p, w, h) => { p.SetFill(new Color(0, 0, 0, .35f)); p.RoundRect(0, 0, w, h, h / 2); p.DoFill(); UIKit.Coin(p, 20, h / 2, 8); });
            UIKit.Place(coinPill.rectTransform, 0, 74, 110, 32);
            coinsText = UIKit.Label(coinPill.transform, "Coins", "0", 15, Ink, TextAnchor.MiddleLeft); UIKit.Place(coinsText.rectTransform, 34, 0, 76, 32);
            var powerPill = UIKit.Paint(deckTop, "PowerPill", (p, w, h) => { p.SetFill(new Color(0, 0, 0, .35f)); p.RoundRect(0, 0, w, h, h / 2); p.DoFill(); DrawBolt(p, 16, h / 2, 9, Col.Hex("#ffe14d")); });
            UIKit.Place(powerPill.rectTransform, 362 - 190, 74, 190, 32);
            powerText = UIKit.Label(powerPill.transform, "Power", "Deck Power 0", 15, Col.Hex("#9ff0ff"), TextAnchor.MiddleLeft); UIKit.Place(powerText.rectTransform, 30, 0, 160, 32);

            // scrollable cards
            cardsViewport = UIKit.Node(deckRt, "CardsViewport");
            cardsViewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = cardsViewport.gameObject.AddComponent<PainterGraphic>(); vpImg.raycastTarget = true; vpImg.DrawFn = (p, w, h) => { p.SetFill(new Color(0, 0, 0, 0)); p.FillRect(0, 0, w, h); };
            cardsContent = UIKit.Node(cardsViewport, "Content");
            cardsScroll = cardsViewport.gameObject.AddComponent<ScrollRect>();
            cardsScroll.content = cardsContent; cardsScroll.viewport = cardsViewport; cardsScroll.horizontal = false; cardsScroll.vertical = true;
            cardsScroll.movementType = ScrollRect.MovementType.Elastic; cardsScroll.scrollSensitivity = 30;

            deckBottom = UIKit.Node(deckRt, "Bottom");
            string[] diffs = { "easy", "normal", "hard" };
            for (int i = 0; i < 3; i++)
            {
                string d = diffs[i];
                var b = UIKit.Button(deckBottom, "Diff" + d, char.ToUpper(d[0]) + d.Substring(1) + " Bot", 12, "#00000059", "#00000059", "#00000000", "#fff8ec", () => { profile.difficulty = d; SaveProfile(); sfx.Click(); RenderDeck(); }, 14, 0);
                diffBtns.Add(b);
            }
            playBtn = UIKit.Button(deckBottom, "Play", "PLAY", 30, "#5cf09a", "#20b060", "#127040", "#06351b", () => { sfx.Click(); StartMatch(); }, 14, 5);
            recordText = UIKit.Label(deckBottom, "Record", "", 11, Mute, TextAnchor.MiddleCenter, false);
        }

        static void DrawBolt(Painter p, float cx, float cy, float s, Color c)
        {
            p.SetFill(c); p.BeginPath();
            p.MoveTo(cx + s * 0.2f, cy - s); p.LineTo(cx - s * 0.55f, cy + s * 0.15f); p.LineTo(cx - s * 0.05f, cy + s * 0.15f);
            p.LineTo(cx - s * 0.25f, cy + s); p.LineTo(cx + s * 0.55f, cy - s * 0.2f); p.LineTo(cx + s * 0.05f, cy - s * 0.2f); p.ClosePath(); p.DoFill();
        }

        void LayoutDeck()
        {
            float padT = Mathf.Max(10, safeTop), padB = Mathf.Max(12, safeBot), x = 14, w = appW - 28;
            UIKit.Place(deckTop, x, padT + 4, w, 110);
            float recordY = appH - padB - 16, playY = recordY - 8 - 69, diffY = playY - 10 - 32;
            UIKit.Place(deckBottom, x, diffY, w, appH - diffY - padB + 2);
            for (int i = 0; i < diffBtns.Count; i++) UIKit.Place(diffBtns[i].Rt, w / 2 - 150 + i * 102, 0, 96, 30);
            UIKit.Place(playBtn.Rt, 0, playY - diffY, w, 69);
            UIKit.Place(recordText.rectTransform, 0, recordY - diffY, w, 16);
            float cy = padT + 4 + 114;
            UIKit.Place(cardsViewport, x, cy, w, diffY - 8 - cy);
            cardsContent.anchorMin = new Vector2(0, 1); cardsContent.anchorMax = new Vector2(1, 1); cardsContent.pivot = new Vector2(0, 1);
        }

        const float CardH = 336;

        void RenderDeck()
        {
            coinsText.text = profile.coins.ToString();
            powerText.text = "Deck Power " + Units.DeckPower(profile.DeckMap(), profile.LevelMap());
            recordText.text = $"Record: {profile.wins}W – {profile.losses}L";
            for (int i = cardsContent.childCount - 1; i >= 0; i--) Destroy(cardsContent.GetChild(i).gameObject);
            float maxHp = 0, maxDps = 0, maxSpd = 0, maxRng = 0;
            foreach (var id in Config.Units.Keys) { var s = Units.Stats(id, Config.Progression.MaxLevel); maxHp = Mathf.Max(maxHp, s.Hp); maxDps = Mathf.Max(maxDps, s.Dmg / s.AtkInterval); maxSpd = Mathf.Max(maxSpd, s.MoveSpeed); maxRng = Mathf.Max(maxRng, s.Range); }
            float w = appW - 28, cw = (w - 10) / 2;
            for (int ci = 0; ci < Config.ColorOrder.Length; ci++)
            {
                string color = Config.ColorOrder[ci];
                string id = profile.Deck(color); int lv = profile.Level(id);
                var st = Units.Stats(id, lv); var nx = lv < Config.Progression.MaxLevel ? Units.Stats(id, lv + 1) : null;
                var col = Config.Colors[color]; int cost = Units.UpgradeCost(id, lv);
                Color cc = Col.Hex(col.Hex);
                var card = UIKit.Node(cardsContent, "Card_" + color);
                UIKit.Place(card, (ci % 2) * (cw + 10), (ci / 2) * (CardH + 10), cw, CardH);
                var stats = new[]
                {
                    ("HP", st.Hp, maxHp, nx != null && M.JsRound(nx.Hp) != M.JsRound(st.Hp), M.JsRound(st.Hp).ToString()),
                    ("DPS", st.Dmg / st.AtkInterval, maxDps, nx != null && M.JsRound(nx.Dmg / nx.AtkInterval) != M.JsRound(st.Dmg / st.AtkInterval), M.JsRound(st.Dmg / st.AtkInterval).ToString()),
                    ("DMG", st.Dmg, 120f, nx != null && M.JsRound(nx.Dmg) != M.JsRound(st.Dmg), M.JsRound(st.Dmg).ToString()),
                    ("SPD", st.MoveSpeed, maxSpd, false, st.MoveSpeed.ToString("0.0")),
                    ("RNG", st.Range, maxRng, false, st.Range.ToString("0.0")),
                };
                var bg = UIKit.Paint(card, "Bg", (p, ww, hh) =>
                {
                    UIKit.RoundPanel(p, 0, 0, ww, hh - 5, 16, UIKit.VGrad(p, 0, hh, Col.Hex("#3f3170"), Col.Hex("#33275a")), cc, 3, new Color(0, 0, 0, .35f), 5);
                    p.SetFill(cc); p.RoundRect(-2, -2, 58, 18, 8); p.DoFill(); // slot tag
                    p.SetFill(new Color(0, 0, 0, .35f)); p.RoundRect(ww - 62, 6, 54, 15, 7); p.DoFill(); // rarity tag
                    for (int i = 0; i < stats.Length; i++) // stat bars
                    {
                        float y = 150 + i * 15;
                        p.SetFill(new Color(0, 0, 0, .4f)); p.RoundRect(38, y + 3, ww - 96, 6, 3); p.DoFill();
                        p.SetFill(p.LinGrad(38, 0, ww - 58, 0).Add(0, "#77ccff").Add(1, "#9ff0ff")); p.RoundRect(38, y + 3, Mathf.Max(6, (ww - 96) * Mathf.Min(1, stats[i].Item2 / stats[i].Item3)), 6, 3); p.DoFill();
                    }
                    UIKit.Diamond(p, ww / 2 - 52, 236, 5, cc);
                });
                UIKit.Fill(bg.rectTransform); bg.raycastTarget = false;
                var slot = UIKit.Label(card, "Slot", col.Name, 10, Col.Hex("#1b1430")); UIKit.Place(slot.rectTransform, -2, -2, 58, 18);
                var rar = UIKit.Label(card, "Rarity", st.Rarity.ToUpper(), 9, Col.Hex(Config.Progression.RarityColors[st.Rarity])); UIKit.Place(rar.rectTransform, cw - 62, 6, 54, 15);
                var portrait = UIKit.Paint(card, "Portrait", (p, ww, hh) => UIKit.Portrait(p, id, 'p', 84, 1));
                UIKit.Place(portrait.rectTransform, cw / 2 - 42, 16, 84, 84);
                var nm = UIKit.Label(card, "Name", st.Name, 16, Ink); UIKit.Place(nm.rectTransform, 0, 100, cw, 20);
                var lvl = UIKit.Label(card, "Level", $"LEVEL {lv}{(lv >= Config.Progression.MaxLevel ? " (MAX)" : "")}", 11, Gold); UIKit.Place(lvl.rectTransform, 0, 119, cw, 14);
                var role = UIKit.Label(card, "Role", st.Def.Role, 10, Mute, TextAnchor.MiddleCenter, false); UIKit.Place(role.rectTransform, 0, 132, cw, 14);
                for (int i = 0; i < stats.Length; i++)
                {
                    float y = 150 + i * 15;
                    var lab = UIKit.Label(card, "Stat" + i, stats[i].Item1, 10.5f, Mute, TextAnchor.MiddleLeft); UIKit.Place(lab.rectTransform, 8, y - 2, 30, 14);
                    var val = UIKit.Label(card, "Val" + i, stats[i].Item5 + (stats[i].Item4 ? " <color=#3ddc84>▲</color>" : ""), 10.5f, Ink, TextAnchor.MiddleRight, false); UIKit.Place(val.rectTransform, cw - 60, y - 2, 52, 14);
                }
                var spawn = UIKit.Label(card, "Spawn", $"Spawn: {st.SpawnCost} {col.Name}", 11, Ink); UIKit.Place(spawn.rectTransform, 10, 229, cw - 20, 15);
                var sp = UIKit.Label(card, "Special", st.Def.Special, 9.5f, Col.Hex("#d9cff5"), TextAnchor.UpperCenter, false); UIKit.Place(sp.rectTransform, 8, 248, cw - 16, 38);
                string upId = id; int upLv = lv, upCost = cost;
                var btn = UIKit.Button(card, "Upgrade", cost < 0 ? "MAXED" : $"UPGRADE  {cost}", 13, "#ffe066", "#f5a623", "#a86a00", "#4a2a00", () =>
                {
                    if (upCost < 0 || profile.coins < upCost) return;
                    profile.coins -= upCost; profile.SetLevel(upId, upLv + 1); SaveProfile(); sfx.Upgrade(); RenderDeck();
                }, 12, 4);
                UIKit.Place(btn.Rt, 8, 290, cw - 16, 30);
                UIKit.SetDisabled(btn, cost < 0 || profile.coins < cost);
                var alt = UIKit.Label(card, "Alt", Config.DeckSlots[color].Length > 1 ? "Tap to swap unit" : "More " + col.Name.ToLower() + " units coming soon", 9, Mute, TextAnchor.MiddleCenter, false);
                UIKit.Place(alt.rectTransform, 0, 321, cw, 12);
                if (Config.DeckSlots[color].Length > 1)
                {
                    var relay = bg.gameObject.AddComponent<ClickRelay>(); bg.raycastTarget = true;
                    string swapColor = color;
                    relay.Click = e => { var l = Config.DeckSlots[swapColor]; profile.SetDeck(swapColor, l[(Array.IndexOf(l, profile.Deck(swapColor)) + 1) % l.Length]); SaveProfile(); RenderDeck(); };
                }
            }
            cardsContent.sizeDelta = new Vector2(0, 2 * (CardH + 10));
            for (int i = 0; i < diffBtns.Count; i++)
            {
                bool on = profile.difficulty == new[] { "easy", "normal", "hard" }[i];
                var b = diffBtns[i];
                b.Bg.DrawFn = (p, ww, hh) => { if (on) UIKit.RoundPanel(p, 0, 0, ww, hh, 14, UIKit.VGrad(p, 0, hh, Col.Hex("#6fb1ff"), Col.Hex("#2f6fe0"))); else { p.SetFill(new Color(0, 0, 0, .35f)); p.RoundRect(0, 0, ww, hh, 14); p.DoFill(); } };
                b.Bg.Redraw();
            }
        }

        // ------------------------------------------------------------------ game screen
        void BuildGameScreen()
        {
            arenaRt = UIKit.Node(gameRt, "ArenaWrap");
            arenaRt.gameObject.AddComponent<RectMask2D>();
            arenaGraphic = UIKit.Paint(arenaRt, "Arena", (p, w, h) => { arenaText.Begin(); arena.Render(p, arenaText); arenaText.End(); }, false); arenaGraphic.Live = true; UIKit.Fill(arenaGraphic.rectTransform);
            arenaText = new TextLayer(arenaRt, "ArenaText");
            hudRt = UIKit.Node(arenaRt, "Hud"); UIKit.Fill(hudRt);
            hudGraphic = UIKit.Paint(hudRt, "HudGfx", (p, w, h) => DrawHud(p, w, h)); hudGraphic.Live = true; UIKit.Fill(hudGraphic.rectTransform);
            pTag = UIKit.Label(hudRt, "You", "YOU", 13, Col.Hex("#bfe0ff"), TextAnchor.MiddleLeft, true, 1.2f);
            eTag = UIKit.Label(hudRt, "Enemy", "ENEMY", 13, Col.Hex("#ffc7c4"), TextAnchor.MiddleRight, true, 1.2f);
            pCount = UIKit.Label(hudRt, "PCount", "0", 12, Ink, TextAnchor.MiddleLeft);
            eCount = UIKit.Label(hudRt, "ECount", "0", 12, Ink, TextAnchor.MiddleLeft);
            roundTitle = UIKit.Label(hudRt, "RoundTitle", "ROUND 1", 14, Ink);
            roundSub = UIKit.Label(hudRt, "RoundSub", "PREPARATION", 9, Mute);
            eBarsRt = UIKit.Node(arenaRt, "EnemyBars");
            timerText = UIKit.Label(arenaRt, "Timer", "0s", 11, Ink);
            speedBtn = UIKit.Button(arenaRt, "Speed", "SPEED x1", 12, "#00000080", "#00000080", "#00000000", "#fff8ec", () => { if (G == null) return; G.Speed = G.Speed == 1 ? 2 : G.Speed == 2 ? 3 : 1; speedBtn.Label.text = $"SPEED x{G.Speed}"; }, 12, 0);

            barsRt = UIKit.Node(gameRt, "Bars");
            barsGroup = barsRt.gameObject.AddComponent<CanvasGroup>();
            var barsBg = UIKit.Paint(barsRt, "BarsBg", (p, w, h) => { p.SetFill(UIKit.VGrad(p, 0, h, Col.Hex("#251b44"), Col.Hex("#1b1430"))); p.FillRect(0, 0, w, h); p.SetFill(Col.Hex("#0a0714")); p.FillRect(0, h - 2, w, 2); p.FillRect(0, 0, w, 3); });
            UIKit.Fill(barsBg.rectTransform);

            boardRt = UIKit.Node(gameRt, "BoardWrap");
            boardRt.gameObject.AddComponent<RectMask2D>();
            boardGroup = boardRt.gameObject.AddComponent<CanvasGroup>();
            boardGraphic = UIKit.Paint(boardRt, "Board", (p, w, h) => { boardTextLayer.Begin(); RenderBoardView(p, boardTextLayer); boardTextLayer.End(); }, true); boardGraphic.Live = true; UIKit.Fill(boardGraphic.rectTransform);
            boardTextLayer = new TextLayer(boardRt, "BoardText");
            var relay = boardGraphic.gameObject.AddComponent<PointerRelay>();
            relay.Down = OnBoardDown; relay.Drag = OnBoardDrag; relay.Up = OnBoardUp;
            hintText = UIKit.Label(boardRt, "Hint", "SWIPE TO SLASH!", 18, Color.white, TextAnchor.MiddleCenter, true, 2);
            quitBtn = UIKit.Button(boardRt, "Quit", "X  QUIT", 11, "#00000073", "#00000073", "#00000000", "#fff8ec", () => { if (G != null) confirmOv.gameObject.SetActive(true); }, 10, 0);
        }


        void BuildBars()
        {
            foreach (var b in bars.Values) Destroy(b.Rt.gameObject);
            bars.Clear();
            foreach (var c in Config.ColorOrder)
            {
                bars[c] = MakeBar(barsRt, c, G.Pp.Deck[c], false);
                bars["e-" + c] = MakeBar(eBarsRt, c, G.Pe.Deck[c], true);
            }
        }

        BarUi MakeBar(RectTransform parent, string color, string type, bool enemy)
        {
            var b = new BarUi { Enemy = enemy, Color = color, Type = type };
            var col = Config.Colors[color]; Color cc = Col.Hex(col.Hex), cl = Col.Hex(col.Light);
            b.Rt = UIKit.Node(parent, (enemy ? "E_" : "P_") + color);
            b.G = UIKit.Paint(b.Rt, "Gfx", (p, w, h) =>
            {
                if (G == null) return;
                var pl = enemy ? G.Pe : G.Pp; float frac = Mathf.Min(1, pl.Bars[color] / pl.Costs[color]);
                if (enemy) UIKit.RoundPanel(p, 0, 0, w, h, 9, UIKit.VGrad(p, 0, h, Col.Rgba(120, 20, 30, .78f), Col.Rgba(60, 8, 16, .82f)), cc, 2);
                else UIKit.RoundPanel(p, 0, 0, w, h, 11, UIKit.Solid(p, new Color(0, 0, 0, .4f)), cc, 2);
                float ty = enemy ? h - 8 : h - 21, th = enemy ? 4 : 9, tx = enemy ? 5 : 6;
                p.SetFill(new Color(1, 1, 1, enemy ? .14f : .12f)); p.RoundRect(tx, ty, w - tx * 2, th, th / 2); p.DoFill();
                if (frac > 0) { p.SetFill(UIKit.VGrad(p, ty, ty + th, cl, cc)); p.RoundRect(tx, ty, Mathf.Max(th, (w - tx * 2) * frac), th, th / 2); p.DoFill(); }
                float icon = enemy ? 22 : 28;
                p.Save(); p.Translate(enemy ? 4 : 5, enemy ? 2 : 3); UIKit.Portrait(p, type, enemy ? 'e' : 'p', icon, 1.05f); p.Restore();
                if (!enemy) UIKit.Diamond(p, 42, 22, 3.5f, cc);
                // count badge
                p.SetFill(new Color(0, 0, 0, .75f)); p.RoundRect(enemy ? 16 : 20, enemy ? 15 : 22, enemy ? 16 : 20, enemy ? 12 : 13, 5); p.DoFill();
            });
            UIKit.Fill(b.G.rectTransform);
            if (enemy)
            {
                b.Name = UIKit.Label(b.Rt, "Name", Config.Units[type].Name, 8.5f, Col.Hex("#ffd9d6"), TextAnchor.MiddleLeft);
                b.Val = UIKit.Label(b.Rt, "Val", "0/0", 10, Col.Hex("#ffe6e6"), TextAnchor.MiddleRight);
                b.Cnt = UIKit.Label(b.Rt, "Cnt", "x0", 9, Ink);
            }
            else
            {
                b.Name = UIKit.Label(b.Rt, "Name", Config.Units[type].Name, 9.5f, Ink, TextAnchor.MiddleLeft);
                b.Cost = UIKit.Label(b.Rt, "Cost", (enemy ? G.Pe : G.Pp).Costs[color].ToString(), 9, Mute, TextAnchor.MiddleLeft);
                b.Val = UIKit.Label(b.Rt, "Val", "0/0", 9, Col.Hex("#e8e0ff"));
                b.Cnt = UIKit.Label(b.Rt, "Cnt", "x0", 10, Ink);
            }
            return b;
        }

        void LayoutBars(float stripH)
        {
            float gap = 4, padX = 5, w = (appW - padX * 2 - gap * 3) / 4;
            float ew = (appW - 12 - 12) / 4;
            int i = 0;
            foreach (var c in Config.ColorOrder)
            {
                if (bars.TryGetValue(c, out var b))
                {
                    UIKit.PlaceCentered(b.Rt, padX + i * (w + gap), 4, w, stripH - 8);
                    UIKit.Place(b.Name.rectTransform, 38, 6, w - 40, 13); UIKit.Place(b.Cost.rectTransform, 46, 16, w - 48, 12);
                    UIKit.Place(b.Val.rectTransform, 0, stripH - 8 - 12, w, 11); UIKit.Place(b.Cnt.rectTransform, 20, 22, 20, 13);
                }
                if (bars.TryGetValue("e-" + c, out var e))
                {
                    UIKit.PlaceCentered(e.Rt, i * (ew + 4), 0, ew, 30);
                    UIKit.Place(e.Name.rectTransform, 29, 2, ew - 64, 16); UIKit.Place(e.Val.rectTransform, ew - 40, 2, 36, 16); UIKit.Place(e.Cnt.rectTransform, 16, 15, 16, 12);
                }
                i++;
            }
        }

        void Pulse(char who, string color) { if (bars.TryGetValue(who == 'p' ? color : "e-" + color, out var b)) b.Pulse = 0.5f; }

        // round box, win dots, slice diamonds, count pills (vector parts of the HUD)
        void DrawHud(Painter p, float w, float h)
        {
            if (G == null) return;
            float top = Mathf.Max(6, safeTop);
            // count pills
            p.SetFill(new Color(0, 0, 0, .45f)); p.RoundRect(44, top + 1, 44, 18, 9); p.DoFill(); UIKit.Swords(p, 54, top + 10, 9, Ink);
            p.SetFill(new Color(0, 0, 0, .45f)); p.RoundRect(w - 10 - 56 - 44, top + 1, 44, 18, 9); p.DoFill(); UIKit.Swords(p, w - 10 - 56 - 34, top + 10, 9, Ink);
            // wins
            for (int i = 0; i < 3; i++)
            {
                DrawWin(p, 10 + 7 + i * 16, top + 30, i < G.WinsP, UnitArt.P.Main);
                DrawWin(p, w - 10 - 7 - (2 - i) * 16, top + 30, i < G.WinsE, UnitArt.E.Main);
            }
            // slice diamonds
            if (G.Order.Count > 0 && !battleMode)
            {
                int usedP = 0, usedE = 0; for (int i = 0; i < Mathf.Min(G.TurnIdx, G.Order.Count); i++) if (G.Order[i] == 'p') usedP++; else usedE++;
                for (int i = 0; i < Config.SlicesPerPlayer; i++)
                {
                    UIKit.Diamond(p, 10 + 6 + i * 14, top + 46, 5.5f, Col.Hex("#7ab8ff"), i >= usedP);
                    UIKit.Diamond(p, w - 10 - 6 - (Config.SlicesPerPlayer - 1 - i) * 14, top + 46, 5.5f, Col.Hex("#ff8080"), i >= usedE);
                }
            }
            // round box
            float rw = 124, rx = w / 2 - rw / 2;
            var tl = TurnLabelNow();
            Color border = tl.HasValue ? (tl.Value.cls == 'p' ? UnitArt.P.Main : UnitArt.E.Main) : new Color(1, 1, 1, .2f);
            if (tl.HasValue) { p.SetFill(Col.A(border, .35f)); p.RoundRect(rx - 4, top - 4, rw + 8, 48, 15); p.DoFill(); }
            UIKit.RoundPanel(p, rx, top, rw, 40, 12, UIKit.Solid(p, new Color(0, 0, 0, .5f)), border, 2);
        }
        static void DrawWin(Painter p, float cx, float cy, bool on, Color c)
        {
            p.SetFill(on ? c : new Color(0, 0, 0, .4f)); p.FillCircle(cx, cy, 6.5f);
            p.Stroke = on ? Color.white : new Color(1, 1, 1, .5f); p.LineWidth = 2; p.BeginPath(); p.Arc(cx, cy, 5.5f, 0, Mathf.PI * 2); p.ClosePath(); p.DoStroke();
        }

        (char cls, string text)? TurnLabelNow()
        {
            if (G == null || !G.TurnLabel.HasValue) return null;
            var ph = G.Phase;
            return ph == "slicing" || ph == "botThink" || ph == "botSwipe" || ph == "knife" || ph == "resolving" || ph == "handoff" ? G.TurnLabel : null;
        }

        void UpdateHud()
        {
            if (G == null) return;
            foreach (var c in Config.ColorOrder)
            {
                if (bars.TryGetValue(c, out var b)) { b.Val.text = $"{Mathf.FloorToInt(G.Pp.Bars[c])}/{G.Pp.Costs[c]}"; b.Cnt.text = "x" + G.Pp.Counts[c]; b.G.Redraw(); }
                if (bars.TryGetValue("e-" + c, out var e)) { e.Val.text = $"{Mathf.FloorToInt(G.Pe.Bars[c])}/{G.Pe.Costs[c]}"; e.Cnt.text = "x" + G.Pe.Counts[c]; e.G.Redraw(); }
            }
            string Alive(char t) { if (G.Battle == null) return ""; int n = 0; foreach (var u in G.Battle.Units) if (u.Team == t && u.Alive) n++; return n + "/"; }
            pCount.text = Alive('p') + G.Pp.Roster.Count; eCount.text = Alive('e') + G.Pe.Roster.Count;
            string ph = G.Phase == "battle" || G.Phase == "battleIntro" ? "BATTLE" : G.Phase == "roundEnd" ? "RESULT" : "PREPARATION";
            var tl = TurnLabelNow();
            roundTitle.text = $"ROUND {G.Round + 1}";
            roundSub.text = tl.HasValue ? tl.Value.text : ph;
            roundSub.color = tl.HasValue ? (tl.Value.cls == 'p' ? Col.Hex("#bfe0ff") : Col.Hex("#ffc7c4")) : Mute;
        }

        void UpdateTurnUi(bool resolving = false)
        {
            if (G == null) return;
            int usedP = 0, usedE = 0; for (int i = 0; i < Mathf.Min(G.TurnIdx, G.Order.Count); i++) if (G.Order[i] == 'p') usedP++; else usedE++;
            char a = G.Active;
            if (a == '\0') G.TurnLabel = null;
            else G.TurnLabel = (a, resolving ? (a == 'p' ? "GRINDING…" : "ENEMY GRINDING…") : a == 'p' ? $"YOUR SLASH {usedP + 1}/{Config.SlicesPerPlayer}" : $"ENEMY SLASH {usedE + 1}/{Config.SlicesPerPlayer}");
            UpdateHud();
        }

        float hudT;
        void UpdateHudLive(float dt)
        {
            hudT -= dt; if (hudT <= 0 && G != null && G.Phase == "battle") { hudT = 0.15f; UpdateHud(); }
            if (G != null && G.Battle != null) timerText.text = $"{Mathf.FloorToInt(G.Battle.T)}s / {Config.Arena.MaxBattleDuration}s";
            timerText.gameObject.SetActive(battleMode && G != null && G.Battle != null);
            speedBtn.Rt.gameObject.SetActive(battleMode);
            foreach (var b in bars.Values)
            {
                if (b.Pulse > 0) { b.Pulse = Mathf.Max(0, b.Pulse - dt); float k = 1 - b.Pulse / 0.5f; float s = k < 0.3f ? 1 + 0.12f * (k / 0.3f) : 1 + 0.12f * (1 - (k - 0.3f) / 0.7f); b.Rt.localScale = new Vector3(s, s, 1); }
                else if (b.Rt.localScale.x != 1) b.Rt.localScale = Vector3.one;
            }
            hintT += dt;
            hintText.gameObject.SetActive(hintOn);
            if (hintOn) { var c = hintText.color; c.a = Mathf.Min(0.9f, c.a + dt * 2.5f); hintText.color = c; hintText.rectTransform.anchoredPosition = new Vector2(0, -(bh * 0.42f) + Mathf.Sin(hintT * Mathf.PI * 2 / 1.2f) * 3); }
            else { var c = hintText.color; c.a = 0; hintText.color = c; }
            // fly-to-bar orbs
            for (int i = orbs.Count - 1; i >= 0; i--)
            {
                var o = orbs[i]; o.T += dt;
                float k = Mathf.Min(1, o.T / 0.55f), e = k < 0.5f ? 2 * k * k : 1 - Mathf.Pow(-2 * k + 2, 2) / 2;
                o.Rt.anchoredPosition = Vector2.Lerp(o.From, o.To, e); float s = 1 - 0.4f * k; o.Rt.localScale = new Vector3(s, s, 1);
                if (k >= 1) { Destroy(o.Rt.gameObject); orbs.RemoveAt(i); }
            }
        }

        void FlyOrb(float sx, float sy, char who, string color)
        {
            if (!bars.TryGetValue(who == 'p' ? color : "e-" + color, out var target)) return;
            var c = Col.Hex(Config.Colors[color].Hex);
            var g = UIKit.Paint(gameRt, "Orb", (p, w, h) => { p.SetFill(Col.A(c, .35f)); p.FillCircle(w / 2, h / 2, 9); p.SetFill(c); p.FillCircle(w / 2, h / 2, 7); p.Stroke = Color.white; p.LineWidth = 2; p.BeginPath(); p.Arc(w / 2, h / 2, 6, 0, Mathf.PI * 2); p.ClosePath(); p.DoStroke(); });
            var rt = g.rectTransform; rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(18, 18);
            var from = new Vector2(sx, -(boardTop + sy));
            var tRt = target.Rt; Vector2 tPos = TopLeftOf(tRt); // bar pivots are centred
            rt.anchoredPosition = from;
            orbs.Add(new Orb { Rt = rt, From = from, To = tPos });
        }
        float boardTop;
        Vector2 TopLeftOf(RectTransform rt)
        {
            // position of rt's top-left corner in gameRt space (CSS px, y negative downwards)
            Vector2 acc = Vector2.zero; var cur = rt;
            while (cur != null && cur != gameRt) { acc += cur.anchoredPosition; cur = cur.parent as RectTransform; }
            return acc;
        }

        // ------------------------------------------------------------------ overlays
        void BuildOverlays()
        {
            // banner
            bannerRt = UIKit.Node(appRt, "Banner");
            bannerGroup = bannerRt.gameObject.AddComponent<CanvasGroup>(); bannerGroup.blocksRaycasts = false; bannerGroup.interactable = false;
            bannerBg = UIKit.Paint(bannerRt, "Bg", (p, w, h) =>
            {
                string a = bannerCls == "blue" ? "#8cc3ff" : bannerCls == "red" ? "#ff9b9b" : "#ffe066";
                string b = bannerCls == "blue" ? "#2f6fe0" : bannerCls == "red" ? "#d42c35" : "#f5a623";
                string s = bannerCls == "blue" ? "#1b4596" : bannerCls == "red" ? "#861b22" : "#a86a00";
                p.SetFill(new Color(0, 0, 0, .35f)); p.RoundRect(-6, 4, w + 12, h + 10, 18); p.DoFill();
                UIKit.RoundPanel(p, 0, 0, w, h - 6, 14, UIKit.VGrad(p, 0, h, Col.Hex(a), Col.Hex(b)), null, 0, Col.Hex(s), 6);
            });
            bannerTitle = UIKit.Label(bannerBg.transform, "T", "", 36, Col.Hex("#4a2a00")); UIKit.Fill(bannerTitle.rectTransform); bannerTitle.rectTransform.offsetMax = new Vector2(0, -6);
            bannerSub = UIKit.Label(bannerRt, "S", "", 15, Color.white, TextAnchor.MiddleCenter, true, 2);
            bannerRt.gameObject.SetActive(false);

            // coin flip
            coinOv = UIKit.Node(appRt, "CoinFlip"); UIKit.Fill(coinOv);
            var dim = UIKit.Paint(coinOv, "Dim", (p, w, h) => { p.SetFill(Col.Rgba(10, 6, 20, .6f)); p.FillRect(0, 0, w, h); }, true); UIKit.Fill(dim.rectTransform);
            var title = UIKit.Label(coinOv, "Title", "COIN FLIP", 22, Ink); title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); title.rectTransform.pivot = new Vector2(0.5f, 0.5f); title.rectTransform.sizeDelta = new Vector2(300, 30); title.rectTransform.anchoredPosition = new Vector2(0, 104);
            coinGraphic = UIKit.Paint(coinOv, "Coin", (p, w, h) => DrawCoin(p, w, h)); coinGraphic.Live = true;
            var crt = coinGraphic.rectTransform; crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f); crt.pivot = new Vector2(0.5f, 0.5f); crt.sizeDelta = new Vector2(150, 150); crt.anchoredPosition = Vector2.zero;
            coinRes = UIKit.Label(coinOv, "Res", "", 20, Ink); coinRes.rectTransform.anchorMin = coinRes.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); coinRes.rectTransform.pivot = new Vector2(0.5f, 0.5f); coinRes.rectTransform.sizeDelta = new Vector2(340, 30); coinRes.rectTransform.anchoredPosition = new Vector2(0, -102);
            coinOv.gameObject.SetActive(false);

            resultOv = UIKit.Node(appRt, "Result"); UIKit.Fill(resultOv); resultOv.gameObject.SetActive(false);
            confirmOv = UIKit.Node(appRt, "Confirm"); UIKit.Fill(confirmOv);
            var cdim = UIKit.Paint(confirmOv, "Dim", (p, w, h) => { p.SetFill(Col.Rgba(10, 6, 20, .7f)); p.FillRect(0, 0, w, h); }, true); UIKit.Fill(cdim.rectTransform);
            var box = UIKit.Paint(confirmOv, "Box", (p, w, h) => UIKit.RoundPanel(p, 0, 0, w, h, 20, UIKit.VGrad(p, 0, h, Col.Hex("#3f3170"), Col.Hex("#33275a")), new Color(1, 1, 1, .2f), 3));
            var brt = box.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f); brt.pivot = new Vector2(0.5f, 0.5f); brt.sizeDelta = new Vector2(280, 150);
            var q = UIKit.Label(box.transform, "Q", "Quit this match?", 20, Ink); UIKit.Place(q.rectTransform, 0, 18, 280, 30);
            var yes = UIKit.Button(box.transform, "Yes", "QUIT", 16, "#ff7a7e", "#d9373d", "#8f2226", "#ffffff", () => { confirmOv.gameObject.SetActive(false); G = null; coinOv.gameObject.SetActive(false); bannerRt.gameObject.SetActive(false); RenderDeck(); Show("deck"); });
            UIKit.Place(yes.Rt, 20, 82, 112, 46);
            var no = UIKit.Button(box.transform, "No", "KEEP PLAYING", 13, "#6fb1ff", "#2f6fe0", "#1b4596", "#ffffff", () => confirmOv.gameObject.SetActive(false));
            UIKit.Place(no.Rt, 148, 82, 112, 46);
            confirmOv.gameObject.SetActive(false);
        }

        void Banner(string text, string sub, string cls)
        {
            bannerCls = cls; bannerTitle.text = text; bannerSub.text = sub ?? "";
            bannerTitle.color = cls == null ? Col.Hex("#4a2a00") : Color.white;
            bannerT = 0; bannerRt.gameObject.SetActive(true); bannerBg.Redraw();
        }

        void CoinFlip(Action<char> cb)
        {
            coinFirst = Rng.Value < 0.5f ? 'p' : 'e';
            coinOv.gameObject.SetActive(true); coinRes.text = ""; coinT = 0; coinTarget = 1800 + (coinFirst == 'e' ? 180 : 0);
            sfx.Whoosh();
            After(2.1f, () => { coinRes.text = coinFirst == 'p' ? "YOU SLASH FIRST!" : "ENEMY SLASHES FIRST!"; coinRes.color = coinFirst == 'p' ? Col.Hex("#7ab8ff") : Col.Hex("#ff8080"); sfx.Coin(); });
            After(3.2f, () => { coinOv.gameObject.SetActive(false); coinT = -1; cb(coinFirst); });
        }

        void DrawCoin(Painter p, float w, float h)
        {
            if (coinT < 0) return;
            // CSS transition: rotateY over 2 s with cubic-bezier(.2,.7,.25,1) ≈ ease-out
            float k = Mathf.Min(1, coinT / 2f), e = 1 - Mathf.Pow(1 - k, 3);
            float deg = coinTarget * e, c = Mathf.Cos(deg * Mathf.Deg2Rad);
            bool front = c >= 0; float sx = Mathf.Max(0.04f, Mathf.Abs(c));
            float r = 65;
            p.Save(); p.Translate(w / 2, h / 2); p.Scale(sx, 1);
            p.SetFill(new Color(0, 0, 0, .35f)); p.FillCircle(0, 8, r);
            p.SetFill(new RadialGrad { cx = -r * 0.3f, cy = -r * 0.4f, r = r * 1.5f, inner = Col.Hex(front ? "#a8d0ff" : "#ffb3b3"), outer = Col.Hex(front ? "#1b4596" : "#861b22") });
            p.FillCircle(0, 0, r);
            p.Stroke = new Color(1, 1, 1, .65f); p.LineWidth = 6; p.BeginPath(); p.Arc(0, 0, r - 3, 0, Mathf.PI * 2); p.ClosePath(); p.DoStroke();
            p.Restore();
            coinFace = front ? "YOU" : "FOE"; coinFaceScale = sx;
        }
        string coinFace = "YOU"; float coinFaceScale = 1; Text coinFaceText;

        void ShowResult(bool won, int coins)
        {
            for (int i = resultOv.childCount - 1; i >= 0; i--) Destroy(resultOv.GetChild(i).gameObject);
            var dim = UIKit.Paint(resultOv, "Dim", (p, w, h) => { p.SetFill(Col.Rgba(10, 6, 20, .6f)); p.FillRect(0, 0, w, h); }, true); UIKit.Fill(dim.rectTransform);
            float bwid = Mathf.Min(380, appW * 0.86f), bht = 420;
            var box = UIKit.Paint(resultOv, "Box", (p, w, h) => UIKit.RoundPanel(p, 0, 0, w, h, 22, UIKit.VGrad(p, 0, h, Col.Hex("#3f3170"), Col.Hex("#33275a")), new Color(1, 1, 1, .2f), 3));
            var brt = box.rectTransform; brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f); brt.pivot = new Vector2(0.5f, 0.5f); brt.sizeDelta = new Vector2(bwid, bht);
            var t = box.transform;
            var h1 = UIKit.Label(t, "Title", won ? "VICTORY!" : "DEFEAT!", 44, won ? Col.Hex("#ffe066") : Col.Hex("#ff8a8a"));
            var ol = h1.gameObject.AddComponent<Outline>(); ol.effectColor = won ? Col.Hex("#a86a00") : Col.Hex("#861b22"); ol.effectDistance = new Vector2(0, -4);
            UIKit.Place(h1.rectTransform, 0, 16, bwid, 52);
            var score = UIKit.Label(t, "Score", $"<color=#7ab8ff>{G.WinsP}</color> – <color=#ff8080>{G.WinsE}</color>", 30, Ink); UIKit.Place(score.rectTransform, 0, 70, bwid, 40);
            string ByType(PlayerState pl) { var parts = new List<string>(); foreach (var c in Config.ColorOrder) parts.Add(pl.Counts[c].ToString()); return string.Join(" / ", parts); }
            var rows = new[] { ("", "<color=#7ab8ff>YOU</color>", "<color=#ff8080>ENEMY</color>"), ("Units generated", G.Pp.TotalUnits.ToString(), G.Pe.TotalUnits.ToString()), ("Kn / Ar / As / Gi", ByType(G.Pp), ByType(G.Pe)), ("Material collected", M.JsRound(G.Pp.TotalMaterial).ToString(), M.JsRound(G.Pe.TotalMaterial).ToString()) };
            var lines = UIKit.Paint(t, "Lines", (p, w, h) => { p.SetFill(new Color(1, 1, 1, .08f)); for (int i = 1; i < 4; i++) p.FillRect(18, 22 + i * 26, w - 36, 1); });
            UIKit.Place(lines.rectTransform, 0, 112, bwid, 110);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 116 + i * 26; float fs = i == 0 ? 11 : 13;
                var a = UIKit.Label(t, "R" + i + "a", rows[i].Item1, fs, Ink, TextAnchor.MiddleLeft, false); UIKit.Place(a.rectTransform, 22, y, bwid * 0.45f, 22);
                var b = UIKit.Label(t, "R" + i + "b", rows[i].Item2, fs, Ink, TextAnchor.MiddleRight); UIKit.Place(b.rectTransform, bwid * 0.45f, y, bwid * 0.24f, 22);
                var c = UIKit.Label(t, "R" + i + "c", rows[i].Item3, fs, Ink, TextAnchor.MiddleRight); UIKit.Place(c.rectTransform, bwid * 0.69f, y, bwid * 0.26f, 22);
            }
            var coinRow = UIKit.Paint(t, "CoinIcon", (p, w, h) => UIKit.Coin(p, h / 2, h / 2, 11));
            UIKit.Place(coinRow.rectTransform, bwid / 2 - 80, 232, 24, 24);
            var ct = UIKit.Label(t, "Coins", $"+{coins} coins", 22, Gold, TextAnchor.MiddleLeft); UIKit.Place(ct.rectTransform, bwid / 2 - 50, 230, 180, 28);
            var again = UIKit.Button(t, "Again", "PLAY AGAIN", 18, "#5cf09a", "#20b060", "#127040", "#06351b", () => { sfx.Click(); StartMatch(); }, 14, 5);
            UIKit.Place(again.Rt, 18, 274, bwid - 36, 54);
            var back = UIKit.Button(t, "Back", "BACK TO DECK", 18, "#6fb1ff", "#2f6fe0", "#1b4596", "#ffffff", () => { sfx.Click(); G = null; resultOv.gameObject.SetActive(false); RenderDeck(); Show("deck"); }, 14, 4);
            UIKit.Place(back.Rt, 18, 340, bwid - 36, 54);
            resultOv.gameObject.SetActive(true);
            resultPop = 0;
        }
        float resultPop = 1;

        void AnimateOverlays(float dt)
        {
            if (bannerT >= 0)
            {
                bannerT += dt; float k = bannerT / 1.6f;
                // keyframes bannerIn: 0% scale 2.2 / 12% .92 / 20% 1.04 / 26% 1 / 82% 1 / 100% .9 + fade
                float s, a = 1, dy = 0;
                if (k < 0.12f) { s = Mathf.Lerp(2.2f, 0.92f, k / 0.12f); a = k / 0.12f; }
                else if (k < 0.2f) s = Mathf.Lerp(0.92f, 1.04f, (k - 0.12f) / 0.08f);
                else if (k < 0.26f) s = Mathf.Lerp(1.04f, 1f, (k - 0.2f) / 0.06f);
                else if (k < 0.82f) s = 1;
                else { float u = (k - 0.82f) / 0.18f; s = Mathf.Lerp(1, 0.9f, u); a = 1 - u; dy = -20 * u; }
                bannerRt.localScale = new Vector3(s, s, 1);
                bannerGroup.alpha = a;
                bannerRt.anchoredPosition = new Vector2(appW / 2, -(appH * 0.34f) + dy);
                if (bannerT >= 1.7f) { bannerT = -1; bannerRt.gameObject.SetActive(false); }
            }
            if (coinT >= 0)
            {
                coinT += dt;
                if (coinFaceText == null) { coinFaceText = UIKit.Label(coinGraphic.transform, "Face", "YOU", 28, Color.white); UIKit.Fill(coinFaceText.rectTransform); }
                coinFaceText.text = coinFace; coinFaceText.rectTransform.localScale = new Vector3(coinFaceScale, 1, 1);
            }
            if (resultOv.gameObject.activeSelf && resultPop < 1)
            {
                resultPop = Mathf.Min(1, resultPop + dt / 0.5f);
                float k = resultPop, s = k < 1 ? 0.4f + 0.6f * (1 + 2.70158f * Mathf.Pow(k - 1, 3) + 1.70158f * Mathf.Pow(k - 1, 2)) : 1; // back-out pop
                var box = resultOv.Find("Box"); if (box != null) box.localScale = new Vector3(s, s, 1);
            }
        }

        void Show(string id)
        {
            deckRt.gameObject.SetActive(id == "deck");
            gameRt.gameObject.SetActive(id == "game");
        }

        // ================================================================== layout (every frame; cheap)
        Vector2Int lastScreen; Rect lastSafe;

        void Layout(float dt)
        {
            int sw = Screen.width, sh = Screen.height;
            float aspect = sw / (float)Mathf.Max(1, sh);
            framed = aspect > 0.62f; // desktop / tablet / landscape: show the game inside an iPhone frame
            float appWpx, appHpx, k;
            if (framed) { appHpx = Mathf.Min(sh - 24f * sh / 900f, sh); appWpx = appHpx * 390f / 844f; }
            else { appWpx = sw; appHpx = sh; }
            k = appWpx / 390f;
            if (Mathf.Abs(scaler.scaleFactor - k) > 1e-4f) scaler.scaleFactor = k;
            appW = 390; appH = appHpx / k;
            float canvasW = sw / k, canvasH = sh / k;
            UIKit.Place(appRt, (canvasW - appW) / 2, (canvasH - appH) / 2, appW, appH);
            if (framed) { safeTop = 46; safeBot = 18; }
            else { var sa = Screen.safeArea; safeTop = (sh - sa.yMax) / k; safeBot = sa.yMin / k; }
            if (lastScreen.x != sw || lastScreen.y != sh || lastSafe != Screen.safeArea) { lastScreen = new Vector2Int(sw, sh); lastSafe = Screen.safeArea; bgGraphic.Redraw(); frameGraphic.Redraw(); }

            if (deckRt.gameObject.activeSelf) LayoutDeck();
            if (!gameRt.gameObject.activeSelf) return;
            // give the slicing board enough height to fill the screen width; the arena takes the rest (24–36%)
            float barsH = 62;
            float need = appW * (Config.Board.Height + 1.2f) / (Config.Board.Width + 0.24f);
            float prepArena = Mathf.Max(appH * 0.24f, Mathf.Min(appH * 0.36f, appH - barsH - need));
            float target = battleMode ? appH * 0.84f : prepArena;
            if (curArenaH < 0) curArenaH = target;
            curArenaH += (target - curArenaH) * (1 - Mathf.Exp(-dt * 6)); // ~ CSS flex-basis transition .7s
            arenaW = appW; arenaH = curArenaH;
            UIKit.Place(arenaRt, 0, 0, appW, arenaH);
            UIKit.Place(barsRt, 0, arenaH, appW, barsH);
            boardTop = arenaH + barsH;
            bw = appW; bh = Mathf.Max(1, appH - boardTop);
            UIKit.Place(boardRt, 0, boardTop, bw, bh);
            boardGroup.alpha = Mathf.MoveTowards(boardGroup.alpha, battleMode ? 0.25f : 1, dt * 2); boardGroup.interactable = !battleMode;
            barsGroup.alpha = Mathf.MoveTowards(barsGroup.alpha, battleMode ? 0.6f : 1, dt * 2);
            LayoutBars(barsH);
            // HUD
            float top = Mathf.Max(6, safeTop);
            UIKit.Place(pTag.rectTransform, 10, top, 40, 20); UIKit.Place(pCount.rectTransform, 64, top + 1, 30, 18);
            UIKit.Place(eTag.rectTransform, appW - 10 - 56, top, 56, 20); UIKit.Place(eCount.rectTransform, appW - 10 - 56 - 44 + 20, top + 1, 26, 18);
            UIKit.Place(roundTitle.rectTransform, appW / 2 - 62, top + 3, 124, 20); UIKit.Place(roundSub.rectTransform, appW / 2 - 62, top + 21, 124, 14);
            UIKit.Place(eBarsRt, 6, top + 52, appW - 12, 30);
            enemyBarsBottom = top + 52 + 30;
            UIKit.Place(timerText.rectTransform, appW / 2 - 60, arenaH - 24, 120, 18);
            UIKit.Place(speedBtn.Rt, appW - 8 - 84, arenaH - 8 - 26, 84, 26);
            UIKit.Place(hintText.rectTransform, 0, bh * 0.42f, appW, 30);
            UIKit.Place(quitBtn.Rt, 8, bh - 8 - Mathf.Max(0, safeBot) - 24, 70, 24);
            // banner placement (centre anchored)
            bannerRt.pivot = new Vector2(0.5f, 0.5f);
            float tw = Mathf.Max(220, bannerTitle.preferredWidth + 52);
            bannerRt.sizeDelta = new Vector2(tw, 56);
            bannerBg.rectTransform.anchorMin = Vector2.zero; bannerBg.rectTransform.anchorMax = Vector2.one; bannerBg.rectTransform.offsetMin = bannerBg.rectTransform.offsetMax = Vector2.zero;
            bannerBg.rectTransform.localRotation = Quaternion.Euler(0, 0, 2);
            UIKit.Place(bannerSub.rectTransform, tw / 2 - 180, 64, 360, 22);
            if (bannerT < 0) bannerRt.anchoredPosition = new Vector2(appW / 2, -(appH * 0.34f));
        }
    }
}
