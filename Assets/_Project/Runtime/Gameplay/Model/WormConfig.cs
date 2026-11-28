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

        /// <summary>Số đốt thân hiển thị tối đa trên tranh; số đếm pixel ăn vẫn chính xác (GDD 4.1 luật 6).</summary>
        public int MaxVisibleSegments = 18;

        /// <summary>Trọng số ưu tiên mép tranh khi chọn mục tiêu đầu tiên từ khay (GDD 3.1).</summary>
        public int EdgeWeight = 40;
    }
}
