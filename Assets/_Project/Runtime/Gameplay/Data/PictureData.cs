using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Một mục trong bảng màu của bức tranh pixel: ánh xạ ký tự đại diện sang mã màu hex (#RRGGBB).
    /// </summary>
    [Serializable]
    public class PaletteEntry
    {
        /// <summary>Ký tự duy nhất đại diện cho màu trong lưới pixel và dữ liệu màn chơi (đúng 1 ký tự).</summary>
        public string key;

        /// <summary>Mã màu hiển thị dạng hex (#RRGGBB).</summary>
        public string color;
    }

    /// <summary>
    /// Dữ liệu tuần tự hóa JSON của một bức tranh pixel (GDD mục 3.1, 9.2, 10.3).
    /// </summary>
    [Serializable]
    public class PictureData
    {
        public const int MinDimension = 15;
        public const int MaxDimension = 32;

        /// <summary>Bề rộng tối đa: vừa màn dọc, ô pixel không bé quá; chiều cao tùy level (tới <see cref="MaxDimension"/>).</summary>
        public const int MaxWidth = 30;

        /// <summary>Tranh mới rộng 15–30 ô, cao 15–32 ô (màn dễ 15×15, T-084); giữ cỡ 21×14 cho các màn cũ.</summary>
        public static bool IsSupportedSize(int width, int height)
        {
            return (width >= MinDimension && width <= MaxWidth
                && height >= MinDimension && height <= MaxDimension)
                || (width == 21 && height == 14);
        }

        /// <summary>Mã định danh duy nhất của tranh (ví dụ: "placeholder_1_21x14").</summary>
        public string id;

        /// <summary>Tên hiển thị của tranh.</summary>
        public string name;

        /// <summary>Chủ đề của tranh (dùng cho Album).</summary>
        public string theme;

        /// <summary>Đường dẫn nguồn gốc của tranh; để rỗng với tranh placeholder.</summary>
        public string source;

        /// <summary>Chiều rộng lưới tranh (số cột).</summary>
        public int width;

        /// <summary>Chiều cao lưới tranh (số hàng).</summary>
        public int height;

        /// <summary>Bảng màu của tranh; chỉ số trong danh sách chính là mã màu dùng trong <see cref="PictureModel"/>.</summary>
        public List<PaletteEntry> palette = new List<PaletteEntry>();

        /// <summary>Các hàng pixel từ trên xuống dưới, mỗi ký tự ứng với 1 pixel; '.' là ô trống.</summary>
        public List<string> rows = new List<string>();

        /// <summary>
        /// Chuyển dữ liệu tranh sang model C# thuần <see cref="PictureModel"/>.
        /// Ném <see cref="InvalidOperationException"/> nếu kích thước, số hàng hoặc ký tự màu không hợp lệ.
        /// </summary>
        public PictureModel ToModel()
        {
            if (width <= 0 || height <= 0)
            {
                throw new InvalidOperationException(
                    $"Tranh '{id}' có kích thước không hợp lệ ({width}x{height}).");
            }

            if (rows == null || rows.Count != height)
            {
                int actualRows = rows != null ? rows.Count : 0;
                throw new InvalidOperationException(
                    $"Tranh '{id}' có số hàng ({actualRows}) không khớp với height={height}.");
            }

            int[] colors = new int[width * height];
            for (int r = 0; r < height; r++)
            {
                string row = rows[r];
                if (row == null || row.Length != width)
                {
                    int actualCols = row != null ? row.Length : 0;
                    throw new InvalidOperationException(
                        $"Tranh '{id}': hàng {r} có độ dài ({actualCols}) không khớp với width={width}.");
                }

                int rowOffset = r * width;
                for (int c = 0; c < width; c++)
                {
                    char ch = row[c];
                    if (ch == '.')
                    {
                        colors[rowOffset + c] = PictureModel.Empty;
                    }
                    else
                    {
                        int paletteIdx = PaletteIndexOf(ch);
                        if (paletteIdx < 0)
                        {
                            throw new InvalidOperationException(
                                $"Tranh '{id}': ký tự màu '{ch}' tại ({r},{c}) không tồn tại trong bảng màu.");
                        }

                        colors[rowOffset + c] = paletteIdx;
                    }
                }
            }

            return new PictureModel(width, height, colors);
        }

        /// <summary>
        /// Tìm chỉ số trong <see cref="palette"/> ứng với ký tự <paramref name="key"/>, trả về -1 nếu không có.
        /// </summary>
        public int PaletteIndexOf(char key)
        {
            if (palette == null)
            {
                return -1;
            }

            for (int i = 0; i < palette.Count; i++)
            {
                PaletteEntry entry = palette[i];
                if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.key.Length == 1 && entry.key[0] == key)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Đếm tổng số pixel mang màu tại chỉ số <paramref name="paletteIndex"/> trong tranh.
        /// </summary>
        public int CountColor(int paletteIndex)
        {
            if (palette == null || paletteIndex < 0 || paletteIndex >= palette.Count || rows == null)
            {
                return 0;
            }

            PaletteEntry entry = palette[paletteIndex];
            if (entry == null || string.IsNullOrEmpty(entry.key) || entry.key.Length != 1)
            {
                return 0;
            }

            char targetKey = entry.key[0];
            int count = 0;
            for (int r = 0; r < rows.Count; r++)
            {
                string row = rows[r];
                if (row == null)
                {
                    continue;
                }

                for (int c = 0; c < row.Length; c++)
                {
                    if (row[c] == targetKey)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>
        /// Ảnh nhỏ của tranh (1 pixel / ô, lọc Point) cho huy chương popup Thắng / Thua; ô trống và ký tự lạ trong suốt.
        /// Bên gọi giữ và tự <c>Destroy</c> texture cũ. <paramref name="saturation"/>: 1 = đủ màu, 0 = xám hoàn toàn.
        /// </summary>
        public Texture2D ToTexture(float saturation = 1f)
        {
            int w = Mathf.Max(1, width);
            int h = Mathf.Max(1, height);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PictureThumb_" + id,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

            int paletteCount = palette != null ? palette.Count : 0;
            var colors = new Color32[paletteCount];
            for (int i = 0; i < paletteCount; i++)
            {
                Color c = Color.clear;
                if (palette[i] != null && ColorUtility.TryParseHtmlString(palette[i].color, out Color parsed))
                {
                    float grey = (parsed.r * 0.299f) + (parsed.g * 0.587f) + (parsed.b * 0.114f);
                    c = Color.Lerp(new Color(grey, grey, grey, 1f), parsed, Mathf.Clamp01(saturation));
                }

                colors[i] = c;
            }

            var pixels = new Color32[w * h];
            for (int r = 0; r < h; r++)
            {
                string row = rows != null && r < rows.Count ? rows[r] : null;
                for (int x = 0; x < w; x++)
                {
                    int idx = row != null && x < row.Length ? PaletteIndexOf(row[x]) : -1;
                    pixels[((h - 1 - r) * w) + x] = idx >= 0 ? colors[idx] : new Color32(0, 0, 0, 0); // hàng 0 ở trên cùng
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>Giải mã <see cref="PictureData"/> từ chuỗi JSON.</summary>
        public static PictureData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Chuỗi JSON tranh không được rỗng.", nameof(json));
            }

            PictureData data = JsonUtility.FromJson<PictureData>(json);
            if (data == null)
            {
                throw new InvalidOperationException("Không thể giải mã PictureData từ chuỗi JSON.");
            }

            return data;
        }

        /// <summary>Chuyển <see cref="PictureData"/> sang chuỗi JSON dễ đọc (phục vụ diff và tool Editor).</summary>
        public string ToJson()
        {
            return JsonUtility.ToJson(this, true);
        }
    }
}
