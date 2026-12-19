using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TankClash
{
    /// <summary>Small helpers: colours, cached materials and primitive meshes, layers.</summary>
    public static class U
    {
        // User layers (unnamed layers work fine from code). Change these if your project already uses them.
        public const int LayerGround = 8, LayerTank = 9, LayerCover = 10;
        public const int MaskGround = 1 << LayerGround, MaskTank = 1 << LayerTank, MaskCover = 1 << LayerCover;
        public const int MaskSolid = MaskGround | MaskTank | MaskCover;

        public static Color C(int hex, float a = 1f) =>
            new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a);

        static Shader lit, fx;
        static readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();

        public static bool IsURP => GraphicsSettings.currentRenderPipeline != null;

        public static Shader LitShader
        {
            get
            {
                if (lit == null)
                {
                    if (IsURP) lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (lit == null) lit = Shader.Find("Standard");
                    if (lit == null) lit = Shader.Find("Diffuse");
                }
                return lit;
            }
        }

        /// <summary>Unlit, vertex-coloured and alpha-blended: works in both Built-in and URP.</summary>
        public static Shader FxShader
        {
            get
            {
                if (fx == null) fx = Shader.Find("Sprites/Default");
                return fx;
            }
        }

        public static Material Lit(Color c)
        {
            int key = ((int)(c.r * 255) << 16) | ((int)(c.g * 255) << 8) | (int)(c.b * 255);
            if (litCache.TryGetValue(key, out var m) && m != null) return m;
            m = NewLit(c);
            litCache[key] = m;
            return m;
        }

        public static Material NewLit(Color c)
        {
            var m = new Material(LitShader) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .12f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", .1f);
            m.enableInstancing = true;
            return m;
        }

        public static Material Fx(Color c)
        {
            var m = new Material(FxShader) { color = c };
            return m;
        }

        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();

        public static Mesh PrimMesh(PrimitiveType t)
        {
            if (meshes.TryGetValue(t, out var m) && m != null) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            meshes[t] = m;
            return m;
        }

        static readonly Dictionary<PrimitiveType, Mesh> fxMeshes = new Dictionary<PrimitiveType, Mesh>();

        /// <summary>Copy of a primitive mesh with white vertex colours (for the vertex-coloured FX shader).</summary>
        public static Mesh FxMesh(PrimitiveType t)
        {
            if (fxMeshes.TryGetValue(t, out var m) && m != null) return m;
            m = Object.Instantiate(PrimMesh(t));
            m.name = "fx-" + t;
            WhiteColors(m);
            fxMeshes[t] = m;
            return m;
        }

        public static void WhiteColors(Mesh m)
        {
            var c = new Color32[m.vertexCount];
            for (int i = 0; i < c.Length; i++) c[i] = new Color32(255, 255, 255, 255);
            m.colors32 = c;
        }

        static Mesh cone, octa;

        /// <summary>A low-poly cone (pointing +Y, base radius .5, height 1, centred).</summary>
        public static Mesh Cone
        {
            get
            {
                if (cone != null) return cone;
                const int n = 8;
                var v = new List<Vector3>();
                var tr = new List<int>();
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                    var p0 = new Vector3(Mathf.Cos(a0) * .5f, -.5f, Mathf.Sin(a0) * .5f);
                    var p1 = new Vector3(Mathf.Cos(a1) * .5f, -.5f, Mathf.Sin(a1) * .5f);
                    int b = v.Count;
                    v.Add(p0); v.Add(new Vector3(0, .5f, 0)); v.Add(p1);
                    tr.Add(b); tr.Add(b + 1); tr.Add(b + 2);
                    b = v.Count;
                    v.Add(p1); v.Add(new Vector3(0, -.5f, 0)); v.Add(p0);
                    tr.Add(b); tr.Add(b + 1); tr.Add(b + 2);
                }
                cone = new Mesh { name = "tc-cone" };
                cone.SetVertices(v);
                cone.SetTriangles(tr, 0);
                cone.RecalculateNormals();
                cone.RecalculateBounds();
                return cone;
            }
        }

        /// <summary>A faceted "rock" (octahedron-ish blob), radius .5.</summary>
        public static Mesh Rock
        {
            get
            {
                if (octa != null) return octa;
                var pts = new[]
                {
                    new Vector3(0, .5f, 0), new Vector3(0, -.45f, 0), new Vector3(.5f, .05f, 0), new Vector3(-.48f, 0, .05f),
                    new Vector3(0, .02f, .5f), new Vector3(.05f, 0, -.5f), new Vector3(.33f, .3f, .32f), new Vector3(-.3f, .28f, -.32f)
                };
                int[] tris =
                {
                    0, 4, 6, 0, 6, 2, 0, 2, 5, 0, 5, 7, 0, 7, 3, 0, 3, 4,
                    1, 6, 4, 1, 2, 6, 1, 5, 2, 1, 7, 5, 1, 3, 7, 1, 4, 3
                };
                var v = new List<Vector3>();
                var t = new List<int>();
                for (int i = 0; i < tris.Length; i++) { v.Add(pts[tris[i]]); t.Add(i); }
                octa = new Mesh { name = "tc-rock" };
                octa.SetVertices(v);
                octa.SetTriangles(t, 0);
                octa.RecalculateNormals();
                octa.RecalculateBounds();
                return octa;
            }
        }

        /// <summary>Visual-only part (no collider).</summary>
        public static Transform Part(Transform parent, Mesh mesh, Vector3 localPos, Vector3 scale, Color color, Vector3 euler = default, bool shadows = true)
        {
            var go = new GameObject("p");
            go.layer = parent != null ? parent.gameObject.layer : 0;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localEulerAngles = euler;
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lit(color);
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return t;
        }

        public static Transform Box(Transform p, Vector3 pos, Vector3 size, Color c, Vector3 euler = default) => Part(p, PrimMesh(PrimitiveType.Cube), pos, size, c, euler);
        public static Transform Cyl(Transform p, Vector3 pos, float r, float h, Color c, Vector3 euler = default) => Part(p, PrimMesh(PrimitiveType.Cylinder), pos, new Vector3(r * 2, h * .5f, r * 2), c, euler);
        public static Transform Ball(Transform p, Vector3 pos, Vector3 size, Color c) => Part(p, PrimMesh(PrimitiveType.Sphere), pos, size, c);

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform ch in go.transform) SetLayerRecursive(ch.gameObject, layer);
        }

        public static float AngLerp(float a, float b, float t)
        {
            float d = Mathf.Repeat(b - a + Mathf.PI, Mathf.PI * 2) - Mathf.PI;
            return a + d * t;
        }

        public static float AngDiff(float a, float b) => Mathf.Repeat(b - a + Mathf.PI, Mathf.PI * 2) - Mathf.PI;

        public static T[] FindAll<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#else
            return Object.FindObjectsOfType<T>();
#endif
        }

        public static T FindAny<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindAnyObjectByType<T>();
#else
            return Object.FindObjectOfType<T>();
#endif
        }

        public static float Rand(float a, float b) => Random.Range(a, b);

        /// <summary>Deterministic small RNG (same as mulberry32 in the prototype).</summary>
        public class Rng
        {
            uint s;
            public Rng(uint seed) { s = seed; }
            public float Next()
            {
                unchecked
                {
                    s += 0x6D2B79F5;
                    uint t = s;
                    t = (t ^ (t >> 15)) * (t | 1);
                    t ^= t + (t ^ (t >> 7)) * (t | 61);
                    return ((t ^ (t >> 14)) >> 0) / 4294967296f;
                }
            }
            public float R(float a, float b) => a + Next() * (b - a);
        }
    }
}
