namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Luật tính sao thuần cho một ván chơi (GDD mục 7.2):
    /// thắng được 1 sao, +1 nếu không dùng booster, +1 nếu khay chưa từng đạt đủ ngưỡng ô bị chiếm cùng lúc.
    /// </summary>
    public static class StarRules
    {
        /// <summary>Số sao tối đa cho mỗi màn chơi.</summary>
        public const int MaxStars = 3;

        /// <summary>Ngưỡng số ô khay bị chiếm cùng lúc mặc định làm mất sao khay (4 ô mở mặc định).</summary>
        public const int DefaultTrayFullThreshold = 4;

        /// <summary>
        /// Tính số sao đạt được (0..3) từ kết quả ván chơi.
        /// </summary>
        /// <param name="won">Đúng nếu người chơi đã thắng màn.</param>
        /// <param name="usedBooster">Đúng nếu đã dùng ít nhất một booster trong ván.</param>
        /// <param name="maxTrayOccupied">Số ô khay bị chiếm đồng thời cao nhất từng ghi nhận trong ván.</param>
        /// <param name="trayFullThreshold">Ngưỡng đầy khay (mặc định 4): chạm tới hoặc vượt ngưỡng này thì mất 1 sao.</param>
        public static int Compute(
            bool won,
            bool usedBooster,
            int maxTrayOccupied,
            int trayFullThreshold = DefaultTrayFullThreshold)
        {
            if (!won)
            {
                return 0;
            }

            int stars = 1;
            if (!usedBooster)
            {
                stars++;
            }

            int clampedOccupied = maxTrayOccupied < 0 ? 0 : maxTrayOccupied;
            if (clampedOccupied < trayFullThreshold)
            {
                stars++;
            }

            return stars;
        }
    }
}
