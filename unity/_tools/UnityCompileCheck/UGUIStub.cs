// COMPILE-CHECK ONLY: minimal signatures of the uGUI package (com.unity.ugui) used by Slice Army.
// The real package ships with every Unity project; this file is never copied into Assets.
using System.Collections.Generic;
namespace UnityEngine.EventSystems
{
    public abstract class UIBehaviour : MonoBehaviour { }
    public class EventSystem : UIBehaviour { public static EventSystem current { get; set; } }
    public abstract class BaseInputModule : UIBehaviour { }
    public class StandaloneInputModule : BaseInputModule { }
    public class BaseEventData { }
    public class PointerEventData : BaseEventData { public Vector2 position { get; set; } public int pointerId { get; set; } public Camera pressEventCamera { get; } }
    public interface IEventSystemHandler { }
    public interface IPointerDownHandler : IEventSystemHandler { void OnPointerDown(PointerEventData eventData); }
    public interface IPointerUpHandler : IEventSystemHandler { void OnPointerUp(PointerEventData eventData); }
    public interface IPointerClickHandler : IEventSystemHandler { void OnPointerClick(PointerEventData eventData); }
    public interface IDragHandler : IEventSystemHandler { void OnDrag(PointerEventData eventData); }
}
namespace UnityEngine.UI
{
    using UnityEngine.EventSystems;
    public class VertexHelper { public void Clear() { } public void AddUIVertexTriangleStream(List<UIVertex> verts) { } public void AddVert(UIVertex v) { } public void AddTriangle(int a, int b, int c) { } }
    public abstract class Graphic : UIBehaviour
    {
        public virtual Color color { get; set; }
        public virtual bool raycastTarget { get; set; }
        public RectTransform rectTransform { get; }
        public Canvas canvas { get; }
        public virtual void SetVerticesDirty() { }
        protected virtual void OnPopulateMesh(VertexHelper vh) { }
    }
    public abstract class MaskableGraphic : Graphic { }
    public class Text : MaskableGraphic
    {
        public Font font { get; set; } public virtual string text { get; set; } public int fontSize { get; set; }
        public TextAnchor alignment { get; set; } public FontStyle fontStyle { get; set; }
        public HorizontalWrapMode horizontalOverflow { get; set; } public VerticalWrapMode verticalOverflow { get; set; }
        public bool supportRichText { get; set; } public virtual float preferredWidth { get; }
    }
    public abstract class BaseMeshEffect : UIBehaviour { }
    public class Shadow : BaseMeshEffect { public Color effectColor { get; set; } public Vector2 effectDistance { get; set; } }
    public class Outline : Shadow { }
    public class CanvasScaler : UIBehaviour { public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize } public ScaleMode uiScaleMode { get; set; } public float scaleFactor { get; set; } }
    public class GraphicRaycaster : UIBehaviour { }
    public class RectMask2D : UIBehaviour { }
    public class ScrollRect : UIBehaviour
    {
        public enum MovementType { Unrestricted, Elastic, Clamped }
        public RectTransform content { get; set; } public RectTransform viewport { get; set; }
        public bool horizontal { get; set; } public bool vertical { get; set; }
        public MovementType movementType { get; set; } public float scrollSensitivity { get; set; }
    }
}
