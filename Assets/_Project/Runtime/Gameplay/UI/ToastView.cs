using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Thanh thông báo ngắn không chặn thao tác (GDD mục 8.3): mờ dần vào 0,12 s → giữ 1,2 s → mờ dần ra 0,25 s.
    /// Cùng một thông điệp trong vòng 0,5 s sẽ nối lại thời gian giữ mà không phát lại từ đầu.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ToastView : MonoBehaviour
    {
        private const float FadeInDuration = 0.12f;
        private const float HoldDuration = 1.2f;
        private const float FadeOutDuration = 0.25f;
        private const float SameMessageWindowSeconds = 0.5f;

        [SerializeField] private CanvasGroup group;
        [SerializeField] private TextMeshProUGUI text;

        private Sequence _seq;
        private string _lastMessage;
        private float _lastShowTime = float.NegativeInfinity;

        /// <summary>
        /// Hiển thị thông báo ngắn <paramref name="message"/> theo thời gian thực (<c>SetUpdate(true)</c>).
        /// </summary>
        public void Show(string message)
        {
            if (string.IsNullOrEmpty(message) || group == null)
            {
                return;
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            float now = Time.unscaledTime;
            bool isSameRecent = _seq != null
                && _seq.IsActive()
                && string.Equals(message, _lastMessage, StringComparison.Ordinal)
                && (now - _lastShowTime) <= SameMessageWindowSeconds;

            _lastMessage = message;
            _lastShowTime = now;

            KillSequence();

            group.interactable = false;
            group.blocksRaycasts = false;

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (isSameRecent)
            {
                if (group.alpha < 0.99f)
                {
                    float remainingFadeIn = FadeInDuration * (1f - Mathf.Clamp01(group.alpha));
                    seq.Append(group.DOFade(1f, remainingFadeIn).SetEase(Ease.OutQuad));
                }
                else
                {
                    group.alpha = 1f;
                }
            }
            else
            {
                if (text != null)
                {
                    text.SetText(message);
                }

                group.alpha = 0f;
                seq.Append(group.DOFade(1f, FadeInDuration).SetEase(Ease.OutQuad));
            }

            seq.AppendInterval(HoldDuration);
            seq.Append(group.DOFade(0f, FadeOutDuration).SetEase(Ease.InQuad));
            seq.OnKill(() =>
            {
                if (_seq == seq)
                {
                    _seq = null;
                }
            });

            _seq = seq;
        }

        private void Awake()
        {
            if (group != null)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        private void OnDisable()
        {
            KillSequence();
            _lastMessage = null;
            _lastShowTime = float.NegativeInfinity;

            if (group != null)
            {
                group.alpha = 0f;
            }
        }

        private void OnDestroy()
        {
            KillSequence();
        }

        private void KillSequence()
        {
            _seq?.Kill();
            _seq = null;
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
