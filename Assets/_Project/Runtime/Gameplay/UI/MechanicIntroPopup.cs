using System;
using System.Collections.Generic;
using DG.Tweening;
using GeckoGo.Core.Contracts;
using GeckoGo.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Popup giới thiệu cơ chế mới (kế thừa <see cref="PopupView"/>, dùng prefab PawShika):
    /// giữ logic nhiều trang theo <see cref="MechanicInfoDatabase"/> (tối đa 2 trang / màn), hiển thị tiêu đề,
    /// câu luật (<c>messageText</c>), ảnh minh họa (<c>picture</c>, ẩn khi trống) và nút <c>okButton</c> ("Tiếp" / "Chơi").
    /// Mở trong ván thì tạm dừng, đóng trang cuối thì chơi tiếp.
    /// </summary>
    public class MechanicIntroPopup : PopupView
    {
        private const string NextButtonLabel = "Tiếp";
        private const string PlayButtonLabel = "Chơi";
        private const float PageBounceDuration = 0.22f;

        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Image picture;
        [SerializeField] private Button okButton;
        [Tooltip("Tùy chọn: nhãn chữ trên nút okButton (nếu có sẽ tự đổi Tiếp / Chơi)")]
        [SerializeField] private TMP_Text okLabel;

        private readonly List<MechanicInfo> _pages = new List<MechanicInfo>();

        private IGamePause _pause;
        private Action _onDone;
        private int _pageIndex;
        private bool _pausedGame;
        private Tween _pageTween;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(IGamePause pause)
        {
            _pause = pause;
        }

        protected override void Awake()
        {
            base.Awake();
            if (okButton != null)
            {
                okButton.onClick.AddListener(HandleOkClicked);
            }
        }

        protected override void OnDisable()
        {
            KillPageTween();
            base.OnDisable();
        }

        private void OnDestroy()
        {
            KillPageTween();
            if (okButton != null)
            {
                okButton.onClick.RemoveListener(HandleOkClicked);
            }
        }

        /// <summary>Mở popup hiển thị 1 cơ chế duy nhất.</summary>
        public void Show(MechanicInfo info, Action onDone)
        {
            if (info == null)
            {
                onDone?.Invoke();
                return;
            }

            _pages.Clear();
            _pages.Add(info);
            ShowPreparedPages(onDone);
        }

        /// <summary>Mở popup hiển thị lần lượt danh sách cơ chế (tối đa 2 trang / màn).</summary>
        public void Show(IReadOnlyList<MechanicInfo> pages, Action onDone)
        {
            _pages.Clear();
            if (pages != null)
            {
                for (int i = 0; i < pages.Count; i++)
                {
                    if (pages[i] != null)
                    {
                        _pages.Add(pages[i]);
                    }
                }
            }

            if (_pages.Count == 0)
            {
                onDone?.Invoke();
                return;
            }

            ShowPreparedPages(onDone);
        }

        protected override void OnOpened()
        {
            IGamePause pause = _pause;
            _pausedGame = pause != null && pause.IsPlaying;
            if (_pausedGame)
            {
                pause.CancelDrag();
                pause.Pause();
            }
        }

        protected override void OnClosed()
        {
            KillPageTween();
            _pausedGame = false;
        }

        private void ShowPreparedPages(Action onDone)
        {
            _onDone = onDone;
            _pageIndex = 0;
            RenderCurrentPage(animate: false);
            Open();
        }

        private void HandleOkClicked()
        {
            if (!IsOpen)
            {
                return;
            }

            if (_pageIndex + 1 < _pages.Count)
            {
                _pageIndex++;
                RenderCurrentPage(animate: true);
                return;
            }

            bool shouldResume = _pausedGame;
            _pausedGame = false;
            Close();

            if (shouldResume && _pause != null)
            {
                _pause.Resume();
            }

            Action callback = _onDone;
            _onDone = null;
            callback?.Invoke();
        }

        private void RenderCurrentPage(bool animate)
        {
            if (_pageIndex < 0 || _pageIndex >= _pages.Count)
            {
                return;
            }

            MechanicInfo info = _pages[_pageIndex];

            if (titleText != null)
            {
                titleText.SetText(string.IsNullOrEmpty(info.title) ? info.id ?? string.Empty : info.title);
            }

            if (messageText != null)
            {
                messageText.SetText(info.rule ?? string.Empty);
            }

            if (picture != null)
            {
                picture.sprite = info.icon;
                picture.gameObject.SetActive(info.icon != null);
            }

            if (okLabel != null)
            {
                bool isLast = _pageIndex >= _pages.Count - 1;
                okLabel.SetText(isLast ? PlayButtonLabel : NextButtonLabel);
            }

            if (animate && panel != null)
            {
                KillPageTween();
                panel.localScale = Vector3.one * 0.94f;
                Tween bounce = null;
                bounce = panel.DOScale(1f, PageBounceDuration)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true)
                    .SetLink(panel.gameObject)
                    .OnKill(() =>
                    {
                        if (panel != null)
                        {
                            panel.localScale = Vector3.one;
                        }

                        if (_pageTween == bounce)
                        {
                            _pageTween = null;
                        }
                    });
                _pageTween = bounce;
            }
        }

        private void KillPageTween()
        {
            _pageTween?.Kill();
            _pageTween = null;
        }
    }
}
