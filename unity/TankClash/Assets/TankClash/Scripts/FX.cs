using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    /// <summary>Short-lived visual effect: moves, bounces on the terrain, spins, fades and shrinks.</summary>
    public class FXBit : MonoBehaviour
    {
        public Vector3 vel, spin;
        public float life, maxLife, gravity, drag, grow, bounce = .35f;
        public bool ground = true, fade, rest;
        public Vector3 baseScale;
        public Renderer rend;
        public Color color;
        MaterialPropertyBlock mpb;

        void Start()
        {
            baseScale = transform.localScale;
            if (fade) mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0) { Destroy(gameObject); return; }
            if (!rest)
            {
                vel.y -= gravity * dt;
                vel *= Mathf.Max(0, 1 - drag * dt);
                var p = transform.position + vel * dt;
                if (ground)
                {
                    float h = World.H(p.x, p.z) + baseScale.y * .5f;
                    if (p.y < h)
                    {
                        p.y = h;
                        if (Mathf.Abs(vel.y) < 1.2f) { rest = true; vel = Vector3.zero; spin = Vector3.zero; transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0); }
                        else { vel.y = -vel.y * bounce; vel.x *= .6f; vel.z *= .6f; spin *= .5f; }
                    }
                }
                transform.position = p;
                transform.Rotate(spin * dt, Space.World);
            }
            float k = life / maxLife;
            if (grow != 0) transform.localScale = baseScale * (1 + grow * (1 - k));
            else if (k < .3f) transform.localScale = baseScale * (k / .3f);
            if (fade && rend != null)
            {
                var c = color;
                c.a *= Mathf.Clamp01(k * 1.4f);
                rend.GetPropertyBlock(mpb);
                mpb.SetColor("_Color", c);
                mpb.SetColor("_BaseColor", c);
                rend.SetPropertyBlock(mpb);
            }
        }
    }

    public class FXLight : MonoBehaviour
    {
        public Light l;
        public float life, maxLife, peak;
        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0) { Destroy(gameObject); return; }
            l.intensity = peak * (life / maxLife);
        }
    }

    public static class FX
    {
        static Transform root;
        static Mesh cube, sphere, fxCube;
        static readonly Dictionary<int, Material> fxMats = new Dictionary<int, Material>();

        static Transform Root
        {
            get
            {
                if (root == null) root = new GameObject("FX").transform;
                return root;
            }
        }

        static Material FxMat(Color c)
        {
            int k = ((int)(c.r * 255) << 24) ^ ((int)(c.g * 255) << 16) ^ ((int)(c.b * 255) << 8) ^ (int)(c.a * 255);
            if (!fxMats.TryGetValue(k, out var m)) { m = U.Fx(c); fxMats[k] = m; }
            return m;
        }

        static FXBit Bit(Mesh mesh, Material mat, Vector3 pos, Vector3 scale, float life)
        {
            var go = new GameObject("fx");
            go.transform.SetParent(Root, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.transform.rotation = Random.rotation;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var b = go.AddComponent<FXBit>();
            b.life = b.maxLife = life;
            b.rend = r;
            return b;
        }

        /// <summary>Voxel debris: little cubes that fly, bounce, settle and shrink away.</summary>
        public static void Voxels(Vector3 at, int n, float power, Color[] palette, float size = .3f)
        {
            if (cube == null) cube = U.PrimMesh(PrimitiveType.Cube);
            for (int i = 0; i < n; i++)
            {
                var c = palette[Random.Range(0, palette.Length)] * Random.Range(.85f, 1.1f);
                c.a = 1;
                float s = size * Random.Range(.45f, 1.1f);
                var b = Bit(cube, U.Lit(c), at + Random.insideUnitSphere * .3f, Vector3.one * s, Random.Range(2.2f, 3.6f));
                var d = Random.insideUnitSphere;
                d.y = Mathf.Abs(d.y) + .6f;
                b.vel = d.normalized * power * Random.Range(.45f, 1.1f);
                b.spin = Random.insideUnitSphere * 540;
                b.gravity = 22;
                b.drag = .4f;
            }
        }

        public static void Dust(Vector3 at, float size, Color? col = null)
        {
            if (sphere == null) sphere = U.FxMesh(PrimitiveType.Sphere);
            var baseC = col ?? Color.Lerp(World.biome.ground, Color.white, .35f);
            int n = Mathf.Clamp((int)(size * 5), 4, 14);
            for (int i = 0; i < n; i++)
            {
                var c = baseC;
                c.a = .55f;
                var b = Bit(sphere, FxMat(c), at + new Vector3(Random.Range(-size, size) * .5f, Random.Range(0, .4f), Random.Range(-size, size) * .5f), Vector3.one * size * Random.Range(.35f, .6f), Random.Range(.9f, 1.6f));
                b.vel = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(.5f, 2f), Random.Range(-1.5f, 1.5f));
                b.gravity = -.6f;
                b.drag = 1.5f;
                b.grow = 1.4f;
                b.ground = false;
                b.fade = true;
                b.color = c;
            }
        }

        public static void Smoke(Vector3 at, float s, Color c, float life = .8f)
        {
            if (sphere == null) sphere = U.FxMesh(PrimitiveType.Sphere);
            var b = Bit(sphere, FxMat(c), at, Vector3.one * s, life);
            b.vel = Random.insideUnitSphere * .4f + Vector3.up * .5f;
            b.ground = false;
            b.grow = 1.5f;
            b.fade = true;
            b.color = c;
        }

        /// <summary>Explosion: flash ball, light, sparks, dust and voxel chunks.</summary>
        public static void Explosion(Vector3 at, float radius, Color[] debris)
        {
            if (sphere == null) sphere = U.FxMesh(PrimitiveType.Sphere);
            float r = Mathf.Max(.5f, radius);
            var fc = U.C(0xffd36b, .95f);
            var f = Bit(sphere, FxMat(fc), at, Vector3.one * r * .9f, .32f);
            f.ground = false; f.grow = 1.2f; f.fade = true; f.color = fc;
            var fc2 = U.C(0xff7a2e, .8f);
            var f2 = Bit(sphere, FxMat(fc2), at + Vector3.up * .2f, Vector3.one * r * .6f, .5f);
            f2.ground = false; f2.grow = 1.6f; f2.fade = true; f2.color = fc2; f2.vel = Vector3.up * 1.5f;

            var lg = new GameObject("flash");
            lg.transform.SetParent(Root, false);
            lg.transform.position = at + Vector3.up * .8f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = U.C(0xffb347);
            l.range = r * 5;
            var fl = lg.AddComponent<FXLight>();
            fl.l = l; fl.life = fl.maxLife = .3f; fl.peak = 6;

            for (int i = 0; i < 10; i++)
            {
                var sc = U.C(0xffe08a);
                var s = Bit(fxCube ?? (fxCube = U.FxMesh(PrimitiveType.Cube)), FxMat(sc), at, Vector3.one * .08f, Random.Range(.3f, .6f));
                var d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y) + .3f;
                s.vel = d.normalized * Random.Range(6, 11) * Mathf.Sqrt(r);
                s.gravity = 14; s.ground = false; s.fade = true; s.color = sc;
            }
            Dust(at, r * 1.1f);
            for (int i = 0; i < 4; i++) Smoke(at + Random.insideUnitSphere * r * .4f + Vector3.up * .5f, r * .5f, U.C(0x3a3a3a, .45f), Random.Range(1.2f, 2f));
            if (debris != null) Voxels(at + Vector3.up * .15f, Mathf.Clamp((int)(r * 14), 8, 42), 4 + r * 2.2f, debris, .18f + r * .05f);
        }

        public static void Muzzle(Vector3 at, Vector3 dir, float s)
        {
            if (sphere == null) sphere = U.FxMesh(PrimitiveType.Sphere);
            var c = U.C(0xffd36b, .95f);
            var b = Bit(sphere, FxMat(c), at, Vector3.one * .45f * s, .12f);
            b.ground = false; b.grow = 1.2f; b.fade = true; b.color = c;
            for (int i = 0; i < 3; i++)
            {
                var sm = U.C(0xd8d2c8, .5f);
                var p = Bit(sphere, FxMat(sm), at + dir * (.2f + i * .25f), Vector3.one * .35f * s, .7f);
                p.vel = dir * (2.5f - i * .6f) + Vector3.up * .4f; p.drag = 2.5f; p.ground = false; p.grow = 1.8f; p.fade = true; p.color = sm;
            }
        }

        public static Material TrailMat(Color c) => FxMat(c);
    }
}
