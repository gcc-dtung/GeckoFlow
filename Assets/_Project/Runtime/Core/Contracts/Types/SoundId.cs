namespace GeckoGo.Core.Contracts
{
    /// <summary>
    /// Các âm thanh của game. Clip gán trong AudioDatabase (mỗi âm nhiều clip thì phát ngẫu nhiên).
    /// Thêm âm mới: thêm giá trị ở đây (giữ số cũ, không đánh lại số vì asset lưu theo số), rồi gán clip trong AudioDatabase.
    /// Quy ước dải số: 1–9 UI, 10–29 màn chơi, 30+ theo feature.
    /// </summary>
    public enum SoundId
    {
        None = 0,

        // UI
        Click = 1,
        PopupOpen = 2,
        PopupClose = 3,
        Reward = 4,
        Coin = 5,

        // Màn chơi
        LevelStart = 10,
        Win = 11,
        Lose = 12,
        StarEarn = 13,
        KeyInsert = 14,
        LockOpen = 15,
        ChainBreak = 16
    }
}
