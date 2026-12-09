namespace SnackyGo.Core.Contracts
{
    /// <summary>Người chơi vừa thắng một màn thường (không phải Play-test).</summary>
    public readonly struct LevelCompletedEvent : IGameEvent
    {
        public readonly int LevelIndex;
        public readonly bool Hard;
        public readonly int Stars;

        public LevelCompletedEvent(int levelIndex, bool hard, int stars = 0)
        {
            LevelIndex = levelIndex;
            Hard = hard;
            Stars = stars;
        }
    }
}
