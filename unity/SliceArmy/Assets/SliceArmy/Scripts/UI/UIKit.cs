// SLICE ARMY — small runtime uGUI toolkit: painter-driven graphics (rounded gradient panels, icons, the game views),
// text, buttons and absolute "CSS pixel" layout helpers. Everything is built from code; no prefabs or assets needed.
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SliceArmy
{
    /// <summary>A uGUI graphic whose mesh is produced by a Painter callback (y-down CSS px, origin top-left of the rect).</summary>
    public sealed class PainterGraphic : MaskableGraphic
    {
        public Action<Painter, float, float> DrawFn; // (painter, width, height)
        /// <summary>Live graphics are re-drawn every frame in LateUpdate (outside uGUI's rebuild loop, so the
        /// draw callback may also update Text objects); static ones draw on demand when marked dirty.</summary>
        public bool Live;
        static readonly Painter shared = new Painter();
        Painter own;

        void Run(Painter p)
        {
            var r = rectTransform.rect;
            p.Clear();
            // CSS px (x right, y down, origin top-left) → local rect space (y up)
            p.Output = new Aff { a = 1, d = -1, e = r.xMin, f = r.yMax };
            p.OutScale = canvas != null ? canvas.scaleFactor : 1;
            try { DrawFn?.Invoke(p, r.width, r.height); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        // large drawings (big battles) are split over extra child graphics so no mesh exceeds uGUI's vertex limit
        readonly System.Collections.Generic.List<PainterChunk> chunks = new System.Collections.Generic.List<PainterChunk>();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if (Live) { if (own == null) vh.Clear(); else own.WriteChunk(vh, 0); return; }
            Run(shared);
            shared.WriteTo(vh); // static graphics are small (single mesh)
        }

        /// <summary>Assigns overflow triangle ranges to child chunks (called outside the canvas rebuild loop).</summary>
        void AssignChunks()
        {
            int next = own.ChunkEnd(0), ci = 0;
            while (next < own.TriangleCount)
            {
                if (ci >= chunks.Count)
                {
                    var go = new GameObject("chunk", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(rectTransform, false); UIKit.Fill(rt);
                    var c = go.AddComponent<PainterChunk>(); c.raycastTarget = false; chunks.Add(c);
                }
                var chunk = chunks[ci++];
                if (!chunk.gameObject.activeSelf) chunk.gameObject.SetActive(true);
                int start = next; next = own.ChunkEnd(start);
                chunk.Assign(own, start);
            }
            for (int i = ci; i < chunks.Count; i++) if (chunks[i].gameObject.activeSelf) { chunks[i].Assign(null, 0); chunks[i].gameObject.SetActive(false); }
        }
        void LateUpdate()
        {
            if (!Live) return;
            if (own == null) own = new Painter();
            Run(own);
            AssignChunks();
            SetVerticesDirty();
        }
        public void Redraw() => SetVerticesDirty();
    }

    /// <summary>Extra mesh holder for a PainterGraphic whose output exceeds one mesh.</summary>
    public sealed class PainterChunk : MaskableGraphic
    {
        Painter src; int start;
        public void Assign(Painter p, int startTri) { src = p; start = startTri; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh) { if (src == null) vh.Clear(); else src.WriteChunk(vh, start); }
    }

    /// <summary>Click-only relay for buttons (no drag handler, so a parent ScrollRect still scrolls).</summary>
    public sealed class ClickRelay : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action<PointerEventData> Down, Up, Click;
        public void OnPointerDown(PointerEventData e) => Down?.Invoke(e);
        public void OnPointerUp(PointerEventData e) => Up?.Invoke(e);
        public void OnPointerClick(PointerEventData e) => Click?.Invoke(e);
    }

    /// <summary>Forwards pointer + drag events (used by the slicing board).</summary>
    public sealed class PointerRelay : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action<PointerEventData> Down, Drag, Up, Click;
        public void OnPointerDown(PointerEventData e) => Down?.Invoke(e);
        public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
        public void OnPointerUp(PointerEventData e) => Up?.Invoke(e);
        public void OnPointerClick(PointerEventData e) => Click?.Invoke(e);
    }

    public static class UIKit
    {
        static Font _font;
        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
#if UNITY_2022_2_OR_NEWER
                foreach (var n in new[] { "LegacyRuntime.ttf" })
#else
                foreach (var n in new[] { "Arial.ttf" })
#endif
                {
                    try { _font = Resources.GetBuiltinResource<Font>(n); } catch { _font = null; }
                    if (_font != null) break;
                }
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Liberation Sans" }, 16);
                return _font;
            }
        }

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            return rt;
        }
        /// <summary>Absolute placement in parent CSS px (top-left origin).</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        }
        /// <summary>Like Place, but with a centred pivot (so scale animations grow from the middle, like CSS transforms).</summary>
        public static void PlaceCentered(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x + w / 2, -(y + h / 2)); rt.sizeDelta = new Vector2(w, h);
        }
        public static void Fill(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0, 1); rt.offsetMin = rt.offsetMax = Vector2.zero; }

        public static PainterGraphic Paint(Transform parent, string name, Action<Painter, float, float> draw, bool raycast = false)
        {
            var rt = Node(parent, name);
            var g = rt.gameObject.AddComponent<PainterGraphic>();
            g.DrawFn = draw; g.raycastTarget = raycast;
            return g;
        }

        public static Text Label(Transform parent, string name, string text, float size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool bold = true, float outline = 0)
        {
            var rt = Node(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = Mathf.RoundToInt(size); t.color = color; t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (outline > 0) { var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .55f); o.effectDistance = new Vector2(outline, -outline); }
            return t;
        }

        // painter shapes (see PaintShapes) kept here as shortcuts
        public static void RoundPanel(Painter p, float x, float y, float w, float h, float r, Grad fill, Color? border = null, float borderW = 0, Color? shadow = null, float shadowY = 0) => PaintShapes.RoundPanel(p, x, y, w, h, r, fill, border, borderW, shadow, shadowY);
        public static Grad VGrad(Painter p, float y0, float y1, Color a, Color b) => PaintShapes.VGrad(p, y0, y1, a, b);
        public static Grad Solid(Painter p, Color c) => PaintShapes.Solid(p, c);
        public static void Coin(Painter p, float cx, float cy, float r) => PaintShapes.Coin(p, cx, cy, r);
        public static void Diamond(Painter p, float cx, float cy, float s, Color c, bool filled = true, float bw = 2) => PaintShapes.Diamond(p, cx, cy, s, c, filled, bw);
        public static void Swords(Painter p, float cx, float cy, float s, Color c) => PaintShapes.Swords(p, cx, cy, s, c);
        public static void Portrait(Painter p, string type, char team, float size, float scale = 1) => PaintShapes.Portrait(p, type, team, size, scale);

        public sealed class Btn { public RectTransform Rt; public PainterGraphic Bg; public Text Label; public bool Disabled; public Action OnClick; public float Press; }

        /// <summary>CSS-like 3D button: gradient body + darker bottom "shadow" + bold label.</summary>
        public static Btn Button(Transform parent, string name, string text, float size, string top, string bottom, string shadow, string textColor, Action onClick, float radius = 14, float shadowY = 4)
        {
            var b = new Btn();
            var rt = Node(parent, name); b.Rt = rt;
            b.Bg = rt.gameObject.AddComponent<PainterGraphic>();
            b.Bg.raycastTarget = true;
            b.Bg.DrawFn = (p, w, h) =>
            {
                p.Alpha = b.Disabled ? 0.45f : 1;
                float dy = b.Press > 0 ? 2 : 0;
                RoundPanel(p, 0, dy, w, h - shadowY, radius, VGrad(p, dy, h - shadowY + dy, Col.Hex(top), Col.Hex(bottom)), null, 0, Col.Hex(shadow), shadowY - dy);
            };
            b.Label = Label(rt, "label", text, size, Col.Hex(textColor));
            Fill(b.Label.rectTransform); b.Label.rectTransform.offsetMax = new Vector2(0, -shadowY);
            var relay = rt.gameObject.AddComponent<ClickRelay>();
            relay.Down = e => { if (b.Disabled) return; b.Press = 1; b.Bg.Redraw(); b.Label.rectTransform.anchoredPosition = new Vector2(0, -2); };
            relay.Up = e => { b.Press = 0; b.Bg.Redraw(); b.Label.rectTransform.anchoredPosition = Vector2.zero; };
            relay.Click = e => { if (!b.Disabled) (b.OnClick ?? onClick)?.Invoke(); };
            b.OnClick = onClick;
            return b;
        }
        public static void SetDisabled(Btn b, bool d) { if (b.Disabled == d) return; b.Disabled = d; b.Bg.Redraw(); b.Label.color = Col.A(b.Label.color, 1); var c = b.Label.color; c.a = d ? 0.45f : 1; b.Label.color = c; }
    }
}
