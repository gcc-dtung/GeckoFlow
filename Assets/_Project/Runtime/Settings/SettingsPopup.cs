using SnackyGo.Core.Contracts;
using SnackyGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Settings
{
    /// <summary>
    /// Popup cài đặt: 3 nút tròn Nhạc / Âm thanh / Rung (<see cref="SettingToggleView"/>), nút X, Chơi lại, Home, Tiếp tục,
    /// chữ phiên bản (<see cref="Application.version"/>).
    /// Mở trong ván thì ván tạm dừng, đóng (X / Tiếp tục) thì chơi tiếp. Mở ở Main Menu thì ẩn Chơi lại + Home và thu ngắn đáy thân popup
    /// (con của Panel neo mép trên, chữ phiên bản neo mép dưới nên đi theo đáy).
    /// </summary>
    public class SettingsPopup : PopupView
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text versionText;
        [SerializeField] private TMP_Text titleText;
        [Tooltip("Ở Main Menu (không có nút Home): thân popup ngắn đi bao nhiêu, mép trên giữ nguyên")]
        [SerializeField] private float menuHeightCut = 180f;

        private IGamePause _pause;
        private IMenuPopups _popups;
        private IScreenNavigator _screens;

        private bool _pausedGame; // popup này đã tạm dừng ván -> đóng thì chơi tiếp
        private Vector2 _panelSize;
        private Vector2 _panelPos;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(IScreenNavigator screens, IGamePause pause, IMenuPopups popups)
        {
            _screens = screens;
            _pause = pause;
            _popups = popups;
        }

        protected override void Awake()
        {
            base.Awake();
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(OnClose);
            }

            if (homeButton != null)
            {
                homeButton.onClick.AddListener(OnHome);
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(OnRestart);
            }

            if (continueButton != null)
            {
                continueButton.onClick.AddListener(OnClose);
            }

            if (versionText != null)
            {
                versionText.SetText("Ver " + Application.version);
            }

            if (panel != null)
            {
                _panelSize = panel.sizeDelta;
                _panelPos = panel.anchoredPosition;
            }
        }

        private void OnDestroy()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(OnClose);
            }

            if (homeButton != null)
            {
                homeButton.onClick.RemoveListener(OnHome);
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(OnRestart);
            }

            if (continueButton != null)
            {
                continueButton.onClick.RemoveListener(OnClose);
            }
        }

        protected override void OnOpened()
        {
            bool inMenu = _screens != null && _screens.IsMenu;
            if (titleText != null)
            {
                titleText.SetText(inMenu ? "Settings" : "Pause");
            }

            if (homeButton != null)
            {
                homeButton.gameObject.SetActive(!inMenu);
            }

            if (restartButton != null)
            {
                restartButton.gameObject.SetActive(!inMenu);
            }

            if (panel != null)
            {
                float cut = inMenu ? menuHeightCut : 0f;
                panel.sizeDelta = _panelSize - new Vector2(0f, cut);
                panel.anchoredPosition = _panelPos + new Vector2(0f, cut * 0.5f);
            }

            IGamePause pause = _pause;
            _pausedGame = !inMenu && pause != null && pause.IsPlaying;
            if (_pausedGame)
            {
                pause.CancelDrag();
                pause.Pause();
            }
        }

        protected override void OnClosed()
        {
            _pausedGame = false;
        }

        private void OnClose()
        {
            bool shouldResume = _pausedGame;
            _pausedGame = false;
            Close();
            if (shouldResume && _pause != null)
            {
                _pause.Resume();
            }
        }

        private void OnRestart()
        {
            _pausedGame = false;
            Close();
            _pause?.Restart(); // màn mới bắt đầu ở trạng thái Playing, không cần Resume
        }

        private void OnHome()
        {
            _pausedGame = false;
            Close();

            // Đang trong ván: hỏi lại trước khi thoát màn; ván vẫn tạm dừng, QuitLevelPopup lo chơi tiếp / về Menu.
            bool inGame = _screens != null && !_screens.IsMenu;
            if (inGame && _popups != null && _popups.OpenQuitLevel())
            {
                return;
            }

            if (_screens != null)
            {
                _screens.ShowMenu();
            }
        }
    }
}
