using System;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Kết quả đánh giá trạng thái thắng / thua hiện tại của màn chơi (GDD mục 2.2).</summary>
    public enum GameOutcome
    {
        /// <summary>Chưa kết thúc (hoặc mô phỏng vẫn đang bận).</summary>
        None,

        /// <summary>Thắng: tranh đã sạch pixel và khay đã trống.</summary>
        Won,

        /// <summary>Thua do khay đầy và không có tắc kè nào trên khay còn ăn được pixel đang lộ.</summary>
        TrayFull,

        /// <summary>Hết đường đi: bảng không còn nước đi vào lỗ và không có tắc kè nào trên khay còn ăn được.</summary>
        NoMoves,

        /// <summary>Thua do hết giờ (timer đếm ngược về 0 khi tranh chưa sạch, GDD 2.3).</summary>
        TimeUp,
    }

    /// <summary>
    /// Đánh giá điều kiện thắng / thua cốt lõi của màn chơi từ các model thuần (GDD mục 2.2).
    /// </summary>
    public static class GameRules
    {
        /// <summary>
        /// Đánh giá trạng thái màn chơi theo thứ tự ưu tiên:
        /// đang bận (<paramref name="simBusy"/>) → <see cref="GameOutcome.Won"/> → còn tắc kè trên khay ăn được →
        /// <see cref="GameOutcome.TrayFull"/> → <see cref="GameOutcome.NoMoves"/> → <see cref="GameOutcome.None"/>.
        /// </summary>
        public static GameOutcome Evaluate(BoardModel board, PictureModel picture, TrayModel tray, bool simBusy, WormSim sim = null)
        {
            if (board == null)
            {
                throw new ArgumentNullException(nameof(board));
            }

            if (picture == null)
            {
                throw new ArgumentNullException(nameof(picture));
            }

            if (tray == null)
            {
                throw new ArgumentNullException(nameof(tray));
            }

            if (simBusy)
            {
                return GameOutcome.None;
            }

            if (picture.PixelsLeft == 0 && tray.IsEmpty)
            {
                return GameOutcome.Won;
            }

            bool canEat = sim != null ? sim.CanAnyHomeWormEat() : HasExposedMatch(picture, tray);
            if (canEat)
            {
                return GameOutcome.None;
            }

            if (tray.IsFull)
            {
                return GameOutcome.TrayFull;
            }

            if (!MoveFinder.HasAnyExit(board))
            {
                return GameOutcome.NoMoves;
            }

            return GameOutcome.None;
        }

        private static bool HasExposedMatch(PictureModel picture, TrayModel tray)
        {
            foreach (TraySlot slot in tray.Slots)
            {
                if (slot.IsOccupied && slot.Remaining > 0 && picture.CountExposed(slot.Color) > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
