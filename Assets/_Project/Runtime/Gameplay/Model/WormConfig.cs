namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Tham số cấu hình cho mô phỏng tắc kè ăn pixel (<see cref="WormSim"/>) theo GDD mục 4.1.
    /// </summary>
    public sealed class WormConfig
    {
        /// <summary>Tốc độ bò cơ bản tính theo số ô mỗi giây (GDD 4.1 luật 10).</summary>
        public float Speed = 16f;

        /// <summary>Hệ số tăng tốc khi bò về khay và chui vào cửa (GDD 4.1 luật 10).</summary>
        public float ReturnSpeedMultiplier = 1.4f;

        /// <summary>Thời gian chờ tối đa (giây) khi bị thân con khác chắn và không có đường vòng (GDD 4.1 luật 4).</summary>
        public float WaitMax = 0.4f;

        /// <summary>Khoảng thời gian thử lại (giây) khi ô cửa đang bị thân con khác chắn (GDD 4.1 luật 12).</summary>
        public float DoorRetry = 0.1f;

        /// <summary>Chi phí cộng thêm khi tìm đường qua ô đang có thân tắc kè khác (GDD 4.1 luật 4).</summary>
        public int OtherBodyCost = 12;

        /// <summary>Chi phí cộng thêm cho các ô nằm trên đường sắp đi của tắc kè khác (GDD 4.1 luật 4).</summary>
        public int OtherPathCost = 3;

        /// <summary>Chi phí cộng thêm khi đi đè lên chính thân mình (GDD 4.1 luật 3, 4).</summary>
        public int OwnBodyCost = 1;

        /// <summary>Số bước sắp đi của tắc kè khác được tính vào chi phí tránh đường (GDD 4.1 luật 4).</summary>
        public int OtherPathLookahead = 6;

        /// <summary>Số đốt thân hiển thị tối đa trên tranh; số đếm pixel ăn vẫn chính xác (GDD 4.1 luật 6).</summary>
        public int MaxVisibleSegments = 18;

        /// <summary>Trọng số ưu tiên khoảng cách tới mép khung khi chọn pixel mục tiêu (GDD 3.1).</summary>
        public int EdgeWeight = 40;
    }
}
