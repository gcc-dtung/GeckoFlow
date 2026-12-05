using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Bảng 28 màu chuẩn của game (theo bảng màu Color Blast chủ dự án đưa).
    /// Tranh lưu màu khối (<see cref="Block"/>), tắc kè / lỗ / khay vẽ bằng màu Shooter (<see cref="ShooterBase"/>, vùng tối <see cref="ShooterShadow"/>).
    /// </summary>
    public static class ColorBlastPalette
    {
        /// <summary>Một màu trong bảng: tên, màu khối trên tranh, màu chính và màu vùng tối của tắc kè.</summary>
        public readonly struct Entry
        {
            public readonly string Name;
            public readonly Color Block;
            public readonly Color ShooterBase;
            public readonly Color ShooterShadow;

            public Entry(string name, string block, string shooterBase, string shooterShadow)
            {
                Name = name;
                Block = PaletteColors.ParseHex(block);
                ShooterBase = PaletteColors.ParseHex(shooterBase);
                ShooterShadow = PaletteColors.ParseHex(shooterShadow);
            }
        }

        // Màu khối = Block Base nếu khác trắng, không thì Block Shadow, thiếu cả hai thì Shooter Base.
        public static readonly Entry[] Entries =
        {
            new Entry("Black", "#2F2F2F", "#312E2A", "#242424"),
            new Entry("Blue", "#0073FF", "#0F8AD9", "#18437D"),
            new Entry("Brick", "#B2544A", "#943D2B", "#943D27"),
            new Entry("Brown", "#692C17", "#692C17", "#380A03"),
            new Entry("DarkBlue", "#0E39CC", "#013AB5", "#040754"),
            new Entry("DarkGray", "#474652", "#504D43", "#363652"),
            new Entry("DarkGreen", "#046000", "#1F690D", "#274B03"),
            new Entry("DarkPurple", "#39205D", "#471F74", "#6C0258"),
            new Entry("Emerald", "#1D6553", "#085949", "#075E4F"),
            new Entry("Gray", "#888795", "#7D7971", "#51366A"),
            new Entry("Green", "#3FAC1D", "#6DAC27", "#0B555B"),
            new Entry("Gypsy", "#AA1D62", "#BE1E67", "#5B005B"),
            new Entry("Ice", "#FFFFFF", "#FFFFFF", "#1275FF"),
            new Entry("Lavender", "#878EC0", "#6E77BE", "#0F3F65"),
            new Entry("Lilac", "#BF83E2", "#9C6BD4", "#954BC5"),
            new Entry("Orange", "#FF6200", "#D46400", "#9F140A"),
            new Entry("Parmesan", "#C4AA70", "#C3A66A", "#654A1D"),
            new Entry("PastelOrange", "#D2914F", "#D38937", "#8E3C1D"),
            new Entry("Pink", "#CE3B92", "#CE3B92", "#600838"),
            new Entry("PowderPink", "#CF8AB2", "#DB84A4", "#7B0E6E"),
            new Entry("Purple", "#7829E1", "#72138C", "#60073C"),
            new Entry("Red", "#A00D0D", "#D71421", "#432AB4"),
            new Entry("Sage", "#959D67", "#939F56", "#166545"),
            new Entry("Salmon", "#C37B7C", "#C57060", "#7D1C29"),
            new Entry("Terracotta", "#8D404D", "#A13C47", "#4F1E26"),
            new Entry("Turquoise", "#2FAACF", "#21B29D", "#9F499E"),
            new Entry("White", "#CCCCCC", "#D0BBAF", "#6A5176"),
            new Entry("Yellow", "#D2A626", "#D4A923", "#BC411F"),
        };

        // Hex 8 bit đổi qua float rồi lại: so khớp theo sai số nhỏ thay vì ==.
        private const float MatchEpsilon = 1.5f / 255f;

        /// <summary>Đổi bảng màu khối của tranh sang màu Shooter cho tắc kè; màu không có trong bảng giữ nguyên.</summary>
        public static Color[] ToShooterPalette(Color[] blockPalette)
        {
            if (blockPalette == null)
            {
                return System.Array.Empty<Color>();
            }

            Color[] result = new Color[blockPalette.Length];
            for (int i = 0; i < blockPalette.Length; i++)
            {
                int idx = IndexOf(blockPalette[i], byShooter: false);
                result[i] = idx >= 0 ? Entries[idx].ShooterBase : blockPalette[i];
            }

            return result;
        }

        /// <summary>Lấy màu vùng tối Shooter ứng với màu chính <paramref name="shooterBase"/>; <c>false</c> nếu không thuộc bảng.</summary>
        public static bool TryGetShooterShadow(Color shooterBase, out Color shadow)
        {
            int idx = IndexOf(shooterBase, byShooter: true);
            shadow = idx >= 0 ? Entries[idx].ShooterShadow : default;
            return idx >= 0;
        }

        private static int IndexOf(Color c, bool byShooter)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                Color e = byShooter ? Entries[i].ShooterBase : Entries[i].Block;
                if (Mathf.Abs(e.r - c.r) <= MatchEpsilon && Mathf.Abs(e.g - c.g) <= MatchEpsilon && Mathf.Abs(e.b - c.b) <= MatchEpsilon)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
