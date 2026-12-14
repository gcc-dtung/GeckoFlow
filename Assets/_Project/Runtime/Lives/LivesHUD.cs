using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Lives
{
    /// <summary>Tim trên thanh trên Home: số tim đè lên tim, đồng hồ tới lượt hồi ("Full" khi đầy). Bấm khi chưa đầy mở popup nạp.</summary>
    public class LivesHUD : MonoBehaviour
    {
        private const string FullLabel = "Full";

        [SerializeField] private TMP_Text countText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private RectTransform icon;
        [SerializeField] private Button button;

        private LivesService _lives;
        private LivesRefillPopup _popup;
        private Tween _punch;
        private int _lastCount = -1;
        private float _tick;

        /// <summary>GameBootstrap gọi trước OnEnable.</summary>
        public void Init(LivesService lives, LivesRefillPopup popup)
        {
            if (_lives != null && isActiveAndEnabled)
            {
                _lives.Changed -= Refresh;
            }

            _lives = lives;
            _popup = popup;
            if (isActiveAndEnabled && _lives != null)
            {
                _lives.Changed += Refresh;
                Refresh();
            }
        }

        private void Awake()
        {
            if (button != null)
            {
                button.onClick.AddListener(OnClick);
            }
        }

        private void OnEnable()
        {
            if (_lives != null)
            {
                _lives.Changed += Refresh;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (_lives != null)
            {
                _lives.Changed -= Refresh;
            }

            _punch?.Kill();
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(OnClick);
            }
        }

        private void Update()
        {
            _tick += Time.unscaledDeltaTime;
            if (_tick < 1f)
            {
                return;
            }

            _tick = 0f;
            Refresh();
        }

        private void OnClick()
        {
            if (_lives != null && !_lives.IsFull && _popup != null)
            {
                _popup.Open();
            }
        }

        private void Refresh()
        {
            if (_lives == null)
            {
                return;
            }

            int count = _lives.Current;
            if (countText != null)
            {
                countText.SetText("{0}", count);
            }

            if (timerText != null)
            {
                timerText.SetText(_lives.IsFull ? FullLabel : LivesService.FormatTime(_lives.SecondsToNext));
            }

            if (_lastCount >= 0 && count != _lastCount)
            {
                Punch();
            }

            _lastCount = count;
        }

        private void Punch()
        {
            if (icon == null || !isActiveAndEnabled)
            {
                return;
            }

            _punch?.Kill();
            icon.localScale = Vector3.one;
            _punch = icon.DOPunchScale(Vector3.one * 0.25f, 0.35f, 6, 0.6f)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (icon != null)
                    {
                        icon.localScale = Vector3.one;
                    }
                });
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }
        }
#endif
    }
}
