using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị ổ khóa 3D kèm vòng xích quanh đầu / cổ tắc kè bị khóa (<c>LockRig_Silver</c> / <c>LockRig_Gold</c>).
    /// Quai khóa (<c>LockPart1</c>) bật xoay khi mở; huy hiệu số chìa còn thiếu chỉ hiện cạnh ổ khi số &gt; 1.
    /// Toàn bộ tham chiếu renderer / transform được gán sẵn trong prefab, không tìm kiếm lúc chạy.
    /// </summary>
    public class LockRigView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        // Số quay về camera nghiêng (T-105; trước cố định 90° nhìn thẳng xuống). Huy hiệu đặt rotation = identity nên local = thế giới.
        private static Quaternion CameraFacingRotation => GeckoSkin.CameraFacingRotation;
        private static readonly Color BadgeBgColor = new Color(0.14f, 0.17f, 0.24f, 1f);
        private static MaterialPropertyBlock _sharedPropBlock;

        /// <summary>Tỉ lệ rig theo kích thước ô để vòng xích cổ ôm gọn đầu tắc kè (rộng 0,90 ô) không xuyên da.</summary>
        private const float RigScaleFactor = 0.8f; // T-105: vòng xích ôm sát thân hơn (trước 1,08), thân ổ còn ~0,6 ô
        private const float NeckBackOffset = 0f; // ổ giữa thân (T-105), không lùi

        // Số nằm ngay trên mặt ổ khóa, nâng cao hơn ổ + xích cổ để không bị che (nhìn từ camera trên xuống).
        private const float BadgeOffsetX = 0f;
        private const float BadgeOffsetY = 0.62f;
        private const float BadgeOffsetZ = 0f;
        private const float BadgeScaleBoost = 1.45f;

        private const float PunchAmount = 0.18f;
        private const float PunchDuration = 0.2f;
        private const float ShackleLiftZ = 0.15f;
        private const float ShackleOpenAngleY = 55f;
        private const float OpenPopDuration = 0.11f;
        private const float OpenShrinkDuration = 0.09f;

        [SerializeField] private Transform modelRoot;
        [SerializeField] private Transform lockBody;
        [SerializeField] private Transform shackle;
        [SerializeField] private Transform chainsRoot;
        [SerializeField] private Transform keyTarget;
        [SerializeField] private Renderer[] tintRenderers;
        [SerializeField] private Transform badgeRoot;
        [SerializeField] private Renderer badgeBg;
        [SerializeField] private TextMeshPro countText;

        private bool _baseCaptured;
        private Vector3 _lockBodyBasePos;
        private Quaternion _lockBodyBaseRot;
        private Vector3 _lockBodyBaseScale = Vector3.one;
        private Vector3 _shackleBasePos;
        private Quaternion _shackleBaseRot;
        private Vector3 _badgeBaseScale = Vector3.one;
        private Vector3 _baseScale = Vector3.one;
        private float _lastCellSize;

        private bool _isOpening;
        private bool _isNumbered;
        private Tween _punchTween;
        private Tween _badgePunchTween;
        private Sequence _openSequence;

        /// <summary>Đúng khi ổ khóa đang chạy hoạt ảnh bật quai / vỡ mở.</summary>
        public bool IsOpening => _isOpening;

        /// <summary>Vị trí thế giới hiện tại của thân ổ khóa (đích bay tới của chìa).</summary>
        public Vector3 LockBodyWorldPosition => lockBody != null ? lockBody.position : transform.position;

        /// <summary>Vị trí thế giới của điểm đích cắm chìa (<c>KeyTargetPosRot</c>).</summary>
        public Vector3 KeyTargetWorldPosition => keyTarget != null ? keyTarget.position : LockBodyWorldPosition;

        /// <summary>Vị trí thế giới hiện tại của vòng xích quanh cổ tắc kè.</summary>
        public Vector3 NeckWorldPosition => chainsRoot != null ? chainsRoot.position : transform.position;

        private void Awake()
        {
            CaptureBasePose();
            ApplyBadgeBgColor();
        }

        private void OnDisable()
        {
            KillTweens();
        }

        private void OnDestroy()
        {
            KillTweens();
        }

        /// <summary>Đưa ổ khóa, quai, xích cổ và huy hiệu số về trạng thái ban đầu trước khi thuê hoặc trả pool.</summary>
        public void ResetVisual()
        {
            CaptureBasePose();
            KillTweens();
            _isOpening = false;
            _baseScale = Vector3.one;
            _lastCellSize = 0f;

            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (modelRoot != null && !modelRoot.gameObject.activeSelf)
            {
                modelRoot.gameObject.SetActive(true);
            }

            if (chainsRoot != null && !chainsRoot.gameObject.activeSelf)
            {
                chainsRoot.gameObject.SetActive(true);
            }

            if (lockBody != null)
            {
                lockBody.localPosition = _lockBodyBasePos;
                lockBody.localRotation = _lockBodyBaseRot;
                lockBody.localScale = _lockBodyBaseScale;
                if (!lockBody.gameObject.activeSelf)
                {
                    lockBody.gameObject.SetActive(true);
                }
            }

            if (shackle != null)
            {
                shackle.localPosition = _shackleBasePos;
                shackle.localRotation = _shackleBaseRot;
            }

            _isNumbered = false;
            if (badgeRoot != null)
            {
                badgeRoot.localScale = _badgeBaseScale;
                if (badgeRoot.gameObject.activeSelf)
                {
                    badgeRoot.gameObject.SetActive(false);
                }
            }

            ApplyBadgeBgColor();
            SetTint(null);
        }

        /// <summary>
        /// Tô màu kim loại cho submesh chính (index 0) để tái dùng bản Silver cho khóa đồng;
        /// truyền <c>null</c> để giữ nguyên material gốc (Bạc / Vàng) và không đụng vỏ viền tối (submesh 1).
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

        /// <summary>
        /// Cập nhật số chìa còn thiếu trên mặt ổ khóa. Ổ cần từ 2 chìa trở lên là "khóa có số": hiện số tới khi mở (kể cả còn 1);
        /// ổ chỉ cần 1 chìa không hiện số (giống video).
        /// </summary>
        public void SetMissingKeys(int missing)
        {
            if (badgeRoot == null)
            {
                return;
            }

            if (missing > 1)
            {
                _isNumbered = true;
            }

            bool show = _isNumbered && missing > 0;
            if (badgeRoot.gameObject.activeSelf != show)
            {
                badgeRoot.gameObject.SetActive(show);
            }

            if (show && countText != null)
            {
                countText.transform.localRotation = CameraFacingRotation;
                countText.SetText("{0:0}", missing);
                if (_lastCellSize > 0f)
                {
                    UpdateBadgeWorldPose(_lastCellSize);
                }
            }
        }

        /// <summary>
        /// Đặt rig khóa bám theo đầu và hướng nhìn của tắc kè; giữ huy hiệu số luôn nằm cạnh ổ và hướng thẳng lên camera.
        /// </summary>
        public void Place(Vector3 headBaseWorldPos, Vector3 headForward, float cellSize)
        {
            _lastCellSize = cellSize;
            // Nằm theo mặt bảng (bảng nghiêng theo camera): pháp tuyến = trục lên của cha.
            Vector3 up = transform.parent != null ? transform.parent.up : Vector3.up;
            headForward = Vector3.ProjectOnPlane(headForward, up);
            Vector3 backDir = headForward.sqrMagnitude > 1e-6f ? -headForward.normalized : Vector3.ProjectOnPlane(Vector3.forward, up).normalized;

            // Đặt gốc rig trùng đầu tắc kè (đẩy lùi nhẹ 0,04 ô): vòng xích ôm quanh đầu/cổ, ổ khóa nằm gọn sau đầu không che mắt.
            transform.position = headBaseWorldPos + (backDir * (cellSize * NeckBackOffset));
            transform.rotation = Quaternion.LookRotation(backDir, up);
            _baseScale = Vector3.one * (cellSize * RigScaleFactor);

            if (!_isOpening && (_punchTween == null || !_punchTween.IsActive()))
            {
                transform.localScale = _baseScale;
            }

            UpdateBadgeWorldPose(cellSize);
        }

        /// <summary>Khi còn thiếu chìa sau khi cắm chìa (số &gt; 1 trước đó): cập nhật số và nhún ổ + huy hiệu.</summary>
        public void PlayPartialKeyHit(int nextMissing)
        {
            SetMissingKeys(nextMissing);
            if (_isOpening || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillPunchTweens();
            Transform target = transform;
            target.localScale = _baseScale;

            Tween punch = null;
            punch = target
                .DOPunchScale(_baseScale * PunchAmount, PunchDuration, 6, 0.55f)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_punchTween == punch)
                    {
                        _punchTween = null;
                    }

                    if (target != null && !_isOpening)
                    {
                        target.localScale = _baseScale;
                    }
                });
            _punchTween = punch;

            if (badgeRoot != null && badgeRoot.gameObject.activeInHierarchy)
            {
                Transform badge = badgeRoot;
                badge.localScale = _badgeBaseScale;
                Tween bPunch = null;
                bPunch = badge
                    .DOPunchScale(_badgeBaseScale * 0.28f, PunchDuration, 5, 0.5f)
                    .SetLink(gameObject)
                    .OnKill(() =>
                    {
                        if (_badgePunchTween == bPunch)
                        {
                            _badgePunchTween = null;
                        }

                        if (badge != null)
                        {
                            badge.localScale = _badgeBaseScale;
                        }
                    });
                _badgePunchTween = bPunch;
            }
        }

        /// <summary>
        /// Pha 2 mở ổ (~0,2 s): bật quai khóa (<c>LockPart1</c>) lên và xoay mở, phình nhẹ ổ khóa,
        /// gọi <paramref name="onPopped"/> ở đỉnh chớp sáng (để phát chớp trắng + vỡ xích cổ + bắt đầu tia sáng chạy thân),
        /// rồi thu ẩn ổ khóa và gọi <paramref name="onFinished"/>.
        /// </summary>
        public void PlayOpenAndBreak(Action onPopped, Action onFinished)
        {
            CaptureBasePose();
            KillTweens();
            SetMissingKeys(0);

            if (!gameObject.activeInHierarchy)
            {
                _isOpening = false;
                onPopped?.Invoke();
                onFinished?.Invoke();
                return;
            }

            _isOpening = true;
            Sequence seq = DOTween.Sequence().SetLink(gameObject);

            if (shackle != null)
            {
                Vector3 openPos = _shackleBasePos + new Vector3(0f, 0f, ShackleLiftZ);
                Quaternion openRot = _shackleBaseRot * Quaternion.Euler(0f, ShackleOpenAngleY, 0f);
                seq.Join(shackle.DOLocalMove(openPos, OpenPopDuration).SetEase(Ease.OutBack));
                seq.Join(shackle.DOLocalRotateQuaternion(openRot, OpenPopDuration).SetEase(Ease.OutBack));
            }

            if (lockBody != null)
            {
                seq.Join(lockBody.DOScale(_lockBodyBaseScale * 1.22f, OpenPopDuration).SetEase(Ease.OutBack));
            }

            Action poppedCb = onPopped;
            seq.AppendCallback(() =>
            {
                if (chainsRoot != null && chainsRoot.gameObject.activeSelf)
                {
                    chainsRoot.gameObject.SetActive(false);
                }

                poppedCb?.Invoke();
            });

            if (lockBody != null)
            {
                seq.Append(lockBody.DOScale(Vector3.zero, OpenShrinkDuration).SetEase(Ease.InBack));
            }
            else
            {
                seq.AppendInterval(OpenShrinkDuration);
            }

            Action finishedCb = onFinished;
            seq.OnComplete(() =>
            {
                if (_openSequence == seq)
                {
                    _openSequence = null;
                }

                _isOpening = false;
                finishedCb?.Invoke();
            });
            seq.OnKill(() =>
            {
                if (_openSequence == seq)
                {
                    _openSequence = null;
                }

                _isOpening = false;
            });

            _openSequence = seq;
        }

        private void UpdateBadgeWorldPose(float cellSize)
        {
            if (badgeRoot == null || !badgeRoot.gameObject.activeSelf)
            {
                return;
            }

            Vector3 anchor = lockBody != null ? lockBody.position : transform.position;
            badgeRoot.position = anchor + new Vector3(
                cellSize * BadgeOffsetX,
                cellSize * BadgeOffsetY,
                cellSize * BadgeOffsetZ);
            badgeRoot.rotation = Quaternion.identity;

            if (countText != null)
            {
                countText.transform.localRotation = CameraFacingRotation;
            }
        }

        private void ApplyBadgeBgColor()
        {
            if (badgeBg == null)
            {
                return;
            }

            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            badgeBg.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetColor(BaseColorId, BadgeBgColor);
            badgeBg.SetPropertyBlock(_sharedPropBlock);
        }

        private void CaptureBasePose()
        {
            if (_baseCaptured)
            {
                return;
            }

            _baseCaptured = true;
            if (lockBody != null)
            {
                _lockBodyBasePos = lockBody.localPosition;
                _lockBodyBaseRot = lockBody.localRotation;
                _lockBodyBaseScale = lockBody.localScale;
            }

            if (shackle != null)
            {
                _shackleBasePos = shackle.localPosition;
                _shackleBaseRot = shackle.localRotation;
            }

            if (badgeRoot != null)
            {
                _badgeBaseScale = badgeRoot.localScale * BadgeScaleBoost;
                badgeRoot.localScale = _badgeBaseScale;
            }
        }

        private void KillTweens()
        {
            KillPunchTweens();

            if (_openSequence != null)
            {
                Sequence prev = _openSequence;
                _openSequence = null;
                prev.Kill();
            }
        }

        private void KillPunchTweens()
        {
            if (_punchTween != null)
            {
                Tween prev = _punchTween;
                _punchTween = null;
                prev.Kill();
            }

            if (_badgePunchTween != null)
            {
                Tween prev = _badgePunchTween;
                _badgePunchTween = null;
                prev.Kill();
            }
        }
    }
}
