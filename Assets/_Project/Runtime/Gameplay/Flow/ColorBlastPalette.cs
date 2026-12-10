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

        // 3 tông theo bảng chủ dự án gửi (2026-12-06). Pink / Brown giữ màu khối tranh đang lưu (#CE3B92 / #692C17)
        // thay cho #C04983 / #613E23 trong bảng để khỏi đổi dữ liệu tranh.
        // shortcut: Ice không có trong bảng, tự chọn 3 tông trắng băng; có màu ref thì thay.
        public static readonly Entry[] Entries =
        {
            new Entry("Blue", "#0073FF", "#009EFF", "#2AC8FF", "#008AE4"),
            new Entry("DarkBlue", "#0E39CC", "#004EED", "#3879FF", "#003AD4"),
            new Entry("Black", "#2F2F2F", "#403F40", "#686868", "#2F2E30"),
            new Entry("Green", "#3FAC1D", "#74C927", "#9AE55C", "#52B827"),
            new Entry("Orange", "#FF6200", "#FF8000", "#FFAE22", "#F85C00"),
            new Entry("Pink", "#CE3B92", "#F751D5", "#FF87E4", "#E83DB8"),
            new Entry("Purple", "#7829E1", "#9F13E2", "#BE58E7", "#8F03C6"),
            new Entry("Red", "#A00D0D", "#E50025", "#FF5E7B", "#B4001C"),
            new Entry("Turquoise", "#2FAACF", "#00D4E1", "#7EE6FA", "#009DCD"),
            new Entry("Yellow", "#D2A626", "#F7D205", "#FCEF8A", "#F7AC05"),
            new Entry("White", "#CCCCCC", "#F1E6EC", "#FAF6F8", "#D8C8D7"),
            new Entry("Brown", "#692C17", "#743310", "#A86A4B", "#5E260C"),
            new Entry("DarkGreen", "#046000", "#067F13", "#16B426", "#1C6303"),
            new Entry("Emerald", "#1D6553", "#0B6E66", "#619989", "#034E50"),
            new Entry("Lilac", "#BF83E2", "#C983FB", "#E8C0FE", "#A858F2"),
            new Entry("Sage", "#959D67", "#A9C479", "#CDDAB4", "#7AA254"),
            new Entry("Salmon", "#C37B7C", "#D88A87", "#D9A5A5", "#CA6C66"),
            new Entry("Lavender", "#878EC0", "#899CEE", "#AEC6F4", "#5E78E1"),
            new Entry("Terracotta", "#8D404D", "#B74F69", "#C68C9B", "#A13A52"),
            new Entry("Parmesan", "#C4AA70", "#E4C891", "#EADCAD", "#D7B77E"),
            new Entry("Brick", "#B2544A", "#C55A44", "#D88574", "#A64834"),
            new Entry("Gray", "#888795", "#9D9EA8", "#C9C6C7", "#787A8C"),
            new Entry("DarkGray", "#474652", "#5D5D5D", "#929292", "#4A4A4A"),
            new Entry("DarkPurple", "#39205D", "#56259C", "#8B51D4", "#4B1482"),
            new Entry("GypsyPink", "#AA1D62", "#D41481", "#DC50AA", "#A30961"),
            new Entry("PowderPink", "#CF8AB2", "#EA9CDB", "#F0C8EA", "#E37ACE"),
            new Entry("PastelOrange", "#D2914F", "#F8A855", "#FDCE94", "#E58B33"),
            new Entry("Ice", "#FFFFFF", "#FFFFFF", "#FFFFFF", "#B9D9F5"),
        };

        /// <summary>
        /// Đổi 3 tông hiển thị của màu thứ <paramref name="index"/> (Palette Tuner trong Editor dùng để xem thử).
        /// Màu khối giữ nguyên vì tranh tra cứu theo nó. Chỉ có hiệu lực tới lần nạp lại code nếu không lưu vào file.
        /// </summary>
        public static void SetTones(int index, Color top, Color highlight, Color edge)
        {
            Entries[index] = Entries[index].WithTones(top, highlight, edge);
        }

        // Theme sáng: tông theo bộ màu chuẩn HoleOut (PaletteSO.Standard: Body / Highlight / Edge), làm dịu như
        // VisualsBuilder.Soften (bão hòa × 0,94, sáng × 0,98). Hầu hết trùng tông gốc; Blue, DarkBlue, Turquoise lấy của HoleOut.
        private static readonly System.Collections.Generic.Dictionary<string, string[]> LightTones =
            new System.Collections.Generic.Dictionary<string, string[]>
            {
                { "Blue", new[] { "#2E9BEF", "#6FBDF5", "#1F7FCC" } },
                { "DarkBlue", new[] { "#3550DB", "#6C82EC", "#263CB4" } },
                { "Turquoise", new[] { "#1FC7B4", "#74E0D2", "#129C90" } },
            };

        private static Color Soften(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, s * 0.94f, v * 0.98f);
        }

        // Bảng theme sáng cũ (trước T-097): mặt trên đo từ ảnh mẫu ColonyNew; giữ để so qua công tắc HoleOutColors.
        private static readonly System.Collections.Generic.Dictionary<string, string> OldLightTops =
            new System.Collections.Generic.Dictionary<string, string>
            {
                { "Blue", "#45A3F8" }, { "DarkBlue", "#4B47C8" }, { "Black", "#5A4E66" }, { "Green", "#5AD266" },
                { "Orange", "#FF8025" }, { "Pink", "#F56EC6" }, { "Purple", "#C23DFF" }, { "Red", "#EA365A" },
                { "Turquoise", "#5ADEF6" }, { "Yellow", "#FFC800" }, { "White", "#CDD8E4" }, { "Brown", "#BA664E" },
                { "DarkGreen", "#2A8A36" }, { "Emerald", "#009BA4" }, { "Lilac", "#C483FF" }, { "Sage", "#9BC58B" },
                { "Salmon", "#FF9295" }, { "Lavender", "#ABA8DD" }, { "Terracotta", "#9C595D" }, { "Parmesan", "#F7E294" },
                { "Brick", "#D1655E" }, { "DarkPurple", "#653684" }, { "GypsyPink", "#DB4D9C" }, { "PowderPink", "#FF9BCF" },
                { "PastelOrange", "#FFB823" },
            };

        private static Entry[] _defaultEntries;
        private static bool _appliedLight;
        private static bool _appliedHoleOut = true;

        /// <summary>
        /// true = màu đậm kiểu HoleOut (mặc định), false = màu cũ trước T-097. Công tắc "Màu đậm" trong popup cài đặt (SettingsSave.vividColors, GameplayTheme đặt); áp từ lần nạp màn tới.
        /// GeckoSkin đọc cờ này để đặt độ bão hòa / đốm sáng của rắn.
        /// </summary>
        public static bool HoleOutColors { get; set; } = true;

        /// <summary>Theme muốn dùng ở lần nạp màn tới (GameplayTheme đặt); áp thật ở <see cref="ApplyPendingTones"/>.</summary>
        public static bool PendingLight { get; set; }

        /// <summary>
        /// GameplayController gọi lúc nạp màn: đổi 3 tông sang bộ dịu (theme sáng) hoặc trả về gốc. Gọi lúc nạp để tranh, tắc kè,
        /// lỗ, khay cùng một bộ tông (đổi giữa ván thì tắc kè đã dựng giữ màu cũ, lệch tranh).
        /// </summary>
        public static void ApplyPendingTones()
        {
            if (PendingLight == _appliedLight && HoleOutColors == _appliedHoleOut)
            {
                return;
            }

            if (_defaultEntries == null)
            {
                _defaultEntries = (Entry[])Entries.Clone();
            }

            for (int i = 0; i < Entries.Length; i++)
            {
                Entry d = _defaultEntries[i];
                if (PendingLight && !HoleOutColors)
                {
                    if (OldLightTops.TryGetValue(d.Name, out string oldHex))
                    {
                        Color top = PaletteColors.ParseHex(oldHex);
                        Color.RGBToHSV(top, out float h, out float sat, out float val);
                        Color edge = Color.HSVToRGB(h, Mathf.Clamp01(sat * 1.1f), val * 0.88f);
                        Entries[i] = d.WithTones(top, Color.Lerp(top, Color.white, 0.18f), edge);
                    }
                    else
                    {
                        Entries[i] = d;
                    }
                }
                else if (PendingLight && d.Name != "Ice")
                {
                    Entries[i] = LightTones.TryGetValue(d.Name, out string[] hex)
                        ? d.WithTones(Soften(PaletteColors.ParseHex(hex[0])), Soften(PaletteColors.ParseHex(hex[1])), Soften(PaletteColors.ParseHex(hex[2])))
                        : d.WithTones(Soften(d.Top), Soften(d.Highlight), Soften(d.Edge));
                }
                else
                {
                    Entries[i] = d;
                }
            }

            _appliedLight = PendingLight;
            _appliedHoleOut = HoleOutColors;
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
