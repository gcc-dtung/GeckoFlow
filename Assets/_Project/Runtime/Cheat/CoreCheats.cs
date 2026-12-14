#if !DISABLE_CHEATS
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using SnackyGo.Core.Foundation;

namespace SnackyGo.Game
{
    /// <summary>
    /// 3 tab dùng chung mọi game: Hiệu năng (FPS, tốc độ game), Âm & Rung, Save (lưu, IAP giả lập, xóa dữ liệu).
    /// Luôn đăng ký sau cùng nên nằm ở tab cuối.
    /// </summary>
    public static class CoreCheats
    {
        public const string PerfTab = "Hiệu năng";
        public const string FeelTab = "Âm & Rung";
        public const string SaveTab = "Save";

        private static readonly int[] FpsOptions = { 30, 60, 90, 120 };
        private static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f };

        public static void Register(CheatMenu menu, GameServices services)
        {
            // FPS
            menu.Header(PerfTab, () => $"FPS mục tiêu: {(FrameRateSetup.TargetFps > 0 ? FrameRateSetup.TargetFps.ToString() : "mặc định")} · đang chạy {CheatPanel.Fps:0}");
            menu.Row(PerfTab, Array.ConvertAll(FpsOptions, fps => new CheatButton(fps.ToString(), () => FrameRateSetup.Apply(fps))));
            menu.Row(PerfTab, new CheatButton(() => CheatPanel.ShowFps ? "Ẩn bộ đếm FPS" : "Hiện bộ đếm FPS", () => CheatPanel.ShowFps = !CheatPanel.ShowFps));

            // Tốc độ
            menu.Header(PerfTab, () => $"Tốc độ game: x{Time.timeScale:0.##}");
            menu.Row(PerfTab, Array.ConvertAll(Speeds, s => new CheatButton("x" + s, () => Time.timeScale = s)));
            menu.Note(PerfTab, () => "Popup / hiệu ứng UI chạy theo thời gian thực nên không đổi tốc độ.");

            // Rung: 3 nút 1 hàng cho vừa màn điện thoại
            menu.Header(FeelTab, "Thử rung");
            menu.Note(FeelTab, () => $"{Haptics.Status}\nĐã gọi rung: {Haptics.PlayCount} lần · cách rung lần cuối: {Haptics.LastMethod}" +
                                 (string.IsNullOrEmpty(Haptics.LastError) ? "" : $"\nLỗi: {Haptics.LastError}"));
            var types = (HapticType[])Enum.GetValues(typeof(HapticType));
            for (int i = 0; i < types.Length; i += 3)
            {
                int count = Mathf.Min(3, types.Length - i);
                var row = new CheatButton[count];
                for (int j = 0; j < count; j++)
                {
                    HapticType type = types[i + j];
                    row[j] = new CheatButton(type.ToString(), () => Haptics.Play(type)); // gọi thẳng, bỏ qua cài đặt Rung
                }
                menu.Row(FeelTab, row);
            }
            menu.Row(FeelTab,
                new CheatButton("Rung dài (kiểu cũ)", Haptics.PlayLegacy),
                new CheatButton(() => $"Cài đặt Rung: {(AudioManager.VibrateOn ? "BẬT" : "TẮT")}", () => AudioManager.VibrateOn = !AudioManager.VibrateOn));

            // Âm thanh
            menu.Header(FeelTab, "Âm thanh");
            menu.Row(FeelTab,
                new CheatButton(() => $"Nhạc: {(AudioManager.MusicOn ? "BẬT" : "TẮT")}", () => AudioManager.MusicOn = !AudioManager.MusicOn),
                new CheatButton(() => $"Âm: {(AudioManager.SoundOn ? "BẬT" : "TẮT")}", () => AudioManager.SoundOn = !AudioManager.SoundOn));

            // Save
            menu.Header(SaveTab, "Save");
            menu.Row(SaveTab,
                new CheatButton("Lưu save ngay", () => SaveNow(services)),
                new CheatButton("Thử mua IAP", () => services.Iap.Purchase("debug_test_pack")));
            menu.Button(SaveTab, "Xóa hết dữ liệu, chơi lại từ đầu", () => WipeAllData(services), closePanel: true,
                confirm: "Xóa toàn bộ save (tiến trình, tiền, cài đặt...) rồi chạy lại game?");
        }

        public static void SaveNow(GameServices services)
        {
            services.Save.MarkDirty();
            services.Save.SaveNow();
        }

        /// <summary>
        /// Xóa toàn bộ dữ liệu người chơi (save.json + bản tạm / backup) rồi nạp lại scene: game chạy lại như lần đầu cài.
        /// Object của scene cũ giữ section cũ nhưng service đã quên chúng nên không ghi đè lại được.
        /// </summary>
        public static void WipeAllData(GameServices services)
        {
            services.Save.Delete();
            Debug.Log("[Cheats] Đã xóa toàn bộ dữ liệu, chơi lại từ đầu");
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
#endif
