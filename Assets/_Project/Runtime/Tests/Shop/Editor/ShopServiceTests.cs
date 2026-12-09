using SnackyGo.Core.Foundation;
using SnackyGo.Features.Economy;
using NUnit.Framework;

namespace SnackyGo.Features.Shop.Tests
{
    /// <summary>
    /// EditMode: kiểm thử <see cref="ShopService"/> với <see cref="FakeIAPService"/> (giả lập thành công / thất bại):
    /// cộng coin đúng, gói 1 lần (NoAds, Starter) không mua lại được, thất bại không làm thay đổi trạng thái.
    /// </summary>
    public class ShopServiceTests
    {
        private static ShopProduct CoinPack(string id, int coins) => new ShopProduct
        {
            id = id,
            title = "Gói Coin",
            priceText = "22.000đ",
            kind = ShopProductKind.Coins,
            coins = coins
        };

        private static ShopProduct NoAdsPack() => new ShopProduct
        {
            id = "no_ads",
            title = "Gỡ quảng cáo",
            priceText = "49.000đ",
            kind = ShopProductKind.NoAds,
            coins = 0
        };

        private static ShopProduct StarterPack() => new ShopProduct
        {
            id = "starter",
            title = "Gói khởi đầu",
            priceText = "59.000đ",
            kind = ShopProductKind.Starter,
            coins = 1000
        };

        [Test]
        public void MuaGoiCoin_IapThanhCong_CongDungCoinVaMuaLaiDuoc()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save, startCoins: 100);
            var iap = new FakeIAPService(simulateSuccess: true);
            var shop = new ShopService(save, wallet, iap);
            ShopProduct pack = CoinPack("coins_s", 500);

            bool? firstResult = null;
            bool? secondResult = null;
            shop.Buy(pack, ok => firstResult = ok);
            shop.Buy(pack, ok => secondResult = ok);

            Assert.IsTrue(firstResult);
            Assert.IsTrue(secondResult);
            Assert.AreEqual(1100, wallet.Coins);
            Assert.IsFalse(shop.IsOwned("coins_s"));
            Assert.IsFalse(shop.NoAds);
        }

        [Test]
        public void MuaNoAds_IapThanhCong_BatNoAdsVaKhongChoMuaLai()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save);
            var iap = new FakeIAPService(simulateSuccess: true);
            var shop = new ShopService(save, wallet, iap);
            ShopProduct noAds = NoAdsPack();

            int purchasedCount = 0;
            shop.Purchased += _ => purchasedCount++;

            bool? first = null;
            bool? second = null;
            shop.Buy(noAds, ok => first = ok);
            shop.Buy(noAds, ok => second = ok);

            Assert.IsTrue(first);
            Assert.IsFalse(second);
            Assert.IsTrue(shop.NoAds);
            Assert.IsTrue(shop.IsOwned("no_ads"));
            Assert.AreEqual(1, purchasedCount);
        }

        [Test]
        public void MuaStarter_IapThanhCong_CongCoinBatNoAdsVaKhongChoMuaLai()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save, startCoins: 100);
            var iap = new FakeIAPService(simulateSuccess: true);
            var shop = new ShopService(save, wallet, iap);
            ShopProduct starter = StarterPack();

            bool? first = null;
            bool? second = null;
            shop.Buy(starter, ok => first = ok);
            shop.Buy(starter, ok => second = ok);

            Assert.IsTrue(first);
            Assert.IsFalse(second);
            Assert.AreEqual(1100, wallet.Coins);
            Assert.IsTrue(shop.NoAds);
            Assert.IsTrue(shop.IsOwned("starter"));
        }

        [Test]
        public void MuaGoi_IapThatBai_KhongDoiCoinNoAdsHoacOwned()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save, startCoins: 100);
            var iap = new FakeIAPService(simulateSuccess: false);
            var shop = new ShopService(save, wallet, iap);

            int failedCount = 0;
            iap.PurchaseFailed += (_, __) => failedCount++;

            bool? starterOk = null;
            bool? coinOk = null;
            shop.Buy(StarterPack(), ok => starterOk = ok);
            shop.Buy(CoinPack("coins_m", 1200), ok => coinOk = ok);

            Assert.IsFalse(starterOk);
            Assert.IsFalse(coinOk);
            Assert.AreEqual(2, failedCount);
            Assert.AreEqual(100, wallet.Coins);
            Assert.IsFalse(shop.NoAds);
            Assert.IsFalse(shop.IsOwned("starter"));
        }

        [Test]
        public void ResetPurchases_XoaNoAdsVaDanhSachDaMua()
        {
            var save = new JsonFileSaveService(null);
            var wallet = new CoinWallet(save);
            var iap = new FakeIAPService(simulateSuccess: true);
            var shop = new ShopService(save, wallet, iap);

            shop.Buy(StarterPack());
            Assert.IsTrue(shop.NoAds);
            Assert.IsTrue(shop.IsOwned("starter"));

            shop.ResetPurchases();

            Assert.IsFalse(shop.NoAds);
            Assert.IsFalse(shop.IsOwned("starter"));
            Assert.IsTrue(shop.CanBuy(StarterPack()));
        }
    }
}
