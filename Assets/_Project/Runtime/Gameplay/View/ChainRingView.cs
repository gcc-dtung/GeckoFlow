using System;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị một vòng xích 3D quấn vuông góc quanh thân tắc kè bị khóa (<c>ChainRing_Silver</c> / <c>ChainRing_Gold</c>).
    /// Gốc prefab ở đáy vòng xích nên đặt tại độ cao mặt sàn dưới thân tắc kè; trục +Z của vòng song song hướng thân.
    /// </summary>
    public class ChainRingView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _sharedPropBlock;

        /// <summary>Tỉ lệ vòng xích theo kích thước ô để ôm sát bề ngang thân 0,81 ô mà không bị da xuyên qua.</summary>
        private const float RingScaleFactor = 0.92f; // T-105: mắt xích nhỏ, ôm sát thân (trước 1,08)
        private const float CenterHeightRatio = 0.44f;
        private const float SnapPopScale = 1.16f;
        private const float SnapPopDuration = 0.045f;

        [SerializeField] private Transform modelRoot;
        [SerializeField] private Renderer[] tintRenderers;

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _lastTangent = Vector3.forward;
        private Tween _snapTween;
        private bool _isBreaking;

        /// <summary>Hướng tiếp tuyến thân gần nhất của vòng xích (dùng cho hướng bắn mắt xích khi vỡ).</summary>
        public Vector3 LastTangent => _lastTangent;

        private void OnDisable()
        {
            KillSnapTween();
        }

        private void OnDestroy()
        {
            KillSnapTween();
        }

        /// <summary>Đặt lại tỉ lệ, màu và tắt tween trước khi thuê hoặc trả vòng xích về pool.</summary>
        public void ResetVisual()
        {
            KillSnapTween();
            _isBreaking = false;
            _baseScale = Vector3.one;
            _lastTangent = Vector3.forward;

            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            if (modelRoot != null && !modelRoot.gameObject.activeSelf)
            {
                modelRoot.gameObject.SetActive(true);
            }

            SetTint(null);
        }

        /// <summary>
        /// Tô màu kim loại cho submesh 0 (dùng cho xích đồng từ bản Silver); truyền <c>null</c> để giữ material gốc.
        /// </summary>
        public void SetTint(Color? tint)
        {
            if (tintRenderers == null)
            {
                return;
            }

            if (tint.HasValue)
            {
                if (_sharedPropBlock == null)
                {
                    _sharedPropBlock = new MaterialPropertyBlock();
                }

                for (int i = 0; i < tintRenderers.Length; i++)
                {
                    Renderer r = tintRenderers[i];
                    if (r == null)
                    {
                        continue;
                    }

                    r.GetPropertyBlock(_sharedPropBlock, 0);
                    _sharedPropBlock.SetColor(BaseColorId, tint.Value);
                    _sharedPropBlock.SetColor(ColorId, tint.Value);
                    r.SetPropertyBlock(_sharedPropBlock, 0);
                }
            }
            else
            {
                for (int i = 0; i < tintRenderers.Length; i++)
                {
                    Renderer r = tintRenderers[i];
                    if (r != null)
                    {
                        r.SetPropertyBlock(null, 0);
                    }
                }
            }
        }

        /// <summary>Đặt vòng xích tại ô thân với mặt phẳng vòng vuông góc theo tiếp tuyến <paramref name="bodyTangent"/>.</summary>
        public void Place(Vector3 floorWorldPos, Vector3 bodyTangent, float cellSize)
        {
            // Nằm theo mặt bảng (bảng nghiêng theo camera): pháp tuyến = trục lên của cha.
            Vector3 up = transform.parent != null ? transform.parent.up : Vector3.up;
            bodyTangent = Vector3.ProjectOnPlane(bodyTangent, up);
            if (bodyTangent.sqrMagnitude > 1e-6f)
            {
                _lastTangent = bodyTangent.normalized;
            }

            transform.position = floorWorldPos;
            transform.rotation = Quaternion.LookRotation(_lastTangent, up);
            _baseScale = Vector3.one * (cellSize * RingScaleFactor);

            if (!_isBreaking)
            {
                transform.localScale = _baseScale;
            }
        }

        /// <summary>Tâm vòng xích trong không gian thế giới (để phát chớp sáng và hạt mảnh xích).</summary>
        public Vector3 GetCenterWorldPosition(float cellSize)
        {
            return transform.position + (Vector3.up * (cellSize * CenterHeightRatio));
        }

        /// <summary>Bung căng nhẹ rồi đứt ẩn ngay khi tia sáng mở khóa quét qua vòng xích này.</summary>
        public void PlaySnap(Action onSnapped)
        {
            KillSnapTween();
            if (!gameObject.activeInHierarchy)
            {
                _isBreaking = false;
                onSnapped?.Invoke();
                return;
            }

            _isBreaking = true;
            Transform target = transform;
            Action cb = onSnapped;

            Tween tween = null;
            tween = target
                .DOScale(_baseScale * SnapPopScale, SnapPopDuration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (_snapTween == tween)
                    {
                        _snapTween = null;
                    }

                    _isBreaking = false;
                    if (target != null)
                    {
                        target.localScale = _baseScale;
                        target.gameObject.SetActive(false);
                    }

                    cb?.Invoke();
                })
                .OnKill(() =>
                {
                    if (_snapTween == tween)
                    {
                        _snapTween = null;
                    }

                    _isBreaking = false;
                    if (target != null)
                    {
                        target.localScale = _baseScale;
                    }
                });

            _snapTween = tween;
        }

        private void KillSnapTween()
        {
            if (_snapTween != null)
            {
                Tween prev = _snapTween;
                _snapTween = null;
                prev.Kill();
            }
        }
    }
}
