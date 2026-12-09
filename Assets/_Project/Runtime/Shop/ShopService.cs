using System;
using System.Collections.Generic;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Shop
{
    /// <summary>
    /// Xử lý mua gói Shop qua <see cref="IIAPService"/>: thành công thì cộng coin qua <see cref="ICoinWallet"/>,
    /// đánh dấu cờ gỡ quảng cáo và ghi danh sách gói mua 1 lần vào section "shop".
    /// Không tham chiếu trực tiếp feature Economy.
    /// </summary>
    public sealed class ShopService
    {
        private readonly ISaveService _save;
        private readonly ShopSave _data;
        private readonly ICoinWallet _wallet;
        private readonly IIAPService _iap;

        /// <summary>Phát ra sau khi trao quà thành công cho một gói.</summary>
        public event Action<ShopProduct> Purchased;

        /// <summary>Phát ra khi trạng thái sở hữu / noAds thay đổi (mua thành công hoặc reset bằng cheat).</summary>
        public event Action StateChanged;

        public ShopService(ISaveService save, ICoinWallet wallet, IIAPService iap)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _data = _save.Get<ShopSave>(ShopSave.Key);
            if (_data.purchased == null)
            {
                _data.purchased = new List<string>();
            }

            _wallet = wallet;
            _iap = iap;
        }

        /// <summary>Người chơi đã sở hữu quyền gỡ quảng cáo xen kẽ.</summary>
        public bool NoAds => _data.noAds;

        /// <summary>Kiểm tra gói có mã <paramref name="id"/> đã được mua hay chưa (dùng cho gói mua 1 lần).</summary>
        public bool IsOwned(string id)
        {
            if (string.IsNullOrEmpty(id) || _data.purchased == null)
            {
                return false;
            }

            return _data.purchased.Contains(id);
        }

        /// <summary>Kiểm tra có thể mua gói <paramref name="product"/> lúc này không (chặn mua lại gói 1 lần).</summary>
        public bool CanBuy(ShopProduct product)
        {
            if (product == null || string.IsNullOrEmpty(product.id))
            {
                return false;
            }

            if (product.IsOneTime && IsOwned(product.id))
            {
                return false;
            }

            if (product.kind == ShopProductKind.NoAds && _data.noAds)
            {
                return false;
            }

            return true;
        }

        /// <summary>Thực hiện mua gói <paramref name="product"/> qua IAP; thành công thì trao quà và gọi <paramref name="onDone"/>.</summary>
        public void Buy(ShopProduct product, Action<bool> onDone = null)
        {
            if (!CanBuy(product) || _iap == null)
            {
                onDone?.Invoke(false);
                return;
            }

            _iap.Purchase(product.id, ok =>
            {
                if (ok)
                {
                    Grant(product);
                }

                onDone?.Invoke(ok);
            });
        }

        /// <summary>Trao quà của gói (coin, gỡ quảng cáo, ghi nhận gói 1 lần).</summary>
        public void Grant(ShopProduct product)
        {
            if (product == null)
            {
                return;
            }

            if (product.coins > 0 && _wallet != null)
            {
                _wallet.Add(product.coins);
            }

            bool dirty = false;
            if (product.GrantsNoAds && !_data.noAds)
            {
                _data.noAds = true;
                dirty = true;
            }

            if (product.IsOneTime && !string.IsNullOrEmpty(product.id))
            {
                if (_data.purchased == null)
                {
                    _data.purchased = new List<string>();
                }

                if (!_data.purchased.Contains(product.id))
                {
                    _data.purchased.Add(product.id);
                    dirty = true;
                }
            }

            if (dirty)
            {
                _save.MarkDirty();
            }

            Debug.Log($"[ShopService] Đã trao gói '{product.id}' ({product.title})");
            Purchased?.Invoke(product);
            StateChanged?.Invoke();
        }

        /// <summary>Xóa toàn bộ trạng thái đã mua và cờ gỡ quảng cáo (dùng cho Cheat / Debug Panel).</summary>
        public void ResetPurchases()
        {
            _data.noAds = false;
            _data.purchased?.Clear();
            _save.MarkDirty();
            StateChanged?.Invoke();
        }
    }
}
