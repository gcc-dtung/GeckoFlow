#if !DISABLE_CHEATS
using SnackyGo.Features.Economy;

namespace SnackyGo.Game
{
    /// <summary>Tab "Kinh tế" trong Cheat / Debug Panel: cộng 1.000 coin hoặc đặt coin về 0.</summary>
    public static class EconomyCheats
    {
        public const string Tab = "Kinh tế";

        public static void Register(CheatMenu menu, CoinWallet coins)
        {
            if (menu == null || coins == null)
            {
                return;
            }

            menu.Status(() => $"Coin: {coins.Coins}");

            menu.Header(Tab, () => $"Ví coin hiện có: {coins.Coins}");
            menu.Row(Tab,
                new CheatButton("+1.000 coin", () => coins.Add(1000)),
                new CheatButton("Về 0 coin", () => coins.Set(0)));
        }
    }
}
#endif
