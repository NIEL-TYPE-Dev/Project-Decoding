using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PhantomThief
{
    // All measurements use the top-left corner of the 1280 x 720 design canvas.
    internal sealed class MuseumUI : IDisposable
    {
        public static readonly Color Night = Hex(0x0e1729), Paper = Hex(0xf8f2e2),
            Blue = Hex(0x17263e), Line = Hex(0x394e6c), Muted = Hex(0xaabed6),
            Gold = Hex(0xf1d399), Ink = Hex(0x132238), Coral = Hex(0xffa39c),
            Green = Hex(0x99e7ce);

        public readonly Font Body = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR" }, 24);
        public readonly Font Display = Font.CreateDynamicFontFromOSFont(
            new[] { "Batang", "바탕", "Noto Serif KR", "AppleMyungjo", "Malgun Gothic" }, 56);
        public readonly Font Mono = Font.CreateDynamicFontFromOSFont(
            new[] { "Consolas", "Menlo", "Liberation Mono", "Courier New" }, 36);

        public static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var node = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w / 2, -y - h / 2);
            return rect;
        }

        public static Plate Box(Transform parent, float x, float y, float w, float h,
            Color fill, float radius = 0, Color rim = default, float border = 0, float shade = 0)
        {
            var plate = Rect(parent, "Panel", x, y, w, h).gameObject.AddComponent<Plate>();
            plate.raycastTarget = false;
            plate.Style(fill, radius, rim, border, shade);
            return plate;
        }

        public static DeviceArt Art(Transform parent, float x, float y, float w, float h, int stage)
        {
            var frame = Box(parent, x, y, w, h, Color.white, 14);
            frame.name = "Illustration";
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var image = Rect(frame.transform, "Artwork", 0, 0, w, h).gameObject.AddComponent<DeviceArt>();
            image.Show(stage, false);
            return image;
        }

        public Text Label(Transform parent, string content, float x, float y, float w, float h,
            int size, Color ink, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false, Font face = null)
        {
            var label = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<Text>();
            label.raycastTarget = false;
            label.font = face ? face : Body;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = align;
            label.color = ink;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = content;
            return label;
        }

        // Wrap Korean at spaces, measuring with the typeface actually available on this PC.
        public static void SetWrapped(Text label, string content)
        {
            float width = label.rectTransform.rect.width - 5;
            string lines = "";
            foreach (string paragraph in content.Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    label.text = candidate;
                    if (line.Length > 0 && label.preferredWidth > width)
                    {
                        lines += line + "\n";
                        line = word;
                    }
                    else line = candidate;
                }
                lines += line + "\n";
            }
            label.text = lines.TrimEnd('\n');
        }

        public static Button Clickable(Graphic surface, string name, Action click)
        {
            surface.name = name;
            surface.raycastTarget = true;
            var button = surface.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = colors.disabledColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f);
            colors.pressedColor = new Color(.83f, .83f, .83f);
            colors.fadeDuration = .07f;
            button.colors = colors;
            button.onClick.AddListener(() => click());
            return button;
        }

        public Button ActionButton(Transform parent, string name, string caption, float x, float y,
            float w, float h, Action click, out Text label)
        {
            var plate = Box(parent, x, y, w, h, Gold, 11, Hex(0xffe7b9), 1.5f, .095f);
            var button = Clickable(plate, name, click);
            label = Label(plate.transform, caption, 0, -1, w, h, 22, Ink, TextAnchor.MiddleCenter, true);
            return button;
        }

        public Button Secondary(Transform parent, string name, string caption, float x, float y,
            float w, float h, Action click, int size = 19)
        {
            var surface = Box(parent, x, y, w, h, Hex(0x203650), 10, Hex(0x546f8b), 1.4f, .12f);
            var button = Clickable(surface, name, click);
            Label(surface.transform, caption, 0, -1, w, h, size, Paper, TextAnchor.MiddleCenter, true);
            return button;
        }

        public static void SetReady(Button button, bool ready)
        {
            button.interactable = ready;
            button.GetComponentInChildren<Text>(true).color = ready ? Ink : Muted;
            ((Plate)button.targetGraphic).Style(ready ? Gold : Hex(0x26394f), 11,
                ready ? Hex(0xffe7b9) : Line, 1.5f, ready ? .095f : 0);
        }

        public static RectTransform Scaled(Transform parent, string name, float x, float y,
            float w, float h, float scale)
        {
            var node = Rect(parent, name, 0, 0, w, h);
            node.pivot = new Vector2(0, 1);
            node.anchoredPosition = new Vector2(x, -y);
            node.localScale = new Vector3(scale, scale, 1);
            return node;
        }

        public static void Diamond(Transform parent, float x, float y, float size, Color color, bool hollow = false)
        {
            var tile = Box(parent, x - size / 2, y - size / 2, size, size, hollow ? Night : color,
                0, color, hollow ? 1.7f : 0);
            tile.transform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        public static void Stroke(Transform parent, float x, float y, float length, float angle, Color tint, float width = 2)
        {
            var line = Box(parent, x - length / 2, y - width / 2, length, width, tint, width / 2);
            line.transform.localRotation = Quaternion.Euler(0, 0, angle);
        }

        public void Dispose()
        {
            Object.Destroy(Body);
            Object.Destroy(Display);
            Object.Destroy(Mono);
        }
    }
}
