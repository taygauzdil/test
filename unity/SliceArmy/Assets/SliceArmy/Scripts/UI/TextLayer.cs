// SLICE ARMY — pooled uGUI Text drawn on top of a painter view (replaces canvas fillText).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SliceArmy
{
    /// <summary>Pooled uGUI Text drawn on top of a view (replaces canvas fillText).</summary>
    public sealed class TextLayer
    {
        readonly RectTransform root; readonly List<(Text t, Outline o, RectTransform rt)> pool = new List<(Text, Outline, RectTransform)>(); int used;
        public TextLayer(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            root = (RectTransform)go.transform; root.SetParent(parent, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero; root.pivot = new Vector2(0, 1);
        }
        public void Begin() { used = 0; }
        /// <param name="align">-1 left, 0 centre, 1 right</param>
        public void Draw(string s, float x, float y, float size, Color color, float alpha = 1, int align = 0, float outline = 2, Color? outlineColor = null, bool bold = true)
        {
            if (used >= pool.Count)
            {
                var go = new GameObject("t", typeof(RectTransform));
                var rt = (RectTransform)go.transform; rt.SetParent(root, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.sizeDelta = new Vector2(400, 60);
                var t = go.AddComponent<Text>(); t.font = UIKit.Font; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                var o = go.AddComponent<Outline>();
                pool.Add((t, o, rt));
            }
            var e = pool[used++];
            e.t.gameObject.SetActive(true);
            e.t.text = s; e.t.fontSize = Mathf.Max(1, Mathf.RoundToInt(size)); e.t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            var c = color; c.a *= alpha; e.t.color = c;
            e.t.alignment = align < 0 ? TextAnchor.MiddleLeft : align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            e.rt.pivot = new Vector2(align < 0 ? 0 : align > 0 ? 1 : 0.5f, 0.5f);
            e.rt.anchoredPosition = new Vector2(x, -y);
            e.o.enabled = outline > 0;
            var oc = outlineColor ?? new Color(0, 0, 0, 0.65f); oc.a *= alpha; e.o.effectColor = oc; e.o.effectDistance = new Vector2(outline * 0.6f, -outline * 0.6f);
        }
        public void End() { for (int i = used; i < pool.Count; i++) if (pool[i].t.gameObject.activeSelf) pool[i].t.gameObject.SetActive(false); }
    }

}
