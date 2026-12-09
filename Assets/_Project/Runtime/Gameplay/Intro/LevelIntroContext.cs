namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Ngữ cảnh của màn chơi vừa nạp truyền cho các <see cref="ILevelIntro"/>:
    /// dữ liệu màn, model bảng hiện tại, chỉ số màn 0-based và cờ Play-test từ Level Editor.
    /// </summary>
    public readonly struct LevelIntroContext
    {
        /// <summary>Dữ liệu cấu hình của màn chơi vừa nạp.</summary>
        public readonly LevelData Level;

        /// <summary>Model bảng tắc kè đang chạy của màn.</summary>
        public readonly BoardModel Board;

        /// <summary>Chỉ số màn chơi 0-based (0 = màn 1).</summary>
        public readonly int LevelIndex;

        /// <summary>Đúng nếu đang chạy Play-test từ Level Editor (vẫn hiện intro / tutorial nhưng không lưu save).</summary>
        public readonly bool IsPlayTest;

        public LevelIntroContext(LevelData level, BoardModel board, int levelIndex, bool isPlayTest)
        {
            Level = level;
            Board = board;
            LevelIndex = levelIndex;
            IsPlayTest = isPlayTest;
        }
    }
}
