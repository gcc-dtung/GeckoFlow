using DG.Tweening;
using SnackyGo.Core.Foundation;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Features.Settings
{
    public enum SettingType
    {
        Music,
        Sound,
        Vibrate,
        VividColors
    }

    /// <summary>
    /// Một công tắc trong popup cài đặt: bật = nền xanh + núm bên phải, tắt = nền xám + núm bên trái.
    /// Bấm sẽ đảo cài đặt trong <see cref="AudioManager"/> (lưu section save "settings").
    /// Cài đặt đổi ở đâu cũng vẽ lại theo <see cref="AudioManager.SettingsChanged"/>.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class SettingToggleView : MonoBehaviour
    {
        [SerializeField] private SettingType type;
        [SerializeField] private Image background;
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private GameObject offMark;
        [SerializeField] private RectTransform knob;     // núm công tắc (có thể trống): bật ở phải, tắt ở trái
        [SerializeField] private float knobOffset = 50f;
        [SerializeField] private Button button;

        private Tween _knobTween;

        private void Awake()
        {
            if (button != null)
            {
                button.onClick.AddListener(Toggle);
            }
        }

        private void OnEnable()
        {
            AudioManager.SettingsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            AudioManager.SettingsChanged -= Refresh;
            KillKnobTween();
        }

        private void OnDestroy()
        {
            KillKnobTween();
            if (button != null)
            {
                button.onClick.RemoveListener(Toggle);
            }
        }

        private bool IsOn
        {
            get
            {
                switch (type)
                {
                    case SettingType.Music:
                        return AudioManager.MusicOn;
                    case SettingType.Sound:
                        return AudioManager.SoundOn;
                    case SettingType.VividColors:
                        return AudioManager.VividColorsOn;
                    default:
                        return AudioManager.VibrateOn;
                }
            }
            set
            {
                switch (type)
                {
                    case SettingType.Music:
                        AudioManager.MusicOn = value;
                        break;
                    case SettingType.Sound:
                        AudioManager.SoundOn = value;
                        break;
                    case SettingType.VividColors:
                        AudioManager.VividColorsOn = value;
                        break;
                    default:
                        AudioManager.VibrateOn = value;
                        break;
                }
            }
        }

        private void Toggle()
        {
            IsOn = !IsOn;
            if (type == SettingType.Vibrate && IsOn)
            {
                AudioManager.Vibrate(); // vừa bật rung: rung thử 1 cái
            }
        }

        private void Refresh()
        {
            bool on = IsOn;
            if (background != null)
            {
                Sprite sprite = on ? onSprite : offSprite;
                if (sprite != null)
                {
                    background.sprite = sprite;
                }
            }

            if (offMark != null)
            {
                offMark.SetActive(!on);
            }

            if (knob != null)
            {
                KillKnobTween();
                float targetX = on ? knobOffset : -knobOffset;
                if (isActiveAndEnabled && !Mathf.Approximately(knob.anchoredPosition.x, targetX))
                {
                    Tween tween = null;
                    tween = knob.DOAnchorPosX(targetX, 0.15f)
                        .SetEase(Ease.OutQuad)
                        .SetUpdate(true)
                        .SetLink(gameObject)
                        .OnKill(() =>
                        {
                            if (_knobTween == tween)
                            {
                                _knobTween = null;
                            }
                        });
                    _knobTween = tween;
                }
                else
                {
                    knob.anchoredPosition = new Vector2(targetX, knob.anchoredPosition.y);
                }
            }
        }

        private void KillKnobTween()
        {
            _knobTween?.Kill();
            _knobTween = null;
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
