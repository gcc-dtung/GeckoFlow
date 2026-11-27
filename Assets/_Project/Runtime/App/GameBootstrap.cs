using System;
using UnityEngine;
using GeckoGo.Core.Foundation;

namespace GeckoGo.Game
{
    /// <summary>
    /// Composition root (UnityCodingGuidelines 4.5): nơi duy nhất tạo service và nối feature với nhau, chạy trước mọi script khác.
    /// Thứ tự: save -> settings, đồng hồ, quảng cáo, IAP -> service của feature -> Init từng component -> cheat.
    /// Tham chiếu tới component trong scene do GameBootstrapCollector (Editor) tự điền khi lưu scene / vào Play,
    /// lúc chạy không tìm gì.
    /// Thêm feature: khai báo [SerializeField] cho component của nó (nhóm theo Header), rồi gọi Require(x)?.Init(...) trong Awake.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Config (asset)")]
        [SerializeField] private GameConfig config;

        [Header("Scene")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private SaveRunner saveRunner;
        [SerializeField] private TrustedClockRunner clockRunner;

        // [Header("Gameplay")] ... component của từng feature đặt ở đây

        public GameServices Services { get; private set; }

        /// <summary>Config đang dùng (Cheat / Debug Panel đọc).</summary>
        public GameConfig Config => config;

        private void Awake()
        {
            if (config == null)
            {
                Debug.LogError("[GameBootstrap] Thiếu GameConfig (Data/Config/GameConfig): dùng mặc định", this);
                config = ScriptableObject.CreateInstance<GameConfig>();
            }

            // Core / Foundation
            var save = new JsonFileSaveService(JsonFileSaveService.DefaultPath);
            save.AttachRunner(Require(saveRunner));
            AudioManager.InitSettings(save);
            var clock = new TrustedClockService(save, Require(clockRunner));
            clock.RequestSync(true);
            IAdsService ads = new FakeAdsService(config.adsSimulatedDuration); // chưa có SDK quảng cáo
            IIAPService iap = new FakeIAPService(); // chưa có SDK thanh toán

            GameServices s = Services = new GameServices(save, clock, ads, iap);

            // Feature: Require(component)?.Init(...) theo thứ tự phụ thuộc

#if !DISABLE_CHEATS
            Cheats.Install(s, this);
#endif
        }

        private void OnDestroy()
        {
            (Services?.Ads as IDisposable)?.Dispose(); // hủy quảng cáo giả lập đang chờ
        }

        /// <summary>Thiếu thì báo lỗi và trả về null thật (object Unity đã hủy là "null giả", ?. không chặn được).</summary>
        private T Require<T>(T component) where T : Component
        {
            if (component == null)
            {
                Debug.LogError($"[GameBootstrap] Thiếu tham chiếu {typeof(T).Name}: lưu scene (Ctrl+S) để tự điền lại", this);
                return null;
            }
            return component;
        }
    }
}
