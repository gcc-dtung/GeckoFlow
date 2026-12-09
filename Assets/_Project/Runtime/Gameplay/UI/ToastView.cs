using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Thanh thông báo ngắn không chặn thao tác (GDD mục 8.3):
    /// hiện bằng cách mờ vào 0,15 s kèm phóng scale 0,6 → 1 trong 0,28 s (OutBack) → giữ 0,9 s → bay lên +44 px và mờ dần ra trong 0,32 s.
    /// Cùng một thông điệp trong vòng 0,5 s sẽ nối lại thời gian giữ mà không phát lại hiệu ứng phóng.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ToastView : MonoBehaviour
    {
        private const float FadeInDuration = 0.15f;
        private const float PopInDuration = 0.28f;
        private const float PopStartScale = 0.6f;
        private const float HoldDuration = 0.9f;
        private const float FadeOutDuration = 0.32f;
        private const float FlyUpOffset = 44f;
        private const float SameMessageWindowSeconds = 0.5f;

        [SerializeField] private CanvasGroup group;
        [SerializeField] private TextMeshProUGUI text;
        [SerializeField] private RectTransform body;
        [Tooltip("Có thì chữ khen có ảnh hiện bằng ảnh pop")]
        [SerializeField] private PraisePopView praisePop;

        private Sequence _seq;
        private string _lastMessage;
        private float _lastShowTime = float.NegativeInfinity;
        private float _baseY;
        private bool _baseYCaptured;

        /// <summary>
        /// Hiển thị thông báo ngắn <paramref name="message"/> theo thời gian thực (<c>SetUpdate(true)</c>).
        /// </summary>
        public void Show(string message)
        {
            if (praisePop != null && praisePop.TryShow(message))
            {
                return;
            }

            if (string.IsNullOrEmpty(message) || group == null)
            {
                return;
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            EnsureBaseY();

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
                ResetBodyTransform();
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
                if (body != null)
                {
                    ResetBodyTransform();
                    body.localScale = Vector3.one * PopStartScale;
                    seq.Join(body.DOScale(1f, PopInDuration).SetEase(Ease.OutBack));
                }
            }

            seq.AppendInterval(HoldDuration);
            seq.Append(group.DOFade(0f, FadeOutDuration).SetEase(Ease.InQuad));
            if (body != null)
            {
                seq.Join(body.DOAnchorPosY(_baseY + FlyUpOffset, FadeOutDuration).SetEase(Ease.InQuad));
            }

            seq.OnKill(() =>
            {
                ResetBodyTransform();
                if (_seq == seq)
                {
                    _seq = null;
                }
            });

            _seq = seq;
        }

        private void Awake()
        {
            EnsureBaseY();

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

            ResetBodyTransform();
        }

        private void OnDestroy()
        {
            KillSequence();
        }

        private void EnsureBaseY()
        {
            if (_baseYCaptured || body == null)
            {
                return;
            }

            _baseY = body.anchoredPosition.y;
            _baseYCaptured = true;
        }

        private void ResetBodyTransform()
        {
            if (body == null)
            {
                return;
            }

            if (_baseYCaptured)
            {
                Vector2 pos = body.anchoredPosition;
                pos.y = _baseY;
                body.anchoredPosition = pos;
            }

            body.localScale = Vector3.one;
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

            if (body == null)
            {
                body = transform as RectTransform;
            }
        }
#endif
    }
}
