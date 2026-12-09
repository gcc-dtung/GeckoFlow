using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Loại lỗ trên bảng tắc kè.</summary>
    public enum HoleKind
    {
        /// <summary>Lỗ thường: nhận từng màu trong hàng đợi màu rồi biến mất khi hết màu.</summary>
        Normal,

        /// <summary>Lỗ vĩnh viễn: nhận một lần rồi đóng lại, giữ nguyên làm vật cản cố định tới hết màn.</summary>
        Permanent,
    }

    /// <summary>Trạng thái một lỗ trên bảng tắc kè.</summary>
    public sealed class Hole
    {
        /// <summary>Mã định danh duy nhất của lỗ trên bảng.</summary>
        public int Id { get; }

        /// <summary>Tọa độ ô đặt lỗ trên bảng.</summary>
        public Cell Cell { get; }

        /// <summary>Hàng đợi màu của lỗ; <c>Colors[0]</c> là màu hiện tại đang nhận.</summary>
        public List<int> Colors { get; }

        /// <summary>Loại lỗ (thường hay vĩnh viễn).</summary>
        public HoleKind Kind { get; }

        /// <summary>Đúng nếu lỗ đã biến mất khỏi bảng (ô trở thành ô trống đi qua được).</summary>
        public bool IsGone { get; internal set; }

        /// <summary>Đúng nếu lỗ vĩnh viễn đã được dùng một lần và không nhận thêm tắc kè nữa.</summary>
        public bool IsUsed { get; internal set; }

        /// <summary>Màu hiện tại của lỗ, hoặc -1 nếu không còn màu nào trong hàng đợi.</summary>
        public int CurrentColor => Colors.Count > 0 ? Colors[0] : -1;

        /// <summary>Khởi tạo lỗ tại ô <paramref name="cell"/> với hàng đợi màu và loại lỗ.</summary>
        internal Hole(int id, Cell cell, IEnumerable<int> colors, HoleKind kind)
        {
            if (colors == null)
            {
                throw new ArgumentNullException(nameof(colors));
            }

            Id = id;
            Cell = cell;
            Colors = new List<int>(colors);
            Kind = kind;
            IsGone = false;
            IsUsed = false;
        }

        private Hole(int id, Cell cell, List<int> colors, HoleKind kind, bool isGone, bool isUsed)
        {
            Id = id;
            Cell = cell;
            Colors = colors;
            Kind = kind;
            IsGone = isGone;
            IsUsed = isUsed;
        }

        /// <summary>Tạo bản sao độc lập của lỗ (sao chép sâu hàng đợi màu).</summary>
        public Hole Clone()
        {
            List<int> clonedColors = new List<int>(Colors.Count);
            for (int i = 0; i < Colors.Count; i++)
            {
                clonedColors.Add(Colors[i]);
            }

            return new Hole(Id, Cell, clonedColors, Kind, IsGone, IsUsed);
        }
    }
}
