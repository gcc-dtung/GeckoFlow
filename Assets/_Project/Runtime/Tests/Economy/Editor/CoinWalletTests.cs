using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using NUnit.Framework;

namespace SnackyGo.Features.Economy.Tests
{
    /// <summary>
    /// EditMode: kiểm thử <see cref="CoinWallet"/> (Add, TrySpend, Changed, startCoins, lưu section "economy")
    /// và <see cref="WinCoinReward"/> (thưởng coin khi thắng màn thường / khó).
    /// Chạy: Window → General → Test Runner → EditMode (lọc assembly SnackyGo.Tests).
    /// </summary>
    public class CoinWalletTests
    {
        [Test]
        public void Add_TangSoDuVaPhatEventChanged()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save);
            int eventCount = 0;
            int lastValue = -1;
            wallet.Changed += v =>
            {
                eventCount++;
                lastValue = v;
            };

            wallet.Add(50);
            wallet.Add(25);

            Assert.AreEqual(75, wallet.Coins);
            Assert.AreEqual(2, eventCount);
            Assert.AreEqual(75, lastValue);
        }

        [Test]
        public void Add_SoKhongDuong_KhongDoiSoDuVaKhongPhatEvent()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save, startCoins: 100);
            int eventCount = 0;
            wallet.Changed += _ => eventCount++;

            wallet.Add(0);
            wallet.Add(-20);

            Assert.AreEqual(100, wallet.Coins);
            Assert.AreEqual(0, eventCount);
        }

        [Test]
        public void TrySpend_DuCoin_TruDungVaPhatEvent()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save, startCoins: 100);
            int lastValue = -1;
            wallet.Changed += v => lastValue = v;

            bool ok = wallet.TrySpend(40);

            Assert.IsTrue(ok);
            Assert.AreEqual(60, wallet.Coins);
            Assert.AreEqual(60, lastValue);
        }

        [Test]
        public void TrySpend_ThieuCoinHoacKhongDuong_TraVeFalseKhongDoi()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save, startCoins: 50);
            int eventCount = 0;
            wallet.Changed += _ => eventCount++;

            Assert.IsFalse(wallet.TrySpend(51));
            Assert.IsFalse(wallet.TrySpend(0));
            Assert.IsFalse(wallet.TrySpend(-10));
            Assert.AreEqual(50, wallet.Coins);
            Assert.AreEqual(0, eventCount);
        }

        [Test]
        public void StartCoins_ChiCapMotLan_TieuHetKhongDuocCapLai()
        {
            var save = new JsonFileSaveService(null);
            var firstWallet = new CoinWallet(save, startCoins: 100);
            Assert.AreEqual(100, firstWallet.Coins);
            Assert.IsTrue(firstWallet.TrySpend(100));
            Assert.AreEqual(0, firstWallet.Coins);

            // Tải lại từ cùng save: không được tặng lại 100 coin khởi đầu.
            var reloadedWallet = new CoinWallet(save, startCoins: 100);
            Assert.AreEqual(0, reloadedWallet.Coins);
        }

        [Test]
        public void Save_GhiDungVaoSectionEconomy()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save);
            wallet.Add(250);
            wallet.TrySpend(70);

            EconomySave section = save.Get<EconomySave>(EconomySave.Key);
            Assert.AreEqual(180, section.coins);
            Assert.IsTrue(section.initialized);
        }

        [Test]
        public void WinCoinReward_ManThuongVaManKho_CongDungCoin()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save);
            using (new WinCoinReward(wallet, normalCoins: 20, hardCoins: 40))
            {
                EventBus<LevelCompletedEvent>.Raise(new LevelCompletedEvent(0, false));
                Assert.AreEqual(20, wallet.Coins);

                EventBus<LevelCompletedEvent>.Raise(new LevelCompletedEvent(4, true));
                Assert.AreEqual(60, wallet.Coins);
            }

            // Sau khi Dispose không còn cộng thêm.
            EventBus<LevelCompletedEvent>.Raise(new LevelCompletedEvent(1, false));
            Assert.AreEqual(60, wallet.Coins);
        }
    }
}
