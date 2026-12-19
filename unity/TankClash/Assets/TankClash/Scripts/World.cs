using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TankClash
{
    public class Biome
    {
        public string key, name;
        public Color ground, ground2, rock, rockD, trunk, leaf, leafD, wall, roof, sand, crate, barrier, sky, fog, sun, ambientSky, ambientGround;
        public bool snow;
    }

    /// <summary>Cover object: blocks shots and tanks, has hit points and breaks apart.</summary>
    public class Cover : MonoBehaviour
    {
        public string kind;
        public float hp, maxHp;
        public Color[] palette;
        public float shake;
        Vector3 basePos;

        void Start() { basePos = transform.position; }

        void Update()
        {
            if (shake <= 0) return;
            shake -= Time.deltaTime;
            float k = Mathf.Max(0, shake) * .12f;
            transform.position = basePos + new Vector3(Random.Range(-k, k), 0, Random.Range(-k, k));
            if (shake <= 0) transform.position = basePos;
        }

        public void Damage(float d, Vector3 from)
        {
            if (hp <= 0) return;
            hp -= d;
            if (hp <= 0) Break(from);
            else shake = .35f;
        }

        public void Break(Vector3 from)
        {
            hp = 0;
            var b = GetComponent<Collider>() != null ? GetComponent<Collider>().bounds : new Bounds(transform.position, Vector3.one);
            int n = Mathf.Clamp((int)(b.size.x * b.size.y * b.size.z * 14), 14, 90);
            FX.Voxels(b.center, n, 5.5f, palette, .55f);
            FX.Dust(b.center, b.extents.magnitude);
            Sfx.Play("crash", .8f);
            Destroy(gameObject);
        }
    }

    /// <summary>Terrain height field, ground mesh, biome look and the random map generator (ported from the prototype).</summary>
    public static class World
    {
        public const float HX = 9, HZ = 18, G = 20;
        public const float GX = 30, GZ = 42; // detailed ground mesh half-size

        // playable outline: wobbly super-ellipse
        public static float shapeK = 1, shapeP = 4;
        public static readonly float[] sa = { .03f, .02f, .015f }, sf = { 3, 5, 7 }, sph = { 0, 1, 2 };
        public static readonly List<Vector4> bumps = new List<Vector4>(); // x, z, radius, height

        struct Crater { public float x, z, r, d, R; }
        static readonly List<Crater> craters = new List<Crater>();

        public static Biome biome;
        public static readonly Dictionary<string, Biome> Biomes = new Dictionary<string, Biome>();

        static World()
        {
            Biomes["grass"] = new Biome
            {
                key = "grass", name = "Green Valley", ground = U.C(0x7cc14e), ground2 = U.C(0x6aae40), rock = U.C(0x8f948f), rockD = U.C(0x6d736e),
                trunk = U.C(0x7a5232), leaf = U.C(0x5fae3e), leafD = U.C(0x3f8a2e), wall = U.C(0xf1e3c6), roof = U.C(0xc2553a), sand = U.C(0xcdb284),
                crate = U.C(0x73823f), barrier = U.C(0xcac3b4), sky = U.C(0xc8e8fa), fog = U.C(0xcfe8f2), sun = U.C(0xfff6e0),
                ambientSky = U.C(0xf4fff0), ambientGround = U.C(0x4f7a38)
            };
            Biomes["snow"] = new Biome
            {
                key = "snow", name = "Frost Ridge", ground = U.C(0xeef3f8), ground2 = U.C(0xdde6ef), rock = U.C(0x8d96a3), rockD = U.C(0x6f7886),
                trunk = U.C(0x6b4a30), leaf = U.C(0x2f5e4a), leafD = U.C(0xf4f8fc), wall = U.C(0xe9e4dc), roof = U.C(0x5b6f8c), sand = U.C(0xd8d2c4),
                crate = U.C(0x6d7a48), barrier = U.C(0xc9ced6), sky = U.C(0xdfe9f3), fog = U.C(0xe6eef6), sun = U.C(0xf4f8ff),
                ambientSky = U.C(0xeef4ff), ambientGround = U.C(0x8a96a8), snow = true
            };
            Biomes["desert"] = new Biome
            {
                key = "desert", name = "Dune Outpost", ground = U.C(0xe8c88e), ground2 = U.C(0xd6b276), rock = U.C(0x9c8f80), rockD = U.C(0x7f7366),
                trunk = U.C(0x7a5232), leaf = U.C(0x6f9a3e), leafD = U.C(0x557f30), wall = U.C(0xf1e3c6), roof = U.C(0xc2553a), sand = U.C(0xcdb284),
                crate = U.C(0x73823f), barrier = U.C(0xcac3b4), sky = U.C(0xd9eef4), fog = U.C(0xeadbbd), sun = U.C(0xfff3dc),
                ambientSky = U.C(0xfff3dc), ambientGround = U.C(0x8a6a4a)
            };
            biome = Biomes["grass"];
        }

        // ---------------- height field ----------------
        public static float ShapeQ(float x, float z)
        {
            float ax = Mathf.Abs(x) / (HX * shapeK), az = Mathf.Abs(z) / (HZ * shapeK);
            float q = Mathf.Pow(Mathf.Pow(ax, shapeP) + Mathf.Pow(az, shapeP), 1 / shapeP);
            float th = Mathf.Atan2(z / HZ, x / HX), r = 1;
            for (int i = 0; i < 3; i++) r -= sa[i] * (1 + Mathf.Sin(th * sf[i] + sph[i]));
            return q - r;
        }

        /// <summary>Approximate signed distance to the playable edge (negative inside).</summary>
        public static float EdgeSD(float x, float z)
        {
            const float e = .05f;
            float v = ShapeQ(x, z);
            float gx = (ShapeQ(x + e, z) - ShapeQ(x - e, z)) / (2 * e), gz = (ShapeQ(x, z + e) - ShapeQ(x, z - e)) / (2 * e);
            return v / Mathf.Max(.02f, Mathf.Sqrt(gx * gx + gz * gz));
        }

        public static bool OffField(float x, float z, float margin) => EdgeSD(x, z) > -margin;

        public static float H0(float x, float z)
        {
            float h = .035f * (1 + Mathf.Sin(x * 1.3f + z * .6f) * Mathf.Cos(z * 1.1f - x * .5f)), b2 = 0;
            foreach (var b in bumps)
            {
                float dx = x - b.x, dz = z - b.y;
                b2 += b.w * Mathf.Exp(-(dx * dx + dz * dz) / (b.z * b.z * .5f));
            }
            float e = Mathf.Clamp01(Mathf.Min(HX * 1.6f - Mathf.Abs(x), HZ * 1.2f - Mathf.Abs(z)) / .8f);
            h += b2 * e * e * (3 - 2 * e);
            float d = Mathf.Max(0, EdgeSD(x, z));
            if (d > 0)
            {
                float k = Mathf.Clamp01((d - 1.5f) / 12f), k2 = k * k * (3 - 2 * k);
                h += k2 * .7f * (.9f + .8f * Mathf.Sin(x * .16f + Mathf.Cos(z * .07f) * 2.2f) * Mathf.Cos(z * .12f + x * .05f) + d * .05f)
                     + k2 * .35f * Mathf.Sin(x * .5f + z * .3f) * Mathf.Cos(z * .45f);
            }
            return h;
        }

        static float CraterH(float x, float z)
        {
            float h = 0;
            foreach (var c in craters)
            {
                float dx = x - c.x, dz = z - c.z;
                if (dx > c.R || dx < -c.R || dz > c.R || dz < -c.R) continue;
                float d = Mathf.Sqrt(dx * dx + dz * dz) / c.r;
                if (d < 1.7f)
                {
                    if (d < 1) h -= c.d * (1 - d * d);
                    h += c.d * .32f * Mathf.Exp(-((d - 1) / .26f) * ((d - 1) / .26f));
                }
            }
            return h;
        }

        public static float H(float x, float z) => H0(x, z) + CraterH(x, z);

        public static Vector3 Normal(float x, float z)
        {
            const float e = .35f;
            return new Vector3(H(x - e, z) - H(x + e, z), 2 * e, H(x, z - e) - H(x, z + e)).normalized;
        }

        // ---------------- ground mesh ----------------
        static GameObject groundGo, outerGo;
        static Mesh groundMesh;
        static MeshCollider groundCol;
        static Material groundMat;
        const float STEP = .5f;
        static int nx, nz;

        static Vector2 GroundUV(float x, float z) => new Vector2((x + GX) / (2 * GX), (z + GZ) / (2 * GZ));

        static Color Soft(Color c, float k = .14f)
        {
            float l = c.r * .3f + c.g * .59f + c.b * .11f;
            return Color.Lerp(c, new Color(l, l, l), k);
        }

        static readonly Dictionary<string, Texture2D> groundTex = new Dictionary<string, Texture2D>();

        /// <summary>Painted ground: soft patches of the two biome colours plus fine speckle, covering the detailed area.</summary>
        static Texture2D GroundTex()
        {
            if (groundTex.TryGetValue(biome.key, out var t) && t != null) return t;
            const int W = 300, Hh = 420;
            t = new Texture2D(W, Hh, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[W * Hh];
            var a = Soft(biome.ground); var b = Soft(biome.ground2);
            var rng = new System.Random(biome.key.GetHashCode());
            for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                float n = Mathf.PerlinNoise(x * .025f + 3.1f, y * .025f + 7.7f) * .65f + Mathf.PerlinNoise(x * .09f, y * .09f) * .35f;
                float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.38f, .62f, n));
                var c = Color.Lerp(a, b, k);
                float s = (float)rng.NextDouble();
                c *= .96f + s * .06f;
                if (s > .985f) c *= .88f;
                c.a = 1;
                px[y * W + x] = c;
            }
            t.SetPixels(px);
            t.Apply(true);
            groundTex[biome.key] = t;
            return t;
        }

        static Texture2D NoiseTex()
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var rng = new U.Rng(7);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float n = .9f + rng.Next() * .1f + Mathf.Sin(x * .4f) * Mathf.Cos(y * .3f) * .03f;
                t.SetPixel(x, y, new Color(n, n, n, 1));
            }
            t.Apply();
            return t;
        }

        static void BuildGround()
        {
            if (groundGo == null)
            {
                groundMat = U.NewLit(Color.white);
                groundGo = new GameObject("Ground") { layer = U.LayerGround };
                groundGo.AddComponent<MeshFilter>();
                groundGo.AddComponent<MeshRenderer>().sharedMaterial = groundMat;
                groundCol = groundGo.AddComponent<MeshCollider>();
                groundMesh = new Mesh { name = "ground" };
                groundMesh.MarkDynamic();
                groundGo.GetComponent<MeshFilter>().sharedMesh = groundMesh;

                outerGo = new GameObject("FarGround");
                outerGo.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = "far" };
                outerGo.AddComponent<MeshRenderer>().sharedMaterial = groundMat;
            }
            groundMat.color = Color.white;
            groundMat.mainTexture = GroundTex();

            nx = Mathf.RoundToInt(GX * 2 / STEP) + 1;
            nz = Mathf.RoundToInt(GZ * 2 / STEP) + 1;
            var v = new Vector3[nx * nz];
            var uv = new Vector2[v.Length];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = -GX + i * STEP, z = -GZ + j * STEP;
                v[j * nx + i] = new Vector3(x, H(x, z), z);
                uv[j * nx + i] = GroundUV(x, z);
            }
            var tri = new int[(nx - 1) * (nz - 1) * 6];
            int k = 0;
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                tri[k++] = a; tri[k++] = c; tri[k++] = b;
                tri[k++] = b; tri[k++] = c; tri[k++] = d;
            }
            groundMesh.Clear();
            groundMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            groundMesh.vertices = v;
            groundMesh.uv = uv;
            groundMesh.triangles = tri;
            groundMesh.RecalculateNormals();
            groundMesh.RecalculateBounds();
            groundCol.sharedMesh = null;
            groundCol.sharedMesh = groundMesh;

            // far ground: coarse, skips the detailed area
            var fm = outerGo.GetComponent<MeshFilter>().sharedMesh;
            const float FS = 4, FX = 160, FZ = 180;
            int fnx = (int)(FX * 2 / FS) + 1, fnz = (int)(FZ * 2 / FS) + 1;
            var fv = new Vector3[fnx * fnz];
            var fuv = new Vector2[fv.Length];
            for (int j = 0; j < fnz; j++)
            for (int i = 0; i < fnx; i++)
            {
                float x = -FX + i * FS, z = -FZ + j * FS;
                fv[j * fnx + i] = new Vector3(x, H(x, z) - .06f, z);
                fuv[j * fnx + i] = GroundUV(x, z);
            }
            var ft = new List<int>();
            for (int j = 0; j < fnz - 1; j++)
            for (int i = 0; i < fnx - 1; i++)
            {
                float x0 = -FX + i * FS, z0 = -FZ + j * FS;
                if (x0 >= -GX && x0 + FS <= GX && z0 >= -GZ && z0 + FS <= GZ) continue;
                int a = j * fnx + i, b = a + 1, c = a + fnx, d = c + 1;
                ft.Add(a); ft.Add(c); ft.Add(b); ft.Add(b); ft.Add(c); ft.Add(d);
            }
            fm.Clear();
            fm.vertices = fv;
            fm.uv = fuv;
            fm.SetTriangles(ft, 0);
            fm.RecalculateNormals();
            fm.RecalculateBounds();
        }

        /// <summary>Re-reads heights in the box around a crater and refreshes mesh + collider.</summary>
        static void RefreshGround(float cx, float cz, float r)
        {
            var v = groundMesh.vertices;
            int i0 = Mathf.Max(0, Mathf.FloorToInt((cx - r + GX) / STEP)), i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((cx + r + GX) / STEP));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((cz - r + GZ) / STEP)), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((cz + r + GZ) / STEP));
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int idx = j * nx + i;
                v[idx].y = H(v[idx].x, v[idx].z);
            }
            groundMesh.vertices = v;
            groundMesh.RecalculateNormals();
            groundMesh.RecalculateBounds();
            groundCol.sharedMesh = null;
            groundCol.sharedMesh = groundMesh;
        }

        public static void AddCrater(float x, float z, float r, float d)
        {
            if (Mathf.Abs(x) > GX - 2 || Mathf.Abs(z) > GZ - 2) return;
            craters.Add(new Crater { x = x, z = z, r = r, d = d, R = r * 1.7f });
            RefreshGround(x, z, r * 1.8f);
        }

        // ---------------- map generation ----------------
        static Transform mapRoot;
        static Material sky;

        public static void ApplyBiome(string key)
        {
            biome = Biomes.ContainsKey(key) ? Biomes[key] : Biomes["grass"];
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = biome.sky; }
            var skyShader = Shader.Find("Skybox/Procedural");
            if (cam != null && skyShader != null)
            {
                if (sky == null) sky = new Material(skyShader);
                sky.SetColor("_SkyTint", Color.Lerp(biome.sky, U.C(0x6aaee8), .35f));
                sky.SetColor("_GroundColor", biome.fog);
                sky.SetFloat("_AtmosphereThickness", .7f);
                sky.SetFloat("_Exposure", 1.25f);
                sky.SetFloat("_SunSize", .02f);
                RenderSettings.skybox = sky;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = biome.fog;
            RenderSettings.fogStartDistance = 110;
            RenderSettings.fogEndDistance = 280;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = biome.ambientSky * .62f;
            RenderSettings.ambientEquatorColor = Color.Lerp(biome.ambientSky, biome.ambientGround, .5f) * .5f;
            RenderSettings.ambientGroundColor = biome.ambientGround * .4f;
        }

        /// <summary>Tank start slots (x, z) per team, ported from LAYOUT.</summary>
        public static readonly Vector2[][] Layout =
        {
            new[] { new Vector2(-5.5f, 14.8f), new Vector2(-2, 13.4f), new Vector2(2, 14.9f), new Vector2(5.6f, 13.8f) },
            new[] { new Vector2(-5.6f, -13.8f), new Vector2(-2, -14.9f), new Vector2(2, -13.4f), new Vector2(5.5f, -14.8f) },
        };

        public static void Generate(uint seed, bool training)
        {
            craters.Clear();
            if (mapRoot != null) Object.Destroy(mapRoot.gameObject);
            mapRoot = new GameObject("Map").transform;
            var rnd = new U.Rng(seed);
            float MK = training ? .6f : 1f;
            shapeK = MK;
            var slots = new List<Vector2>();
            foreach (var t in Layout) foreach (var s in t) slots.Add(s * MK);

            // outline
            for (int tries = 0; tries < 12; tries++)
            {
                float k = 1 - tries / 11f;
                shapeP = rnd.R(3.6f, 6);
                for (int i = 0; i < 3; i++) { sa[i] = rnd.R(.015f, .05f) * k; sf[i] = 2 + Mathf.Floor(rnd.Next() * (i + 1) * 3); sph[i] = rnd.R(0, 6.3f); }
                bool ok = true;
                foreach (var s in slots) if (EdgeSD(s.x, s.y) >= -1.25f) { ok = false; break; }
                if (ok) break;
                if (tries == 11) { shapeP = 7; sa[0] = sa[1] = sa[2] = 0; }
            }

            // hills, mirrored through the centre
            bumps.Clear();
            if (training) { bumps.Add(new Vector4(-3.2f, -1.5f, 1.6f, .35f)); bumps.Add(new Vector4(3.2f, 1.5f, 1.6f, .35f)); }
            else
            {
                int nb = 3 + (int)(rnd.Next() * 3);
                for (int k = 0, t = 0; k < nb && t < 200; t++)
                {
                    float r = rnd.R(2.2f, 4), x = rnd.R(-7, 7), z = rnd.R(-11.5f, -1), h = rnd.R(1.1f, 2.7f);
                    bool bad = false;
                    foreach (var s in slots) if (Vector2.Distance(s, new Vector2(x, z)) < r + 1.8f) { bad = true; break; }
                    foreach (var b in bumps) if (Vector2.Distance(new Vector2(b.x, b.y), new Vector2(x, z)) < (r + b.z) * .6f) { bad = true; break; }
                    if (bad) continue;
                    bumps.Add(new Vector4(x, z, r, h));
                    bumps.Add(new Vector4(-x, -z, r, h));
                    k++;
                }
                if (rnd.Next() < .6f) bumps.Add(new Vector4(rnd.R(-2, 2), 0, rnd.R(1.8f, 3), rnd.R(.8f, 1.8f)));
            }
            BuildGround();

            // cover, mirrored
            var placed = new List<Vector3>();
            bool Free(float x, float z, float r)
            {
                if (EdgeSD(x, z) >= -r - .7f || EdgeSD(-x, -z) >= -r - .7f) return false;
                foreach (var s in slots) if (Vector2.Distance(s, new Vector2(x, z)) < r + 2.1f) return false;
                foreach (var p in placed) if (Vector2.Distance(new Vector2(p.x, p.y), new Vector2(x, z)) < r + p.z + .7f) return false;
                return Mathf.Sqrt(x * x + z * z) > r + .6f;
            }

            // [count, radius, builder]
            var items = new List<(int n, System.Func<(float r, System.Action<float, float> build)> mk)>
            {
                (training ? 0 : 2, () => { int n = 2 + (int)(rnd.Next() * 2); bool ax = rnd.Next() < .6f; return (n * .55f + .2f, (x, z) => Barrier(x, z, n, ax)); }),
                (training ? 1 : 2, () => (1.1f, (x, z) => Crates(x, z, rnd))),
                (training ? 1 : 3, () => { float l = rnd.R(1.2f, 1.8f); bool ax = rnd.Next() < .6f; return (l / 2 + .35f, (x, z) => Sandbags(x, z, l, ax)); }),
                (training ? 1 : 4, () => { float r = rnd.R(.45f, .9f); return (r + .2f, (x, z) => RockObj(x, z, r, rnd)); }),
                (training ? 0 : 1, () => { float r = rnd.R(1.2f, 1.6f); return (r + .2f, (x, z) => RockObj(x, z, r, rnd)); }),
                (training ? 0 : 2, () => (.9f, (x, z) => Barrels(x, z))),
                (training ? 0 : 1, () => { float w = rnd.R(1.8f, 2.4f), d = rnd.R(1.4f, 1.8f), h = rnd.R(1.2f, 1.7f); return (Mathf.Max(w, d) / 2 + .5f, (x, z) => House(x, z, w, d, h)); }),
                (training ? 0 : 1 + (int)(rnd.Next() * 2), () => { float h = rnd.R(2.8f, 4.6f); return (.95f, (x, z) => Pillar(x, z, h, rnd)); }),
                (training ? 2 : 4 + (int)(rnd.Next() * 3), () => { float sc = rnd.R(.9f, 1.35f); bool pine = rnd.Next() < .5f; return (.6f, (x, z) => Tree(x, z, sc, pine, true)); }),
            };
            foreach (var it in items)
                for (int i = 0; i < it.n; i++)
                {
                    var (r, build) = it.mk();
                    for (int t = 0; t < 40; t++)
                    {
                        float x = rnd.R(-8, 8) * MK, z = rnd.R(-13, -.4f) * MK;
                        if (!Free(x, z, r)) continue;
                        placed.Add(new Vector3(x, z, r));
                        placed.Add(new Vector3(-x, -z, r));
                        build(x, z);
                        build(-x, -z);
                        break;
                    }
                }

            // scenery outside the field (visual only)
            for (int i = 0; i < 110; i++)
            {
                float x = rnd.R(-60, 60), z = rnd.R(-74, 74);
                if (EdgeSD(x, z) < 1.5f) continue;
                Tree(x, z, rnd.R(.9f, 1.8f), rnd.Next() < .45f, false);
            }
            for (int i = 0; i < 50; i++)
            {
                float x = rnd.R(-60, 60), z = rnd.R(-74, 74);
                if (EdgeSD(x, z) < 1.2f) continue;
                float r = rnd.R(.4f, 1.8f);
                var t = U.Part(mapRoot, U.Rock, new Vector3(x, H(x, z) + r * .2f, z), new Vector3(r * 2, r * rnd.R(1, 2), r * 2), rnd.Next() < .5f ? biome.rock : biome.rockD, new Vector3(0, rnd.R(0, 360), 0));
                t.name = "rock-deco";
            }
            // boundary posts along the outline
            Vector2? last = null;
            for (int i = 0; i < 720; i++)
            {
                float th = i / 720f * Mathf.PI * 2, dx = Mathf.Cos(th), dz = Mathf.Sin(th), lo = 0, hi = 40;
                for (int k = 0; k < 22; k++) { float m = (lo + hi) / 2; if (EdgeSD(dx * m, dz * m) > .35f) hi = m; else lo = m; }
                var p = new Vector2(dx * lo, dz * lo);
                if (last.HasValue && Vector2.Distance(p, last.Value) < 2.6f) continue;
                last = p;
                U.Cyl(mapRoot, new Vector3(p.x, H(p.x, p.y) + .3f, p.y), .065f, .7f, U.C(0xf2b72c));
            }
        }

        // ---------------- cover builders ----------------
        static Cover NewCover(string kind, float x, float z, float hp, Color[] pal, Vector3 colSize, Vector3 colCenter, float rotY = 0)
        {
            var go = new GameObject(kind) { layer = U.LayerCover };
            go.transform.SetParent(mapRoot, false);
            go.transform.position = new Vector3(x, H(x, z), z);
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = colSize;
            bc.center = colCenter;
            var c = go.AddComponent<Cover>();
            c.kind = kind;
            c.hp = c.maxHp = hp;
            c.palette = pal;
            return c;
        }

        static void Barrier(float x, float z, int n, bool alongX)
        {
            float len = n * 1.1f;
            var c = NewCover("barrier", x, z, 80, new[] { biome.barrier, biome.barrier * .8f, U.C(0xf2b72c) }, new Vector3(len, .9f, .5f), new Vector3(0, .45f, 0), alongX ? 0 : 90);
            for (int i = 0; i < n; i++)
            {
                float o = (i - (n - 1) / 2f) * 1.1f;
                U.Box(c.transform, new Vector3(o, .4f, 0), new Vector3(1.04f, .8f, .45f), biome.barrier);
                U.Box(c.transform, new Vector3(o, .82f, 0), new Vector3(1.04f, .06f, .47f), U.C(0xf2b72c));
            }
        }

        static void Crates(float x, float z, U.Rng rnd)
        {
            var pal = new[] { biome.crate, biome.crate * .8f, U.C(0x8a5a32) };
            var c = NewCover("crate", x, z, 15, pal, new Vector3(1.7f, 1.4f, .95f), new Vector3(.4f, .7f, .05f), rnd.R(-20, 20));
            U.Box(c.transform, new Vector3(0, .39f, 0), Vector3.one * .78f, biome.crate);
            U.Box(c.transform, new Vector3(.8f, .39f, .1f), Vector3.one * .78f, biome.crate * .9f);
            if (rnd.Next() < .7f) U.Box(c.transform, new Vector3(.4f, 1.09f, .05f), Vector3.one * .62f, biome.crate * 1.05f, new Vector3(0, 15, 0));
        }

        static void Sandbags(float x, float z, float len, bool alongX)
        {
            var c = NewCover("sandbags", x, z, 45, new[] { biome.sand, biome.sand * .85f, biome.sand * .7f }, new Vector3(len, .62f, .6f), new Vector3(0, .31f, 0), alongX ? 0 : 90);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / .42f));
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < n - row; i++)
                {
                    float o = (i - (n - row - 1) / 2f) * (len / n);
                    U.Ball(c.transform, new Vector3(o, .16f + row * .28f, 0), new Vector3(len / n * 1.15f, .32f, .55f), biome.sand * (row == 0 ? 1 : .93f));
                }
        }

        static void RockObj(float x, float z, float r, U.Rng rnd)
        {
            var c = NewCover("rock", x, z, 40 + r * 30, new[] { biome.rock, biome.rockD, biome.rock * .9f }, new Vector3(r * 1.7f, r * 1.3f, r * 1.7f), new Vector3(0, r * .55f, 0), rnd.R(0, 360));
            U.Part(c.transform, U.Rock, new Vector3(0, r * .55f, 0), new Vector3(r * 2, r * 1.5f, r * 2), biome.rock, new Vector3(rnd.R(-15, 15), 0, rnd.R(-15, 15)));
        }

        static void Barrels(float x, float z)
        {
            var c = NewCover("barrels", x, z, 10, new[] { U.C(0xc2452f), U.C(0x56703c), U.C(0x2b2a2e) }, new Vector3(1.2f, .9f, 1.1f), new Vector3(0, .45f, 0));
            U.Cyl(c.transform, new Vector3(-.3f, .45f, 0), .27f, .9f, U.C(0xc2452f));
            U.Cyl(c.transform, new Vector3(.3f, .45f, .15f), .27f, .9f, U.C(0x56703c));
            U.Cyl(c.transform, new Vector3(0, .45f, -.35f), .27f, .9f, U.C(0xc2452f));
        }

        static void House(float x, float z, float w, float d, float h)
        {
            var c = NewCover("house", x, z, 110, new[] { biome.wall, biome.roof, U.C(0x8a5a32), biome.wall * .85f }, new Vector3(w, h + .7f, d), new Vector3(0, (h + .7f) / 2, 0), Random.Range(-15f, 15f));
            U.Box(c.transform, new Vector3(0, h / 2, 0), new Vector3(w, h, d), biome.wall);
            var roof = U.Part(c.transform, U.Cone, new Vector3(0, h + .35f, 0), new Vector3(w * 1.25f, .75f, d * 1.25f), biome.roof, new Vector3(0, 45, 0));
            roof.localScale = new Vector3(Mathf.Max(w, d) * 1.4f, .75f, Mathf.Max(w, d) * 1.1f);
            U.Box(c.transform, new Vector3(0, .45f, d / 2 + .01f), new Vector3(.45f, .8f, .05f), U.C(0x8a5a32));
            U.Box(c.transform, new Vector3(w * .28f, h * .6f, d / 2 + .01f), new Vector3(.35f, .35f, .05f), U.C(0x3b4a5a));
        }

        static void Pillar(float x, float z, float h, U.Rng rnd)
        {
            var c = NewCover("pillar", x, z, 120, new[] { biome.rock, biome.rockD, biome.rock * .85f }, new Vector3(1.4f, h, 1.4f), new Vector3(0, h / 2, 0));
            float y = 0;
            for (int k = 0; k < 24 && y < h; k++)
            {
                float rr = Mathf.Max(.45f, 1 - k * .08f) * .75f, sh = rr * 1.2f;
                U.Part(c.transform, U.Rock, new Vector3(rnd.R(-.08f, .08f), y + sh / 2, rnd.R(-.08f, .08f)), new Vector3(rr * 2, sh, rr * 2), k % 2 == 0 ? biome.rock : biome.rockD, new Vector3(0, rnd.R(0, 360), 0));
                y += sh * .75f;
            }
        }

        public static void Tree(float x, float z, float s, bool pine, bool solid)
        {
            Transform t;
            if (solid)
            {
                var c = NewCover("tree", x, z, 20, new[] { biome.leaf, biome.leafD, biome.trunk }, new Vector3(.9f * s, 2.4f * s, .9f * s), new Vector3(0, 1.2f * s, 0));
                t = c.transform;
            }
            else
            {
                t = new GameObject("tree-deco").transform;
                t.SetParent(mapRoot, false);
                t.position = new Vector3(x, H(x, z), z);
            }
            U.Cyl(t, new Vector3(0, .35f * s, 0), .09f * s, .7f * s, biome.trunk);
            if (pine)
                for (int i = 0; i < 3; i++)
                    U.Part(t, U.Cone, new Vector3(0, s * (.95f + i * .42f), 0), new Vector3(1.25f * s * (1 - i * .22f), .85f * s, 1.25f * s * (1 - i * .22f)), i % 2 == 1 && biome.snow ? biome.leafD : biome.leaf);
            else
                U.Part(t, U.Rock, new Vector3(0, 1.3f * s, 0), new Vector3(1.35f * s, 1.3f * s, 1.35f * s), biome.leaf);
        }
    }
}
