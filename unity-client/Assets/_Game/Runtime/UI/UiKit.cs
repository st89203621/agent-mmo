using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Lunhui
{
    public static class UiKit
    {
        // 水彩亮色主题：纸是奶油色，墨是暖褐，文字一律压在浅底上。
        public static readonly Color Ink = new Color32(58, 46, 38, 255);
        public static readonly Color Paper = new Color32(255, 247, 230, 255);
        public static readonly Color Muted = new Color32(138, 120, 98, 255);
        public static readonly Color Jade = new Color32(63, 158, 102, 255);
        public static readonly Color Gold = new Color32(224, 138, 46, 255);
        public static readonly Color Red = new Color32(210, 92, 74, 255);
        public static readonly Color Sky = new Color32(90, 169, 230, 255);
        public static readonly Color Line = new Color32(176, 138, 90, 255);
        public static Font Font;

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        public static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        public static RectTransform Card(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var rect = Rect(parent, name, x, y, w, h);
            var graphic = rect.gameObject.AddComponent<RoundedPanelGraphic>();
            graphic.color = color;
            graphic.raycastTarget = false;
            return rect;
        }

        public static Text Label(Transform parent, string text, float x, float y, float w, float h,
            int size = 24, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rect = Rect(parent, "Label", x, y, w, h);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = size;
            label.color = color ?? Ink;
            if (label.color.grayscale > .9f)
            {
                // 纯白字只出现在压在 3D 场景上的位置，给一圈暖褐描边保证可读；
                // 卡片内的浅色字不加，否则会糊成重影。
                var outline = rect.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.26f, .18f, .1f, .6f);
                outline.effectDistance = new Vector2(1.6f, -1.6f);
            }
            label.alignment = align;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Math.Max(16, size - 4);
            label.resizeTextMaxSize = size;
            label.supportRichText = false;
            label.raycastTarget = false;
            return label;
        }

        public static RawImage Picture(Transform parent,string name,string resource,float x,float y,float w,float h)
        {
            var image=Rect(parent,name,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=Resources.Load<Texture2D>(resource);
            image.raycastTarget=false;
            image.color=image.texture?Color.white:new Color32(236,226,204,255);
            if(image.texture)
            {
                float aspect=(float)image.texture.width/image.texture.height, target=w/h;
                image.uvRect=aspect>target?new Rect((1-target/aspect)*.5f,0,target/aspect,1):new Rect(0,(1-aspect/target)*.5f,1,aspect/target);
            }
            return image;
        }

        public static RawImage Backdrop(Transform parent, string resource)
        {
            var image = Rect(parent, "Backdrop", 0, 0, 1280, 720).gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>(resource);
            image.raycastTarget = false;
            image.color = image.texture ? Color.white : Paper;
            return image;
        }

        public static Button Button(Transform parent, string name, string text, float x, float y,
            float w, float h, Action click, bool primary = false, int fontSize = 23)
        {
            var rect = Card(parent, name, x, y, w, h, primary ? new Color32(238, 154, 60, 255) : new Color32(255, 249, 236, 250));
            var img = rect.GetComponent<Graphic>();
            img.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.04f);
            colors.pressedColor = new Color(.9f, .86f, .78f);
            colors.disabledColor = new Color(.82f, .8f, .76f, .7f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => click?.Invoke());
            var accent = Panel(rect, "Accent", 14, h - 3, w - 28, 2, primary ? new Color32(255, 236, 200, 190) : new Color32(176, 138, 90, 130));
            if (primary) accent.gameObject.AddComponent<AccentPulse>();
            if (!string.IsNullOrEmpty(text)) Label(rect, text, 12, 0, w - 24, h, fontSize, primary ? Color.white : Ink, TextAnchor.MiddleCenter);
            return button;
        }

        public static Button IconButton(Transform parent, string name, string icon, string tooltip,
            float x, float y, Action click, Color? tint = null, float size = 56)
        {
            var button = Button(parent, name, "", x, y, size, size, click);
            var graphic = Rect(button.transform, "Icon", size * .25f, size * .25f, size * .5f, size * .5f).gameObject.AddComponent<SymbolGraphic>();
            graphic.Symbol = icon;
            graphic.color = tint ?? Ink;
            graphic.raycastTarget = false;
            var tip = button.gameObject.AddComponent<UiTooltip>();
            tip.Caption = tooltip;
            return button;
        }

        public static InputField Input(Transform parent, string name, string value, string placeholder,
            float x, float y, float w, float h, int limit = 10)
        {
            var rect = Panel(parent, name, x, y, w, h, new Color32(255, 250, 238, 250));
            rect.GetComponent<Image>().raycastTarget = true;
            var input = rect.gameObject.AddComponent<InputField>();
            input.targetGraphic = rect.GetComponent<Image>();
            input.textComponent = Label(rect, "", 18, 0, w - 36, h, 27, Ink);
            input.placeholder = Label(rect, placeholder, 18, 0, w - 36, h, 24, Muted);
            input.characterLimit = limit;
            input.lineType = InputField.LineType.SingleLine;
            input.text = value;
            Panel(rect, "InputRule", 0, h - 2, w, 2, Line);
            return input;
        }

        public static void Bar(Transform parent, string name, float x, float y, float w, float h, float amount, Color color)
        {
            var rect = Panel(parent, name, x, y, w, h, new Color32(226, 212, 186, 235));
            Panel(rect, "Fill", 0, 0, w * Mathf.Clamp01(amount), h, color);
        }
    }

    public sealed class AccentPulse : MonoBehaviour
    {
        private Graphic graphic;
        private void Awake() { graphic = GetComponent<Graphic>(); }
        private void Update()
        {
            if (!graphic) return;
            Color color = graphic.color;
            color.a = .45f + .35f * (Mathf.Sin(Time.unscaledTime * 3.1f) * .5f + .5f);
            graphic.color = color;
        }
    }

    public sealed class UiTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Caption;
        public void OnPointerEnter(PointerEventData data)
        {
            if (Input.touchCount == 0) GetComponentInParent<PrototypeApp>()?.Hint(Caption);
        }
        public void OnPointerExit(PointerEventData data) => GetComponentInParent<PrototypeApp>()?.Hint("");
    }

    /// <summary>
    /// Procedural rounded card: soft vertical sheen, a hand-drawn brown hairline and a layered drop shadow.
    /// No sprite assets are involved, so it scales cleanly at every DPI.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoundedPanelGraphic : MaskableGraphic
    {
        public float Radius = 16f;
        public float BorderWidth = 1.6f;
        public Color BorderColor = new Color(.69f, .54f, .35f, .55f);
        public Color TopTint = new Color(1.03f, 1.03f, 1.02f, 1f);
        public Color ShadowColor = new Color(.28f, .2f, .12f, .26f);
        public Vector2 ShadowOffset = new Vector2(0f, -4f);
        public float ShadowSpread = 5f;
        private const int CornerSegments = 6;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float radius = Mathf.Min(Radius, Mathf.Min(r.width, r.height) * .5f);

            if (ShadowColor.a > .001f && ShadowSpread > .01f)
            {
                for (int layer = 3; layer >= 1; layer--)
                {
                    float spread = ShadowSpread * layer / 3f;
                    Color shade = ShadowColor;
                    shade.a = ShadowColor.a * (4 - layer) / 6f;
                    Rect s = new Rect(r.xMin + ShadowOffset.x - spread, r.yMin + ShadowOffset.y - spread,
                        r.width + spread * 2f, r.height + spread * 2f);
                    Fill(vh, s, radius + spread, shade, shade);
                }
            }

            if (radius < .5f)
            {
                Color32 flat = color;
                int s = vh.currentVertCount;
                vh.AddVert(new Vector3(r.xMin, r.yMin), flat, Vector2.zero);
                vh.AddVert(new Vector3(r.xMin, r.yMax), flat, Vector2.zero);
                vh.AddVert(new Vector3(r.xMax, r.yMax), flat, Vector2.zero);
                vh.AddVert(new Vector3(r.xMax, r.yMin), flat, Vector2.zero);
                vh.AddTriangle(s, s + 1, s + 2); vh.AddTriangle(s, s + 2, s + 3);
                return;
            }

            Color bottom = color;
            Color top = new Color(color.r * TopTint.r, color.g * TopTint.g, color.b * TopTint.b, color.a);
            Fill(vh, r, radius, bottom, top);

            if (BorderWidth > .05f)
            {
                var outer = new System.Collections.Generic.List<Vector2>(32);
                var inner = new System.Collections.Generic.List<Vector2>(32);
                Perimeter(outer, r, radius);
                Perimeter(inner, r, Mathf.Max(1f, radius - BorderWidth));
                for (int i = 0; i < outer.Count; i++)
                {
                    Vector2 a = outer[i];
                    Vector2 b = inner[i];
                    Vector2 a2 = outer[(i + 1) % outer.Count];
                    Vector2 b2 = inner[(i + 1) % inner.Count];
                    int s = vh.currentVertCount;
                    vh.AddVert(new Vector3(a.x, a.y), BorderColor, Vector2.zero);
                    vh.AddVert(new Vector3(a2.x, a2.y), BorderColor, Vector2.zero);
                    vh.AddVert(new Vector3(b2.x, b2.y), BorderColor, Vector2.zero);
                    vh.AddVert(new Vector3(b.x, b.y), BorderColor, Vector2.zero);
                    vh.AddTriangle(s, s + 1, s + 2); vh.AddTriangle(s, s + 2, s + 3);
                }
            }
        }

        private static void Fill(VertexHelper vh, Rect r, float radius, Color bottom, Color top)
        {
            var outer = new System.Collections.Generic.List<Vector2>(32);
            Perimeter(outer, r, radius);
            int center = vh.currentVertCount;
            vh.AddVert(new Vector3(r.center.x, r.center.y), Color.Lerp(bottom, top, .5f), Vector2.zero);
            int first = vh.currentVertCount;
            for (int i = 0; i < outer.Count; i++)
            {
                float t = Mathf.InverseLerp(r.yMin, r.yMax, outer[i].y);
                vh.AddVert(new Vector3(outer[i].x, outer[i].y), Color.Lerp(bottom, top, t), Vector2.zero);
                vh.AddTriangle(center, first + i, first + (i + 1) % outer.Count);
            }
        }

        private static void Perimeter(System.Collections.Generic.List<Vector2> points, Rect r, float radius)
        {
            float minX = r.xMin + radius, maxX = r.xMax - radius, minY = r.yMin + radius, maxY = r.yMax - radius;
            AddArc(points, new Vector2(minX, maxY), radius, 180f, 90f);
            AddArc(points, new Vector2(maxX, maxY), radius, 90f, 0f);
            AddArc(points, new Vector2(maxX, minY), radius, 0f, -90f);
            AddArc(points, new Vector2(minX, minY), radius, -90f, -180f);
        }

        private static void AddArc(System.Collections.Generic.List<Vector2> points, Vector2 center, float radius, float startDegrees, float endDegrees)
        {
            for (int i = 0; i <= CornerSegments; i++)
            {
                float angle = Mathf.Lerp(startDegrees, endDegrees, i / (float)CornerSegments) * Mathf.Deg2Rad;
                points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }
    }

    // Small geometric symbols stay crisp at every Canvas scale without a font glyph dependency.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SymbolGraphic : MaskableGraphic
    {
        public string Symbol = "diamond";
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            switch (Symbol)
            {
                case "back": Line(vh, .72f, .1f, .28f, .5f); Line(vh, .28f, .5f, .72f, .9f); break;
                case "zoomIn": case "zoomOut": Ring(vh,.41f,.59f,.28f);Line(vh,.62f,.36f,.93f,.06f);Line(vh,.26f,.59f,.56f,.59f);if(Symbol=="zoomIn")Line(vh,.41f,.44f,.41f,.74f);break;
                case "heal": Line(vh,.16f,.5f,.84f,.5f,.18f);Line(vh,.5f,.16f,.5f,.84f,.18f);break;
                case "target": Ring(vh,.5f,.5f,.3f);Line(vh,.5f,.02f,.5f,.25f);Line(vh,.5f,.75f,.5f,.98f);Line(vh,.02f,.5f,.25f,.5f);Line(vh,.75f,.5f,.98f,.5f);break;
                case "reset": Ring(vh,.5f,.5f,.31f);Line(vh,.08f,.73f,.19f,.39f);Line(vh,.19f,.39f,.45f,.59f);break;
                case "camera": Line(vh,.08f,.17f,.92f,.17f);Line(vh,.92f,.17f,.92f,.76f);Line(vh,.92f,.76f,.08f,.76f);Line(vh,.08f,.76f,.08f,.17f);Ring(vh,.5f,.46f,.2f);Line(vh,.28f,.8f,.39f,.91f);Line(vh,.39f,.91f,.65f,.91f);break;
                case "book": Line(vh,.5f,.1f,.5f,.85f);Line(vh,.5f,.85f,.1f,.94f);Line(vh,.1f,.94f,.1f,.2f);Line(vh,.1f,.2f,.5f,.1f);Line(vh,.5f,.85f,.9f,.94f);Line(vh,.9f,.94f,.9f,.2f);Line(vh,.9f,.2f,.5f,.1f);break;
                case "close": Line(vh, .2f, .2f, .8f, .8f); Line(vh, .2f, .8f, .8f, .2f); break;
                case "settings": Ring(vh, .5f, .5f, .36f); Ring(vh, .5f, .5f, .12f); for (int i=0;i<8;i++) { float a=i*Mathf.PI/4; Line(vh,.5f+Mathf.Cos(a)*.35f,.5f+Mathf.Sin(a)*.35f,.5f+Mathf.Cos(a)*.49f,.5f+Mathf.Sin(a)*.49f); } break;
                case "sword": Line(vh,.15f,.12f,.84f,.86f,.09f); Line(vh,.13f,.36f,.42f,.12f); Line(vh,.65f,.83f,.85f,.85f); break;
                case "mountain": Line(vh,.05f,.1f,.38f,.85f); Line(vh,.38f,.85f,.73f,.1f); Line(vh,.57f,.45f,.76f,.71f); Line(vh,.76f,.71f,.98f,.1f); Line(vh,.05f,.1f,.98f,.1f); break;
                case "pet": Ring(vh,.5f,.37f,.24f); Ring(vh,.16f,.71f,.075f); Ring(vh,.5f,.85f,.075f); Ring(vh,.84f,.71f,.075f); break;
                case "guild": Ring(vh,.5f,.74f,.15f); Line(vh,.2f,.09f,.23f,.4f); Line(vh,.23f,.4f,.5f,.51f); Line(vh,.5f,.51f,.77f,.4f); Line(vh,.77f,.4f,.8f,.09f); break;
                case "chat": Ring(vh,.5f,.55f,.32f); Line(vh,.24f,.28f,.13f,.08f); Line(vh,.13f,.08f,.34f,.18f); Line(vh,.30f,.55f,.42f,.55f); Line(vh,.48f,.55f,.60f,.55f); Line(vh,.66f,.55f,.78f,.55f); break;
                case "home": Line(vh,.03f,.53f,.5f,.92f); Line(vh,.5f,.92f,.97f,.53f); Line(vh,.2f,.6f,.2f,.08f); Line(vh,.2f,.08f,.8f,.08f); Line(vh,.8f,.08f,.8f,.6f); break;
                case "dodge": Line(vh,.1f,.5f,.85f,.5f); Line(vh,.6f,.8f,.9f,.5f); Line(vh,.9f,.5f,.6f,.2f); break;
                case "arrow": Line(vh,.08f,.5f,.88f,.5f,.09f); Line(vh,.55f,.22f,.92f,.5f); Line(vh,.55f,.78f,.92f,.5f); break;
                default: Line(vh,.5f,.95f,.9f,.5f); Line(vh,.9f,.5f,.5f,.05f); Line(vh,.5f,.05f,.1f,.5f); Line(vh,.1f,.5f,.5f,.95f); break;
            }
        }
        private void Ring(VertexHelper vh,float x,float y,float r)
        {
            for(int i=0;i<32;i++){ float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16; Line(vh,x+Mathf.Cos(a)*r,y+Mathf.Sin(a)*r,x+Mathf.Cos(b)*r,y+Mathf.Sin(b)*r,.045f); }
        }
        private void Line(VertexHelper vh,float ax,float ay,float bx,float by,float width=.055f)
        {
            Rect r=rectTransform.rect;
            Vector2 a=new Vector2(r.x+ax*r.width,r.y+ay*r.height), b=new Vector2(r.x+bx*r.width,r.y+by*r.height);
            Vector2 n=new Vector2(-(b-a).y,(b-a).x).normalized*width*Mathf.Min(r.width,r.height)*.5f;
            int start=vh.currentVertCount;
            vh.AddVert(a-n,color,Vector2.zero);vh.AddVert(a+n,color,Vector2.zero);vh.AddVert(b+n,color,Vector2.zero);vh.AddVert(b-n,color,Vector2.zero);
            vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
        }
    }
}
