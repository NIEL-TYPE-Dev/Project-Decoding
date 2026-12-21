using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    internal sealed class RecordCard
    {
        private readonly Plate surface, divider, pencil;
        private readonly Text caption, info, selected;
        private readonly GameObject strike;
        private readonly int row, column;
        private readonly GameSession game;

        public RecordCard(MuseumUI ui, Transform parent, GameSession game, int row, int column,
            Action<int, int> select, Action tick)
        {
            this.game = game;
            this.row = row;
            this.column = column;
            string id = game.Current.Card(row, column).id;
            float x = 646 + column * 300, y = 183 + row * 146;
            Box(parent, x, y + 3, 286, 79, Hex(0x091122), 10);
            surface = Box(parent, x, y, 286, 79, Blue, 10);
            Clickable(surface, id, () => select(row, column));
            Transform card = surface.transform;
            caption = ui.Label(card, id, 1, 0, 56, 79, 23, Muted, MiddleCenter, true, ui.Mono);
            selected = ui.Label(card, "선택", 1, 40, 56, 25, 15, Ink, MiddleCenter, true);
            divider = Box(card, 58, 15, 1, 49, Line);
            info = ui.Label(card, "", 60, -1, 176, 79, 19, Paper, MiddleCenter, true);
            strike = Rect(card, "Strike", 60, 9, 176, 62).gameObject;
            Stroke(strike.transform, 88, 31, 166, 8, new Color32(242, 111, 101, 235), 3);

            // The pencil owns its own click area. A crossed-out card can still be selected.
            var target = Box(card, 239, 14, 40, 50, Color.clear);
            Clickable(target, "Cross-" + id, () =>
            {
                game.ToggleCross(row, column);
                Refresh();
                tick();
            });
            pencil = Box(target.transform, 6, 11, 28, 28, Night, 7);
            Stroke(target.transform, 20, 25, 16, 50, Hex(0xd8e5f3), 2.5f);
        }

        public void Refresh()
        {
            bool active = game.Selected(row) == column;
            bool crossed = game.IsCrossed(row, column);
            surface.Style(active ? Hex(0xf8f0de) : Hex(0x2c4362), 10,
                active ? Hex(0xffda95) : Hex(0x496382), 1.5f, active ? .055f : .14f);
            caption.color = active ? Ink : Hex(0xc4d5e8);
            caption.rectTransform.anchoredPosition = new Vector2(29, active ? -28 : -39.5f);
            selected.gameObject.SetActive(active);
            info.text = game.Current.Card(row, column).info;
            info.color = active ? Ink : Paper;
            divider.color = active ? Hex(0xc4b58f) : Hex(0x506685);
            pencil.Style(crossed ? Hex(0xb3424b) : Hex(0x1b2b44), 7,
                crossed ? Coral : Hex(0x58718d), 1);
            strike.SetActive(crossed);
        }
    }
}
