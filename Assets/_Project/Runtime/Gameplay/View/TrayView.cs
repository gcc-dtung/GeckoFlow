using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hàm toán học thuần chia đều vị trí các ô khay trên mặt phẳng thế giới XZ theo <see cref="LayoutMath.LayoutResult.Tray"/>.
    /// </summary>
    public static class TrayGeometry
    {
        /// <summary>Độ cao trục Y mặc định của hàng ô khay theo quy ước góc nhìn chung.</summary>
        public const float TrayHeight = 0.1f;

        /// <summary>Khoảng cách ngang giữa tâm hai ô khay kề nhau.</summary>
        public static float SlotStep(int slotCount, Rect trayRect)
        {
            int safeCount = slotCount > 0 ? slotCount : 1;
            return trayRect.width / safeCount;
        }

        /// <summary>
        /// Tính tọa độ thế giới 3D của tâm ô khay thứ <paramref name="slot"/> (0..slotCount-1)
        /// trải đều theo bề rộng <paramref name="trayRect"/>, căn giữa theo trục Z và nằm ở độ cao <paramref name="y"/>.
        /// </summary>
        public static Vector3 SlotWorldPosition(int slot, int slotCount, Rect trayRect, float y = TrayHeight)
        {
            int safeCount = slotCount > 0 ? slotCount : 1;
            int clampedSlot = Mathf.Clamp(slot, 0, safeCount - 1);
            float step = trayRect.width / safeCount;
            float x = trayRect.xMin + ((clampedSlot + 0.5f) * step);
            return new Vector3(x, y, trayRect.center.y);
        }

        /// <summary>
        /// Tâm ô thứ <paramref name="slot"/> khi chỉ hiện <paramref name="visibleCount"/> ô (ô khóa ẩn): bước giữ như khi đủ
        /// <paramref name="maxSlots"/> ô, cả hàng căn giữa <paramref name="trayRect"/>.
        /// </summary>
        public static Vector3 CenteredSlotPosition(int slot, int visibleCount, int maxSlots, Rect trayRect, float y = TrayHeight)
        {
            int count = Mathf.Max(1, visibleCount);
            float step = SlotStep(maxSlots, trayRect);
            float x = trayRect.center.x + ((slot - ((count - 1) * 0.5f)) * step);
            return new Vector3(x, y, trayRect.center.y);
        }
    }

    /// <summary>
    /// Hiển thị hàng khay gồm <see cref="TrayModel.MaxSlots"/> ô (4 ô mở + 1 ô khóa),
    /// tạo từ mẫu <see cref="slotTemplate"/> và tái sử dụng giữa các màn chơi.
    /// </summary>
    public class TrayView : MonoBehaviour
    {
        private static readonly Color MissingPaletteColor = Color.magenta;

        [Header("References")]
        [SerializeField] private TraySlotView slotTemplate;
        [SerializeField] private Transform container;
        [Tooltip("Chữ \"FULL!\" nảy lên trên khay khi khay đầy mà vẫn kéo rắn vào lỗ (để tắt sẵn).")]
        [SerializeField] private TextMeshPro fullLabel;

        [Tooltip("Khoảng dịch hàng khay về phía tranh, tính theo đơn vị thế giới.")]
        [SerializeField] private float upwardOffset = 0.15f;
        [Tooltip("Khay nằm phẳng nhưng giãn chiều sâu cho trông như nhìn từ góc này (độ) thay vì góc camera, giống khay HoleOut (dockViewPitch 55).")]
        [SerializeField, Range(30f, 90f)] private float trayViewPitch = 55f;

        [Tooltip("Giữ đầu rắn hiện trên khay và mở miệng chờ khối chạy vào (chế độ khối chạy về miệng).")]
        [SerializeField] private bool keepHeadOpenInTray = false;

        [Header("Hiệu ứng bay từ lỗ lên khay")]
        [Tooltip("Thời gian quả cầu bay vòng cung từ lỗ trên bàn lên ô khay (giây, ở tốc độ x1).")]
        [SerializeField, Range(0.15f, 1.2f)] private float cometFlightDuration = 0.52f;
        [Tooltip("Độ cao đỉnh vòng cung ném bóng theo trục Y (đơn vị thế giới).")]
        [SerializeField, Range(0.5f, 8f)] private float cometArcHeight = 3.4f;
        [Tooltip("Độ cong lệch ngang nhẹ sang 1 bên (0 = bay thẳng lên rồi rơi xuống).")]
        [SerializeField, Range(0f, 2f)] private float cometArcSideOffset = 0.45f;
        [Tooltip("Curve tiến độ bay theo thời gian (0→1): nhanh lúc phóng, chậm nhẹ ở đỉnh, tăng tốc rơi xuống khay.")]
        [SerializeField] private AnimationCurve cometProgressCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 1.45f),
            new Keyframe(0.5f, 0.52f, 0.55f, 0.55f),
            new Keyframe(1f, 1f, 1.55f, 0f));
        [Tooltip("Curve độ cao vòng cung (0→1→0) nhân với cometArcHeight (kiểu ném quả bóng).")]
        [SerializeField] private AnimationCurve cometHeightCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 3.4f),
            new Keyframe(0.48f, 1f, 0f, 0f),
            new Keyframe(1f, 0f, -3.4f, 0f));
        [Tooltip("Curve tỉ lệ kích thước quả cầu dọc đường bay (nhỏ lúc ra lỗ → to ở đỉnh → gọn lúc rơi vào khay).")]
        [SerializeField] private AnimationCurve cometScaleCurve = new AnimationCurve(
            new Keyframe(0f, 0.65f, 0f, 2.2f),
            new Keyframe(0.48f, 1.3f, 0f, 0f),
            new Keyframe(1f, 0.72f, -2.2f, 0f));

        /// <summary>Thời gian bay vòng cung mặc định (ở tốc độ x1) để GameplayController đồng bộ trễ xuất phát.</summary>
        public float CometFlightDuration => Mathf.Max(0.12f, cometFlightDuration);

        /// <summary>Bật/tắt chế độ giữ đầu rắn mở miệng trên khay.</summary>
        public bool KeepHeadOpenInTray
        {
            get => keepHeadOpenInTray;
            set => keepHeadOpenInTray = value;
        }

        private const int CometPoolSize = 6;
        private const float CometLandingYOffset = 0.15f;
        private const float CometTrailTime = 0.28f;

        private sealed class ArrivalComet
        {
            public Transform Root;
            public Transform Core;
            public MeshRenderer CoreRenderer;
            public MeshRenderer HaloRenderer;
            public TrailRenderer Trail;
            public bool InUse;
            public Sequence Sequence;
        }

        private TrayModel _tray;
        private WormSim _sim;
        private PictureModel _picture;
        private Color[] _palette;
        private GameplayLayout _layout;

        private TraySlotView[] _slotViews;
        private readonly Vector3[] _slotPositions = new Vector3[TrayModel.MaxSlots];
        private readonly Tween[] _slotMoveTweens = new Tween[TrayModel.MaxSlots];
        private int _placedVisibleCount = -1;
        private const float SlotShiftDuration = 0.35f;
        private const float FullRejectShakeStrength = 0.22f;
        private const float FullRejectShakeDuration = 0.4f;
        private const int FullRejectFlashPulses = 3;
        private const float FullRejectFlashPulseDuration = 0.2f;
        private const float FullLabelHeight = 0.9f;
        private const float FullLabelPopDuration = 0.14f;
        private const float FullLabelHold = 0.45f;
        private const float FullLabelFadeDuration = 0.2f;
        private Tween _shakeTween;
        private Sequence _fullLabelSequence;
        private bool _fullAlertOn;
        private Transform _shakeTarget;
        private Vector3 _shakeOrigin;

        // Ô khóa không hiện: chỉ các ô đã mở, căn giữa hàng.
        private int VisibleSlotCount => _tray != null ? Mathf.Clamp(_tray.UnlockedCount, 1, TrayModel.MaxSlots) : TrayModel.MaxSlots;
        private readonly int[] _lastShown = new int[TrayModel.MaxSlots];
        private readonly bool[] _slotInFlight = new bool[TrayModel.MaxSlots];
        private readonly Sequence[] _slotArrivalSequences = new Sequence[TrayModel.MaxSlots];
        private readonly List<ArrivalComet> _cometPool = new List<ArrivalComet>(CometPoolSize);
        private Mesh _cometCoreMesh;
        private Mesh _cometHaloMesh;
        private Material _cometCoreMaterial;
        private Material _cometTrailMaterial;
        private MaterialPropertyBlock _cometPropBlock;
        private bool _hasPendingArrival;
        private Vector3 _pendingSourceWorld;
        private float _pendingLaunchDelay;
        private float _pendingFlightDuration;

        /// <summary>
        /// Gắn model khay, bảng màu và bố cục màn chơi; tạo/tái dùng <see cref="TrayModel.MaxSlots"/> ô khay,
        /// đặt đều trong vùng <see cref="LayoutMath.LayoutResult.Tray"/> và đăng ký sự kiện.
        /// </summary>
        public void Init(TrayModel tray, Color[] palette, GameplayLayout layout, WormSim sim = null, PictureModel picture = null)
        {
            CancelAllCometArrivals();
            Unsubscribe();

            _tray = tray;
            _sim = sim;
            _picture = picture;
            _palette = palette;
            _layout = layout;
            _hasPendingArrival = false;

            if (_tray == null || _layout == null)
            {
                HideSlots();
                return;
            }

            EnsureSlotPool();
            PlaceSlots();

            _tray.SlotFilled += OnSlotFilled;
            _tray.SlotChanged += OnSlotChanged;
            _tray.SlotCleared += OnSlotCleared;
            _layout.Changed += OnLayoutChanged;

            RefreshAll();
        }

        /// <summary>
        /// Đăng ký vị trí lỗ trên bàn cho lần <see cref="TrayModel.TryPush"/> tiếp theo để bắn vệt sao chổi
        /// bay vòng cung từ miệng lỗ lên đúng ô khay thay vì teleport tức thời.
        /// </summary>
        public void PrepareNextArrival(Vector3 holeWorldPosition, float launchDelay, float flightDuration)
        {
            _hasPendingArrival = true;
            _pendingSourceWorld = holeWorldPosition;
            _pendingLaunchDelay = Mathf.Max(0f, launchDelay);
            _pendingFlightDuration = Mathf.Max(0.08f, flightDuration);
        }

        /// <summary>Lấy vị trí thế giới 3D của tâm ô khay thứ <paramref name="slot"/>.</summary>
        public Vector3 SlotWorldPosition(int slot)
        {
            int clamped = Mathf.Clamp(slot, 0, TrayModel.MaxSlots - 1);
            if (_layout != null)
            {
                return TrayGeometry.CenteredSlotPosition(clamped, VisibleSlotCount, TrayModel.MaxSlots, _layout.Current.Tray)
                    + (Vector3.forward * upwardOffset);
            }

            return _slotPositions[clamped];
        }

        public bool TryGetHoleWorldPosition(int slot, out Vector3 position)
        {
            if (IsValidSlot(slot))
            {
                return _slotViews[slot].TryGetHoleWorldPosition(out position);
            }

            position = Vector3.zero;
            return false;
        }

        /// <summary>Lấy vị trí thế giới 3D miệng đầu rắn ở ô khay <paramref name="slot"/>.</summary>
        public bool TryGetMouthWorldPosition(int slot, out Vector3 position)
        {
            if (IsValidSlot(slot))
            {
                return _slotViews[slot].TryGetMouthWorldPosition(out position);
            }

            position = Vector3.zero;
            return false;
        }

        /// <summary>Nảy lỗ khay (ô đứng yên) khi một khối pixel vừa chạy vào miệng rắn.</summary>
        public void PulseSlotEat(int slot)
        {
            if (IsValidSlot(slot) && _tray != null && _tray.Slots[slot].IsOccupied)
            {
                _slotViews[slot].PunchHole();
            }
        }

        /// <summary>Đồng bộ lại toàn bộ trạng thái khóa / trống / có tắc kè của mọi ô khay (ví dụ sau khi gọi UnlockSlot).</summary>
        public void RefreshAll()
        {
            if (_tray == null || _slotViews == null)
            {
                return;
            }

            if (_layout != null && VisibleSlotCount != _placedVisibleCount)
            {
                PlaceSlots();
            }

            IReadOnlyList<TraySlot> slots = _tray.Slots;
            int unlockedCount = _tray.UnlockedCount;

            for (int i = 0; i < _slotViews.Length; i++)
            {
                TraySlotView slotView = _slotViews[i];
                if (slotView == null)
                {
                    continue;
                }

                if (i >= unlockedCount)
                {
                    _lastShown[i] = -1;
                    slotView.SetLocked(true);
                    continue;
                }

                slotView.SetLocked(false);

                TraySlot entry = slots[i];
                if (entry.IsOccupied)
                {
                    _lastShown[i] = entry.Shown;
                    slotView.SetOccupied(ResolvePaletteColor(entry.Color), entry.Shown, IsGeckoHome(i));
                    slotView.SetMouthOpen(keepHeadOpenInTray);
                }
                else
                {
                    _lastShown[i] = -1;
                    slotView.SetEmpty();
                }
            }
        }

        /// <summary>
        /// Cập nhật nhấp nháy cảnh báo cho ô trống cuối cùng trên khay: chỉ bật khi <paramref name="enabled"/> đúng,
        /// tổng số ô mở khóa lớn hơn 1 và còn đúng 1 ô mở khóa đang trống; các trường hợp khác tắt toàn bộ.
        /// </summary>
        public void UpdateFullWarning(bool enabled)
        {
            if (_slotViews == null)
            {
                return;
            }

            int warningSlot = -1;
            if (enabled && _tray != null && _tray.UnlockedCount > 1)
            {
                IReadOnlyList<TraySlot> slots = _tray.Slots;
                int unlockedCount = Mathf.Min(_tray.UnlockedCount, slots.Count);
                int emptyCount = 0;
                int lastEmptyIndex = -1;

                for (int i = 0; i < unlockedCount; i++)
                {
                    if (!slots[i].IsOccupied)
                    {
                        emptyCount++;
                        lastEmptyIndex = i;
                    }
                }

                if (emptyCount == 1)
                {
                    warningSlot = lastEmptyIndex;
                }
            }

            for (int i = 0; i < _slotViews.Length; i++)
            {
                TraySlotView slotView = _slotViews[i];
                if (slotView != null)
                {
                    slotView.SetWarning(i == warningSlot);
                }
            }

            UpdateFullAlert(enabled && _tray != null && _tray.IsFull);
        }

        // Khay vừa đầy: các ô nảy 1 nhịp + âm + rung nhẹ; còn đầy thì các ô đập đỏ liên tục.
        private void UpdateFullAlert(bool full)
        {
            bool justFull = full && !_fullAlertOn;
            _fullAlertOn = full;
            for (int i = 0; i < _slotViews.Length; i++)
            {
                TraySlotView slotView = _slotViews[i];
                if (slotView == null)
                {
                    continue;
                }

                slotView.SetFullAlert(full);
                if (justFull && slotView.gameObject.activeInHierarchy)
                {
                    slotView.Punch();
                }
            }

            if (justFull)
            {
                AudioManager.Play(SoundId.TrayFull);
                AudioManager.Vibrate(HapticType.Light);
            }
        }

        /// <summary>
        /// Khay đầy mà người chơi vẫn kéo rắn vào lỗ: khay rung ngang ngắn, các ô mở nháy đỏ 2 nhịp.
        /// </summary>
        public void PlayFullReject()
        {
            if (_slotViews == null || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillFullRejectShake();
            Transform shaken = container != null ? container : transform;
            _shakeTarget = shaken;
            _shakeOrigin = shaken.localPosition;
            Tween tw = null;
            tw = shaken.DOPunchPosition(new Vector3(FullRejectShakeStrength, 0f, 0f), FullRejectShakeDuration, 12, 0.8f)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_shakeTween == tw)
                    {
                        _shakeTween = null;
                        if (_shakeTarget != null)
                        {
                            _shakeTarget.localPosition = _shakeOrigin;
                        }
                    }
                });
            _shakeTween = tw;

            for (int i = 0; i < _slotViews.Length; i++)
            {
                if (_slotViews[i] != null)
                {
                    _slotViews[i].PlayFullFlash(FullRejectFlashPulses, FullRejectFlashPulseDuration);
                }
            }

            PlayFullLabel();
        }

        private void PlayFullLabel()
        {
            if (fullLabel == null || _layout == null)
            {
                return;
            }

            KillFullLabel();
            Rect tray = _layout.Current.Tray;
            Transform label = fullLabel.transform;
            label.position = new Vector3(tray.center.x, FullLabelHeight, tray.yMax);
            label.rotation = GeckoSkin.CameraFacingRotation;
            label.localScale = Vector3.zero;
            fullLabel.alpha = 1f;
            fullLabel.gameObject.SetActive(true);

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            seq.Append(label.DOScale(1.15f, FullLabelPopDuration).SetEase(Ease.OutBack));
            seq.Append(label.DOScale(1f, FullLabelPopDuration * 0.5f));
            seq.AppendInterval(FullLabelHold);
            seq.Append(DOTween.To(() => fullLabel.alpha, a => fullLabel.alpha = a, 0f, FullLabelFadeDuration));
            seq.OnKill(() =>
            {
                if (_fullLabelSequence == seq)
                {
                    _fullLabelSequence = null;
                    if (fullLabel != null)
                    {
                        fullLabel.gameObject.SetActive(false);
                    }
                }
            });
            _fullLabelSequence = seq;
        }

        private void KillFullLabel()
        {
            if (_fullLabelSequence != null)
            {
                Sequence toKill = _fullLabelSequence;
                _fullLabelSequence = null;
                toKill.Kill();
            }

            if (fullLabel != null)
            {
                fullLabel.gameObject.SetActive(false);
            }
        }

        private void KillFullRejectShake()
        {
            if (_shakeTween != null)
            {
                Tween t = _shakeTween;
                _shakeTween = null;
                t.Kill();
                if (_shakeTarget != null)
                {
                    _shakeTarget.localPosition = _shakeOrigin;
                }
            }
        }

        private void OnDisable()
        {
            CancelAllCometArrivals();
            KillSlotMoveTweens();
            KillFullRejectShake();
            KillFullLabel();
        }

        private void KillSlotMoveTweens()
        {
            for (int i = 0; i < _slotMoveTweens.Length; i++)
            {
                _slotMoveTweens[i]?.Kill();
                _slotMoveTweens[i] = null;
            }
        }

        private void OnDestroy()
        {
            CancelAllCometArrivals();
            KillSlotMoveTweens();
            KillFullRejectShake();
            KillFullLabel();
            if (_cometCoreMesh != null) Destroy(_cometCoreMesh);
            if (_cometHaloMesh != null) Destroy(_cometHaloMesh);
            if (_cometCoreMaterial != null) Destroy(_cometCoreMaterial);
            if (_cometTrailMaterial != null) Destroy(_cometTrailMaterial);
            Unsubscribe();
        }

        private void LateUpdate()
        {
            if (_tray == null || _sim == null || _slotViews == null)
            {
                return;
            }

            IReadOnlyList<TraySlot> slots = _tray.Slots;
            for (int i = 0; i < _slotViews.Length; i++)
            {
                if (_slotInFlight[i])
                {
                    continue;
                }

                if (slots[i].IsOccupied && _slotViews[i] != null)
                {
                    _slotViews[i].SetGeckoVisible(IsGeckoHome(i));
                    if (keepHeadOpenInTray)
                    {
                        _slotViews[i].SetMouthOpen(true);
                    }
                }
            }
        }

        private bool IsGeckoHome(int slotIndex)
        {
            return keepHeadOpenInTray || _sim == null || _sim.Worms[slotIndex].State == WormState.Home;
        }

        private void OnLayoutChanged()
        {
            if (_layout == null)
            {
                return;
            }

            PlaceSlots();
        }

        private void OnSlotFilled(int slotIndex)
        {
            if (!IsValidSlot(slotIndex))
            {
                _hasPendingArrival = false;
                return;
            }

            TraySlot entry = _tray.Slots[slotIndex];
            _lastShown[slotIndex] = entry.Shown;

            TraySlotView slotView = _slotViews[slotIndex];
            Color color = ResolvePaletteColor(entry.Color);

            if (_hasPendingArrival && gameObject.activeInHierarchy && Application.isPlaying)
            {
                Vector3 source = _pendingSourceWorld;
                float launchDelay = _pendingLaunchDelay;
                float flightDuration = _pendingFlightDuration;
                _hasPendingArrival = false;

                LaunchCometToSlot(slotIndex, source, color, entry.Color, entry.Shown, launchDelay, flightDuration);
                return;
            }

            _hasPendingArrival = false;
            bool showHead = ShouldShowTrayHead(slotIndex, entry.Color);
            slotView.PlayArrive(color, entry.Shown, showHead);
            slotView.SetMouthOpen(keepHeadOpenInTray);
        }

        private void OnSlotChanged(int slotIndex)
        {
            if (!IsValidSlot(slotIndex))
            {
                return;
            }

            TraySlot entry = _tray.Slots[slotIndex];
            if (!entry.IsOccupied)
            {
                return;
            }

            // Số hiển thị chỉ đổi khi đốt bò về khay (GDD 3.2); bỏ qua khi chỉ giảm Remaining lúc đang ăn.
            if (entry.Shown == _lastShown[slotIndex])
            {
                return;
            }

            _lastShown[slotIndex] = entry.Shown;
            if (_slotInFlight[slotIndex])
            {
                return;
            }

            TraySlotView slotView = _slotViews[slotIndex];
            slotView.SetOccupied(ResolvePaletteColor(entry.Color), entry.Shown, IsGeckoHome(slotIndex));
            slotView.PunchHole();
            slotView.PunchCount();
        }

        private void OnSlotCleared(int slotIndex)
        {
            if (!IsValidSlot(slotIndex))
            {
                return;
            }

            CancelSlotArrival(slotIndex);
            _lastShown[slotIndex] = -1;
            _slotViews[slotIndex].PopClear();
        }

        private void EnsureSlotPool()
        {
            if (_slotViews != null && _slotViews.Length == TrayModel.MaxSlots)
            {
                for (int i = 0; i < _slotViews.Length; i++)
                {
                    if (_slotViews[i] != null && !_slotViews[i].gameObject.activeSelf)
                    {
                        _slotViews[i].gameObject.SetActive(true);
                    }
                }

                return;
            }

            if (slotTemplate == null)
            {
                Debug.LogError($"[{name}] Thiếu tham chiếu slotTemplate trong TrayView.", this);
                return;
            }

            Transform parent = container != null ? container : transform;
            _slotViews = new TraySlotView[TrayModel.MaxSlots];

            for (int i = 0; i < TrayModel.MaxSlots; i++)
            {
                TraySlotView instance = Instantiate(slotTemplate, parent);
                instance.gameObject.SetActive(true);
                _slotViews[i] = instance;
                instance.ApplyLook();
                _lastShown[i] = -1;
            }
        }

        private void PlaceSlots()
        {
            int visible = VisibleSlotCount;
            // Vừa mở thêm ô trong ván: các ô cũ trượt sang vị trí mới cho cả hàng luôn cách đều, căn giữa.
            bool animate = _placedVisibleCount > 0 && visible != _placedVisibleCount && isActiveAndEnabled;
            _placedVisibleCount = visible;
            for (int i = 0; i < TrayModel.MaxSlots; i++)
            {
                Vector3 pos = SlotWorldPosition(i);
                _slotPositions[i] = pos;

                if (_slotViews != null && i < _slotViews.Length && _slotViews[i] != null)
                {
                    TraySlotView view = _slotViews[i];
                    bool show = i < visible;
                    bool wasShown = view.gameObject.activeSelf;
                    view.gameObject.SetActive(show);
                    _slotMoveTweens[i]?.Kill();
                    _slotMoveTweens[i] = null;
                    if (animate && show && wasShown)
                    {
                        _slotMoveTweens[i] = view.transform.DOMove(pos, SlotShiftDuration).SetEase(Ease.OutBack).SetLink(view.gameObject);
                    }
                    else
                    {
                        view.transform.position = pos;
                        if (animate && show)
                        {
                            view.Punch();
                        }
                    }

                    float slotScale = Mathf.Min(1f, _layout.Current.Tray.height / 1.35f,
                        TrayGeometry.SlotStep(TrayModel.MaxSlots, _layout.Current.Tray) / 1.75f);
                    _slotViews[i].SetLayoutScale(slotScale);
                    _slotViews[i].SetDepthStretch(Mathf.Sin(trayViewPitch * Mathf.Deg2Rad)
                        / Mathf.Max(0.01f, Mathf.Sin(_layout.CameraPitch * Mathf.Deg2Rad)));
                }
            }
        }

        private void HideSlots()
        {
            if (_slotViews == null)
            {
                return;
            }

            for (int i = 0; i < _slotViews.Length; i++)
            {
                if (_slotViews[i] != null)
                {
                    _slotViews[i].gameObject.SetActive(false);
                }

                _lastShown[i] = -1;
            }
        }

        private bool IsValidSlot(int slotIndex)
        {
            return _tray != null
                && _slotViews != null
                && slotIndex >= 0
                && slotIndex < _slotViews.Length
                && _slotViews[slotIndex] != null;
        }

        private Color ResolvePaletteColor(int colorIndex)
        {
            if (_palette != null && colorIndex >= 0 && colorIndex < _palette.Length)
            {
                return _palette[colorIndex];
            }

            return MissingPaletteColor;
        }

        private bool ShouldShowTrayHead(int slotIndex, int colorIndex)
        {
            if (keepHeadOpenInTray)
            {
                return true;
            }

            if (_sim != null && _sim.Worms[slotIndex].State != WormState.Home)
            {
                return false;
            }

            // Nếu tranh đã có pixel lộ cùng màu, rắn sẽ bò ra ngay sau khi sao chổi chạm ô -> không bật đầu chờ gây nháy.
            if (_picture != null && _picture.CountExposed(colorIndex) > 0)
            {
                return false;
            }

            return true;
        }

        private void LaunchCometToSlot(
            int slotIndex,
            Vector3 sourceWorld,
            Color color,
            int colorIndex,
            int initialShown,
            float launchDelay,
            float flightDuration)
        {
            CancelSlotArrival(slotIndex);

            _slotInFlight[slotIndex] = true;
            _slotViews[slotIndex].SetEmpty();

            Sequence seq = DOTween.Sequence().SetLink(gameObject);
            if (launchDelay > 0.001f)
            {
                seq.AppendInterval(launchDelay);
            }

            ArrivalComet comet = null;
            Vector3 startPos = sourceWorld;
            Vector3 endPos = SlotWorldPosition(slotIndex);
            endPos.y = TrayGeometry.TrayHeight + CometLandingYOffset;

            // Điểm điều khiển lệch ngang nhẹ trên mặt phẳng XZ; độ cao vòng cung (Y) lấy theo cometHeightCurve.
            Vector3 mid = (startPos + endPos) * 0.5f;
            float sideSign = (endPos.x - startPos.x) >= 0f ? 1f : -1f;
            if (Mathf.Abs(endPos.x - startPos.x) < 0.35f)
            {
                sideSign = slotIndex < (TrayModel.MaxSlots / 2) ? -1f : 1f;
            }

            Vector3 midControl = mid + new Vector3(sideSign * cometArcSideOffset, 0f, 0f);

            seq.AppendCallback(() =>
            {
                comet = AcquireComet(startPos, color);
                if (comet != null && comet.Core != null)
                {
                    float startScale = EvaluateCurve(cometScaleCurve, 0f, 0.65f);
                    comet.Core.localScale = Vector3.one * Mathf.Max(0.05f, startScale);
                }
            });

            float elapsed = 0f;
            seq.Append(DOTween.To(() => elapsed, t =>
            {
                elapsed = t;
                if (comet == null || comet.Root == null)
                {
                    return;
                }

                float u = Mathf.Clamp01(EvaluateCurve(cometProgressCurve, t, t));
                float inv = 1f - u;
                Vector3 pos = (inv * inv * startPos) + (2f * inv * u * midControl) + (u * u * endPos);

                float arcLift = EvaluateCurve(cometHeightCurve, u, Mathf.Sin(u * Mathf.PI));
                pos.y += arcLift * cometArcHeight;
                comet.Root.position = pos;

                float scale = EvaluateCurve(cometScaleCurve, u, 0.65f + (Mathf.Sin(u * Mathf.PI) * 0.65f));
                comet.Core.localScale = Vector3.one * Mathf.Max(0.05f, scale);
            }, 1f, flightDuration).SetEase(Ease.Linear));

            seq.AppendCallback(() =>
            {
                _slotInFlight[slotIndex] = false;
                _slotArrivalSequences[slotIndex] = null;

                if (comet != null)
                {
                    FinishCometFlight(comet);
                    comet = null;
                }

                if (_tray == null || !IsValidSlot(slotIndex))
                {
                    return;
                }

                TraySlot liveSlot = _tray.Slots[slotIndex];
                if (!liveSlot.IsOccupied)
                {
                    return;
                }

                Color liveColor = ResolvePaletteColor(liveSlot.Color);
                bool showHead = ShouldShowTrayHead(slotIndex, liveSlot.Color);
                _lastShown[slotIndex] = liveSlot.Shown;
                _slotViews[slotIndex].PlayArrive(liveColor, liveSlot.Shown, showHead);
                _slotViews[slotIndex].SetMouthOpen(keepHeadOpenInTray);
            });

            seq.OnKill(() =>
            {
                if (_slotArrivalSequences[slotIndex] == seq)
                {
                    _slotArrivalSequences[slotIndex] = null;
                }

                _slotInFlight[slotIndex] = false;
                if (comet != null)
                {
                    ReleaseCometImmediate(comet);
                    comet = null;
                }
            });

            _slotArrivalSequences[slotIndex] = seq;
        }

        private static float EvaluateCurve(AnimationCurve curve, float t, float fallback)
        {
            return curve != null && curve.length > 0 ? curve.Evaluate(t) : fallback;
        }

        private void CancelSlotArrival(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slotArrivalSequences.Length)
            {
                return;
            }

            _slotInFlight[slotIndex] = false;
            if (_slotArrivalSequences[slotIndex] != null)
            {
                Sequence s = _slotArrivalSequences[slotIndex];
                _slotArrivalSequences[slotIndex] = null;
                s.Kill();
            }
        }

        private void CancelAllCometArrivals()
        {
            _hasPendingArrival = false;
            for (int i = 0; i < _slotArrivalSequences.Length; i++)
            {
                CancelSlotArrival(i);
            }

            for (int i = 0; i < _cometPool.Count; i++)
            {
                ReleaseCometImmediate(_cometPool[i]);
            }
        }

        private void EnsureCometAssets()
        {
            if (_cometCoreMesh == null)
            {
                _cometCoreMesh = ProceduralMeshes.RoundedBox(Vector3.one * 0.34f, 0.17f, 4, bottomFace: true);
                _cometCoreMesh.name = "TrayCometCoreMesh";
            }

            if (_cometHaloMesh == null)
            {
                _cometHaloMesh = ProceduralMeshes.Disc(0.46f, 20, 0f);
                _cometHaloMesh.name = "TrayCometHaloMesh";
            }

            if (_cometCoreMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                _cometCoreMaterial = new Material(shader) { name = "TrayCometCoreMat" };
                ConfigureTransparentUnlit(_cometCoreMaterial, additive: false, queueOffset: 30);
            }

            if (_cometTrailMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                _cometTrailMaterial = new Material(shader) { name = "TrayCometTrailMat" };
                ConfigureTransparentUnlit(_cometTrailMaterial, additive: true, queueOffset: 28);
            }

            if (_cometPropBlock == null)
            {
                _cometPropBlock = new MaterialPropertyBlock();
            }
        }

        private static void ConfigureTransparentUnlit(Material mat, bool additive, int queueOffset)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
            }

            if (mat.HasProperty("_Blend"))
            {
                mat.SetFloat("_Blend", additive ? 2f : 0f);
            }

            if (mat.HasProperty("_SrcBlend"))
            {
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            }

            if (mat.HasProperty("_DstBlend"))
            {
                mat.SetFloat("_DstBlend", (float)(additive
                    ? UnityEngine.Rendering.BlendMode.One
                    : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            }

            if (mat.HasProperty("_ZWrite"))
            {
                mat.SetFloat("_ZWrite", 0f);
            }

            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + queueOffset;
        }

        private ArrivalComet AcquireComet(Vector3 startPos, Color color)
        {
            EnsureCometAssets();

            ArrivalComet comet = null;
            for (int i = 0; i < _cometPool.Count; i++)
            {
                if (!_cometPool[i].InUse)
                {
                    comet = _cometPool[i];
                    break;
                }
            }

            if (comet == null)
            {
                comet = CreateCometInstance();
                _cometPool.Add(comet);
            }

            comet.InUse = true;
            if (comet.Sequence != null)
            {
                comet.Sequence.Kill();
                comet.Sequence = null;
            }

            comet.Root.position = startPos;
            comet.Root.gameObject.SetActive(true);
            comet.Core.gameObject.SetActive(true);
            comet.Core.localScale = Vector3.one * 0.78f;

            Color coreBright = Color.Lerp(color, Color.white, 0.45f);
            coreBright.a = 1f;
            SetRendererColor(comet.CoreRenderer, coreBright);

            Color haloColor = Color.Lerp(color, Color.white, 0.25f);
            haloColor.a = 0.42f;
            SetRendererColor(comet.HaloRenderer, haloColor);

            TrailRenderer trail = comet.Trail;
            trail.Clear();
            trail.emitting = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.Lerp(color, Color.white, 0.55f), 0f),
                    new GradientColorKey(color, 0.45f),
                    new GradientColorKey(color, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.55f, 0.55f),
                    new GradientAlphaKey(0f, 1f),
                });
            trail.colorGradient = grad;

            return comet;
        }

        private ArrivalComet CreateCometInstance()
        {
            GameObject rootObj = new GameObject("TrayArrivalComet");
            rootObj.transform.SetParent(transform, false);

            GameObject coreObj = new GameObject("Core");
            coreObj.transform.SetParent(rootObj.transform, false);
            coreObj.AddComponent<MeshFilter>().sharedMesh = _cometCoreMesh;
            MeshRenderer coreRenderer = coreObj.AddComponent<MeshRenderer>();
            coreRenderer.sharedMaterial = _cometCoreMaterial;
            coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            coreRenderer.receiveShadows = false;

            GameObject haloObj = new GameObject("Halo");
            haloObj.transform.SetParent(coreObj.transform, false);
            haloObj.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            haloObj.AddComponent<MeshFilter>().sharedMesh = _cometHaloMesh;
            MeshRenderer haloRenderer = haloObj.AddComponent<MeshRenderer>();
            haloRenderer.sharedMaterial = _cometTrailMaterial;
            haloRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            haloRenderer.receiveShadows = false;

            TrailRenderer trail = rootObj.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _cometTrailMaterial;
            trail.time = CometTrailTime;
            trail.minVertexDistance = 0.04f;
            trail.alignment = LineAlignment.View;
            trail.numCapVertices = 4;
            trail.numCornerVertices = 4;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            AnimationCurve widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.30f),
                new Keyframe(0.55f, 0.16f),
                new Keyframe(1f, 0.01f));
            trail.widthCurve = widthCurve;

            rootObj.SetActive(false);
            return new ArrivalComet
            {
                Root = rootObj.transform,
                Core = coreObj.transform,
                CoreRenderer = coreRenderer,
                HaloRenderer = haloRenderer,
                Trail = trail,
                InUse = false,
            };
        }

        private void FinishCometFlight(ArrivalComet comet)
        {
            if (comet == null || comet.Root == null)
            {
                return;
            }

            comet.Core.gameObject.SetActive(false);
            comet.Trail.emitting = false;

            // Giữ đối tượng thêm đúng CometTrailTime để đuôi sáng tắt mượt tự nhiên rồi mới trả về pool.
            Sequence cleanup = DOTween.Sequence().SetLink(gameObject);
            cleanup.AppendInterval(CometTrailTime + 0.03f);
            cleanup.OnComplete(() => ReleaseCometImmediate(comet));
            comet.Sequence = cleanup;
        }

        private static void ReleaseCometImmediate(ArrivalComet comet)
        {
            if (comet == null)
            {
                return;
            }

            if (comet.Sequence != null)
            {
                Sequence s = comet.Sequence;
                comet.Sequence = null;
                s.Kill();
            }

            comet.InUse = false;
            if (comet.Trail != null)
            {
                comet.Trail.emitting = false;
                comet.Trail.Clear();
            }

            if (comet.Root != null)
            {
                comet.Root.gameObject.SetActive(false);
            }
        }

        private void SetRendererColor(Renderer targetRenderer, Color color)
        {
            if (targetRenderer == null)
            {
                return;
            }

            targetRenderer.GetPropertyBlock(_cometPropBlock);
            _cometPropBlock.SetColor("_BaseColor", color);
            _cometPropBlock.SetColor("_Color", color);
            targetRenderer.SetPropertyBlock(_cometPropBlock);
        }

        private void Unsubscribe()
        {
            if (_tray != null)
            {
                _tray.SlotFilled -= OnSlotFilled;
                _tray.SlotChanged -= OnSlotChanged;
                _tray.SlotCleared -= OnSlotCleared;
                _tray = null;
            }

            if (_layout != null)
            {
                _layout.Changed -= OnLayoutChanged;
                _layout = null;
            }
        }
    }
}
