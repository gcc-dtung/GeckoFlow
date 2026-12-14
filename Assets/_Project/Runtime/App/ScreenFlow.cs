using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using SnackyGo.Features.Gameplay;
using SnackyGo.Features.Settings;
using SnackyGo.Shared;
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Điều phối chuyển giữa Main Menu và màn chơi, đồng thời cài <see cref="IScreenNavigator"/> và <see cref="IMenuPopups"/>.
    /// - Mở game: nếu có màn Play-test đang chờ (hoặc GameplayController đã ở chế độ Play-test) thì vào thẳng màn chơi;
    ///   ngược lại mở Main Menu.
    /// - Nghe <see cref="HomeRequestedEvent"/> để về Menu, <see cref="ShopOpenRequestedEvent"/> để mở tab Shop,
    ///   và <see cref="IIAPService.PurchaseFailed"/> để mở <see cref="NoticePopup"/> ("Purchase failed").
    /// </summary>
    public class ScreenFlow : MonoBehaviour, IScreenNavigator, IMenuPopups
    {
        private const string PurchaseFailedTitle = "Oops!";
        private const string PurchaseFailedMessage = "Purchase failed";

        [SerializeField] private GameObject menuCanvas;
        [SerializeField] private GameObject hudCanvas;
        [SerializeField] private MainMenuNavigator navigator;
        [SerializeField] private NoticePopup noticePopup;
        [SerializeField] private LevelSelectPopup levelSelectPopup;
        [SerializeField] private SettingsPopup settingsPopup;
        [SerializeField] private QuitLevelPopup quitLevelPopup;
        [SerializeField] private bool startInMenu = true;

        private GameplayController _gameplay;
        private GameplayUI _gameplayUI;
        private IIAPService _iap;
        private ILivesGate _lives;
        private TutorialSave _tutorialSave;
        private bool _subscribed;

        /// <summary>Đúng nếu đang hiển thị Main Menu.</summary>
        public bool IsMenu { get; private set; }

        /// <summary>Hàm thuần kiểm tra lần mở game có cần bỏ qua Main Menu để vào thẳng màn chơi đầu (tutorial) hay không.</summary>
        public static bool ShouldAutoEnterFirstTutorial(TutorialSave tutorial, int savedLevelIndex)
        {
            return tutorial != null && !tutorial.tutorialDone && savedLevelIndex == 0;
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start (giữ API cũ không truyền save).</summary>
        public void Init(GameplayController gameplay, GameplayUI gameplayUI, IIAPService iap)
        {
            Init(gameplay, gameplayUI, iap, null, null, null);
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start kèm save để nhận biết lần mở game đầu (tutorial màn 1–2).</summary>
        public void Init(GameplayController gameplay, GameplayUI gameplayUI, IIAPService iap, ISaveService save)
        {
            Init(gameplay, gameplayUI, iap, save, null, null);
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start kèm save và các popup dùng chung.</summary>
        public void Init(
            GameplayController gameplay,
            GameplayUI gameplayUI,
            IIAPService iap,
            ISaveService save,
            SettingsPopup settings,
            QuitLevelPopup quitLevel,
            ILivesGate lives = null)
        {
            UnsubscribeEvents();
            _lives = lives;
            _gameplay = gameplay;
            _gameplayUI = gameplayUI;
            _iap = iap;
            _tutorialSave = save != null ? save.Get<TutorialSave>(TutorialSave.Key) : null;
            if (settings != null)
            {
                settingsPopup = settings;
            }

            if (quitLevel != null)
            {
                quitLevelPopup = quitLevel;
            }
        }

        private void Start()
        {
            SubscribeEvents();

            // Play-test từ Level Editor luôn vào thẳng màn chơi, bỏ qua Main Menu.
            if (PlayTestLevel.HasPending)
            {
                if (PlayTestLevel.TryConsume(out LevelData playTestLevel) && _gameplay != null)
                {
                    _gameplay.LoadLevelData(playTestLevel);
                }

                ShowGameplayUiOnly();
                return;
            }

            if (_gameplay != null && _gameplay.IsPlayTest)
            {
                ShowGameplayUiOnly();
                return;
            }

            // Mở game lần đầu (!tutorialDone và tiến trình đang ở màn 0) → vào thẳng màn chơi, bỏ qua Menu.
            if (ShouldAutoEnterFirstTutorial(_tutorialSave, _gameplay != null ? _gameplay.SavedLevelIndex : 0))
            {
                EnterGame();
                return;
            }

            if (startInMenu)
            {
                ShowMenu();
            }
            else
            {
                EnterGame();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        /// <summary>Mở Main Menu (tab Home), ẩn HUD, tạm dừng ván chơi và cập nhật nút Chơi.</summary>
        public void ShowMenu()
        {
            IsMenu = true;
            _gameplayUI?.ClosePopupsImmediate();
            levelSelectPopup?.CloseImmediate();
            settingsPopup?.CloseImmediate();
            quitLevelPopup?.CloseImmediate();
            _gameplay?.Pause();

            if (hudCanvas != null)
            {
                hudCanvas.SetActive(false);
            }

            if (menuCanvas != null)
            {
                menuCanvas.SetActive(true);
            }

            if (navigator != null)
            {
                navigator.ShowHome();
                navigator.RefreshHome();
            }

            EventBus<ScreenChangedEvent>.Raise(new ScreenChangedEvent(true));
        }

        /// <summary>Mở tab Shop trên Main Menu (đang ở Menu thì trượt mượt, từ ván chơi ra thì chuyển ngay).</summary>
        public void ShowShop()
        {
            bool wasMenu = IsMenu;
            if (!wasMenu)
            {
                ShowMenu();
            }

            if (navigator != null)
            {
                navigator.ShowTab(MainMenuNavigator.ShopTab, wasMenu);
            }
        }

        /// <summary>Mở popup Chọn màn (từ tab Home hoặc từ viên thuốc "Màn N" trên HUD khi đang Playing).</summary>
        public void OpenLevelSelect()
        {
            if (levelSelectPopup == null)
            {
                return;
            }

            if (!IsMenu && (_gameplay == null || _gameplay.State != GameState.Playing))
            {
                return;
            }

            levelSelectPopup.Show();
        }

        /// <summary>Mở popup Cài đặt (trong ván chỉ mở khi đang chơi để tránh chồng lên popup khác).</summary>
        public void OpenSettings()
        {
            if (settingsPopup == null || settingsPopup.IsOpen)
            {
                return;
            }

            if (!IsMenu && _gameplay != null && !_gameplay.IsPlaying)
            {
                return;
            }

            settingsPopup.Open();
        }

        /// <summary>Trong ván: mở popup hỏi thoát màn. Trả về <c>true</c> nếu đã mở popup.</summary>
        public bool OpenQuitLevel()
        {
            if (quitLevelPopup == null || IsMenu)
            {
                return false;
            }

            if (_gameplay != null && _gameplay.State != GameState.Playing && _gameplay.State != GameState.Paused)
            {
                return false;
            }

            if (!quitLevelPopup.IsOpen)
            {
                quitLevelPopup.Open();
            }

            return true;
        }

        /// <summary>Nút Chơi trên tab Home gọi để vào màn chơi.</summary>
        public void Play()
        {
            if (!IsMenu)
            {
                return;
            }

            // Hết tim: mở popup nạp tim thay vì vào màn.
            if (_lives != null && !_lives.TryPlay())
            {
                return;
            }

            EnterGame();
        }

        /// <summary>
        /// Điểm vào màn chơi dùng chung (Job T sẽ chèn luồng tutorial lần đầu tại đây):
        /// ẩn Menu, bật HUD, nạp màn đã lưu, chạy tiếp gameplay và phát <see cref="ScreenChangedEvent"/>.
        /// </summary>
        public void EnterGame()
        {
            IsMenu = false;
            if (menuCanvas != null)
            {
                menuCanvas.SetActive(false);
            }

            if (hudCanvas != null)
            {
                hudCanvas.SetActive(true);
            }

            if (_gameplay != null)
            {
                _gameplay.LoadSavedLevel();
                if (_gameplay.State == GameState.Paused && !InputGate.IsLocked)
                {
                    _gameplay.Resume();
                }
            }

            EventBus<ScreenChangedEvent>.Raise(new ScreenChangedEvent(false));
        }

        private void ShowGameplayUiOnly()
        {
            IsMenu = false;
            if (menuCanvas != null)
            {
                menuCanvas.SetActive(false);
            }

            if (hudCanvas != null)
            {
                hudCanvas.SetActive(true);
            }

            EventBus<ScreenChangedEvent>.Raise(new ScreenChangedEvent(false));
        }

        private void OnHomeRequested(HomeRequestedEvent _)
        {
            ShowMenu();
        }

        private void OnShopOpenRequested(ShopOpenRequestedEvent _)
        {
            ShowShop();
        }

        private void OnPurchaseFailed(string productId, string reason)
        {
            if (noticePopup != null)
            {
                noticePopup.Show(PurchaseFailedMessage, PurchaseFailedTitle);
                return;
            }

            Debug.LogWarning($"[ScreenFlow] {PurchaseFailedMessage} ({productId}): {reason}", this);
        }

        private void OnLevelPillClicked()
        {
            if (_gameplay == null || _gameplay.State != GameState.Playing)
            {
                return;
            }

            OpenLevelSelect();
        }

        private void SubscribeEvents()
        {
            if (_subscribed)
            {
                return;
            }

            EventBus<HomeRequestedEvent>.Subscribe(OnHomeRequested);
            EventBus<ShopOpenRequestedEvent>.Subscribe(OnShopOpenRequested);
            if (_iap != null)
            {
                _iap.PurchaseFailed += OnPurchaseFailed;
            }

            if (_gameplayUI != null && _gameplayUI.Hud != null)
            {
                _gameplayUI.Hud.LevelPillClicked += OnLevelPillClicked;
            }

            _subscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed)
            {
                return;
            }

            EventBus<HomeRequestedEvent>.Unsubscribe(OnHomeRequested);
            EventBus<ShopOpenRequestedEvent>.Unsubscribe(OnShopOpenRequested);
            if (_iap != null)
            {
                _iap.PurchaseFailed -= OnPurchaseFailed;
            }

            if (_gameplayUI != null && _gameplayUI.Hud != null)
            {
                _gameplayUI.Hud.LevelPillClicked -= OnLevelPillClicked;
            }

            _subscribed = false;
        }
    }
}
