using DG.Tweening;
using TMPro;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị một ô trên khay chờ tắc kè: nền ô, biểu tượng khóa, số pixel còn lại (TMP 3D xoay hướng lên camera).
    /// <para>
    /// Có <c>trayHole</c> + <c>emergeHead</c> (đầu rig gốc): tắc kè vừa vào lỗ trên bảng thì trong ô khay mở ra 1 lỗ màu tắc kè,
    /// rồi đầu tắc kè trồi lên từ lỗ (<see cref="PlayArrive"/>); hết số thì đầu chui xuống, lỗ khép lại (<see cref="PopClear"/>).
    /// Không gán thì dùng quả cầu "tắc kè cuộn tròn" cũ.
    /// </para>
    /// </summary>
    public class TraySlotView : MonoBehaviour
    {
        private const float PunchScaleAmount = 0.22f;
        private const float PunchDuration = 0.22f;
        private const int PunchVibrato = 6;
        private const float PunchElasticity = 0.7f;

        private const float PopUpScale = 1.28f;
        private const float PopUpDuration = 0.08f;
        private const float PopDownDuration = 0.14f;

        private const float HeadEmergeDuration = 0.20f;
        private const float HeadSinkDuration = 0.16f;

        // Lỗ khay xuất hiện = ngược lại lúc lỗ trên bảng biến mất (HoleView.PlayConsume): bung hạt màu lỗ,
        // vòng nở từ 0 vượt 18 % rồi về cỡ gốc, lòng lỗ nở theo; đầu tắc kè trồi lên khi lỗ gần mở xong.
        private const float HoleOpenPunch = 0.18f;
        private const float HoleOpenGrowDuration = 0.26f;
        private const float HoleOpenSettleDuration = 0.08f;
        private const float HeadEmergeDelay = 0.22f;

        // Lỗ khay đóng (hết số) giống lỗ bảng biến mất: đầu chui xuống, bung hạt, vòng phình 18 % rồi co về 0.
        private const float HoleClosePunchDuration = 0.08f;
        private const float HoleCloseShrinkDuration = 0.26f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RingBandsId = Shader.PropertyToID("_RingBands");
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly Quaternion CameraFacingRotation = Quaternion.Euler(90f, 0f, 0f);
        private static MaterialPropertyBlock _sharedPropBlock;

        [Header("References")]
        [SerializeField] private Renderer baseRenderer;
        [SerializeField] private TextMeshPro countText;
        [SerializeField] private Transform curledGecko;
        [SerializeField] private Renderer curledGeckoRenderer;
        [SerializeField] private GameObject lockIcon;

        [Header("Lỗ + đầu tắc kè trồi lên (Gecko Out)")]
        [SerializeField] private Transform trayHole;
        [SerializeField] private Renderer trayHoleRing;
        [SerializeField] private Renderer trayHoleCore;
        [SerializeField] private Color trayHoleCoreColor = new Color(0.08f, 0.09f, 0.12f, 1f);
        [Tooltip("Hạt bung khi lỗ khay mở ra (giống Burst của lỗ trên bảng).")]
        [SerializeField] private ParticleSystem trayHoleBurst;
        [SerializeField] private Transform emergeHead;
        [SerializeField] private Renderer[] emergeHeadRenderers;
        [Tooltip("Độ sâu (đơn vị local) đầu nằm dưới lỗ trước khi trồi lên.")]
        [SerializeField] private float emergeDepth = 0.45f;

        [Header("Base Colors")]
        [SerializeField] private Color emptyBaseColor = new Color(0.14f, 0.2f, 0.34f, 1f);
        [SerializeField] private Color lockedBaseColor = new Color(0.09f, 0.13f, 0.23f, 1f);
        [SerializeField] private Color occupiedBaseColor = new Color(0.18f, 0.25f, 0.42f, 1f);

        private Vector3 _baseScale = Vector3.one;
        private Vector3 _curledBaseScale = Vector3.one;
        private Vector3 _holeBaseScale = Vector3.one;
        private Vector3 _holeRingBaseScale = Vector3.one;
        private Vector3 _holeCoreBaseScale = Vector3.one;
        private Color _holeColor = Color.white;
        private Vector3 _headBasePosition = Vector3.zero;
        private Vector3 _headBaseScale = Vector3.one;
        private bool _scalesCaptured;
        private bool _isOccupied;
        private bool _isLocked;

        private Tween _punchTween;
        private Sequence _popSequence;

        private void Awake()
        {
            CaptureBaseScalesIfNeeded();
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

        /// <summary>Đặt trạng thái khóa hoặc mở khóa của ô khay.</summary>
        public void SetLocked(bool locked)
        {
            CaptureBaseScalesIfNeeded();
            AlignCountText();

            _isLocked = locked;
            if (lockIcon != null)
            {
                lockIcon.SetActive(locked);
            }

            if (locked)
            {
                _isOccupied = false;
                KillTweens();
                SetCurledVisible(false);
                SetCountVisible(false);
                ApplyColor(baseRenderer, lockedBaseColor);
            }
            else if (!_isOccupied)
            {
                ApplyColor(baseRenderer, emptyBaseColor);
            }
        }

        /// <summary>Đưa ô khay về trạng thái trống ngay lập tức (không phát hoạt ảnh dọn).</summary>
        public void SetEmpty()
        {
            CaptureBaseScalesIfNeeded();
            AlignCountText();

            _isOccupied = false;
            KillTweens();
            SetCurledVisible(false);
            SetCountVisible(false);
            ApplyColor(baseRenderer, _isLocked ? lockedBaseColor : emptyBaseColor);
        }

        /// <summary>Hiển thị tắc kè đang nằm trong ô với màu <paramref name="color"/> và số đếm <paramref name="shown"/>.</summary>
        public void SetOccupied(Color color, int shown, bool showGecko = true)
        {
            CaptureBaseScalesIfNeeded();
            AlignCountText();

            _isOccupied = true;
            _isLocked = false;
            KillTweens();

            if (lockIcon != null)
            {
                lockIcon.SetActive(false);
            }

            if (UsesEmerge)
            {
                ShowEmergeStatic(color);
            }
            else if (curledGecko != null)
            {
                curledGecko.localScale = _curledBaseScale;
            }

            SetGeckoVisible(showGecko);
            ApplyColor(curledGeckoRenderer, color);
            ApplyColor(baseRenderer, occupiedBaseColor);

            if (countText != null)
            {
                countText.gameObject.SetActive(true);
                countText.SetText("{0:0}", shown);
            }
        }

        /// <summary>Ẩn hoặc hiện hình tắc kè, giữ nguyên vòng lỗ và số đếm.</summary>
        public void SetGeckoVisible(bool visible)
        {
            Transform gecko = UsesEmerge ? emergeHead : curledGecko;
            if (gecko != null && gecko.gameObject.activeSelf != visible)
            {
                gecko.gameObject.SetActive(visible);
            }
        }

        public bool TryGetHoleWorldPosition(out Vector3 position)
        {
            position = trayHole != null ? trayHole.position : Vector3.zero;
            return trayHole != null;
        }

        /// <summary>
        /// Tắc kè vừa vào khay: hiện lỗ màu <paramref name="color"/> trong ô, rồi đầu tắc kè trồi lên từ lỗ và hiện số
        /// <paramref name="shown"/>. Không có model đầu thì giống <see cref="SetOccupied"/> + <see cref="Punch"/>.
        /// </summary>
        public void PlayArrive(Color color, int shown)
        {
            SetOccupied(color, shown);
            if (!UsesEmerge || !gameObject.activeInHierarchy)
            {
                Punch();
                return;
            }

            KillTweens();
            SetCountVisible(false);

            emergeHead.localPosition = _headBasePosition + (Vector3.down * emergeDepth);
            PlayHoleBurst(color);

            Sequence seq = DOTween.Sequence();
            if (trayHoleRing != null)
            {
                Transform ringTransform = trayHoleRing.transform;
                ringTransform.localScale = Vector3.zero;
                seq.Append(ringTransform.DOScale(_holeRingBaseScale * (1f + HoleOpenPunch), HoleOpenGrowDuration).SetEase(Ease.OutBack));
                seq.Append(ringTransform.DOScale(_holeRingBaseScale, HoleOpenSettleDuration).SetEase(Ease.InQuad));
            }

            if (trayHoleCore != null)
            {
                Transform coreTransform = trayHoleCore.transform;
                coreTransform.localScale = Vector3.zero;
                // Lòng lỗ nở cùng nhịp với vòng (lòng nằm dưới mép trong của vòng, nở chậm hơn sẽ lộ khoảng nền giữa vòng).
                seq.Insert(0f, coreTransform.DOScale(_holeCoreBaseScale * (1f + HoleOpenPunch), HoleOpenGrowDuration).SetEase(Ease.OutBack));
                seq.Insert(HoleOpenGrowDuration, coreTransform.DOScale(_holeCoreBaseScale, HoleOpenSettleDuration).SetEase(Ease.InQuad));
            }

            seq.Insert(HeadEmergeDelay, emergeHead.DOLocalMove(_headBasePosition, HeadEmergeDuration).SetEase(Ease.OutSine));
            seq.InsertCallback(HeadEmergeDelay + (HeadEmergeDuration * 0.5f), () => SetCountVisible(true));
            seq.SetLink(gameObject);
            seq.OnKill(() =>
            {
                if (_popSequence == seq)
                {
                    _popSequence = null;
                }

                if (this != null && _isOccupied)
                {
                    trayHole.localScale = _holeBaseScale;
                    RestoreHolePartScales();
                    emergeHead.localPosition = _headBasePosition;
                    emergeHead.localScale = _headBaseScale;
                    SetCountVisible(true);
                }
            });

            _popSequence = seq;
        }

        /// <summary>Cập nhật kích thước theo khay; hoạt ảnh nhún cũng dùng đúng kích thước này.</summary>
        public void SetLayoutScale(float scale)
        {
            CaptureBaseScalesIfNeeded();
            KillPunchTween();
            _baseScale = Vector3.one * Mathf.Max(0.01f, scale);
            transform.localScale = _baseScale;
        }

        /// <summary>Nhấn nhún tỉ lệ bằng DOTween khi số hiển thị trên ô thay đổi.</summary>
        public void Punch()
        {
            CaptureBaseScalesIfNeeded();
            KillPunchTween();

            Transform target = transform;
            target.localScale = _baseScale;

            Tween tween = null;
            tween = target
                .DOPunchScale(_baseScale * PunchScaleAmount, PunchDuration, PunchVibrato, PunchElasticity)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_punchTween == tween)
                    {
                        _punchTween = null;
                    }

                    if (target != null)
                    {
                        target.localScale = _baseScale;
                    }
                });

            _punchTween = tween;
        }

        /// <summary>Phát hoạt ảnh bung thu gọn khi ô khay vừa được dọn trống.</summary>
        public void PopClear()
        {
            CaptureBaseScalesIfNeeded();

            _isOccupied = false;
            KillTweens();
            SetCountVisible(false);
            ApplyColor(baseRenderer, _isLocked ? lockedBaseColor : emptyBaseColor);

            if (UsesEmerge)
            {
                PlayEmergeClose();
                return;
            }

            if (curledGecko == null || !curledGecko.gameObject.activeSelf)
            {
                SetCurledVisible(false);
                return;
            }

            Transform geckoTransform = curledGecko;
            geckoTransform.localScale = _curledBaseScale;

            Sequence seq = DOTween.Sequence();
            seq.Append(geckoTransform.DOScale(_curledBaseScale * PopUpScale, PopUpDuration).SetEase(Ease.OutQuad));
            seq.Append(geckoTransform.DOScale(Vector3.zero, PopDownDuration).SetEase(Ease.InBack));
            seq.SetLink(gameObject);
            seq.OnKill(() =>
            {
                if (_popSequence == seq)
                {
                    _popSequence = null;
                }

                if (geckoTransform != null)
                {
                    geckoTransform.localScale = _curledBaseScale;
                    if (!_isOccupied)
                    {
                        geckoTransform.gameObject.SetActive(false);
                    }
                }
            });

            _popSequence = seq;
        }

        private bool UsesEmerge => trayHole != null && emergeHead != null;

        private void CaptureBaseScalesIfNeeded()
        {
            if (_scalesCaptured)
            {
                return;
            }

            _baseScale = transform.localScale;
            _curledBaseScale = curledGecko != null ? curledGecko.localScale : Vector3.one;
            _holeBaseScale = trayHole != null ? trayHole.localScale : Vector3.one;
            _holeRingBaseScale = trayHoleRing != null ? trayHoleRing.transform.localScale : Vector3.one;
            _holeCoreBaseScale = trayHoleCore != null ? trayHoleCore.transform.localScale : Vector3.one;
            if (emergeHead != null)
            {
                _headBasePosition = emergeHead.localPosition;
                _headBaseScale = emergeHead.localScale;
            }

            _scalesCaptured = true;
        }

        private void ShowEmergeStatic(Color color)
        {
            _holeColor = color;
            trayHole.gameObject.SetActive(true);
            trayHole.localScale = _holeBaseScale;
            RestoreHolePartScales();
            emergeHead.localPosition = _headBasePosition;
            emergeHead.localScale = _headBaseScale;

            if (curledGecko != null)
            {
                curledGecko.gameObject.SetActive(false);
            }

            ApplyColorKeepBlock(trayHoleRing, color);
            if (trayHoleRing != null)
            {
                // Sọc vòng giống lỗ trên bảng (HoleView).
                trayHoleRing.GetPropertyBlock(_sharedPropBlock);
                _sharedPropBlock.SetFloat(RingBandsId, 0.28f);
                trayHoleRing.SetPropertyBlock(_sharedPropBlock);
            }

            if (trayHoleCore != null)
            {
                // Lòng lỗ tối, không bóng (giống HoleView).
                trayHoleCore.GetPropertyBlock(_sharedPropBlock);
                _sharedPropBlock.SetColor(BaseColorId, trayHoleCoreColor);
                _sharedPropBlock.SetColor(SpecColorId, Color.clear);
                _sharedPropBlock.SetColor(RimColorId, Color.clear);
                trayHoleCore.SetPropertyBlock(_sharedPropBlock);
            }

            if (emergeHeadRenderers != null)
            {
                for (int i = 0; i < emergeHeadRenderers.Length; i++)
                {
                    ApplyColorKeepBlock(emergeHeadRenderers[i], color);
                }
            }
        }

        private void RestoreHolePartScales()
        {
            if (trayHoleRing != null)
            {
                trayHoleRing.transform.localScale = _holeRingBaseScale;
            }

            if (trayHoleCore != null)
            {
                trayHoleCore.transform.localScale = _holeCoreBaseScale;
            }
        }

        private void PlayHoleBurst(Color color)
        {
            if (trayHoleBurst == null)
            {
                return;
            }

            ParticleSystem.MainModule main = trayHoleBurst.main;
            main.startColor = color;
            trayHoleBurst.Clear(true);
            trayHoleBurst.Play(true);
        }

        private void SetEmergeVisible(bool visible)
        {
            RestoreHolePartScales();
            if (trayHole != null)
            {
                trayHole.localScale = _holeBaseScale;
                trayHole.gameObject.SetActive(visible);
            }

            if (emergeHead != null)
            {
                emergeHead.localPosition = _headBasePosition;
                emergeHead.localScale = _headBaseScale;
                emergeHead.gameObject.SetActive(visible);
            }
        }

        /// <summary>Hết số: đầu chui xuống lỗ, lỗ khép lại rồi ẩn.</summary>
        private void PlayEmergeClose()
        {
            if (!gameObject.activeInHierarchy || !trayHole.gameObject.activeSelf)
            {
                SetEmergeVisible(false);
                return;
            }

            Sequence seq = DOTween.Sequence();
            if (emergeHead.gameObject.activeSelf)
            {
                seq.Append(emergeHead.DOLocalMove(_headBasePosition + (Vector3.down * emergeDepth), HeadSinkDuration).SetEase(Ease.InSine));
            }
            // Burst nằm ngoài TrayHole (con của ô khay) nên hạt không bị co / ẩn theo lỗ.
            seq.AppendCallback(() => PlayHoleBurst(_holeColor));
            seq.Append(trayHole.DOScale(_holeBaseScale * (1f + HoleOpenPunch), HoleClosePunchDuration).SetEase(Ease.OutQuad));
            seq.Append(trayHole.DOScale(Vector3.zero, HoleCloseShrinkDuration).SetEase(Ease.InBack));
            seq.SetLink(gameObject);
            seq.OnKill(() =>
            {
                if (_popSequence == seq)
                {
                    _popSequence = null;
                }

                if (this != null && !_isOccupied)
                {
                    SetEmergeVisible(false);
                }
            });

            _popSequence = seq;
        }

        private void AlignCountText()
        {
            if (countText != null)
            {
                countText.transform.localRotation = CameraFacingRotation;
            }
        }

        private void SetCurledVisible(bool visible)
        {
            if (curledGecko != null)
            {
                curledGecko.localScale = _curledBaseScale;
                curledGecko.gameObject.SetActive(visible && !UsesEmerge);
            }

            if (!visible)
            {
                SetEmergeVisible(false);
            }
        }

        private void SetCountVisible(bool visible)
        {
            if (countText != null)
            {
                countText.gameObject.SetActive(visible);
            }
        }

        private void KillTweens()
        {
            KillPunchTween();
            KillPopSequence();
        }

        private void KillPunchTween()
        {
            if (_punchTween != null)
            {
                Tween toKill = _punchTween;
                _punchTween = null;
                toKill.Kill();
            }
        }

        private void KillPopSequence()
        {
            if (_popSequence != null)
            {
                Sequence toKill = _popSequence;
                _popSequence = null;
                toKill.Kill();
            }
        }

        /// <summary>Đổi <c>_BaseColor</c> nhưng giữ các property khác đã có trong block (đầu / vòng lỗ có thông số riêng).</summary>
        private static void ApplyColorKeepBlock(Renderer target, Color color)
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

            _sharedPropBlock.Clear();
            _sharedPropBlock.SetColor(BaseColorId, color);
            target.SetPropertyBlock(_sharedPropBlock);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (baseRenderer == null)
            {
                baseRenderer = GetComponent<Renderer>();
            }

            if (curledGeckoRenderer == null && curledGecko != null)
            {
                curledGeckoRenderer = curledGecko.GetComponent<Renderer>();
            }

            AlignCountText();
        }
#endif
    }
}
