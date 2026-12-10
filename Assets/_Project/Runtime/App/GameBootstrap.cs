using System;
using UnityEngine;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Economy;
using SnackyGo.Features.Gameplay;
using SnackyGo.Features.Settings;
using SnackyGo.Features.Shop;
using SnackyGo.Shared;

namespace SnackyGo.Game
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

        [Header("Gameplay")]
        [SerializeField] private GameplayController gameplay;
        [SerializeField] private GameplayUI gameplayUI;
        [SerializeField] private BoosterBar boosterBar;
        [SerializeField] private WinPopup winPopup;
        [SerializeField] private TrayFullPopup trayFullPopup;
        [SerializeField] private BoosterBuyPopup boosterBuyPopup;
        [SerializeField] private LosePopup losePopup;
        [SerializeField] private QuitLevelPopup quitLevelPopup;

        [Header("Tutorial")]
        [SerializeField] private LevelIntroSequencer introSequencer;
        [SerializeField] private MechanicIntro mechanicIntro;
        [SerializeField] private LevelTutorial levelTutorial;
        [SerializeField] private BoosterTutorial boosterTutorial;
        [SerializeField] private MechanicIntroPopup mechanicIntroPopup;
        [SerializeField] private TutorialView tutorialView;
        [SerializeField] private TutorialHand tutorialHand;

        [Header("Settings")]
        [SerializeField] private SettingsPopup settingsPopup;
        [SerializeField] private SettingsButton[] settingsButtons;

        [Header("Theme")]
        [SerializeField] private GameplayTheme gameplayTheme;
        [SerializeField] private ThemeToggleButton[] themeButtons;

        [Header("App / Menu")]
        [SerializeField] private ScreenFlow screenFlow;
        [SerializeField] private MainMenuNavigator mainMenu;
        [SerializeField] private NoticePopup noticePopup;
        [SerializeField] private LevelSelectPopup levelSelectPopup;

        [Header("Economy")]
        [SerializeField] private CoinHUD[] coinHuds;

        private WinCoinReward _winCoinReward;

        public GameServices Services { get; private set; }

        /// <summary>Config đang dùng (Cheat / Debug Panel đọc).</summary>
        public GameConfig Config => config;

        /// <summary>Bộ điều khiển màn chơi chính (Cheat / Debug Panel đọc).</summary>
        public GameplayController Gameplay => gameplay;

        /// <summary>Bộ điều phối chuyển giữa Menu và màn chơi.</summary>
        public ScreenFlow ScreenFlow => screenFlow;

        /// <summary>Bộ điều hướng 5 tab Main Menu.</summary>
        public MainMenuNavigator MainMenu => mainMenu;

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
            IIAPService iap = new FakeIAPService(config.iapSimulateSuccess);   // IAP giả lập theo GameConfig

            // Service của feature
            var coins = new CoinWallet(save, config.startCoins);
            _winCoinReward = new WinCoinReward(coins, config.winCoins, config.winCoinsHard);
            var shop = new ShopService(save, coins, iap);

            GameServices s = Services = new GameServices(save, clock, ads, iap, coins, shop);

            // Feature: Require(component)?.Init(...) theo thứ tự phụ thuộc
            if (config.levels == null)
            {
                Debug.LogError("[GameBootstrap] Thiếu LevelDatabase trong GameConfig (config.levels)", this);
            }

            Require(gameplay)?.Init(config.levels, mainCamera, save);
            Require(gameplayTheme)?.Init(save);
            if (themeButtons != null)
            {
                for (int i = 0; i < themeButtons.Length; i++)
                {
                    if (themeButtons[i] != null)
                    {
                        themeButtons[i].Init(save);
                    }
                }
            }
            if (gameplay != null)
            {
                Require(gameplayUI)?.Init(gameplay, screenFlow);
            }

            Require(boosterBuyPopup)?.Init(coins, ads, save);
            Require(boosterBar)?.Init(gameplay, save, coins, boosterBuyPopup);

            Require(winPopup)?.Init(coins, ads, screenFlow, config.winCoins, config.winCoinsHard);
            Require(losePopup)?.Init(gameplay);
            Require(trayFullPopup)?.Init(coins, ads, losePopup, config.traySlotCoinCost);
            Require(quitLevelPopup)?.Init(screenFlow, gameplay);

            Require(settingsPopup)?.Init(screenFlow, gameplay, screenFlow);
            if (settingsButtons != null)
            {
                for (int i = 0; i < settingsButtons.Length; i++)
                {
                    if (settingsButtons[i] != null)
                    {
                        settingsButtons[i].Init(screenFlow);
                    }
                }
            }

            Require(mechanicIntroPopup)?.Init(gameplay);
            Require(tutorialHand)?.Init(mainCamera, gameplay != null ? gameplay.Drag : null);

            if (config.mechanicInfos == null)
            {
                Debug.LogWarning("[GameBootstrap] Chưa gán MechanicInfoDatabase trong GameConfig (config.mechanicInfos): dùng 5 cơ chế mặc định", this);
            }

            Require(mechanicIntro)?.Init(save, config.mechanicInfos);
            Require(levelTutorial)?.Init(save, gameplay, mainCamera);
            Require(boosterTutorial)?.Init(save, boosterBar, tutorialView, tutorialHand);
            Require(introSequencer)?.Init(gameplay, new ILevelIntro[] { gameplay != null ? gameplay.PictureView : null, mechanicIntro, levelTutorial, boosterTutorial });

            if (noticePopup != null)
            {
                noticePopup.Init(gameplay);
            }

            Require(screenFlow)?.Init(gameplay, gameplayUI, iap, save, settingsPopup, quitLevelPopup);
            Require(levelSelectPopup)?.Init(config.levels, config.mechanicInfos, gameplay, screenFlow);

            Func<int> getCurrentLevelNumber = () => gameplay != null ? gameplay.SavedLevelIndex + 1 : 1;
            Require(mainMenu)?.Init(screenFlow, getCurrentLevelNumber, coins);

            if (coinHuds != null)
            {
                for (int i = 0; i < coinHuds.Length; i++)
                {
                    if (coinHuds[i] != null)
                    {
                        coinHuds[i].Init(coins);
                    }
                }
            }

#if !DISABLE_CHEATS
            Cheats.Install(s, this);
#endif
        }

        private void OnDestroy()
        {
            _winCoinReward?.Dispose();
            _winCoinReward = null;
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
