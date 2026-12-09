using System;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Economy
{
    /// <summary>
    /// Ví coin của người chơi (lưu ở section "economy"). GameBootstrap tạo một instance và truyền qua Init
    /// (feature khác nhận <see cref="ICoinWallet"/>).
    /// </summary>
    public sealed class CoinWallet : ICoinWallet
    {
        private readonly ISaveService _save;
        private readonly EconomySave _data;

        /// <summary>Phát ra mỗi khi số coin thay đổi (tham số: số coin mới).</summary>
        public event Action<int> Changed;

        public CoinWallet(ISaveService save, int startCoins = 0)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _data = _save.Get<EconomySave>(EconomySave.Key);

            // Chỉ cấp coin khởi đầu 1 lần cho người chơi mới (tránh cấp lại khi người chơi tiêu về 0).
            if (!_data.initialized)
            {
                _data.initialized = true;
                if (_data.coins <= 0 && startCoins > 0)
                {
                    _data.coins = startCoins;
                }

                if (startCoins > 0)
                {
                    _save.MarkDirty();
                }
            }
        }

        /// <summary>Số coin hiện có trong ví.</summary>
        public int Coins => _data.coins;

        /// <summary>Cộng thêm <paramref name="amount"/> coin (bỏ qua nếu ≤ 0).</summary>
        public void Add(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            SetInternal(_data.coins + amount);
        }

        /// <summary>Trừ <paramref name="amount"/> coin nếu đủ số dư; trả về <c>false</c> nếu amount ≤ 0 hoặc không đủ.</summary>
        public bool TrySpend(int amount)
        {
            if (amount <= 0 || _data.coins < amount)
            {
                return false;
            }

            SetInternal(_data.coins - amount);
            return true;
        }

        /// <summary>Đặt trực tiếp số coin về <paramref name="amount"/> (kẹp ≥ 0, dùng cho Cheat / Debug Panel).</summary>
        public void Set(int amount)
        {
            int clamped = Mathf.Max(0, amount);
            if (_data.coins == clamped)
            {
                return;
            }

            SetInternal(clamped);
        }

        private void SetInternal(int nextValue)
        {
            _data.coins = Mathf.Max(0, nextValue);
            _save.MarkDirty();
            Changed?.Invoke(_data.coins);
        }
    }
}
