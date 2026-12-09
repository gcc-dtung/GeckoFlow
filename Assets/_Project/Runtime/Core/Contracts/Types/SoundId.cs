namespace SnackyGo.Core.Contracts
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
        ChainBreak = 16,
        GeckoGrab = 17,
        GeckoStep = 18,
        MoveBlocked = 19,
        HoleDive = 20,
        TrayArrive = 21,
        PixelEat = 22,
        IceCrack = 23,
        IceBreak = 24,
        RockHit = 25,
        RockBreak = 26,
        SpawnerPop = 27,
        NestedReveal = 28,
        TrayFull = 29,

        // Màn chơi (tiếp, hết dải 10–29)
        RunnerArrive = 30
    }
}
