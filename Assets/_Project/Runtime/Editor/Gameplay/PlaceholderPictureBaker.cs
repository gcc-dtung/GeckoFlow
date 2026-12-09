using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Công cụ Editor xuất 9 bức tranh công thức placeholder từ prototype (00-base.html)
    /// ra file JSON trong <c>Assets/_Project/Data/Pictures/</c>.
    /// </summary>
    public static class PlaceholderPictureBaker
    {
        /// <summary>Thư mục lưu các file JSON tranh pixel.</summary>
        public const string OutputDirectory = "Assets/_Project/Data/Pictures";

        private static readonly (char Key, string Hex)[] PrototypePalette =
        {
            ('R', "#A00D0D"),
            ('O', "#FF6200"),
            ('Y', "#D2A626"),
            ('G', "#3FAC1D"),
            ('B', "#2FAACF"),
            ('P', "#CE3B92"),
            ('U', "#7829E1"),
            ('W', "#FFFFFF"),
            ('N', "#B2544A"),
        };

        private delegate char PictureFormula(double x, double y, int r, int c);

        private readonly struct PictureSpec
        {
            public readonly string Name;
            public readonly PictureFormula Formula;

            public PictureSpec(string name, PictureFormula formula)
            {
                Name = name;
                Formula = formula;
            }
        }

        private static readonly PictureSpec[] Pictures =
        {
            new PictureSpec("Trái tim", Heart),
            new PictureSpec("Cầu vồng", Rainbow),
            new PictureSpec("Dưa hấu", Watermelon),
            new PictureSpec("Mặt trời", Sun),
            new PictureSpec("Hành tinh", Planet),
            new PictureSpec("Bông hoa", Flower),
            new PictureSpec("Cá vàng", Goldfish),
            new PictureSpec("Nấm đỏ", Mushroom),
            new PictureSpec("Hồng tâm", Bullseye),
        };

        /// <summary>
        /// Xuất toàn bộ 9 tranh ở kích thước 30x20 và 27x18 (màn 3–10), 2 tranh đầu thêm cỡ 21x14 (dùng cho màn 1–2).
        /// </summary>
        [MenuItem("Tools/SnackyGo/Gameplay/Bake Placeholder Pictures", priority = 100)]
        public static void BakeAll()
        {
            Directory.CreateDirectory(OutputDirectory);
            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            int writtenCount = 0;

            for (int i = 0; i < Pictures.Length; i++)
            {
                int number = i + 1;
                PictureData pic30x20 = SamplePicture(number, Pictures[i], 30, 20);
                WritePicture(pic30x20, utf8NoBom);
                writtenCount++;

                if (i < 2)
                {
                    PictureData pic21x14 = SamplePicture(number, Pictures[i], 21, 14);
                    WritePicture(pic21x14, utf8NoBom);
                    writtenCount++;
                }

                // Màn 3–10 dùng tranh 27x18 (GDD 6.1): xuất mọi tranh ở cỡ này.
                PictureData pic27x18 = SamplePicture(number, Pictures[i], 27, 18);
                WritePicture(pic27x18, utf8NoBom);
                writtenCount++;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[PlaceholderPictureBaker] Đã xuất {writtenCount} file tranh placeholder vào {OutputDirectory}.");
        }

        private static PictureData SamplePicture(int number, PictureSpec spec, int width, int height)
        {
            List<string> rows = new List<string>(height);
            HashSet<char> usedKeys = new HashSet<char>();
            char[] rowBuffer = new char[width];

            double halfW = width * 0.5;
            double halfH = height * 0.5;

            for (int r = 0; r < height; r++)
            {
                double y = (r + 0.5 - halfH) / halfH;
                for (int c = 0; c < width; c++)
                {
                    double x = (c + 0.5 - halfW) / halfH;
                    char key = spec.Formula(x, y, r, c);
                    rowBuffer[c] = key;
                    usedKeys.Add(key);
                }

                rows.Add(new string(rowBuffer));
            }

            List<PaletteEntry> palette = new List<PaletteEntry>();
            for (int i = 0; i < PrototypePalette.Length; i++)
            {
                if (usedKeys.Contains(PrototypePalette[i].Key))
                {
                    palette.Add(new PaletteEntry
                    {
                        key = PrototypePalette[i].Key.ToString(),
                        color = PrototypePalette[i].Hex,
                    });
                }
            }

            return new PictureData
            {
                id = $"placeholder_{number}_{width}x{height}",
                name = spec.Name,
                theme = "Placeholder",
                source = string.Empty,
                width = width,
                height = height,
                palette = palette,
                rows = rows,
            };
        }

        private static void WritePicture(PictureData picture, Encoding encoding)
        {
            string path = Path.Combine(OutputDirectory, $"{picture.id}.json");
            File.WriteAllText(path, picture.ToJson(), encoding);
        }

        // ---------- Các hàm tiện ích toán học khớp prototype 00-base.html ----------

        private static double Hypot(double a, double b)
        {
            return Math.Sqrt(a * a + b * b);
        }

        private static double Hash(int r, int c, int k)
        {
            int i = r * 131 + c * 17 + k * 7;
            double x = Math.Sin(i * 127.1 + 311.7) * 43758.5453;
            return x - Math.Floor(x);
        }

        // ---------- 9 công thức tranh PICS từ prototype 00-base.html ----------

        private static char Heart(double x, double y, int r, int c)
        {
            double hx = x / 0.78;
            double hy = -y / 0.78 + 0.15;

            if (InHeart(hx, hy))
            {
                if (Hypot(x + 0.42, y + 0.38) < 0.13)
                {
                    return 'W';
                }

                if (InHeart(hx / 0.55, (hy - 0.05) / 0.55))
                {
                    return 'P';
                }

                return 'R';
            }

            if (Hash(r, c, 1) < 0.05)
            {
                return 'W';
            }

            return 'B';
        }

        private static bool InHeart(double sx, double sy)
        {
            double u = sx * sx + sy * sy - 1.0;
            return u * u * u - sx * sx * sy * sy * sy <= 0.0;
        }

        private static char Rainbow(double x, double y, int r, int c)
        {
            if (Hypot((x + 0.95) / 0.35, (y - 0.62) / 0.2) < 1.0 ||
                Hypot((x - 0.95) / 0.35, (y - 0.62) / 0.2) < 1.0)
            {
                return 'W';
            }

            if (y > 0.85)
            {
                return 'G';
            }

            double d = Hypot(x, y - 0.75);
            if (y < 0.75)
            {
                if (d > 0.98 && d < 1.16)
                {
                    return 'R';
                }

                if (d > 0.8 && d <= 0.98)
                {
                    return 'O';
                }

                if (d > 0.62 && d <= 0.8)
                {
                    return 'Y';
                }

                if (d > 0.44 && d <= 0.62)
                {
                    return 'G';
                }

                if (d > 0.26 && d <= 0.44)
                {
                    return 'U';
                }
            }

            return 'B';
        }

        private static char Watermelon(double x, double y, int r, int c)
        {
            const double cy = -0.3;
            double d = Hypot(x / 1.15, (y - cy) / 1.05);
            if (y >= cy && d < 1.0)
            {
                if (d > 0.88)
                {
                    return 'G';
                }

                if (d > 0.78)
                {
                    return 'W';
                }

                if (d < 0.7 && (r * 7 + c * 3) % 9 == 0)
                {
                    return 'N';
                }

                return 'R';
            }

            return 'Y';
        }

        private static char Sun(double x, double y, int r, int c)
        {
            double d = Hypot(x, y);
            double a = Math.Atan2(y, x);
            if (d < 0.52)
            {
                if (Hypot(x + 0.18, y + 0.12) < 0.08 || Hypot(x - 0.18, y + 0.12) < 0.08)
                {
                    return 'N';
                }

                if (Math.Abs(Hypot(x, y + 0.02) - 0.27) < 0.06 && y > 0.08)
                {
                    return 'N';
                }

                return 'Y';
            }

            if (d < 0.92 && Math.Cos(a * 8.0) > 0.45)
            {
                return 'O';
            }

            if (Hypot((x + 1.05) / 0.3, (y - 0.75) / 0.16) < 1.0 ||
                Hypot((x - 1.0) / 0.32, (y + 0.78) / 0.16) < 1.0)
            {
                return 'W';
            }

            return 'B';
        }

        private static char Planet(double x, double y, int r, int c)
        {
            double d = Hypot(x, y);
            bool ring = Math.Abs(Hypot(x / 1.2, y / 0.34) - 1.0) < 0.2;
            if (ring && (y > 0.0 || d > 0.55))
            {
                return 'Y';
            }

            if (d < 0.55)
            {
                return Math.Abs(y + 0.15) < 0.08 || Math.Abs(y - 0.22) < 0.06 ? 'N' : 'O';
            }

            if (Hash(r, c, 3) < 0.07)
            {
                return 'W';
            }

            return 'U';
        }

        private static char Flower(double x, double y, int r, int c)
        {
            if (y > 0.78)
            {
                return 'G';
            }

            const double cx = 0.0;
            const double cy = -0.22;
            if (Hypot(x - cx, y - cy) < 0.2)
            {
                return 'Y';
            }

            for (int i = 0; i < 6; i++)
            {
                double a = (i / 6.0) * Math.PI * 2.0;
                if (Hypot(x - cx - Math.Cos(a) * 0.36, y - cy - Math.Sin(a) * 0.36) < 0.21)
                {
                    return 'P';
                }
            }

            if (Math.Abs(x) < 0.06 && y > 0.0)
            {
                return 'G';
            }

            if (Hypot((x - 0.22) / 0.2, (y - 0.5) / 0.09) < 1.0)
            {
                return 'G';
            }

            return 'B';
        }

        private static char Goldfish(double x, double y, int r, int c)
        {
            double bx = x + 0.12;
            if (Hypot(x + 0.5, y + 0.1) < 0.1)
            {
                return 'N';
            }

            if (Hypot(x + 0.5, y + 0.1) < 0.18)
            {
                return 'W';
            }

            double ex = bx / 0.72;
            double ey = y / 0.48;
            if (ex * ex + ey * ey < 1.0)
            {
                return Math.Abs(bx - 0.05) < 0.07 || Math.Abs(bx + 0.2) < 0.06 ? 'W' : 'O';
            }

            if (x > 0.55 && x < 1.05 && Math.Abs(y) < (x - 0.5) * 1.1)
            {
                return 'O';
            }

            if (Hypot(x + 1.0, y + 0.55) < 0.1 || Hypot(x + 0.85, y + 0.85) < 0.07)
            {
                return 'W';
            }

            if (y > 0.7 && Math.Abs(Math.Sin(x * 7.0)) > 0.6 && x < -0.3)
            {
                return 'G';
            }

            return 'B';
        }

        private static char Mushroom(double x, double y, int r, int c)
        {
            if (y > 0.82)
            {
                return 'G';
            }

            double capX = x / 0.95;
            double capY = y / 0.72;
            if (y < 0.08 && capX * capX + capY * capY < 1.0)
            {
                if (Hypot(x + 0.45, y + 0.3) < 0.14 ||
                    Hypot(x - 0.1, y + 0.5) < 0.12 ||
                    Hypot(x - 0.55, y + 0.2) < 0.13)
                {
                    return 'W';
                }

                return 'R';
            }

            if (Math.Abs(x) < 0.3 && y >= 0.08 && y <= 0.82)
            {
                if (y > 0.2 && y < 0.38 && (Math.Abs(x + 0.12) < 0.05 || Math.Abs(x - 0.12) < 0.05))
                {
                    return 'N';
                }

                return 'W';
            }

            return 'B';
        }

        private static char Bullseye(double x, double y, int r, int c)
        {
            double d = Hypot(x, y);
            if (d < 0.14)
            {
                return 'Y';
            }

            if (d < 0.95)
            {
                int band = (int)Math.Floor((d - 0.14) / 0.2);
                return band % 2 == 0 ? 'R' : 'W';
            }

            return 'B';
        }
    }
}
