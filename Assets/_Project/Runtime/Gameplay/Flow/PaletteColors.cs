using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Chuyển bảng màu hex trong <see cref="PictureData"/> sang mảng <see cref="Color"/> dùng cho các view gameplay,
    /// có lưu cache theo instance <see cref="PictureData"/> để tránh giải mã lặp lại khi chơi lại màn.
    /// </summary>
    public static class PaletteColors
    {
        /// <summary>Màu thay thế khi mục bảng màu bị thiếu hoặc mã hex không hợp lệ.</summary>
        public static readonly Color MissingColor = Color.magenta;

        private static ConditionalWeakTable<PictureData, Color[]> _cache = new ConditionalWeakTable<PictureData, Color[]>();

        /// <summary>
        /// Lấy mảng <see cref="Color"/> ứng với <see cref="PictureData.palette"/> theo đúng thứ tự chỉ số.
        /// Mục null hoặc mã hex không hợp lệ sẽ nhận màu <see cref="Color.magenta"/>; kết quả được cache theo <paramref name="picture"/>.
        /// </summary>
        public static Color[] FromPicture(PictureData picture)
        {
            if (picture == null || picture.palette == null || picture.palette.Count == 0)
            {
                return Array.Empty<Color>();
            }

            if (_cache.TryGetValue(picture, out Color[] cached))
            {
                return cached;
            }

            int count = picture.palette.Count;
            Color[] colors = new Color[count];
            for (int i = 0; i < count; i++)
            {
                PaletteEntry entry = picture.palette[i];
                colors[i] = entry != null ? ParseHex(entry.color) : MissingColor;
            }

            _cache.Add(picture, colors);
            return colors;
        }

        /// <summary>
        /// Giải mã một chuỗi màu hex bằng <see cref="ColorUtility.TryParseHtmlString"/>;
        /// trả về <see cref="MissingColor"/> (<see cref="Color.magenta"/>) nếu rỗng hoặc sai định dạng.
        /// </summary>
        public static Color ParseHex(string hex)
        {
            if (string.IsNullOrWhiteSpace(hex))
            {
                return MissingColor;
            }

            if (ColorUtility.TryParseHtmlString(hex.Trim(), out Color parsed))
            {
                return parsed;
            }

            return MissingColor;
        }

        /// <summary>Xóa toàn bộ bảng màu đã lưu cache (dùng cho test hoặc khi sửa dữ liệu tranh trong Editor).</summary>
        public static void ClearCache()
        {
            _cache = new ConditionalWeakTable<PictureData, Color[]>();
        }
    }
}
