using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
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

        /// <summary>Lấy lý do cụ thể chặn <paramref name="gecko"/> di chuyển (<see cref="StepBlock.None"/> nếu cho kéo).</summary>
        StepBlock GetMoveBlock(BoardModel board, Gecko gecko);

        /// <summary>Kiểm tra tắc kè <paramref name="gecko"/> có được phép vào lỗ bằng đầu mút <paramref name="end"/> hay không.</summary>
        bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end);

        /// <summary>Lấy lý do cụ thể chặn tắc kè <paramref name="gecko"/> vào lỗ bằng đầu mút <paramref name="end"/> (<see cref="StepBlock.None"/> nếu cho phép).</summary>
        StepBlock GetExitBlock(BoardModel board, Gecko gecko, GeckoEnd end);

        /// <summary>Kiểm tra lỗ <paramref name="hole"/> có đang mở theo luật của cơ chế hay không.</summary>
        bool IsHoleOpen(BoardModel board, Hole hole);

        /// <summary>Lấy lý do cụ thể chặn vào lỗ <paramref name="hole"/> (<see cref="StepBlock.None"/> nếu lỗ đang mở).</summary>
        StepBlock GetHoleBlock(BoardModel board, Hole hole);

        /// <summary>
        /// Cho phép cơ chế can thiệp khi đoạn cuối cùng của <paramref name="gecko"/> vừa vào lỗ và tắc kè sắp rời bảng
        /// (ví dụ tắc kè lồng nhau lộ lớp bên trong tại đúng các ô <paramref name="cellsBefore"/>).
        /// Trả về <c>true</c> kèm đoạn thay thế <paramref name="replacement"/> để giữ tắc kè lại trên bảng.
        /// </summary>
        bool TryKeepGeckoAfterLastExit(
            BoardModel board,
            Gecko gecko,
            IReadOnlyList<Cell> cellsBefore,
            out GeckoSegment replacement);

        /// <summary>Gọi sau mỗi bước di chuyển thường thành công của tắc kè.</summary>
        void OnStep(BoardModel board, Gecko gecko, GeckoEnd end);

        /// <summary>Gọi sau khi một đoạn tắc kè rời bảng vào lỗ.</summary>
        void OnGeckoExited(BoardModel board, Gecko gecko, ExitInfo info);

        /// <summary>Gọi sau mỗi lần bộ đếm lượt tăng (sau mỗi lần có tắc kè vào lỗ).</summary>
        void OnTurn(BoardModel board);

        /// <summary>Gọi khi tắc kè bị xóa thẳng khỏi bảng không qua lỗ (booster Xóa màu).</summary>
        void OnGeckoRemoved(BoardModel board, Gecko gecko);

        /// <summary>
        /// Xử lý booster Búa đánh vào ô <paramref name="cell"/>: phá ngay 1 lớp vật cản / trạng thái nếu có
        /// và trả về <c>true</c>; ngược lại không làm gì và trả về <c>false</c>.
        /// </summary>
        bool TryHammer(BoardModel board, Cell cell);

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
        public virtual StepBlock GetMoveBlock(BoardModel board, Gecko gecko)
        {
            return CanMove(board, gecko) ? StepBlock.None : StepBlock.GeckoCannotMove;
        }

        /// <inheritdoc />
        public virtual bool CanExit(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual StepBlock GetExitBlock(BoardModel board, Gecko gecko, GeckoEnd end)
        {
            return CanExit(board, gecko, end) ? StepBlock.None : StepBlock.GeckoCannotExit;
        }

        /// <inheritdoc />
        public virtual bool IsHoleOpen(BoardModel board, Hole hole)
        {
            return true;
        }

        /// <inheritdoc />
        public virtual StepBlock GetHoleBlock(BoardModel board, Hole hole)
        {
            return IsHoleOpen(board, hole) ? StepBlock.None : StepBlock.HoleClosed;
        }

        /// <inheritdoc />
        public virtual bool TryKeepGeckoAfterLastExit(
            BoardModel board,
            Gecko gecko,
            IReadOnlyList<Cell> cellsBefore,
            out GeckoSegment replacement)
        {
            replacement = default;
            return false;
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
        public virtual void OnGeckoRemoved(BoardModel board, Gecko gecko)
        {
        }

        /// <inheritdoc />
        public virtual bool TryHammer(BoardModel board, Cell cell)
        {
            return false;
        }

        /// <inheritdoc />
        public abstract IBoardMechanic Clone();
    }
}
