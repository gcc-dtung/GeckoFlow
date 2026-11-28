using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị một dấu hiệu cơ chế trên bảng (khối băng, đá có số, ổ khóa, chìa, lỗ nhả tắc kè…).
    /// Dùng <see cref="MaterialPropertyBlock"/> (<c>_BaseColor</c>) để đổi màu không cấp phát material,
    /// chữ số TMP 3D xoay nhìn lên camera giống <see cref="TraySlotView"/>.
    /// </summary>
    public class MechanicMarker : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int CrackAmountId = Shader.PropertyToID("_CrackAmount");
        private static readonly int CrackSeedId = Shader.PropertyToID("_CrackSeed");
        private static readonly Quaternion CameraFacingRotation = Quaternion.Euler(90f, 0f, 0f);
        private static MaterialPropertyBlock _sharedPropBlock;

        private const float PunchAmount = 0.18f;
        private const float PunchDuration = 0.2f;
        private const int PunchVibrato = 6;
        private const float PunchElasticity = 0.6f;

        private const float BreakPopScale = 1.15f;
        private const float BreakPopDuration = 0.06f;
        private const float BreakShrinkDuration = 0.25f;

        [SerializeField] private Renderer body;
        [SerializeField] private Renderer icon;
        [SerializeField] private TextMeshPro countText;

        private Vector3 _baseScale = Vector3.one;
        private Tween _punchTween;
        private Tween _crackTween;
        private Sequence _breakSequence;
        private float _crackAmount;
        private bool _crackPropertyApplied;
        private bool _isBreaking;

        /// <summary>Đúng khi dấu hiệu đang chạy hoạt ảnh vỡ / biến mất.</summary>
        public bool IsBreaking => _isBreaking;

        /// <summary>Mức độ vết nứt hiện tại (<c>_CrackAmount</c> trong khoảng 0..1).</summary>
        public float CrackAmount => _crackAmount;

        private void Awake()
        {
            AlignCountText();
        }

        private void OnDisable()
        {
            KillTweens();
        }

        private void OnDestroy()
        {
            KillTweens();
        }

        /// <summary>Đặt màu cho khối / tấm thân chính bằng <see cref="MaterialPropertyBlock"/>.</summary>
        public void SetColor(Color color)
        {
            ApplyColor(body, color);
        }

        /// <summary>Đặt màu cho biểu tượng quad tùy chọn (bỏ qua nếu không gán <c>icon</c>).</summary>
        public void SetIconColor(Color color)
        {
            ApplyColor(icon, color);
        }

        /// <summary>Đặt ngay giá trị vết nứt <c>_CrackAmount</c> (0 = nguyên, 1 = nứt hết) qua <see cref="MaterialPropertyBlock"/>.</summary>
        public void SetCrackAmount(float amount)
        {
            KillCrackTween();
            ApplyCrackAmount(Mathf.Clamp01(amount));
        }

        /// <summary>Đặt hạt giống hoa văn vết nứt <c>_CrackSeed</c> qua <see cref="MaterialPropertyBlock"/> để các ô băng liền kề không giống hệt nhau.</summary>
        public void SetCrackSeed(float seed)
        {
            _crackPropertyApplied = true;
            ApplyFloat(body, CrackSeedId, seed);
        }

        /// <summary>Tween giá trị vết nứt <c>_CrackAmount</c> tới <paramref name="targetAmount"/> bằng DOTween.</summary>
        public void TweenCrackAmount(float targetAmount, float duration = IceVisual.CrackTweenDuration)
        {
            float clamped = Mathf.Clamp01(targetAmount);
            KillCrackTween();

            if (!gameObject.activeInHierarchy || duration <= 0f || Mathf.Approximately(_crackAmount, clamped))
            {
                ApplyCrackAmount(clamped);
                return;
            }

            Tween tween = null;
            tween = DOTween.To(() => _crackAmount, ApplyCrackAmount, clamped, duration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_crackTween == tween)
                    {
                        _crackTween = null;
                    }
                });

            _crackTween = tween;
        }

        /// <summary>Cập nhật số lượt hiển thị; <paramref name="n"/> ≤ 0 sẽ ẩn chữ số.</summary>
        public void SetCount(int n)
        {
            if (countText == null)
            {
                return;
            }

            if (n <= 0)
            {
                if (countText.gameObject.activeSelf)
                {
                    countText.gameObject.SetActive(false);
                }

                return;
            }

            AlignCountText();
            if (!countText.gameObject.activeSelf)
            {
                countText.gameObject.SetActive(true);
            }

            countText.SetText("{0:0}", n);
        }

        /// <summary>Bật hoặc tắt hiển thị biểu tượng quad tùy chọn.</summary>
        public void SetIconVisible(bool visible)
        {
            if (icon != null && icon.gameObject.activeSelf != visible)
            {
                icon.gameObject.SetActive(visible);
            }
        }

        /// <summary>Đặt vị trí thế giới và kích thước đồng đều theo <paramref name="size"/>.</summary>
        public void Place(Vector3 pos, float size)
        {
            transform.position = pos;
            _baseScale = Vector3.one * size;

            if (!_isBreaking && (_punchTween == null || !_punchTween.IsActive()))
            {
                transform.localScale = _baseScale;
            }
        }

        /// <summary>Nhấn nhún tỉ lệ nhẹ bằng DOTween khi số lượt giảm.</summary>
        public void PlayPunch()
        {
            if (_isBreaking || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillPunchTween();

            Transform target = transform;
            target.localScale = _baseScale;

            Tween tween = null;
            tween = target
                .DOPunchScale(_baseScale * PunchAmount, PunchDuration, PunchVibrato, PunchElasticity)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_punchTween == tween)
                    {
                        _punchTween = null;
                    }

                    if (target != null && !_isBreaking)
                    {
                        target.localScale = _baseScale;
                    }
                });

            _punchTween = tween;
        }

        /// <summary>Hoạt ảnh vỡ / mở: phình 15 % rồi co về 0 (InBack, 0,25 giây), sau đó ẩn và gọi <paramref name="onDone"/>.</summary>
        public void PlayBreak(Action onDone)
        {
            KillTweens();

            if (!gameObject.activeInHierarchy)
            {
                _isBreaking = false;
                gameObject.SetActive(false);
                onDone?.Invoke();
                return;
            }

            _isBreaking = true;
            Transform target = transform;
            target.localScale = _baseScale;

            Sequence seq = DOTween.Sequence();
            seq.Append(target.DOScale(_baseScale * BreakPopScale, BreakPopDuration).SetEase(Ease.OutQuad));
            seq.Append(target.DOScale(Vector3.zero, BreakShrinkDuration).SetEase(Ease.InBack));
            seq.SetLink(gameObject);

            Action callback = onDone;
            seq.OnComplete(() =>
            {
                if (_breakSequence == seq)
                {
                    _breakSequence = null;
                }

                _isBreaking = false;
                if (target != null)
                {
                    target.localScale = _baseScale;
                    target.gameObject.SetActive(false);
                }

                callback?.Invoke();
            });
            seq.OnKill(() =>
            {
                if (_breakSequence == seq)
                {
                    _breakSequence = null;
                }

                _isBreaking = false;
                if (target != null)
                {
                    target.localScale = _baseScale;
                }
            });

            _breakSequence = seq;
        }

        /// <summary>Đưa trạng thái hiển thị về gốc trước khi lấy ra hoặc trả về pool.</summary>
        public void ResetVisual()
        {
            KillTweens();
            _isBreaking = false;
            _baseScale = Vector3.one;

            if (_crackPropertyApplied)
            {
                ApplyCrackAmount(0f);
                ApplyFloat(body, CrackSeedId, 0f);
                _crackPropertyApplied = false;
            }
            else
            {
                _crackAmount = 0f;
            }

            Transform target = transform;
            target.localRotation = Quaternion.identity;
            target.localScale = _baseScale;

            AlignCountText();
            SetCount(0);
            SetIconVisible(false);
        }

        private void AlignCountText()
        {
            if (countText != null)
            {
                countText.transform.localRotation = CameraFacingRotation;
            }
        }

        private void KillTweens()
        {
            KillPunchTween();
            KillCrackTween();
            KillBreakSequence();
        }

        private void KillPunchTween()
        {
            if (_punchTween != null)
            {
                Tween prev = _punchTween;
                _punchTween = null;
                prev.Kill();
            }
        }

        private void KillCrackTween()
        {
            if (_crackTween != null)
            {
                Tween prev = _crackTween;
                _crackTween = null;
                prev.Kill();
            }
        }

        private void KillBreakSequence()
        {
            if (_breakSequence != null)
            {
                Sequence prev = _breakSequence;
                _breakSequence = null;
                prev.Kill();
            }
        }

        private void ApplyCrackAmount(float amount)
        {
            _crackAmount = amount;
            _crackPropertyApplied = true;
            ApplyFloat(body, CrackAmountId, amount);
        }

        private static void ApplyColor(Renderer target, Color color)
        {
            if (target == null)
            {
                return;
            }

            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            target.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetColor(BaseColorId, color);
            target.SetPropertyBlock(_sharedPropBlock);
        }

        private static void ApplyFloat(Renderer target, int propertyId, float value)
        {
            if (target == null)
            {
                return;
            }

            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            target.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetFloat(propertyId, value);
            target.SetPropertyBlock(_sharedPropBlock);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (body == null)
            {
                body = GetComponent<Renderer>();
            }

            AlignCountText();
        }
#endif
    }
}
