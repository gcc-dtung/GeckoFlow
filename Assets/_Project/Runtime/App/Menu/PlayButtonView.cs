using System;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>
    /// Nút PLAY trên Home: hiển thị "Level n" theo tiến trình hiện tại, thở nhẹ bằng DOTween để mời bấm;
    /// bấm -> <see cref="ScreenFlow.Play"/>.
    /// SnackyGo chưa dùng DifficultyTheme nên luôn hiển thị kiểu thường (<c>hardFrame</c> tắt).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class PlayButtonView : MonoBehaviour
    {
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private float breathScale = 1.04f;
        [SerializeField] private float breathDuration = 0.9f;

        [Header("Độ khó")]
        [SerializeField] private Image frame;          // khung thường (ảnh của nút)
        [SerializeField] private Image fill;           // mặt nút
        [SerializeField] private GameObject hardFrame; // khung mức khó (tắt ở kiểu thường)
        [SerializeField] private TMP_Text tabText;
#pragma warning disable CS0414 // Giữ field serialized khớp prefab PawShika cho theme độ khó sau này
        [SerializeField] private Vector2 hardFillSize = new Vector2(490f, 190f);
#pragma warning restore CS0414
        [SerializeField] private Button button;

        private ScreenFlow _screens;
        private Func<int> _getLevelNumber;

        private Sprite _normalFill;
        private Vector2 _normalFillSize;
        private Color _normalFrameColor;
        private Sprite _normalFrameSprite;
        private Vector2 _normalRootSize;
        private Material _normalLevelMaterial;
        private bool _cached;
        private bool _buttonBound;

        private Tween _breath;

        /// <summary>HomePanel gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ScreenFlow screens, Func<int> currentLevelNumber)
        {
            _screens = screens;
            _getLevelNumber = currentLevelNumber;
            BindButton();
            Refresh();
        }

        private void Awake()
        {
            BindButton();
            CacheNormal();
        }

        private void OnEnable()
        {
            BindButton();
            EventBus<LevelCompletedEvent>.Subscribe(OnLevelCompleted);
            EventBus<ScreenChangedEvent>.Subscribe(OnScreenChanged);
            Refresh();
            StartBreath();
        }

        private void OnDisable()
        {
            EventBus<LevelCompletedEvent>.Unsubscribe(OnLevelCompleted);
            EventBus<ScreenChangedEvent>.Unsubscribe(OnScreenChanged);
            KillBreath();
        }

        private void OnDestroy()
        {
            UnbindButton();
            KillBreath();
        }

        /// <summary>Làm mới chữ "Level n" và đảm bảo trạng thái hiển thị kiểu thường.</summary>
        public void Refresh()
        {
            int number = _getLevelNumber != null ? Mathf.Max(1, _getLevelNumber()) : 1;
            SetLevel(number);
        }

        private void OnClick()
        {
            if (_screens != null)
            {
                _screens.Play();
            }
        }

        private void OnLevelCompleted(LevelCompletedEvent _) => Refresh();

        private void OnScreenChanged(ScreenChangedEvent e)
        {
            if (e.IsMenu)
            {
                Refresh();
            }
        }

        private void SetLevel(int number)
        {
            if (levelText != null)
            {
                levelText.SetText("Level {0}", number);
            }

            ApplyNormalStyle();
        }

        private void CacheNormal()
        {
            if (_cached)
            {
                return;
            }

            _cached = true;
            if (fill != null)
            {
                _normalFill = fill.sprite;
                _normalFillSize = fill.rectTransform.sizeDelta;
            }

            if (levelText != null)
            {
                _normalLevelMaterial = levelText.fontSharedMaterial;
            }

            if (frame != null)
            {
                _normalFrameColor = frame.color;
                _normalFrameSprite = frame.sprite;
            }

            _normalRootSize = ((RectTransform)transform).sizeDelta;
        }

        private void ApplyNormalStyle()
        {
            CacheNormal();

            if (frame != null)
            {
                frame.enabled = true;
                frame.color = _normalFrameColor;
                frame.sprite = _normalFrameSprite;
            }

            RectTransform root = (RectTransform)transform;
            root.sizeDelta = _normalRootSize;

            if (hardFrame != null)
            {
                hardFrame.SetActive(false);
            }

            if (fill != null)
            {
                fill.sprite = _normalFill;
                fill.rectTransform.sizeDelta = _normalFillSize;
            }

            if (levelText != null && _normalLevelMaterial != null)
            {
                levelText.fontSharedMaterial = _normalLevelMaterial;
            }
        }

        private void StartBreath()
        {
            KillBreath();
            transform.localScale = Vector3.one;
            if (!Application.isPlaying)
            {
                return;
            }

            Tween tween = null;
            tween = transform.DOScale(breathScale, breathDuration)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    transform.localScale = Vector3.one;
                    if (_breath == tween)
                    {
                        _breath = null;
                    }
                });
            _breath = tween;
        }

        private void KillBreath()
        {
            _breath?.Kill();
            _breath = null;
            transform.localScale = Vector3.one;
        }

        private void BindButton()
        {
            if (_buttonBound || button == null)
            {
                return;
            }

            button.onClick.AddListener(OnClick);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound || button == null)
            {
                return;
            }

            button.onClick.RemoveListener(OnClick);
            _buttonBound = false;
        }

#if UNITY_EDITOR
        // Editor tự điền tham chiếu (lúc chạy không GetComponent)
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
