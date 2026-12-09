namespace SnackyGo.Core.Contracts
{
    /// <summary>Luồng màn hình chuyển giữa Main Menu và màn chơi.</summary>
    public readonly struct ScreenChangedEvent : IGameEvent
    {
        public readonly bool IsMenu;

        public ScreenChangedEvent(bool isMenu)
        {
            IsMenu = isMenu;
        }
    }
}
