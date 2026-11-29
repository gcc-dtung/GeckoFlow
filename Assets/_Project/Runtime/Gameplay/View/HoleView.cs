using System;
using DG.Tweening;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị một ô lỗ trên bảng tắc kè (vòng màu bên ngoài và lõi tối ở giữa).
    /// Áp màu qua <see cref="MaterialPropertyBlock"/> (<c>_BaseColor</c>), không cấp phát material lúc chạy.
    /// <para>
    /// Hiệu ứng chui lỗ theo Gecko Out: tắc kè bắt đầu chui thì lòng lỗ nở to (<see cref="PlayReceive"/>); chui hết thì bung hạt
    /// cùng màu và – nếu lỗ dùng 1 lần – vòng lỗ co lại rồi biến mất (<see cref="PlayConsume"/>).
    /// </para>
    /// </summary>
    public class HoleView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RingBandsId = Shader.PropertyToID("_RingBands");
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        private const float ReceiveCoreScale = 1.32f;
        private const float ReceiveRingScale = 1.06f;
        private const float ReceiveDuration = 0.12f;
        private const float ConsumeDelay = 0.14f;
        private const float ConsumePunch = 0.18f;
        private const float ConsumeShrinkDuration = 0.26f;
        private const float ConsumeVanishAfterglow = 0.52f;
        private const int VanishDustCount = 16;

        [SerializeField] private Renderer ring;
        [SerializeField] private Renderer core;
        [SerializeField] private Color coreColor = new Color(0.08f, 0.09f, 0.12f, 1f);
        [SerializeField] private Color usedColor = new Color(0.45f, 0.48f, 0.52f, 1f);

        [Tooltip("Hạt bung ra khi tắc kè chui hết (màu lấy theo màu lỗ lúc chạy). Không gán thì bỏ qua.")]
        [SerializeField] private ParticleSystem burst;

        private MaterialPropertyBlock _propertyBlock;
        private Color _ringColor = Color.white;
        private bool _isUsed;
        private bool _isGone;
        private Vector3 _ringBaseScale = Vector3.one;
        private Vector3 _coreBaseScale = Vector3.one;
        private bool _scalesCaptured;
        private Sequence _sequence;

        /// <summary>Đúng nếu lỗ đã biến mất khỏi bảng và đang ẩn.</summary>
        public bool IsGone => _isGone;

        /// <summary>Đúng nếu lỗ vĩnh viễn đã dùng xong và đang hóa xám.</summary>
        public bool IsUsed => _isUsed;

        /// <summary>Đúng khi đang chạy hiệu ứng nở / bung / co (BoardView không làm mới trạng thái lỗ lúc này).</summary>
        public bool IsBusy => _sequence != null && _sequence.IsActive();

        /// <summary>Đặt lại trạng thái ban đầu khi lấy từ pool cho màn mới.</summary>
        public void ResetView()
        {
            KillSequence();
            ClearBurst();
            CaptureScales();
            RestoreScales();
            _isUsed = false;
            _isGone = false;
            ApplyColor(core, coreColor);
        }

        /// <summary>Đặt màu vòng lỗ (hiển thị màu xám nếu lỗ đang ở trạng thái đã dùng).</summary>
        public void SetColor(Color color)
        {
            _ringColor = color;
            ApplyColor(ring, _isUsed ? usedColor : _ringColor);
            ApplyColor(core, coreColor);
        }

        /// <summary>Ẩn hoặc hiện lỗ khi lỗ biến mất khỏi bảng.</summary>
        public void SetGone(bool gone)
        {
            KillSequence();
            if (gone)
            {
                ClearBurst();
            }

            CaptureScales();
            RestoreScales();
            _isGone = gone;
            gameObject.SetActive(!gone);
        }

        /// <summary>Bật/tắt trạng thái đã dùng (hóa xám cho lỗ vĩnh viễn).</summary>
        public void SetUsed(bool used)
        {
            _isUsed = used;
            ApplyColor(ring, _isUsed ? usedColor : _ringColor);
        }

        /// <summary>Tắc kè bắt đầu chui vào: lòng lỗ nở to, vòng hơi phình.</summary>
        public void PlayReceive()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            KillSequence();
            CaptureScales();
            RestoreScales();

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            if (core != null)
            {
                seq.Join(core.transform.DOScale(_coreBaseScale * ReceiveCoreScale, ReceiveDuration).SetEase(Ease.OutQuad));
            }

            if (ring != null)
            {
                seq.Join(ring.transform.DOScale(_ringBaseScale * ReceiveRingScale, ReceiveDuration).SetEase(Ease.OutQuad));
            }

            TrackSequence(seq);
        }

        /// <summary>
        /// Tắc kè đã chui hết: lấp lánh màu <paramref name="effectColor"/> (mặc định màu vòng lỗ) ở miệng lỗ;
        /// lỗ hết lượt (<paramref name="disappear"/>) thì co nhỏ rồi biến mất, sau đó bung bụi sao cùng màu nở ra rồi mờ.
        /// Lỗ còn dùng tiếp thì lòng thu về cỡ cũ. Xong thì gọi <paramref name="onComplete"/>.
        /// </summary>
        public void PlayConsume(bool disappear, Action onComplete, Color? effectColor = null)
        {
            if (!gameObject.activeInHierarchy)
            {
                if (disappear)
                {
                    SetGone(true);
                }

                onComplete?.Invoke();
                return;
            }

            KillSequence();
            CaptureScales();

            Color burstColor = effectColor ?? (_isUsed ? usedColor : _ringColor);
            PlayBurst(burstColor);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            if (disappear)
            {
                seq.AppendInterval(ConsumeDelay);
                if (ring != null)
                {
                    seq.Append(ring.transform.DOScale(_ringBaseScale * (1f + ConsumePunch), 0.08f).SetEase(Ease.OutQuad));
                    seq.Append(ring.transform.DOScale(Vector3.zero, ConsumeShrinkDuration).SetEase(Ease.InBack));
                }

                if (core != null)
                {
                    seq.Insert(ConsumeDelay, core.transform.DOScale(Vector3.zero, ConsumeShrinkDuration + 0.08f).SetEase(Ease.InQuad));
                }

                seq.AppendCallback(() => PlayVanishDust(burstColor));
                seq.AppendInterval(ConsumeVanishAfterglow);

                seq.OnComplete(() =>
                {
                    _sequence = null;
                    SetGone(true);
                    onComplete?.Invoke();
                });
            }
            else
            {
                if (core != null)
                {
                    seq.Join(core.transform.DOScale(_coreBaseScale, 0.18f).SetEase(Ease.OutBack));
                }

                if (ring != null)
                {
                    seq.Join(ring.transform.DOPunchScale(_ringBaseScale * ConsumePunch, 0.25f, 6, 0.6f));
                }

                seq.OnComplete(() =>
                {
                    _sequence = null;
                    RestoreScales();
                    onComplete?.Invoke();
                });
            }

            TrackSequence(seq);
        }

        private void PlayBurst(Color color)
        {
            if (burst == null)
            {
                return;
            }

            ParticleSystem.MainModule main = burst.main;
            main.startColor = color;
            burst.Clear(true);
            burst.Play(true);
        }

        private void PlayVanishDust(Color color)
        {
            if (burst == null)
            {
                return;
            }

            // Bụi sao / mảnh màu con ngoài nở tỏa quanh vị trí lỗ vừa biến mất rồi nhỏ dần và mờ đi.
            float angleStep = (Mathf.PI * 2f) / VanishDustCount;
            float baseAngle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            ParticleSystem.EmitParams emitParams = default;
            emitParams.applyShapeToPosition = false;

            for (int i = 0; i < VanishDustCount; i++)
            {
                float angle = baseAngle + (i * angleStep) + UnityEngine.Random.Range(-angleStep * 0.35f, angleStep * 0.35f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                float radius = UnityEngine.Random.Range(0.06f, 0.24f);
                float speed = UnityEngine.Random.Range(0.75f, 1.55f);

                emitParams.position = new Vector3(cosA * radius, 0f, sinA * radius);
                emitParams.velocity = new Vector3(cosA * speed, UnityEngine.Random.Range(0.05f, 0.22f), sinA * speed);
                emitParams.startSize = UnityEngine.Random.Range(0.14f, 0.28f);
                emitParams.startLifetime = UnityEngine.Random.Range(0.36f, 0.50f);
                emitParams.startColor = Color.Lerp(color, Color.white, UnityEngine.Random.Range(0.08f, 0.38f));
                emitParams.rotation = UnityEngine.Random.Range(0f, 360f);
                emitParams.angularVelocity = UnityEngine.Random.Range(-220f, 220f);
                burst.Emit(emitParams, 1);
            }
        }

        private void ClearBurst()
        {
            if (burst != null)
            {
                burst.Clear(true);
            }
        }

        private void OnDisable()
        {
            KillSequence();
        }

        private void OnDestroy()
        {
            KillSequence();
        }

        private void TrackSequence(Sequence seq)
        {
            _sequence = seq;
            seq.OnKill(() =>
            {
                if (_sequence == seq)
                {
                    _sequence = null;
                }
            });
        }

        private void KillSequence()
        {
            if (_sequence == null)
            {
                return;
            }

            Sequence s = _sequence;
            _sequence = null;
            s.Kill();
        }

        private void CaptureScales()
        {
            if (_scalesCaptured)
            {
                return;
            }

            _ringBaseScale = ring != null ? ring.transform.localScale : Vector3.one;
            _coreBaseScale = core != null ? core.transform.localScale : Vector3.one;
            _scalesCaptured = true;
        }

        private void RestoreScales()
        {
            if (ring != null)
            {
                ring.transform.localScale = _ringBaseScale;
            }

            if (core != null)
            {
                core.transform.localScale = _coreBaseScale;
            }
        }

        private void ApplyColor(Renderer targetRenderer, Color color)
        {
            if (targetRenderer == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            targetRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);

            if (targetRenderer == ring)
            {
                _propertyBlock.SetFloat(RingBandsId, 0.28f);
            }
            else if (targetRenderer == core)
            {
                _propertyBlock.SetColor(SpecColorId, Color.clear);
                _propertyBlock.SetColor(RimColorId, Color.clear);
            }

            targetRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
