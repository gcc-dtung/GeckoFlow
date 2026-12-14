using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using SnackyGo.Shared;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Popup "Quit Level?": đang chơi mà bấm Home (HUD hoặc Settings → Home) thì hỏi lại trước khi thoát màn.
    /// Mở thì tạm dừng ván (nếu đang chơi); Quit → về Main Menu; X → chơi tiếp ván đang dở.
    /// </summary>
    public class QuitLevelPopup : PopupView
    {
        [SerializeField] private Button quitButton;
        [SerializeField] private Button closeButton;

        private IScreenNavigator _screens;
        private GameplayController _controller;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(IScreenNavigator screens, GameplayController controller)
        {
            _screens = screens;
            _controller = controller;
        }

        protected override void Awake()
        {
            base.Awake();
            if (quitButton != null)
            {
                quitButton.onClick.AddListener(OnQuit);
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(OnCancel);
            }
        }

        private void OnDestroy()
        {
            if (quitButton != null)
            {
                quitButton.onClick.RemoveListener(OnQuit);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(OnCancel);
            }
        }

        protected override void OnOpened()
        {
            if (_controller != null && _controller.IsPlaying)
            {
                _controller.CancelDrag();
                _controller.Pause();
            }
        }

        private void OnQuit()
        {
            Close();
            EventBus<LevelFailedEvent>.Raise(default); // bỏ dở màn: trừ 1 tim
            if (_screens != null)
            {
                _screens.ShowMenu();
            }
            else
            {
                EventBus<HomeRequestedEvent>.Raise(default);
            }
        }

        private void OnCancel()
        {
            Close();
            // Ván đang tạm dừng (bởi popup này hoặc Settings trước đó) -> chơi tiếp.
            if (_controller != null && _controller.State == GameState.Paused)
            {
                _controller.Resume();
            }
        }
    }
}
