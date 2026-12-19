using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TankClash
{
    /// <summary>Battle HUD, start screen and result screen.</summary>
    public class Hud
    {
        static readonly Color Navy = U.C(0x1d2a4a), NavyL = U.C(0x2c3e66), Gold = U.C(0xffc93c), Blue = U.C(0x3d7be0), Red = U.C(0xe0463d), Green = U.C(0x45b649);

        public RectTransform battle, start, over;
        // top bar
        Image hpBlue, hpRed; Text hpBlueT, hpRedT, timerT, turnT, botAirT;
        // bottom
        public RectTransform cardsRow, joyBase, joyKnob, airBtn, zoomBtn, fuelBar;
        Image fuelFill; Text fuelT;
        readonly List<Card> cards = new List<Card>();
        Image[] airSeg = new Image[3]; Image airFace; Text airT;
        Text powerT, banner, hintT;
        float bannerT;
        // floating texts and hp bars
        readonly List<(RectTransform rt, Text tx, Vector3 w, float t)> floats = new List<(RectTransform, Text, Vector3, float)>();
        readonly Dictionary<Tank, (RectTransform rt, Image fill)> bars = new Dictionary<Tank, (RectTransform, Image)>();
        // start screen
        readonly List<(string key, Image bg, Image check)> startUnits = new List<(string, Image, Image)>();
        readonly List<(string key, Image img)> biomeBtns = new List<(string, Image)>();
        Text deckCountT;
        // over
        Text overTitle, overStats; readonly Image[] overStars = new Image[3];

        class Card { public Tank t; public RectTransform rt; public Image bg, hp, frame; public Text name, hpT, x; public CanvasGroup cg; }

        public Hud()
        {
            UI.Init();
            BuildBattle();
            BuildStart();
            BuildOver();
            Combat.OnFloat = Float;
        }

        // ------------------------------------------------------------------ battle
        void BuildBattle()
        {
            battle = UI.Rect(UI.root, "Battle", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var top = new Vector2(.5f, 1);
            // team panels
            var bp = UI.Panel(battle, "you", new Vector2(0, 1), new Vector2(225, -95), new Vector2(390, 120), Navy);
            UI.Label(UI.Rect(bp.transform, "l", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, 26), new Vector2(-30, -60)), "YOU", 34, Color.white, TextAnchor.MiddleLeft);
            var bb = UI.Panel(bp.transform, "bar", new Vector2(.5f, .5f), new Vector2(0, -18), new Vector2(350, 34), U.C(0x0e1528));
            hpBlue = UI.Fill(bb.transform, "fill", Blue, 3);
            hpBlueT = UI.Label(bb.transform, "", 26, Color.white);
            var rp = UI.Panel(battle, "bot", new Vector2(1, 1), new Vector2(-225, -95), new Vector2(390, 120), Navy);
            UI.Label(UI.Rect(rp.transform, "l", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, 26), new Vector2(-30, -60)), "BOT", 34, Color.white, TextAnchor.MiddleRight);
            botAirT = UI.Label(UI.Rect(rp.transform, "air", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, 26), new Vector2(-30, -60)), "", 26, Gold, TextAnchor.MiddleLeft);
            var rb = UI.Panel(rp.transform, "bar", new Vector2(.5f, .5f), new Vector2(0, -18), new Vector2(350, 34), U.C(0x0e1528));
            hpRed = UI.Fill(rb.transform, "fill", Red, 3);
            hpRedT = UI.Label(rb.transform, "", 26, Color.white);
            // timer
            var tm = UI.Panel(battle, "timer", top, new Vector2(0, -95), new Vector2(130, 130), Navy, true);
            UI.Ring(tm.transform, new Vector2(130, 130), Gold);
            timerT = UI.Label(tm.transform, "30", 54, Color.white);
            turnT = UI.Label(UI.Rect(battle, "turn", top, top, new Vector2(.5f, .5f), new Vector2(0, -185), new Vector2(600, 50)), "YOUR TURN", 32, Gold);
            hintT = UI.Label(UI.Rect(battle, "hint", top, top, new Vector2(.5f, .5f), new Vector2(0, -236), new Vector2(900, 44)), "", 34, new Color(1, 1, 1, .85f));

            // cards row
            cardsRow = UI.Rect(battle, "cards", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(760, 200));
            UI.Block(cardsRow);

            // joystick + fuel
            joyBase = UI.Panel(battle, "joy", new Vector2(0, 0), new Vector2(200, 420), new Vector2(250, 250), new Color(0.07f, .1f, .2f, .45f), true).rectTransform;
            UI.Ring(joyBase, new Vector2(250, 250), new Color(1, 1, 1, .5f));
            joyKnob = UI.Panel(joyBase, "knob", new Vector2(.5f, .5f), Vector2.zero, new Vector2(110, 110), new Color(1, 1, 1, .9f), true).rectTransform;
            UI.Block(joyBase);
            var fb = UI.Panel(battle, "fuel", new Vector2(0, 0), new Vector2(200, 580), new Vector2(270, 50), Navy);
            fuelBar = fb.rectTransform;
            var ft = UI.Panel(fb.transform, "track", new Vector2(.5f, .5f), new Vector2(-10, 0), new Vector2(170, 24), U.C(0x0e1528));
            fuelFill = UI.Fill(ft.transform, "fill", Gold, 2);
            UI.Label(UI.Rect(fb.transform, "ic", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(30, 0), new Vector2(50, 40)), "FUEL", 18, U.C(0xff9a3c));
            fuelT = UI.Label(UI.Rect(fb.transform, "pct", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), new Vector2(-30, 0), new Vector2(60, 40)), "100%", 22, Color.white);

            // airstrike
            var ab = UI.Panel(battle, "air", new Vector2(1, 0), new Vector2(-130, 420), new Vector2(150, 150), Navy, true);
            airBtn = ab.rectTransform;
            airFace = UI.Panel(ab.transform, "face", new Vector2(.5f, .5f), Vector2.zero, new Vector2(118, 118), NavyL, true);
            airT = UI.Label(airFace.transform, "AIR\nSTRIKE", 26, Color.white);
            for (int i = 0; i < 3; i++)
            {
                float a = (90 + (i - 1) * 42) * Mathf.Deg2Rad;
                airSeg[i] = UI.Panel(ab.transform, "seg", new Vector2(.5f, .5f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 92, new Vector2(46, 18), U.C(0x0e1528));
                airSeg[i].rectTransform.localRotation = Quaternion.Euler(0, 0, (i - 1) * 42);
            }
            UI.Buttons.Add(new UI.Btn { rt = airBtn, onClick = () => Game.I.OnAirButton(), img = airFace });

            // zoom (overview) button
            var zb = UI.Panel(battle, "zoom", new Vector2(1, 0), new Vector2(-130, 600), new Vector2(110, 110), Navy, true);
            zoomBtn = zb.rectTransform;
            UI.Label(zb.transform, "MAP", 30, Color.white);
            UI.Buttons.Add(new UI.Btn { rt = zoomBtn, onClick = () => Game.I.OnZoomButton() });

            powerT = UI.Label(UI.Rect(battle, "power", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, .5f), new Vector2(0, 300), new Vector2(500, 80)), "", 52, Gold);
            banner = UI.Label(UI.Rect(battle, "banner", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 220), new Vector2(1000, 160)), "", 96, Color.white);
        }

        public void BuildCards(List<Tank> mine)
        {
            foreach (Transform c in cardsRow) Object.Destroy(c.gameObject);
            cards.Clear();
            float w = 170, gap = 18, total = mine.Count * w + (mine.Count - 1) * gap;
            for (int i = 0; i < mine.Count; i++)
            {
                var t = mine[i];
                var rt = UI.Rect(cardsRow, "card", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(-total / 2 + w / 2 + i * (w + gap), 0), new Vector2(w, 196));
                var c = new Card { t = t, rt = rt };
                c.cg = rt.gameObject.AddComponent<CanvasGroup>();
                c.frame = UI.Fill(rt, "frame", Navy);
                c.bg = UI.Fill(rt, "bg", Units.RarityColor(t.def.rarity), 7);
                var portrait = UI.Rect(c.bg.transform, "portrait", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, 16), new Vector2(-10, -50));
                var raw = portrait.gameObject.AddComponent<RawImage>();
                raw.texture = Portraits.Get(t.def.key);
                raw.raycastTarget = false;
                c.name = UI.Label(UI.Rect(rt, "n", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(0, 30)), t.def.name, 24, Color.white);
                var hb = UI.Panel(rt, "hp", new Vector2(.5f, 0), new Vector2(0, 17), new Vector2(w - 30, 16), U.C(0x0e1528));
                c.hp = UI.Fill(hb.transform, "fill", Green, 2);
                c.x = UI.Label(rt, "X", 130, U.C(0xff3b30, .9f));
                c.x.enabled = false;
                cards.Add(c);
                var tank = t;
                UI.Buttons.Add(new UI.Btn { rt = rt, onClick = () => Game.I.OnCard(tank) });
            }
        }

        public void ShowBanner(string s, Color c, float time = 1.4f)
        {
            banner.text = s;
            banner.color = c;
            bannerT = time;
            banner.rectTransform.localScale = Vector3.one * 1.4f;
        }

        public void Float(Vector3 world, string s, Color c)
        {
            var rt = UI.Rect(battle, "float", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(300, 80));
            var tx = UI.Label(rt, s, s == "MISS" ? 40 : 54, c);
            floats.Add((rt, tx, world, 1.2f));
        }

        public void Tick(Game g)
        {
            float dt = Time.unscaledDeltaTime;
            // portrait layout: fit height on wide screens (editor Game view), width on very tall phones
            UI.scaler.matchWidthOrHeight = UnityEngine.Screen.width / (float)Mathf.Max(1, UnityEngine.Screen.height) > 1080f / 1920f ? 1 : 0;
            var cam = g.Cam.cam;
            // team hp
            float hb = 0, hbm = 0, hr = 0, hrm = 0;
            foreach (var t in Tank.All) { if (t.team == 0) { hb += t.hp; hbm += t.def.hp; } else { hr += t.hp; hrm += t.def.hp; } }
            UI.SetBar(hpBlue, hbm > 0 ? hb / hbm : 0); hpBlueT.text = Mathf.CeilToInt(hb) + "";
            UI.SetBar(hpRed, hrm > 0 ? hr / hrm : 0); hpRedT.text = Mathf.CeilToInt(hr) + "";
            timerT.text = Mathf.CeilToInt(Mathf.Max(0, g.timer)).ToString();
            timerT.color = g.timer < 6 && g.playerTurn ? U.C(0xff6b5e) : Color.white;
            turnT.text = g.state == Game.State.Over ? "" : g.playerTurn ? "YOUR TURN" : "ENEMY TURN";
            turnT.color = g.playerTurn ? Gold : U.C(0xff8a80);
            hintT.text = g.Hint;
            botAirT.text = g.streak[1] > 0 ? "AIR " + g.streak[1] + "/3" : "";

            // cards
            foreach (var c in cards)
            {
                bool sel = g.selected == c.t;
                UI.SetBar(c.hp, c.t.hp / c.t.def.hp);
                c.hp.color = c.t.hp / c.t.def.hp < .3f ? U.C(0xff5a4a) : Green;
                c.x.enabled = c.t.dead;
                c.frame.color = sel ? Gold : Navy;
                c.cg.alpha = c.t.dead ? .45f : (!g.playerTurn || (g.turnTank != null && g.turnTank != c.t)) ? .55f : 1;
                var p = c.rt.anchoredPosition;
                p.y = Mathf.Lerp(p.y, sel ? 18 : 0, 1 - Mathf.Exp(-dt * 12));
                c.rt.anchoredPosition = p;
            }

            // controls visibility
            bool aiming = g.aimActive;
            bool showDrive = g.playerTurn && g.selected != null && !aiming && g.state == Game.State.PlayerTurn && !g.airMode;
            joyBase.gameObject.SetActive(showDrive);
            fuelBar.gameObject.SetActive(showDrive);
            cardsRow.gameObject.SetActive(!aiming && !g.airMode);
            if (showDrive)
            {
                float f = g.selected.fuel / g.selected.def.move;
                UI.SetBar(fuelFill, f);
                fuelFill.color = f <= 0 ? U.C(0x777777) : f < .25f ? U.C(0xff5a4a) : Gold;
                fuelT.text = f <= 0 ? "EMPTY" : Mathf.RoundToInt(f * 100) + "%";
                joyKnob.anchoredPosition = g.joyVec * 70;
            }
            airBtn.gameObject.SetActive(g.state == Game.State.PlayerTurn && !aiming);
            for (int i = 0; i < 3; i++) airSeg[i].color = i < g.streak[0] ? Gold : U.C(0x0e1528);
            bool ready = g.streak[0] >= 3;
            airFace.color = g.airMode ? U.C(0xff7a2e) : ready ? Color.Lerp(U.C(0xff9a3c), Gold, Mathf.PingPong(Time.time * 2, 1)) : NavyL;
            zoomBtn.gameObject.SetActive(g.state == Game.State.PlayerTurn && !aiming);
            powerT.text = aiming ? "POWER " + Mathf.RoundToInt(g.aimPower * 100) + "%" : g.airMode ? "DRAW THE STRIKE LINE" : "";

            // banner
            if (bannerT > 0)
            {
                bannerT -= dt;
                banner.rectTransform.localScale = Vector3.Lerp(banner.rectTransform.localScale, Vector3.one, 1 - Mathf.Exp(-dt * 10));
                var c = banner.color; c.a = Mathf.Clamp01(bannerT * 3); banner.color = c;
            }
            else banner.text = "";

            // floating numbers
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.t -= dt;
                if (f.t <= 0) { Object.Destroy(f.rt.gameObject); floats.RemoveAt(i); continue; }
                f.w += Vector3.up * dt * 1.2f;
                floats[i] = f;
                Place(f.rt, cam, f.w);
                var c = f.tx.color; c.a = Mathf.Clamp01(f.t * 2); f.tx.color = c;
            }

            // tank hp bars (only shortly after taking a hit)
            foreach (var t in Tank.All)
            {
                if (!bars.TryGetValue(t, out var b))
                {
                    var bg = UI.Panel(battle, "tbar", new Vector2(.5f, .5f), Vector2.zero, new Vector2(120, 18), U.C(0x0e1528, .85f));
                    var fill = UI.Fill(bg.transform, "f", t.team == 0 ? Blue : Red, 2);
                    b = (bg.rectTransform, fill);
                    bars[t] = b;
                    bg.rectTransform.SetAsFirstSibling();
                }
                bool show = !t.dead && t.hpShowT > 0;
                b.rt.gameObject.SetActive(show);
                if (show) { UI.SetBar(b.fill, t.hp / t.def.hp); Place(b.rt, cam, t.Top); }
            }
        }

        static void Place(RectTransform rt, Camera cam, Vector3 w)
        {
            var sp = cam.WorldToScreenPoint(w);
            if (sp.z < 0) { rt.anchoredPosition = new Vector2(-9999, 0); return; }
            rt.anchoredPosition = UI.ToCanvas(sp);
        }

        public void ClearWorldUI()
        {
            foreach (var b in bars.Values) if (b.rt) Object.Destroy(b.rt.gameObject);
            bars.Clear();
            foreach (var f in floats) if (f.rt) Object.Destroy(f.rt.gameObject);
            floats.Clear();
        }

        // ------------------------------------------------------------------ start screen
        void BuildStart()
        {
            start = UI.Rect(UI.root, "Start", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var bg = UI.Fill(start, "dim", new Color(.05f, .08f, .16f, .78f));
            bg.sprite = null;
            var card = UI.Panel(start, "panel", new Vector2(.5f, .5f), new Vector2(0, 140), new Vector2(1010, 860), U.C(0x1d2a4a, .96f));
            UI.Fill(card.transform, "inner", U.C(0x2c3e66), 10);
            UI.Block(start);
            var title = UI.Label(UI.Rect(start, "title", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, -190), new Vector2(1000, 160)), "TANK CLASH", 130, Gold);
            title.GetComponent<Outline>().effectDistance = new Vector2(5, -6);
            UI.Label(UI.Rect(start, "sub", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(0, -290), new Vector2(1000, 60)), "Pick up to 4 units", 38, Color.white);

            var grid = UI.Rect(start, "grid", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 170), new Vector2(960, 780));
            for (int i = 0; i < Units.Order.Length; i++)
            {
                var key = Units.Order[i];
                var d = Units.All[key];
                int cx = i % 4, cy = i / 4;
                var rt = UI.Rect(grid, key, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-360 + cx * 240, -cy * 260), new Vector2(220, 245));
                var frame = UI.Fill(rt, "frame", Navy);
                var bgc = UI.Fill(rt, "bg", Units.RarityColor(d.rarity), 6);
                var por = UI.Rect(bgc.transform, "p", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, 18), new Vector2(-10, -50));
                var raw = por.gameObject.AddComponent<RawImage>();
                raw.texture = Portraits.Get(key);
                raw.raycastTarget = false;
                UI.Label(UI.Rect(rt, "n", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(0, 40)), d.name, 30, Color.white);
                var chk = UI.Panel(rt, "chk", new Vector2(1, 1), new Vector2(-24, -24), new Vector2(46, 46), Green, true);
                UI.Label(chk.transform, "4", 1, Color.clear);
                startUnits.Add((key, frame, chk));
                UI.Buttons.Add(new UI.Btn { rt = rt, onClick = () => Game.I.ToggleDeck(key) });
            }
            deckCountT = UI.Label(UI.Rect(start, "count", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, .5f), new Vector2(0, 560), new Vector2(800, 50)), "", 34, Color.white);

            string[] bk = { "grass", "snow", "desert" };
            string[] bn = { "GREEN", "SNOW", "DESERT" };
            Color[] bc = { U.C(0x5fae3e), U.C(0x8fb4d8), U.C(0xd6a85a) };
            for (int i = 0; i < 3; i++)
            {
                var k = bk[i];
                var b = UI.Button(start, bn[i], new Vector2(.5f, 0), new Vector2(-300 + i * 300, 440), new Vector2(270, 100), bc[i], () => Game.I.SetBiome(k), 38);
                biomeBtns.Add((k, b.rt.GetComponent<Image>()));
            }
            UI.Button(start, "BATTLE", new Vector2(.5f, 0), new Vector2(0, 230), new Vector2(560, 170), U.C(0xf5a623), () => Game.I.StartMatch(), 80);
        }

        public void RefreshStart(Game g)
        {
            foreach (var u in startUnits)
            {
                bool on = g.deck.Contains(u.key);
                u.check.gameObject.SetActive(on);
                u.bg.color = on ? Gold : Navy;
            }
            foreach (var b in biomeBtns) b.img.color = b.key == g.biomeKey ? Color.white : new Color(0, 0, 0, .35f);
            deckCountT.text = "Deck " + g.deck.Count + "/4   ·   Bot plays the same units";
        }

        // ------------------------------------------------------------------ result
        void BuildOver()
        {
            over = UI.Rect(UI.root, "Over", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var dim = UI.Fill(over, "dim", new Color(.18f, .08f, .32f, .82f));
            dim.sprite = null;
            UI.Block(over);
            var panel = UI.Panel(over, "panel", new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(880, 900), Navy);
            UI.Fill(panel.transform, "inner", U.C(0xf6ecd4), 14);
            overTitle = UI.Label(UI.Rect(over, "title", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 580), new Vector2(1000, 160)), "VICTORY!", 120, Gold);
            for (int i = 0; i < 3; i++)
            {
                var st = UI.Panel(panel.transform, "star", new Vector2(.5f, 1), new Vector2((i - 1) * 170, i == 1 ? -110 : -130), Vector2.one * (i == 1 ? 130 : 105), Gold, true);
                st.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                st.sprite = null;
                overStars[i] = st;
            }
            overStats = UI.Label(UI.Rect(panel.transform, "stats", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -60), new Vector2(760, 560)), "", 40, U.C(0x3a2a1a), TextAnchor.UpperCenter, true, false);
            UI.Button(over, "PLAY AGAIN", new Vector2(.5f, .5f), new Vector2(0, -520), new Vector2(560, 140), U.C(0xf5a623), () => Game.I.StartMatch(), 60);
            UI.Button(over, "MENU", new Vector2(.5f, .5f), new Vector2(0, -680), new Vector2(380, 110), U.C(0x3d7be0), () => Game.I.ToMenu(), 48);
        }

        public void ShowOver(bool win, int stars, string stats)
        {
            overTitle.text = win ? "VICTORY!" : "DEFEAT!";
            overTitle.color = win ? Gold : U.C(0xb9b9c6);
            for (int i = 0; i < 3; i++) overStars[i].color = i < stars ? Gold : U.C(0xc9bfa8);
            overStats.text = stats;
        }

        public void Screen(string which)
        {
            battle.gameObject.SetActive(which == "battle" || which == "over");
            start.gameObject.SetActive(which == "start");
            over.gameObject.SetActive(which == "over");
        }
    }

    /// <summary>Renders each unit model once into a RenderTexture for the cards.</summary>
    public static class Portraits
    {
        static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();
        static Camera cam;

        public static Texture Get(string key)
        {
            if (cache.TryGetValue(key, out var rt)) return rt;
            if (cam == null)
            {
                var cg = new GameObject("PortraitCam");
                cam = cg.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0, 0, 0, 0);
                cam.fieldOfView = 26;
                cam.cullingMask = 1 << 31;
                var lg = new GameObject("PortraitLight");
                lg.transform.SetParent(cg.transform, false);
            }
            rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var d = Units.All[key];
            var m = Tank.Model(d, 0);
            var at = new Vector3(0, -500, 0);
            m.transform.position = at;
            m.transform.rotation = Quaternion.Euler(0, 210, 0);
            U.SetLayerRecursive(m, 31);
            var l = new GameObject("pl").AddComponent<Light>();
            l.type = LightType.Directional;
            l.cullingMask = 1 << 31;
            l.intensity = 1.3f;
            l.transform.rotation = Quaternion.Euler(40, 160, 0);
            float size = Mathf.Max(d.hx, d.hz, d.hy * .8f) * 2.3f + d.mLen * .4f;
            cam.transform.position = at + new Vector3(0, size * .9f, size * 1.9f);
            cam.transform.LookAt(at + Vector3.up * d.hy * .45f);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            Object.Destroy(m);
            Object.Destroy(l.gameObject);
            cache[key] = rt;
            return rt;
        }
    }
}
