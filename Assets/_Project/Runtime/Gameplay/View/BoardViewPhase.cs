using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hoạt ảnh chuyển phase như lật trang: bảng cũ trượt ra trái, bảng phase mới trượt vào từ phải.
    /// Gốc bảng = vị trí do <see cref="ApplyTilt"/> tính (lưu lại) + độ lệch X thế giới <c>_phaseOffset</c>; tween chỉ đổi độ lệch,
    /// nên đưa độ lệch về 0 (<see cref="ResetPhaseOffset"/>) là gốc bảng về đúng vị trí ApplyTilt.
    /// </summary>
    public partial class BoardView
    {
        // Quãng trượt = bề ngang vùng bảng × hệ số này (đủ ra khỏi màn hình).
        private const float PhaseSlideFactor = 1.3f;

        private Tween _phaseTween;
        private float _phaseOffset;
        private float _phaseSlideDistance;
        private Vector3 _tiltPosition;
        private bool _tiltValid;

        private bool IsPhaseTweenActive => _phaseTween != null && _phaseTween.IsActive();

        /// <summary>Bảng cũ trượt sang trái ra khỏi màn hình rồi gọi <paramref name="onDone"/>.</summary>
        /// <summary>Độ lệch ngang hiện tại của bảng khi chuyển phase (0 lúc đứng yên); view đặt theo tọa độ thế giới dùng để bám theo.</summary>
        internal float PhaseOffset => _phaseOffset;

        internal void PlayPhaseSlideOut(float duration, TweenCallback onDone)
        {
            StartPhaseTween(0f, -_phaseSlideDistance, duration, Ease.InBack, onDone);
        }

        /// <summary>Bảng mới trượt vào từ bên phải về đúng chỗ, xong thì rắn pop theo sóng rồi gọi <paramref name="onDone"/>.</summary>
        internal void PlayPhaseSlideIn(float duration, TweenCallback onDone = null)
        {
            StartPhaseTween(_phaseSlideDistance, 0f, duration, Ease.OutBack, () =>
            {
                PlaySnakeIntro(0f);
                onDone?.Invoke();
            });
        }

        private void StartPhaseTween(float from, float to, float duration, Ease ease, TweenCallback onDone)
        {
            KillPhaseTween();
            SetPhaseOffset(from);
            Tween tween = DOTween.To(() => _phaseOffset, SetPhaseOffset, to, duration).SetEase(ease).SetLink(gameObject);
            tween.OnComplete(onDone);
            tween.OnKill(() =>
            {
                if (_phaseTween == tween)
                {
                    _phaseTween = null;
                }
            });
            _phaseTween = tween;
        }

        /// <summary>Kill tween chuyển phase và trả gốc bảng về đúng vị trí ApplyTilt.</summary>
        private void ResetPhaseOffset()
        {
            KillPhaseTween();
            SetPhaseOffset(0f);
        }

        private void KillPhaseTween()
        {
            if (_phaseTween != null)
            {
                _phaseTween.Kill();
                _phaseTween = null;
            }
        }

        private void SetPhaseOffset(float offset)
        {
            _phaseOffset = offset;
            if (_tiltValid)
            {
                GetContainer().position = _tiltPosition + (Vector3.right * _phaseOffset);
            }
        }

        private void OnDisable()
        {
            ResetPhaseOffset();
        }
    }
}
