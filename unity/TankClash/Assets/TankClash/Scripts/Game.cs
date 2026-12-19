using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    /// <summary>
    /// Entry point and turn flow. Add this component to an empty GameObject in an empty scene
    /// (or use the menu "Tank Clash/Create Scene") and press Play. Everything else is built from code.
    /// </summary>
    public class Game : MonoBehaviour
    {
        public static Game I;
        public enum State { Menu, PlayerTurn, Busy, EnemyTurn, Over }

        [Header("Match")]
        public float turnTime = 30;
        public bool chaseCamera = true;

        public State state = State.Menu;
        public CameraRig Cam;
        public Hud hud;
        public readonly List<string> deck = new List<string> { "heavy", "sniper", "rocket", "mortar" };
        public string biomeKey = "grass";

        public bool playerTurn;
        public float timer;
        public Tank selected, turnTank;
        public bool aimActive, airMode;
        public float aimPower = .6f;
        public Vector2 joyVec;
        public readonly int[] streak = new int[2];
        public string Hint = "";

        int shots, hits;
        Pointers.P joyP, worldP;
        bool worldPan;
        float aimYaw0, edgeAcc;
        Vector3 airA, airB; bool airDrawing;
        LineRenderer airLine;
        readonly List<Transform> dots = new List<Transform>();
        Transform landRing;
        readonly List<Vector3> path = new List<Vector3>();
        Light sun;

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            foreach (var c in U.FindAll<Camera>()) if (c.gameObject.scene == gameObject.scene) c.gameObject.SetActive(false);
            foreach (var l in U.FindAll<Light>()) if (l.type == LightType.Directional) l.gameObject.SetActive(false);

            var cg = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = cg.AddComponent<Camera>();
            cam.nearClipPlane = .3f; cam.farClipPlane = 400;
            cam.fieldOfView = 30;
            cg.AddComponent<AudioListener>();
            Cam = cg.AddComponent<CameraRig>();
            Cam.Init(cam);

            var sg = new GameObject("Sun");
            sun = sg.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .45f;
            sun.intensity = 1.0f;
            sun.color = U.C(0xfff4e0);
            sg.transform.rotation = Quaternion.Euler(58, 150, 0);
            QualitySettings.shadowDistance = 90;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowCascades = 2;

            BuildPreview();
            hud = new Hud();
            Sfx.Prewarm();
            ToMenu();
        }

        Transform previewRoot;
        Transform PreviewRoot => previewRoot != null ? previewRoot : (previewRoot = new GameObject("AimPreview").transform);

        void BuildPreview()
        {
            var mat = U.Fx(new Color(1, 1, 1, .92f));
            var mesh = U.FxMesh(PrimitiveType.Sphere);
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("dot");
                go.transform.SetParent(PreviewRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.localScale = Vector3.one * .16f;
                go.SetActive(false);
                dots.Add(go.transform);
            }
            // landing ring (flat annulus)
            var rg = new GameObject("landing");
            rg.transform.SetParent(PreviewRoot, false);
            var m = new Mesh();
            int seg = 48;
            var v = new Vector3[seg * 2]; var tri = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                v[i * 2] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .86f;
                v[i * 2 + 1] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                int j = (i + 1) % seg;
                tri[i * 6] = i * 2; tri[i * 6 + 1] = j * 2; tri[i * 6 + 2] = i * 2 + 1;
                tri[i * 6 + 3] = i * 2 + 1; tri[i * 6 + 4] = j * 2; tri[i * 6 + 5] = j * 2 + 1;
            }
            m.vertices = v; m.triangles = tri; m.RecalculateNormals(); U.WhiteColors(m);
            rg.AddComponent<MeshFilter>().sharedMesh = m;
            var rr = rg.AddComponent<MeshRenderer>();
            rr.sharedMaterial = U.Fx(U.C(0xffd23c, .95f));
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            landRing = rg.transform;
            rg.SetActive(false);

            var lg = new GameObject("airLine");
            lg.transform.SetParent(PreviewRoot, false);
            airLine = lg.AddComponent<LineRenderer>();
            airLine.sharedMaterial = U.Fx(Color.white);
            airLine.widthMultiplier = .35f;
            airLine.positionCount = 2;
            airLine.numCapVertices = 4;
            lg.SetActive(false);
        }

        public void ToMenu()
        {
            StopAllCoroutines();
            ClearMatch();
            World.ApplyBiome(biomeKey);
            World.Generate((uint)Random.Range(1, int.MaxValue), false);
            state = State.Menu;
            playerTurn = false;
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = Vector3.zero; Cam.zoom = .8f;
            hud.Screen("start");
            hud.RefreshStart(this);
        }

        public void ToggleDeck(string key)
        {
            if (state != State.Menu) return;
            if (deck.Contains(key)) { if (deck.Count > 1) deck.Remove(key); }
            else if (deck.Count < 4) deck.Add(key);
            else { deck.RemoveAt(0); deck.Add(key); }
            Sfx.Play("click", .6f);
            hud.RefreshStart(this);
        }

        public void SetBiome(string k)
        {
            if (state != State.Menu) return;
            biomeKey = k;
            World.ApplyBiome(k);
            World.Generate((uint)Random.Range(1, int.MaxValue), false);
            Sfx.Play("click", .6f);
            hud.RefreshStart(this);
        }

        void ClearMatch()
        {
            foreach (var t in Tank.All.ToArray()) Destroy(t.gameObject);
            Tank.All.Clear();
            foreach (var p in U.FindAll<Projectile>()) Destroy(p.gameObject);
            Projectile.Live = 0;
            hud?.ClearWorldUI();
            HidePreview();
            selected = turnTank = null;
            aimActive = airMode = false;
        }

        public void StartMatch()
        {
            StopAllCoroutines();
            ClearMatch();
            World.ApplyBiome(biomeKey);
            World.Generate((uint)Random.Range(1, int.MaxValue), false);
            var mine = new List<Tank>();
            for (int i = 0; i < deck.Count; i++)
            {
                int slot = deck.Count == 4 ? i : new[] { 1, 2, 0, 3 }[i];
                mine.Add(Tank.Spawn(Units.All[deck[i]], 0, slot, World.Layout[0][slot]));
            }
            var foe = new List<string>(deck);
            for (int i = 0; i < foe.Count; i++) { int j = Random.Range(i, foe.Count); var x = foe[i]; foe[i] = foe[j]; foe[j] = x; }
            for (int i = 0; i < foe.Count; i++)
            {
                int slot = foe.Count == 4 ? i : new[] { 1, 2, 0, 3 }[i];
                Tank.Spawn(Units.All[foe[i]], 1, slot, World.Layout[1][slot]);
            }
            streak[0] = streak[1] = 0;
            shots = hits = 0;
            hud.BuildCards(mine);
            hud.Screen("battle");
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = Vector3.zero; Cam.zoom = 1;
            StartCoroutine(PlayerTurn());
        }

        // ------------------------------------------------------------------ turns
        IEnumerator PlayerTurn()
        {
            yield return new WaitForSeconds(.4f);
            state = State.PlayerTurn;
            playerTurn = true;
            timer = turnTime;
            selected = turnTank = null;
            aimActive = airMode = false;
            Combat.TurnDamage = 0;
            foreach (var t in Tank.All) if (!t.dead) t.fuel = t.def.move;
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = Vector3.zero; Cam.zoom = 1;
            hud.ShowBanner("YOUR TURN", U.C(0xffc93c));
            Sfx.Play("turn", .6f);
        }

        void EndPlayerTurn(bool fired)
        {
            if (fired) { if (Combat.TurnDamage > 0) streak[0] = Mathf.Min(3, streak[0] + 1); else streak[0] = 0; }
            selected = turnTank = null;
            aimActive = false;
            HidePreview();
            if (CheckOver()) return;
            StartCoroutine(EnemyTurn());
        }

        IEnumerator EnemyTurn()
        {
            state = State.EnemyTurn;
            playerTurn = false;
            Combat.TurnDamage = 0;
            foreach (var t in Tank.All) if (!t.dead) t.fuel = t.def.move;
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = Vector3.zero; Cam.zoom = 1;
            hud.ShowBanner("ENEMY TURN", U.C(0xff8a80));
            timer = turnTime;
            yield return new WaitForSeconds(1.0f);
            Bot.Plan plan = null;
            yield return Bot.Think(streak, p => plan = p);
            if (plan == null) { StartCoroutine(PlayerTurn()); yield break; }
            if (plan.air)
            {
                streak[1] = 0;
                yield return Strike(1, plan.a, plan.b);
                if (!CheckOver()) StartCoroutine(PlayerTurn());
                yield break;
            }
            var t2 = plan.t;
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = t2.Pos; Cam.zoom = .55f;
            yield return new WaitForSeconds(.6f);
            if (plan.moveTo.HasValue)
            {
                float limit = 4f;
                while (limit > 0 && t2.fuel > 0)
                {
                    var d = plan.moveTo.Value - t2.Pos; d.y = 0;
                    if (d.magnitude < .25f) break;
                    float moved = t2.Drive(d.normalized, Mathf.Clamp01(d.magnitude * 1.5f), Time.deltaTime, out _);
                    Sfx.Engine(moved > 0 ? 1 : .3f);
                    Cam.focus = Vector3.Lerp(Cam.focus, t2.Pos, .1f);
                    limit -= Time.deltaTime;
                    yield return null;
                }
                Sfx.Engine(0);
                // re-aim from the real spot
                var e = NearestFoe(t2);
                if (e != null && Mathf.Abs(U.AngDiff(plan.yaw, Mathf.Atan2(e.Pos.x - t2.Pos.x, e.Pos.z - t2.Pos.z))) < .6f)
                {
                    var dv = e.Pos - t2.Pos;
                    plan.yaw = Mathf.Atan2(dv.x, dv.z) + Random.Range(-Bot.YawError, Bot.YawError);
                    plan.power = Mathf.Clamp(Ballistics.PowerFor(t2.def, new Vector2(dv.x, dv.z).magnitude) * (1 + Random.Range(-Bot.PowerError, Bot.PowerError)), Ballistics.PMIN, 1);
                }
            }
            // visibly turn the turret, then fire
            t2.aimYaw = plan.yaw;
            t2.aimPitch = t2.def.defAngle * Mathf.Deg2Rad;
            for (float w = 0; w < .9f; w += Time.deltaTime)
            {
                ShowPreview(t2, plan.yaw, plan.power, .4f, false);
                yield return null;
            }
            HidePreview();
            yield return Fire(t2, plan.yaw, plan.power, false);
            if (Combat.TurnDamage > 0) streak[1] = Mathf.Min(3, streak[1] + 1); else streak[1] = 0;
            if (!CheckOver()) StartCoroutine(PlayerTurn());
        }

        Tank NearestFoe(Tank s)
        {
            Tank best = null; float bd = float.MaxValue;
            foreach (var t in Tank.All) if (!t.dead && t.team != s.team) { float d = (t.Pos - s.Pos).sqrMagnitude; if (d < bd) { bd = d; best = t; } }
            return best;
        }

        IEnumerator Fire(Tank t, float yaw, float power, bool chase)
        {
            state = State.Busy;
            t.aimYaw = yaw;
            t.yaw = yaw;
            t.SnapAim();
            var list = Ballistics.Compute(t, yaw, t.def.defAngle * Mathf.Deg2Rad, power);
            Projectile first = null;
            foreach (var s in list)
            {
                var p = Projectile.Fire(t, s, 1);
                if (first == null) first = p;
                if (s.delay <= 0) OnShellLaunch(p);
            }
            if (t.team == 0) shots++;
            if (chase && chaseCamera) { Cam.mode = CameraRig.Mode.Chase; Cam.chase = first; }
            else { Cam.mode = CameraRig.Mode.Overview; }
            Vector3 last = t.Pos;
            float safety = 12;
            while (Projectile.Live > 0 && safety > 0)
            {
                safety -= Time.deltaTime;
                if (Cam.mode == CameraRig.Mode.Chase && (Cam.chase == null || !Cam.chase.enabled))
                {
                    var next = U.FindAll<Projectile>();
                    Projectile nx = null;
                    foreach (var q in next) if (q.enabled) { nx = q; break; }
                    if (nx != null) Cam.chase = nx;
                    else { Cam.focus = Cam.chase != null ? Cam.chase.transform.position : last; Cam.mode = CameraRig.Mode.Watch; }
                }
                if (Cam.chase != null) last = Cam.chase.transform.position;
                if (Cam.mode == CameraRig.Mode.Overview) { Cam.focus = Vector3.Lerp(Cam.focus, last, .05f); Cam.zoom = Mathf.Lerp(Cam.zoom, .8f, .05f); }
                yield return null;
            }
            if (Cam.mode == CameraRig.Mode.Chase && Cam.chase != null) { Cam.focus = Cam.chase.transform.position; Cam.mode = CameraRig.Mode.Watch; }
            if (t.team == 0 && Combat.TurnDamage > 0) hits++;
            yield return new WaitForSeconds(1.0f);
        }

        public void OnShellLaunch(Projectile p)
        {
            var t = p.shooter;
            if (t == null) return;
            t.Recoil();
            FX.Muzzle(p.p0, p.v0.normalized, Mathf.Clamp(t.def.radius, .6f, 1.6f));
            string snd = t.def.proj == "sniper" || t.def.proj == "rail" || t.def.proj == "pellet" ? "snipe" : t.def.proj == "rocket" ? "rocket" : t.def.proj == "mortar" ? "mortar" : "fire";
            Sfx.Play(snd, .8f);
            Cam.Shake(t.def.recoil * .4f);
        }

        bool CheckOver()
        {
            bool youAlive = Tank.All.Exists(t => t.team == 0 && !t.dead);
            bool botAlive = Tank.All.Exists(t => t.team == 1 && !t.dead);
            if (youAlive && botAlive) return false;
            StopAllCoroutines();
            StartCoroutine(GameOver(youAlive));
            return true;
        }

        IEnumerator GameOver(bool win)
        {
            state = State.Over;
            playerTurn = false;
            HidePreview();
            hud.ShowBanner(win ? "VICTORY!" : "DEFEAT", win ? U.C(0xffc93c) : U.C(0xb9b9c6), 2);
            Sfx.Play(win ? "win" : "lose", .7f);
            yield return new WaitForSeconds(2.2f);
            var mine = Tank.All.FindAll(t => t.team == 0);
            int alive = mine.FindAll(t => !t.dead).Count;
            int stars = !win ? 0 : alive == mine.Count ? 3 : alive * 2 >= mine.Count ? 2 : 1;
            Tank mvp = null;
            foreach (var t in mine) if (mvp == null || t.dealt > mvp.dealt) mvp = t;
            float dealt = 0; foreach (var t in mine) dealt += t.dealt;
            string stats = "\n\nUnits left   " + alive + "/" + mine.Count +
                           "\nDamage dealt   " + Mathf.RoundToInt(dealt) +
                           "\nShots   " + shots + "     Hits   " + hits +
                           (mvp != null ? "\n\nMVP   " + mvp.def.name + "  (" + Mathf.RoundToInt(mvp.dealt) + " dmg, " + mvp.kills + " kills)" : "");
            hud.ShowOver(win, stars, stats);
            hud.Screen("over");
        }

        // ------------------------------------------------------------------ player input
        void Update()
        {
            Pointers.Poll();
            HandleButtons();
            if (state == State.PlayerTurn) PlayerInput();
            else if (state == State.Menu || state == State.Over) { joyP = null; worldP = null; }
            if (state == State.PlayerTurn && !aimActive)
            {
                timer -= Time.deltaTime;
                if (timer <= 0)
                {
                    hud.ShowBanner("TIME UP", Color.white);
                    Sfx.Engine(0);
                    EndPlayerTurn(false);
                }
            }
            if (state != State.PlayerTurn) Sfx.Engine(0);
            if (Pointers.Scroll != 0 && Cam.mode == CameraRig.Mode.Overview) Cam.zoom = Mathf.Clamp(Cam.zoom - Pointers.Scroll * .08f, .35f, 1);
            hud.Tick(this);
        }

        UI.Btn pressed;
        void HandleButtons()
        {
            foreach (var p in Pointers.List)
            {
                if (p.began) { pressed = UI.ButtonAt(p.pos); if (pressed != null && pressed.img != null) pressed.rt.localScale = Vector3.one * .94f; }
                if (p.ended && pressed != null)
                {
                    pressed.rt.localScale = Vector3.one;
                    if (UI.ButtonAt(p.pos) == pressed && (p.pos - p.start).magnitude < 40) { Sfx.Play("click", .5f); pressed.onClick?.Invoke(); }
                    pressed = null;
                }
            }
        }

        public void OnCard(Tank t) { if (state == State.PlayerTurn) Select(t); }

        void Select(Tank t)
        {
            if (!playerTurn || t == null || t.dead || t.team != 0 || airMode) return;
            if (turnTank != null && turnTank != t) { hud.ShowBanner("ONE UNIT PER TURN", Color.white, .9f); return; }
            selected = t;
            Cam.target = t;
            Cam.mode = CameraRig.Mode.Follow;
        }

        public void OnZoomButton()
        {
            if (state != State.PlayerTurn) return;
            if (selected != null && turnTank == null) selected = null;
            if (Cam.mode != CameraRig.Mode.Overview) { Cam.mode = CameraRig.Mode.Overview; Cam.focus = selected != null ? selected.Pos : Vector3.zero; Cam.zoom = 1; }
            else if (selected != null) Cam.mode = CameraRig.Mode.Follow;
            else Cam.zoom = Cam.zoom > .8f ? .6f : 1;
        }

        public void OnAirButton()
        {
            if (state != State.PlayerTurn) return;
            if (airMode) { airMode = false; airLine.gameObject.SetActive(false); return; }
            if (streak[0] < 3) { hud.ShowBanner("HIT 3 TURNS IN A ROW", Color.white, 1.1f); return; }
            if (turnTank != null) { hud.ShowBanner("ALREADY MOVED", Color.white, 1); return; }
            airMode = true;
            selected = null;
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = Vector3.zero; Cam.zoom = 1;
        }

        void PlayerInput()
        {
            float dt = Time.deltaTime;
            foreach (var p in Pointers.List)
            {
                if (p.began)
                {
                    if (hud.joyBase.gameObject.activeInHierarchy && UI.Hit(hud.joyBase, p.pos)) { joyP = p; continue; }
                    if (UI.OverUI(p.pos)) continue;
                    if (worldP == null)
                    {
                        worldP = p; worldPan = false;
                        // pressing on one of your tanks selects it, so the same drag can aim right away
                        var tk = airMode ? null : TankAt(p.pos);
                        if (tk != null && tk.team == 0 && !tk.dead && (turnTank == null || turnTank == tk)) Select(tk);
                    }
                }
            }

            // --- airstrike line ---
            if (airMode)
            {
                if (worldP != null)
                {
                    if (GroundPoint(worldP.pos, out var g))
                    {
                        if (worldP.began || !airDrawing) { airA = g; airDrawing = true; }
                        airB = g;
                        var d = airB - airA; d.y = 0;
                        if (d.magnitude > 11) airB = airA + d.normalized * 11;
                        airLine.gameObject.SetActive(true);
                        airLine.startColor = airLine.endColor = U.C(0x3d7be0, .9f);
                        airLine.SetPosition(0, airA + Vector3.up * .3f);
                        airLine.SetPosition(1, new Vector3(airB.x, World.H(airB.x, airB.z) + .3f, airB.z));
                    }
                    if (worldP.ended)
                    {
                        worldP = null;
                        airDrawing = false;
                        if (Vector3.Distance(airA, airB) > 1.5f) StartCoroutine(PlayerStrike());
                    }
                }
                return;
            }

            // --- joystick ---
            Vector2 stick = Vector2.zero;
            if (joyP != null)
            {
                var c = RectTransformUtility.WorldToScreenPoint(null, hud.joyBase.position);
                float rad = hud.joyBase.rect.width * UI.canvas.scaleFactor * .5f;
                stick = Vector2.ClampMagnitude((joyP.pos - c) / rad, 1);
                if (joyP.ended) { joyP = null; stick = Vector2.zero; }
            }
            if (Pointers.Key(KeyCode.W) || Pointers.Key(KeyCode.UpArrow)) stick.y += 1;
            if (Pointers.Key(KeyCode.S) || Pointers.Key(KeyCode.DownArrow)) stick.y -= 1;
            if (Pointers.Key(KeyCode.A) || Pointers.Key(KeyCode.LeftArrow)) stick.x -= 1;
            if (Pointers.Key(KeyCode.D) || Pointers.Key(KeyCode.RightArrow)) stick.x += 1;
            stick = Vector2.ClampMagnitude(stick, 1);
            joyVec = stick;
            float moved = 0;
            if (selected != null && !aimActive && (turnTank == null || turnTank == selected))
            {
                if (stick.magnitude > .15f && selected.fuel > 0)
                {
                    turnTank = selected;
                    var cf = Cam.cam.transform.forward; cf.y = 0; cf.Normalize();
                    var cr = Cam.cam.transform.right; cr.y = 0; cr.Normalize();
                    var want = cf * stick.y + cr * stick.x;
                    Cam.mode = CameraRig.Mode.Follow;
                    moved = selected.Drive(want, stick.magnitude, dt, out var rammed);
                    selected.ramT -= dt;
                    if (rammed != null && selected.ramT <= 0)
                    {
                        selected.ramT = .35f;
                        rammed.Damage(selected.RamDamage, selected.Pos);
                        Cam.Shake(.12f);
                        Sfx.Play("crash", .6f);
                        FX.Dust(selected.Pos + selected.transform.forward * selected.def.hz, .8f);
                    }
                }
                else selected.Drive(Vector3.forward, 0, dt, out _);
            }
            Sfx.Engine(moved > 0 ? .6f + stick.magnitude * .4f : 0);

            // --- world drag: aim (with a tank) or pan (without) ---
            if (worldP != null)
            {
                var p = worldP;
                var delta = p.pos - p.start;
                float H = Screen.height, W = Screen.width;
                if (!aimActive && !worldPan && delta.magnitude > 16 * Mathf.Max(1, H / 1400f))
                {
                    if (selected != null && (turnTank == null || turnTank == selected))
                    {
                        aimActive = true;
                        turnTank = selected;
                        aimYaw0 = selected.aimYaw;
                        edgeAcc = 0;
                        Cam.mode = CameraRig.Mode.Aim;
                        Cam.target = selected;
                    }
                    else worldPan = true;
                }
                if (aimActive)
                {
                    float k = .0075f * 1080f / Mathf.Max(1, W);
                    float ex = p.pos.x / W;
                    if (ex < .08f) edgeAcc += 1.6f * (.08f - ex) / .08f * dt;
                    else if (ex > .92f) edgeAcc -= 1.6f * (ex - .92f) / .08f * dt;
                    float yaw = aimYaw0 - (p.pos.x - p.start.x) * k + edgeAcc;
                    float pull = Mathf.Clamp01((p.start.y - p.pos.y) / (.30f * H));
                    aimPower = Ballistics.PMIN + (1 - Ballistics.PMIN) * pull;
                    selected.aimYaw = yaw;
                    selected.aimPitch = selected.def.defAngle * Mathf.Deg2Rad;
                    Cam.aimYaw = yaw;
                    Cam.aimPitch = selected.aimPitch;
                    ShowPreview(selected, yaw, aimPower, .7f, true);
                }
                else if (worldPan && Cam.mode == CameraRig.Mode.Overview)
                {
                    var dd = p.pos - p.last;
                    float wpp = 2 * Vector3.Distance(Cam.cam.transform.position, Cam.focus) * Mathf.Tan(Cam.cam.fieldOfView * .5f * Mathf.Deg2Rad) / H;
                    Cam.focus += new Vector3(dd.x * wpp, 0, dd.y * wpp / Mathf.Sin(CameraRig.TILT * Mathf.Deg2Rad));
                    Cam.ClampFocus();
                }
                else if (worldPan && Cam.mode != CameraRig.Mode.Overview && selected == null) Cam.mode = CameraRig.Mode.Overview;

                if (p.ended)
                {
                    worldP = null;
                    if (aimActive)
                    {
                        aimActive = false;
                        HidePreview();
                        if (p.start.y - p.pos.y > .045f * H)
                        {
                            var shooter = selected;
                            StartCoroutine(PlayerFire(shooter, shooter.aimYaw, aimPower));
                        }
                        else Cam.mode = CameraRig.Mode.Follow;
                    }
                    else if (!worldPan)
                    {
                        // tap
                        var t = TankAt(p.pos);
                        if (t != null && t.team == 0) Select(t);
                        else if (selected != null && turnTank == null) { selected = null; Cam.mode = CameraRig.Mode.Overview; Cam.zoom = 1; Cam.focus = Vector3.zero; }
                    }
                    worldPan = false;
                }
            }
            Hint = selected == null ? (airMode ? "" : "Tap one of your tanks") : aimActive ? "Pull down for power, slide sideways to turn" : "Joystick drives · drag on the screen to aim";
        }

        IEnumerator PlayerFire(Tank t, float yaw, float power)
        {
            yield return Fire(t, yaw, power, true);
            EndPlayerTurn(true);
        }

        IEnumerator PlayerStrike()
        {
            airMode = false;
            state = State.Busy;
            streak[0] = 0;
            yield return Strike(0, airA, airB);
            selected = turnTank = null;
            if (!CheckOver()) StartCoroutine(EnemyTurn());
        }

        IEnumerator Strike(int attacker, Vector3 a, Vector3 b)
        {
            state = State.Busy;
            a.y = World.H(a.x, a.z); b.y = World.H(b.x, b.z);
            airLine.gameObject.SetActive(true);
            var col = attacker == 0 ? U.C(0x3d7be0, .9f) : U.C(0xe0463d, .9f);
            airLine.startColor = airLine.endColor = col;
            airLine.SetPosition(0, a + Vector3.up * .3f);
            airLine.SetPosition(1, b + Vector3.up * .3f);
            Cam.mode = CameraRig.Mode.Overview; Cam.focus = (a + b) / 2; Cam.zoom = .75f;
            hud.ShowBanner(attacker == 0 ? "AIRSTRIKE!" : "ENEMY AIRSTRIKE!", attacker == 0 ? U.C(0xffc93c) : U.C(0xff6b5e), 1.4f);
            yield return new WaitForSeconds(1.0f);
            Sfx.Play("jet", .9f);
            var dir = (b - a); dir.y = 0; float len = dir.magnitude; dir /= Mathf.Max(.01f, len);
            var jets = new List<Transform>();
            for (int i = 0; i < 3; i++)
            {
                var j = Jet(attacker);
                jets.Add(j);
            }
            float speed = 22, startD = -18, endD = len + 18;
            var dropAt = new float[6];
            for (int i = 0; i < 6; i++) dropAt[i] = len * (i + .5f) / 6;
            int dropped = 0;
            var bombs = new List<(Transform tr, Vector3 v)>();
            for (float d = startD; d < endD || bombs.Count > 0; d += speed * Time.deltaTime)
            {
                for (int i = 0; i < jets.Count; i++)
                {
                    var side = Vector3.Cross(Vector3.up, dir) * (i - 1) * 1.6f;
                    jets[i].position = a + dir * (d - Mathf.Abs(i - 1) * 1.5f) + side + Vector3.up * 9;
                    jets[i].rotation = Quaternion.LookRotation(dir);
                }
                while (dropped < 6 && d >= dropAt[dropped])
                {
                    var bm = U.Part(null, U.PrimMesh(PrimitiveType.Capsule), a + dir * dropAt[dropped] + Vector3.up * 8.6f, new Vector3(.25f, .4f, .25f), U.C(0x2b2d31));
                    bombs.Add((bm, dir * 6));
                    Sfx.Play("whistle", .35f);
                    dropped++;
                }
                for (int i = bombs.Count - 1; i >= 0; i--)
                {
                    var (tr, v) = bombs[i];
                    v.y -= 20 * Time.deltaTime;
                    tr.position += v * Time.deltaTime;
                    tr.rotation = Quaternion.LookRotation(v) * Quaternion.Euler(90, 0, 0);
                    bombs[i] = (tr, v);
                    if (tr.position.y <= World.H(tr.position.x, tr.position.z))
                    {
                        float dealt = Combat.Bomb(tr.position, 1 - attacker, 29.4f, 2.4f);
                        Combat.TurnDamage += dealt;
                        Cam.Shake(.35f);
                        Destroy(tr.gameObject);
                        bombs.RemoveAt(i);
                    }
                }
                if (d > endD + 30) break;
                yield return null;
            }
            foreach (var j in jets) Destroy(j.gameObject);
            airLine.gameObject.SetActive(false);
            yield return new WaitForSeconds(1.0f);
        }

        Transform Jet(int team)
        {
            var root = new GameObject("jet").transform;
            var body = U.C(0x8d96a3);
            var tc = Tank.TeamCol[team];
            U.Cyl(root, Vector3.zero, .28f, 2.6f, body, new Vector3(90, 0, 0));
            U.Part(root, U.Cone, new Vector3(0, 0, 1.45f), new Vector3(.56f, .5f, .56f), body, new Vector3(90, 0, 0));
            U.Box(root, new Vector3(0, 0, -.1f), new Vector3(3.2f, .08f, .9f), tc);
            U.Box(root, new Vector3(0, .35f, -1.1f), new Vector3(.08f, .7f, .5f), tc);
            U.Box(root, new Vector3(0, 0, -1.15f), new Vector3(1.2f, .06f, .4f), tc);
            var tr = root.gameObject.AddComponent<TrailRenderer>();
            tr.sharedMaterial = U.Fx(Color.white);
            tr.time = .6f; tr.startWidth = .25f; tr.endWidth = 0;
            tr.startColor = new Color(1, 1, 1, .6f); tr.endColor = new Color(1, 1, 1, 0);
            return root;
        }

        // ------------------------------------------------------------------ helpers
        Tank TankAt(Vector2 screen)
        {
            var ray = Cam.cam.ScreenPointToRay(screen);
            Physics.SyncTransforms();
            if (Physics.SphereCast(ray, .5f, out var h, 500, U.MaskTank)) return h.collider.GetComponentInParent<Tank>();
            return null;
        }

        bool GroundPoint(Vector2 screen, out Vector3 p)
        {
            var ray = Cam.cam.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var h, 500, U.MaskGround)) { p = h.point; return true; }
            p = default;
            return false;
        }

        /// <summary>Aim preview: dotted arc (first part only) and the landing circle. Cover and rising slopes don't cut it.</summary>
        void ShowPreview(Tank t, float yaw, float power, float part, bool ring)
        {
            path.Clear();
            var pitch = t.def.defAngle * Mathf.Deg2Rad;
            var o = t.Muzzle(0, 1);
            var v = Ballistics.Dir(yaw, pitch) * Ballistics.Speed(t.def, power);
            var r = Ballistics.Trace(o, v, t, true, null);
            float T = r.t;
            int n = 0;
            float spacing = .085f;
            for (float tt = spacing; tt < T * part && n < dots.Count; tt += spacing, n++)
            {
                dots[n].gameObject.SetActive(true);
                dots[n].position = Ballistics.PosAt(o, v, tt);
                dots[n].localScale = Vector3.one * Mathf.Lerp(.2f, .1f, tt / Mathf.Max(.01f, T));
            }
            for (int i = n; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
            if (ring && r.type != HitType.Void)
            {
                landRing.gameObject.SetActive(true);
                var p = r.point;
                landRing.position = new Vector3(p.x, World.H(p.x, p.z) + .06f, p.z);
                landRing.localScale = Vector3.one * Mathf.Max(.6f, t.def.radius);
            }
            else landRing.gameObject.SetActive(false);
        }

        void HidePreview()
        {
            foreach (var d in dots) if (d) d.gameObject.SetActive(false);
            if (landRing) landRing.gameObject.SetActive(false);
        }
    }
}
