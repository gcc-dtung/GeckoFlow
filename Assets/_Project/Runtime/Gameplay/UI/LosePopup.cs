using System;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using SnackyGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Popup thua màn (thay <c>NoMovesPopup</c>): dùng khi hết đường đi hoặc khi từ chối hồi sinh ở <see cref="TrayFullPopup"/>.
    /// Tiêu đề hiển thị "LEVEL N", nút Retry chơi lại màn hiện tại, nút Home quay về Main Menu.
    /// </summary>
    public class LosePopup : PopupView
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button homeButton;

        private GameplayController _initController;
        private GameplayController _activeController;

        /// <summary>Phát ra khi người chơi bấm nút Home trên popup thua.</summary>
        public event Action HomeClicked;

        /// <summary>Hàm thuần định dạng tiêu đề "LEVEL N" từ chỉ số màn 0-based.</summary>
        public static string FormatLevelTitle(int levelIndex)
        {
            int displayNumber = levelIndex >= 0 ? levelIndex + 1 : 1;
            return $"LEVEL {displayNumber}";
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(GameplayController controller)
        {
            _initController = controller;
        }

        /// <summary>Mở popup thua cho màn chơi đang chạy trên <paramref name="controller"/>.</summary>
        public void Show(GameplayController controller)
        {
            _activeController = controller;
            Open();
        }

        protected override void Awake()
        {
            base.Awake();
            if (retryButton != null)
            {
                retryButton.onClick.AddListener(OnRetry);
            }

            if (homeButton != null)
            {
                homeButton.onClick.AddListener(OnHome);
            }
        }

        private void OnDestroy()
        {
            if (retryButton != null)
            {
                retryButton.onClick.RemoveListener(OnRetry);
            }

            if (homeButton != null)
            {
                homeButton.onClick.RemoveListener(OnHome);
            }
        }

        protected override void OnOpened()
        {
            if (titleText == null)
            {
                return;
            }

            GameplayController controller = ResolveController();
            int levelIndex = controller != null ? controller.CurrentLevelIndex : 0;
            titleText.SetText(FormatLevelTitle(levelIndex));
        }

        protected override void OnClosed()
        {
            _activeController = null;
        }

        private GameplayController ResolveController()
        {
            return _activeController != null ? _activeController : _initController;
        }

        private void OnRetry()
        {
            GameplayController controller = ResolveController();
            _activeController = null;
            Close();
            controller?.Restart();
        }

        private void OnHome()
        {
            _activeController = null;
            Close();
            HomeClicked?.Invoke();
            EventBus<HomeRequestedEvent>.Raise(default);
        }
    }
}
