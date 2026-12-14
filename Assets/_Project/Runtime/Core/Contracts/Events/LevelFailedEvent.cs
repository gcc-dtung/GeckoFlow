namespace SnackyGo.Core.Contracts
{
    /// <summary>Người chơi mất màn đang chơi (thua hẳn, bỏ màn, chơi lại giữa chừng): hệ tim trừ 1.</summary>
    public readonly struct LevelFailedEvent : IGameEvent
    {
    }
}
