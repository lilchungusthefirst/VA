using UnityEngine;
using UnityEngine.UI;

namespace VAMainMenu
{
    /// <summary>Curved, softly edged lids that open onto the live game camera.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VAEyelidOverlay : MaskableGraphic
    {
        private float opening;
        public float Opening
        {
            get => opening;
            set { opening = Mathf.Clamp01(value); SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (opening >= 1f) return;
            Rect r = rectTransform.rect;
            float middle = r.center.y;
            float halfHeight = r.height * .5f;
            float feather = r.height * .025f * Mathf.Sin(opening * Mathf.PI);
            const int segments = 80;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= segments; i++)
                {
                    float u = i / (float)segments;
                    float x = Mathf.Lerp(r.xMin, r.xMax, u);
                    float horizontal = u * 2f - 1f;
                    float gap = Mathf.Clamp01(opening * 1.5f - .45f * horizontal * horizontal) * halfHeight;
                    float boundary = middle + side * gap;
                    float inner = middle + side * Mathf.Max(0, gap - feather);
                    mesh.AddVert(new Vector3(x, middle + side * halfHeight), Color.black, Vector2.zero);
                    mesh.AddVert(new Vector3(x, boundary), Color.black, Vector2.zero);
                    mesh.AddVert(new Vector3(x, inner), gap > 0 ? Color.clear : Color.black, Vector2.zero);
                    if (i == 0) continue;
                    int b = mesh.currentVertCount - 6;
                    mesh.AddTriangle(b, b + 3, b + 1);
                    mesh.AddTriangle(b + 1, b + 3, b + 4);
                    mesh.AddTriangle(b + 1, b + 4, b + 2);
                    mesh.AddTriangle(b + 2, b + 4, b + 5);
                }
            }
        }
    }
}
