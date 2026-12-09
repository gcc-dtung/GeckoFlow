namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Một bước di chuyển đơn lẻ của tắc kè trên bảng: kéo đầu mút <see cref="End"/> sang ô <see cref="Target"/>.
    /// </summary>
    public readonly struct MoveStep
    {
        /// <summary>Đầu mút của tắc kè thực hiện bước đi (đầu hoặc đuôi).</summary>
        public readonly GeckoEnd End;

        /// <summary>Ô đích mà đầu mút bước vào.</summary>
        public readonly Cell Target;

        /// <summary>Khởi tạo một bước di chuyển.</summary>
        public MoveStep(GeckoEnd end, Cell target)
        {
            End = end;
            Target = target;
        }
    }
}
