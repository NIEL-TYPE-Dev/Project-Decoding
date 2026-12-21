using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhantomThief
{
    // Both pointer filtering and the hover outline use the drawing's own coordinates.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ExploreRegion : MaskableGraphic, ICanvasRaycastFilter,
        IPointerEnterHandler, IPointerExitHandler
    {
        private ExploreObject item;
        private Vector2[] points;
        private Action<ExploreRegion> focus;
        private bool highlighted;
        public Button Button { get; private set; }
        public int Stage => item.stage;

        public void Bind(ExploreObject data, Action<ExploreRegion> focus, Action inspect)
        {
            item = data;
            this.focus = focus;
            var box = rectTransform.rect;
            if (data.polygon != null && data.polygon.Length > 0)
            {
                points = new Vector2[data.polygon.Length / 2];
                for (int i = 0; i < points.Length; i++)
                    points[i] = new Vector2(box.xMin + data.polygon[i * 2] - data.rect[0],
                        box.yMax - data.polygon[i * 2 + 1] + data.rect[1]);
            }
            else
            {
                points = new[] { new Vector2(box.xMin, box.yMin), new Vector2(box.xMin, box.yMax),
                    new Vector2(box.xMax, box.yMax), new Vector2(box.xMax, box.yMin) };
            }
            Button = MuseumUI.Clickable(this, "Inspect-" + data.id, inspect);
            Button.transition = Selectable.Transition.None;
            canvasRenderer.cullTransparentMesh = false;
            SetVerticesDirty();
        }

        public bool IsRaycastLocationValid(Vector2 point, Camera camera)
        {
            if (item == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform, point, camera, out var local)) return false;
            var box = rectTransform.rect;
            return item.Contains(local.x - box.xMin + item.rect[0], box.yMax - local.y + item.rect[1]);
        }

        public void OnPointerEnter(PointerEventData data) => focus(this);
        public void OnPointerExit(PointerEventData data) { if (highlighted) focus(null); }

        public void Highlight(bool on)
        {
            if (highlighted == on) return;
            highlighted = on;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (points == null) return;
            Color32 fill = new Color32(255, 221, 154, (byte)(highlighted ? 42 : 0));
            Vector2 center = rectTransform.rect.center;
            mesh.AddVert(center, fill, Vector2.zero);
            foreach (Vector2 p in points) mesh.AddVert(p, fill, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
            {
                int j = (i + 1) % points.Length;
                mesh.AddTriangle(0, i + 1, j + 1);
                if (!highlighted) continue;
                Vector2 a = points[i], b = points[j];
                Vector2 offset = Vector2.Perpendicular(b - a).normalized * .85f;
                int k = mesh.currentVertCount;
                mesh.AddVert(a - offset, MuseumUI.Gold, Vector2.zero);
                mesh.AddVert(a + offset, MuseumUI.Gold, Vector2.zero);
                mesh.AddVert(b + offset, MuseumUI.Gold, Vector2.zero);
                mesh.AddVert(b - offset, MuseumUI.Gold, Vector2.zero);
                mesh.AddTriangle(k, k + 1, k + 2);
                mesh.AddTriangle(k, k + 2, k + 3);
            }
        }
    }
}
