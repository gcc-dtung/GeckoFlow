#if !DISABLE_CHEATS
using SnackyGo.Features.Lives;

namespace SnackyGo.Game
{
    /// <summary>Cheat tim (chung tab "Kinh tế"): đặt 0 / đầy, tua đồng hồ hồi 1 lượt.</summary>
    public static class LivesCheats
    {
        public static void Register(CheatMenu menu, LivesService lives, int refillSeconds)
        {
            if (menu == null || lives == null)
            {
                return;
            }

            menu.Status(() => $"Tim: {lives.Current}/{lives.Max}");
            menu.Header(EconomyCheats.Tab, () => $"Tim: {lives.Current}/{lives.Max}, hồi sau {LivesService.FormatTime(lives.SecondsToNext)}");
            menu.Row(EconomyCheats.Tab,
                new CheatButton("Tim về 0", () => lives.DebugSet(0)),
                new CheatButton("Đầy tim", () => lives.DebugSet(lives.Max)),
                new CheatButton("Tua 1 lượt hồi", () => lives.DebugSkip(refillSeconds)));
        }
    }
}
#endif
