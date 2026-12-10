namespace SnackyGo.Core.Contracts
{
    /// <summary>Người chơi đổi theme màn chơi (sáng / tối), đã lưu vào SettingsSave.</summary>
    public readonly struct ThemeChangedEvent : IGameEvent
    {
        public readonly bool Light;

        public ThemeChangedEvent(bool light)
        {
            Light = light;
        }
    }
}
