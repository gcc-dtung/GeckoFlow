using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Một nước đi hoàn chỉnh đưa một đoạn tắc kè vào lỗ hợp lệ trên bảng (bước cuối trong <see cref="Path"/> là bước vào lỗ).
    /// </summary>
    public sealed class ExitMove
    {
        /// <summary>Mã định danh của tắc kè thực hiện nước đi.</summary>
        public int GeckoId;

        /// <summary>Đầu mút của tắc kè đi vào lỗ ở bước cuối cùng.</summary>
        public GeckoEnd End;

        /// <summary>Chuỗi các bước kéo từ trạng thái hiện tại tới lỗ (bước cuối bước vào lỗ).</summary>
        public List<MoveStep> Path;

        /// <summary>Mã định danh của lỗ được bước vào.</summary>
        public int HoleId;

        /// <summary>Chỉ số màu của đoạn tắc kè rời bảng.</summary>
        public int Color;

        /// <summary>Số pixel của đoạn tắc kè rời bảng.</summary>
        public int Value;

        /// <summary>Khởi tạo nước đi rỗng.</summary>
        public ExitMove()
        {
        }

        /// <summary>Khởi tạo nước đi vào lỗ với đầy đủ thông tin.</summary>
        public ExitMove(int geckoId, GeckoEnd end, List<MoveStep> path, int holeId, int color, int value)
        {
            GeckoId = geckoId;
            End = end;
            Path = path;
            HoleId = holeId;
            Color = color;
            Value = value;
        }
    }
}
