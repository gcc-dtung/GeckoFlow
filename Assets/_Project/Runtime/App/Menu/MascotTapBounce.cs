using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>
    /// Hiệu ứng nảy khi bấm vào linh vật ở màn Home: nhảy bật lên rồi đáp xuống đàn hồi kèm co giãn nhẹ,
    /// phát âm ngắn vui và rung nhẹ. Gán <c>target</c> là object cha (Mascot root) để không xung đột
    /// <c>anchoredPosition</c> với <see cref="SnackyGo.Shared.UIFloat"/> trên chính linh vật.
    /// </summary>
    public class MascotTapBounce : MonoBehaviour
    {
        private const float JumpHeight = 60f;
        private const float JumpUpDuration = 0.18f;
        private const float JumpDownDuration = 0.22f;
        private const float PunchDuration = 0.4f;
        private const int PunchVibrato = 7;
        private const float PunchElasticity = 0.6f;
        private static readonly Vector3 PunchScale = new Vector3(-0.1f, 0.14f, 0f);

        [SerializeField] private Button button;
        [SerializeField] private RectTransform target;
        [SerializeField] private SoundId tapSound = SoundId.SpawnerPop;

        private Vector2 _baseAnchoredPos;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseCaptured;
        private Sequence _bounceSequence;
        private bool _buttonBound;

        private void Awake()
        {
            CaptureBaseTransform();
            BindButton();
        }

        private void OnDisable()
        {
            KillBounce();
            RestoreBaseTransform();
        }

        private void OnDestroy()
        {
            KillBounce();
            UnbindButton();
        }

        private void OnTapped()
        {
            AudioManager.Play(tapSound);
            AudioManager.Vibrate(HapticType.Light);

            if (target == null || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                return;
            }

            CaptureBaseTransform();
            KillBounce();
            RestoreBaseTransform();

            float baseY = _baseAnchoredPos.y;
            Sequence seq = DOTween.Sequence();
            seq.Append(target.DOAnchorPosY(baseY + JumpHeight, JumpUpDuration).SetEase(Ease.OutQuad));
            seq.Append(target.DOAnchorPosY(baseY, JumpDownDuration).SetEase(Ease.OutBounce));
            seq.Insert(0f, target.DOPunchScale(PunchScale, PunchDuration, PunchVibrato, PunchElasticity));
            seq.SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_bounceSequence == seq)
                    {
                        RestoreBaseTransform();
                        _bounceSequence = null;
                    }
                });
            _bounceSequence = seq;
        }

        private void CaptureBaseTransform()
        {
            if (_baseCaptured || target == null)
            {
                return;
            }

            _baseAnchoredPos = target.anchoredPosition;
            _baseScale = target.localScale;
            _baseCaptured = true;
        }

        private void RestoreBaseTransform()
        {
            if (!_baseCaptured || target == null)
            {
                return;
            }

            target.anchoredPosition = _baseAnchoredPos;
            target.localScale = _baseScale;
        }

        private void KillBounce()
        {
            Sequence seq = _bounceSequence;
            _bounceSequence = null;
            seq?.Kill();
        }

        private void BindButton()
        {
            if (_buttonBound || button == null)
            {
                return;
            }

            button.onClick.AddListener(OnTapped);
            _buttonBound = true;
        }

        private void UnbindButton()
        {
            if (!_buttonBound || button == null)
            {
                return;
            }

            button.onClick.RemoveListener(OnTapped);
            _buttonBound = false;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }

            if (target == null)
            {
                target = transform as RectTransform;
            }
        }
#endif
    }
}
