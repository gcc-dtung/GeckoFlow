using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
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
        private static readonly int RingSpinSpeedId = Shader.PropertyToID("_RingSpinSpeed");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int HighlightTintId = Shader.PropertyToID("_HighlightTint");
        private static readonly int ColorSaturationId = Shader.PropertyToID("_ColorSaturation");
        private static readonly int TopHighlightId = Shader.PropertyToID("_TopHighlight");
        private static readonly int HintGlowId = Shader.PropertyToID("_HintGlow");
        private static readonly int HintGlowColorId = Shader.PropertyToID("_HintGlowColor");
        private static readonly int SelectOutlineId = Shader.PropertyToID("_SelectOutline");
        private static readonly int SelectOutlineColorId = Shader.PropertyToID("_SelectOutlineColor");
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        // Viền xoay như Gecko Out: 8 vệt sáng, quay ~50°/giây (0.14 vòng/giây). Lúc hút giữ cùng tốc độ:
        // shader tính pha = _Time * tốc độ, đổi tốc độ giữa chừng sẽ làm vệt nhảy cóc.
        internal const float RingBandsStrength = 1f;
        internal const float RingIdleSpinSpeed = 0.14f;
        private const float RingReceiveSpinSpeed = RingIdleSpinSpeed;
        // Đồng bộ với GeckoSkin (T-111): giảm bão hòa sRGB 0,87 và top highlight 0,17 để màu lỗ khớp rắn.
        private const float RingColorSaturation = 0.87f;
        private const float RingTopHighlight = 0.17f;
        private const float UsedRingTopHighlight = 0.06f;

        private const float ReceiveCoreScale = 1.36f;
        private const float ReceiveRingScale = 1.09f;
        private const float ReceiveRingPulseMin = 1.02f;
        private const float ReceiveRingPulseDuration = 0.11f;
        private const float ReceiveDuration = 0.10f;
        private const float SuctionCycleDuration = 0.22f;
        private const float ShockwaveDuration = 0.26f;
        private const float ConsumeDelay = 0.10f;
        private const float ConsumePunch = 0.22f;
        private const float ConsumeShrinkDuration = 0.24f;
        private const float ConsumeVanishAfterglow = 0.48f;
        private const int EntrySparkCount = 6;
        private const int VanishDustCount = 16;
        private const float RejectShakeStrength = 0.09f;
        private const float RejectShakeDuration = 0.25f;
        private const float TrayFullRejectShakeStrength = 0.13f;
        private const float TrayFullRejectShakeDuration = 0.28f;
        private const float TrayFullFlashDuration = 0.32f;
        private const float FullPopupStartY = 0.34f;
        private const float FullPopupRiseY = 0.56f;
        private const float FullPopupPopDuration = 0.12f;
        private const float FullPopupHoldDuration = 0.36f;
        private const float FullPopupFadeDuration = 0.24f;
        private static readonly Color TrayFullWarnColor = new Color(1f, 0.24f, 0.24f, 1f);
        private static readonly Color FullLabelOutlineColor = new Color(0.55f, 0.04f, 0.06f, 1f);
        private static Material _sharedFullLabelMaterial;
        private static TMP_FontAsset _sharedFullLabelFont;

        // Đĩa lỗ phụ (màu kế tiếp trong hàng đợi) nằm bên dưới lỗ chính, tính theo đơn vị ô (hố đã scale theo ô).
        // Kiểu "vành ngoài" (T-118c): bản sao vòng lỗ to hơn, nằm thấp hơn ngay sau vòng chính -> lộ 1 vành màu kế tiếp bao quanh.
        private const float QueueScale = 1.16f; // vành mỏng (người dùng chốt 1,16; 1,26 quá to, sát rắn bên cạnh)
        private static readonly Vector3 QueueOffset = new Vector3(0f, -0.02f, 0f); // thấp hơn vòng chính để vòng chính che phần trong
        private const float QueueHeight = 0.6f; // chỉ nới ngang: giữ vành thấp, không nổi đè lên vòng chính
        private static Vector3 QueueScaleVec => new Vector3(QueueScale, QueueHeight, QueueScale);
        private static readonly Vector3 QueuePromoteOffset = new Vector3(0f, 0.03f, 0f); // chồng lên lỗ chính, hơi cao hơn
        private const float QueuePromoteDuration = 0.25f;
        private const float QueuePopDuration = 0.3f;

        // Gợi ý khi đang cầm tắc kè: viền sáng Stencil (cùng kiểu viền trắng của rắn) bám khít 100% mép ngoài vòng lỗ
        // nên không bao giờ hở khe nền bên dưới hay gây chóng mặt, kèm nhịp sáng êm trên thân vòng lỗ.
        private const float HintOutlineCells = 0.042f;
        private const float HintBreathDuration = 0.85f;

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
        private bool _isReceiving;
        private Vector3 _ringBaseScale = Vector3.one;
        private Vector3 _coreBaseScale = Vector3.one;
        private bool _scalesCaptured;
        private Sequence _sequence;
        private Sequence _suctionSequence;
        private Sequence _shockwaveSequence;
        private Tween _rejectTween;
        private Transform _queueRoot;
        private Renderer _queueRing;
        private Renderer _queueCore;
        private Tween _queueTween;
        private bool _queueShown;
        private bool _queueTargetShow;
        private Color _queueTargetColor;
        private int _queueCount;
        private bool _hint;
        private bool _hintBlocked;
        private Tween _hintGlowTween;
        private float _hintGlowAmount;
        private Color _hintGlowColor = Color.white;
        private float _hintOutlineWidth;
        private Color _hintOutlineColor = Color.white;
        private Tween _flashTween;
        private TextMeshPro _fullPopupLabel;
        private Sequence _fullPopupSequence;
        private Vector3 _rejectOriginPos;
        private bool _hasRejectOrigin;
        private Transform _suctionRing;
        private Renderer _suctionRingRenderer;
        private Transform _shockwaveRing;
        private Renderer _shockwaveRingRenderer;
        private Mesh _vfxRingMesh;
        private Material _vfxRingMaterial;

        /// <summary>Đúng nếu lỗ đã biến mất khỏi bảng và đang ẩn.</summary>
        public bool IsGone => _isGone;

        /// <summary>Đúng nếu lỗ vĩnh viễn đã dùng xong và đang hóa xám.</summary>
        public bool IsUsed => _isUsed;

        /// <summary>Đúng khi đang chạy hiệu ứng nở / bung / co (BoardView không làm mới trạng thái lỗ lúc này).</summary>
        public bool IsBusy => _sequence != null && _sequence.IsActive();

        /// <summary>Đặt lại trạng thái ban đầu khi lấy từ pool cho màn mới.</summary>
        public void ResetView()
        {
            ClearDragHint();
            KillSequence();
            KillRejectTween();
            KillFlashTween();
            KillFullPopup();
            StopSuctionVfx();
            StopShockwaveVfx();
            ClearBurst();
            HideQueueDisc();
            CaptureScales();
            RestoreScales();
            _isUsed = false;
            _isGone = false;
            _isReceiving = false;
            ApplyRingSpinSpeed();
            ApplyColor(core, coreColor);
        }

        /// <summary>Đặt màu vòng lỗ (hiển thị màu xám nếu lỗ đang ở trạng thái đã dùng).</summary>
        public void SetColor(Color color)
        {
            _ringColor = color;
            ApplyRingColor();
            ApplyColor(core, coreColor);
        }

        /// <summary>Ẩn hoặc hiện lỗ khi lỗ biến mất khỏi bảng.</summary>
        public void SetGone(bool gone)
        {
            if (gone)
            {
                ClearDragHint();
            }

            KillSequence();
            if (gone)
            {
                KillRejectTween();
                KillFlashTween();
                KillFullPopup();
                ClearBurst();
                HideQueueDisc();
            }

            CaptureScales();
            RestoreScales();
            _isGone = gone;
            if (gone)
            {
                _isReceiving = false;
                ApplyRingSpinSpeed();
            }

            gameObject.SetActive(!gone);
        }

        /// <summary>Bật/tắt trạng thái đã dùng (hóa xám cho lỗ vĩnh viễn).</summary>
        public void SetUsed(bool used)
        {
            _isUsed = used;
            ApplyRingColor();
        }

        /// <summary>
        /// Gợi ý lỗ nhận được tắc kè đang cầm:
        /// - Khi <paramref name="blocked"/> = false: bật viền sáng trắng Stencil bám khít mép ngoài vòng lỗ (đồng bộ viền rắn đang cầm) + nhịp sáng êm.
        /// - Khi <paramref name="blocked"/> = true (khay đang đầy): chuyển viền Stencil sang màu đỏ cảnh báo.
        /// </summary>
        public void SetDragHint(bool show, bool blocked = false)
        {
            show = show && !_isGone && gameObject.activeInHierarchy;
            if (show == _hint && (!show || blocked == _hintBlocked))
            {
                return;
            }

            KillHintTween();
            _hint = show;
            _hintBlocked = blocked;
            if (!show)
            {
                return;
            }

            float cellWorldScale = Mathf.Max(0.1f, transform.lossyScale.x);
            _hintOutlineWidth = HintOutlineCells * cellWorldScale;

            if (blocked)
            {
                _hintOutlineColor = TrayFullWarnColor;
                _hintGlowColor = TrayFullWarnColor;
                _hintGlowAmount = 0.12f;
                ApplyHintVisuals();
                _hintGlowTween = DOTween.To(() => _hintGlowAmount, g =>
                {
                    _hintGlowAmount = g;
                    ApplyHintVisuals();
                }, 0.50f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
                return;
            }

            Color baseCol = _isUsed ? usedColor : _ringColor;
            _hintOutlineColor = Color.white;
            _hintGlowColor = Color.Lerp(baseCol, Color.white, 0.65f);
            _hintGlowAmount = 0.10f;
            ApplyHintVisuals();
            _hintGlowTween = DOTween.To(() => _hintGlowAmount, g =>
            {
                _hintGlowAmount = g;
                ApplyHintVisuals();
            }, 0.40f, HintBreathDuration).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
        }

        private void ApplyHintVisuals()
        {
            if (ring == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            ring.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(HintGlowId, _hintGlowAmount);
            _propertyBlock.SetColor(HintGlowColorId, _hintGlowColor);
            _propertyBlock.SetFloat(SelectOutlineId, _hintOutlineWidth);
            _propertyBlock.SetColor(SelectOutlineColorId, _hintOutlineColor);
            ring.SetPropertyBlock(_propertyBlock);

            if (_queueRing != null)
            {
                _queueRing.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetFloat(SelectOutlineId, _queueShown ? _hintOutlineWidth : 0f);
                _propertyBlock.SetColor(SelectOutlineColorId, _hintOutlineColor);
                _queueRing.SetPropertyBlock(_propertyBlock);
            }
        }

        private void ClearDragHint()
        {
            SetDragHint(false);
        }

        private void KillHintTween()
        {
            if (_hintGlowTween != null)
            {
                _hintGlowTween.Kill();
                _hintGlowTween = null;
            }

            if (_hintGlowAmount > 0f || _hintOutlineWidth > 0f)
            {
                _hintGlowAmount = 0f;
                _hintOutlineWidth = 0f;
                if (this != null)
                {
                    ApplyHintVisuals();
                }
            }
        }

        private void ApplyRingColor()
        {
            ApplyColor(ring, _isUsed ? usedColor : _ringColor);
        }

        /// <summary>Lắc ngang khi người chơi kéo tắc kè vào sai lỗ hoặc lỗ đang bị chặn; nếu do đầy khay thì nháy đỏ và bật chữ FULL! ngay trên miệng lỗ.</summary>
        public void PlayReject(bool trayFull = false)
        {
            if (_isUsed || _isGone || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillRejectTween();

            _rejectOriginPos = transform.localPosition;
            _hasRejectOrigin = true;

            float strength = trayFull ? TrayFullRejectShakeStrength : RejectShakeStrength;
            float duration = trayFull ? TrayFullRejectShakeDuration : RejectShakeDuration;

            Tween tween = null;
            tween = transform
                .DOPunchPosition(new Vector3(strength, 0f, 0f), duration, 12, 1f)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_rejectTween == tween)
                    {
                        _rejectTween = null;
                        if (_hasRejectOrigin)
                        {
                            _hasRejectOrigin = false;
                            if (this != null)
                            {
                                transform.localPosition = _rejectOriginPos;
                            }
                        }
                    }
                });

            _rejectTween = tween;

            if (trayFull)
            {
                PlayRingRedFlash();
                PlayFullPopup();
            }
        }

        private void PlayRingRedFlash()
        {
            if (ring == null)
            {
                return;
            }

            KillFlashTween();
            float blend = 1f;
            ApplyColor(ring, Color.Lerp(_ringColor, TrayFullWarnColor, 0.85f));
            Tween tw = null;
            tw = DOTween.To(() => blend, b =>
            {
                blend = b;
                ApplyColor(ring, Color.Lerp(_ringColor, TrayFullWarnColor, b * 0.85f));
            }, 0f, TrayFullFlashDuration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_flashTween == tw)
                    {
                        _flashTween = null;
                        if (this != null && ring != null)
                        {
                            ApplyRingColor();
                        }
                    }
                });
            _flashTween = tw;
        }

        private void KillFlashTween()
        {
            if (_flashTween != null)
            {
                Tween t = _flashTween;
                _flashTween = null;
                t.Kill();
            }
        }

        private void PlayFullPopup()
        {
            EnsureFullPopupLabel();
            if (_fullPopupLabel == null)
            {
                return;
            }

            KillFullPopup();
            Transform tf = _fullPopupLabel.transform;
            tf.localPosition = new Vector3(0f, FullPopupStartY, 0f);
            tf.rotation = GeckoSkin.CameraFacingRotation;
            tf.localScale = Vector3.zero;
            _fullPopupLabel.alpha = 1f;
            _fullPopupLabel.gameObject.SetActive(true);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(tf.DOScale(Vector3.one * 1.15f, FullPopupPopDuration).SetEase(Ease.OutBack));
            seq.Join(tf.DOLocalMoveY(FullPopupRiseY, FullPopupPopDuration + FullPopupHoldDuration + FullPopupFadeDuration).SetEase(Ease.OutCubic));
            seq.Insert(FullPopupPopDuration, tf.DOScale(Vector3.one, 0.08f));
            seq.Insert(FullPopupPopDuration + FullPopupHoldDuration,
                DOTween.To(() => _fullPopupLabel.alpha, a => _fullPopupLabel.alpha = a, 0f, FullPopupFadeDuration));
            seq.OnComplete(() =>
            {
                if (_fullPopupSequence == seq)
                {
                    _fullPopupSequence = null;
                }

                if (_fullPopupLabel != null)
                {
                    _fullPopupLabel.gameObject.SetActive(false);
                }
            });
            seq.OnKill(() =>
            {
                if (_fullPopupSequence == seq)
                {
                    _fullPopupSequence = null;
                }

                if (_fullPopupLabel != null)
                {
                    _fullPopupLabel.gameObject.SetActive(false);
                }
            });
            _fullPopupSequence = seq;
        }

        private void KillFullPopup()
        {
            if (_fullPopupSequence != null)
            {
                Sequence s = _fullPopupSequence;
                _fullPopupSequence = null;
                s.Kill();
            }

            if (_fullPopupLabel != null)
            {
                _fullPopupLabel.gameObject.SetActive(false);
            }
        }

        private void EnsureFullPopupLabel()
        {
            if (_fullPopupLabel != null)
            {
                return;
            }

            GameObject go = new GameObject("TrayFullPopup");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, FullPopupStartY, 0f);
            go.transform.rotation = GeckoSkin.CameraFacingRotation;

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font != null)
            {
                tmp.font = font;
                Material sharedMat = GetOrCreateFullLabelMaterial(font);
                if (sharedMat != null)
                {
                    tmp.fontSharedMaterial = sharedMat;
                }
            }

            tmp.text = "FULL!";
            tmp.fontSize = 3.8f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            tmp.sortingOrder = 60;
            go.SetActive(false);
            _fullPopupLabel = tmp;
        }

        private static Material GetOrCreateFullLabelMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null)
            {
                return null;
            }

            if (_sharedFullLabelMaterial == null || _sharedFullLabelFont != font)
            {
                _sharedFullLabelFont = font;
                _sharedFullLabelMaterial = new Material(font.material) { name = "HoleFullPopupTMPMat" };
                _sharedFullLabelMaterial.EnableKeyword("OUTLINE_ON");
                _sharedFullLabelMaterial.SetFloat(Shader.PropertyToID("_OutlineWidth"), 0.28f);
                _sharedFullLabelMaterial.SetColor(Shader.PropertyToID("_OutlineColor"), FullLabelOutlineColor);
                _sharedFullLabelMaterial.SetFloat(Shader.PropertyToID("_FaceDilate"), 0.08f);
                _sharedFullLabelMaterial.SetFloat(Shader.PropertyToID("unity_GUIZTestMode"), 8f);
                _sharedFullLabelMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 60;
            }

            return _sharedFullLabelMaterial;
        }

        /// <summary>
        /// Hiện / cập nhật đĩa lỗ phụ màu <paramref name="color"/> (màu kế tiếp trong hàng đợi) bao quanh vòng lỗ chính.
        /// <paramref name="queueCount"/> giảm so với lần trước nghĩa là lỗ vừa nhận xong: đĩa phụ trượt lên thế chỗ lỗ chính,
        /// rồi vành mới nở ra (hoặc biến mất nếu hết hàng đợi).
        /// </summary>
        public void SetQueuePreview(bool show, Color color, int queueCount)
        {
            if (show == _queueTargetShow && (!show || color == _queueTargetColor) && queueCount == _queueCount)
            {
                return;
            }

            bool advance = _queueShown && queueCount < _queueCount && gameObject.activeInHierarchy;
            _queueTargetShow = show;
            _queueTargetColor = color;
            _queueCount = queueCount;
            KillQueueTween();

            if (advance)
            {
                PlayQueuePromote();
            }
            else if (show)
            {
                ShowQueueDisc(color);
            }
            else
            {
                HideQueueDisc();
            }
        }

        private void ShowQueueDisc(Color color)
        {
            EnsureQueueDisc();
            ApplyQueueColor(color);
            _queueRoot.localPosition = QueueOffset;
            _queueRoot.localScale = QueueScaleVec;
            _queueRoot.gameObject.SetActive(true);
            _queueShown = true;
        }

        private void HideQueueDisc()
        {
            KillQueueTween();
            _queueShown = false;
            _queueTargetShow = false;
            _queueCount = 0;
            if (_queueRoot != null)
            {
                _queueRoot.gameObject.SetActive(false);
            }
        }

        private void PlayQueuePromote()
        {
            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Join(_queueRoot.DOLocalMove(QueuePromoteOffset, QueuePromoteDuration).SetEase(Ease.OutQuad));
            seq.Join(_queueRoot.DOScale(Vector3.one, QueuePromoteDuration).SetEase(Ease.OutQuad));
            seq.OnComplete(() =>
            {
                _queueTween = null;
                if (!_queueTargetShow)
                {
                    HideQueueDisc();
                    return;
                }

                ShowQueueDisc(_queueTargetColor);
                _queueRoot.localScale = Vector3.one; // nở từ sau vòng chính ra thành vành
                _queueTween = _queueRoot.DOScale(QueueScaleVec, QueuePopDuration)
                    .SetEase(Ease.OutBack)
                    .SetLink(gameObject);
            });
            _queueTween = seq;
        }

        private void KillQueueTween()
        {
            if (_queueTween != null)
            {
                Tween t = _queueTween;
                _queueTween = null;
                t.Kill();
            }
        }

        // Dựng đĩa phụ 1 lần từ chính ring / core của lỗ (Instantiate component trả về bản sao, không GetComponent).
        private void EnsureQueueDisc()
        {
            if (_queueRoot != null || ring == null)
            {
                return;
            }

            _queueRoot = new GameObject("QueueDisc").transform;
            _queueRoot.SetParent(transform, false);
            _queueRing = Instantiate(ring, _queueRoot);
            _queueCore = null; // vành ngoài chỉ cần vòng, lòng tối nằm dưới vòng chính
        }

        private void ApplyQueueColor(Color color)
        {
            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            _queueRing.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetFloat(RingBandsId, RingBandsStrength);
            _propertyBlock.SetFloat(RingSpinSpeedId, RingIdleSpinSpeed);
            _propertyBlock.SetColor(ShadowTintId, ShadowTintFor(color));
            _propertyBlock.SetColor(HighlightTintId, HighlightTintFor(color));
            _propertyBlock.SetFloat(ColorSaturationId, RingColorSaturation);
            _propertyBlock.SetFloat(TopHighlightId, RingTopHighlight);
            _queueRing.SetPropertyBlock(_propertyBlock);

            if (_queueCore != null)
            {
                _queueCore.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorId, coreColor);
                _propertyBlock.SetFloat(RingBandsId, 0f);
                _propertyBlock.SetFloat(RingSpinSpeedId, 0f);
                _propertyBlock.SetColor(SpecColorId, Color.clear);
                _propertyBlock.SetColor(RimColorId, Color.clear);
                _queueCore.SetPropertyBlock(_propertyBlock);
            }
        }

        /// <summary>Tắc kè bắt đầu chui vào: lòng lỗ nở to, vòng nhún nhịp hút và vòng sóng co xoáy vào tâm.</summary>
        public void PlayReceive()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            ClearDragHint();
            KillSequence();
            StopSuctionVfx();
            CaptureScales();
            RestoreScales();

            Color effectColor = _isUsed ? usedColor : _ringColor;
            _isReceiving = true;
            ApplyRingSpinSpeed();
            EmitEntrySparks(effectColor);
            StartSuctionRing(effectColor);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            if (core != null)
            {
                seq.Join(core.transform.DOScale(_coreBaseScale * ReceiveCoreScale, ReceiveDuration).SetEase(Ease.OutBack));
            }

            if (ring != null)
            {
                seq.Join(ring.transform.DOScale(_ringBaseScale * ReceiveRingScale, ReceiveDuration).SetEase(Ease.OutQuad));
                seq.Append(ring.transform.DOScale(_ringBaseScale * ReceiveRingPulseMin, ReceiveRingPulseDuration)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(12, LoopType.Yoyo));
            }

            TrackSequence(seq);
        }

        /// <summary>
        /// Tắc kè đã chui hết: lấp lánh màu <paramref name="effectColor"/> (mặc định màu vòng lỗ) ở miệng lỗ;
        /// bung vòng sóng xung kích nở ra; lỗ hết lượt (<paramref name="disappear"/>) thì co nhỏ rồi biến mất.
        /// </summary>
        public void PlayConsume(bool disappear, Action onComplete, Color? effectColor = null)
        {
            ClearDragHint();
            StopSuctionVfx();
            _isReceiving = false;
            ApplyRingSpinSpeed();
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
            PlayShockwaveRing(burstColor);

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
            ClearDragHint();
            _isReceiving = false;
            KillSequence();
            KillRejectTween();
            KillFlashTween();
            KillFullPopup();
            KillQueueTween();
            StopSuctionVfx();
            StopShockwaveVfx();
        }

        private void OnDestroy()
        {
            KillHintTween();
            KillSequence();
            KillRejectTween();
            KillFlashTween();
            KillFullPopup();
            KillQueueTween();
            StopSuctionVfx();
            StopShockwaveVfx();
            if (_vfxRingMesh != null)
            {
                Destroy(_vfxRingMesh);
                _vfxRingMesh = null;
            }

            if (_vfxRingMaterial != null)
            {
                Destroy(_vfxRingMaterial);
                _vfxRingMaterial = null;
            }
        }

        private void EnsureVfxRings()
        {
            if (_vfxRingMesh == null)
            {
                _vfxRingMesh = ProceduralMeshes.Ring(0.50f, 0.39f, 0.03f, 28, 4);
                _vfxRingMesh.name = "HoleVfxRingMesh";
            }

            if (_vfxRingMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                _vfxRingMaterial = new Material(shader) { name = "HoleVfxRingMat" };
                if (_vfxRingMaterial.HasProperty("_Surface"))
                {
                    _vfxRingMaterial.SetFloat("_Surface", 1f);
                }

                if (_vfxRingMaterial.HasProperty("_Blend"))
                {
                    _vfxRingMaterial.SetFloat("_Blend", 0f);
                }

                if (_vfxRingMaterial.HasProperty("_SrcBlend"))
                {
                    _vfxRingMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                }

                if (_vfxRingMaterial.HasProperty("_DstBlend"))
                {
                    _vfxRingMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                }

                if (_vfxRingMaterial.HasProperty("_ZWrite"))
                {
                    _vfxRingMaterial.SetFloat("_ZWrite", 0f);
                }

                _vfxRingMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            }

            if (_suctionRing == null)
            {
                CreateVfxRing("SuctionRing", out _suctionRing, out _suctionRingRenderer);
            }

            if (_shockwaveRing == null)
            {
                CreateVfxRing("ShockwaveRing", out _shockwaveRing, out _shockwaveRingRenderer);
            }
        }

        private void CreateVfxRing(string objName, out Transform ringTransform, out Renderer ringRenderer, Mesh mesh = null, float localY = 0.16f)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, localY, 0f);
            go.transform.localRotation = Quaternion.identity;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh != null ? mesh : _vfxRingMesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _vfxRingMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);

            ringTransform = go.transform;
            ringRenderer = mr;
        }

        private void EmitEntrySparks(Color color)
        {
            if (burst == null)
            {
                return;
            }

            ParticleSystem.EmitParams emitParams = default;
            emitParams.applyShapeToPosition = false;
            float step = (Mathf.PI * 2f) / EntrySparkCount;
            float offset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < EntrySparkCount; i++)
            {
                float angle = offset + (i * step);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                emitParams.position = new Vector3(cosA * 0.26f, 0.10f, sinA * 0.26f);
                emitParams.velocity = new Vector3(cosA * 0.85f, 0.18f, sinA * 0.85f);
                emitParams.startSize = UnityEngine.Random.Range(0.11f, 0.19f);
                emitParams.startLifetime = UnityEngine.Random.Range(0.18f, 0.26f);
                emitParams.startColor = Color.Lerp(color, Color.white, 0.42f);
                burst.Emit(emitParams, 1);
            }
        }

        private void StartSuctionRing(Color color)
        {
            EnsureVfxRings();
            if (_suctionRing == null || _suctionRingRenderer == null)
            {
                return;
            }

            Color bright = Color.Lerp(color, Color.white, 0.42f);
            _suctionRing.gameObject.SetActive(true);
            _suctionRing.localScale = _ringBaseScale * 1.30f;
            float alpha = 0f;
            ApplyRingAlpha(_suctionRingRenderer, bright, alpha);

            Sequence seq = DOTween.Sequence().SetLink(gameObject).SetLoops(-1, LoopType.Restart);
            seq.AppendCallback(() =>
            {
                _suctionRing.localScale = _ringBaseScale * 1.30f;
                alpha = 0.0f;
                ApplyRingAlpha(_suctionRingRenderer, bright, alpha);
            });
            seq.Append(_suctionRing.DOScale(_ringBaseScale * 0.22f, SuctionCycleDuration).SetEase(Ease.InQuad));
            seq.Join(DOTween.To(() => alpha, a =>
            {
                alpha = a;
                ApplyRingAlpha(_suctionRingRenderer, bright, a);
            }, 0.72f, SuctionCycleDuration * 0.35f).SetEase(Ease.OutQuad));
            seq.Insert(SuctionCycleDuration * 0.45f, DOTween.To(() => alpha, a =>
            {
                alpha = a;
                ApplyRingAlpha(_suctionRingRenderer, bright, a);
            }, 0f, SuctionCycleDuration * 0.55f).SetEase(Ease.InQuad));

            _suctionSequence = seq;
        }

        private void PlayShockwaveRing(Color color)
        {
            StopShockwaveVfx();
            EnsureVfxRings();
            if (_shockwaveRing == null || _shockwaveRingRenderer == null)
            {
                return;
            }

            Color bright = Color.Lerp(color, Color.white, 0.55f);
            _shockwaveRing.gameObject.SetActive(true);
            _shockwaveRing.localScale = _ringBaseScale * 0.45f;
            float alpha = 0.88f;
            ApplyRingAlpha(_shockwaveRingRenderer, bright, alpha);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(_shockwaveRing.DOScale(_ringBaseScale * 1.72f, ShockwaveDuration).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => alpha, a =>
            {
                alpha = a;
                ApplyRingAlpha(_shockwaveRingRenderer, bright, a);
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

        private void StopSuctionVfx()
        {
            if (_suctionSequence != null)
            {
                Sequence s = _suctionSequence;
                _suctionSequence = null;
                s.Kill();
            }

            if (_suctionRing != null)
            {
                _suctionRing.gameObject.SetActive(false);
            }
        }

        private void StopShockwaveVfx()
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

        private void ApplyRingAlpha(Renderer targetRenderer, Color color, float alpha)
        {
            if (targetRenderer == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            Color c = new Color(color.r, color.g, color.b, alpha);
            targetRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, c);
            _propertyBlock.SetColor("_Color", c);
            targetRenderer.SetPropertyBlock(_propertyBlock);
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

        private void KillRejectTween()
        {
            if (_rejectTween != null)
            {
                Tween prev = _rejectTween;
                _rejectTween = null;
                prev.Kill();
            }

            if (_hasRejectOrigin)
            {
                _hasRejectOrigin = false;
                if (this != null)
                {
                    transform.localPosition = _rejectOriginPos;
                }
            }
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

        private float GetTargetRingSpinSpeed()
        {
            if (_isUsed)
            {
                return 0f;
            }

            return _isReceiving ? RingReceiveSpinSpeed : RingIdleSpinSpeed;
        }

        private void ApplyRingSpinSpeed()
        {
            if (ring == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            ring.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(RingSpinSpeedId, GetTargetRingSpinSpeed());
            ring.SetPropertyBlock(_propertyBlock);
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
                _propertyBlock.SetFloat(RingBandsId, RingBandsStrength);
                _propertyBlock.SetFloat(RingSpinSpeedId, GetTargetRingSpinSpeed());
                _propertyBlock.SetColor(ShadowTintId, _isUsed ? Color.clear : ShadowTintFor(color));
                _propertyBlock.SetColor(HighlightTintId, _isUsed ? Color.clear : HighlightTintFor(color));
                _propertyBlock.SetFloat(ColorSaturationId, RingColorSaturation);
                _propertyBlock.SetFloat(TopHighlightId, _isUsed ? UsedRingTopHighlight : RingTopHighlight);
            }
            else if (targetRenderer == core)
            {
                _propertyBlock.SetFloat(RingBandsId, 0f);
                _propertyBlock.SetFloat(RingSpinSpeedId, 0f);
                _propertyBlock.SetColor(SpecColorId, Color.clear);
                _propertyBlock.SetColor(RimColorId, Color.clear);
            }

            targetRenderer.SetPropertyBlock(_propertyBlock);
        }

        private static Color ShadowTintFor(Color color)
        {
            return ColorBlastPalette.TryGetTopTones(color, out ColorBlastPalette.Entry e)
                ? new Color(e.Edge.r, e.Edge.g, e.Edge.b, 1f)
                : Color.clear;
        }

        private static Color HighlightTintFor(Color color)
        {
            return ColorBlastPalette.TryGetTopTones(color, out ColorBlastPalette.Entry e)
                ? new Color(e.Highlight.r, e.Highlight.g, e.Highlight.b, 1f)
                : Color.clear;
        }
    }
}
