namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Thông tin về một đoạn tắc kè vừa chui vào lỗ thành công (dùng cho sự kiện, cơ chế và phần View).
    /// </summary>
    public readonly struct ExitInfo
    {
        /// <summary>Mã định danh của tắc kè vừa có đoạn rời bảng.</summary>
        public readonly int GeckoId;

        /// <summary>Chỉ số màu của đoạn vừa vào lỗ.</summary>
        public readonly int Color;

        /// <summary>Số pixel của đoạn vừa vào lỗ.</summary>
        public readonly int Value;

        /// <summary>Đầu mút của tắc kè đã đi vào lỗ.</summary>
        public readonly GeckoEnd End;

        /// <summary>Mã định danh của lỗ đã nhận tắc kè.</summary>
        public readonly int HoleId;

        /// <summary>Tọa độ ô của lỗ đã nhận tắc kè.</summary>
        public readonly Cell HoleCell;

        /// <summary>Các ô của đoạn vừa vào lỗ, sắp xếp từ đầu mút bước vào lỗ đi dần vào phía trong thân.</summary>
        public readonly Cell[] Cells;

        /// <summary>Khởi tạo thông tin một lần đoạn tắc kè rời bảng vào lỗ.</summary>
        public ExitInfo(int geckoId, int color, int value, GeckoEnd end, int holeId, Cell holeCell, Cell[] cells)
        {
            GeckoId = geckoId;
            Color = color;
            Value = value;
            End = end;
            HoleId = holeId;
            HoleCell = holeCell;
            Cells = cells;
        }
    }
}
