using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    /// <summary>One tank: procedural model, grounding, turret aim, driving with fuel and ramming.</summary>
    public class Tank : MonoBehaviour
    {
        public static readonly List<Tank> All = new List<Tank>();
        public static readonly Color[] TeamCol = { U.C(0x3d7be0), U.C(0xe0463d) };
        public static readonly Color[] TeamDark = { U.C(0x2a55a3), U.C(0xa3302a) };

        public UnitDef def;
        public int team, slot;
        public float hp, fuel, heading, yaw, pitch, aimYaw, aimPitch, turnRate, recoilT, hpShowT, ramT;
        public bool dead;
        public float dealt; public int kills;

        public Transform body, turret, pivot;
        readonly List<Transform> barrels = new List<Transform>();
        public BoxCollider col;
        Vector3 trackPrev;
        float trackAcc;

        public Vector3 Pos => transform.position;
        public float Height => def.hy;
        public Vector3 Top => transform.position + Vector3.up * (def.hy + .5f);

        public static Tank Spawn(UnitDef d, int team, int slot, Vector2 at)
        {
            var go = new GameObject(d.name + (team == 0 ? " (You)" : " (Bot)")) { layer = U.LayerTank };
            var t = go.AddComponent<Tank>();
            t.def = d; t.team = team; t.slot = slot;
            t.hp = d.hp;
            t.heading = team == 0 ? Mathf.PI : 0;
            t.yaw = t.aimYaw = t.heading;
            t.pitch = t.aimPitch = d.defAngle * Mathf.Deg2Rad;
            t.BuildModel(go.transform, d, TeamCol[team], TeamDark[team]);
            t.col = go.AddComponent<BoxCollider>();
            t.col.size = new Vector3(d.hx * 2, d.ty + .1f, d.hz * 2);
            t.col.center = new Vector3(0, (d.ty + .1f) / 2, 0);
            go.transform.position = new Vector3(at.x, World.H(at.x, at.y), at.y);
            t.trackPrev = go.transform.position;
            t.Ground(1);
            All.Add(t);
            return t;
        }

        /// <summary>Builds a stand-alone display model (used for UI portraits).</summary>
        public static GameObject Model(UnitDef d, int team)
        {
            var go = new GameObject("model-" + d.key);
            var t = go.AddComponent<Tank>();
            t.def = d; t.enabled = false;
            t.BuildModel(go.transform, d, TeamCol[team], TeamDark[team]);
            t.turret.localRotation = Quaternion.identity;
            t.pivot.localRotation = Quaternion.Euler(-d.defAngle, 0, 0);
            return go;
        }

        void OnDestroy() { All.Remove(this); }

        void BuildModel(Transform root, UnitDef d, Color c, Color dark)
        {
            var steel = U.C(0x3b4046);
            var track = U.C(0x2b2d31);
            body = new GameObject("body").transform;
            body.SetParent(root, false);
            float trackH = .34f, trackW = Mathf.Max(.22f, d.hx * .34f);
            // tracks + wheels
            for (int s = -1; s <= 1; s += 2)
            {
                U.Box(body, new Vector3(s * (d.hx - trackW / 2), trackH / 2, 0), new Vector3(trackW, trackH, d.hz * 2), track);
                int wheels = Mathf.Max(3, Mathf.RoundToInt(d.hz * 2.6f));
                for (int i = 0; i < wheels; i++)
                {
                    float z = -d.hz + .2f + i * ((d.hz * 2 - .4f) / (wheels - 1));
                    U.Cyl(body, new Vector3(s * (d.hx + .005f), trackH * .45f, z), trackH * .34f, trackW * .3f, steel, new Vector3(0, 0, 90));
                }
            }
            // hull
            float hullH = Mathf.Max(.2f, d.ty - trackH);
            U.Box(body, new Vector3(0, trackH + hullH / 2, 0), new Vector3((d.hx - trackW) * 2 + .04f, hullH, d.hz * 1.9f), c);
            U.Box(body, new Vector3(0, trackH + hullH * .55f, d.hz * .95f), new Vector3((d.hx - trackW) * 2, hullH * .7f, .16f), dark, new Vector3(-28, 0, 0));
            U.Box(body, new Vector3(0, trackH + .05f, 0), new Vector3(d.hx * 2 + .06f, .1f, d.hz * 2.02f), dark);
            // fenders
            for (int s = -1; s <= 1; s += 2)
                U.Box(body, new Vector3(s * (d.hx - trackW / 2), trackH + .03f, 0), new Vector3(trackW + .06f, .06f, d.hz * 2.08f), dark);
            if (d.key == "flamer")
            {
                U.Cyl(body, new Vector3(-.22f, d.ty + .05f, -d.hz * .7f), .17f, .7f, U.C(0xd9822b), new Vector3(90, 0, 0));
                U.Cyl(body, new Vector3(.22f, d.ty + .05f, -d.hz * .7f), .17f, .7f, U.C(0xd9822b), new Vector3(90, 0, 0));
            }
            if (d.key == "juggernaut") U.Box(body, new Vector3(0, trackH + hullH / 2, d.hz + .08f), new Vector3(d.hx * 2.05f, hullH * .9f, .14f), steel);

            // turret
            turret = new GameObject("turret").transform;
            turret.SetParent(body, false);
            turret.localPosition = new Vector3(0, d.ty, 0);
            float tr = Mathf.Min(d.hx, d.hz) * .62f;
            switch (d.key)
            {
                case "rocket":
                case "hailstorm":
                    U.Box(turret, new Vector3(0, .1f, 0), new Vector3(tr * 1.6f, .2f, tr * 1.6f), dark);
                    break;
                case "mortar":
                case "howitzer":
                    U.Cyl(turret, new Vector3(0, .12f, 0), tr, .24f, dark);
                    U.Box(turret, new Vector3(0, .26f, -.1f), new Vector3(tr * 1.4f, .14f, tr * 1.2f), c);
                    break;
                default:
                    U.Cyl(turret, new Vector3(0, .1f, 0), tr, .2f, dark);
                    U.Box(turret, new Vector3(0, .26f, -.05f), new Vector3(tr * 1.5f, .22f, tr * 1.7f), c);
                    U.Cyl(turret, new Vector3(tr * .35f, .42f, -.2f), .1f, .1f, steel);
                    break;
            }
            // antenna + flag
            U.Cyl(turret, new Vector3(-tr * .55f, .65f, -tr * .6f), .015f, .8f, steel);
            U.Box(turret, new Vector3(-tr * .55f + .12f, .98f, -tr * .6f), new Vector3(.22f, .14f, .015f), c);

            // gun pivot
            pivot = new GameObject("pivot").transform;
            pivot.SetParent(turret, false);
            pivot.localPosition = new Vector3(0, d.py + .18f, d.pz * .5f);
            switch (d.key)
            {
                case "rocket":
                    U.Box(pivot, new Vector3(0, 0, d.mLen * .4f), new Vector3(.75f, .42f, d.mLen * .9f), U.C(0x56703c));
                    for (int i = -1; i <= 1; i += 2) for (int j = 0; j < 2; j++) U.Cyl(pivot, new Vector3(i * .2f, j * .17f - .08f, d.mLen * .86f), .07f, .04f, U.C(0x1e1f22), new Vector3(90, 0, 0));
                    break;
                case "hailstorm":
                    U.Box(pivot, new Vector3(0, 0, d.mLen * .3f), new Vector3(.8f, .55f, .7f), U.C(0x6d5a3a));
                    for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) U.Cyl(pivot, new Vector3(i * .22f, j * .15f, d.mLen * .3f + .36f), .06f, .03f, U.C(0x1e1f22), new Vector3(90, 0, 0));
                    break;
                case "gatling":
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3;
                        barrels.Add(U.Cyl(pivot, new Vector3(Mathf.Cos(a) * .09f, Mathf.Sin(a) * .09f, d.mLen / 2), .035f, d.mLen, steel, new Vector3(90, 0, 0)));
                    }
                    U.Cyl(pivot, new Vector3(0, 0, .2f), .17f, .3f, dark, new Vector3(90, 0, 0));
                    break;
                case "railgun":
                    U.Box(pivot, new Vector3(-.1f, 0, d.mLen / 2), new Vector3(.06f, .12f, d.mLen), steel);
                    U.Box(pivot, new Vector3(.1f, 0, d.mLen / 2), new Vector3(.06f, .12f, d.mLen), steel);
                    U.Box(pivot, new Vector3(0, 0, d.mLen / 2), new Vector3(.08f, .05f, d.mLen * .96f), U.C(0x58d0ff));
                    break;
                default:
                {
                    float br = d.key == "heavy" ? .12f : d.key == "mortar" ? .17f : d.key == "howitzer" ? .13f : d.key == "sniper" ? .06f : d.key == "brawler" ? .15f : .09f;
                    float[] xs = d.tubeX > 0 ? new[] { -d.tubeX, d.tubeX } : new[] { 0f };
                    foreach (var x in xs)
                    {
                        barrels.Add(U.Cyl(pivot, new Vector3(x, 0, d.mLen / 2), br, d.mLen, steel, new Vector3(90, 0, 0)));
                        U.Cyl(pivot, new Vector3(x, 0, d.mLen - .08f), br * 1.35f, .16f, dark, new Vector3(90, 0, 0));
                    }
                    if (d.key == "flamer") U.Cyl(pivot, new Vector3(0, 0, d.mLen), .1f, .08f, U.C(0xff8a2e), new Vector3(90, 0, 0));
                    break;
                }
            }
            U.SetLayerRecursive(root.gameObject, root.gameObject.layer);
        }

        // ---------- world placement ----------
        public void Ground(float k)
        {
            var p = transform.position;
            p.y = World.H(p.x, p.z);
            transform.position = p;
            var n = Vector3.Slerp(Vector3.up, World.Normal(p.x, p.z), .85f);
            var target = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, heading * Mathf.Rad2Deg, 0);
            transform.rotation = k >= 1 ? target : Quaternion.Slerp(transform.rotation, target, k);
        }

        void Update()
        {
            if (dead) return;
            float dt = Time.deltaTime;
            Ground(1 - Mathf.Exp(-dt * 10));
            // smooth turret to the aim yaw/pitch
            yaw = U.AngLerp(yaw, aimYaw, 1 - Mathf.Exp(-dt * 14));
            pitch = Mathf.Lerp(pitch, aimPitch, 1 - Mathf.Exp(-dt * 12));
            turret.localRotation = Quaternion.Euler(0, (yaw - heading) * Mathf.Rad2Deg, 0);
            pivot.localRotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg, 0, 0);
            if (recoilT > 0)
            {
                recoilT = Mathf.Max(0, recoilT - dt * 4);
                float r = Mathf.Sin(recoilT * Mathf.PI) * def.recoil;
                pivot.localPosition = new Vector3(0, def.py + .18f, def.pz * .5f - r);
                body.localRotation = Quaternion.Euler(-Mathf.Sin(recoilT * Mathf.PI) * def.tilt * 40, 0, 0);
            }
            if (hpShowT > 0) hpShowT -= dt;
            if (def.key == "gatling" && recoilT > 0) pivot.Rotate(0, 0, dt * 1400, Space.Self);
        }

        public Vector3 Muzzle(int i, int n)
        {
            float x = 0;
            if (def.tubeX > 0 && n > 1) x = (i % 2 == 0 ? -1 : 1) * def.tubeX;
            return pivot.TransformPoint(new Vector3(x, 0, def.mLen));
        }

        /// <summary>Muzzle estimated from a hypothetical position/yaw (used by the bot).</summary>
        public Vector3 MuzzleAt(Vector3 pos, float y, float p)
        {
            var dir = new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
            return pos + Vector3.up * (def.ty + def.py + .18f) + new Vector3(Mathf.Sin(y), 0, Mathf.Cos(y)) * def.pz * .5f + dir * def.mLen;
        }

        public void Recoil() { recoilT = 1; }

        /// <summary>Puts turret and gun exactly on the aim (before firing).</summary>
        public void SnapAim()
        {
            yaw = aimYaw; pitch = aimPitch;
            turret.localRotation = Quaternion.Euler(0, (yaw - heading) * Mathf.Rad2Deg, 0);
            pivot.localRotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg, 0, 0);
        }

        // ---------- driving ----------
        public float MaxTurn => 2.4f * Mathf.Sqrt(100f / Mathf.Max(75, def.hp));

        /// <summary>Drive one frame toward a world direction with throttle 0..1. Returns distance moved.</summary>
        public float Drive(Vector3 wantDir, float throttle, float dt, out Cover rammed)
        {
            rammed = null;
            if (dead || fuel <= 0 || throttle < .05f) { turnRate = Mathf.MoveTowards(turnRate, 0, 5.5f * dt); heading += turnRate * dt; return 0; }
            float want = Mathf.Atan2(wantDir.x, wantDir.z);
            float diff = U.AngDiff(heading, want);
            float target = Mathf.Clamp(diff * 3, -MaxTurn, MaxTurn);
            turnRate = Mathf.MoveTowards(turnRate, target, 5.5f * dt);
            float old = heading;
            heading += turnRate * dt;
            aimYaw = U.AngLerp(aimYaw, heading, 1 - Mathf.Exp(-dt * 6));
            // move forward when roughly facing the stick
            float align = Mathf.Clamp01(1 - Mathf.Abs(diff) / 1.3f);
            float step = def.drive * throttle * align * dt;
            step = Mathf.Min(step, fuel);
            if (step <= 0) return 0;
            var fwd = new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading));
            var from = transform.position;
            var to = from + fwd * step;
            if (Blocked(to, heading, out rammed))
            {
                // slide along x or z
                var tx = from + new Vector3(fwd.x * step, 0, 0);
                var tz = from + new Vector3(0, 0, fwd.z * step);
                if (!Blocked(tx, heading, out _)) to = tx;
                else if (!Blocked(tz, heading, out _)) to = tz;
                else { heading = Mathf.Abs(U.AngDiff(old, heading)) > 0 ? heading : old; return 0; }
            }
            to.y = World.H(to.x, to.z);
            transform.position = to;
            float moved = Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(to.x, 0, to.z));
            fuel = Mathf.Max(0, fuel - moved);
            Tracks(moved);
            return moved;
        }

        static readonly Collider[] overlap = new Collider[16];

        public bool Blocked(Vector3 at, float head, out Cover rammed)
        {
            rammed = null;
            if (World.EdgeSD(at.x, at.z) > -Mathf.Max(def.hx, def.hz) * .8f) return true;
            var half = new Vector3(def.hx * .92f, .4f, def.hz * .92f);
            Physics.SyncTransforms();
            int n = Physics.OverlapBoxNonAlloc(new Vector3(at.x, World.H(at.x, at.z) + .55f, at.z), half, overlap, Quaternion.Euler(0, head * Mathf.Rad2Deg, 0), U.MaskTank | U.MaskCover);
            for (int i = 0; i < n; i++)
            {
                var o = overlap[i];
                if (o.transform.IsChildOf(transform)) continue;
                var tk = o.GetComponentInParent<Tank>();
                if (tk != null && tk.dead) continue;
                rammed = o.GetComponentInParent<Cover>();
                return true;
            }
            return false;
        }

        public float RamDamage => Mathf.Clamp(12 + (def.hp - 80) * .26f, 10, 45);

        void Tracks(float moved)
        {
            trackAcc += moved;
            if (trackAcc < .35f) return;
            trackAcc = 0;
            var p = transform.position;
            var r = transform.right;
            foreach (int s in new[] { -1, 1 })
            {
                var q = p + r * s * (def.hx - .15f);
                var m = new GameObject("track");
                m.AddComponent<MeshFilter>().sharedMesh = U.FxMesh(PrimitiveType.Quad);
                m.AddComponent<MeshRenderer>();
                m.transform.position = new Vector3(q.x, World.H(q.x, q.z) + .025f, q.z);
                m.transform.rotation = Quaternion.LookRotation(Vector3.down, new Vector3(Mathf.Sin(heading), 0, Mathf.Cos(heading)));
                m.transform.localScale = new Vector3(.28f, .4f, 1);
                var c = World.biome.ground * .72f; c.a = .55f;
                m.GetComponent<Renderer>().sharedMaterial = TrackMat(c);
                m.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m.AddComponent<TrackMark>();
            }
            if (Random.value < .5f) FX.Smoke(p - transform.forward * def.hz + Vector3.up * .2f, .35f, Color.Lerp(World.biome.ground, Color.white, .3f) * new Color(1, 1, 1, .5f), .7f);
        }

        static Material trackMat;
        static Material TrackMat(Color c)
        {
            if (trackMat == null) trackMat = U.Fx(c);
            trackMat.color = c;
            return trackMat;
        }

        // ---------- damage ----------
        public float Damage(float d)
        {
            if (dead || d <= 0) return 0;
            float real = Mathf.Min(hp, d);
            hp = Mathf.Max(0, hp - d);
            hpShowT = 3;
            if (hp <= 0) Die();
            return real;
        }

        public void Die()
        {
            dead = true;
            hp = 0;
            col.enabled = false;
            FX.Voxels(transform.position + Vector3.up * .6f, 70, 7, new[] { TeamCol[team], TeamDark[team], U.C(0x3b4046), U.C(0x2b2d31) }, .3f);
            FX.Explosion(transform.position + Vector3.up * .5f, 2.2f, null);
            Sfx.Play("boom", 1, .8f);
            foreach (var r in GetComponentsInChildren<Renderer>()) r.sharedMaterial = U.Lit(Color.Lerp(r.sharedMaterial.color, U.C(0x222222), .75f));
            turret.localRotation = Quaternion.Euler(Random.Range(-18, 18), Random.Range(0, 360), Random.Range(-18, 18));
            turret.localPosition += new Vector3(Random.Range(-.3f, .3f), .1f, Random.Range(-.3f, .3f));
            for (int i = 0; i < 4; i++) FX.Smoke(transform.position + Vector3.up * (1 + i * .4f), .8f, U.C(0x2a2a2a, .55f), 3);
        }
    }

    public class TrackMark : MonoBehaviour
    {
        float life = 14;
        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0) Destroy(gameObject);
            else if (life < 2) transform.localScale = new Vector3(.28f * life / 2, .4f, 1);
        }
    }
}
