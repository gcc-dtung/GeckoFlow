namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Giao diện mở rộng cho các cơ chế trên bảng tắc kè (băng, đá, khóa, sàn màu, cửa xoay…).
    /// Mỗi cơ chế cài đặt các điểm chặn và phản hồi vòng đời mà không cần thêm cờ vào <see cref="Gecko"/>.
    /// </summary>
    public interface IBoardMechanic
    {
        /// <summary>Kiểm tra cơ chế có chặn đầu mút <paramref name="end"/> của <paramref name="gecko"/> đi vào <paramref name="cell"/> theo hướng <paramref name="dir"/> hay không. Trả về <see cref="StepBlock.None"/> nếu cho phép.</summary>
        StepBlock CheckEnterCell(BoardModel board, Gecko gecko, GeckoEnd end, Cell cell, int dir);

        /// <summary>Kiểm tra ô <paramref name="cell"/> có bị vật cản tĩnh của cơ chế chặn hay không.</summary>
        bool IsCellBlocked(BoardModel board, Cell cell);

        /// <summary>Kiểm tra tắc kè <paramref name="gecko"/> có được phép kéo/di chuyển hay không.</summary>
        bool CanMove(BoardModel board, Gecko gecko);

        /// <summary>Kiểm tra tắc kè <paramref name="gecko"/> có được phép vào lỗ bằng đầu mút <paramref name="end"/> hay không.</summary>
        bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end);

        /// <summary>Kiểm tra lỗ <paramref name="hole"/> có đang mở theo luật của cơ chế hay không.</summary>
        bool IsHoleOpen(BoardModel board, Hole hole);

        /// <summary>Gọi sau mỗi bước di chuyển thường thành công của tắc kè.</summary>
        void OnStep(BoardModel board, Gecko gecko, GeckoEnd end);

        /// <summary>Gọi sau khi một đoạn tắc kè rời bảng vào lỗ.</summary>
        void OnGeckoExited(BoardModel board, Gecko gecko, ExitInfo info);

        /// <summary>Gọi sau mỗi lần bộ đếm lượt tăng (sau mỗi lần có tắc kè vào lỗ).</summary>
        void OnTurn(BoardModel board);

        /// <summary>Tạo bản sao độc lập của cơ chế để dùng khi nhân bản <see cref="BoardModel"/>.</summary>
        IBoardMechanic Clone();
    }

    /// <summary>
    /// Lớp cơ sở cho cơ chế bảng với mặc định cho phép mọi thao tác và không làm gì ở các hook vòng đời.
    /// </summary>
    public abstract class BoardMechanicBase : IBoardMechanic
    {
        /// <inheritdoc />
        public virtual StepBlock CheckEnterCell(BoardModel board, Gecko gecko, GeckoEnd end, Cell cell, int dir)
        {
            return StepBlock.None;
        }

        /// <inheritdoc />
        public virtual bool IsCellBlocked(BoardModel board, Cell cell)
        {
            return false;
        }

        /// <inheritdoc />
        public virtual bool CanMove(BoardModel board, Gecko gecko)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual bool IsHoleOpen(BoardModel board, Hole hole)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual void OnStep(BoardModel board, Gecko gecko, GeckoEnd end)
        {
        }

        /// <inheritdoc />
        public virtual void OnGeckoExited(BoardModel board, Gecko gecko, ExitInfo info)
        {
        }

        /// <inheritdoc />
        public virtual void OnTurn(BoardModel board)
        {
        }

        /// <inheritdoc />
        public abstract IBoardMechanic Clone();
    }
}
