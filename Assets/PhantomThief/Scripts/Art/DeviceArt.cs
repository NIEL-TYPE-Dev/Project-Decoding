using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PhantomThief
{
    // Original, texture-free illustrations. All coordinates are measured from the
    // top left of the poster (560x620), badge (100x100) or puzzle (416x294).
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DeviceArt : MaskableGraphic
    {
        const int Ink = 0x080f21, Shadow = 0x101d33, Navy = 0x203452;
        const int Blue = 0x344e73, Steel = 0x6784a5, Ice = 0xb5d6ed;
        const int Brass = 0xaf8353, Gold = 0xf0cc88, Light = 0xfff1c8;

        int stage;
        bool unlocked, rubyTaken;
        Coroutine release;
        float clampSlide = 1;
        VertexHelper mesh;
        float left, top, sx, sy;
        float dx, dy, scaleX, scaleY;

        public void Show(int stage, bool open, bool rubyTaken = false)
        {
            raycastTarget = false;
            if (this.stage == stage && unlocked == open && this.rubyTaken == rubyTaken) return;
            bool opening = this.stage == 4 && stage == 4 && !unlocked && open && !rubyTaken;
            ResetClamp();
            this.stage = stage;
            unlocked = open;
            this.rubyTaken = rubyTaken;
            if (opening && isActiveAndEnabled && Application.isPlaying)
                release = StartCoroutine(ReleaseClamp());
            SetVerticesDirty();
        }

        IEnumerator ReleaseClamp()
        {
            const float duration = .28f;
            clampSlide = 0;
            for (float elapsed = 0; elapsed < duration;)
            {
                yield return null;
                elapsed += Time.unscaledDeltaTime;
                clampSlide = Mathf.SmoothStep(0, 1, elapsed / duration);
                SetVerticesDirty();
            }
            release = null;
        }

        void ResetClamp()
        {
            if (release != null) StopCoroutine(release);
            release = null;
            clampSlide = 1;
        }

        protected override void OnDisable()
        {
            ResetClamp();
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            mesh = vertices;
            mesh.Clear();
            var area = rectTransform.rect;
            bool poster = stage == 0 || stage == 6;
            left = area.xMin;
            top = area.yMax;
            sx = area.width / (poster ? 560 : stage == 12 ? 100 : 416);
            sy = area.height / (poster ? 620 : stage == 12 ? 100 : 294);
            Place();
            switch (stage)
            {
                case 0: case 6: Poster(stage == 6); break;
                case 1: Entrance(); break;
                case 2: if (unlocked) VaultMap(); else Gallery(); break;
                case 3: Vault(); break;
                case 4: DisplayCase(); break;
                case 5: CeilingHatch(); break;
                case 7: Gallery(); break;
                case 8: BoothDetail(); break;
                case 9: SealDetail(); break;
                case 11: PracticeLock(); break;
                case 12: RubyInHand(); break;
                case 13: CartDetail(); break;
                case 14: RubyDetail(); break;
                case 15: Appraisals(); break;
                case 16: SensorDetail(); break;
                case 17: PlaqueDetail(); break;
                case 18: RailDetail(); break;
                case 19: WantedPortrait(); break;
            }
            mesh = null;
        }

        // Local coordinate system for reusing a motif at a different size.
        void Place(float x = 0, float y = 0, float zoom = 1, float heightRatio = 1)
        {
            dx = x;
            dy = y;
            scaleX = zoom;
            scaleY = zoom * heightRatio;
        }

        void Point(float x, float y, int rgb, byte alpha = 255)
        {
            var pos = new Vector3(left + (x * scaleX + dx) * sx, top - (y * scaleY + dy) * sy, 0);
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
            Facade(true);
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
            Facade(true);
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

        void Entrance()
        {
            Sky(416, 218, 333, 51, 27);
            City(416, 223, 0x283f64, 19, 100, 2);
            Box(Navy, 0, 215, 416, 79, Ink);
            Facade(false);
            GateFixtures();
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
            Box(0x82304a, 264, 201, 15, 26, 0x491c36);
            Box(Gold, 267, 201, 1, 26);
            Spark(273, 213, 5, Gold);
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

            // Leather-bound seal register, independent of the two glass cabinets.
            Box(Ink, 188, 137, 44, 76);
            Box(Light, 188, 139, 42, 71, Gold);
            Box(0x97354a, 186, 134, 42, 72, 0x491c36);
            Box(Gold, 192, 134, 1, 72);
            for (int y = 141; y <= 197; y += 56) Box(Gold, 186, y, 6, 3);
            Box(Brass, 197, 143, 26, 2);
            Disc(Gold, 210, 158, 6);
            Box(Gold, 207, 161, 6, 8);
            Box(Gold, 201, 168, 18, 4);
            Box(Light, 199, 174, 22, 2);
            Box(Brass, 197, 191, 26, 2);
            Box(0xd63849, 214, 206, 6, 11);

            Box(0x724a43, 0, 250, 416, 23, 0x382237);
            Box(Gold, 0, 271, 416, 5, Brass);
            Box(Ink, 0, 276, 416, 18);
            Box(Blue, 0, 282, 416, 1);
            Box(Brass, 124, 285, 168, 1);
            Box(Ink, 195, 281, 26, 10);
            Spark(208, 285, 6, Gold);
        }

        void Gallery()
        {
            Sky(416, 105, 253, 44, 26);
            City(416, 104, 0x263d60, 22, 42, 3);
            Box(Shadow, 0, 90, 416, 204, Ink);
            Box(Navy, 0, 203, 416, 91, Ink);
            for (int i = -5; i <= 5; ++i)
                Line(Blue, 208 + i * 39, 201, 208 + i * 69, 294, 1);
            Box(Blue, 0, 239, 416, 1);
            Box(Blue, 0, 285, 416, 1);
            for (int x = 22; x <= 394; x += 62)
            {
                Box(Shadow, x - 4, 0, 8, 94);
                Box(Steel, x - 3, 0, 1, 94);
                Box(Brass, x - 7, 78, 14, 12, Gold);
            }
            Box(Shadow, 0, 18, 416, 5);
            Box(Brass, 0, 22, 416, 1);
            Box(Blue, 0, 88, 416, 8);
            Box(Gold, 0, 90, 416, 2);
            // Only the six fixed plinths and their nameplates remain.
            for (int x = 53; x < 394; x += 62)
            {
                Box(Blue, x - 29, 102, 58, 60, Navy);
                Quad(Steel, x - 23, 93, x + 23, 93, x + 30, 108, x - 30, 108, 255, Blue);
                Disc(Ice, x, 101, 21, 154, false, .2f);
                Box(Ice, x - 30, 108, 60, 2);
                Box(Brass, x - 24, 121, 48, 25, Gold);
                Box(Shadow, x - 22, 123, 44, 21);
                Box(Gold, x - 15, 129, 30, 3);
                Box(Brass, x - 11, 136, 22, 2);
                Box(Brass, x - 29, 157, 58, 3);
            }
            Quad(Ice, 221, 28, 284, 28, 208, 294, -40, 294, 42, Ice, 0);
            Track(185, .5f);
            // Foreshorten the parked cart so all three slots and both wheels fit.
            Place(201, 199, .5f, .65f);
            Cart();
            Place();
        }

        void PlaqueDetail()
        {
            Box(Shadow, 0, 0, 416, 294, Blue);
            Box(Ink, 0, 214, 416, 80);
            Disc(Ice, 208, 0, 198, 115, true);
            for (int x = 43; x < 403; x += 66)
            {
                Quad(Steel, x - 24, 54, x + 24, 54, x + 32, 93, x - 32, 93, 255, Blue);
                Disc(Ice, x, 75, 23, 160, false, .46f);
                Box(Ice, x - 32, 92, 64, 3);
                Box(Shadow, x - 31, 95, 62, 137, Navy);
                Box(Gold, x - 32, 104, 64, 107, Brass);
                Box(Shadow, x - 30, 106, 60, 103);
                Box(Brass, x - 20, 151, 40, 1);
                Spark(x, 199, 4, Gold);
                Box(Brass, x - 31, 226, 62, 3);
            }
        }

        void Track(float y, float size)
        {
            // One continuous line with a steel stop at left and an open coupling at right.
            Box(Ink, 18, y - 34 * size, 380, 68 * size);
            Box(Steel, 22, y - 29 * size, 372, 58 * size, Navy);
            Box(Shadow, 25, y - 20 * size, 366, 40 * size);
            Box(Ice, 38, y - 6 * size, 354, 13 * size, Steel);
            for (int x = 62; x < 356; x += 27)
            {
                Disc(Blue, x, y - 13 * size, 3 * size);
                Disc(Blue, x, y + 13 * size, 3 * size);
            }
            Box(Ink, 27, y - 40 * size, 31, 80 * size);
            Box(Gold, 30, y - 37 * size, 25, 74 * size, Brass);
            for (int i = -1; i <= 1; i++) Disc(Shadow, 43, y + i * 24 * size, 5 * size);
            for (int s = -1; s <= 1; s += 2)
            {
                float edge = y + s * 18 * size;
                Box(Brass, 360, edge - 10 * size, 38, 20 * size, Gold);
                Disc(Navy, 371, edge, 5 * size);
            }
        }

        void RailDetail()
        {
            Box(Shadow, 0, 0, 416, 294, Blue);
            for (int x = 11; x < 416; x += 43)
            {
                Box(Navy, x, 0, 2, 294);
                Box(Ice, x + 2, 0, 1, 294, -1, 48);
            }
            Box(Ink, 0, 179, 416, 115, Navy);
            Track(154, 1);
            Line(Gold, 43, 95, 43, 110, 2);
            Line(Gold, 372, 95, 372, 121, 2);
            Disc(Gold, 43, 111, 3);
            Disc(Gold, 372, 121, 3);
        }

        void CartDetail()
        {
            Box(Navy, 0, 0, 416, 294, Ink);
            Disc(Ice, 208, 70, 220, 87, true, .8f);
            Box(Shadow, 0, 247, 416, 47);
            Disc(Ink, 208, 258, 203, 215, false, .09f);
            Cart();
        }

        void Cart()
        {
            for (int x = 66; x <= 350; x += 284)
            {
                Disc(Ink, x, 244, 22);
                Ring(Steel, x, 244, 17, 4);
                Disc(Gold, x, 244, 6);
            }
            Quad(Steel, 46, 72, 368, 72, 394, 125, 22, 125, 255, Blue);
            Box(Ice, 46, 71, 322, 3);
            Box(Shadow, 22, 123, 372, 118, Navy);
            Box(Gold, 22, 123, 372, 5, Brass);
            // Three recesses. The near end accepts a case and the far end has a stop.
            for (int x = 95; x <= 320; x += 112)
            {
                Quad(Ice, x - 43, 79, x + 43, 79, x + 48, 115, x - 48, 115);
                Quad(Ink, x - 41, 81, x + 41, 81, x + 45, 113, x - 45, 113);
                Quad(Navy, x - 38, 89, x + 38, 89, x + 40, 110, x - 40, 110);
            }
            Quad(Navy, 365, 31, 394, 67, 394, 123, 365, 72);
            Line(Gold, 365, 31, 394, 67, 5);
            Line(Brass, 394, 67, 394, 123, 5);
            for (int x = 32; x <= 214; x += 182)
            {
                Box(Gold, x, 135, 170, 95, Brass);
                Box(Navy, x + 3, 138, 164, 89, Shadow);
                Box(Brass, x + 14, 186, 142, 1);
                for (int i = 0; i < 3; ++i)
                    Box(Steel, x + 22, 194 + i * 9, i == 2 ? 79 : 126, 3);
            }
        }

        void VaultMap()
        {
            Box(Ink, 0, 0, 416, 294, Navy);
            Box(Brass, 16, 16, 384, 262, Gold);
            Box(0x1d415a, 19, 19, 378, 256, 0x10233a);
            for (int x = 32; x < 394; x += 16) Box(Ice, x, 20, 1, 254, -1, 25);
            for (int y = 32; y < 274; y += 16) Box(Ice, 20, y, 376, 1, -1, 25);
            // Floor plan with the seventh safe marked in the lower row.
            for (int i = 0; i < 8; ++i)
            {
                int x = 53 + i % 4 * 80, y = i < 4 ? 56 : 152;
                bool found = i == 6;
                int line = found ? Gold : Ice;
                Box(line, x, y, 70, 54);
                Box(found ? 0x72283d : Navy, x + 2, y + 2, 66, 50);
                int door = y + (i < 4 ? 52 : 0);
                Box(Navy, x + 22, door, 26, 2);
                Line(line, x + 22, door, x + 35, door + (i < 4 ? -11 : 11), 1.5f);
                Ring(line, x + 35, y + 27, 11, 1.4f);
                if (found)
                {
                    Disc(Gold, x + 35, y + 27, 34, 135, true);
                    Spark(x + 35, y + 27, 18);
                }
                else Disc(Steel, x + 35, y + 27, 3);
            }
            for (int x = 39; x < 246; x += 14) Box(Gold, x, 130, 7, 2);
            for (int y = 130; y < 168; y += 12) Box(Gold, 247, y, 2, 6);
            Box(Brass, 44, 220, 328, 1);
            Box(Shadow, 44, 222, 328, 38);
        }

        void Facade(bool poster)
        {
            const int stone = Blue, trim = Steel, edge = Ice;
            Quad(0x7aa2bd, 159, 49, 257, 49, 296, 93, 120, 93, 255, 0x293f61);
            Box(Ice, 158, 47, 100, 3);
            for (int i = -2; i <= 2; ++i)
                Line(Navy, 208 + 23 * i, 49, 208 + 43 * i, 93, 3);
            Box(Blue, 146, 60, 124, 2);
            Box(Shadow, 182, 32, 52, 15);
            Box(Steel, 185, 34, 46, 12, Navy);
            Box(Ice, 178, 30, 60, 3);
            Box(Gold, 203, 37, 10, 3);
            Spark(234, 34, 5);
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
                // Moonlit stands seen through the open entrance.
                Quad(Ice, 201, 166, 215, 166, 245, 241, 171, 241, 105, Ice, 8);
                Box(Blue, 176, 213, 64, 19, Navy);
                Box(Steel, 176, 211, 64, 4);
                for (int x = 179; x < 238; x += 10)
                    Box(Gold, x, 219, 7, 4);
                Box(Brass, 176, 229, 64, 2);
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
                    Box(Navy, x + 2, 169, 46, 99, Shadow);
                    Box(poster ? Gold : trim, x + 8, 175, 34, 48, poster ? Brass : stone);
                    Box(trim, x + 8, 230, 34, 30, stone);
                }
                if (!poster) Padlock(208, 218);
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
                Place(108, 55, .65f);
                Case(rubyTaken, rubyTaken);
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
            // Brass instructions on the left remain separate from the broken wax.
            Box(Ink, 33, 103, 98, 100);
            Box(Gold, 36, 106, 92, 94, Brass);
            Box(Navy, 39, 109, 86, 88, Shadow);
            Box(Gold, 58, 118, 48, 4);
            Box(Brass, 46, 129, 72, 1);
            for (int y = 137; y <= 179; y += 14)
            {
                Box(Gold, 47, y, 7, 7);
                Box(Ice, 59, y, 55, 2);
                Box(Steel, 59, y + 5, y == 179 ? 27 : 40, 2);
            }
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

        // The same cut is used on the stand, through the loupe and after the theft.
        void Ruby(float x, float y, float r, bool glow = true)
        {
            if (glow) Disc(0xff3b50, x, y, r * 1.95f, 150, true);
            float l = x - r, h = x + r, t = y - .78f * r, b = y + .78f * r;
            float a = x - .55f * r, c = x + .55f * r, u = y - .34f * r, v = y + .34f * r;
            Quad(0xff697c, a, t, c, t, h, u, l, u);
            Quad(0xec123f, l, u, h, u, h, v, l, v, 255, 0xcb0739);
            Quad(0xa30532, l, v, h, v, c, b, a, b);
            Tri(0xffbdbe, l, u, a, t, a, u);
            Tri(0xff3857, a, t, c, t, x, u);
            Tri(0xd70633, c, t, h, u, c, u);
            Tri(0xff4c68, l, u, a, u, l, v);
            Tri(0x83092c, h, u, c, v, h, v);
            Tri(0xff3f5b, l, v, a, v, a, b);
            Tri(0x760d31, x, v, c, b, a, b);
            Tri(0xe41744, c, v, h, v, c, b);
            Box(0xff3754, a, y - .56f * r, c - a, 1.12f * r, 0xde0b40);
            Line(0xffcad2, a, t, c, t, 1.6f);
            Line(0xffeff1, l, u, a, t, 1.6f);
            Line(0xff8593, a, t, a, b, 1.4f);
            Line(0xff8593, c, t, c, b, 1.4f);
            Spark(a, t, r * .25f, 0xffffff);
            Spark(h, u, r * .18f);
        }

        void RubyInHand()
        {
            const int glove = 0xfff9eb;
            Ruby(49, 35, 32, false);
            // Upturned fingers and palm, with the thumb over the lower facet.
            Line(Ice, 63, 65, 83, 46, 10);
            Disc(Ice, 83, 46, 5);
            Line(glove, 64, 70, 91, 52, 11);
            Disc(glove, 91, 52, 5.5f);
            Quad(glove, 24, 64, 63, 59, 76, 69, 41, 85, 255, Ice);
            Tri(Ice, 41, 85, 76, 69, 69, 75);
            Line(Steel, 40, 60, 61, 64, 12);
            Disc(Steel, 61, 64, 6);
            Line(glove, 37, 56, 61, 61, 12);
            Disc(glove, 61, 61, 6);
            Tri(glove, 22, 65, 38, 50, 43, 65);
            Quad(Blue, 21, 58, 46, 83, 29, 99, 4, 76, 255, Shadow);
            Line(Gold, 21, 58, 46, 83, 5);
            Disc(Gold, 24, 80, 4);
        }

        void MountedRuby(float x, float y, float r, bool released)
        {
            Ruby(x, y, r);
            for (int s = -1; s <= 1; s += 2)
            {
                float cx = x + s * r * .28f;
                Disc(Light, cx, y - .27f * r, r * .137f);
                // Never draw the hidden inclusion while the clamp is engaged.
                if (s > 0 && !released) continue;
                Box(Light, cx - .19f * r, y + .19f * r, .38f * r, .16f * r);
            }
            Clamp(x + r * (.04f + (released ? clampSlide : 0)), y + r * .04f, r);
        }

        void Clamp(float x, float y, float r)
        {
            Box(Ink, x, y, 1.27f * r, .68f * r);
            Box(Steel, x + .035f * r, y + .035f * r, 1.235f * r, .61f * r, Shadow);
            Box(Ice, x + .035f * r, y + .035f * r, 1.235f * r, .05f * r);
            for (int i = 0; i < 4; ++i)
            {
                float u = x + r * (.12f + .12f * i);
                Line(Navy, u, y + .55f * r, u + .16f * r, y + .16f * r, .055f * r);
                Line(Ice, u + .04f * r, y + .55f * r, u + .2f * r, y + .16f * r, .018f * r);
            }
            Box(Gold, x + .84f * r, y, .09f * r, .68f * r, Brass);
        }

        void RubyDetail()
        {
            Box(Ink, 0, 0, 416, 294, Navy);
            Disc(Ice, 201, 142, 211, 125, true);
            Ring(Steel, 201, 142, 171, 2);
            Ring(Brass, 201, 142, 176, 1);
            MountedRuby(201, 146, 149, false);
        }

        void DisplayCase()
        {
            Box(Ink, 0, 0, 416, 294, Navy);
            for (int x = 15; x < 416; x += 22) Box(Blue, x, 0, 2, 294);
            Box(Shadow, 0, 245, 416, 49, Ink);
            Disc(Ice, 151, 118, 160, 70, true);
            Case(unlocked, rubyTaken);
            if (unlocked) return;

            // The common index is clipped to a folder beside the glass, not to a report.
            Box(Ink, 274, 143, 124, 123);
            Box(0xa84749, 272, 135, 72, 20);
            Box(Light, 276, 141, 115, 112, Gold);
            Box(0x9a3549, 271, 149, 123, 113, 0x581f38);
            Box(Brass, 281, 149, 2, 113);
            Box(Gold, 297, 165, 75, 60, Brass);
            Box(Shadow, 300, 168, 69, 54);
            Ring(Gold, 335, 191, 14, 1.6f);
            Spark(335, 191, 10);
            Box(Gold, 316, 212, 39, 2);
            Box(Brass, 271, 237, 123, 9, Gold);
            Disc(Ink, 334, 241, 9);
            Disc(Gold, 334, 241, 6);
        }

        void Case(bool lifted, bool empty)
        {
            Quad(Ice, 119, 0, 183, 0, 278, 222, 24, 222, 94, Ice, 13);
            Box(Ink, 41, 221, 220, 48);
            Box(Blue, 49, 225, 204, 39, Navy);
            Box(Brass, 99, 231, 104, 27);
            Box(Shadow, 101, 233, 100, 23);
            Spark(151, 244, 10, Gold);
            Quad(Steel, 59, 195, 243, 195, 263, 219, 39, 219, 255, Blue);
            Box(Gold, 39, 219, 224, 7, Brass);
            Disc(Ink, 151, 204, 73, 255, false, .21f);
            Box(Brass, 85, 194, 132, 10);
            Disc(Gold, 151, 194, 66, 255, false, .21f);
            Disc(empty ? Light : Shadow, 151, 194, 61, 255, false, .2f);
            if (!empty) MountedRuby(151, 134, 66, lifted);
            int topEdge = lifted ? 0 : 52, rim = lifted ? 52 : 219;
            Box(Ice, 42, topEdge, 218, rim - topEdge, -1, 19);
            Box(Ice, 42, rim - 2, 218, 2);
            for (int s = -1; s <= 1; s += 2)
            {
                int front = 151 + 109 * s, back = 151 + 88 * s;
                Box(Ice, front - 1, topEdge, 2, rim - topEdge);
                Line(Ice, front, rim, back, rim - 24, 1);
                Quad(Ice, back, topEdge, front, topEdge, front, rim, back, rim - 24, 42);
            }
            if (lifted) return;
            Quad(Ice, 63, 35, 239, 35, 260, 52, 42, 52, 93);
            Box(Ice, 42, 52, 218, 2);
            Box(Ice, 63, 35, 176, 2);
            Quad(Ice, 89, 52, 113, 52, 49, 163, 49, 121, 62);
            Spark(249, 53, 11);
        }

        void Appraisals()
        {
            Box(Ink, 0, 0, 416, 294, Navy);
            Box(0x63233c, 21, 10, 374, 273, 0x36152c);
            Box(Brass, 26, 15, 364, 263);
            Box(0x83334a, 28, 17, 360, 259);
            Box(Light, 43, 28, 330, 62, 0xe3c894);
            for (int y = 44; y <= 72; y += 14)
            {
                Box(Brass, 61, y, 5, 5);
                Box(0x854646, 72, y, 24, 4);
            }
            for (int x = 43; x <= 218; x += 175)
            {
                Box(Shadow, x + 2, 107, 155, 162);
                Box(Light, x, 104, 155, 162, 0xe3c894);
                Box(Brass, x + 12, 155, 131, 1);
                Box(Brass, x + 53, 99, 49, 10, Gold);
                Ring(Brass, x + 77, 202, 32, 1.5f);
                Ring(Brass, x + 77, 202, 28, 1);
                Quad(0x81445b, x + 77, 180, x + 96, 202, x + 77, 224, x + 58, 202);
                Tri(0xc66268, x + 77, 180, x + 77, 224, x + 58, 202);
                Box(Brass, x + 33, 245, 89, 2);
                Box(Brass, x + 49, 251, 57, 1);
            }
        }

        void SensorDetail()
        {
            Box(Shadow, 0, 0, 416, 294, Navy);
            for (int x = 8; x < 416; x += 16) Box(Ice, x, 0, 1, 294, -1, 22);
            for (int y = 3; y < 294; y += 16) Box(Ice, 0, y, 416, 1, -1, 22);
            // Generic mounting diagram. The translucent sample has no inclusions.
            Box(Blue, 27, 51, 189, 191, Shadow);
            Box(Brass, 22, 233, 202, 15, Gold);
            Box(Ice, 28, 51, 188, 3);
            Box(Ice, 28, 52, 3, 181);
            Box(Ice, 213, 52, 3, 181);
            Quad(Steel, 68, 88, 157, 88, 199, 130, 47, 130);
            Box(Steel, 47, 130, 152, 41);
            Quad(Steel, 47, 171, 199, 171, 157, 207, 68, 207);
            Box(Blue, 78, 103, 89, 89);
            Clamp(128, 152, 67);
            Line(Gold, 199, 160, 233, 104, 2);
            Line(Gold, 233, 104, 251, 104, 2);
            Box(0x72efe2, 128, 152, 41, 40, -1, 82);
            for (int i = 0; i < 5; i++)
            {
                int offset = i * 8;
                Box(0xaffff1, 128 + offset, 152, 5, 2);
                Box(0xaffff1, 128 + offset, 191, 5, 2);
                Box(0xaffff1, 128, 152 + offset, 2, 5);
                Box(0xaffff1, 168, 152 + offset, 2, 5);
            }
            Line(0xaffff1, 169, 192, 199, 217, 2);
            Line(0xaffff1, 199, 217, 266, 217, 2);
        }

        void CeilingHatch()
        {
            if (unlocked) Sky(416, 294, 205, 100, 50);
            else Box(Ink, 0, 0, 416, 294, Blue);

            // The storage ceiling frames a single roof access door seen from below.
            Box(Navy, 0, 0, 416, 42, Shadow);
            Box(Shadow, 0, 212, 416, 82, Ink);
            Box(Blue, 0, 42, 65, 170, Shadow);
            Box(Blue, 351, 42, 65, 170, Shadow);
            for (int s = -1; s <= 1; s += 2)
            {
                Line(Ink, 208 + s * 145, 42, 208 + s * 208, 0, 7);
                Line(Ink, 208 + s * 145, 209, 208 + s * 202, 294, 10);
                Line(Steel, 208 + s * 154, 209, 208 + s * 210, 294, 2);
                Box(Navy, 208 + s * 182 - 8, 0, 16, 211);
                Box(Steel, 208 + s * 182 - 6, 0, 2, 211);
                Box(Shadow, 208 + s * 182 - 12, 106, 24, 26);
                Box(Brass, 208 + s * 182 - 10, 110, 20, 17, Gold);
            }
            Box(Steel, 63, 42, 290, 14, Navy);
            Box(Steel, 63, 200, 290, 12, Shadow);
            Box(Steel, 63, 42, 13, 170, Navy);
            Box(Steel, 340, 42, 13, 170, Navy);
            Box(Ice, 75, 53, 266, 3);
            Box(Ice, 75, 198, 266, 3);
            for (int x = 78; x < 345; x += 26)
            {
                Disc(Ink, x, 48, 2);
                Disc(Ink, x, 206, 2);
            }
            if (!unlocked)
            {
                Disc(Ice, 208, 135, 160, 159, true);
                Box(Ice, 76, 56, 264, 142);
                Box(0x476487, 80, 58, 258, 136, Navy);
                Box(Shadow, 91, 67, 236, 115);
                Box(Blue, 94, 70, 230, 109, Shadow);
                for (int y = 80; y < 170; y += 16) Box(Navy, 104, y, 208, 6);
                Quad(Ice, 77, 57, 80, 192, 10, 294, 0, 212, 122, Ice, 0);
                Quad(Ice, 194, 194, 335, 194, 404, 294, 127, 294, 81, Ice, 0);
                Spark(78, 118, 10);
            }
            else
            {
                Quad(Light, 169, 83, 245, 83, 400, 294, 8, 294, 88, Light, 0);
                Quad(Navy, 77, 57, 108, 35, 108, 168, 77, 199);
                Line(Ice, 107, 35, 107, 168, 3);
                Line(Gold, 88, 57, 88, 181, 1.6f);
                Spark(123, 82, 6);
                Spark(305, 115, 10);
                Spark(280, 152, 5);
            }
            for (int y = 77; y < 199; y += 84)
            {
                Box(Ink, 56, y, 36, 23);
                Box(Ice, 57, y, 34, 18, Steel);
                Box(Shadow, 67, y, 3, 18);
                Box(Shadow, 78, y, 3, 18);
            }
            Ladder();
            Box(Ink, 260, 134, 78, 61);
            Box(Steel, 263, 137, 72, 55, Blue);
            Box(Shadow, 267, 141, 64, 47);
            Box(Gold, 273, 167, 52, 16, Brass);
            Box(Shadow, 277, 171, 30, 2);
            Box(Shadow, 277, 176, 44, 2);
            StatusLight(299, 153, 7);
            if (unlocked) Climb();
        }

        void Ladder()
        {
            // The lower section folds against the upper section until the door opens.
            int count = unlocked ? 9 : 5;
            for (int i = 0; i < count; ++i)
            {
                int y = 68 + i * 30, x = 164 - i * 4;
                Box(Shadow, x, y, 242 - x + i * 2, 9);
                Box(Steel, x, y, 242 - x + i * 2, 6);
                Box(Ice, x, y, 242 - x + i * 2, 2);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                int x = 203 + 39 * s, dx = s < 0 ? -16 : 8;
                Line(Ink, x, 59, x + dx, 202, 16);
                Line(Steel, x, 59, x + dx, 202, 11);
                Line(Ice, x - 3, 59, x + dx - 3, 202, 2);
                int end = unlocked ? 304 : 77;
                int foot = unlocked ? x + 2 * dx : x + 13 * s;
                Line(Ink, x + dx, 194, foot, end, 13);
                Line(Brass, x + dx, 194, foot, end, 8);
                Line(Gold, x + dx + 2, 194, foot + 2, end, 2);
                Disc(Ink, x + dx, 194, 10);
                Disc(Gold, x + dx, 194, 7);
                Disc(Navy, x + dx, 194, 3);
            }
        }

        void StatusLight(float x, float y, float r)
        {
            int glow = unlocked ? 0x55ffba : 0xff3f46;
            Disc(Ink, x, y, r + 4);
            Disc(glow, x, y, r * 3.5f, 169, true);
            Disc(glow, x, y, r);
            Disc(Light, x - r * .25f, y - r * .32f, r * .31f, 194);
        }

        void Climb()
        {
            // One foot braced on a rung, one hand gripping the ladder above the hat.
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

            Quad(Ink, 208, 126, 219, 123, 246, 141, 236, 155);
            Quad(Ink, 241, 141, 234, 152, 202, 143, 206, 134);
            Line(Ice, 214, 124, 245, 142, 1.6f);
            Line(Gold, 218, 136, 214, 146, 3);
            Ruby(205, 136, 11);
            Quad(Ink, 191, 137, 215, 140, 210, 146, 196, 144);
        }

        void WantedPortrait()
        {
            // Two-colour newspaper print of the same masked figure as the invitation.
            const int paper = 0xefe2bd, red = 0x9d293c;
            Box(Shadow, 0, 0, 416, 294, 0x414051);
            for (int y = 5; y < 294; y += 7)
                Line(paper, 0, y, 416, y, 1, 38);
            Place(48, 0, 1, .76f);
            Disc(paper, 160, 174, 153);
            Ring(paper, 160, 174, 162, 2);
            Spark(8, 47, 12, paper);
            Spark(290, 60, 9, paper);
            Spark(324, 236, 14, paper);
            Spark(301, 256, 6, paper);
            // High collar, shoulders and the tails of the scarf in the foreground.
            Quad(Ink, 108, 237, 242, 232, 210, 277, 139, 283);
            Quad(Ink, 110, 239, 189, 249, 285, 294, 40, 294);
            Tri(Blue, 185, 263, 210, 260, 248, 294);
            Place(26, -130, 1.32f, .90f);
            TopHat();
            Place();
            Quad(Ink, 33, 151, 178, 191, 259, 294, 95, 294);
            Tri(Navy, 41, 156, 158, 190, 119, 224);
            Line(Gold, 34, 152, 161, 186, 2);
            Quad(Ink, 125, 212, 202, 238, 170, 294, 1, 294);
            Quad(red, 0, 198, 81, 205, 158, 249, 0, 216);
            Tri(red, 0, 253, 64, 223, 166, 240);
            Quad(red, 119, 204, 215, 218, 265, 263, 135, 236);
            Tri(0xe05152, 122, 208, 208, 221, 238, 244);
            Spark(212, 236, 14, Light);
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
