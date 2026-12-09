namespace SnackyGo.Core.Contracts
{
    /// <summary>Trạng thái 1 ván chơi. Chỉ Playing mới nhận thao tác của người chơi. Thêm trạng thái khi game cần (vd OutOfTime).</summary>
    public enum GameState
    {
        Playing,
        Paused, // popup mở giữa ván
        Won,
        Lost
    }
}
