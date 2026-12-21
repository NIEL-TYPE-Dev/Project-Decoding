using UnityEngine;
using UnityEngine.UI;

namespace PhantomThief
{
    // Original, texture-free illustrations. All coordinates are measured from the
    // top left of the poster (560x620) or the puzzle illustration (416x294).
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DeviceArt : MaskableGraphic
    {
        const int Ink = 0x080f21, Shadow = 0x101d33, Navy = 0x203452;
        const int Blue = 0x344e73, Steel = 0x6784a5, Ice = 0xb5d6ed;
        const int Brass = 0xaf8353, Gold = 0xf0cc88, Light = 0xfff1c8;

        int stage;
        bool unlocked;
        VertexHelper mesh;
        float left, top, sx, sy;
        float dx, dy, scale;

        public void Show(int stage, bool open)
        {
            raycastTarget = false;
            if (this.stage == stage && unlocked == open) return;
            this.stage = stage;
            unlocked = open;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            mesh = vertices;
            mesh.Clear();
            var area = rectTransform.rect;
            bool poster = stage == 0 || stage == 6;
            left = area.xMin;
            top = area.yMax;
            sx = area.width / (poster ? 560 : 416);
            sy = area.height / (poster ? 620 : 294);
            Place();
            switch (stage)
            {
                case 0: case 6: Poster(stage == 6); break;
                case 1: case 2: Entrance(stage == 2); break;
                case 3: Vault(); break;
                case 4: DisplayCase(); break;
                case 5: Skylight(); break;
            }
            mesh = null;
        }

        // Local coordinate system for reusing a motif at a different size.
        void Place(float x = 0, float y = 0, float zoom = 1)
        {
            dx = x;
            dy = y;
            scale = zoom;
        }

        void Point(float x, float y, int rgb, byte alpha = 255)
        {
            var pos = new Vector3(left + (x * scale + dx) * sx, top - (y * scale + dy) * sy, 0);
            var tint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);
            mesh.AddVert(pos, tint, Vector2.zero);
        }

        void Tri(int c, float x, float y, float a, float b, float u, float v, byte alpha = 255)
        {
            int i = mesh.currentVertCount;
            Point(x, y, c, alpha); Point(a, b, c, alpha); Point(u, v, c, alpha);
            mesh.AddTriangle(i, i + 1, i + 2);
        }

        void Quad(int c, float x, float y, float a, float b, float u, float v, float m, float n,
            byte alpha = 255, int bottom = -1, byte? bottomAlpha = null)
        {
            int i = mesh.currentVertCount;
            if (bottom < 0) bottom = c;
            Point(x, y, c, alpha); Point(a, b, c, alpha);
            Point(u, v, bottom, bottomAlpha ?? alpha); Point(m, n, bottom, bottomAlpha ?? alpha);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }

        void Box(int c, float x, float y, float w, float h, int bottom = -1, byte alpha = 255)
        {
            Quad(c, x, y, x + w, y, x + w, y + h, x, y + h, alpha, bottom);
        }

        void Line(int c, float x, float y, float a, float b, float weight = 1, byte alpha = 255)
        {
            float half = weight * .5f / Mathf.Sqrt((a - x) * (a - x) + (b - y) * (b - y));
            float u = (y - b) * half, v = (a - x) * half;
            // Feather sloping strokes on overlay canvases, where MSAA isn't available.
            float f = (x == a || y == b) ? 0 : .75f / weight;
            float i = 1 - f, o = 1 + f;
            Quad(c, x + u*i, y + v*i, x - u*i, y - v*i, a - u*i, b - v*i, a + u*i, b + v*i, alpha);
            if (f == 0) return;
            for (int s = -1; s <= 1; s += 2)
            {
                float m = i * s, n = o * s;
                Quad(c, x + u*m, y + v*m, a + u*m, b + v*m,
                    a + u*n, b + v*n, x + u*n, y + v*n, alpha, c, 0);
            }
        }

        void Disc(int c, float x, float y, float r, byte alpha = 255, bool glow = false, float ratio = 1)
        {
            int count = r < 5 ? 12 : r < 28 ? 32 : 80;
            int center = mesh.currentVertCount;
            Point(x, y, c, alpha);
            for (int i = 0; i <= count; ++i)
            {
                float a = i * Mathf.PI * 2 / count;
                Point(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r * ratio, c, glow ? (byte)0 : alpha);
                if (i > 0) mesh.AddTriangle(center, center + i, center + i + 1);
            }
        }

        void Ring(int c, float x, float y, float r, float width, byte alpha = 255, int count = 64)
        {
            int j = mesh.currentVertCount;
            for (int i = 0; i <= count; ++i)
            {
                float a = i * Mathf.PI * 2 / count;
                float u = Mathf.Cos(a), v = Mathf.Sin(a);
                Point(x + r * u, y + r * v, c, alpha);
                Point(x + (r - width) * u, y + (r - width) * v, c, alpha);
                if (i == 0) continue;
                mesh.AddTriangle(j, j + 2, j + 3);
                mesh.AddTriangle(j, j + 3, j + 1);
                j += 2;
            }
        }

        void Spark(float x, float y, float r, int c = Light)
        {
            float u = r * .18f;
            Quad(c, x, y - r, x + u, y, x, y + r, x - u, y);
            Quad(c, x - r * .75f, y, x, y - u, x + r * .75f, y, x, y + u);
        }

        void Sky(int w, int h, float moonX, float moonY, float radius)
        {
            Box(0x0d1a38, 0, 0, w, h, 0x618cba);
            for (int i = 0; i < w / 4; i++)
            {
                int x = (i * 617 + 17) % w, y = (i * i * 71 + i * 157 + 23) % h;
                if (i % 11 == 0) Spark(x, y, 3 + i % 5, Ice);
                else Box(Ice, x, y, 1.3f, 1.3f, -1, (byte)(70 + i % 101));
            }
            Disc(0x92d9ff, moonX, moonY, radius * 2.65f, 160, true);
            Ring(Ice, moonX, moonY, radius * 1.39f, 1, 96, 112);
            Ring(Ice, moonX, moonY, radius * 1.16f, 1, 148, 112);
            Disc(Light, moonX, moonY, radius * 1.4f, 172, true);
            Disc(0xffedbf, moonX, moonY, radius);
            Disc(0xfff6d7, moonX - radius * .08f, moonY - radius * .06f, radius * .9f);
            Spark(moonX - radius * 1.16f, moonY, radius * .17f);
            Spark(moonX + radius * .97f, moonY - radius, radius * .12f);
        }

        void City(int width, int baseline, int color, int pitch, int depth, int seed)
        {
            for (int i = 0; i <= width / pitch; i++)
            {
                int x = pitch * i, floor = ((i + seed) * (i + 7) * 17) % (depth - 16) + 16;
                int y = baseline - floor;
                Box(color, x, y, pitch, floor);
                if ((i + seed) % 3 == 0)
                {
                    Tri(color, x, y, x + pitch * .5f, y - pitch, x + pitch, y);
                    Box(color, x + pitch * .5f - 1, y - pitch - 12, 2, pitch + 12);
                }
                else Box(color, x + 3, y - 6, 5, 7);
                for (int k = 0; k < floor / 13; k++)
                {
                    if ((k + i) % 3 != 1) Box(Gold, x + 4, y + 5 + 13 * k, 3, 6, -1, 170);
                    if ((k + i * 5) % 4 == 0) Box(Light, x + pitch - 8, y + 5 + 13 * k, 3, 6);
                }
            }
        }

        void Poster(bool ending)
        {
            Sky(560, 430, ending ? 288 : 363, 163, ending ? 111 : 91);
            Line(Ice, 45, 100, 103, 66, 1, 110);
            Line(Ice, 103, 66, 166, 83, 1, 110);
            Line(Ice, 166, 83, 204, 42, 1, 110);
            Spark(45, 100, 6); Spark(103, 66, 9); Spark(166, 83, 5); Spark(204, 42, 7);
            // High cirrus and a falling star.
            Quad(Ice, 316, 214, 472, 203, 593, 207, 536, 217, 94);
            Tri(Ice, 244, 227, 560, 220, 560, 236, 85);
            Tri(Ice, 0, 147, 205, 157, 0, 160, 70);
            Tri(Ice, 488, 88, 555, 37, 490, 90, 185);
            Spark(488, 89, 9);
            City(560, 418, 0x425e83, 21, 145, 3);
            City(560, 436, 0x2a4068, 29, 126, 4);
            Box(Shadow, 0, 411, 560, 210, Ink);
            Place(ending ? 40 : 106, ending ? 268 : 212, ending ? 1.1f : 1.14f);
            Facade(false, true);
            Place();
            if (ending) Escape();
            else Lookout();
        }

        void Entrance(bool treasury)
        {
            if (treasury)
            {
                Box(0x221c34, 0, 0, 416, 294, 0x955a50);
                Disc(Gold, 208, 102, 144, 154, true);
                for (int i = 0; i < 20; ++i)
                {
                    float x = i * 25 - 30;
                    Line(Gold, 208, 88, x, 0, 1, 68);
                }
                for (int i = 0; i < 5; ++i)
                    Ring(Brass, 208, 110, 106 + i * 13, i == 0 ? 4 : 1, 164, 120);
            }
            else
            {
                Sky(416, 218, 333, 51, 27);
                City(416, 223, 0x283f64, 19, 100, 2);
            }
            Box(Navy, 0, 215, 416, 79, Ink);
            Facade(treasury, false);
            if (unlocked) return;
            if (treasury) SecurityDesk();
            else GateFixtures();
        }

        void GateFixtures()
        {
            // The two brass cases sit above the corresponding inspection buttons.
            for (int x = 87; x <= 329; x += 242)
            {
                Box(Ink, x - 48, 184, 96, 80);
                Box(Brass, x - 45, 183, 90, 61, Gold);
                Box(Shadow, x - 42, 186, 84, 55, Navy);
                Box(Gold, x - 49, 179, 98, 5, Brass);
                Box(Gold, x - 47, 239, 94, 4, Brass);
            }
            // Closing display with a clock and three entries.
            Disc(Light, 68, 212, 16);
            Ring(Brass, 68, 212, 16, 2);
            Line(Ink, 68, 212, 68, 201, 2);
            Line(Ink, 68, 212, 61, 208, 2);
            Disc(Brass, 68, 212, 2);
            for (int y = 201; y <= 223; y += 11)
            {
                Box(Gold, 91, y, 7, 3);
                Box(Ice, 101, y, 19, 3);
            }
            // Key cabinet with differently cut, suspended keys.
            Box(Brass, 294, 195, 70, 3);
            for (int i = 0; i < 3; i++)
            {
                int x = 305 + i * 24, y = i == 1 ? 231 : 226;
                Disc(Ice, x, 197, 2);
                Ring(Gold, x, 203, 7, 3, 255, 24);
                Box(Gold, x - 2, 209, 4, y - 209);
                Box(Gold, x, y - 5, 7, 4);
                if (i != 2) Box(Gold, x, y - 10, 6, 2);
            }
        }

        void SecurityDesk()
        {
            // A single workstation, with access logs and corridor footage side by side.
            Box(Shadow, 57, 239, 302, 54, Ink);
            Box(Brass, 66, 247, 284, 40);
            Box(Navy, 68, 249, 280, 36);
            Spark(90, 267, 10, Gold);
            Spark(326, 267, 10, Gold);
            Quad(0x94644f, 74, 224, 342, 224, 365, 237, 51, 237, 255, 0x573743);
            Box(Gold, 51, 237, 314, 5, Brass);
            Box(Ink, 98, 227, 44, 5); Box(Ink, 113, 212, 14, 19);
            Disc(0x65edff, 120, 196, 76, 82, true);
            Box(Steel, 66, 164, 108, 58, Shadow);
            Box(Ink, 68, 166, 104, 55);
            Box(0x295270, 72, 170, 96, 45, Shadow);
            Box(Ice, 77, 176, 34, 3);
            for (int i = 0; i < 4; i++)
            {
                Box(0x95ece9, 77, 185 + i * 7, 6, 2);
                Box(Ice, 86, 185 + i * 7, 25 - i % 2 * 8, 2);
            }
            Box(Steel, 117, 170, 1, 45);
            Quad(Steel, 120, 173, 165, 173, 150, 187, 136, 187);
            Quad(Blue, 120, 213, 135, 201, 150, 201, 165, 213);
            Box(0x95ece9, 136, 186, 14, 15);
            Disc(0xff9973, 161, 178, 2.5f);
            // Brass lamp on the opposite end of the counter.
            Disc(Ink, 300, 229, 23, 255, false, .18f);
            Box(Brass, 297, 180, 6, 49);
            Disc(Gold, 300, 194, 54, 154, true);
            Disc(Light, 300, 192, 8);
            Quad(0x4e8385, 283, 170, 317, 170, 329, 193, 271, 193, 255, 0x1a4148);
            Box(Gold, 271, 191, 58, 3);
        }

        void Facade(bool treasury, bool poster)
        {
            int stone = treasury ? 0x80534e : Blue;
            int trim = treasury ? 0xd7925c : Steel;
            int edge = treasury ? Gold : Ice;
            if (!treasury)
            {
                Quad(0x7aa2bd, 159, 49, 257, 49, 296, 93, 120, 93, 255, 0x293f61);
                Box(Ice, 158, 47, 100, 3);
                for (int i = -2; i <= 2; ++i)
                    Line(Navy, 208 + 23 * i, 49, 208 + 43 * i, 93, 3);
                Box(Blue, 146, 60, 124, 2);
            }
            Box(Ink, 0, 159, 416, 112);
            for (int x = 8; x <= 399; x += 19)
                Box(Brass, x, 183, 9, 57, Gold);
            Box(Shadow, 41, 124, 334, 147, Navy);
            Tri(stone, 12, 114, 208, 53, 404, 114);
            Tri(Shadow, 48, 110, 208, 61, 368, 110);
            Line(edge, 10, 114, 208, 52, 3);
            Line(edge, 208, 52, 406, 114, 3);
            Line(Gold, 67, 108, 208, 66, 1.5f);
            Line(Gold, 208, 66, 349, 108, 1.5f);
            Box(Brass, 67, 107, 282, 1.5f);
            Ring(Gold, 208, 89, 15, 1.5f);
            Spark(208, 89, 12, Gold);
            for (int i = 0; i < 2; ++i)
            {
                int s = i == 0 ? -1 : 1;
                for (int j = 0; j < 3; j++)
                    Line(Brass, 208 + s * 21, 87 + j * 6, 208 + s * (53 + j * 21), 97 + j * 3);
            }
            Box(trim, 22, 114, 372, 6, stone);
            Box(stone, 36, 120, 344, 11);
            Box(Brass, 36, 129, 344, 2);
            for (int x = 42; x < 379; x += 10) Box(Shadow, x, 120, 4, 6);
            for (int i = 0; i < 4; i++)
            {
                float x = 39 + (i % 2) * 56 + (i / 2) * 244;
                Box(stone, x + 4, 138, 34, 125, trim);
                Box(edge, x + 4, 138, 3, 125);
                for (int k = 0; k < 4; ++k) Box(Shadow, x + 12 + k * 7, 147, 3, 109, stone);
                Box(trim, x, 131, 42, 10, stone);
                Box(trim, x, 259, 42, 10, stone);
                Box(Gold, x + 1, 141, 40, 2);
                if (i == 0 || i == 2)
                {
                    Disc(Gold, x + 49, 184, 36, 164, true);
                    Box(Light, x + 45, 167, 8, 36, Gold);
                }
            }
            Box(Brass, 145, 132, 126, 28);
            Box(Shadow, 147, 134, 122, 24);
            if (poster)
            {
                Spark(208, 146, 9, Gold);
                Box(Brass, 157, 145, 36, 1); Box(Brass, 223, 145, 36, 1);
            }
            Box(trim, 150, 162, 116, 106);
            Box(Ink, 154, 166, 108, 102);
            if (!poster && unlocked)
            {
                Box(0x283b56, 162, 166, 92, 102, Ink);
                if (treasury)
                {
                    Box(Steel, 177, 189, 62, 65);
                    Box(Navy, 180, 192, 56, 59);
                    Ring(Gold, 208, 221, 16, 3);
                    Disc(Gold, 208, 221, 5);
                    for (int i = 0; i < 3; i++)
                        Line(Gold, 208, 221, 208 + Mathf.Sin(i * 2.1f) * 16, 221 - Mathf.Cos(i * 2.1f) * 16, 2);
                }
                else
                {
                    Box(Brass, 179, 187, 58, 67);
                    Box(0x593241, 182, 190, 52, 64);
                    Box(Brass, 207, 190, 2, 64);
                    Spark(208, 218, 12);
                }
                Quad(Gold, 179, 253, 237, 253, 261, 267, 155, 267, 98);
                for (int s = -1; s <= 1; s += 2)
                {
                    int edgeX = 208 + s * 53, outer = 208 + s * 70;
                    Quad(stone, edgeX, 166, outer, 153, outer, 269, edgeX, 266);
                    Line(Gold, outer, 153, outer, 269, 2);
                }
            }
            else
            {
                for (int x = 156; x <= 210; x += 54)
                {
                    Box(Brass, x, 167, 50, 101);
                    Box(treasury ? 0x5e3041 : Navy, x + 2, 169, 46, 99, Shadow);
                    Box(poster ? Gold : trim, x + 8, 175, 34, 48, poster ? Brass : stone);
                    Box(trim, x + 8, 230, 34, 30, stone);
                }
                if (!poster) Padlock(208, treasury ? 197 : 218);
            }
            for (int i = 0; i < 3; i++)
            {
                Box(trim, 26 - i * 12, 268 + i * 9, 364 + i * 24, 9, Navy);
                Box(edge, 26 - i * 12, 268 + i * 9, 364 + i * 24, 1);
            }
        }

        void Padlock(float x, float y)
        {
            Disc(Ink, x, y, 24);
            Ring(Gold, x, y, 23, 1.5f);
            Ring(Gold, x, y - 6, 8, 3);
            Box(Gold, x - 8, y - 6, 3, 8); Box(Gold, x + 5, y - 6, 3, 8);
            Box(Light, x - 11, y - 2, 22, 15, Gold);
            Disc(Shadow, x, y + 4, 2.5f);
            Box(Shadow, x - 1, y + 5, 2, 5);
        }

        void Vault()
        {
            Box(Shadow, 0, 0, 416, 294, Blue);
            for (int x = 15; x < 416; x += 32) Box(Ink, x, 0, 2, 294);
            Box(Ink, 0, 266, 416, 28, Navy);
            Box(Ink, 58, 23, 300, 249);
            Box(Steel, 66, 16, 284, 246, Blue);
            Box(Shadow, 73, 25, 270, 230);
            Box(Brass, 80, 31, 256, 218, Gold);
            Box(Ink, 82, 33, 252, 214);
            for (int i = 0; i < 8; i++)
            {
                Box(Steel, 88 + 32 * i, 40, 16, 8);
                Box(Steel, 88 + 32 * i, 232, 16, 8);
            }
            if (unlocked)
            {
                Box(Navy, 109, 50, 204, 181, Shadow);
                Place(80, 55, .65f);
                Case(false);
                Place();
                Quad(Steel, 91, 41, 14, 14, 14, 279, 91, 240, 255, Blue);
                Quad(Shadow, 86, 48, 24, 30, 24, 263, 86, 232);
                Box(Navy, 6, 15, 10, 264, Shadow);
                for (int i = 0; i < 4; i++) Box(Ice, 1, 64 + i * 48, 22, 23, Blue);
                return;
            }
            Box(Steel, 88, 39, 240, 202, Navy);
            Box(Navy, 94, 45, 228, 190, Blue);
            for (int i = 0; i < 2; i++)
            {
                Box(Ink, 61, 65 + 121 * i, 40, 37);
                Box(Ice, 58, 60 + 121 * i, 40, 37, Blue);
                for (int j = 0; j < 2; j++)
                {
                    Disc(Ink, 119 + j * 186, 63 + i * 154, 6);
                    Disc(Steel, 118 + j * 186, 62 + i * 154, 4);
                }
            }
            Place(-7, 10, .9f);
            Disc(Ink, 208, 145, 88);
            Disc(Blue, 208, 140, 87);
            Ring(Steel, 208, 140, 87, 5);
            Ring(Gold, 208, 140, 79, 1.5f);
            for (int i = 0; i < 48; ++i)
            {
                float u = Mathf.Sin(i * Mathf.PI / 24), v = Mathf.Cos(i * Mathf.PI / 24);
                int r = i % 4 == 0 ? 62 : 70;
                Line(Ice, 208 + u * r, 140 + v * r, 208 + u * 75, 140 + v * 75, 1.5f);
                if (i % 8 != 0) continue;
                Line(Ink, 208, 144, 208 + u * 64, 144 + v * 64, 11);
                Line(Steel, 208, 140, 208 + u * 64, 140 + v * 64, 9);
                Line(Ice, 208, 137, 208 + u * 64, 137 + v * 64, 2);
                Disc(Gold, 208 + u * 64, 140 + v * 64, 6);
            }
            Ring(Ink, 208, 142, 52, 10);
            Ring(Gold, 208, 140, 51, 7);
            Padlock(208, 140);
            Place();
            // A cluster of impressions across the door seam, without an owner order.
            Box(0x662637, 271, 120, 79, 37);
            Box(0xdb7055, 271, 122, 79, 2);
            Box(0xdb7055, 271, 152, 79, 2);
            Box(0xa13830, 310, 177, 9, 17);
            Disc(0xc54a38, 314.5f, 194, 4.5f);
            Disc(0xd05b40, 331, 107, 5);
            Disc(0xd05b40, 250, 156, 5);
            Wax(306, 115, 3, -101);
            Wax(310, 160, 3, -78);
            Wax(268, 139, 4, -51);
        }

        void Wax(int x, int y, int sides, float startAngle)
        {
            Disc(Ink, x + 1, y + 3, 28, 180);
            Disc(0x8b3033, x, y, 27);
            Disc(0xd05b40, x, y - 2, 26);
            Disc(0x8e2d2b, x, y, 22);
            Ring(0xffad78, x, y, 23, 1.5f);
            // A single cream outline per stamp. The wax rims can overlap, never the shapes.
            float radius = sides == 3 ? 16 : 15;
            for (int i = 0; i < sides; i++)
            {
                float a = startAngle * Mathf.Deg2Rad + i * 2 * Mathf.PI / sides;
                float b = a + 2 * Mathf.PI / sides;
                float u = x + radius * Mathf.Cos(a), v = y + radius * Mathf.Sin(a);
                Line(Light, u, v, x + radius * Mathf.Cos(b), y + radius * Mathf.Sin(b), 3.5f);
                Disc(Light, u, v, 1.75f);
            }
        }

        void Ruby(float x, float y, float r)
        {
            Disc(0xff3b50, x, y, r * 2.6f, 138, true);
            float l = x - r, h = x + r, t = y - .5f * r, b = y + .77f * r;
            float a = x - .6f * r, c = x + .6f * r, m = x - r * .43f, n = x + r * .43f;
            Tri(0xff6571, l, y, a, t, m, y);
            Tri(0xffc7bc, a, t, x, t, m, y);
            Tri(0xff4559, m, y, x, t, n, y);
            Tri(0xff99a0, x, t, c, t, n, y);
            Tri(0xeb1647, n, y, c, t, h, y);
            Tri(0xda103a, l, y, m, y, x, b);
            Tri(0xff2c42, m, y, n, y, x, b);
            Tri(0xa60639, n, y, h, y, x, b);
            Line(0xffc5c5, l, y, h, y, 1);
            Spark(a, t, r * .45f, 0xffffff);
            Spark(h, y, r * .22f);
        }

        void DisplayCase()
        {
            Box(Ink, 0, 0, 416, 294, Navy);
            for (int x = 15; x < 416; x += 22) Box(Blue, x, 0, 2, 294);
            Box(Shadow, 0, 245, 416, 49, Ink);
            Disc(Ice, 208, 118, 160, 70, true);
            Case(unlocked);
            if (unlocked)
            {
                // The moonlit plinth stays empty. The gem is now in the thief's glove.
                Quad(Ink, 416, 203, 365, 174, 348, 208, 416, 266);
                Quad(Light, 381, 183, 365, 173, 342, 209, 358, 221);
                Quad(Blue, 322, 147, 370, 176, 345, 212, 304, 190, 255, Ink);
                Quad(Navy, 309, 159, 332, 153, 307, 192, 273, 175);
                Quad(Blue, 273, 175, 247, 151, 258, 150, 293, 168, 255, Navy);
                Line(Ice, 247, 151, 258, 150, 1.5f);
                Ruby(301, 136, 34);
                Quad(Blue, 341, 162, 318, 145, 290, 159, 308, 174, 255, Navy);
                Line(Steel, 291, 159, 319, 145, 2);
            }
        }

        void Case(bool lifted)
        {
            Quad(Ice, 176, 0, 240, 0, 335, 196, 81, 196, 94, Ice, 13);
            Box(Ink, 98, 199, 220, 67);
            Box(Blue, 123, 206, 170, 51, Navy);
            Box(Brass, 143, 212, 130, 34);
            Box(Shadow, 145, 214, 126, 30);
            Spark(208, 229, 12, Gold);
            Quad(Steel, 116, 168, 300, 168, 325, 195, 91, 195, 255, Blue);
            Box(Gold, 91, 195, 234, 10, Brass);
            Disc(Ink, 208, 176, 62, 255, false, .2f);
            Box(Brass, 146, 164, 124, 12);
            Disc(Gold, 208, 164, 62, 255, false, .2f);
            Disc(lifted ? Light : Shadow, 208, 164, 56, 255, false, .19f);
            if (!lifted) Ruby(208, 122, 48);
            float y = lifted ? -70 : 62;
            Quad(Ice, 123, y - 20, 293, y - 20, 319, y, 97, y, 93);
            Box(0x9bdaff, 97, y, 222, 132, -1, 29);
            Box(0x9bdaff, 97, y, 26, 132, -1, 37);
            Box(0x9bdaff, 293, y, 26, 132, -1, 37);
            Box(Ice, 97, y, 222, 2);
            Box(Ice, 122, y - 20, 172, 2);
            Box(Ice, 97, y + 130, 222, 2);
            for (int i = 0; i < 2; i++)
            {
                int front = 97 + i * 222, back = 123 + i * 170;
                Line(Ice, front, y, back, y - 20, 2);
                Box(Ice, front - 1, y, 2, 132);
                Box(Ice, back - 1, y - 20, 2, 126, -1, 130);
                Line(Ice, front, y + 132, back, y + 106, 1);
            }
            Quad(Ice, 148, y, 176, y, 110, y + 99, 110, y + 57, 62);
            Quad(Ice, 249, y + 130, 312, y + 35, 312, y + 50, 259, y + 130, 52);
            Spark(98, y, 15); Spark(318, y + 86, 9);
        }

        void Skylight()
        {
            Sky(416, 294, 208, 115, 51);
            for (int s = -1; s <= 1; s += 2)
            {
                float side = 208 + s * 208;
                float near = 208 + s * 118;
                Quad(Navy, side, 0, near, 0, side, 259, side, 294, 255, Ink);
                Line(Steel, near, 0, side, 259, 12);
                Line(Gold, near - 8 * s, 0, side, 282, 2);
                if (!unlocked)
                {
                    Quad(Ice, 208, 0, near, 0, side, 259, 208, 259, 33);
                    Line(Shadow, 208 + 53 * s, 0, 208 + 97 * s, 259, 7);
                    Line(Ice, 208 + 56 * s, 0, 208 + 100 * s, 259, 1.5f);
                }
            }
            Box(Navy, 0, 0, 416, 28);
            Box(Steel, 0, 28, 416, 5);
            Box(Shadow, 0, 251, 416, 43, Ink);
            Box(Steel, 0, 251, 416, 5);
            if (!unlocked)
            {
                Quad(Ice, 245, 32, 264, 32, 115, 251, 96, 251, 50);
                Box(Navy, 56, 77, 304, 9); Box(Steel, 56, 77, 304, 2);
                Box(Navy, 25, 158, 366, 11); Box(Steel, 25, 158, 366, 3);
                Box(Shadow, 200, 33, 16, 218);
                Box(Brass, 207, 33, 2, 218);
                Padlock(208, 163);
                Circuit(false);
                Circuit(true);
            }
            else
            {
                Quad(Light, 159, 86, 257, 86, 413, 294, 6, 294, 68, Light, 0);
                for (int s = -1; s <= 1; s += 2)
                {
                    float hinge = 208 + s * 127;
                    Quad(Ice, hinge, 33, hinge + s * 54, 0, 208 + s * 208, 180, 208 + s * 203, 251, 65);
                    Line(Ice, hinge + s * 54, 0, 208 + s * 208, 180, 4);
                }
                Spark(85, 199, 12); Spark(274, 173, 8); Spark(194, 215, 6);
                Line(Ink, 157, 0, 180, 294, 6);
                Line(Gold, 159, 0, 182, 294, 1);
            }
        }

        void Circuit(bool east)
        {
            // The screen overlays Korean terminal labels at y=76 and y=234.
            int x = east ? 332 : 84, bend = x + (east ? 28 : -28);
            int c = east ? 0x9aeaf7 : Gold;
            Wire(x, 92, x, 114, c, east);
            Wire(x, 114, bend, 142, c, east);
            Wire(bend, 142, bend, 168, c, east);
            Wire(bend, 168, x, 196, c, east);
            Wire(x, 196, x, 218, c, east);
            if (!east)
            {
                Disc(c, x, 114, 2); Disc(c, bend, 142, 2);
                Disc(c, bend, 168, 2); Disc(c, x, 196, 2);
            }
            for (int y = 76; y <= 234; y += 158)
            {
                Box(c, x - 56, y - 16, 112, 32);
                Box(Shadow, x - 54, y - 14, 108, 28, Ink);
                int terminal = y == 76 ? 99 : 211;
                Disc(Ink, x, terminal, 10);
                if (east) Quad(c, x, terminal - 8, x + 8, terminal, x, terminal + 8, x - 8, terminal);
                else Disc(c, x, terminal, 7);
                Disc(Ink, x, terminal, 3);
            }
        }

        void Wire(int x, int y, int u, int v, int c, bool dashed)
        {
            Line(Ink, x, y, u, v, 11);
            Disc(Ink, u, v, 5.5f);
            int n = dashed ? (x == u ? 2 : 3) : 1;
            for (int i = 0; i < n; ++i)
            {
                float a = (float)i / n, b = (i + (dashed ? .65f : 1f)) / n;
                Line(c, x + a * (u - x), y + a * (v - y), x + b * (u - x), y + b * (v - y), 4);
            }
        }

        void TopHat()
        {
            // The white domino mask, folded high collar and the little brass pin
            // all catch the same rim of moonlight.
            Quad(Ink, 106, 221, 167, 215, 155, 274, 118, 281);
            Quad(Ink, 153, 211, 174, 220, 179, 262, 153, 257);
            Tri(Ink, 172, 224, 185, 245, 172, 245);
            Tri(Ink, 111, 221, 130, 225, 90, 259);
            Tri(Ink, 117, 232, 128, 237, 104, 266);
            Quad(Light, 137, 224, 177, 220, 176, 238, 158, 238);
            Tri(Light, 174, 221, 184, 219, 175, 233);
            Tri(Ink, 154, 227, 175, 225, 164, 232);
            Line(Brass, 173, 224, 181, 240, 1.5f);
            Line(Gold, 180, 245, 179, 260, 1.3f);
            Quad(Ink, 81, 164, 158, 153, 162, 217, 104, 224);
            Quad(Navy, 83, 164, 115, 160, 105, 222, 100, 219, 255, Ink);
            Tri(Blue, 136, 156, 158, 153, 162, 216);
            Quad(0x9a2848, 99, 199, 161, 190, 162, 207, 103, 217, 255, 0x5c1835);
            Line(Gold, 102, 210, 162, 201, 2);
            Disc(Brass, 153, 201, 5);
            Spark(154, 200, 8);
            Line(Ice, 81, 164, 158, 153, 2);
            Line(Ice, 158, 153, 162, 194, 2);
            Quad(Ink, 63, 221, 208, 200, 186, 218, 96, 231);
            Line(Gold, 65, 221, 208, 200, 2);
            Tri(Blue, 69, 223, 138, 213, 98, 226);
        }

        void Lookout()
        {
            // Roofline and chimney cap.
            Quad(Shadow, 0, 528, 560, 604, 560, 620, 0, 620);
            Quad(Ink, 0, 568, 560, 607, 560, 620, 0, 620);
            Line(Steel, 0, 528, 560, 604, 4);
            Box(Ink, 175, 485, 134, 135);
            Box(Shadow, 280, 485, 29, 135, Ink);
            Box(Blue, 158, 474, 164, 16, Ink);
            Box(Steel, 158, 474, 164, 3);
            Box(Navy, 165, 491, 151, 6);
            // Legs, boots and trouser folds.
            Quad(Ink, 105, 362, 162, 359, 114, 460, 69, 457);
            Quad(Ink, 69, 451, 114, 451, 76, 539, 49, 535);
            Tri(Navy, 111, 450, 94, 470, 69, 534);
            Quad(Ink, 51, 517, 74, 521, 99, 541, 45, 536);
            Quad(Ink, 123, 374, 223, 339, 222, 390, 133, 411);
            Quad(Ink, 205, 353, 228, 343, 246, 465, 214, 465);
            Tri(Navy, 225, 344, 244, 442, 218, 384);
            Quad(Ink, 214, 444, 242, 445, 284, 474, 210, 474);
            Tri(Blue, 246, 454, 281, 472, 262, 468);
            Line(Gold, 227, 345, 243, 431, 2);
            // Coat, tails and windswept cape.
            Quad(Ink, 106, 265, 165, 266, 177, 365, 105, 382);
            Quad(Shadow, 108, 278, 146, 269, 151, 329, 117, 354, 255, Ink);
            Tri(Light, 149, 267, 170, 270, 172, 326);
            Tri(Navy, 123, 280, 150, 272, 173, 335);
            Quad(Ink, 110, 267, 165, 254, 205, 247, 178, 282);
            Tri(Brass, 152, 263, 204, 247, 178, 267);
            Quad(Ink, 77, 238, 136, 259, 142, 301, 100, 279);
            Tri(Blue, 77, 238, 117, 252, 104, 271);
            Quad(0x86213e, 35, 307, 119, 271, 100, 423, -6, 493);
            Tri(0xbf2b47, 86, 390, 103, 409, -6, 488);
            Quad(Ink, -6, 294, 106, 268, 132, 323, -9, 453);
            Tri(Ink, 105, 304, 133, 315, 14, 481);
            Tri(Ink, 116, 318, 145, 381, 70, 478);
            Tri(0x1a3150, 1, 300, 118, 271, -2, 349);
            Tri(0x12243f, 0, 323, 114, 292, -2, 417);
            Tri(Navy, 19, 411, 98, 327, -15, 467);
            Line(Steel, 0, 296, 105, 269, 2);
            TopHat();
            // Gloved hand resting on the raised knee.
            Quad(Ink, 123, 288, 154, 281, 185, 343, 146, 355);
            Quad(Ink, 144, 348, 185, 327, 223, 332, 220, 349);
            Tri(Blue, 117, 291, 134, 283, 164, 337);
            Tri(Navy, 141, 293, 167, 339, 150, 328);
            Quad(Gold, 198, 327, 210, 325, 214, 348, 203, 349);
            Tri(Ink, 150, 348, 210, 346, 169, 367);
            Quad(Ink, 209, 326, 224, 328, 244, 348, 211, 345);
            Tri(Ink, 224, 328, 241, 337, 249, 353);
            Line(Ice, 209, 326, 224, 328, 2);
            Line(Ice, 224, 328, 241, 337, 2);
            Line(Gold, 165, 337, 198, 327, 1.5f);
            Disc(Gold, 193, 338, 2);
            // Garnet silk is a clothing accent, not the stolen gem.
            Quad(0xc72e4b, 104, 256, 158, 266, 135, 280, 98, 270, 255, 0x761a3d);
            Quad(0xb12a48, -8, 235, 51, 259, 42, 279, -7, 258);
            Quad(0x8f203d, 40, 258, 111, 260, 107, 268, 42, 279);
            Tri(0xde4051, 33, 272, 102, 261, 74, 275);
            Spark(129, 267, 7, Gold);
        }

        void Escape()
        {
            // A new silhouette, mid-leap across the roof, framed by the full moon.
            Quad(Ink, 0, 308, 94, 369, 94, 620, 0, 620);
            Line(Steel, 0, 308, 98, 370, 4);
            Quad(Ink, 354, 469, 560, 380, 560, 620, 354, 620);
            Line(Steel, 354, 469, 560, 380, 5);
            Line(Blue, 354, 481, 560, 392, 2);
            for (int i = 0; i < 4; i++)
            {
                int x = 375 + 46 * i, y = 491 - 20 * i;
                Quad(Shadow, x, y, x + 27, y - 11, x + 27, 620, x, 620, 255, Ink);
                Line(Navy, x, y, x, 606, 2);
            }
            Quad(Ink, 0, 494, 400, 562, 400, 620, 0, 620);
            Line(Blue, 0, 494, 400, 562, 4);
            Place(243, 7, .48f);
            TopHat();
            Place();
            Quad(Ink, 278, 111, 333, 126, 301, 154, 286, 141);
            Quad(Ink, 298, 121, 321, 143, 278, 200, 244, 184);
            Quad(Ink, 282, 133, 308, 147, 337, 158, 330, 174);
            Quad(Ink, 325, 161, 355, 133, 363, 142, 330, 174);
            Quad(Ink, 350, 134, 357, 119, 371, 130, 362, 144);
            Ruby(375, 119, 20);
            Quad(Ink, 268, 182, 342, 172, 338, 196, 274, 211);
            Quad(Ink, 323, 182, 343, 172, 375, 239, 364, 245);
            Tri(Ink, 355, 232, 397, 244, 368, 248);
            Quad(Ink, 243, 182, 280, 201, 210, 247, 194, 233);
            Quad(Ink, 199, 229, 212, 247, 138, 242, 140, 229);
            Tri(Ink, 128, 257, 132, 228, 153, 231);
            Quad(0x9e243d, 171, 145, 281, 128, 237, 180, 124, 219);
            Quad(Ink, 159, 132, 299, 119, 251, 164, 91, 174);
            Tri(Ink, 116, 203, 164, 142, 281, 148);
            Tri(Blue, 171, 132, 274, 128, 125, 171);
            Quad(0xb12345, 187, 97, 252, 108, 233, 114, 150, 108);
            Quad(0xde3951, 248, 107, 303, 124, 295, 130, 218, 111);
            Spark(390, 110, 12);
        }
    }
}
