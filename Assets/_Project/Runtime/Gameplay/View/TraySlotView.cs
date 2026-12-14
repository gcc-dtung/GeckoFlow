using DG.Tweening;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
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

        private const float HeadEmergeDuration = 0.18f;
        private const float HeadSinkDuration = 0.12f;
        private const float HeadBackOffsetZ = 0.22f;

        // Lỗ khay bật mở nhanh, nảy giòn ngay khi vệt sao chổi chạm vào ô.
        private const float HoleOpenPunch = 0.22f;
        private const float HoleOpenGrowDuration = 0.16f;
        private const float HoleOpenSettleDuration = 0.06f;
        private const float HeadEmergeDelay = 0.06f;
        private const float ShockwaveDuration = 0.26f;

        // Lỗ khay đóng (hết số): đầu rụt gọn vào lỗ, bung hạt, vòng phình nhẹ rồi co về 0.
        private const float HoleClosePunchDuration = 0.07f;
        private const float HoleCloseShrinkDuration = 0.20f;
        private const float WarningPulseHalfPeriod = 0.45f;
        private static readonly Color FullFlashColor = new Color(1f, 0.25f, 0.25f, 1f);
        // Khay đầy (mọi ô mở đều có rắn): ô đập đỏ nhẹ liên tục tới khi có ô trống.
        private const float FullAlertMax = 0.45f;
        private const float FullAlertHalfPeriod = 0.5f;

        // Hố khay theme sáng: lòng đen (bán kính mesh 0.30) nới ra gần mép viền (0.46), nhấc lên trên mặt viền; số nhỏ lại.
        private const float LightCoreScale = 1.2f;
        private const float LightCoreLift = 0.07f;
        private const float LightCountHeight = 0.2f;
        // Đẩy số về phía camera (không đổi vị trí trên màn hình) để chữ đứng không bị mép vòng lỗ che nửa dưới.
        private const float LightCountTowardCamera = 0.6f;
        private const float LightCountFontScale = 0.85f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RingBandsId = Shader.PropertyToID("_RingBands");
        private static readonly int RingSpinSpeedId = Shader.PropertyToID("_RingSpinSpeed");
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int MouthOpenId = Animator.StringToHash("MouthOpen");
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
        [SerializeField] private Color warningBaseColor = new Color(0.62f, 0.2f, 0.24f, 1f);

        [Header("Theme sáng")]
        [Tooltip("Sprite hố cam (con của Base để punch / scale theo đế); bật thay đế tối khi theme sáng.")]
        [SerializeField] private SpriteRenderer holeSprite;
        [SerializeField] private Color lightWarningTint = new Color(1f, 0.55f, 0.55f, 1f);
        [SerializeField] private Color lightLockedTint = new Color(0.78f, 0.72f, 0.70f, 1f);
        private Color _lastBaseColor;

        private Vector3 _baseScale = Vector3.one;
        private float _depthStretch = 1f;
        private Vector3 _curledBaseScale = Vector3.one;
        private Vector3 _holeBaseScale = Vector3.one;
        private Vector3 _holeRingBaseScale = Vector3.one;
        private Vector3 _holeCoreBaseScale = Vector3.one;
        private Color _holeColor = Color.white;
        private Vector3 _headBasePosition = Vector3.zero;
        private Vector3 _headBaseScale = Vector3.one;
        private Vector3 _countBaseScale = Vector3.one;
        private Vector3 _countBasePosition;
        private float _countDarkFontSize;
        private Vector3 _coreDarkScale = Vector3.one;
        private Vector3 _coreDarkPosition;
        private bool _scalesCaptured;
        private bool _isOccupied;
        private bool _isLocked;
        private Animator _emergeHeadAnimator;
        private bool _mouthOpen;

        private Tween _punchTween;
        private Tween _countPunchTween;
        private Tween _warningTween;
        private Tween _holePunchTween;
        private bool _isWarning;
        private Tween _fullFlashTween;
        private float _fullFlash; // 0..1: mức phủ đỏ lên màu ô khi khay đầy mà vẫn kéo thêm
        private Tween _fullAlertTween;
        private float _fullAlert; // 0..FullAlertMax: mức phủ đỏ liên tục khi khay đang đầy
        private Sequence _popSequence;
        private Sequence _shockwaveSequence;
        private Transform _shockwaveRing;
        private Renderer _shockwaveRenderer;
        private Mesh _shockwaveMesh;
        private Material _shockwaveMaterial;

        private void Awake()
        {
            CaptureBaseScalesIfNeeded();
            AlignCountText();
        }

        private void OnDisable()
        {
            KillTweens();
            StopShockwave();
            SetWarning(false);
            SetFullAlert(false);
        }

        private void OnDestroy()
        {
            KillTweens();
            StopShockwave();
            _isWarning = false;
            KillWarningTween();
            KillFullAlert();
            if (_shockwaveMesh != null)
            {
                Destroy(_shockwaveMesh);
                _shockwaveMesh = null;
            }

            if (_shockwaveMaterial != null)
            {
                Destroy(_shockwaveMaterial);
                _shockwaveMaterial = null;
            }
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
                SetWarning(false);
                _isOccupied = false;
                SetMouthOpen(false);
                KillTweens();
                SetCurledVisible(false);
                SetCountVisible(false);
                ApplyBaseColor(lockedBaseColor);
            }
            else if (!_isOccupied)
            {
                ApplyBaseColor(emptyBaseColor);
            }
        }

        /// <summary>Đưa ô khay về trạng thái trống ngay lập tức (không phát hoạt ảnh dọn).</summary>
        public void SetEmpty()
        {
            CaptureBaseScalesIfNeeded();
            AlignCountText();

            _isOccupied = false;
            SetMouthOpen(false);
            KillTweens();
            SetCurledVisible(false);
            SetCountVisible(false);
            ApplyBaseColor(_isLocked ? lockedBaseColor : emptyBaseColor);
        }

        /// <summary>Bật hoặc tắt hiệu ứng nhấp nháy cảnh báo màu nền khi đây là ô trống cuối cùng trên khay.</summary>
        public void SetWarning(bool on)
        {
            if (on)
            {
                if (_isWarning || _isOccupied || _isLocked)
                {
                    return;
                }

                _isWarning = true;
                KillWarningTween();

                if (!gameObject.activeInHierarchy)
                {
                    ApplyBaseColor(warningBaseColor);
                    return;
                }

                Tween tw = null;
                tw = DOVirtual
                    .Float(0f, 1f, WarningPulseHalfPeriod, t => ApplyBaseColor(Color.Lerp(emptyBaseColor, warningBaseColor, t)))
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetLink(gameObject)
                    .OnKill(() =>
                    {
                        if (_warningTween == tw)
                        {
                            _warningTween = null;
                            _isWarning = false;
                        }
                    });

                _warningTween = tw;
                return;
            }

            bool wasWarning = _isWarning || _warningTween != null;
            _isWarning = false;
            KillWarningTween();

            if (wasWarning && !_isOccupied)
            {
                ApplyBaseColor(_isLocked ? lockedBaseColor : emptyBaseColor);
            }
        }

        /// <summary>Hiển thị tắc kè đang nằm trong ô với màu <paramref name="color"/> và số đếm <paramref name="shown"/>.</summary>
        public void SetOccupied(Color color, int shown, bool showGecko = true)
        {
            SetWarning(false);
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
            ApplyBaseColor(occupiedBaseColor);

            if (countText != null)
            {
                countText.gameObject.SetActive(true);
                countText.SetText("{0:0}", shown);
            }
        }

        /// <summary>Ẩn hoặc hiện hình tắc kè, giữ nguyên vòng lỗ và số đếm.</summary>
        public void SetGeckoVisible(bool visible)
        {
            visible = false; // lỗ chỉ có viền màu + lòng đen + số, không hiện đầu.
            Transform gecko = UsesEmerge ? emergeHead : curledGecko;
            if (gecko != null && gecko.gameObject.activeSelf != visible)
            {
                gecko.gameObject.SetActive(visible);
            }

            if (visible && _mouthOpen)
            {
                ApplyMouthOpenAnimator();
            }
        }

        /// <summary>Mở hoặc ngậm miệng đầu tắc kè đang ở trên khay (dùng state MouthOpen của AC_GeckoHead).</summary>
        public void SetMouthOpen(bool open)
        {
            _mouthOpen = open;
            ApplyMouthOpenAnimator();
        }

        public bool TryGetHoleWorldPosition(out Vector3 position)
        {
            position = trayHole != null ? trayHole.position : Vector3.zero;
            return trayHole != null;
        }

        /// <summary>Vị trí miệng đầu tắc kè trên khay (đích để các khối pixel chạy vào).</summary>
        public bool TryGetMouthWorldPosition(out Vector3 position)
        {
            return TryGetHoleWorldPosition(out position);
        }

        private void ApplyMouthOpenAnimator()
        {
            if (emergeHead == null)
            {
                return;
            }

            if (_emergeHeadAnimator == null)
            {
                _emergeHeadAnimator = emergeHead.GetComponentInChildren<Animator>(true);
            }

            if (_emergeHeadAnimator != null && _emergeHeadAnimator.isActiveAndEnabled)
            {
                _emergeHeadAnimator.SetBool(MouthOpenId, _mouthOpen);
            }
        }

        /// <summary>
        /// Tắc kè vừa vào khay: bung sóng xung kích + hạt màu, mở lỗ đàn hồi, trượt nảy đầu tắc kè theo hướng +Z
        /// (rõ ràng trên camera 90° top-down) và nảy số đếm <paramref name="shown"/>.
        /// Khi <paramref name="showHeadImmediately"/> = <c>false</c> (rắn chuẩn bị bò thẳng lên tranh ăn ngay),
        /// bỏ qua hoạt ảnh đầu để tránh nhấp nháy.
        /// </summary>
        public void PlayArrive(Color color, int shown, bool showHeadImmediately = true)
        {
            SetWarning(false);
            SetOccupied(color, shown, showGecko: showHeadImmediately);
            if (!UsesEmerge || !gameObject.activeInHierarchy)
            {
                Punch();
                return;
            }

            KillTweens();
            SetCountVisible(false);

            PlayHoleBurst(color);
            PlayImpactShockwave(color);

            Sequence seq = DOTween.Sequence();
            if (trayHoleRing != null)
            {
                Transform ringTransform = trayHoleRing.transform;
                ringTransform.localScale = Vector3.zero;
                seq.Append(ringTransform.DOScale(_holeRingBaseScale * (1f + HoleOpenPunch), HoleOpenGrowDuration).SetEase(Ease.OutBack));
                seq.Append(ringTransform.DOScale(_holeRingBaseScale, HoleOpenSettleDuration).SetEase(Ease.OutQuad));
            }

            if (trayHoleCore != null)
            {
                Transform coreTransform = trayHoleCore.transform;
                coreTransform.localScale = Vector3.zero;
                seq.Insert(0f, coreTransform.DOScale(_holeCoreBaseScale * (1f + HoleOpenPunch), HoleOpenGrowDuration).SetEase(Ease.OutBack));
                seq.Insert(HoleOpenGrowDuration, coreTransform.DOScale(_holeCoreBaseScale, HoleOpenSettleDuration).SetEase(Ease.OutQuad));
            }

            if (countText != null)
            {
                Transform countTransform = countText.transform;
                float countDelay = HeadEmergeDelay + 0.04f;
                seq.InsertCallback(countDelay, () =>
                {
                    if (countText != null && _isOccupied)
                    {
                        countText.gameObject.SetActive(true);
                        countTransform.localScale = Vector3.zero;
                    }
                });
                seq.Insert(countDelay, countTransform.DOScale(_countBaseScale * 1.24f, 0.12f).SetEase(Ease.OutQuad));
                seq.Insert(countDelay + 0.12f, countTransform.DOScale(_countBaseScale, 0.08f).SetEase(Ease.OutQuad));
            }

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
                    if (countText != null)
                    {
                        countText.transform.localScale = _countBaseScale;
                    }

                    SetCountVisible(true);
                }
            });

            _popSequence = seq;
        }

        /// <summary>Nhún nảy nhẹ riêng chữ số đếm khi trừ pixel về khay.</summary>
        public void PunchCount()
        {
            if (countText == null || !countText.gameObject.activeInHierarchy)
            {
                return;
            }

            CaptureBaseScalesIfNeeded();
            KillCountPunchTween();
            Transform t = countText.transform;
            t.localScale = _countBaseScale;
            Tween tw = null;
            tw = t.DOPunchScale(_countBaseScale * 0.26f, 0.18f, 4, 0.6f)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_countPunchTween == tw)
                    {
                        _countPunchTween = null;
                    }

                    if (t != null)
                    {
                        t.localScale = _countBaseScale;
                    }
                });
            _countPunchTween = tw;
        }

        /// <summary>Cập nhật kích thước theo khay; hoạt ảnh nhún cũng dùng đúng kích thước này.</summary>
        /// <summary>
        /// Giãn chiều sâu (trục Z) các phần nằm phẳng của ô (đế + hố cam, vòng + lõi lỗ) như khay HoleOut:
        /// khay vẫn phẳng nhưng trông như nhìn từ góc dốc hơn camera. Đầu rắn, số, khóa không giãn.
        /// </summary>
        public void SetDepthStretch(float stretch)
        {
            CaptureBaseScalesIfNeeded();
            stretch = Mathf.Max(1f, stretch);
            if (Mathf.Approximately(stretch, _depthStretch))
            {
                return;
            }

            float ratio = stretch / _depthStretch;
            _depthStretch = stretch;
            if (baseRenderer != null)
            {
                Transform baseTransform = baseRenderer.transform;
                Vector3 scale = baseTransform.localScale;
                baseTransform.localScale = new Vector3(scale.x, scale.y, scale.z * ratio);
            }

            if (trayHole != null)
            {
                KillHolePunchTween();
                _holeBaseScale.z *= ratio;
                if (_popSequence == null)
                {
                    trayHole.localScale = _holeBaseScale;
                }
            }
        }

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

        /// <summary>
        /// Chỉ lỗ khay nảy (ô khay đứng yên) khi pixel / đốt từ tranh về miệng rắn trên khay. Ô không có lỗ khay thì nhún cả ô như cũ.
        /// </summary>
        public void PunchHole()
        {
            if (!UsesEmerge)
            {
                Punch();
                return;
            }

            CaptureBaseScalesIfNeeded();
            if (_popSequence != null)
            {
                return; // lỗ đang mở / đóng: để hoạt ảnh đó chạy hết.
            }

            KillHolePunchTween();
            Transform t = trayHole;
            t.localScale = _holeBaseScale;
            Tween tw = null;
            tw = t.DOPunchScale(_holeBaseScale * PunchScaleAmount, PunchDuration, PunchVibrato, PunchElasticity)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_holePunchTween == tw)
                    {
                        _holePunchTween = null;
                    }

                    if (t != null)
                    {
                        t.localScale = _holeBaseScale;
                    }
                });
            _holePunchTween = tw;
        }

        private void KillHolePunchTween()
        {
            if (_holePunchTween != null)
            {
                Tween toKill = _holePunchTween;
                _holePunchTween = null;
                toKill.Kill();
            }
        }

        /// <summary>Phát hoạt ảnh bung thu gọn khi ô khay vừa được dọn trống.</summary>
        public void PopClear()
        {
            CaptureBaseScalesIfNeeded();

            _isOccupied = false;
            SetMouthOpen(false);
            KillTweens();
            SetCountVisible(false);
            ApplyBaseColor(_isLocked ? lockedBaseColor : emptyBaseColor);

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
            _coreDarkScale = _holeCoreBaseScale;
            _coreDarkPosition = trayHoleCore != null ? trayHoleCore.transform.localPosition : Vector3.zero;
            if (emergeHead != null)
            {
                _headBasePosition = emergeHead.localPosition;
                _headBaseScale = emergeHead.localScale;
            }

            if (countText != null)
            {
                _countBaseScale = countText.transform.localScale;
                _countBasePosition = countText.transform.localPosition;
                _countDarkFontSize = countText.fontSize;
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
                // Viền lỗ trên khay chỉ tô màu, không vệt xoay (góp ý: nhìn lâu bị chóng mặt).
                trayHoleRing.GetPropertyBlock(_sharedPropBlock);
                _sharedPropBlock.SetFloat(RingBandsId, 0f);
                _sharedPropBlock.SetFloat(RingSpinSpeedId, 0f);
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

        /// <summary>Hết số: đầu rụt gọn vào trong lỗ theo -Z + co đàn hồi, rồi lỗ bung hạt khép lại.</summary>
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
                Vector3 sinkPos = _headBasePosition + new Vector3(0f, -0.04f, -HeadBackOffsetZ);
                Vector3 sinkScale = new Vector3(_headBaseScale.x * 0.22f, _headBaseScale.y * 0.22f, _headBaseScale.z * 0.10f);
                seq.Append(emergeHead.DOLocalMove(sinkPos, HeadSinkDuration).SetEase(Ease.InBack));
                seq.Join(emergeHead.DOScale(sinkScale, HeadSinkDuration).SetEase(Ease.InQuad));
            }
            // Burst nằm ngoài TrayHole (con của ô khay) nên hạt không bị co / ẩn theo lỗ.
            seq.AppendCallback(() =>
            {
                PlayHoleBurst(_holeColor);
                PlayImpactShockwave(_holeColor);
            });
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
                // Quay thẳng về camera (như số trên thân rắn) để chữ không dẹt dưới camera nghiêng.
                countText.transform.rotation = GeckoSkin.CameraFacingRotation;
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
            KillHolePunchTween();
            KillCountPunchTween();
            KillPopSequence();
            KillFullFlash();
        }

        /// <summary>Nháy đỏ <paramref name="pulses"/> nhịp (phủ lên màu ô, không đổi trạng thái ô); khay đầy mà người chơi vẫn kéo thêm.</summary>
        public void PlayFullFlash(int pulses, float pulseDuration)
        {
            if (_isLocked || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillFullFlash();
            Tween tw = null;
            tw = DOVirtual.Float(0f, 1f, pulseDuration * 0.5f, t =>
                {
                    _fullFlash = t;
                    ApplyBaseColor(_lastBaseColor);
                })
                .SetEase(Ease.OutQuad)
                .SetLoops(pulses * 2, LoopType.Yoyo)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_fullFlashTween == tw)
                    {
                        _fullFlashTween = null;
                        _fullFlash = 0f;
                        ApplyBaseColor(_lastBaseColor);
                    }
                });
            _fullFlashTween = tw;
        }

        /// <summary>Bật / tắt phủ đỏ đập nhẹ liên tục khi khay đang đầy (không bị <see cref="KillTweens"/> tắt khi ô đổi số).</summary>
        public void SetFullAlert(bool on)
        {
            if (on == (_fullAlertTween != null))
            {
                return;
            }

            KillFullAlert();
            if (!on || _isLocked || !gameObject.activeInHierarchy)
            {
                return;
            }

            Tween tw = null;
            tw = DOVirtual.Float(0f, FullAlertMax, FullAlertHalfPeriod, t =>
                {
                    _fullAlert = t;
                    ApplyBaseColor(_lastBaseColor);
                })
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_fullAlertTween == tw)
                    {
                        _fullAlertTween = null;
                        _fullAlert = 0f;
                        ApplyBaseColor(_lastBaseColor);
                    }
                });
            _fullAlertTween = tw;
        }

        private void KillFullAlert()
        {
            if (_fullAlertTween != null)
            {
                Tween toKill = _fullAlertTween;
                _fullAlertTween = null;
                toKill.Kill();
            }

            if (_fullAlert != 0f)
            {
                _fullAlert = 0f;
                ApplyBaseColor(_lastBaseColor);
            }
        }

        private void KillFullFlash()
        {
            if (_fullFlashTween != null)
            {
                Tween toKill = _fullFlashTween;
                _fullFlashTween = null;
                toKill.Kill();
            }

            if (_fullFlash != 0f)
            {
                _fullFlash = 0f;
                ApplyBaseColor(_lastBaseColor);
            }
        }

        private void KillCountPunchTween()
        {
            if (_countPunchTween != null)
            {
                Tween toKill = _countPunchTween;
                _countPunchTween = null;
                toKill.Kill();
            }
        }

        private void PlayImpactShockwave(Color color)
        {
            StopShockwave();
            EnsureShockwaveRing();
            if (_shockwaveRing == null || _shockwaveRenderer == null)
            {
                return;
            }

            Color bright = Color.Lerp(color, Color.white, 0.52f);
            _shockwaveRing.gameObject.SetActive(true);
            _shockwaveRing.localScale = _holeBaseScale * 0.38f;
            float alpha = 0.88f;
            ApplyShockwaveColor(bright, alpha);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(_shockwaveRing.DOScale(_holeBaseScale * 1.68f, ShockwaveDuration).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => alpha, a =>
            {
                alpha = a;
                ApplyShockwaveColor(bright, a);
            }, 0f, ShockwaveDuration).SetEase(Ease.InQuad));
            seq.OnComplete(() =>
            {
                _shockwaveSequence = null;
                if (_shockwaveRing != null)
                {
                    _shockwaveRing.gameObject.SetActive(false);
                }
            });
            seq.OnKill(() =>
            {
                if (_shockwaveSequence == seq)
                {
                    _shockwaveSequence = null;
                }

                if (_shockwaveRing != null)
                {
                    _shockwaveRing.gameObject.SetActive(false);
                }
            });
            _shockwaveSequence = seq;
        }

        private void EnsureShockwaveRing()
        {
            if (_shockwaveMesh == null)
            {
                _shockwaveMesh = ProceduralMeshes.Ring(0.54f, 0.42f, 0.03f, 28, 4);
                _shockwaveMesh.name = "TrayShockwaveRingMesh";
            }

            if (_shockwaveMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                _shockwaveMaterial = new Material(shader) { name = "TrayShockwaveRingMat" };
                if (_shockwaveMaterial.HasProperty("_Surface"))
                {
                    _shockwaveMaterial.SetFloat("_Surface", 1f);
                }

                if (_shockwaveMaterial.HasProperty("_SrcBlend"))
                {
                    _shockwaveMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                }

                if (_shockwaveMaterial.HasProperty("_DstBlend"))
                {
                    _shockwaveMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                }

                if (_shockwaveMaterial.HasProperty("_ZWrite"))
                {
                    _shockwaveMaterial.SetFloat("_ZWrite", 0f);
                }

                _shockwaveMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 12;
            }

            if (_shockwaveRing == null)
            {
                GameObject go = new GameObject("TrayShockwaveRing");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                go.transform.localRotation = Quaternion.identity;
                go.AddComponent<MeshFilter>().sharedMesh = _shockwaveMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _shockwaveMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                go.SetActive(false);
                _shockwaveRing = go.transform;
                _shockwaveRenderer = mr;
            }
        }

        private void StopShockwave()
        {
            if (_shockwaveSequence != null)
            {
                Sequence s = _shockwaveSequence;
                _shockwaveSequence = null;
                s.Kill();
            }

            if (_shockwaveRing != null)
            {
                _shockwaveRing.gameObject.SetActive(false);
            }
        }

        private void ApplyShockwaveColor(Color color, float alpha)
        {
            if (_shockwaveRenderer == null)
            {
                return;
            }

            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            Color c = new Color(color.r, color.g, color.b, alpha);
            _shockwaveRenderer.GetPropertyBlock(_sharedPropBlock);
            _sharedPropBlock.SetColor(BaseColorId, c);
            _sharedPropBlock.SetColor("_Color", c);
            _shockwaveRenderer.SetPropertyBlock(_sharedPropBlock);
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

        private void KillWarningTween()
        {
            if (_warningTween != null)
            {
                Tween toKill = _warningTween;
                _warningTween = null;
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

        /// <summary>
        /// Dựng dáng ô khay (theme sáng, theme tối đã bỏ): hố cam thay đế tối, số đậm nằm giữa lòng đen,
        /// không hiện đầu, màu trạng thái tô lên hố. TrayView gọi 1 lần khi tạo ô.
        /// </summary>
        public void ApplyLook()
        {
            CaptureBaseScalesIfNeeded();
            if (countText != null && trayHole != null)
            {
                // Không có đầu: số nằm sát trên lòng đen, giữa lỗ (đặt cao thì camera nghiêng làm lệch lên).
                countText.transform.localPosition = trayHole.localPosition + (Vector3.up * LightCountHeight);
                countText.transform.position += GeckoSkin.CameraFacingRotation * Vector3.back * LightCountTowardCamera;
                countText.fontSize = _countDarkFontSize * LightCountFontScale;
                countText.fontStyle = FontStyles.Bold;
            }

            if (trayHoleCore != null)
            {
                // Lòng đen nổi trên viền, phủ gần hết viền dày → chỉ còn rìa màu mỏng, đủ chỗ cho số.
                _holeCoreBaseScale = _coreDarkScale * LightCoreScale;
                trayHoleCore.transform.localScale = _holeCoreBaseScale;
                trayHoleCore.transform.localPosition = _coreDarkPosition + (Vector3.up * LightCoreLift);
            }

            SetGeckoVisible(false);
            if (baseRenderer != null)
            {
                baseRenderer.enabled = false;
            }

            if (holeSprite != null)
            {
                holeSprite.gameObject.SetActive(true);
            }

            ApplyBaseColor(_lastBaseColor == default ? emptyBaseColor : _lastBaseColor);
        }

        // Quy màu trạng thái (đế tối cũ) ra tint của hố cam (khóa = xám, cảnh báo = đỏ theo mức nhấp nháy, còn lại = trắng).
        private Color LightTintFor(Color baseColor)
        {
            if (baseColor == lockedBaseColor)
            {
                return lightLockedTint;
            }

            if (baseColor == occupiedBaseColor)
            {
                return Color.white;
            }

            Vector4 span = (Vector4)warningBaseColor - (Vector4)emptyBaseColor;
            float lenSq = Vector4.Dot(span, span);
            float t = lenSq > 1e-6f ? Mathf.Clamp01(Vector4.Dot((Vector4)baseColor - (Vector4)emptyBaseColor, span) / lenSq) : 0f;
            return Color.Lerp(Color.white, lightWarningTint, t);
        }

        // Ô khay nhìn thẳng từ trên xuống: tắt bóng loáng để màu chàm tối không bạc thành xám.
        private void ApplyBaseColor(Color color)
        {
            _lastBaseColor = color;
            float red = Mathf.Max(_fullFlash, _fullAlert);
            if (holeSprite != null)
            {
                holeSprite.color = Color.Lerp(LightTintFor(color), FullFlashColor, red);
            }

            ApplyColor(baseRenderer, Color.Lerp(color, FullFlashColor, red));
            if (baseRenderer == null)
            {
                return;
            }

            _sharedPropBlock.SetColor(SpecColorId, Color.clear);
            _sharedPropBlock.SetColor(RimColorId, Color.clear);
            baseRenderer.SetPropertyBlock(_sharedPropBlock);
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
