using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Giao diện bảng hướng dẫn tutorial trên <c>Canvas_HUD</c>:
    /// hiển thị câu hướng dẫn (khung + TMP), nút "Bỏ qua" ở góc trên phải và lớp bắt chạm tùy chọn cho bước <c>info</c>.
    /// </summary>
    public class TutorialView : MonoBehaviour
    {
        private const float FadeDuration = 0.22f;
        private const float BubblePopDuration = 0.28f;
        private const float BubbleStartScale = 0.9f;

        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform messageBox;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button skipButton;
        [SerializeField] private Button tapCatcher;
        [SerializeField] private TMP_Text tapHintText;

        private Tween _fadeTween;
        private Tween _popTween;
        private bool _visible;

        /// <summary>Nút "Bỏ qua" góc trên phải.</summary>
        public Button SkipButton => skipButton;

        /// <summary>Đúng nếu đã gắn nút phủ màn hình bắt chạm cho bước <c>info</c>.</summary>
        public bool HasTapCatcher => tapCatcher != null;

        /// <summary>Phát ra khi người chơi bấm nút "Bỏ qua".</summary>
        public event Action SkipClicked;

        /// <summary>Phát ra khi người chơi chạm màn hình lúc đang bật chế độ chờ chạm tiếp tục.</summary>
        public event Action TapClicked;

        private void Awake()
        {
            if (skipButton != null)
            {
                skipButton.onClick.AddListener(HandleSkipClicked);
            }

            if (tapCatcher != null)
            {
                tapCatcher.onClick.AddListener(HandleTapClicked);
                tapCatcher.gameObject.SetActive(false);
            }

            if (tapHintText != null)
            {
                tapHintText.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            KillTweens();
            _visible = false;
        }

        private void OnDestroy()
        {
            KillTweens();
            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(HandleSkipClicked);
            }

            if (tapCatcher != null)
            {
                tapCatcher.onClick.RemoveListener(HandleTapClicked);
            }
        }

        /// <summary>Hiện bảng hướng dẫn với nội dung <paramref name="message"/>.</summary>
        public void Show(string message)
        {
            Show(message, showTapHint: false);
        }

        /// <summary>Hiện bảng hướng dẫn với nội dung <paramref name="message"/> và trạng thái chờ chạm tiếp tục.</summary>
        public void Show(string message, bool showTapHint)
        {
            bool wasVisible = _visible && gameObject.activeSelf;
            gameObject.SetActive(true);
            _visible = true;

            bool hasMessage = !string.IsNullOrEmpty(message);
            if (messageBox != null)
            {
                messageBox.gameObject.SetActive(hasMessage);
            }

            if (messageText != null)
            {
                messageText.text = hasMessage ? message : string.Empty;
            }

            SetTapToContinue(showTapHint);

            if (group != null && !wasVisible)
            {
                KillFadeTween();
                group.alpha = 0f;
                Tween fade = null;
                fade = group.DOFade(1f, FadeDuration)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .OnKill(() =>
                    {
                        if (_fadeTween == fade)
                        {
                            _fadeTween = null;
                        }
                    });
                _fadeTween = fade;
            }

            if (hasMessage && messageBox != null)
            {
                KillPopTween();
                messageBox.localScale = Vector3.one * BubbleStartScale;
                Tween pop = null;
                pop = messageBox.DOScale(1f, BubblePopDuration)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true)
                    .SetLink(messageBox.gameObject)
                    .OnKill(() =>
                    {
                        if (_popTween == pop)
                        {
                            _popTween = null;
                        }
                    });
                _popTween = pop;
            }
        }

        /// <summary>Bật / tắt lớp bắt chạm toàn màn hình (sau nút Bỏ qua) và dòng gợi ý "Chạm để tiếp tục".</summary>
        public void SetTapToContinue(bool active)
        {
            if (tapCatcher != null)
            {
                tapCatcher.gameObject.SetActive(active);
            }

            if (tapHintText != null)
            {
                tapHintText.gameObject.SetActive(active);
            }
        }

        /// <summary>Ẩn toàn bộ bảng hướng dẫn và dừng các tween đang chạy.</summary>
        public void Hide()
        {
            KillTweens();
            _visible = false;
            SetTapToContinue(false);
            gameObject.SetActive(false);
        }

        private void HandleSkipClicked()
        {
            SkipClicked?.Invoke();
        }

        private void HandleTapClicked()
        {
            TapClicked?.Invoke();
        }

        private void KillTweens()
        {
            KillFadeTween();
            KillPopTween();
        }

        private void KillFadeTween()
        {
            _fadeTween?.Kill();
            _fadeTween = null;
        }

        private void KillPopTween()
        {
            _popTween?.Kill();
            _popTween = null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (group == null)
            {
                group = GetComponent<CanvasGroup>();
            }
        }
#endif
    }
}
