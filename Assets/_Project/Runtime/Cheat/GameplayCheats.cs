#if !DISABLE_CHEATS
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;

namespace SnackyGo.Game
{
    /// <summary>
    /// Tab "Màn chơi" (chuyển màn, tiến trình) và "Trong ván" (thắng ngay, thêm ô khay, booster, ăn nhanh theo màu) của Cheat / Debug Panel (GDD mục 6.4).
    /// Đăng ký trước <see cref="CoreCheats"/> để nằm ở tab đầu.
    /// </summary>
    public static class GameplayCheats
    {
        public const string Tab = "Màn chơi";
        public const string PlayTab = "Trong ván";

        private const int MaxPaletteButtons = 8;
        private const int PaletteButtonsPerRow = 4;

        public static void Register(CheatMenu menu, GameplayController gameplay, MainMenuNavigator mainMenu = null)
        {
            menu.Status(() => FormatStatus(gameplay));

            menu.Header(Tab, () => FormatHeader(gameplay));
            menu.Row(Tab,
                new CheatButton("Màn trước", () => gameplay.LoadLevel(gameplay.CurrentLevelIndex - 1)),
                new CheatButton("Chơi lại", gameplay.Restart),
                new CheatButton("Màn sau", () => gameplay.LoadLevel(gameplay.CurrentLevelIndex + 1)));

            // Tiến trình màn (ProgressSave)
            menu.Header(Tab, () => FormatProgressHeader(gameplay));
            menu.Picker(
                Tab,
                "Đặt màn đang ở (1-based)",
                1,
                () => gameplay.LevelCount > 0 ? gameplay.LevelCount : 1,
                () => gameplay.SavedLevelIndex + 1,
                ("Đặt tiến trình", n =>
                {
                    gameplay.SetSavedLevel(n - 1);
                    mainMenu?.RefreshHome();
                }, false),
                ("Đặt & Chơi", n =>
                {
                    gameplay.SetSavedLevel(n - 1);
                    mainMenu?.RefreshHome();
                    gameplay.LoadSavedLevel();
                }, true));
            menu.Row(Tab,
                new CheatButton("Mở khóa mọi màn", () =>
                {
                    gameplay.UnlockAllLevels();
                    mainMenu?.RefreshHome();
                }),
                new CheatButton("Xóa sao", () =>
                {
                    gameplay.ClearStars();
                    mainMenu?.RefreshHome();
                }, confirm: "Xóa toàn bộ sao đã đạt?"));
            menu.Button(
                Tab,
                "Xóa tiến trình màn",
                () =>
                {
                    gameplay.ResetProgress();
                    mainMenu?.RefreshHome();
                },
                confirm: "Đặt lại tiến trình màn chơi về Màn 1?");

            menu.Header(PlayTab, "Thao tác nhanh");
            menu.Row(PlayTab,
                new CheatButton("Thắng ngay", gameplay.CheatWin, closePanel: true),
                new CheatButton("+1 ô khay", () => gameplay.CheatAddTraySlot()));
            menu.Button(PlayTab, "Booster +5 mỗi loại", () => AddBoosters(gameplay, 5));

            // Hàng nút ăn theo bảng màu của tranh hiện tại (tối đa 8 màu, nhãn đọc động theo tranh đang chơi).
            menu.Header(PlayTab, "Ăn pixel đang lộ theo màu");
            menu.When(() => gameplay.PaletteCount > 0, "Chưa nạp tranh.");
            for (int rowStart = 0; rowStart < MaxPaletteButtons; rowStart += PaletteButtonsPerRow)
            {
                int rowCount = MaxPaletteButtons - rowStart < PaletteButtonsPerRow
                    ? MaxPaletteButtons - rowStart
                    : PaletteButtonsPerRow;
                var buttons = new CheatButton[rowCount];
                for (int j = 0; j < rowCount; j++)
                {
                    int colorIndex = rowStart + j;
                    buttons[j] = new CheatButton(
                        () => FormatEatColorLabel(gameplay, colorIndex),
                        () => EatColorIfValid(gameplay, colorIndex));
                }

                menu.Row(PlayTab, buttons);
            }

            // Tab Tutorial (TutorialCheats thêm mục tutorial màn vào cùng tab)
            menu.Header(TutorialCheats.Tab, "Tutorial booster");
            menu.Button(TutorialCheats.Tab, "Reset tutorial booster", () => ResetBoosterTutorials(gameplay));
        }

        private static string FormatStatus(GameplayController gameplay)
        {
            if (gameplay.LevelCount <= 0)
            {
                return "Màn 0/0 · Chưa có dữ liệu";
            }

            return $"Màn {gameplay.CurrentLevelIndex + 1}/{gameplay.LevelCount} · {gameplay.LastOutcome} · Pixel còn: {gameplay.PixelsLeft}";
        }

        private static string FormatHeader(GameplayController gameplay)
        {
            if (gameplay.LevelCount <= 0)
            {
                return "Màn 0/0 · Kết quả: None · Pixel còn: 0";
            }

            return $"Màn {gameplay.CurrentLevelIndex + 1}/{gameplay.LevelCount} · Kết quả: {gameplay.LastOutcome} · Pixel còn: {gameplay.PixelsLeft}";
        }

        private static string FormatProgressHeader(GameplayController gameplay)
        {
            string highest = gameplay.HighestCompletedLevel >= 0
                ? $"Màn {gameplay.HighestCompletedLevel + 1}"
                : "chưa có";
            return $"Tiến trình: Màn {gameplay.SavedLevelIndex + 1} · Cao nhất đã thắng: {highest} · Sao: {gameplay.TotalStars}";
        }

        private static string FormatEatColorLabel(GameplayController gameplay, int colorIndex)
        {
            string key = gameplay.GetPaletteKey(colorIndex);
            return string.IsNullOrEmpty(key) ? $"Ăn màu [{colorIndex}]" : $"Ăn màu {key}";
        }

        private static void EatColorIfValid(GameplayController gameplay, int colorIndex)
        {
            if (colorIndex < gameplay.PaletteCount)
            {
                gameplay.CheatEatColor(colorIndex);
            }
        }

        private static void AddBoosters(GameplayController gameplay, int amount)
        {
            ISaveService save = Cheats.Services != null ? Cheats.Services.Save : null;
            if (save == null)
            {
                return;
            }

            BoosterSave data = save.Get<BoosterSave>(BoosterSave.Key);
            for (int i = 0; i < BoosterRules.Count; i++)
            {
                data.AddCount((BoosterType)i, amount);
            }

            save.MarkDirty();
            gameplay?.NotifyBoostersChanged();
        }

        private static void ResetBoosterTutorials(GameplayController gameplay)
        {
            ISaveService save = Cheats.Services != null ? Cheats.Services.Save : null;
            if (save == null)
            {
                return;
            }

            BoosterSave data = save.Get<BoosterSave>(BoosterSave.Key);
            data.ResetTutorials();
            save.MarkDirty();
            gameplay?.NotifyBoostersChanged();
        }
    }
}
#endif
