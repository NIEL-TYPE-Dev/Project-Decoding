using UnityEngine;
using UnityEngine.UI;

namespace PhantomThief
{
    // A single mesh for the rounded fill, subtle bevel and outline. Also used as a stencil.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Plate : MaskableGraphic
    {
        private float radius;
        private float border;
        private Color edge;
        private float shade;

        public void Style(Color fill, float round = 0, Color rim = default, float width = 0, float depth = 0)
        {
            if (color == fill && radius == round && border == width && edge == rim && shade == depth)
                return;
            color = fill;
            radius = round;
            edge = rim;
            border = width;
            shade = depth;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds = rectTransform.rect;
            if (border > 0)
            {
                Surface(mesh, bounds, radius, edge, 0);
                bounds.xMin += border;
                bounds.xMax -= border;
                bounds.yMin += border;
                bounds.yMax -= border;
            }
            Surface(mesh, bounds, radius - border, color, shade);
        }

        private static void Surface(VertexHelper mesh, Rect box, float round, Color tint, float shade)
        {
            float r = Mathf.Clamp(round, 0, Mathf.Min(box.width, box.height) * .5f);
            int segments = r == 0 ? 0 : 8;
            int start = mesh.currentVertCount;
            Color bottom = new Color(tint.r * (1 - shade), tint.g * (1 - shade), tint.b * (1 - shade), tint.a);
            mesh.AddVert(box.center, Color.Lerp(bottom, tint, .5f), Vector2.zero);
            for (int k = 0; k < 4; k++)
            {
                float x = k == 0 || k == 3 ? box.xMax - r : box.xMin + r;
                float y = k < 2 ? box.yMax - r : box.yMin + r;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = (k + i / 8f) * Mathf.PI * .5f;
                    var point = new Vector2(x + Mathf.Cos(angle) * r, y + Mathf.Sin(angle) * r);
                    var c = Color.Lerp(bottom, tint, Mathf.InverseLerp(box.yMin, box.yMax, point.y));
                    int index = mesh.currentVertCount;
                    mesh.AddVert(point, c, Vector2.zero);
                    if (index != start + 1) mesh.AddTriangle(start, index, index - 1);
                }
            }
            mesh.AddTriangle(start, start + 1, mesh.currentVertCount - 1);
        }
    }
}
