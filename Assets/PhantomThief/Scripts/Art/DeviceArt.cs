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
        bool unlocked, rubyTaken;
        VertexHelper mesh;
        float left, top, sx, sy;
        float dx, dy, scale;

        public void Show(int stage, bool open, bool rubyTaken = false)
        {
            raycastTarget = false;
            if (this.stage == stage && unlocked == open && this.rubyTaken == rubyTaken) return;
            this.stage = stage;
            unlocked = open;
            this.rubyTaken = rubyTaken;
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
                case 7: DeskDetail(); break;
                case 8: BoothDetail(); break;
                case 9: SealDetail(); break;
                case 10: MotorPlateDetail(); break;
                case 11: PracticeLock(); break;
                case 12: CameraDetail(); break;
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

        void PracticeLock()
        {
            Sky(416, 212, 87, 52, 30);
            Tri(Ice, 0, 61, 129, 69, 0, 68, 67);
            Tri(Ice, 307, 67, 416, 57, 416, 66, 65);
            Line(Ice, 347, 49, 393, 19, 1, 148);
            Spark(347, 49, 6);
            City(416, 216, Blue, 18, 88, 3);
            City(416, 223, Navy, 26, 78, 4);
            Place(-14, 72, .5f);
            Facade(false, true);
            Place();
            Box(Shadow, 0, 203, 416, 19);
            // A scarf draped over the edge of the opposite roof.
            Box(Steel, 0, 208, 416, 65, Navy);
            Box(Ice, 0, 208, 416, 2);
            Box(Shadow, 0, 271, 416, 23, Ink);
            Box(Steel, 0, 271, 416, 3);
            Line(Blue, 350, 210, 383, 272, 2);
            Box(Ink, 382, 274, 2, 20);
            Quad(0x831c3c, 0, 202, 164, 215, 100, 238, 0, 229, 255, 0xc22d46);
            Tri(0xe34855, 0, 204, 117, 214, 0, 217);
            Quad(0x751a39, 0, 215, 84, 228, 49, 248, 0, 254);
            Quad(0x9a2242, 62, 225, 139, 220, 98, 272, 18, 272, 255, 0xd1354a);
            Tri(0x791435, 94, 230, 65, 272, 29, 272);
            Quad(0xba2848, 18, 272, 98, 272, 93, 294, 12, 294, 255, 0x661838);
            Tri(0x751a39, 29, 272, 65, 272, 61, 294);
            Line(Gold, 32, 271, 72, 229, 1.5f);
            Line(Brass, 32, 271, 26, 294, 1.5f);

            // A folded calling card and the shadow of the lock on top.
            Quad(Shadow, 112, 223, 301, 213, 378, 251, 156, 270);
            Quad(Light, 114, 220, 301, 210, 378, 248, 156, 267, 255, 0xe2bc85);
            Line(Brass, 153, 260, 364, 243, 1);
            Line(Brass, 364, 243, 305, 215, 1);
            Disc(Ink, 229, 244, 116, 160, true, .18f);
            Disc(Shadow, 239, 244, 86, 170, false, .09f);

            // The left post stays anchored when the right tip springs loose.
            float arch = unlocked ? 60 : 94;
            float tip = unlocked ? 98 : 146;
            Shackle(arch, tip, 42, 23, Ink);
            Shackle(arch, tip - 3, 42, 17, Steel);
            Shackle(arch, tip - 5, 45, 9, Ice);
            Shackle(arch, tip - 6, 47, 3, Light);
            if (unlocked)
            {
                Disc(0x6affce, 284, 118, 63, 197, true);
                Spark(285, 117, 14);
                Spark(304, 104, 6, 0xb0ffdd);
                Spark(262, 111, 5);
            }

            // Bevelled brass case with a dark enamel escutcheon.
            LockFace(0, Ink, Ink);
            LockFace(4, Gold, 0x794637);
            LockFace(8, Light, Brass);
            LockFace(11, 0xffdc8e, 0xc28449);
            LockFace(16, 0xa36c3b, 0x80443a);
            LockFace(18, 0xffedb5, 0xe2a75e);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = 242 + s * 52;
                for (int y = 160; y <= 220; y += 60)
                {
                    Disc(0x80443a, x, y, 4.5f);
                    Disc(Brass, x, y - 1, 3.5f);
                    Line(Light, x - 2, y, x + 2, y - 2, 1.5f);
                }
                for (int j = -1; j <= 1; j++)
                    Line(Brass, x - 16 * s, 190 + 5 * j, x + (4 - 6 * Mathf.Abs(j)) * s, 190 + 8 * j, 2);
            }
            Disc(Light, 242, 192, 39);
            Disc(0x744135, 242, 190, 39);
            Disc(Gold, 242, 190, 36);
            Disc(Ink, 242, 190, 33);
            int accent = unlocked ? 0x9bffce : Light;
            Ring(unlocked ? accent : Brass, 242, 190, 29, 1.5f);
            Disc(unlocked ? 0x57ffbf : Gold, 242, 190, 31, (byte)(unlocked ? 156 : 49), true);
            Disc(accent, 242, 183, 10);
            Quad(accent, 238, 189, 246, 189, 250, 207, 234, 207);
            Spark(181, 143, 11);
        }

        void Shackle(float y, float tip, float radius, float width, int color)
        {
            float x = 242 - radius, v = y;
            Line(color, x, y, x, 146, width);
            for (int i = 1; i <= 32; i++)
            {
                float a = Mathf.PI * i / 32;
                float u = 242 - radius * Mathf.Cos(a), w = y - radius * Mathf.Sin(a);
                Line(color, x, v, u, w, width);
                Disc(color, u, w, width / 2);
                x = u;
                v = w;
            }
            Line(color, x, y, x, tip, width);
        }

        void LockFace(float inset, int topColor, int baseColor)
        {
            float l = 162 + inset, r = 322 - inset, t = 134 + inset, b = 246 - inset;
            float cut = 17 - inset * .5f;
            Quad(topColor, l + cut, t, r - cut, t, r, t + cut, l, t + cut);
            Box(topColor, l, t + cut, r - l, b - t - cut * 2, baseColor);
            Quad(baseColor, l, b - cut, r, b - cut, r - cut, b, l + cut, b);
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
            // Both workstations remain in reach after their doors open.
            if (treasury) SecurityDesk();
            else GateFixtures();
        }

        void GateFixtures()
        {
            // Paired display cabinets flank the front entrance.
            for (int x = 87; x <= 329; x += 242)
            {
                Box(Ink, x - 48, 184, 96, 80);
                Box(Brass, x - 45, 183, 90, 61, Gold);
                Box(Shadow, x - 42, 186, 84, 55, Navy);
                Box(Gold, x - 49, 179, 98, 5, Brass);
                Box(Gold, x - 47, 239, 94, 4, Brass);
                Box(Navy, x - 44, 243, 88, 20, Shadow);
                Box(Brass, x - 48, 263, 96, 4, Shadow);
                Box(Brass, x - 2, 249, 4, 8);
                Box(Brass, x - 12, 252, 24, 2);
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
            Box(Light, 264, 201, 15, 26, Gold);
            Box(Brass, 267, 207, 9, 8);
            Box(Brass, 267, 219, 9, 1.5f);
        }

        void BoothDetail()
        {
            Sky(416, 197, 256, 46, 22);
            City(416, 197, 0x253a60, 28, 105, 3);
            Box(Navy, 0, 183, 416, 111, Ink);
            for (int x = 0; x <= 416; x += 104)
            {
                Box(Shadow, x - 4, 0, 8, 187);
                Box(Steel, x - 4, 0, 1, 187);
            }
            Box(Ink, 0, 12, 416, 5);
            Box(Brass, 0, 17, 416, 1);
            Box(Navy, 0, 71, 416, 6);
            Box(Steel, 0, 75, 416, 1);
            Box(Brass, 0, 187, 416, 2);

            // The two brass cases match the clock and key inspection areas.
            for (int x = 104; x <= 312; x += 208)
            {
                Disc(Gold, x, 114, 105, 95, true);
                Box(Ink, x - 81, 92, 162, 161);
                Box(Brass, x - 77, 91, 154, 157, Gold);
                Box(Navy, x - 74, 95, 148, 149, Shadow);
                Box(Shadow, x - 68, 111, 136, 112, Blue);
                Box(Brass, x - 68, 110, 136, 2);
                Box(Brass, x - 68, 222, 136, 1);
                Box(Gold, x - 80, 85, 160, 7, Brass);
                Box(Gold, x - 82, 245, 164, 5, Brass);
                Box(Brass, x - 48, 100, 96, 1);
                Box(Shadow, x - 10, 97, 20, 9);
                Spark(x, 101, 6, Gold);
                for (int side = -1; side <= 1; side += 2)
                {
                    Disc(Gold, x + side * 67, 101, 1.5f);
                    Disc(Gold, x + side * 67, 233, 1.5f);
                }
                Box(Ink, x - 29, 230, 58, 6);
                Box(Brass, x - 25, 231, 50, 2);
            }

            Disc(Shadow, 103, 145, 30);
            Disc(Light, 103, 144, 27);
            Ring(Brass, 103, 144, 28, 2);
            for (int i = 0; i < 12; i++)
            {
                float u = Mathf.Sin(i * Mathf.PI / 6), v = Mathf.Cos(i * Mathf.PI / 6);
                Line(Brass, 103 + 21 * u, 144 + 21 * v, 103 + 24 * u, 144 + 24 * v, 1.7f);
            }
            Line(Ink, 103, 144, 103, 124, 2);
            Line(Ink, 103, 144, 91, 137, 3);
            Disc(Brass, 103, 144, 3);
            for (int y = 178; y <= 206; y += 14)
            {
                Box(Shadow, 47, y, 114, 12);
                Box(Gold, 52, y + 4, 12, 4);
                Box(Ice, 71, y + 4, y == 192 ? 39 : 48, 3);
                Box(Steel, 130, y + 4, 25, 3);
            }

            Box(Gold, 255, 119, 114, 3, Brass);
            for (int x = 272; x <= 352; x += 40)
            {
                int end = x == 312 ? 169 : 164;
                Box(Ink, x, 137, 5, 30);
                Ring(Gold, x, 132, 10, 3.5f);
                Box(Gold, x - 2, 140, 4, end - 140);
                Box(Gold, x, end - 5, 9, 5);
                if (x != 352) Box(Gold, x, end - 11, 6, 3);
                Disc(Brass, x, 122, 3);
                Disc(Ice, x, 121, 2);
            }
            Box(Ink, 261, 178, 106, 43);
            Box(Light, 259, 175, 106, 42, 0xe4c591);
            Box(Brass, 267, 183, 54, 3);
            for (int y = 193; y <= 205; y += 6) Box(0x694f49, 267, y, y == 199 ? 52 : 60, 2);
            Disc(0xae2741, 346, 198, 10);
            Ring(0xe4544b, 346, 198, 9, 1);
            Spark(346, 198, 6);
            Disc(Gold, 312, 176, 3);

            // The same crate is printed on the shipping rule and the packing log.
            Box(Ink, 188, 137, 44, 76);
            Box(Light, 186, 134, 44, 76, 0xdfc18e);
            Disc(Brass, 208, 137, 3);
            Disc(Gold, 208, 136, 2);
            Crate(208, 156);
            Box(0x804237, 192, 173, 32, 2.5f);
            for (int i = 0; i < 4; i++)
                Box(Brass, 192, 181 + 6 * i, i == 3 ? 17 : 31, 2);
            Tri(Brass, 222, 210, 222, 202, 230, 202);

            Box(0x724a43, 0, 250, 416, 23, 0x382237);
            Box(Gold, 0, 271, 416, 5, Brass);
            Box(Ink, 0, 276, 416, 18);
            Box(Blue, 0, 282, 416, 1);
            Box(Brass, 124, 285, 168, 1);
            Box(Ink, 195, 281, 26, 10);
            Spark(208, 285, 6, Gold);
        }

        void Crate(float x, float y)
        {
            const int wood = 0x844d35;
            Box(wood, x - 12, y - 10, 24, 20);
            Box(Gold, x - 10, y - 8, 20, 16);
            for (int i = -1; i <= 1; ++i) Box(Brass, x + 5 * i, y - 8, 1, 16);
            Line(wood, x - 10, y - 8, x + 10, y + 8, 2);
            Line(wood, x - 10, y + 8, x + 10, y - 8, 2);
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
            // A bound booklet and open ledger on the counter.
            Box(Ink, 151, 230, 112, 5);
            Box(Light, 154, 228, 39, 4);
            Box(0x287371, 151, 224, 43, 5);
            Box(Gold, 155, 224, 3, 5);
            Box(0x84263e, 202, 229, 61, 4);
            Quad(Light, 205, 224, 232, 227, 232, 232, 203, 230);
            Quad(Gold, 232, 227, 258, 224, 262, 230, 232, 232);
            Box(0xffca89, 190, 226, 10, 6);
            // Brass lamp on the opposite end of the counter.
            Disc(Ink, 300, 229, 23, 255, false, .18f);
            Box(Brass, 297, 180, 6, 49);
            Disc(Gold, 300, 194, 54, 154, true);
            Disc(Light, 300, 192, 8);
            Quad(0x4e8385, 283, 170, 317, 170, 329, 193, 271, 193, 255, 0x1a4148);
            Box(Gold, 271, 191, 58, 3);
            Box(0x47708b, 279, 199, 16, 20, Navy);
            Disc(Light, 287, 206, 3);
            Box(Light, 305, 199, 16, 20, Gold);
            Box(Brass, 309, 204, 8, 7);
        }

        void DeskDetail()
        {
            // Tall panes behind the night shift's desk.
            Sky(416, 150, 234, 20, 17);
            City(416, 150, 0x314c70, 23, 94, 5);
            City(416, 150, Navy, 31, 63, 2);
            for (int x = 6; x < 416; x += 99)
            {
                Box(Ink, x, 0, 9, 150);
                Box(Steel, x + 1, 0, 1, 150);
            }
            Box(Ink, 0, 34, 416, 4);
            Box(Shadow, 0, 133, 416, 18);
            Box(Brass, 0, 135, 416, 2);
            Box(0x724a43, 0, 149, 416, 129, 0x382237);
            Box(0x422435, 0, 278, 416, 16, Ink);
            Box(Gold, 0, 277, 416, 5, Brass);
            for (int x = 0; x < 416; x += 23) Box(Brass, x + 9, 286, 7, 4);
            // Inlaid leather writing surface, with a pool of lamplight.
            Quad(Brass, 34, 166, 382, 166, 426, 268, -10, 268);
            Quad(Navy, 36, 168, 380, 168, 422, 266, -6, 266, 255, Shadow);
            Disc(0xffb860, 335, 168, 164, 150, true, .59f);
            Disc(Ink, 335, 163, 44, 160, false, .18f);
            Disc(Brass, 335, 160, 35, 255, false, .18f);
            Disc(Gold, 335, 157, 31, 255, false, .15f);
            Box(Brass, 330, 69, 10, 88);
            Box(Light, 332, 69, 3, 88);
            Disc(Brass, 335, 143, 10);
            Disc(Gold, 332, 140, 6);
            Disc(Gold, 335, 87, 92, 179, true);
            Quad(Light, 285, 88, 385, 88, 427, 178, 243, 178, 67, Gold, 0);
            Disc(Light, 335, 84, 15);
            Line(Gold, 373, 85, 373, 125, 1.5f);
            Disc(Gold, 373, 126, 3);
            Disc(Brass, 335, 39, 7);
            Quad(0x559894, 301, 40, 369, 40, 387, 86, 283, 86, 255, 0x103943);
            for (int i = -2; i <= 2; ++i)
                Line(Gold, 335 + i * 13, 40, 335 + i * 19, 86, 1, 105);
            Box(Gold, 300, 40, 70, 3);
            Box(Gold, 282, 85, 106, 4, Light);
            NightMonitor();
            ShiftReports();
            LooseMemo();
            Place(10, 36, .8f);
            PolicyBook();
            Place();
            Ledger();
        }

        void ShiftReports()
        {
            // Separate clipboards on the lamp stand, one on each side of its stem.
            Box(Shadow, 270, 97, 128, 5);
            for (int x = 269; x <= 338; x += 69)
            {
                bool night = x == 269;
                Box(Ink, x + 2, 96, 57, 68);
                Box(night ? Steel : Brass, x, 93, 57, 68);
                Box(night ? Blue : Light, x + 2, 95, 53, 64, night ? Navy : 0xf1ca94);
                Box(Brass, x + 17, 93, 23, 7, Gold);
                Box(Light, x + 17, 93, 23, 1.5f);
                int rule = night ? Ice : 0x804237;
                Box(rule, x + 8, 130, 41, 1);
                for (int i = 0; i < 3; i++)
                {
                    Box(rule, x + 9, 136 + i * 7, 3, 3);
                    Box(rule, x + 16, 136 + i * 7, i == 2 ? 21 : 30, 2);
                }
            }
            Disc(Light, 295, 115, 10);
            Disc(Blue, 299, 111, 9);
            Spark(307, 113, 4);
            Spark(282, 107, 2);
            Crate(366, 115);
        }

        void LooseMemo()
        {
            // A handwritten slip tucked behind the teal handbook.
            Quad(Ink, 141, 196, 185, 196, 178, 260, 132, 260);
            Quad(0xffefce, 126, 194, 184, 194, 176, 258, 126, 258, 255, 0xf5b479);
            Tri(Brass, 165, 258, 166, 248, 177, 248);
            Box(0xb54b42, 151, 194, 6, 13);
            Tri(0xb54b42, 151, 207, 157, 207, 151, 211);
            for (int i = 0; i < 5; i++)
            {
                int x = 146 - i, y = 216 + 6 * i;
                Line(Blue, x, y, x + 8, y - 2, 1.7f);
                Line(Blue, x + 8, y - 2, x + 10, y, 1.7f);
                Line(Blue, x + 10, y, x + 28 - (i * 5) % 12, y - 2, 1.7f);
            }
            Line(0xb54b42, 141, 244, 160, 242, 2);
        }

        void NightMonitor()
        {
            Disc(0x72d8ff, 140, 118, 145, 115, true, .62f);
            Box(Ink, 125, 149, 31, 20);
            Box(Steel, 126, 154, 3, 15);
            Quad(Blue, 98, 165, 183, 165, 193, 173, 88, 173, 255, Ink);
            Box(Steel, 89, 172, 103, 1);
            Box(Ice, 23, 47, 235, 112, Steel);
            Box(Ink, 25, 49, 231, 108);
            Box(0x214c69, 31, 55, 219, 93, Shadow);
            Disc(0x88ffd7, 243, 152, 1.5f);
            const int cyan = 0x93f2e4;
            Box(cyan, 39, 64, 61, 4);
            Box(0x51839b, 39, 74, 86, 1);
            for (int i = 0; i < 6; ++i)
            {
                int y = 80 + i * 11;
                Box(cyan, 39, y, 9, 3);
                Box(Ice, 53, y, 21, 3);
                Box(0x6aa7bd, 80, y, 44 - (i * 7) % 21, 3);
            }
            Box(0x7b2d3f, 37, 119, 88, 22);
            Tri(0xffbd80, 49, 122, 57, 137, 41, 137);
            Box(Shadow, 48, 127, 2, 5);
            Box(Shadow, 48, 133, 2, 2);
            Box(0xffbd80, 62, 125, 52, 3);
            Box(0xffbd80, 62, 132, 38, 2);
            Quad(Ice, 68, 55, 94, 55, 54, 148, 31, 148, 16);

            // A still frame recovered from the corridor camera. No time code survived.
            Box(0x5c8fa8, 133, 55, 1, 93);
            Box(Ink, 136, 57, 112, 89);
            Place(140, 65, .25f);
            CameraDetail();
            Place();
        }

        void CameraDetail()
        {
            Box(Navy, 0, 0, 416, 294, Shadow);
            Quad(Blue, 0, 0, 386, 0, 191, 82, 84, 82, 255, Steel);
            Box(Ice, 84, 82, 107, 86, Steel);
            Box(Blue, 135, 82, 3, 86);
            for (int i = 0; i < 3; i++)
            {
                Box(0x477896, 13 + i * 28, 28 + i * 23, 10 - i * 2, 196 - i * 32);
                Box(Ice, 73 + i * 29, 17 + i * 25, 119 - i * 38, 4);
            }
            // Uniformed guard rising from the chair, pen left beside the register.
            Box(Ink, 141, 156, 66, 78);
            Box(Blue, 146, 161, 56, 67, Navy);
            Quad(Ink, 75, 125, 121, 106, 161, 137, 159, 221);
            Quad(Ink, 73, 125, 135, 150, 150, 230, 52, 230);
            Quad(Blue, 79, 121, 126, 110, 156, 136, 100, 170, 255, Navy);
            Tri(Ice, 78, 121, 116, 113, 82, 169);
            Tri(Shadow, 80, 137, 88, 134, 81, 169);
            Quad(Shadow, 122, 128, 150, 133, 165, 180, 139, 186);
            Line(Steel, 144, 140, 159, 175, 2);
            Quad(Blue, 139, 181, 158, 175, 181, 195, 161, 202, 255, Shadow);
            Quad(Ice, 162, 196, 179, 191, 193, 202, 168, 204);
            Quad(Ice, 81, 66, 128, 76, 118, 112, 88, 119, 255, Steel);
            Tri(Ice, 83, 77, 75, 94, 95, 96);
            Quad(Ink, 101, 73, 129, 68, 123, 107, 112, 101);
            Quad(Blue, 69, 53, 127, 42, 137, 63, 82, 82, 255, Ink);
            Quad(Ink, 77, 74, 132, 61, 124, 76, 55, 85);
            Line(Ice, 77, 73, 130, 60, 2);
            Disc(Ice, 86, 62, 5);
            Disc(Ink, 88, 87, 2);
            Box(Steel, 0, 205, 416, 58, Blue);
            Box(Ink, 0, 263, 416, 31);
            Quad(Ice, 84, 209, 153, 209, 177, 253, 70, 253);
            for (int i = 0; i < 4; i++) Box(Blue, 92, 216 + i * 9, 52, 2);
            Line(Ink, 174, 217, 206, 231, 5);
            Line(Ice, 174, 216, 206, 230, 1.5f);
            Line(Ice, 168, 237, 233, 175, 1.5f);
            for (int y = 4; y < 294; y += 5) Box(Ice, 0, y, 416, 1, -1, 29);
            Box(Ice, 22, 20, 5, 15);
            Box(Ice, 32, 20, 5, 15);

            // Enlarged document. Only the upper signature line has ink on it.
            Box(Ink, 225, 32, 177, 238);
            Box(Ice, 221, 28, 177, 238);
            Box(Shadow, 224, 31, 171, 232);
            Box(0xd9eaf4, 231, 76, 157, 179, 0xabcedf);
            Box(Steel, 231, 164, 157, 1);
            Box(Blue, 244, 146, 131, 1);
            Box(Blue, 244, 233, 131, 1);
            Line(Navy, 251, 142, 273, 121, 2.5f);
            Line(Navy, 273, 121, 265, 152, 2.5f);
            Line(Navy, 265, 152, 290, 126, 2.5f);
            Line(Navy, 290, 126, 281, 142, 2.5f);
            Line(Navy, 281, 142, 305, 134, 2.5f);
            Line(Navy, 305, 134, 312, 141, 2.5f);
            Line(Navy, 312, 141, 353, 132, 2.5f);
        }

        void PolicyBook()
        {
            // A cloth-bound handbook with a brass key on its cover.
            Quad(Ink, 53, 184, 164, 184, 152, 271, 32, 271);
            Quad(0xb98052, 60, 183, 158, 183, 147, 266, 35, 266, 255, Light);
            Quad(0x337572, 52, 180, 158, 180, 147, 258, 34, 258, 255, 0x12394b);
            Quad(0x163b45, 52, 180, 65, 180, 49, 258, 34, 258);
            Line(Gold, 69, 186, 150, 186, 1.6f);
            Line(Gold, 150, 185, 141, 252, 1.6f);
            Line(Gold, 141, 252, 55, 252, 1.6f);
            Line(Gold, 55, 252, 69, 185, 1.6f);
            Ring(Gold, 94, 213, 10, 3.5f);
            Box(Gold, 102, 211, 20, 4);
            Box(Gold, 112, 214, 3, 5);
            Box(Gold, 118, 214, 4, 7);
            Box(Gold, 75, 233, 49, 2);
            Box(Brass, 84, 239, 29, 1);
            for (int y = 193; y < 250; y += 40)
                Line(Gold, 51 - (y - 193) / 5, y, 61 - (y - 193) / 5, y, 3);
        }

        void Ledger()
        {
            // Open ledger, curved page edges and a ribbon marking the current spread.
            Quad(Ink, 191, 188, 372, 188, 393, 271, 179, 271);
            Quad(0x953f47, 187, 186, 368, 186, 389, 267, 181, 267);
            for (int side = -1; side <= 1; side += 2)
            {
                int edge = 277 + side * 85, foot = 284 + side * 96;
                Quad(Brass, 277, 190, edge, 187, foot, 262, 284, 265);
                Quad(Light, 277, 185, edge, 179, foot, 254, 284, 259, 255, 0xead0a5);
                Quad(Brass, 277, 185, 277 + side * 13, 184, 284 + side * 14, 258, 284, 259,
                    88, Brass, 59);
                Line(0x854747, 277 + side * 12, 194, edge - side * 8, 190, 2);
                Line(Brass, 277 + side * 31, 194, 283 + side * 36, 253);
                for (int i = 0; i < 6; ++i)
                {
                    int y = 204 + i * 9, x = 279 + i;
                    Line(Brass, x + side * 8, y, x + side * (78 + i), y - 4, 1, 128);
                    Line(Blue, x + side * 15, y - 4, x + side * 26, y - 5, 1.8f);
                    Line(Blue, x + side * 39, y - 5, x + side * (70 - (7 * i) % 18), y - 7, 1.6f);
                }
            }
            Line(Brass, 277, 185, 284, 259, 1.5f);
            Quad(0xad3547, 328, 257, 339, 256, 345, 275, 333, 275);
            Tri(0x2c1e2c, 333, 275, 338, 270, 345, 275);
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
                // A smaller view of the sliding roof and the hoist rail.
                Box(Shadow, 163, 32, 90, 15);
                Box(Ice, 166, 34, 84, 12, Blue);
                for (int x = 180; x <= 236; x += 14) Box(Navy, x - 1, 34, 2, 12);
                Box(Shadow, 154, 29, 108, 5);
                Box(Steel, 154, 29, 108, 1);
                Box(Gold, 170, 30, 20, 5, Brass);
                for (int x = 171; x <= 186; x += 5) Line(Ink, x, 35, x + 2, 31, 2);
                Spark(241, 36, 5);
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
                    Box(Steel, 177, 173, 62, 57);
                    Box(Navy, 180, 176, 56, 51);
                    Ring(Gold, 208, 198, 16, 3);
                    Disc(Gold, 208, 198, 5);
                    for (int i = 0; i < 3; i++)
                        Line(Gold, 208, 198, 208 + Mathf.Sin(i * 2.1f) * 16, 198 - Mathf.Cos(i * 2.1f) * 16, 2);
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
                Case(rubyTaken);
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
            Disc(0xd05b40, 331, 107, 5);
            Disc(0xd05b40, 250, 156, 5);
            Stamps();
        }

        void SealDetail()
        {
            Box(Shadow, 0, 0, 416, 294, Blue);
            Box(Ink, 0, 125, 416, 67);
            Box(0x702336, 0, 130, 416, 57);
            Box(0xdc7853, 0, 131, 416, 3);
            Box(0xdc7853, 0, 182, 416, 3);
            Place(-495, -188, 2.4f);
            Stamps();
            Place();
        }

        // A torn ribbon and scattered flakes leave no contour of the lost impression.
        void Stamps()
        {
            Quad(0x682033, 286, 143, 334, 144, 329, 156, 286, 157);
            Quad(0xb84b37, 297, 137, 316, 132, 307, 149, 289, 150);
            Quad(0x812933, 288, 146, 308, 141, 303, 151, 289, 157);
            Line(0xff9e71, 292, 155, 303, 151, 1.7f);
            Line(0xff9e71, 303, 151, 307, 146, 1.7f);
            Quad(0xb44732, 316, 144, 321, 138, 337, 147, 333, 155);
            Line(0xff9e71, 316, 144, 330, 149, 1.7f);
            Quad(0xb44732, 301, 175, 306, 170, 311, 173, 310, 176);
            Quad(0x963037, 306, 174, 312, 172, 315, 176, 311, 179);
            Line(0xff9e71, 302, 174, 306, 170, 1.7f);
            Line(0xff9e71, 306, 170, 309, 172, 1.7f);
            Disc(0xea8051, 313, 157, 2);
            Disc(0xcd5439, 327, 168, 3);
            Disc(0xea8051, 313, 188, 1.7f);
            Disc(0xcd5439, 294, 170, 2.4f);
            Wax(306, 115, 3, -101);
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
            if (unlocked && !rubyTaken)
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
            // The raised cover retracts into the vault ceiling. Crop it here so
            // the small case can't protrude through the surrounding steel frame.
            int y = lifted ? 0 : 62, backTop = lifted ? 0 : 42, rim = lifted ? 62 : 194;
            Box(0x9bdaff, 97, y, 222, rim - y, -1, 29);
            Box(0x9bdaff, 97, y, 26, rim - y, -1, 37);
            Box(0x9bdaff, 293, y, 26, rim - y, -1, 37);
            Box(Ice, 97, rim - 2, 222, 2);
            for (int i = 0; i < 2; i++)
            {
                int front = 97 + i * 222, back = 123 + i * 170;
                if (!lifted) Line(Ice, front, y, back, backTop, 2);
                Box(Ice, front - 1, y, 2, rim - y);
                Box(Ice, back - 1, backTop, 2, rim - 26 - backTop, -1, 130);
                Line(Ice, front, rim, back, rim - 26, 1);
            }
            Spark(318, rim - 46, 9);
            if (lifted)
            {
                Tri(Ice, 110, 0, 129, 0, 110, 29, 62);
                Quad(Ice, 249, 60, 289, 0, 299, 0, 259, 60, 52);
                return;
            }
            Quad(Ice, 123, backTop, 293, backTop, 319, y, 97, y, 93);
            Box(Ice, 97, y, 222, 2);
            Box(Ice, 122, backTop, 172, 2);
            Quad(Ice, 148, y, 176, y, 110, y + 99, 110, y + 57, 62);
            Quad(Ice, 249, y + 130, 312, y + 35, 312, y + 50, 259, y + 130, 52);
            Spark(98, y, 15);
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
            // Two worn tracks on the sill left by the cargo sled.
            for (int x = 60; x <= 172; x += 112)
            {
                Quad(Blue, x, 251, x + 18, 251, x + 8, 294, x - 13, 294, 255, Navy);
                Line(Ice, x, 251, x - 9, 282, 2, 160);
                Line(Brass, x + 12, 251, x + 4, 287, 3);
                Line(Steel, x + 5, 256, x - 4, 294, 1.5f);
            }
            if (!unlocked)
            {
                Quad(Ice, 245, 32, 264, 32, 115, 251, 96, 251, 50);
                Box(Navy, 56, 77, 304, 9); Box(Steel, 56, 77, 304, 2);
                Box(Navy, 25, 158, 366, 11); Box(Steel, 25, 158, 366, 3);
                Box(Shadow, 200, 33, 16, 218);
                Box(Brass, 207, 33, 2, 218);
                Padlock(208, 163);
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
                Climb();
            }
            CargoHoist();
            if (!unlocked) MotorPlate();
        }

        void Climb()
        {
            // A high grip and a boot braced against the rope, silhouetted by the moon.
            Quad(Ink, 184, 158, 204, 166, 180, 191, 164, 185);
            Quad(Ink, 164, 181, 180, 186, 184, 212, 173, 214);
            Quad(Ink, 173, 207, 184, 207, 188, 217, 159, 218);
            Line(Ice, 162, 217, 174, 211, 1.6f);
            Quad(Ink, 192, 162, 234, 153, 237, 168, 197, 181);
            Quad(Ink, 222, 159, 237, 154, 227, 200, 217, 201);
            Tri(Navy, 234, 157, 225, 190, 224, 163);
            Quad(Ink, 217, 195, 226, 195, 242, 207, 216, 204);
            Line(Gold, 232, 159, 225, 188, 1.2f);

            Quad(Ink, 159, 77, 167, 74, 179, 108, 167, 112);
            Quad(Ink, 167, 110, 176, 103, 205, 122, 195, 134);
            Quad(Ink, 155, 67, 166, 61, 171, 74, 157, 80);
            Line(Ice, 155, 67, 164, 62, 2);
            Line(Gold, 160, 81, 170, 77, 3);
            // The lining and scarf stream behind the thief.
            Quad(0xb92445, 142, 147, 202, 121, 187, 159, 115, 192);
            Quad(Ink, 136, 141, 202, 118, 183, 151, 107, 164);
            Tri(Blue, 136, 141, 189, 123, 116, 158);
            Tri(Ink, 122, 180, 158, 144, 198, 134);
            Line(Ice, 136, 141, 184, 124, 1.5f);
            Quad(Ink, 189, 121, 218, 121, 205, 172, 181, 168);
            Tri(Navy, 188, 142, 210, 131, 193, 161);
            Tri(Light, 204, 126, 217, 123, 208, 146);
            Place(151, 16, .4f);
            TopHat();
            Place();
            Quad(0xb22345, 133, 119, 169, 129, 160, 135, 121, 118);
            Quad(0xe33955, 158, 127, 203, 119, 210, 125, 160, 135);
            Spark(201, 123, 5, Gold);

            Quad(Ink, 208, 126, 219, 123, 243, 140, 237, 151);
            Quad(Ink, 234, 143, 259, 117, 267, 125, 239, 151);
            Quad(Ink, 257, 120, 260, 107, 279, 116, 265, 127);
            Line(Ice, 237, 140, 254, 122, 1.6f);
            Line(Gold, 253, 123, 262, 131, 3);
            Ruby(275, 104, 17);
        }

        void CargoHoist()
        {
            Box(0x0b162a, 0, 12, 416, 21);
            Box(0x88a4bf, 0, 14, 416, 2);
            Box(0x88a4bf, 0, 30, 416, 2);
            Box(Blue, 0, 19, 416, 6);
            for (int x = 12; x < 416; x += 24) Disc(0x7992ac, x, 22, 2);

            // Slide the trolley clear of the opening when the skylight releases.
            Place(unlocked ? -24 : 0);
            Box(Ink, 47, 16, 116, 33);
            Box(Brass, 52, 19, 106, 25, 0xdfb06a);
            Box(0xffdf93, 52, 18, 106, 4);
            for (int x = 54; x <= 150; x += 16)
                Quad(Navy, x, 42, x + 7, 26, x + 14, 26, x + 7, 42);
            Box(Ink, 75, 45, 60, 12);
            Box(Steel, 76, 46, 58, 6);
            for (int side = -1; side <= 1; side += 2)
            {
                Line(Ink, 105 + 22 * side, 50, 105 + 12 * side, 120, 6);
                Line(Ice, 105 + 22 * side, 50, 105 + 12 * side, 120, 2);
            }
            Box(Ink, 66, 54, 80, 20);
            Motor(84, 64, 21, Gold);
            Motor(128, 64, 17, Ice);
            Hook(Ink, 12);
            Hook(Gold, 7);
            Tri(Light, 91, 184, 92, 169, 98, 181);
            Box(Shadow, 81, 108, 48, 25);
            Quad(Shadow, 81, 133, 129, 133, 116, 152, 94, 152);
            Box(Gold, 85, 112, 40, 19, 0xdfb06a);
            Quad(0xdfb06a, 85, 131, 125, 131, 114, 148, 96, 148, 255, Brass);
            Disc(Shadow, 105, 127, 13);
            Disc(Steel, 105, 127, 8);
            Disc(Ice, 105, 127, 3);
            Place();
        }

        void Hook(int color, float weight)
        {
            Line(color, 105, 143, 105, 154, weight);
            Line(color, 105, 154, 107, 160, weight);
            Disc(color, 105, 154, weight / 2);
            Disc(color, 107, 160, weight / 2);
            float x = 107, y = 160;
            for (int degrees = -60; degrees <= 200; degrees += 10)
            {
                float angle = degrees * Mathf.Deg2Rad;
                float u = 106 + 15 * Mathf.Cos(angle), v = 180 + 15 * Mathf.Sin(angle);
                Line(color, x, y, u, v, weight);
                Disc(color, u, v, weight / 2);
                x = u;
                y = v;
            }
        }

        void Motor(float x, float y, float radius, int trim)
        {
            Disc(Ink, x, y, radius);
            Ring(trim, x, y, radius * .9f, radius * .1f);
            Disc(Blue, x, y, radius * .68f);
            for (int i = 0; i < 8; i++)
            {
                float angle = Mathf.PI * i / 4;
                float u = radius * Mathf.Sin(angle), v = radius * Mathf.Cos(angle);
                Line(trim, x + .38f * u, y + .38f * v, x + .63f * u, y + .63f * v, radius * .11f);
            }
            Disc(trim, x, y, radius * .25f);
            Disc(Ink, x, y, radius * .12f);
        }

        void MotorPlate()
        {
            // Keep the outer silhouette aligned to the full inspection area.
            Box(Shadow, 343, 111, 24, 183);
            Box(Steel, 344, 111, 3, 183);
            Box(Ink, 239, 146, 157, 125);
            Box(Gold, 243, 150, 149, 117, Brass);
            Box(0x162842, 246, 153, 143, 111);
            Box(Brass, 256, 185, 123, 1);
            for (int i = 0; i < 2; i++)
            {
                int y = 207 + 33 * i;
                Box(Ice, 259, y - 5, 59, 4);
                Box(Steel, 259, y + 4, 39, 2);
                Motor(338, y, 13, Gold);
                if (i == 1) Motor(366, y, 11, Ice);
                else Ring(Blue, 366, y, 10, 2);
            }
        }

        void MotorPlateDetail()
        {
            Box(0x091627, 0, 0, 416, 294);
            Box(0xd2a66a, 7, 7, 402, 280);
            Box(0x122540, 10, 10, 396, 274);
            Box(0x927550, 17, 17, 382, 260);
            Box(0x122540, 18, 18, 380, 258);
            for (int x = 24; x <= 392; x += 368)
            {
                Disc(0xeed097, x, 24, 3);
                Disc(0xeed097, x, 270, 3);
            }
            Line(Brass, 47, 69, 369, 69, 1.5f);
            Line(Blue, 40, 179, 376, 179, 1);
            Line(Blue, 232, 86, 232, 251, 1);
            Motor(273, 139, 28, Gold);
            Ring(Blue, 348, 139, 22, 2);
            Line(Steel, 339, 139, 357, 139, 2);
            Motor(273, 221, 28, Gold);
            Motor(348, 221, 24, Ice);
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
