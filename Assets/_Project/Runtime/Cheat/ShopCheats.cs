#if !DISABLE_CHEATS
using SnackyGo.Features.Shop;

namespace SnackyGo.Game
{
    /// <summary>Tab "Shop" trong Cheat / Debug Panel: xóa lịch sử gói đã mua và cờ gỡ quảng cáo.</summary>
    public static class ShopCheats
    {
        public const string Tab = "Shop";

        public static void Register(CheatMenu menu, ShopService shop)
        {
            if (menu == null || shop == null)
            {
                return;
            }

            menu.Header(Tab, () => $"Gỡ quảng cáo (NoAds): {(shop.NoAds ? "BẬT" : "TẮT")}");
            menu.Button(Tab, "Xóa đã mua / NoAds", shop.ResetPurchases);
        }
    }
}
#endif
