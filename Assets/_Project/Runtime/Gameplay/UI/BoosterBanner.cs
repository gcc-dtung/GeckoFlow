using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Banner hướng dẫn chế độ chọn mục tiêu cho cả 3 booster (icon + chữ ngắn + nút X hủy).
    /// Trượt lên từ dưới (OutBack) + fade khi hiện; trượt xuống + fade khi ẩn; lúc ẩn không chặn chạm.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class BoosterBanner : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform content;
        [SerializeField] private TextMeshProUGUI label;
        [SerializeField] private Image icon;
        [SerializeField] private Button cancelButton;
        [Tooltip("Độ dịch theo trục Y lúc ẩn (âm = bắt đầu thấp hơn rồi trượt lên).")]
        [SerializeField] private float slide = -60f;
        [SerializeField] private float duration = 0.2f;

        private Vector2 _basePos;
        private bool _basePosCaptured;
        private bool _shown;
        private Sequence _anim;

        /// <summary>Phát ra khi người chơi bấm nút X trên banner để hủy chế độ chọn booster.</summary>
        public event Action CancelClicked;

        private void Awake()
        {
            CaptureBasePosition();
            if (cancelButton != null)
            {
                cancelButton.onClick.AddListener(HandleCancelClicked);
            }

            Apply(false, instant: true);
        }

        private void OnDisable()
        {
            KillAnim();
            if (_basePosCaptured && content != null)
            {
                content.anchoredPosition = _basePos;
            }

            if (group != null)
            {
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }

            _shown = false;
        }

        private void OnDestroy()
        {
            KillAnim();
            if (cancelButton != null)
            {
                cancelButton.onClick.RemoveListener(HandleCancelClicked);
            }
        }

        /// <summary>Hiện banner với biểu tượng <paramref name="sprite"/> và nội dung <paramref name="text"/>.</summary>
        public void Show(Sprite sprite, string text)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            CaptureBasePosition();

            if (label != null)
            {
                label.text = text ?? string.Empty;
            }

            if (icon != null)
            {
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }

            Apply(true, instant: !gameObject.activeInHierarchy);
        }

        /// <summary>Ẩn banner bằng hiệu ứng trượt xuống + mờ dần và tắt chặn raycast ngay.</summary>
        public void Hide()
        {
            if (!_shown && _anim == null)
            {
                Apply(false, instant: true);
                return;
            }

            Apply(false, instant: !gameObject.activeInHierarchy);
        }

        /// <summary>Ẩn banner ngay lập tức không chạy tween (dùng khi khởi tạo / chuyển màn).</summary>
        public void HideImmediate()
        {
            Apply(false, instant: true);
        }

        private void HandleCancelClicked()
        {
            CancelClicked?.Invoke();
        }

        private void CaptureBasePosition()
        {
            if (_basePosCaptured || content == null)
            {
                return;
            }

            _basePos = content.anchoredPosition;
            _basePosCaptured = true;
        }

        private void Apply(bool on, bool instant)
        {
            KillAnim();
            CaptureBasePosition();
            _shown = on;

            if (group != null)
            {
                group.interactable = on;
                group.blocksRaycasts = on;
            }

            if (instant)
            {
                if (group != null)
                {
                    group.alpha = on ? 1f : 0f;
                }

                if (content != null)
                {
                    content.anchoredPosition = _basePos;
                }

                return;
            }

            Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (group != null)
            {
                if (on)
                {
                    group.alpha = 0f;
                }

                seq.Join(group.DOFade(on ? 1f : 0f, duration));
            }

            if (content != null)
            {
                Vector2 hiddenPos = _basePos + (Vector2.up * slide);
                if (on)
                {
                    content.anchoredPosition = hiddenPos;
                }

                seq.Join(content.DOAnchorPos(on ? _basePos : hiddenPos, duration)
                    .SetEase(on ? Ease.OutBack : Ease.InQuad));
            }

            seq.OnKill(() =>
            {
                if (_anim == seq)
                {
                    _anim = null;
                }
            });

            _anim = seq;
        }

        private void KillAnim()
        {
            if (_anim == null)
            {
                return;
            }

            Sequence prev = _anim;
            _anim = null;
            if (prev.IsActive())
            {
                prev.Kill(false);
            }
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
