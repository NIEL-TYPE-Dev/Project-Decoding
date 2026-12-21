using System;
using UnityEngine;
using UnityEngine.UI;
using static PhantomThief.MuseumUI;
using static UnityEngine.TextAnchor;

namespace PhantomThief
{
    // Only reproduce the ink on the chosen records. All arithmetic is left to the player.
    internal sealed class MarkGrid
    {
        private readonly GameSession game;
        private readonly Text[] rows = new Text[3];
        private readonly Cell[,,] cells = new Cell[3, 4, 4];

        private sealed class Cell
        {
            public readonly Plate dot;
            public readonly Button button;
            public readonly GameObject slash;

            public Cell(Transform grid, string id, int x, int y, Action mark)
            {
                var target = Box(grid, x - 17, y - 15, 34, 30, Color.clear);
                button = Clickable(target, id, mark);
                dot = Box(target.transform, 10, 8, 14, 14, Blue, 7);
                dot.name = "Dot";
                slash = Rect(target.transform, "Slash", 0, 0, 34, 30).gameObject;
                Stroke(slash.transform, 17, 15, 25, 54, Night, 5);
                Stroke(slash.transform, 17, 15, 25, 54, Coral, 3);
            }

            public void Draw(RecordCardData record, int group, int column, bool marked)
            {
                button.interactable = record != null;
                if (record == null)
                    dot.Style(Hex(0x243752), 7);
                else if (record.HasDot(group, column))
                    dot.Style(Hex(0xffe1a3), 7);
                else
                    dot.Style(Hex(0x14243a), 7, Hex(0x86a0bf), 1.7f);
                slash.SetActive(marked);
            }
        }

        public MarkGrid(MuseumUI ui, Transform parent, GameSession game, Action tick)
        {
            this.game = game;
            var grid = Box(parent, 504, 358, 728, 135, Blue, 12, Line, 1.5f).transform;
            ui.Label(grid, "표식", 0, 3, 80, 33, 17, Gold, MiddleCenter, true);
            for (int row = 0; row < 3; row++)
                rows[row] = ui.Label(grid, "", 0, 37 + 30 * row, 80, 30, 18, Paper, MiddleCenter, true, ui.Mono);

            for (int group = 0; group < 4; group++)
            {
                int left = 103 + 158 * group;
                if (group > 0) Box(grid, left - 28, 14, 1, 107, Line);
                for (int col = 0; col < 4; col++)
                {
                    int x = left + 34 * col;
                    ui.Label(grid, game.Book.weights[col].ToString(), x - 17, 4, 34, 32, 18, Muted, MiddleCenter, true, ui.Mono);
                    for (int row = 0; row < 3; row++)
                    {
                        int r = row, g = group, c = col;
                        cells[r,g,c] = new Cell(grid, $"Mark-{r}-{g}-{c}", x, 52 + row * 30, () =>
                        {
                            game.ToggleMark(r, g, c);
                            cells[r,g,c].slash.SetActive(game.IsMarked(r, g, c));
                            tick();
                        });
                    }
                }
            }
        }

        public void Refresh()
        {
            for (int row = 0; row < 3; row++)
            {
                int selected = game.Selected(row);
                var record = selected == -1 ? null : game.Current.Card(row, selected);
                rows[row].text = record?.id ?? "—";
                rows[row].color = record == null ? Muted : Paper;
                for (int group = 0; group < 4; group++)
                    for (int col = 0; col < 4; col++)
                        cells[row,group,col].Draw(record, group, col, game.IsMarked(row, group, col));
            }
        }
    }
}
