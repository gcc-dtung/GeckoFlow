namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// 3 loại booster trong màn chơi theo thứ tự trái → phải trên dải booster (GDD mục 7.1).
    /// </summary>
    public enum BoosterType
    {
        /// <summary>Chui lỗ: đưa 1 tắc kè vào thẳng lỗ cùng màu gần nhất, lên khay như thường.</summary>
        Pull = 0,

        /// <summary>Xóa màu: mọi tắc kè một màu cùng màu trên bảng ăn ngay pixel của mình rồi biến mất.</summary>
        ClearColor = 1,

        /// <summary>+1 lỗ: mở thêm 1 ô khay trong màn (như nút +1 ở popup Khay đầy), bấm là dùng, không chọn mục tiêu. Giữ số 2 để lượt Búa cũ trong save chuyển sang.</summary>
        TraySlot = 2,
    }
}
