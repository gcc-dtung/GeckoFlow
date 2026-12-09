using System;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Features.Economy
{
    /// <summary>
    /// Lắng nghe <see cref="LevelCompletedEvent"/> để thưởng coin vào ví theo mức khó màn chơi (GDD 7.3).
    /// GameBootstrap tạo và gọi <see cref="Dispose"/> trong OnDestroy.
    /// </summary>
    public sealed class WinCoinReward : IDisposable
    {
        private readonly ICoinWallet _wallet;
        private readonly int _normalCoins;
        private readonly int _hardCoins;
        private bool _disposed;

        public WinCoinReward(ICoinWallet wallet, int normalCoins, int hardCoins)
        {
            _wallet = wallet;
            _normalCoins = normalCoins;
            _hardCoins = hardCoins;
            EventBus<LevelCompletedEvent>.Subscribe(OnLevelCompleted);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            EventBus<LevelCompletedEvent>.Unsubscribe(OnLevelCompleted);
        }

        private void OnLevelCompleted(LevelCompletedEvent evt)
        {
            if (_wallet == null)
            {
                return;
            }

            int reward = evt.Hard ? _hardCoins : _normalCoins;
            if (reward > 0)
            {
                _wallet.Add(reward);
            }
        }
    }
}
