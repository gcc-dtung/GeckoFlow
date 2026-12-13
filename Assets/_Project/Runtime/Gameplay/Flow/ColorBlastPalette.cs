using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bảng 28 màu chuẩn của game. Tranh lưu màu khối (<see cref="Entry.Block"/>, "màu trong dữ liệu 3D");
    /// lúc vẽ, khối trên tranh lẫn tắc kè / lỗ / khay dùng chung 3 tông của game gốc:
    /// <see cref="Entry.Top"/> (mặt trên), <see cref="Entry.Highlight"/> (vạch sáng), <see cref="Entry.Edge"/> (viền tối dưới).
    /// </summary>
    public static class ColorBlastPalette
    {
        /// <summary>Một màu trong bảng: tên, màu khối lưu trong tranh và 3 tông hiển thị.</summary>
        public readonly struct Entry
        {
            public readonly string Name;
            public readonly Color Block;
            public readonly Color Top;
            public readonly Color Highlight;
            public readonly Color Edge;

            public Entry(string name, string block, string top, string highlight, string edge)
            {
                Name = name;
                Block = PaletteColors.ParseHex(block);
                Top = PaletteColors.ParseHex(top);
                Highlight = PaletteColors.ParseHex(highlight);
                Edge = PaletteColors.ParseHex(edge);
            }

            /// <summary>Bản sao giữ tên và màu khối (khóa tra cứu), thay 3 tông hiển thị.</summary>
            public Entry WithTones(Color top, Color highlight, Color edge)
            {
                return new Entry(Name, Block, top, highlight, edge);
            }

            private Entry(string name, Color block, Color top, Color highlight, Color edge)
            {
                Name = name;
                Block = block;
                Top = top;
                Highlight = highlight;
                Edge = edge;
            }
        }

        // Màu khối theo bảng chủ dự án gửi (2026-12-06). Pink / Brown giữ màu khối tranh đang lưu (#CE3B92 / #692C17).
        // Mặt trên là bảng màu ColonyNew (đo từ ảnh mẫu), chủ dự án chốt làm tông duy nhất (T-111, bỏ tông HoleOut);
        // Gray / DarkGray / Ice không có trong ảnh mẫu nên giữ 3 tông riêng.
        // shortcut: Ice không có trong bảng, tự chọn 3 tông trắng băng; có màu ref thì thay.
        public static readonly Entry[] Entries =
        {
            Old("Blue", "#0073FF", "#45A3F8"),
            Old("DarkBlue", "#0E39CC", "#4B47C8"),
            Old("Black", "#2F2F2F", "#5A4E66"),
            Old("Green", "#3FAC1D", "#5AD266"),
            Old("Orange", "#FF6200", "#FF8025"),
            Old("Pink", "#CE3B92", "#F56EC6"),
            Old("Purple", "#7829E1", "#C23DFF"),
            Old("Red", "#A00D0D", "#EA365A"),
            Old("Turquoise", "#2FAACF", "#5ADEF6"),
            Old("Yellow", "#D2A626", "#FFC800"),
            Old("White", "#CCCCCC", "#CDD8E4"),
            Old("Brown", "#692C17", "#BA664E"),
            Old("DarkGreen", "#046000", "#2A8A36"),
            Old("Emerald", "#1D6553", "#009BA4"),
            Old("Lilac", "#BF83E2", "#C483FF"),
            Old("Sage", "#959D67", "#9BC58B"),
            Old("Salmon", "#C37B7C", "#FF9295"),
            Old("Lavender", "#878EC0", "#ABA8DD"),
            Old("Terracotta", "#8D404D", "#9C595D"),
            Old("Parmesan", "#C4AA70", "#F7E294"),
            Old("Brick", "#B2544A", "#D1655E"),
            new Entry("Gray", "#888795", "#9D9EA8", "#C9C6C7", "#787A8C"),
            new Entry("DarkGray", "#474652", "#5D5D5D", "#929292", "#4A4A4A"),
            Old("DarkPurple", "#39205D", "#653684"),
            Old("GypsyPink", "#AA1D62", "#DB4D9C"),
            Old("PowderPink", "#CF8AB2", "#FF9BCF"),
            Old("PastelOrange", "#D2914F", "#FFB823"),
            new Entry("Ice", "#FFFFFF", "#FFFFFF", "#FFFFFF", "#B9D9F5"),
        };

        // Vạch sáng = mặt trên pha 18% trắng; viền tối = cùng sắc, bão hòa × 1,1, sáng × 0,88.
        private static Entry Old(string name, string block, string topHex)
        {
            Color top = PaletteColors.ParseHex(topHex);
            Color.RGBToHSV(top, out float h, out float sat, out float val);
            Color edge = Color.HSVToRGB(h, Mathf.Clamp01(sat * 1.1f), val * 0.88f);
            return new Entry(name, block, topHex, topHex, topHex).WithTones(top, Color.Lerp(top, Color.white, 0.18f), edge);
        }

        /// <summary>
        /// Đổi 3 tông hiển thị của màu thứ <paramref name="index"/> (Palette Tuner trong Editor dùng để xem thử).
        /// Màu khối giữ nguyên vì tranh tra cứu theo nó. Chỉ có hiệu lực tới lần nạp lại code nếu không lưu vào file.
        /// </summary>
        public static void SetTones(int index, Color top, Color highlight, Color edge)
        {
            Entries[index] = Entries[index].WithTones(top, highlight, edge);
        }

        // Hex 8 bit đổi qua float rồi lại: so khớp theo sai số nhỏ thay vì ==.
        private const float MatchEpsilon = 1.5f / 255f;

        /// <summary>Đổi bảng màu khối của tranh sang màu mặt trên cho tắc kè / lỗ / khay; màu không có trong bảng giữ nguyên.</summary>
        public static Color[] ToGeckoPalette(Color[] blockPalette)
        {
            if (blockPalette == null)
            {
                return System.Array.Empty<Color>();
            }

            Color[] result = new Color[blockPalette.Length];
            for (int i = 0; i < blockPalette.Length; i++)
            {
                int idx = IndexOf(blockPalette[i], byTop: false);
                result[i] = idx >= 0 ? Entries[idx].Top : blockPalette[i];
            }

            return result;
        }

        /// <summary>Tra 3 tông theo màu khối lưu trong tranh; <c>false</c> nếu không thuộc bảng.</summary>
        public static bool TryGetBlockTones(Color block, out Entry entry)
        {
            int idx = IndexOf(block, byTop: false);
            entry = idx >= 0 ? Entries[idx] : default;
            return idx >= 0;
        }

        /// <summary>Tra 3 tông theo màu mặt trên (màu tắc kè sau <see cref="ToGeckoPalette"/>); <c>false</c> nếu không thuộc bảng.</summary>
        public static bool TryGetTopTones(Color top, out Entry entry)
        {
            int idx = IndexOf(top, byTop: true);
            entry = idx >= 0 ? Entries[idx] : default;
            return idx >= 0;
        }

        private static int IndexOf(Color c, bool byTop)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                Color e = byTop ? Entries[i].Top : Entries[i].Block;
                if (Mathf.Abs(e.r - c.r) <= MatchEpsilon && Mathf.Abs(e.g - c.g) <= MatchEpsilon && Mathf.Abs(e.b - c.b) <= MatchEpsilon)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
