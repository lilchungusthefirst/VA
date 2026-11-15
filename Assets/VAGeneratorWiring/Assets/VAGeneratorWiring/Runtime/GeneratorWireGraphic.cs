using UnityEngine;
using UnityEngine.UI;

namespace VAGeneratorWiring
{
    /// <summary>Integer-positioned cable quads; no texture, antialiasing, or per-frame objects.</summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
    public sealed class GeneratorWireGraphic : MaskableGraphic
    {
        private Vector2 from, to;
        private float rail;
        private bool preview;
        public void SetPath(Vector2 source, Vector2 target, float middleX, Color tint, bool isPreview)
        {
            from = source; to = target; rail = middleX; color = tint; preview = isPreview;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bend1 = new Vector2(rail, from.y);
            var bend2 = new Vector2(rail, to.y);
            Color32 shadow = new Color32(0, 0, 0, 255);
            Color32 tint = color;
            if (preview) tint.a = 180;
            Segment(mesh, from, bend1, 12, shadow);
            Segment(mesh, bend1, bend2, 12, shadow);
            Segment(mesh, bend2, to, 12, shadow);
            Segment(mesh, from, bend1, 6, tint);
            Segment(mesh, bend1, bend2, 6, tint);
            Segment(mesh, bend2, to, 6, tint);
            Box(mesh, to - new Vector2(7, 10), to + new Vector2(7, 10), shadow);
            Box(mesh, to - new Vector2(5, 8), to + new Vector2(5, 8), tint);
        }

        private static void Segment(VertexHelper mesh, Vector2 a, Vector2 b, float thickness, Color32 tint)
        {
            float half = thickness * .5f;
            Box(mesh, new Vector2(Mathf.Min(a.x, b.x) - half, Mathf.Min(a.y, b.y) - half),
                new Vector2(Mathf.Max(a.x, b.x) + half, Mathf.Max(a.y, b.y) + half), tint);
        }

        private static void Box(VertexHelper mesh, Vector2 min, Vector2 max, Color32 tint)
        {
            min.x = Mathf.Round(min.x); min.y = Mathf.Round(min.y);
            max.x = Mathf.Round(max.x); max.y = Mathf.Round(max.y);
            int n = mesh.currentVertCount;
            mesh.AddVert(new Vector3(min.x, min.y), tint, Vector2.zero);
            mesh.AddVert(new Vector3(min.x, max.y), tint, Vector2.zero);
            mesh.AddVert(new Vector3(max.x, max.y), tint, Vector2.zero);
            mesh.AddVert(new Vector3(max.x, min.y), tint, Vector2.zero);
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n, n + 2, n + 3);
        }
    }
}
