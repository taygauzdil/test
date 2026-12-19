using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TankClash
{
    /// <summary>Cross-input pointer list (touch and mouse; legacy Input Manager or the Input System package).</summary>
    public static class Pointers
    {
        public class P { public int id; public Vector2 pos, start, last; public bool began, ended; public float t0; }
        public static readonly List<P> List = new List<P>();
        static readonly Dictionary<int, P> live = new Dictionary<int, P>();
        static int frame = -1;
        public static float Scroll;

        public static void Poll()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            List.Clear();
            var seen = new HashSet<int>();
            Scroll = 0;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var ts = UnityEngine.InputSystem.Touchscreen.current;
            if (ts != null)
            {
                foreach (var tc in ts.touches)
                {
                    if (!tc.press.isPressed && !tc.press.wasReleasedThisFrame) continue;
                    Feed(tc.touchId.ReadValue() + 10, tc.position.ReadValue(), tc.press.isPressed, seen);
                }
            }
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null)
            {
                bool down = m.leftButton.isPressed;
                if (down || live.ContainsKey(0)) Feed(0, m.position.ReadValue(), down, seen);
                Scroll = m.scroll.ReadValue().y / 120f;
            }
#else
            for (int i = 0; i < Input.touchCount; i++)
            {
                var tc = Input.GetTouch(i);
                bool down = tc.phase != TouchPhase.Ended && tc.phase != TouchPhase.Canceled;
                Feed(tc.fingerId + 10, tc.position, down, seen);
            }
            if (Input.touchCount == 0 && Input.mousePresent)
            {
                bool down = Input.GetMouseButton(0);
                if (down || live.ContainsKey(0)) Feed(0, Input.mousePosition, down, seen);
                Scroll = Input.mouseScrollDelta.y;
            }
#endif
            // pointers that vanished without an "up" event
            var gone = new List<int>();
            foreach (var kv in live) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) { var p = live[id]; p.ended = true; p.began = false; List.Add(p); live.Remove(id); }
        }

        static void Feed(int id, Vector2 pos, bool down, HashSet<int> seen)
        {
            seen.Add(id);
            if (!live.TryGetValue(id, out var p))
            {
                if (!down) return;
                p = new P { id = id, pos = pos, start = pos, last = pos, began = true, t0 = Time.unscaledTime };
                live[id] = p;
                List.Add(p);
                return;
            }
            p.began = false;
            p.last = p.pos;
            p.pos = pos;
            if (!down) { p.ended = true; live.Remove(id); }
            List.Add(p);
        }

        public static bool Key(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return false;
            switch (k)
            {
                case KeyCode.W: return kb.wKey.isPressed;
                case KeyCode.A: return kb.aKey.isPressed;
                case KeyCode.S: return kb.sKey.isPressed;
                case KeyCode.D: return kb.dKey.isPressed;
                case KeyCode.UpArrow: return kb.upArrowKey.isPressed;
                case KeyCode.DownArrow: return kb.downArrowKey.isPressed;
                case KeyCode.LeftArrow: return kb.leftArrowKey.isPressed;
                case KeyCode.RightArrow: return kb.rightArrowKey.isPressed;
            }
            return false;
#else
            return Input.GetKey(k);
#endif
        }
    }

    /// <summary>Tiny uGUI builder: everything is made from code, with generated rounded sprites.</summary>
    public static class UI
    {
        public static Canvas canvas;
        public static CanvasScaler scaler;
        public static RectTransform root;
        public static Font font;
        static Sprite round, circle, ring;

        public class Btn { public RectTransform rt; public Action onClick; public Func<bool> enabled; public Image img; }
        public static readonly List<Btn> Buttons = new List<Btn>();
        static readonly List<RectTransform> blockers = new List<RectTransform>();

        public static void Init()
        {
            font = Resources.Load<Font>("LilitaOne"); // cartoon display font (SIL OFL), same as the HTML prototype
            if (font == null)
            {
#if UNITY_2022_2_OR_NEWER
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            }
            var go = new GameObject("HUD");
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var sc = go.AddComponent<CanvasScaler>();
            scaler = sc;
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1080, 1920);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = .5f;
            root = go.GetComponent<RectTransform>();
            round = MakeRound(64, 22, false);
            circle = MakeRound(128, 64, false);
            ring = MakeRound(128, 64, true);
        }

        static Sprite MakeRound(int size, int radius, bool hollow)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + .5f, radius, size - radius), cy = Mathf.Clamp(y + .5f, radius, size - radius);
                float d = Mathf.Sqrt((x + .5f - cx) * (x + .5f - cx) + (y + .5f - cy) * (y + .5f - cy));
                float a = Mathf.Clamp01(radius - d + .5f);
                if (hollow) a *= Mathf.Clamp01(d - (radius - 9) + .5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            t.SetPixels32(px);
            t.Apply();
            float b = Mathf.Min(radius, size / 2 - 1);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color c, bool circular = false)
        {
            var rt = Rect(parent, name, anchor, anchor, new Vector2(.5f, .5f), pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = circular ? circle : round;
            img.type = Image.Type.Sliced;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Image Fill(Transform parent, string name, Color c, float inset = 0)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-inset * 2, -inset * 2));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = round;
            img.type = Image.Type.Sliced;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Image Ring(Transform parent, Vector2 size, Color c)
        {
            var rt = Rect(parent, "ring", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = ring;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool bold = true, bool outline = true)
        {
            var rt = Rect(parent, "txt", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var tx = rt.gameObject.AddComponent<Text>();
            tx.font = font;
            tx.text = text;
            tx.fontSize = size;
            tx.color = c;
            tx.alignment = align;
            tx.fontStyle = FontStyle.Normal;
            tx.fontSize = Mathf.RoundToInt(size * 1.15f);
            tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            tx.verticalOverflow = VerticalWrapMode.Overflow;
            tx.raycastTarget = false;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, .55f);
                o.effectDistance = new Vector2(3, -3);
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0, 0, 0, .35f);
                sh.effectDistance = new Vector2(0, -6);
            }
            return tx;
        }

        /// <summary>A rounded button with a darker base ("3D" look).</summary>
        public static Btn Button(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Action onClick, int fontSize = 44)
        {
            var baseImg = Panel(parent, "btn-" + text, anchor, pos, size, c * .62f + new Color(0, 0, 0, .38f));
            var face = Panel(baseImg.transform, "face", new Vector2(.5f, .5f), new Vector2(0, 5), size - new Vector2(0, 10), c);
            Fill(face.transform, "shine", new Color(1, 1, 1, .18f), 0).rectTransform.anchorMin = new Vector2(0, .5f);
            Label(face.transform, text, fontSize, Color.white);
            var b = new Btn { rt = baseImg.rectTransform, onClick = onClick, img = face };
            Buttons.Add(b);
            return b;
        }

        public static void Block(RectTransform rt) { if (!blockers.Contains(rt)) blockers.Add(rt); }

        public static bool Visible(RectTransform rt)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;
            var cg = rt.GetComponentInParent<CanvasGroup>();
            return cg == null || cg.blocksRaycasts;
        }

        public static bool Hit(RectTransform rt, Vector2 screen) => Visible(rt) && RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null);

        public static Btn ButtonAt(Vector2 screen)
        {
            for (int i = Buttons.Count - 1; i >= 0; i--)
            {
                var b = Buttons[i];
                if (b.rt == null) { Buttons.RemoveAt(i); continue; }
                if (Hit(b.rt, screen) && (b.enabled == null || b.enabled())) return b;
            }
            return null;
        }

        public static bool OverUI(Vector2 screen)
        {
            if (ButtonAt(screen) != null) return true;
            foreach (var r in blockers) if (Hit(r, screen)) return true;
            return false;
        }

        public static Vector2 ToCanvas(Vector3 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var lp);
            return lp;
        }

        public static void SetBar(Image fill, float k)
        {
            var rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(Mathf.Clamp01(k), 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            fill.enabled = k > .001f;
        }
    }
}
