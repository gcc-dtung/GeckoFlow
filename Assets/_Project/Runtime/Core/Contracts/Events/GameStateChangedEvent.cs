namespace SnackyGo.Core.Contracts
{
    /// <summary>Ván chơi đổi trạng thái (Playing / Paused / Won / Lost).</summary>
    public readonly struct GameStateChangedEvent : IGameEvent
    {
        public readonly GameState State;

        public GameStateChangedEvent(GameState state)
        {
            State = state;
        }
    }
}
