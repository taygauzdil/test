using System.Collections.Generic;
using UnityEngine;

namespace TankClash
{
    /// <summary>Procedurally generated sound effects (no audio files needed).</summary>
    public static class Sfx
    {
        public static bool On = true;
        const int SR = 44100;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static AudioSource[] voices;
        static int next;
        static AudioSource engine;

        static void Init()
        {
            if (voices != null) return;
            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            voices = new AudioSource[12];
            for (int i = 0; i < voices.Length; i++) { voices[i] = go.AddComponent<AudioSource>(); voices[i].playOnAwake = false; }
            engine = go.AddComponent<AudioSource>();
            engine.loop = true;
            engine.volume = 0;
            engine.clip = Make("engine", 1.0f, (t, r) =>
            {
                float f = 38 + 4 * Mathf.Sin(t * 6.283f * 3);
                float saw = 2 * (t * f % 1) - 1;
                float thump = Mathf.Sin(t * 6.283f * 11) > .2f ? 1 : .55f;
                return (saw * .5f + (r - .5f) * .25f) * thump * .6f;
            }, false);
            engine.Play();
        }

        delegate float Gen(float t, float rnd);

        static AudioClip Make(string name, float len, Gen g, bool fadeOut = true)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float v = g(t, (float)rng.NextDouble());
                lp += (v - lp) * .5f; // soften harsh highs
                d[i] = lp * (fadeOut ? Mathf.Clamp01((len - t) / .03f) : 1);
            }
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        // simple one-pole low-passed noise generator state per clip
        static float NoiseLP(ref float s, float r, float k) { s += ((r * 2 - 1) - s) * k; return s; }

        static AudioClip Get(string key)
        {
            if (clips.TryGetValue(key, out var c)) return c;
            float s1 = 0, s2 = 0;
            switch (key)
            {
                case "fire":
                    c = Make(key, .9f, (t, r) =>
                    {
                        float crack = (r * 2 - 1) * Mathf.Exp(-t * 60);
                        float body = NoiseLP(ref s1, r, .08f) * 3 * Mathf.Exp(-t * 7);
                        float sub = Mathf.Sin(6.283f * (70 - 30 * t) * t) * Mathf.Exp(-t * 6);
                        return Mathf.Clamp(crack * .6f + body * .7f + sub * .8f, -1, 1);
                    });
                    break;
                case "snipe":
                    c = Make(key, .6f, (t, r) =>
                    {
                        float crack = (r * 2 - 1) * Mathf.Exp(-t * 90);
                        float ring = Mathf.Sin(6.283f * 900 * t) * Mathf.Exp(-t * 30) * .2f;
                        float body = NoiseLP(ref s1, r, .2f) * 2 * Mathf.Exp(-t * 14);
                        return Mathf.Clamp(crack * .8f + ring + body * .5f, -1, 1);
                    });
                    break;
                case "rocket":
                    c = Make(key, 1.1f, (t, r) =>
                    {
                        float hiss = NoiseLP(ref s1, r, .35f) * Mathf.Exp(-t * 2.5f) * .8f;
                        float pop = NoiseLP(ref s2, r, .06f) * 3 * Mathf.Exp(-t * 18);
                        return Mathf.Clamp(hiss + pop, -1, 1);
                    });
                    break;
                case "mortar":
                    c = Make(key, .8f, (t, r) =>
                    {
                        float thump = Mathf.Sin(6.283f * (95 - 60 * t) * t) * Mathf.Exp(-t * 9);
                        float air = NoiseLP(ref s1, r, .05f) * 2.5f * Mathf.Exp(-t * 10);
                        return Mathf.Clamp(thump + air * .5f, -1, 1);
                    });
                    break;
                case "boom":
                    c = Make(key, 2.2f, (t, r) =>
                    {
                        float crack = (r * 2 - 1) * Mathf.Exp(-t * 40);
                        float body = NoiseLP(ref s1, r, .04f) * 4.5f * Mathf.Exp(-t * 3.2f);
                        float sub = Mathf.Sin(6.283f * (55 - 25 * t) * t) * Mathf.Exp(-t * 3.5f);
                        float rumble = NoiseLP(ref s2, r, .012f) * 6 * Mathf.Exp(-t * 1.6f);
                        return Mathf.Clamp(crack * .5f + body * .6f + sub * .7f + rumble * .5f, -1, 1);
                    });
                    break;
                case "small":
                    c = Make(key, 1.0f, (t, r) =>
                    {
                        float crack = (r * 2 - 1) * Mathf.Exp(-t * 50);
                        float body = NoiseLP(ref s1, r, .07f) * 3.5f * Mathf.Exp(-t * 6);
                        return Mathf.Clamp(crack * .5f + body * .6f, -1, 1);
                    });
                    break;
                case "crash":
                    c = Make(key, .9f, (t, r) =>
                    {
                        float n = NoiseLP(ref s1, r, .25f) * 1.6f * Mathf.Exp(-t * 6);
                        float knock = Mathf.Sin(6.283f * 180 * t) * Mathf.Exp(-t * 25) * .5f;
                        float rattle = (Mathf.Sin(t * 80) > .6f ? 1 : 0) * (r - .5f) * Mathf.Exp(-t * 4);
                        return Mathf.Clamp(n + knock + rattle, -1, 1);
                    });
                    break;
                case "hit":
                    c = Make(key, .5f, (t, r) => Mathf.Clamp(Mathf.Sin(6.283f * 320 * t) * Mathf.Exp(-t * 18) * .6f + (r - .5f) * Mathf.Exp(-t * 30), -1, 1));
                    break;
                case "click":
                    c = Make(key, .08f, (t, r) => Mathf.Sin(6.283f * 1200 * t) * Mathf.Exp(-t * 70) * .6f);
                    break;
                case "jet":
                    c = Make(key, 2.6f, (t, r) =>
                    {
                        float env = Mathf.Exp(-Mathf.Pow((t - 1.1f) / .55f, 2));
                        return NoiseLP(ref s1, r, .15f + env * .3f) * 2.2f * env;
                    });
                    break;
                case "whistle":
                    c = Make(key, .9f, (t, r) => Mathf.Sin(6.283f * (1400 - 900 * t) * t) * .25f * Mathf.Clamp01(t * 6));
                    break;
                case "turn":
                    c = Make(key, .5f, (t, r) => (Mathf.Sin(6.283f * 660 * t) * .4f + Mathf.Sin(6.283f * (t < .15f ? 880 : 990) * t) * .3f) * Mathf.Exp(-t * 6));
                    break;
                case "win":
                    c = Make(key, 1.6f, (t, r) =>
                    {
                        float f = t < .2f ? 523 : t < .4f ? 659 : t < .6f ? 784 : 1046;
                        return Mathf.Sin(6.283f * f * t) * .35f * Mathf.Exp(-(t % .2f) * 4);
                    });
                    break;
                case "lose":
                    c = Make(key, 1.4f, (t, r) =>
                    {
                        float f = t < .3f ? 392 : t < .6f ? 330 : 262;
                        return Mathf.Sin(6.283f * f * t) * .35f * Mathf.Exp(-(t % .3f) * 3);
                    });
                    break;
                default:
                    c = Make(key, .1f, (t, r) => 0);
                    break;
            }
            clips[key] = c;
            return c;
        }

        public static void Play(string key, float vol = 1, float pitch = 1)
        {
            Init();
            if (!On) return;
            var v = voices[next++ % voices.Length];
            v.clip = Get(key);
            v.volume = Mathf.Clamp01(vol);
            v.pitch = pitch * Random.Range(.94f, 1.06f);
            v.Play();
        }

        /// <summary>Engine loop, 0 = idle/silent, 1 = full throttle.</summary>
        public static void Engine(float throttle)
        {
            Init();
            float target = On ? throttle * .35f : 0;
            engine.volume = Mathf.MoveTowards(engine.volume, target, Time.deltaTime * 1.5f);
            engine.pitch = .8f + throttle * .5f;
        }

        public static void Prewarm()
        {
            Init();
            foreach (var k in new[] { "fire", "snipe", "rocket", "mortar", "boom", "small", "crash", "hit", "click", "jet", "whistle", "turn" }) Get(k);
        }
    }
}
