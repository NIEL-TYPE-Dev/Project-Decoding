using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;

namespace PhantomThief
{
    internal sealed class RecordCard
    {
        private readonly string id;
        private readonly Button button;
        private readonly Plate surface, marker;
        private readonly Text caption, number;
        private readonly GameObject check;

        public RecordCard(MuseumUI ui, Transform parent, int row, int column, Action<int, int> select)
        {
            id = $"{(char)('A' + row)}{column + 1}";
            float x = 684 + column * 282, y = 181 + row * 108;
            Box(parent, x, y + 4, 266, 96, Hex(0x091122), 12);
            surface = Box(parent, x, y, 266, 96, Blue, 12);
            button = Clickable(surface, id, () => select(row, column));
            var card = surface.transform;
            caption = ui.Label(card, id, 19, 9, 160, 26, 16, Muted, TextAnchor.MiddleLeft, true);
            number = ui.Label(card, "", 0, 29, 266, 52, 38, Paper, TextAnchor.MiddleCenter, true, ui.Mono);
            marker = Box(card, 228, 15, 20, 20, Night, 10);
            check = Rect(marker.transform, "Tick", 0, 0, 20, 20).gameObject;
            Stroke(check.transform, 7, 11, 6, -45, Paper, 2);
            Stroke(check.transform, 12, 10, 10, 48, Paper, 2);
        }

        public void SetValue(string value)
        {
            // Thin spaces give the four digits the letter spacing of the design.
            number.text = string.Join("\u2009", value.ToCharArray());
        }

        public void Highlight(bool active)
        {
            surface.Style(active ? Hex(0xf8f0de) : Hex(0x2c4362), 12,
                active ? Hex(0xffda95) : Hex(0x496382), 1.5f, active ? .055f : .14f);
            marker.Style(active ? Ink : Hex(0x20344f), 10, active ? Ink : Hex(0x6a82a2), 1.5f);
            check.SetActive(active);
            caption.text = active ? id + "  ·  선택" : id;
            caption.color = active ? Ink : Muted;
            number.color = active ? Ink : Paper;
        }

        public void Enable(bool enabled) => button.interactable = enabled;
    }
}
