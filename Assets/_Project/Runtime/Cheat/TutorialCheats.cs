#if !DISABLE_CHEATS
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;

namespace SnackyGo.Game
{
    /// <summary>
    /// Mục cheat cho tutorial và popup giới thiệu cơ chế (tab "Tutorial"):
    /// "Chơi lại tutorial" (xóa <see cref="TutorialSave"/>, về màn 0) và "Xem lại popup cơ chế" (xóa <c>seenMechanics</c>).
    /// </summary>
    public static class TutorialCheats
    {
        public const string Tab = "Tutorial";

        public static void Register(
            CheatMenu menu,
            ISaveService save,
            GameplayController gameplay,
            ScreenFlow screenFlow = null,
            MainMenuNavigator mainMenu = null)
        {
            if (menu == null || save == null)
            {
                return;
            }

            TutorialProgress progress = new TutorialProgress(save);

            menu.Header(Tab, () => FormatStatus(progress));
            menu.Row(
                Tab,
                new CheatButton(
                    "Chơi lại tutorial",
                    () => ReplayTutorial(progress, gameplay, screenFlow, mainMenu),
                    closePanel: true),
                new CheatButton(
                    "Xem lại popup cơ chế",
                    progress.ResetSeenMechanics));
        }

        private static void ReplayTutorial(
            TutorialProgress progress,
            GameplayController gameplay,
            ScreenFlow screenFlow,
            MainMenuNavigator mainMenu)
        {
            progress.ResetAll();

            if (gameplay != null)
            {
                gameplay.SetSavedLevel(0);
            }

            mainMenu?.RefreshHome();

            if (screenFlow != null)
            {
                screenFlow.EnterGame();
            }
            else if (gameplay != null)
            {
                gameplay.LoadLevel(0);
            }
        }

        private static string FormatStatus(TutorialProgress progress)
        {
            TutorialSave data = progress.Data;
            string doneText = data.tutorialDone ? "đã xong" : "chưa xong";
            int seenCount = data.seenMechanics != null ? data.seenMechanics.Count : 0;
            int doneLevels = data.completedTutorialLevels != null ? data.completedTutorialLevels.Count : 0;
            return $"Tutorial: {doneText} · Cơ chế đã xem: {seenCount} · Màn tutorial xong: {doneLevels}";
        }
    }
}
#endif
