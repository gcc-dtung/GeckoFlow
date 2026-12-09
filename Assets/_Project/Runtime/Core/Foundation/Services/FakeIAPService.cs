using System;
using UnityEngine;

namespace SnackyGo.Core.Foundation
{
    /// <summary>
    /// IAP giả lập khi chưa tích hợp SDK thanh toán thật (Google Play Billing / App Store / Unity IAP).
    /// Mặc định (<c>simulateSuccess = false</c>): luôn thất bại và phát <see cref="PurchaseFailed"/>.
    /// Khi <c>simulateSuccess = true</c> (chỉ để test): luôn thành công và phát <see cref="PurchaseSucceeded"/>.
    /// </summary>
    public sealed class FakeIAPService : IIAPService
    {
        private readonly bool _simulateSuccess;

        public event Action<string, string> PurchaseFailed;
        public event Action<string> PurchaseSucceeded;

        public FakeIAPService() : this(false)
        {
        }

        public FakeIAPService(bool simulateSuccess)
        {
            _simulateSuccess = simulateSuccess;
        }

        public bool IsInitialized => _simulateSuccess;

        public void Purchase(string productId, Action<bool> onDone = null)
        {
            if (_simulateSuccess)
            {
                Debug.Log($"[IAP] (giả lập) mua thành công '{productId}'");
                PurchaseSucceeded?.Invoke(productId);
                onDone?.Invoke(true);
                return;
            }

            Debug.Log($"[IAP] Mua '{productId}': chưa có SDK thanh toán -> thất bại");
            PurchaseFailed?.Invoke(productId, "Purchase Failed!");
            onDone?.Invoke(false);
        }
    }
}
