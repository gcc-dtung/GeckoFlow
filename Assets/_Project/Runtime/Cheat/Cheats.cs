#if !DISABLE_CHEATS
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Cài cheat lúc mở game: GameBootstrap gọi <see cref="Install"/> cuối Awake (sau khi mọi service / component đã Init).
    /// Tạo <see cref="CheatMenu"/> mới, cho từng feature đăng ký tab của nó, rồi thêm các tab dùng chung (Hiệu năng / Âm & Rung / Save) (<see cref="CoreCheats"/>).
    ///
    /// Thêm cheat cho feature mới:
    /// 1. Tạo Runtime/Cheat/XxxCheats.cs (bọc trong #if !DISABLE_CHEATS), có hàm static Register(CheatMenu menu, ...).
    /// 2. Trong Register: menu.Status(...) thêm dòng trạng thái; menu.Header / Row / Button / Toggle / Picker / Note theo tab.
    /// 3. Gọi XxxCheats.Register(menu, ...) trong <see cref="Install"/> (tham số lấy từ GameServices / field của GameBootstrap).
    /// Cheat chỉ gọi API sẵn có của manager / service nên hiệu ứng, popup, save chạy như chơi thật.
    /// </summary>
    public static class Cheats
    {
        /// <summary>Service của game đang chạy (null trước khi cài).</summary>
        public static GameServices Services { get; private set; }

        public static void Install(GameServices services, GameBootstrap bootstrap)
        {
            Services = services;
            var menu = new CheatMenu();

            // Cheat của từng feature (tab theo thứ tự gọi), vd:
            // LevelCheats.Register(menu, services, levelManager);
            if (bootstrap != null && bootstrap.Gameplay != null)
            {
                GameplayCheats.Register(menu, bootstrap.Gameplay, bootstrap.MainMenu);
                if (services != null && services.Save != null)
                {
                    TutorialCheats.Register(menu, services.Save, bootstrap.Gameplay, bootstrap.ScreenFlow, bootstrap.MainMenu);
                }
            }

            if (services != null && services.Coins != null)
            {
                EconomyCheats.Register(menu, services.Coins);
                LivesCheats.Register(menu, bootstrap.Lives, bootstrap.Config.lifeRefillSeconds);
            }

            if (services != null && services.Shop != null)
            {
                ShopCheats.Register(menu, services.Shop);
            }

            CoreCheats.Register(menu, services);
            CheatMenu.Current = menu;
            Debug.Log("[Cheats] Đã cài Cheat Panel (bấm nhanh 3 lần góc trên trái / F1; Editor: Ctrl + Shift + D)");
        }
    }
}
#endif
