namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Luật thuần kiểm tra trạng thái mở khóa của từng ô trong popup Chọn màn (GDD mục 8.3).
    /// </summary>
    public static class LevelSelectRules
    {
        /// <summary>
        /// Kiểm tra màn tại chỉ số <paramref name="index"/> (0-based) đã mở khóa hay chưa
        /// dựa trên chỉ số màn cao nhất đã thắng <paramref name="highestCompleted"/> (-1 khi chưa thắng màn nào).
        /// Màn mở khi <c>index &lt;= highestCompleted + 1</c> (màn 0 luôn mở).
        /// </summary>
        public static bool IsUnlocked(int index, int highestCompleted)
        {
            if (index < 0)
            {
                return false;
            }

            int normalizedHighest = highestCompleted < -1 ? -1 : highestCompleted;
            return index - 1 <= normalizedHighest;
        }
    }
}
