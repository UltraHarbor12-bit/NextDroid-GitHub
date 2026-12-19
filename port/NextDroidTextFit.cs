using UnityEngine;
using UnityEngine.UI;

namespace NextDroid {
    [DisallowMultipleComponent]
    public sealed class NextDroidTextFit : BaseMeshEffect {
        public static void Attach(Text text) {
            if (!text || !text.gameObject.scene.IsValid() || text.GetComponent<NextDroidTextFit>() ||
                text.GetComponent<ContentSizeFitter>() || text.GetComponentInParent<InputField>()) return;

            text.gameObject.AddComponent<NextDroidTextFit>();
        }

        public override void ModifyMesh(VertexHelper vh) {
            if (IsActive()) Fit(vh, graphic.rectTransform.rect, (Text)graphic);
        }

        public static Rect BoundsOf(VertexHelper vh) {
            var v = new UIVertex();
            Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
            for(int i=0;i<vh.currentVertCount;i++){
                vh.PopulateUIVertex(ref v,i);
                lo=Vector2.Min(lo,v.position);
                hi=Vector2.Max(hi,v.position);
            }
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }

        // Bitmap glyph quads include atlas padding. The advance width, not
        // the quad bounds, determines whether the original line needs fitting.
        public static void Fit(VertexHelper vh, Rect box, Text text) {
            if (vh.currentVertCount == 0 || box.width <= 32f ||
                text.horizontalOverflow != HorizontalWrapMode.Overflow ||
                text.resizeTextForBestFit || string.IsNullOrEmpty(text.text)) return;
            FitLine(vh, box, text.alignment, text.preferredWidth);
        }

        public static void FitLine(VertexHelper vh, Rect box, TextAnchor alignment, float advance) {
            if (box.width <= 32f || advance <= box.width + 1f || float.IsNaN(advance) || float.IsInfinity(advance)) return;
            float scale = Mathf.Max(0.82f, box.width / advance);
            float anchor = box.xMin + ((int)alignment % 3) * 0.5f * box.width;
            var v = new UIVertex();
            for (int i=0; i<vh.currentVertCount; i++) {
                vh.PopulateUIVertex(ref v,i);
                v.position.x = anchor + (v.position.x - anchor) * scale;
                vh.SetUIVertex(v,i);
            }
        }
    }
}
