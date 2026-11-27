namespace GeckoGo.Core.Contracts
{
    /// <summary>
    /// Tạm dừng / chạy tiếp ván đang chơi (popup của feature khác mở giữa ván). Gameplay cài đặt.
    /// </summary>
    public interface IGamePause
    {
        /// <summary>Ván đang Playing (người chơi thao tác được).</summary>
        bool IsPlaying { get; }

        /// <summary>Playing -> Paused (không làm gì nếu không Playing).</summary>
        void Pause();

        /// <summary>Paused -> Playing.</summary>
        void Resume();
    }
}
