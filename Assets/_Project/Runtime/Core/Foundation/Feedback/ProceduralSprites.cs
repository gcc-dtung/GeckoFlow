using UnityEngine;

namespace SnackyGo.Core.Foundation
{
    /// <summary>
    /// Sprite vẽ bằng code cho hiệu ứng game feel (không cần thêm ảnh vào project): chấm tròn mềm (hạt bụi),
    /// viên thuốc 9-slice (thanh tiến độ), viền tối hình tròn (vignette), ô trắng, chùm tia sáng (booster). Tạo 1 lần, dùng chung.
    /// </summary>
    public static class ProceduralSprites
    {
        private static Sprite _dot, _pill, _vignette, _white, _rays, _ring, _disc, _handPointer, _star, _skull;

        /// <summary>Vòng tròn mảnh, mép mềm (sóng lan khi đóng băng; Image Filled Radial cho vòng đếm ngược).</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = Circle("FeelRing", 0.86f));

        /// <summary>Đĩa tròn đặc, mép mịn (nền tối của nút booster khi đếm ngược).</summary>
        public static Sprite Disc => _disc != null ? _disc : (_disc = Circle("FeelDisc", 0f));

        /// <summary>Hình tròn trắng 256 px: <paramref name="inner"/> = 0 là đĩa đặc, &gt; 0 là vòng (bán kính trong / ngoài).</summary>
        private static Sprite Circle(string name, float inner)
        {
            const int size = 256;
            Texture2D tex = NewTexture(size, size, name);
            float r = size / 2f, aa = 1.5f;
            float rIn = r * inner;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01((r - 1f - d) / aa);                 // mép ngoài
                if (inner > 0f) a *= Mathf.Clamp01((d - rIn) / aa);         // mép trong
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            return sprite;
        }

        /// <summary>Chùm tia sáng (12 tia) tỏa từ tâm, mờ dần ra ngoài: nền sau icon booster khi bật ra giữa màn hình.</summary>
        public static Sprite Rays
        {
            get
            {
                if (_rays != null) return _rays;
                const int size = 256, rays = 12;
                Texture2D tex = NewTexture(size, size, "FeelRays");
                Vector2 c = new Vector2((size - 1) / 2f, (size - 1) / 2f);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 d = new Vector2(x, y) - c;
                    float r = d.magnitude / (size / 2f);
                    float angle = Mathf.Atan2(d.y, d.x);
                    float ray = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * rays), 3f); // tia nhọn
                    float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 6f);        // mờ ra ngoài, rỗng ở tâm
                    float glow = Mathf.Clamp01(1f - r * 1.8f) * 0.5f;                  // quầng sáng giữa
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ray * fade + glow)));
                }
                tex.Apply();
                _rays = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _rays.name = "FeelRays";
                return _rays;
            }
        }

        /// <summary>Chấm tròn trắng, mép mờ (hạt bụi / ngôi sao nhỏ). Kích thước 1 world unit ở pixelsPerUnit 64.</summary>
        public static Sprite Dot
        {
            get
            {
                if (_dot != null) return _dot;
                const int size = 64;
                Texture2D tex = NewTexture(size, size, "FeelDot");
                Vector2 c = new Vector2((size - 1) / 2f, (size - 1) / 2f);
                float r = size / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c) / r;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 3f)));
                }
                tex.Apply();
                _dot = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                _dot.name = "FeelDot";
                return _dot;
            }
        }

        /// <summary>Viên thuốc trắng (2 đầu tròn) có viền 9-slice: dùng Image.Type.Sliced để kéo dài không méo.</summary>
        public static Sprite Pill
        {
            get
            {
                if (_pill != null) return _pill;
                const int h = 32, w = 64;
                float r = h / 2f;
                Texture2D tex = NewTexture(w, h, "FeelPill");
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = Mathf.Clamp(x + 0.5f, r, w - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(px, r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                }
                tex.Apply();
                _pill = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(r, 0f, r, 0f));
                _pill.name = "FeelPill";
                return _pill;
            }
        }

        /// <summary>Giữa trong suốt, ra mép đậm dần (phủ toàn màn hình, tô màu bằng Image.color).</summary>
        public static Sprite Vignette
        {
            get
            {
                if (_vignette != null) return _vignette;
                const int size = 128;
                Texture2D tex = NewTexture(size, size, "FeelVignette");
                Vector2 c = new Vector2((size - 1) / 2f, (size - 1) / 2f);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Khoảng cách tới tâm theo hình chữ nhật bo tròn (0 ở giữa, 1 ở mép)
                    Vector2 p = new Vector2(Mathf.Abs(x - c.x) / c.x, Mathf.Abs(y - c.y) / c.y);
                    float d = Mathf.Pow(Mathf.Pow(p.x, 4f) + Mathf.Pow(p.y, 4f), 0.25f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, d));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                tex.Apply();
                _vignette = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _vignette.name = "FeelVignette";
                return _vignette;
            }
        }

        /// <summary>Ô vuông trắng 1 × 1 world unit (phủ màu lên vùng lưới).</summary>
        public static Sprite White
        {
            get
            {
                if (_white != null) return _white;
                Texture2D tex = Texture2D.whiteTexture;
                _white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
                _white.name = "FeelWhite";
                return _white;
            }
        }

        /// <summary>Biểu tượng bàn tay chỉ tạm vẽ bằng code (màu trắng có viền xanh đậm, đầu ngón trỏ ở phía trên-trái) dùng cho <c>TutorialHand</c> khi chưa gán sprite art.</summary>
        public static Sprite HandPointer
        {
            get
            {
                if (_handPointer != null) return _handPointer;
                const int size = 128;
                Texture2D tex = NewTexture(size, size, "TutorialHandPointer");
                Color32[] px = new Color32[size * size];
                Color32 fill = new Color32(255, 255, 255, 255);
                Color32 outline = new Color32(18, 36, 78, 255);
                const float outlineWidth = 5f;

                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;

                    // Gồm ngón trỏ dài ở trên-trái + lòng bàn tay bo tròn + 3 ngón gấp + ngón cái bên trái.
                    float d = HandPointerSdf(u, v) * size;
                    if (d <= 0f)
                    {
                        float innerEdge = Mathf.Clamp01(-d / 1.5f);
                        px[y * size + x] = Color32.Lerp(outline, fill, innerEdge);
                    }
                    else if (d <= outlineWidth)
                    {
                        float a = Mathf.Clamp01((outlineWidth - d) / 1.5f);
                        px[y * size + x] = new Color32(outline.r, outline.g, outline.b, (byte)(a * 255f));
                    }
                    else
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                    }
                }

                tex.SetPixels32(px);
                tex.Apply();
                // Pivot đặt đúng đỉnh đầu ngón trỏ (u ≈ 0.34, v ≈ 0.87) để tọa độ hand khớp tâm ô.
                _handPointer = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.34f, 0.87f), 100f);
                _handPointer.name = "TutorialHandPointer";
                return _handPointer;
            }
        }

        /// <summary>Ngôi sao 5 cánh trắng bo góc mềm 128×128 (tô màu bằng <c>Image.color</c> cho WinPopup và LevelSelectPopup khi chưa có sprite art).</summary>
        public static Sprite Star
        {
            get
            {
                if (_star != null) return _star;
                const int size = 128;
                const float outerRadius = 0.41f;
                const float innerRadius = 0.205f;
                const float cornerRound = 0.032f;
                const float sector = Mathf.PI * 2f / 5f;
                const float halfSector = Mathf.PI / 5f;

                float ax = 0f;
                float ay = outerRadius;
                float bx = Mathf.Sin(halfSector) * innerRadius;
                float by = Mathf.Cos(halfSector) * innerRadius;
                float nx = ay - by;
                float ny = bx - ax;
                float nLen = Mathf.Sqrt((nx * nx) + (ny * ny));
                nx /= nLen;
                ny /= nLen;

                Texture2D tex = NewTexture(size, size, "FeelStar");
                Color32[] px = new Color32[size * size];

                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    float dx = u - 0.5f;
                    float dy = v - 0.48f;
                    float r = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float angle = Mathf.Atan2(dx, dy);
                    angle = Mathf.Repeat(angle + halfSector, sector) - halfSector;
                    if (angle < 0f) angle = -angle;

                    float qx = Mathf.Sin(angle) * r;
                    float qy = Mathf.Cos(angle) * r;
                    float side = ((qx - ax) * nx) + ((qy - ay) * ny);
                    float segDist = SegmentSdf(qx, qy, ax, ay, bx, by, 0f);
                    float signedDist = (side > 0f ? segDist : -segDist) - cornerRound;
                    float alpha = Mathf.Clamp01(0.5f - ((signedDist * size) / 1.5f));
                    px[(y * size) + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }

                tex.SetPixels32(px);
                tex.Apply();
                _star = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _star.name = "FeelStar";
                return _star;
            }
        }

        /// <summary>Biểu tượng đầu lâu trắng 64×64 cho huy hiệu màn khó (font Baloo 2 không có ký tự đầu lâu).</summary>
        public static Sprite Skull
        {
            get
            {
                if (_skull != null) return _skull;
                const int size = 64;
                Texture2D tex = NewTexture(size, size, "FeelSkull");
                Color32[] px = new Color32[size * size];

                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;

                    float cranium = CircleSdf(u, v, 0.5f, 0.58f, 0.33f);
                    float jaw = SegmentSdf(u, v, 0.38f, 0.25f, 0.62f, 0.25f, 0.11f);
                    float cheek = SegmentSdf(u, v, 0.38f, 0.36f, 0.62f, 0.36f, 0.14f);
                    float body = Mathf.Min(cranium, Mathf.Min(jaw, cheek));

                    float leftEye = CircleSdf(u, v, 0.365f, 0.55f, 0.092f);
                    float rightEye = CircleSdf(u, v, 0.635f, 0.55f, 0.092f);
                    float nose = CircleSdf(u, v, 0.5f, 0.39f, 0.044f);
                    float toothLeft = CircleSdf(u, v, 0.44f, 0.14f, 0.032f);
                    float toothRight = CircleSdf(u, v, 0.56f, 0.14f, 0.032f);

                    float cutout = Mathf.Min(Mathf.Min(leftEye, rightEye), Mathf.Min(nose, Mathf.Min(toothLeft, toothRight)));
                    float d = Mathf.Max(body, -cutout);
                    float alpha = Mathf.Clamp01(0.5f - ((d * size) / 1.4f));
                    px[(y * size) + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }

                tex.SetPixels32(px);
                tex.Apply();
                _skull = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                _skull.name = "FeelSkull";
                return _skull;
            }
        }

        private static float CircleSdf(float px, float py, float cx, float cy, float radius)
        {
            float dx = px - cx;
            float dy = py - cy;
            return Mathf.Sqrt((dx * dx) + (dy * dy)) - radius;
        }

        private static float HandPointerSdf(float u, float v)
        {
            // Ngón trỏ thẳng lên (đầu ngón tại (0.34, 0.86)).
            float indexFinger = SegmentSdf(u, v, 0.34f, 0.46f, 0.34f, 0.85f, 0.075f);
            // Ngón giữa, áp út, út gập xuống bên phải.
            float middleFinger = SegmentSdf(u, v, 0.49f, 0.44f, 0.49f, 0.58f, 0.07f);
            float ringFinger = SegmentSdf(u, v, 0.63f, 0.41f, 0.63f, 0.53f, 0.068f);
            float pinkyFinger = SegmentSdf(u, v, 0.76f, 0.36f, 0.76f, 0.47f, 0.064f);
            // Ngón cái hơi chếch sang trái.
            float thumb = SegmentSdf(u, v, 0.28f, 0.33f, 0.16f, 0.44f, 0.068f);
            // Lòng bàn tay + cổ tay phía dưới.
            float palm = SegmentSdf(u, v, 0.36f, 0.31f, 0.68f, 0.31f, 0.17f);
            float wrist = SegmentSdf(u, v, 0.46f, 0.16f, 0.60f, 0.16f, 0.12f);

            float d = Mathf.Min(indexFinger, middleFinger);
            d = Mathf.Min(d, ringFinger);
            d = Mathf.Min(d, pinkyFinger);
            d = Mathf.Min(d, thumb);
            d = Mathf.Min(d, palm);
            d = Mathf.Min(d, wrist);
            return d;
        }

        private static float SegmentSdf(float px, float py, float ax, float ay, float bx, float by, float radius)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float denom = (bax * bax) + (bay * bay);
            float h = denom > 1e-6f ? Mathf.Clamp01(((pax * bax) + (pay * bay)) / denom) : 0f;
            float dx = pax - (bax * h);
            float dy = pay - (bay * h);
            return Mathf.Sqrt((dx * dx) + (dy * dy)) - radius;
        }

        private static Texture2D NewTexture(int w, int h, string name)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
        }
    }
}
