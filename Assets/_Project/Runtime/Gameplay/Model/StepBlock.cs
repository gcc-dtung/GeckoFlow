namespace SnackyGo.Features.Gameplay
{
    /// <summary>Lý do một bước di chuyển của tắc kè bị chặn trên bảng (hoặc không bị chặn).</summary>
    public enum StepBlock
    {
        /// <summary>Không bị chặn; bước đi hợp lệ.</summary>
        None,

        /// <summary>Ô đích nằm ngoài biên bảng.</summary>
        OutOfBounds,

        /// <summary>Ô đích không kề 4 hướng với đầu mút đang kéo.</summary>
        NotAdjacent,

        /// <summary>Ô đích là tường.</summary>
        Wall,

        /// <summary>Ô đích đang thuộc chính thân tắc kè đó.</summary>
        Self,

        /// <summary>Ô đích đang bị tắc kè khác chiếm giữ.</summary>
        Occupied,

        /// <summary>Ô đích có vật cản tĩnh từ cơ chế bảng.</summary>
        Obstacle,

        /// <summary>Ô đích là lỗ nhưng khác màu với đoạn đầu mút đang kéo.</summary>
        HoleWrongColor,

        /// <summary>Ô đích là lỗ đúng màu nhưng lỗ đang đóng hoặc đã dùng xong (lỗ vĩnh viễn).</summary>
        HoleClosed,

        /// <summary>Tắc kè hiện không được phép vào lỗ bằng đầu mút này.</summary>
        GeckoCannotExit,

        /// <summary>Khay đã đầy, không còn chỗ nhận thêm tắc kè.</summary>
        TrayFull,

        /// <summary>Tắc kè đã rời bảng hoặc đang bị cơ chế cấm di chuyển.</summary>
        GeckoCannotMove,

        /// <summary>Bị chặn bởi một luật cơ chế riêng khi đi vào ô.</summary>
        Mechanic,

        /// <summary>Tắc kè đang bị đóng băng nên không kéo được.</summary>
        GeckoFrozen,

        /// <summary>Tắc kè đang bị khóa bằng ổ khóa màu nên không kéo được.</summary>
        GeckoLocked,

        /// <summary>Lỗ đang bị đóng băng nên chưa vào được.</summary>
        HoleFrozen,

        /// <summary>Tắc kè đang bị giấu màu nên chưa được vào lỗ.</summary>
        GeckoHidden,

        /// <summary>Ô đích là sàn màu khác màu với đoạn đầu mút đang kéo.</summary>
        ColorFloor,
    }

    /// <summary>
    /// Kết quả kiểm tra hoặc thực thi một bước di chuyển của tắc kè trên <see cref="BoardModel"/>.
    /// </summary>
    public readonly struct StepResult
    {
        /// <summary>Lý do bị chặn; <see cref="StepBlock.None"/> nghĩa là bước đi hợp lệ.</summary>
        public readonly StepBlock Block;

        /// <summary>Đúng nếu bước đi hợp lệ đưa tắc kè chui vào lỗ.</summary>
        public readonly bool EntersHole;

        /// <summary>Mã lỗ tại ô đích nếu bước đi nhắm vào một lỗ đang hoạt động; ngược lại là -1.</summary>
        public readonly int HoleId;

        /// <summary>Chỉ số hướng di chuyển trong <see cref="Cell.Dirs4"/>; -1 nếu không xác định.</summary>
        public readonly int Dir;

        /// <summary>Đúng nếu bước đi không bị chặn.</summary>
        public bool Ok => Block == StepBlock.None;

        /// <summary>Khởi tạo kết quả bước đi với đầy đủ thông tin.</summary>
        public StepResult(StepBlock block, bool entersHole, int holeId, int dir)
        {
            Block = block;
            EntersHole = entersHole;
            HoleId = holeId;
            Dir = dir;
        }

        /// <summary>Tạo kết quả bước đi thường hợp lệ theo hướng <paramref name="dir"/>.</summary>
        public static StepResult Allowed(int dir)
        {
            return new StepResult(StepBlock.None, false, -1, dir);
        }

        /// <summary>Tạo kết quả bước đi hợp lệ đưa tắc kè vào lỗ <paramref name="holeId"/>.</summary>
        public static StepResult EnterHole(int holeId, int dir)
        {
            return new StepResult(StepBlock.None, true, holeId, dir);
        }

        /// <summary>Tạo kết quả bị chặn với lý do <paramref name="block"/>.</summary>
        public static StepResult Blocked(StepBlock block, int dir = -1, int holeId = -1)
        {
            return new StepResult(block, false, holeId, dir);
        }
    }
}
