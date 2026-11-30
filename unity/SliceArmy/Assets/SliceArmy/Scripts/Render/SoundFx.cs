// SLICE ARMY — procedural sound effects (port of the WebAudio synth in js/fx.js). No audio assets needed:
// every clip is synthesized at startup with oscillators, noise and swept biquad filters.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SliceArmy
{
    public sealed class SoundFx
    {
        const int SR = 44100;
        readonly AudioSource src;
        readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        readonly Dictionary<string, float> last = new Dictionary<string, float>();
        readonly System.Random rnd = new System.Random(7);
        public bool Enabled = true;
        const float Master = 0.5f;

        public SoundFx(GameObject host)
        {
            src = host.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0;
            Build();
        }

        // ------------------------------------------------------------------ synthesis primitives
        enum Wave { Sine, Triangle, Square, Saw }
        enum Filt { Low, High, Band }
        sealed class Buf { public float[] d; public Buf(float sec) { d = new float[Mathf.CeilToInt(sec * SR) + 1]; } }

        void Tone(Buf b, float freq, float dur, Wave w, float vol, float slide = 0, float delay = 0)
        {
            int s0 = (int)(delay * SR), n = (int)(dur * SR); double ph = 0;
            for (int i = 0; i < n && s0 + i < b.d.Length; i++)
            {
                float t = i / (float)SR;
                float f = slide > 0 ? freq * Mathf.Pow(slide, t / dur) : freq;
                ph += f / SR; float x = (float)(ph - Math.Floor(ph));
                float v = w == Wave.Sine ? Mathf.Sin(x * Mathf.PI * 2) : w == Wave.Triangle ? 1 - 4 * Mathf.Abs(x - 0.5f) : w == Wave.Square ? (x < 0.5f ? 1 : -1) : 2 * x - 1;
                // envelope: exp attack 0.0001 → vol in 10 ms, exp decay to 0.0001 at dur
                float env = t < 0.01f ? 0.0001f * Mathf.Pow(vol / 0.0001f, t / 0.01f) : vol * Mathf.Pow(0.0001f / vol, (t - 0.01f) / Mathf.Max(0.001f, dur - 0.01f));
                b.d[s0 + i] += v * env;
            }
        }

        void Noise(Buf b, float dur, float f0, float f1, float q, float vol, Filt type, float delay = 0)
        {
            int s0 = (int)(delay * SR), n = (int)(dur * SR);
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0, b0 = 0, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
            for (int i = 0; i < n && s0 + i < b.d.Length; i++)
            {
                float t = i / (float)SR;
                if (i % 32 == 0)
                {
                    double f = Math.Max(30, f0 * Math.Pow(Math.Max(30, f1) / f0, t / dur));
                    double w0 = 2 * Math.PI * Math.Min(f, SR * 0.45) / SR, cs = Math.Cos(w0), alpha = Math.Sin(w0) / (2 * Math.Max(0.1, q));
                    double a0;
                    if (type == Filt.Low) { b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; a0 = 1 + alpha; a1 = -2 * cs; a2 = 1 - alpha; }
                    else if (type == Filt.High) { b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; a0 = 1 + alpha; a1 = -2 * cs; a2 = 1 - alpha; }
                    else { b0 = alpha; b1 = 0; b2 = -alpha; a0 = 1 + alpha; a1 = -2 * cs; a2 = 1 - alpha; }
                    b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
                }
                double x = rnd.NextDouble() * 2 - 1;
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                float env = vol * Mathf.Pow(0.001f / vol, t / dur);
                b.d[s0 + i] += (float)y * env;
            }
        }

        AudioClip Make(string name, Buf b)
        {
            var data = new float[b.d.Length];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(b.d[i] * Master, -1, 1);
            var c = AudioClip.Create(name, data.Length, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        void Build()
        {
            AudioClip[] Variants(string name, int count, Action<Buf, int> f, float len)
            {
                var a = new AudioClip[count];
                for (int i = 0; i < count; i++) { var b = new Buf(len); f(b, i); a[i] = Make(name + i, b); }
                return a;
            }
            clips["slash"] = Variants("slash", 2, (b, i) => { Noise(b, 0.22f, 5000, 900, 1.2f, 0.55f, Filt.Band); Tone(b, 1400, 0.12f, Wave.Triangle, 0.08f, 0.4f); }, 0.3f);
            clips["cut"] = Variants("cut", 2, (b, i) => { Noise(b, 0.09f, 3000, 2000, 4, 0.35f, Filt.High); Tone(b, 2600, 0.07f, Wave.Square, 0.04f, 0.6f); }, 0.15f);
            clips["grind"] = Variants("grind", 3, (b, i) => { float v = 0.2f + i * 0.15f; Noise(b, 0.35f, 400, 120, 2, v, Filt.Low); Tone(b, 70, 0.3f, Wave.Saw, v * 0.4f, 0.7f); Tone(b, 110, 0.22f, Wave.Square, v * 0.15f, 0.6f, 0.05f); }, 0.45f);
            clips["spawn"] = Variants("spawn", 3, (b, i) => { float[] f = { 523, 659, 784, 1046 }; int k = 2 + Mathf.Min(2, i + 1); for (int j = 0; j < k; j++) Tone(b, f[j], 0.18f, Wave.Triangle, 0.13f, 1.01f, j * 0.06f); }, 0.5f);
            clips["hit0"] = Variants("hitL", 2, (b, i) => Noise(b, 0.08f, 1800, 400, 1, 0.18f, Filt.Low), 0.12f);
            clips["hit1"] = Variants("hitH", 2, (b, i) => { Noise(b, 0.22f, 600, 80, 1, 0.45f, Filt.Low); Tone(b, 90, 0.25f, Wave.Sine, 0.35f, 0.4f); }, 0.3f);
            clips["bow"] = Variants("bow", 2, (b, i) => { Tone(b, 420, 0.1f, Wave.Triangle, 0.06f, 1.6f); Noise(b, 0.12f, 2500, 5000, 3, 0.07f, Filt.Band); }, 0.15f);
            clips["death"] = Variants("death", 1, (b, i) => Tone(b, 380, 0.25f, Wave.Square, 0.05f, 0.4f), 0.3f);
            clips["coin"] = Variants("coin", 1, (b, i) => { Tone(b, 1320, 0.08f, Wave.Square, 0.06f); Tone(b, 1760, 0.16f, Wave.Square, 0.06f, 1, 0.07f); }, 0.3f);
            clips["whoosh"] = Variants("whoosh", 2, (b, i) => Noise(b, 0.4f, 300, 2400, 0.8f, 0.25f, Filt.Band), 0.45f);
            clips["horn"] = Variants("horn", 1, (b, i) => { float[] f = { 196, 262, 330 }; for (int j = 0; j < 3; j++) Tone(b, f[j], 0.6f, Wave.Saw, 0.07f, 1, j * 0.02f); }, 0.7f);
            clips["win"] = Variants("win", 1, (b, i) => { float[] f = { 523, 659, 784, 1046, 1318 }; for (int j = 0; j < f.Length; j++) Tone(b, f[j], 0.3f, Wave.Triangle, 0.14f, 1, j * 0.11f); }, 0.9f);
            clips["lose"] = Variants("lose", 1, (b, i) => { float[] f = { 392, 330, 262, 196 }; for (int j = 0; j < f.Length; j++) Tone(b, f[j], 0.38f, Wave.Triangle, 0.12f, 0.98f, j * 0.16f); }, 0.9f);
            clips["click"] = Variants("click", 1, (b, i) => Tone(b, 880, 0.05f, Wave.Square, 0.05f), 0.08f);
            clips["upgrade"] = Variants("upgrade", 1, (b, i) => { float[] f = { 660, 880, 1100, 1320 }; for (int j = 0; j < f.Length; j++) Tone(b, f[j], 0.14f, Wave.Square, 0.06f, 1, j * 0.05f); }, 0.4f);
        }

        bool Ok(string key, float gap)
        {
            if (!Enabled) return false;
            float t = Time.unscaledTime;
            if (gap > 0 && last.TryGetValue(key, out var l) && t - l < gap) return false;
            last[key] = t; return true;
        }
        void Play(string key, int variant = -1)
        {
            if (!clips.TryGetValue(key, out var a) || a.Length == 0) return;
            src.PlayOneShot(a[variant >= 0 ? Mathf.Min(variant, a.Length - 1) : rnd.Next(a.Length)]);
        }

        public void Slash() { if (Ok("slash", 0.05f)) Play("slash"); }
        public void Cut() { if (Ok("cut", 0.03f)) Play("cut"); }
        public void Grind(float size) { if (Ok("grind", 0.06f)) Play("grind", size < 20 ? 0 : size < 45 ? 1 : 2); }
        public void Spawn(int n) { if (Ok("spawn", 0.08f)) Play("spawn", Mathf.Clamp(n - 1, 0, 2)); }
        public void Hit(bool heavy) { if (Ok("hit" + heavy, heavy ? 0.05f : 0.035f)) Play(heavy ? "hit1" : "hit0"); }
        public void Bow() { if (Ok("bow", 0.05f)) Play("bow"); }
        public void Death() { if (Ok("death", 0.06f)) Play("death"); }
        public void Coin() { if (Ok("coin", 0.03f)) Play("coin"); }
        public void Whoosh() { if (Ok("whoosh", 0.1f)) Play("whoosh"); }
        public void Horn() { if (Ok("horn", 0.5f)) Play("horn"); }
        public void Win() => Play("win");
        public void Lose() => Play("lose");
        public void Click() { if (Ok("click", 0.03f)) Play("click"); }
        public void Upgrade() => Play("upgrade");
    }
}
