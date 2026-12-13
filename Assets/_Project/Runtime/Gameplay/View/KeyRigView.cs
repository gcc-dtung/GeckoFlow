using System;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị vòng dây thừng vàng và chìa khóa 3D trên cổ tắc kè mang chìa (<c>KeyRig_Silver</c> / <c>KeyRig_Gold</c>).
    /// Khi tắc kè chui lỗ, dây ẩn theo tắc kè, chìa tách ra bật vệt sáng (<see cref="TrailRenderer"/>) bay theo cung tới ổ khóa
    /// rồi cắm xoay vào lỗ khóa bằng DOTween.
    /// </summary>
    public class KeyRigView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static MaterialPropertyBlock _sharedPropBlock;

        /// <summary>Tỉ lệ rig theo kích thước ô để dây thừng ôm gọn cổ tắc kè (rộng 0,81 ô).</summary>
        private const float RigScaleFactor = 1.08f;

        private const float FlyDuration = 0.30f;
        private const float ArcHeightCells = 1.45f;
        private const float ArcSideCurveCells = 0.42f;
        private const float KeyAboveLockCells = 0.62f;
        private const float KeyPlungeDepthCells = 0.34f;
        private const float InsertDuration = 0.09f;
        private const float VanishDuration = 0.09f;
        private const float SparkleInterval = 0.032f;

        [SerializeField] private Transform modelRoot;
        [SerializeField] private Transform ropeRoot;
        [SerializeField] private Transform keyModel;
        [SerializeField] private Renderer keyRenderer;
        [SerializeField] private TrailRenderer trail;

        private bool _baseCaptured;
        private Vector3 _modelRootBasePos;
        private Vector3 _keyBasePos;
        private Quaternion _keyBaseRot;
        private Vector3 _keyBaseScale = Vector3.one;
        private bool _isFlying;
        private Sequence _flySequence;

        /// <summary>Đúng khi chìa đã tách khỏi dây và đang bay / cắm vào ổ khóa.</summary>
        public bool IsFlying => _isFlying;

        /// <summary>Vị trí thế giới hiện tại của chìa khóa.</summary>
        public Vector3 KeyWorldPosition => keyModel != null ? keyModel.position : transform.position;

        private void Awake()
        {
            CaptureBasePose();
            ResetTrail();
        }

        private void OnDisable()
        {
            KillFlySequence();
            ResetTrail();
        }

        private void OnDestroy()
        {
            KillFlySequence();
        }

        /// <summary>Khôi phục dây thừng, chìa và tắt vệt sáng trước khi thuê hoặc trả về pool.</summary>
        public void ResetVisual()
        {
            CaptureBasePose();
            KillFlySequence();
            _isFlying = false;

            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (modelRoot != null)
            {
                modelRoot.localPosition = _modelRootBasePos;
                if (!modelRoot.gameObject.activeSelf)
                {
                    modelRoot.gameObject.SetActive(true);
                }
            }

            if (ropeRoot != null && !ropeRoot.gameObject.activeSelf)
            {
                ropeRoot.gameObject.SetActive(true);
            }

            if (keyModel != null)
            {
                keyModel.localPosition = _keyBasePos;
                keyModel.localRotation = _keyBaseRot;
                keyModel.localScale = _keyBaseScale;
                if (!keyModel.gameObject.activeSelf)
                {
                    keyModel.gameObject.SetActive(true);
                }
            }

            ResetTrail();
            SetTint(null);
        }

        /// <summary>
        /// Tô màu kim loại chỉ cho thân chìa (<c>Key1</c>, submesh 0) khi dùng chìa đồng; dây thừng vàng giữ nguyên.
        /// Truyền <c>null</c> để trả về material Bạc / Vàng gốc.
        /// </summary>
        public void SetTint(Color? tint)
        {
            if (keyRenderer == null)
            {
                return;
            }

            if (tint.HasValue)
            {
                if (_sharedPropBlock == null)
                {
                    _sharedPropBlock = new MaterialPropertyBlock();
                }

                keyRenderer.GetPropertyBlock(_sharedPropBlock, 0);
                _sharedPropBlock.SetColor(BaseColorId, tint.Value);
                _sharedPropBlock.SetColor(ColorId, tint.Value);
                keyRenderer.SetPropertyBlock(_sharedPropBlock, 0);
            }
            else
            {
                keyRenderer.SetPropertyBlock(null, 0);
            }
        }

        /// <summary>Đặt dây thừng và chìa ôm quanh cổ tắc kè (ngay sau đầu) theo hướng bò hiện tại.</summary>
        public void PlaceOnNeck(Vector3 neckBaseWorldPos, Vector3 headForward, float cellSize)
        {
            if (_isFlying)
            {
                return;
            }

            // Nằm theo mặt bảng (bảng nghiêng T-104), như LockRigView.Place: pháp tuyến = trục lên của cha.
            Vector3 up = transform.parent != null ? transform.parent.up : Vector3.up;
            headForward = Vector3.ProjectOnPlane(headForward, up);
            Vector3 backDir = headForward.sqrMagnitude > 1e-6f ? -headForward.normalized : Vector3.ProjectOnPlane(Vector3.forward, up).normalized;

            transform.position = neckBaseWorldPos;
            transform.rotation = Quaternion.LookRotation(backDir, up);
            transform.localScale = Vector3.one * (cellSize * RigScaleFactor);
        }

        /// <summary>
        /// Tách chìa khỏi dây thừng (dây ẩn ngay theo tắc kè chui lỗ), bật trail sáng và bay theo cung 0,3 s
        /// từ <paramref name="startWorldPos"/> tới ổ khóa, sau đó cắm xoay vào lỗ khóa và biến mất.
        /// </summary>
        public void PlayFlyAndInsert(
            Vector3 startWorldPos,
            Func<Vector3> getTargetLockBodyPos,
            float cellSize,
            Action<Vector3> onSparkleStep,
            Action onKeyInserted,
            Action onFinished)
        {
            CaptureBasePose();
            KillFlySequence();

            if (!gameObject.activeInHierarchy)
            {
                _isFlying = false;
                onKeyInserted?.Invoke();
                onFinished?.Invoke();
                return;
            }

            _isFlying = true;
            Quaternion startKeyRot = keyModel != null ? keyModel.rotation : transform.rotation;

            if (ropeRoot != null && ropeRoot.gameObject.activeSelf)
            {
                ropeRoot.gameObject.SetActive(false);
            }

            float baseScaleScalar = cellSize * RigScaleFactor;
            transform.position = startWorldPos;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * baseScaleScalar;

            if (modelRoot != null)
            {
                modelRoot.localPosition = Vector3.zero;
            }

            if (keyModel != null)
            {
                keyModel.localPosition = Vector3.zero;
                keyModel.rotation = startKeyRot;
                keyModel.localScale = _keyBaseScale;
            }

            if (trail != null)
            {
                trail.widthMultiplier = cellSize * 0.28f;
                trail.Clear();
                trail.emitting = true;
            }

            Vector3 initialTarget = getTargetLockBodyPos != null ? getTargetLockBodyPos() : startWorldPos;
            Vector3 flatDelta = initialTarget - startWorldPos;
            flatDelta.y = 0f;
            Vector3 sideDir = flatDelta.sqrMagnitude > 1e-5f
                ? Vector3.Cross(Vector3.up, flatDelta.normalized)
                : Vector3.right;

            // Khi bay tới ổ khóa, dựng chìa thẳng đứng mũi chĩa xuống lỗ khóa (-Y) và hơi nghiêng nhẹ trước khi vặn.
            Quaternion arriveKeyRot = Quaternion.Euler(0f, -25f, 0f);
            Quaternion turnedKeyRot = Quaternion.Euler(0f, 70f, 0f);

            float progress = 0f;
            float nextSparkleT = 0f;
            Transform root = transform;
            Transform km = keyModel;

            Sequence seq = DOTween.Sequence().SetLink(gameObject);

            // Pha 1: chìa bay theo đường cong Bezier bậc 2 từ miệng lỗ tới phía trên ổ khóa (~0,3 s).
            seq.Append(
                DOTween.To(() => progress, value =>
                {
                    progress = value;
                    Vector3 targetBody = getTargetLockBodyPos != null ? getTargetLockBodyPos() : initialTarget;
                    Vector3 endPos = targetBody + (Vector3.up * (cellSize * KeyAboveLockCells));
                    Vector3 midPos = ((startWorldPos + endPos) * 0.5f)
                        + (Vector3.up * (cellSize * ArcHeightCells))
                        + (sideDir * (cellSize * ArcSideCurveCells));

                    float u = 1f - value;
                    Vector3 pos = (u * u * startWorldPos)
                        + (2f * u * value * midPos)
                        + (value * value * endPos);
                    root.position = pos;

                    float scaleBoost = 1f + (0.20f * Mathf.Sin(value * Mathf.PI));
                    root.localScale = Vector3.one * (baseScaleScalar * scaleBoost);

                    if (km != null)
                    {
                        km.rotation = Quaternion.Slerp(startKeyRot, arriveKeyRot, value);
                    }

                    if (onSparkleStep != null && value * FlyDuration >= nextSparkleT)
                    {
                        nextSparkleT += SparkleInterval;
                        onSparkleStep(pos);
                    }
                }, 1f, FlyDuration).SetEase(Ease.InOutQuad));

            // Cắm chìa xuống lỗ khóa và vặn xoay.
            seq.AppendCallback(() =>
            {
                if (trail != null)
                {
                    trail.emitting = false;
                }
            });

            float insertT = 0f;
            seq.Append(
                DOTween.To(() => insertT, value =>
                {
                    insertT = value;
                    Vector3 targetBody = getTargetLockBodyPos != null ? getTargetLockBodyPos() : initialTarget;
                    float height = Mathf.Lerp(KeyAboveLockCells, KeyAboveLockCells - KeyPlungeDepthCells, value);
                    root.position = targetBody + (Vector3.up * (cellSize * height));
                    root.localScale = Vector3.one * baseScaleScalar;

                    if (km != null)
                    {
                        km.rotation = Quaternion.Slerp(arriveKeyRot, turnedKeyRot, value);
                    }
                }, 1f, InsertDuration).SetEase(Ease.InOutBack));

            Action insertedCb = onKeyInserted;
            seq.AppendCallback(() => insertedCb?.Invoke());

            // Thu chìa biến mất gọn ngay khi ổ khóa bật mở / nhún xong.
            if (km != null)
            {
                seq.Append(km.DOScale(Vector3.zero, VanishDuration).SetEase(Ease.InBack));
            }
            else
            {
                seq.AppendInterval(VanishDuration);
            }

            Action finishedCb = onFinished;
            seq.OnComplete(() =>
            {
                if (_flySequence == seq)
                {
                    _flySequence = null;
                }

                _isFlying = false;
                ResetTrail();
                finishedCb?.Invoke();
            });
            seq.OnKill(() =>
            {
                if (_flySequence == seq)
                {
                    _flySequence = null;
                }

                _isFlying = false;
                ResetTrail();
            });

            _flySequence = seq;
        }

        private void CaptureBasePose()
        {
            if (_baseCaptured)
            {
                return;
            }

            _baseCaptured = true;
            if (modelRoot != null)
            {
                _modelRootBasePos = modelRoot.localPosition;
            }

            if (keyModel != null)
            {
                _keyBasePos = keyModel.localPosition;
                _keyBaseRot = keyModel.localRotation;
                _keyBaseScale = keyModel.localScale;
            }
        }

        private void ResetTrail()
        {
            if (trail != null)
            {
                trail.emitting = false;
                trail.Clear();
            }
        }

        private void KillFlySequence()
        {
            if (_flySequence != null)
            {
                Sequence prev = _flySequence;
                _flySequence = null;
                prev.Kill();
            }
        }
    }
}
