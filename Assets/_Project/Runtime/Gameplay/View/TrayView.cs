using System.Collections.Generic;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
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
        [SerializeField] private Material panelMaterial;
        [SerializeField] private Material frameMaterial;
        private MeshFilter _panelFilter;
        private MeshFilter _frameFilter;
        private Mesh _panelMesh;
        private Mesh _frameMesh;

        [Tooltip("Khoảng dịch hàng khay về phía tranh, tính theo đơn vị thế giới.")]
        [SerializeField] private float upwardOffset = 0.15f;

        private TrayModel _tray;
        private WormSim _sim;
        private Color[] _palette;
        private GameplayLayout _layout;

        private TraySlotView[] _slotViews;
        private readonly Vector3[] _slotPositions = new Vector3[TrayModel.MaxSlots];
        private readonly int[] _lastShown = new int[TrayModel.MaxSlots];

        /// <summary>
        /// Gắn model khay, bảng màu và bố cục màn chơi; tạo/tái dùng <see cref="TrayModel.MaxSlots"/> ô khay,
        /// đặt đều trong vùng <see cref="LayoutMath.LayoutResult.Tray"/> và đăng ký sự kiện.
        /// </summary>
        public void Init(TrayModel tray, Color[] palette, GameplayLayout layout, WormSim sim = null)
        {
            Unsubscribe();

            _tray = tray;
            _sim = sim;
            _palette = palette;
            _layout = layout;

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

        /// <summary>Lấy vị trí thế giới 3D của tâm ô khay thứ <paramref name="slot"/>.</summary>
        public Vector3 SlotWorldPosition(int slot)
        {
            int clamped = Mathf.Clamp(slot, 0, TrayModel.MaxSlots - 1);
            if (_layout != null)
            {
                return TrayGeometry.SlotWorldPosition(clamped, TrayModel.MaxSlots, _layout.Current.Tray)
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

        /// <summary>Đồng bộ lại toàn bộ trạng thái khóa / trống / có tắc kè của mọi ô khay (ví dụ sau khi gọi UnlockSlot).</summary>
        public void RefreshAll()
        {
            if (_tray == null || _slotViews == null)
            {
                return;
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
                }
                else
                {
                    _lastShown[i] = -1;
                    slotView.SetEmpty();
                }
            }
        }

        private void OnDestroy()
        {
            if (_panelMesh != null) Destroy(_panelMesh);
            if (_frameMesh != null) Destroy(_frameMesh);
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
                if (slots[i].IsOccupied && _slotViews[i] != null)
                {
                    _slotViews[i].SetGeckoVisible(IsGeckoHome(i));
                }
            }
        }

        private bool IsGeckoHome(int slotIndex)
        {
            return _sim == null || _sim.Worms[slotIndex].State == WormState.Home;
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
                return;
            }

            TraySlot entry = _tray.Slots[slotIndex];
            _lastShown[slotIndex] = entry.Shown;

            TraySlotView slotView = _slotViews[slotIndex];
            slotView.PlayArrive(ResolvePaletteColor(entry.Color), entry.Shown);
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
            TraySlotView slotView = _slotViews[slotIndex];
            slotView.SetOccupied(ResolvePaletteColor(entry.Color), entry.Shown, IsGeckoHome(slotIndex));
            slotView.Punch();
        }

        private void OnSlotCleared(int slotIndex)
        {
            if (!IsValidSlot(slotIndex))
            {
                return;
            }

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
                _lastShown[i] = -1;
            }
        }

        private void PlaceSlots()
        {
            PlacePanel();
            for (int i = 0; i < TrayModel.MaxSlots; i++)
            {
                Vector3 pos = SlotWorldPosition(i);
                _slotPositions[i] = pos;

                if (_slotViews != null && i < _slotViews.Length && _slotViews[i] != null)
                {
                    _slotViews[i].transform.position = pos;
                    float slotScale = Mathf.Min(1f, _layout.Current.Tray.height / 1.35f,
                        TrayGeometry.SlotStep(TrayModel.MaxSlots, _layout.Current.Tray) / 1.75f);
                    _slotViews[i].SetLayoutScale(slotScale);
                }
            }
        }

        private void PlacePanel()
        {
            if (_layout == null || panelMaterial == null || frameMaterial == null) return;
            if (_panelFilter == null)
            {
                _panelFilter = CreatePanelPart("TrayPanel", panelMaterial);
                _frameFilter = CreatePanelPart("TrayFrame", frameMaterial);
                _panelMesh = new Mesh { name = "TrayPanelMesh" };
                _frameMesh = new Mesh { name = "TrayFrameMesh" };
                _panelFilter.sharedMesh = _panelMesh;
                _frameFilter.sharedMesh = _frameMesh;
                var frameProperties = new MaterialPropertyBlock();
                frameProperties.SetColor("_BaseColor", new Color(0.43f, 0.30f, 0.60f, 1f));
                _frameFilter.GetComponent<Renderer>().SetPropertyBlock(frameProperties);
            }

            Rect rect = _layout.Current.Tray;
            Vector2 size = new Vector2(rect.width + 0.18f, rect.height + 0.12f);
            ProceduralMeshes.FillRoundedRectPlate(_panelMesh, size, 0.22f, 0.04f, 8);
            ProceduralMeshes.FillRoundedRectFrame(_frameMesh, size + Vector2.one * 0.16f, 0.12f, 0.26f, 0.12f, 8);
            Vector3 position = new Vector3(rect.center.x, -0.06f, rect.center.y + upwardOffset);
            _panelFilter.transform.position = position;
            _frameFilter.transform.position = position;
        }

        private MeshFilter CreatePanelPart(string partName, Material material)
        {
            var part = new GameObject(partName);
            part.transform.SetParent(transform, false);
            var filter = part.AddComponent<MeshFilter>();
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return filter;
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
