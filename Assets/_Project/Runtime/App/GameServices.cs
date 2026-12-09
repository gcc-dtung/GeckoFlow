using SnackyGo.Core.Foundation;
using SnackyGo.Features.Economy;
using SnackyGo.Features.Shop;

namespace SnackyGo.Game
{
    /// <summary>
    /// Các service dùng chung GameBootstrap tạo 1 lần lúc mở game (C# thuần, không MonoBehaviour).
    /// Feature không giữ class này: Bootstrap chỉ truyền phần mỗi feature cần qua Init. Cheat / Debug Panel đọc ở đây.
    /// Thêm service của feature (ví, kho, hồ sơ...): thêm property và tạo trong constructor (hoặc gán sau nếu cần component scene).
    /// </summary>
    public sealed class GameServices
    {
        public JsonFileSaveService Save { get; }
        public TrustedClockService Clock { get; }
        public IAdsService Ads { get; }
        public IIAPService Iap { get; }
        public CoinWallet Coins { get; }
        public ShopService Shop { get; }

        public GameServices(JsonFileSaveService save, TrustedClockService clock, IAdsService ads, IIAPService iap)
            : this(save, clock, ads, iap, null, null)
        {
        }

        public GameServices(
            JsonFileSaveService save,
            TrustedClockService clock,
            IAdsService ads,
            IIAPService iap,
            CoinWallet coins,
            ShopService shop)
        {
            Save = save;
            Clock = clock;
            Ads = ads;
            Iap = iap;
            Coins = coins;
            Shop = shop;
        }
    }
}
