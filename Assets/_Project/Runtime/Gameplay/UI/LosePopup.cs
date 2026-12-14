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
    /// Tiêu đề hiển thị "Level N", huy chương hiện tranh của màn (nhạt màu = chưa xong), nút Chơi lại chơi lại màn hiện tại, nút Về Home quay về Main Menu.
    /// </summary>
    public class LosePopup : PopupView
    {
        [SerializeField] private TMP_Text titleText;
        [Tooltip("Ảnh tranh của màn trong huy chương (có thể trống)")]
        [SerializeField] private RawImage pictureImage;
        [SerializeField, Range(0f, 1f)] private float pictureSaturation = 0.25f;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button homeButton;

        private GameplayController _initController;
        private ILivesGate _lives;
        private GameplayController _activeController;
        private Texture2D _pictureTex;

        /// <summary>Phát ra khi người chơi bấm nút Home trên popup thua.</summary>
        public event Action HomeClicked;

        /// <summary>Hàm thuần định dạng tiêu đề "Level N" từ chỉ số màn 0-based.</summary>
        public static string FormatLevelTitle(int levelIndex)
        {
            int displayNumber = levelIndex >= 0 ? levelIndex + 1 : 1;
            return $"Level {displayNumber}";
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(GameplayController controller, ILivesGate lives = null)
        {
            _initController = controller;
            _lives = lives;
        }

        /// <summary>Mở popup thua cho màn chơi đang chạy trên <paramref name="controller"/>.</summary>
        public void Show(GameplayController controller)
        {
            _activeController = controller;
            Open();
            EventBus<LevelFailedEvent>.Raise(default); // thua hẳn: trừ 1 tim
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

            PopupPicture.Set(pictureImage, ref _pictureTex, null, 1f);
        }

        protected override void OnOpened()
        {
            GameplayController controller = ResolveController();
            PopupPicture.Set(pictureImage, ref _pictureTex, controller != null ? controller.CurrentPictureData : null, pictureSaturation);
            if (titleText == null)
            {
                return;
            }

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
            // Hết tim: popup nạp mở đè lên, popup thua vẫn mở để bấm lại sau khi nạp.
            if (_lives != null && !_lives.TryPlay())
            {
                return;
            }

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
