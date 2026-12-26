using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị bảng tắc kè trên mặt phẳng XZ: ô sàn không phải tường, viền trắng bao quanh (tùy chọn),
    /// các lỗ màu và các con tắc kè. Toàn bộ object lặp lại được tạo từ template và tái dùng bằng pool.
    /// </summary>
    public partial class BoardView : MonoBehaviour
    {
        /// <summary>Độ cao tâm ô sàn bảng (quy ước mặt bàn y = 0).</summary>
        public const float TileY = 0.05f;

        /// <summary>Mặt trên tấm sàn (lộ ra thành đường kẻ giữa các ô): dưới tường để ô tường trong lưới che được nó.</summary>
        private const float FloorPlateTopY = -0.15f;

        /// <summary>Chiều cao mesh tường TileFace theo đơn vị ô (mặt trên y = 0.5).</summary>
        private const float WallTileHeight = 0.5f;
        private const float WallRiseInCells = 0.08f;
        private const float PictureCornerRadiusInWallWidths = 1.3f;

        /// <summary>Độ cao tâm lỗ trên bảng.</summary>
        public const float HoleY = 0.12f;

        /// <summary>Độ cao tâm các đốt tắc kè trên bảng.</summary>
        public const float GeckoY = 0.25f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ShadowStrengthId = Shader.PropertyToID("_ToyShadowStrength");
        private static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

        private const float TileScaleRatio = 0.96f; // khe giữa ô mảnh như ảnh mẫu (trước 0,92)
        // Ô sàn là hộp bo tròn: cao đủ để bo mép vát (camera nhìn thẳng xuống chỉ thấy khối qua sáng tối ở mép).
        private const float TileBoxHeight = 0.16f;
        private const float TileBevelRadius = 0.015f; // gần như phẳng: bo lớn làm mép ô tối như đổ bóng
        private const float TileTopY = TileY + 0.06f;
        // Mesh ô HoleOut (LevelPrefabBuilder.SavedBoardCellMesh): đáy loe 0,506 ô mỗi phía nên các ô khít nhau, khe chỉ là rãnh vát.
        private const float TileShapeHalfExtentRatio = 0.506f;
        private const float FloorPlateThickness = 0.02f;
        private const float BorderThicknessRatio = 0.2f;
        private const int PlinthCornerSegments = 4;
        private const float MinPlinthHeight = 0.01f;
        private const float ShadowYOffset = 0.02f;

        [SerializeField] private Transform container;
        [SerializeField] private Renderer tileTemplate;
        [Tooltip("Mesh ô sàn bo góc vát mép của HoleOut (BoardCellTile, cỡ ~1 đơn vị, mặt trên y = 0). Trống thì dùng hộp bo tròn thủ tục.")]
        [SerializeField] private Mesh tileShapeMesh;
        [Tooltip("Material ô sàn theme sáng (shader SnackyGo/Board Cell chép từ HoleOut: gradient mép vát, rãnh tối, matcap). Trống thì dùng material của tileTemplate.")]
        [SerializeField] private Material lightTileMaterial;
        [SerializeField] private HoleView holeTemplate;
        [SerializeField] private GeckoView geckoTemplate;
        [SerializeField] private Transform borderTemplate;
        [SerializeField] private WallTileSet wallTiles;
        [SerializeField] private MeshFilter wallTemplate;
        [Tooltip("Mẫu tường riêng cho khung tranh (material khác màu tường bàn cờ). Trống thì dùng wallTemplate.")]
        [SerializeField] private MeshFilter pictureWallTemplate;
        [SerializeField] private Transform floorPlate;
        [SerializeField] private Renderer floorPlateRenderer;

        [Header("Plinth & Shadow")]
        [Tooltip("MeshFilter con hiển thị bệ đá 3D dưới bàn cờ (để trống nếu không dùng).")]
        [SerializeField] private MeshFilter plinthMeshFilter;
        [SerializeField, HideInInspector] private Renderer plinthRenderer;
        [Tooltip("Lề bệ đá mở rộng thêm ngoài vòng tường bao ngoài (tính theo số ô).")]
        [SerializeField, Min(0f)] private float plinthMargin = 0.12f;
        [Tooltip("Bán kính bo góc của bệ đá (tính theo số ô).")]
        [SerializeField, Min(0f)] private float plinthCornerRadius = 0.45f;
        [Tooltip("Độ thụt mặt trên bệ đá thấp hơn mặt sàn (đơn vị thế giới) để tránh z-fighting với đáy tường / sàn.")]
        [SerializeField, Min(0f)] private float plinthTopInset = 0.02f;
        [Tooltip("Độ sâu đáy bệ đá thấp hơn mặt sàn (tính theo số ô) để lộ rõ mặt bên khối đá từ camera nghiêng.")]
        [SerializeField, Min(0f)] private float plinthDepth = 0.55f;
        [Tooltip("Quad nằm ngang trên mặt phẳng XZ hiển thị bóng đổ mềm dưới bàn cờ (để trống nếu không dùng).")]
        [SerializeField] private Transform boardShadow;
        [Tooltip("Tỉ lệ phóng cỡ bóng đổ so với kích thước bệ đá.")]
        [SerializeField, Min(0f)] private float shadowScale = 1.18f;
        [Tooltip("Độ lệch bóng đổ về phía dưới màn hình (-Z), tính theo số ô.")]
        [SerializeField] private float shadowOffset = 0.35f;

        [Header("Tường bao bảng (kiểu HoleOut)")]
        [Tooltip("Dùng tường 3D bao quanh lưới như bàn HoleOut thay cho vòng ô tường dày bên ngoài.")]
        [SerializeField] private bool useSlimFrame = true;
        [Tooltip("Material tường theme tối (SnackyGo/BoardWall, màu như HoleOutBoardWall). Trống thì dùng material của wallTemplate.")]
        [SerializeField] private Material slimFrameMaterial;
        [Tooltip("Material tường theme sáng (M_BoardWallLight: màu kem theo theme sáng của HoleOut).")]
        [SerializeField] private Material lightSlimFrameMaterial;
        [Tooltip("Màu đế dưới tường (theme tối).")]
        [SerializeField] private Color slimPlinthColor = new Color(0.12f, 0.09f, 0.34f, 1f);

        // Số đo tường HoleOut (BoardRig / BoardShapeMesh) theo ô 1,24 của HoleOut; mesh dựng theo đơn vị này rồi
        // phóng transform theo CellSize / 1,24 để shader giữ đúng dải cao _WallBottom.._WallTop.
        private const float HoleOutCell = 1.24f;
        private const float HoleOutWallThickness = 0.37f;
        private const float HoleOutWallTop = 0.30f;
        private const float HoleOutWallBottom = -0.025f;
        private const float HoleOutWallBevel = 0.065f;
        private const float HoleOutConcaveRadius = 0.44f;

        // Bóng tắc kè đổ lên ô: đủ đậm để tắc kè trông như đứng trên ô khi nhìn thẳng xuống.
        private const float TileShadowStrength = 0.55f;

        [Header("Theme sáng")]
        [Tooltip("Khung kem 9-slice quanh bảng khi bật theme sáng (thay khung mảnh + bệ tối).")]
        [SerializeField] private SpriteRenderer lightFrame;
        [SerializeField, Min(0f)] private float lightFramePadding = 0.35f;
        [Tooltip("Phóng viền 9-slice của khung kem (HoleOut 1,32): viền dày hơn mà không đổi cỡ khung.")]
        [SerializeField, Min(0.01f)] private float lightFrameBorderScale = 1f;
        [Tooltip("Màu ô sàn theme sáng. Đặt đúng _BaseColor ô sáng của HoleOut (0,595; 0,5; 0,465): shader BoardCell tự đổi sang Gamma như HoleOut.")]
        [SerializeField] private Color lightTileColor = new Color(0.91f, 0.82f, 0.70f, 1f);
        [Tooltip("Màu ô sàn xen kẽ theme sáng; HoleOut dùng cùng _BaseColor (0,595; 0,5; 0,465).")]
        [SerializeField] private Color lightTileColorAlt = new Color(0.87f, 0.76f, 0.63f, 1f);
        [Tooltip("Material tô theo màu đỉnh (M_PicturePixel) cho khối trên ô chặn; trống thì dùng màu mờ như ô sàn.")]
        [SerializeField] private Material blockMaterial;
        [SerializeField] private Color lightFloorLineColor = new Color(0.80f, 0.67f, 0.53f, 1f);

        private readonly List<Renderer> _tilePool = new List<Renderer>();
        private readonly List<MeshFilter> _tileFilterPool = new List<MeshFilter>();
        private Gecko _highlightGecko;
        // Ô tắc kè đang kéo đứng trên giữ màu tắc kè; ô nó vừa rời tan dần (vệt như trên mặt nước), ô rời trước tan trước.
        // Nhiều bước trong cùng 1 frame (kéo nhanh) thì ô rời sau bắt đầu tan trễ thêm TrailStaggerSeconds để vẫn tan lần lượt.
        private const float HighlightTintAmount = 0.4f;
        private const float TrailFadeSeconds = 0.4f;
        private const float TrailStaggerSeconds = 0.06f;
        private readonly List<bool> _tileLit = new List<bool>();
        private int _trailFrame = -1;
        private int _trailChain;
        private static readonly Color HiddenGeckoTint = new Color(0.55f, 0.55f, 0.6f, 1f);
        private readonly List<float> _tileTrail = new List<float>();
        private readonly List<Color> _tileTrailColor = new List<Color>();
        private readonly List<Tween> _tileTrailTweens = new List<Tween>();
        private readonly List<Cell> _activeTileCells = new List<Cell>();

        // Ô chặn (tường trong lưới): cột thẳng đứng có bo tròn mượt các góc cạnh bên (không thu nhỏ mặt trên vào trong).
        private const float BlockHeightRatio = 0.45f;
        private const float BlockBevelRatio = 0.02f;
        private const float BlockConvexRadiusRatio = 0.25f;
        private static readonly Color LightBlockColor = new Color(0.85f, 0.60f, 0.39f, 1f);
        private readonly List<Renderer> _blockPool = new List<Renderer>();
        private readonly List<MeshFilter> _blockFilterPool = new List<MeshFilter>();
        private readonly List<Cell> _blockCells = new List<Cell>();
        private Mesh _blockMesh;
        private readonly List<Transform> _borderPool = new List<Transform>();
        private readonly List<MeshFilter> _wallPool = new List<MeshFilter>();
        private Mesh _pictureWallCorner;
        private Mesh _plinthMesh;
        private Mesh _tileMesh;
        private float _tileMeshSize = -1f;
        private MeshFilter _slimFrameFilter;
        private Mesh _slimFrameMesh;
        private MeshRenderer _slimFrameRenderer;
        private readonly List<HoleView> _holePool = new List<HoleView>();
        private readonly List<GeckoView> _geckoPool = new List<GeckoView>();
        private readonly List<GeckoView> _nestedUnderlayPool = new List<GeckoView>();
        private readonly Stack<GeckoView> _idleNestedUnderlays = new Stack<GeckoView>();
        private readonly HashSet<GeckoView> _activeNestedUnderlays = new HashSet<GeckoView>();

        private MaterialPropertyBlock _propertyBlock;
        private BoardModel _board;
        private Color[] _palette;
        private GameplayLayout _layout;
        private BoardGeometry.Metrics _metrics;
        private int _activeHoleCount;
        private int _activeGeckoCount;
        private Action<Gecko, ExitInfo> _onGeckoExitComplete;

        /// <summary>Số tắc kè đang chui vào từng lỗ (theo id): lỗ giữ nguyên hình tới khi tắc kè chui hết rồi mới cập nhật / biến mất.</summary>
        private readonly Dictionary<int, int> _holesReceiving = new Dictionary<int, int>();

        /// <summary>Độ dài cạnh mỗi ô bảng hiện tại (đơn vị thế giới).</summary>
        public float CellSize => _metrics.CellSize;

        private float HoleOutScale => Mathf.Max(1e-3f, CellSize) / HoleOutCell;

        private float WallHeight => TileY - FloorPlateTopY + (WallRiseInCells * CellSize);

        /// <summary>Thông số hình học hiện tại của lưới bảng.</summary>
        public BoardGeometry.Metrics Metrics => _metrics;

        /// <summary>Model bảng hiện đang được hiển thị.</summary>
        public BoardModel Board => _board;

        /// <summary>
        /// Đúng nếu bất kỳ tắc kè nào trên bảng đang chạy hoạt ảnh (bước đi, chui vào lỗ, rung, nhấc).
        /// </summary>
        public bool IsAnimating
        {
            get
            {
                if (IsPhaseTweenActive)
                {
                    return true;
                }

                for (int i = 0; i < _activeGeckoCount; i++)
                {
                    GeckoView view = _geckoPool[i];
                    if (view != null && view.IsAnimating)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// Phát ra khi hoạt ảnh chui vào lỗ của một đoạn tắc kè đã kết thúc (để controller cho bay lên khay).
        /// </summary>
        public event Action<Gecko, ExitInfo> GeckoExitedVisual;

        /// <summary>
        /// Dựng hiển thị cho bảng mới; có thể gọi lại nhiều lần khi chuyển màn (tự dọn và tái dùng pool).
        /// </summary>
        public void Init(BoardModel board, Color[] palette, GameplayLayout layout)
        {
            if (_onGeckoExitComplete == null)
            {
                _onGeckoExitComplete = HandleGeckoExitVisualComplete;
            }

            StopIntro();
            ResetPhaseOffset();
            _holesReceiving.Clear();
            _highlightGecko = null;

            DeactivateChildTemplate(tileTemplate);
            DeactivateChildTemplate(borderTemplate);
            DeactivateChildTemplate(wallTemplate);
            DeactivateChildTemplate(pictureWallTemplate);
            DeactivateChildTemplate(holeTemplate);
            DeactivateChildTemplate(geckoTemplate);

            Unsubscribe();
            ClearVisuals();

            _board = board;
            _palette = palette;
            _layout = layout;

            if (_board == null)
            {
                return;
            }

            _board.GeckoAdded += HandleGeckoAdded;
            _board.GeckoMoved += HandleGeckoMoved;
            _board.GeckoExited += HandleGeckoExited;
            _board.GeckoRemoved += HandleGeckoRemoved;
            _board.GeckoChanged += HandleGeckoChanged;
            _board.TurnAdvanced += HandleTurnAdvanced;

            if (_layout != null)
            {
                _layout.Changed += HandleLayoutChanged;
            }

            RecomputeMetrics();
            UpdateFloorPlate();
            BuildTiles();
            BuildWallsOrBorders();
            UpdatePlinthAndShadow();
            ApplyThemeVisuals();
            BuildHoles();
            BuildGeckos();
            PrewarmNestedUnderlays();
        }

        /// <summary>Chuyển tọa độ ô lưới sang tọa độ thế giới tâm ô ở độ cao <paramref name="y"/> (đã tính bảng nghiêng).</summary>
        public Vector3 CellToWorld(Cell c, float y = 0f)
        {
            return GetContainer().TransformPoint(CellToBoard(c, y));
        }

        /// <summary>
        /// Tọa độ ô trong mặt phẳng bảng (= tọa độ cục bộ của <c>container</c>): XZ phẳng như khi bảng chưa nghiêng.
        /// Dùng để đặt <c>localPosition</c> cho con của bảng.
        /// </summary>
        internal Vector3 CellToBoard(Cell c, float y = 0f)
        {
            return BoardGeometry.CellToWorld(_metrics, c, y);
        }

        /// <summary>
        /// Bắn tia từ màn hình vào mặt phẳng bảng (đã nghiêng) ở độ cao cục bộ <paramref name="boardY"/>; trả về điểm thế giới
        /// nằm trên sàn bảng (độ cao cục bộ 0).
        /// </summary>
        public bool TryScreenToBoard(Camera cam, Vector2 screenPos, float boardY, out Vector3 world)
        {
            world = default;
            if (cam == null)
            {
                return false;
            }

            Transform root = GetContainer();
            Plane plane = new Plane(root.up, root.TransformPoint(new Vector3(0f, boardY, 0f)));
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (!plane.Raycast(ray, out float enter))
            {
                return false;
            }

            Vector3 local = root.InverseTransformPoint(ray.GetPoint(enter));
            local.y = 0f;
            world = root.TransformPoint(local);
            return true;
        }

        /// <summary>Chuyển tọa độ thế giới sang ô lưới; trả về <c>false</c> nếu nằm ngoài bảng.</summary>
        public bool TryWorldToCell(Vector3 world, out Cell c)
        {
            return BoardGeometry.TryWorldToCell(_metrics, WorldToContainerLocal(world), out c);
        }

        /// <summary>Chuyển tọa độ thế giới XZ sang ô lưới gần nhất trong biên bảng.</summary>
        public bool TryWorldToClampedCell(Vector3 world, out Cell c)
        {
            return BoardGeometry.TryWorldToClampedCell(_metrics, WorldToContainerLocal(world), out c);
        }

        /// <summary>Lấy <see cref="GeckoView"/> theo mã <paramref name="geckoId"/> (O(1), không cấp phát).</summary>
        public GeckoView GetGeckoView(int geckoId)
        {
            if (geckoId < 0 || geckoId >= _activeGeckoCount)
            {
                return null;
            }

            return _geckoPool[geckoId];
        }

        /// <summary>Lấy <see cref="HoleView"/> theo mã <paramref name="holeId"/> (O(1), không cấp phát).</summary>
        public HoleView GetHoleView(int holeId)
        {
            if (holeId < 0 || holeId >= _activeHoleCount)
            {
                return null;
            }

            return _holePool[holeId];
        }

        /// <summary>Lấy <see cref="HoleView"/> nằm tại ô <paramref name="cell"/>, hoặc <c>null</c> nếu không có lỗ.</summary>
        public HoleView GetHoleViewAt(Cell cell)
        {
            if (_board == null)
            {
                return null;
            }

            int holeId = _board.HoleIdAt(cell);
            return holeId >= 0 ? GetHoleView(holeId) : null;
        }

        /// <summary>Chuyển một điểm thế giới sang tọa độ cục bộ trong <c>container</c> của bảng.</summary>
        internal Vector3 WorldToContainerLocal(Vector3 worldPos)
        {
            Transform target = GetContainer();
            return target.InverseTransformPoint(worldPos);
        }

        /// <summary>Mượn một <see cref="GeckoView"/> phụ từ pool đã dựng sẵn lúc <see cref="Init"/> để vẽ lớp bên trong khi con ngoài đang chui lỗ.</summary>
        internal GeckoView RentNestedUnderlay()
        {
            while (_idleNestedUnderlays.Count > 0)
            {
                GeckoView underlay = _idleNestedUnderlays.Pop();
                if (underlay != null)
                {
                    _activeNestedUnderlays.Add(underlay);
                    return underlay;
                }
            }

            return null;
        }

        /// <summary>Trả <see cref="GeckoView"/> phụ về pool sau khi con ngoài chui xong hoặc bị hủy hoạt ảnh.</summary>
        internal void ReturnNestedUnderlay(GeckoView underlay)
        {
            if (underlay == null || !_activeNestedUnderlays.Remove(underlay))
            {
                return;
            }

            underlay.KillAllTweens();
            underlay.gameObject.SetActive(false);
            _idleNestedUnderlays.Push(underlay);
        }

        private void OnDestroy()
        {
            StopIntro();
            Unsubscribe();
            ClearVisuals();
            DestroyProceduralMesh(ref _plinthMesh, plinthMeshFilter);
            DestroyProceduralMesh(ref _pictureWallCorner, null);
            DestroyProceduralMesh(ref _slimFrameMesh, _slimFrameFilter);
            DestroyProceduralMesh(ref _tileMesh, null);
            DestroyProceduralMesh(ref _blockMesh, null);
        }

        private void Unsubscribe()
        {
            if (_board != null)
            {
                _board.GeckoAdded -= HandleGeckoAdded;
                _board.GeckoMoved -= HandleGeckoMoved;
                _board.GeckoExited -= HandleGeckoExited;
                _board.GeckoRemoved -= HandleGeckoRemoved;
                _board.GeckoChanged -= HandleGeckoChanged;
                _board.TurnAdvanced -= HandleTurnAdvanced;
            }

            if (_layout != null)
            {
                _layout.Changed -= HandleLayoutChanged;
            }
        }

        private void ClearVisuals()
        {
            ResetTileTrails();
            _activeTileCells.Clear();
            for (int i = 0; i < _tilePool.Count; i++)
            {
                if (_tilePool[i] != null)
                {
                    _tilePool[i].gameObject.SetActive(false);
                }
            }

            HideBorderPool();
            HideWallPool();

            if (floorPlate != null)
            {
                floorPlate.gameObject.SetActive(false);
            }

            if (plinthMeshFilter != null)
            {
                plinthMeshFilter.gameObject.SetActive(false);
            }

            if (boardShadow != null)
            {
                boardShadow.gameObject.SetActive(false);
            }

            if (_slimFrameFilter != null)
            {
                _slimFrameFilter.gameObject.SetActive(false);
            }

            for (int i = 0; i < _holePool.Count; i++)
            {
                if (_holePool[i] != null)
                {
                    _holePool[i].gameObject.SetActive(false);
                }
            }

            for (int i = 0; i < _geckoPool.Count; i++)
            {
                GeckoView view = _geckoPool[i];
                if (view != null)
                {
                    view.KillAllTweens();
                    view.gameObject.SetActive(false);
                }
            }

            ReleaseAllNestedUnderlays();

            _activeHoleCount = 0;
            _activeGeckoCount = 0;
        }

        private void RecomputeMetrics()
        {
            Rect boardRect = _layout != null
                ? _layout.Current.Board
                : LayoutMath.Compute(LayoutMath.DesignWidth / LayoutMath.DesignHeight).Board;

            _metrics = BoardGeometry.Compute(boardRect, _board.Rows, _board.Cols);
            ApplyTilt(boardRect);
        }

        /// <summary>
        /// Xoay cả bảng quanh tâm vùng bảng về phía camera một góc <see cref="GameplayLayout.BoardLean"/> như HoleOut
        /// (chưa vuông góc hướng nhìn nên thấy thành tường).
        /// Con của bảng đặt bằng tọa độ mặt phẳng bảng (<see cref="CellToBoard"/>), nên chỉ cần xoay gốc.
        /// </summary>
        private void ApplyTilt(Rect boardRect)
        {
            float lean = _layout != null ? _layout.BoardLean : 0f;
            Quaternion tilt = Quaternion.Euler(-lean, 0f, 0f);
            Vector3 pivot = new Vector3(boardRect.center.x, 0f, boardRect.center.y);
            Transform root = GetContainer();
            _tiltPosition = pivot - (tilt * pivot);
            _tiltValid = true;
            _phaseSlideDistance = boardRect.width * PhaseSlideFactor;
            root.SetPositionAndRotation(_tiltPosition + (Vector3.right * _phaseOffset), tilt);
        }

        private void BuildTiles()
        {
            _activeTileCells.Clear();
            _blockCells.Clear();
            if (tileTemplate == null)
            {
                return;
            }

            Transform parent = GetContainer();
            int tileIndex = 0;
            EnsureTileMesh();

            for (int r = 0; r < _board.Rows; r++)
            {
                for (int c = 0; c < _board.Cols; c++)
                {
                    Cell cell = new Cell(r, c);
                    if (_board.IsWall(cell))
                    {
                        _blockCells.Add(cell);
                        continue;
                    }

                    Renderer tile = GetOrCreateTile(tileIndex, parent);
                    tile.gameObject.SetActive(true);
                    PlaceTile(tile, cell);
                    PaintTile(tile, cell);
                    _activeTileCells.Add(cell);
                    tileIndex++;
                }
            }

            for (int i = tileIndex; i < _tilePool.Count; i++)
            {
                if (_tilePool[i] != null)
                {
                    _tilePool[i].gameObject.SetActive(false);
                }
            }

            PlaceBlocks();
        }

        // Màu đỉnh như khối tranh: mặt phẳng trên sáng, mép vát tối, mép hướng lên màn hình có vạch sáng.
        private void PaintBlockMesh(Color top)
        {
            Vector3[] normals = _blockMesh.normals;
            Color edge = new Color(top.r * 0.72f, top.g * 0.66f, top.b * 0.66f, 1f);
            Color highlight = Color.Lerp(top, Color.white, 0.14f);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color[] colors = new Color[normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                Vector3 n = normals[i];
                Color c = Color.Lerp(edge, top, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.72f, n.y)));
                c = Color.Lerp(c, highlight, Mathf.Clamp01(1.2f * Mathf.Clamp01(n.z) * Mathf.Clamp01(n.y)));
                colors[i] = linear ? c.linear : c;
            }

            _blockMesh.colors = colors;
        }

        // Mọi ô chặn gộp thành 1 khối liền (ProceduralMeshes.FillSolidBlocks) đặt ở _blockPool[0]; màu theo theme.
        // Gọi lại khi dựng màn / đổi bố cục / đổi theme (dựng lại mesh cho đơn giản: chỉ vài chục ô, không chạy mỗi frame).
        private void PlaceBlocks()
        {
            if (_blockCells.Count == 0 || _board == null)
            {
                for (int i = 0; i < _blockPool.Count; i++)
                {
                    _blockPool[i].gameObject.SetActive(false);
                }

                return;
            }

            Transform parent = GetContainer();
            float cell = _metrics.CellSize;
            var blocked = new bool[_board.Rows, _board.Cols];
            for (int i = 0; i < _blockCells.Count; i++)
            {
                blocked[_blockCells[i].R, _blockCells[i].C] = true;
            }

            EnsureProceduralMesh(ref _blockMesh, null, "BoardBlockMesh");
            ProceduralMeshes.FillSolidBlocks(
                _blockMesh,
                _board.Cols,
                _board.Rows,
                blocked,
                cell,
                cell * BlockHeightRatio,
                cell * BlockBevelRatio,
                cell * BlockConvexRadiusRatio,
                cell * HoleOutConcaveRadius / HoleOutCell);
            if (blockMaterial != null)
            {
                PaintBlockMesh(LightBlockColor);
            }

            if (_blockPool.Count == 0)
            {
                Renderer created = Instantiate(tileTemplate, parent);
                created.name = "Block";
                _blockPool.Add(created);
                // Lấy 1 lần lúc tạo pool, như ô sàn.
                _blockFilterPool.Add(created.GetComponent<MeshFilter>());
            }

            Renderer block = _blockPool[0];
            _blockFilterPool[0].sharedMesh = _blockMesh;
            block.gameObject.SetActive(true);
            // Mesh dựng quanh tâm lưới, đáy ở y = 0: hạ xuống để mặt dưới ngang đáy ô sàn.
            Vector2 center = _metrics.GridRect.center;
            block.transform.localPosition = new Vector3(center.x, TileTopY - TileBoxHeight, center.y);
            block.transform.localRotation = Quaternion.identity;
            block.transform.localScale = Vector3.one;
            if (blockMaterial != null)
            {
                block.sharedMaterial = blockMaterial;
            }
            else
            {
                ApplyMatteColor(block, LightBlockColor, TileShadowStrength);
            }

            for (int i = 1; i < _blockPool.Count; i++)
            {
                _blockPool[i].gameObject.SetActive(false);
            }
        }

        // Mọi ô dùng chung 1 mesh: cỡ ô đổi (dựng màn / đổi bố cục) thì dựng lại mesh là đủ.
        private void EnsureTileMesh()
        {
            float tileSize = _metrics.CellSize * TileScaleRatio;
            if (_tileMesh != null && Mathf.Approximately(_tileMeshSize, tileSize))
            {
                return;
            }

            EnsureProceduralMesh(ref _tileMesh, null, "BoardTileMesh");
            if (tileShapeMesh != null)
            {
                FillTileFromShape(_metrics.CellSize);
            }
            else
            {
                ProceduralMeshes.FillRoundedBox(_tileMesh, new Vector3(tileSize, TileBoxHeight, tileSize), TileBevelRadius, PlinthCornerSegments);
            }

            _tileMeshSize = tileSize;
        }

        // Co mesh ô HoleOut theo cỡ ô như HoleOut làm; mặt trên đặt ở y = TileBoxHeight để PlaceTile giữ độ cao cũ.
        private void FillTileFromShape(float cellSize)
        {
            Vector3[] vertices = tileShapeMesh.vertices;
            float maxXZ = 0f;
            float maxY = float.NegativeInfinity;
            for (int i = 0; i < vertices.Length; i++)
            {
                maxXZ = Mathf.Max(maxXZ, Mathf.Max(Mathf.Abs(vertices[i].x), Mathf.Abs(vertices[i].z)));
                maxY = Mathf.Max(maxY, vertices[i].y);
            }

            float scaleXZ = cellSize * TileShapeHalfExtentRatio / Mathf.Max(maxXZ, 1e-4f);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                vertices[i] = new Vector3(v.x * scaleXZ, ((v.y - maxY) * cellSize) + TileBoxHeight, v.z * scaleXZ);
            }

            _tileMesh.Clear();
            _tileMesh.vertices = vertices;
            _tileMesh.normals = tileShapeMesh.normals;
            _tileMesh.uv = tileShapeMesh.uv;
            _tileMesh.triangles = tileShapeMesh.triangles;
            _tileMesh.RecalculateBounds();
        }

        private void PaintTile(Renderer tile, Cell cell)
        {
            tile.sharedMaterial = lightTileMaterial != null ? lightTileMaterial : tileTemplate.sharedMaterial;
            ApplyMatteColor(tile, BaseTileColor(cell), TileShadowStrength);
        }

        private void PlaceTile(Renderer tile, Cell cell)
        {
            Transform tileTransform = tile.transform;
            // Hộp bo tròn có đáy ở y = 0: hạ xuống để mặt trên giữ đúng độ cao cũ của ô.
            tileTransform.localPosition = CellToBoard(cell, TileTopY - TileBoxHeight);
            tileTransform.localRotation = Quaternion.identity;
            tileTransform.localScale = Vector3.one;
        }

        private void UpdateFloorPlate()
        {
            if (floorPlate == null)
            {
                return;
            }

            Rect gridRect = _metrics.GridRect;
            if (gridRect.width <= 0f || gridRect.height <= 0f)
            {
                floorPlate.gameObject.SetActive(false);
                return;
            }

            floorPlate.gameObject.SetActive(true);
            floorPlate.localPosition = new Vector3(
                gridRect.center.x,
                FloorPlateTopY - (FloorPlateThickness * 0.5f),
                gridRect.center.y);
            floorPlate.localRotation = Quaternion.identity;
            // Tường viền đứng ngang đỉnh ô: nhìn nghiêng qua khe góc bo của ô sát mép thấy xuống dưới chân tường,
            // nên tấm nền phải lấn vào dưới tường (nửa bề dày tường), không thì lộ nền phía sau thành khe hở.
            float pad = useSlimFrame ? HoleOutWallThickness * HoleOutScale * 0.5f : 0f;
            floorPlate.localScale = new Vector3(gridRect.width + (pad * 2f), FloorPlateThickness, gridRect.height + (pad * 2f));
            ApplyMatteColor(floorPlateRenderer, lightFloorLineColor, TileShadowStrength);
        }

        // Camera nhìn thẳng xuống: bóng loáng phủ đều cả mặt làm màu tối bạc thành xám, nên tắt spec / rim.
        private void ApplyMatteColor(Renderer targetRenderer, Color color, float shadowStrength = 0f)
        {
            if (targetRenderer == null)
            {
                return;
            }

            ApplyColor(targetRenderer, color, shadowStrength);
            targetRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(SpecColorId, Color.clear);
            _propertyBlock.SetColor(RimColorId, Color.clear);
            targetRenderer.SetPropertyBlock(_propertyBlock);
        }

        private void BuildWallsOrBorders()
        {
            if (useSlimFrame)
            {
                // Ô tường trong lưới để trống, lộ rãnh tối như khe lõm; khối tường lẻ nhìn từ trên xuống thành ô vuông lởm chởm.
                HideBorderPool();
                HideWallPool();
                UpdateSlimFrame();
                return;
            }

            if (_slimFrameFilter != null)
            {
                _slimFrameFilter.gameObject.SetActive(false);
            }

            if (wallTiles != null && wallTemplate != null)
            {
                HideBorderPool();
                BuildWalls(internalOnly: false);
                return;
            }

            HideWallPool();
            BuildBorders();
        }

        private void UpdateSlimFrame()
        {
            Rect gridRect = _metrics.GridRect;
            if (_board == null || gridRect.width <= 0f || gridRect.height <= 0f)
            {
                if (_slimFrameFilter != null)
                {
                    _slimFrameFilter.gameObject.SetActive(false);
                }

                return;
            }

            if (_slimFrameFilter == null)
            {
                GameObject frameGo = new GameObject("BoardSlimFrame");
                frameGo.transform.SetParent(GetContainer(), false);
                _slimFrameFilter = frameGo.AddComponent<MeshFilter>();
                MeshRenderer mr = frameGo.AddComponent<MeshRenderer>();
                _slimFrameRenderer = mr;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Material mat = slimFrameMaterial;
                if (mat == null && wallTemplate != null)
                {
                    MeshRenderer wallMr = wallTemplate.GetComponent<MeshRenderer>();
                    mat = wallMr != null ? wallMr.sharedMaterial : null;
                }

                if (mat != null)
                {
                    mr.sharedMaterial = mat;
                }
            }

            EnsureProceduralMesh(ref _slimFrameMesh, _slimFrameFilter, "BoardSlimFrameMesh");
            // Tường chỉ chạy quanh mép ngoài lưới (blocked = null); ô chặn trong bảng dựng riêng ở PlaceBlocks.
            ProceduralMeshes.FillRimWall(
                _slimFrameMesh,
                _board.Cols,
                _board.Rows,
                null,
                HoleOutCell,
                HoleOutWallThickness,
                HoleOutWallTop,
                HoleOutWallBottom,
                HoleOutWallBevel,
                HoleOutConcaveRadius);

            Material wallMat = lightSlimFrameMaterial != null ? lightSlimFrameMaterial : slimFrameMaterial;
            if (wallMat != null)
            {
                _slimFrameRenderer.sharedMaterial = wallMat;
            }

            // Như HoleOut: gốc tường ngang đỉnh ô, tường cao 0,30 ô-HoleOut trên mặt ô.
            Transform t = _slimFrameFilter.transform;
            t.localPosition = new Vector3(gridRect.center.x, TileTopY, gridRect.center.y);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * HoleOutScale;
            _slimFrameFilter.gameObject.SetActive(true);
        }

        private void BuildWalls(bool internalOnly = false)
        {
            Transform parent = GetContainer();
            int rows = _board.Rows;
            int cols = _board.Cols;
            int wallIndex = 0;
            float wallScaleY = WallHeight / WallTileHeight;
            float perimeterWidth = BoardGeometry.ComputePerimeterWidth(CellSize);
            float perimeterOffset = (CellSize - perimeterWidth) * 0.5f;

            int minR = internalOnly ? 0 : -1;
            int maxR = internalOnly ? rows - 1 : rows;
            int minC = internalOnly ? 0 : -1;
            int maxC = internalOnly ? cols - 1 : cols;

            // Duyệt thêm 1 vòng tường bao quanh lưới (-1..Rows, -1..Cols), giữ kín đủ 4 góc ngoài để đặt trên bệ đá.
            for (int r = minR; r <= maxR; r++)
            {
                for (int c = minC; c <= maxC; c++)
                {
                    Cell cell = new Cell(r, c);
                    bool inBounds = _board.InBounds(cell);
                    if (inBounds && !_board.IsWall(cell))
                    {
                        continue;
                    }

                    int mask = ComputeWallMask(r, c);
                    if (!TryResolveWallTile(mask, out Mesh wallMesh, out Quaternion wallRotation))
                    {
                        continue;
                    }

                    Vector3 position = CellToBoard(cell, FloorPlateTopY);
                    float width = CellSize;
                    float depth = CellSize;
                    if (c < 0 || c >= cols)
                    {
                        width = perimeterWidth;
                        position.x += c < 0 ? perimeterOffset : -perimeterOffset;
                    }

                    if (r < 0 || r >= rows)
                    {
                        depth = perimeterWidth;
                        position.z += r < 0 ? -perimeterOffset : perimeterOffset;
                    }

                    // Thu phần tường nằm ngoài lưới về trong lề, giữ nguyên cạnh tiếp giáp với ô chơi.
                    MeshFilter wall = GetOrCreateWall(_wallPool, wallIndex, parent);
                    PlaceWall(wall, wallMesh, wallRotation, parent.TransformPoint(position), new Vector3(width, wallScaleY, depth));
                    wallIndex++;
                }
            }

            for (int i = wallIndex; i < _wallPool.Count; i++)
            {
                if (_wallPool[i] != null)
                {
                    _wallPool[i].gameObject.SetActive(false);
                }
            }
        }

        private bool TryResolveWallTile(int mask, out Mesh wallMesh, out Quaternion wallRotation)
        {
            if (wallTiles.TryGet(mask, out wallMesh, out wallRotation))
            {
                return true;
            }

            // Dự phòng nếu bộ WallTileSet chưa bake ô kín 8 phía (FullMask): thử mask 4 cạnh kín gần nhất.
            if (mask == WallTileMath.FullMask)
            {
                if (wallTiles.TryGet(WallTileMath.FullMask & ~WallTileMath.BitNE, out wallMesh, out wallRotation))
                {
                    return true;
                }

                if (wallTiles.TryGet(
                    WallTileMath.BitN | WallTileMath.BitE | WallTileMath.BitS | WallTileMath.BitW,
                    out wallMesh,
                    out wallRotation))
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdatePlinthAndShadow()
        {
            if (plinthMeshFilter == null && boardShadow == null)
            {
                return;
            }

            Rect plinthRect;
            float cornerRadiusWorld;
            if (useSlimFrame)
            {
                Rect gridRect = _metrics.GridRect;
                // Đế ôm sát mép ngoài tường như khay đáy HoleOut (lề = bề dày tường).
                float expand = HoleOutWallThickness * HoleOutScale;
                plinthRect = gridRect.width > 0f && gridRect.height > 0f
                    ? Rect.MinMaxRect(gridRect.xMin - expand, gridRect.yMin - expand, gridRect.xMax + expand, gridRect.yMax + expand)
                    : Rect.zero;
                cornerRadiusWorld = expand;
            }
            else
            {
                plinthRect = BoardGeometry.ComputePlinthRect(_metrics, plinthMargin);
                cornerRadiusWorld = Mathf.Max(0f, plinthCornerRadius) * CellSize;
            }

            float safeDepthWorld = Mathf.Max(0f, plinthDepth) * CellSize;
            float plinthBottomY = FloorPlateTopY - safeDepthWorld;

            if (plinthMeshFilter != null)
            {
                if (plinthRect.width <= 0f || plinthRect.height <= 0f)
                {
                    plinthMeshFilter.gameObject.SetActive(false);
                }
                else
                {
                    EnsureProceduralMesh(ref _plinthMesh, plinthMeshFilter, "BoardPlinthMesh");

                    float safeTopInset = Mathf.Max(0f, plinthTopInset);
                    // Bệ là khối đặc: mặt trên phải nằm DƯỚI sàn (tường đứng trên sàn), nếu không sẽ che kín ô chơi.
                    // Chỉ phần lề ngoài vòng tường (plinthMargin) và mặt bên lộ ra thành gờ đá.
                    float plinthTopY = FloorPlateTopY - safeTopInset;
                    float plinthHeight = Mathf.Max(MinPlinthHeight, plinthTopY - plinthBottomY);

                    ProceduralMeshes.FillRoundedBox(
                        _plinthMesh,
                        new Vector3(plinthRect.width, plinthHeight, plinthRect.height),
                        cornerRadiusWorld,
                        PlinthCornerSegments,
                        bottomFace: false);

                    Transform plinthTransform = plinthMeshFilter.transform;
                    Vector3 plinthWorldPos = new Vector3(plinthRect.center.x, plinthBottomY, plinthRect.center.y);
                    plinthTransform.localPosition = plinthWorldPos;
                    plinthTransform.localRotation = Quaternion.identity;
                    plinthTransform.localScale = Vector3.one;
                    plinthMeshFilter.gameObject.SetActive(true);
                    if (useSlimFrame && plinthRenderer != null)
                    {
                        ApplyMatteColor(plinthRenderer, slimPlinthColor);
                    }
                }
            }

            if (boardShadow != null)
            {
                if (plinthRect.width <= 0f || plinthRect.height <= 0f || shadowScale <= 0f)
                {
                    boardShadow.gameObject.SetActive(false);
                }
                else
                {
                    Rect shadowRect = BoardGeometry.ComputeShadowRect(plinthRect, shadowScale, shadowOffset * CellSize);
                    float shadowBaseY = plinthMeshFilter != null ? plinthBottomY : FloorPlateTopY;
                    Vector3 shadowWorldPos = new Vector3(
                        shadowRect.center.x,
                        shadowBaseY - ShadowYOffset,
                        shadowRect.center.y);

                    boardShadow.localPosition = shadowWorldPos;
                    // Quad của Unity nằm trên mặt XY nên xoay +90° quanh X để nằm trên mặt XZ hướng mặt lên (+Y).
                    boardShadow.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    boardShadow.localScale = new Vector3(shadowRect.width, shadowRect.height, 1f);
                    boardShadow.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>Dùng cùng bộ tường của bàn để bao quanh tranh và khay.</summary>
        internal bool TryBuildPictureWalls(
            Rect opening, float thickness, float baseY, Transform parent, List<MeshFilter> pool)
        {
            float cornerRadius = thickness * PictureCornerRadiusInWallWidths;
            float straightWidth = opening.width - (2f * cornerRadius);
            float straightDepth = opening.height - (2f * cornerRadius);
            if (wallTiles == null || wallTemplate == null || thickness <= 0f
                || straightWidth <= 0f || straightDepth <= 0f
                || !wallTiles.TryGet(WallTileMath.FullMask & ~WallTileMath.BitW,
                    out Mesh straightTile, out Quaternion sourceRotation))
            {
                return false;
            }

            if (_pictureWallCorner == null)
            {
                _pictureWallCorner = ProceduralMeshes.BendWallTileCorner(
                    straightTile, sourceRotation, PictureCornerRadiusInWallWidths);
            }

            float halfThickness = thickness * 0.5f;
            float scaleY = WallHeight / WallTileHeight;
            Vector3 center = new Vector3(opening.center.x, baseY, opening.center.y);
            for (int i = 0; i < 4; i++)
            {
                Quaternion rotation = Quaternion.Euler(0f, 90f * i, 0f);
                Vector3 outward = rotation * Vector3.right;
                bool alongX = (i & 1) == 0;
                float halfExtent = (alongX ? opening.width : opening.height) * 0.5f;
                Vector3 sideSize = alongX
                    ? new Vector3(thickness, scaleY, straightDepth)
                    : new Vector3(straightWidth, scaleY, thickness);
                MeshFilter side = GetOrCreateWall(pool, i * 2, parent, PictureWallSource);
                PlaceWall(side, straightTile, rotation * sourceRotation,
                    center + (outward * (halfExtent + halfThickness)), sideSize);

                Vector3 diagonal = rotation * (Vector3.right + Vector3.forward);
                Vector3 cornerCenter = center + new Vector3(
                    diagonal.x * straightWidth * 0.5f, 0f, diagonal.z * straightDepth * 0.5f);
                MeshFilter corner = GetOrCreateWall(pool, (i * 2) + 1, parent, PictureWallSource);
                PlaceWall(corner, _pictureWallCorner, rotation, cornerCenter,
                    new Vector3(thickness, scaleY, thickness));
            }

            return true;
        }

        private static void PlaceWall(MeshFilter wall, Mesh mesh, Quaternion rotation, Vector3 worldPosition, Vector3 size)
        {
            Transform wallTransform = wall.transform;
            bool swapsAxes = Mathf.Abs((rotation * Vector3.right).z) > 0.5f;
            wall.sharedMesh = mesh;
            wallTransform.localPosition = wallTransform.parent.InverseTransformPoint(worldPosition);
            wallTransform.localRotation = rotation;
            wallTransform.localScale = swapsAxes ? new Vector3(size.z, size.y, size.x) : size;
            wall.gameObject.SetActive(true);
        }

        private int ComputeWallMask(int r, int c)
        {
            return WallTileMath.BuildMask(
                IsEmptyOrWall(r - 1, c),
                IsEmptyOrWall(r, c + 1),
                IsEmptyOrWall(r + 1, c),
                IsEmptyOrWall(r, c - 1),
                IsEmptyOrWall(r - 1, c + 1),
                IsEmptyOrWall(r + 1, c + 1),
                IsEmptyOrWall(r + 1, c - 1),
                IsEmptyOrWall(r - 1, c - 1));
        }

        private void HideBorderPool()
        {
            for (int i = 0; i < _borderPool.Count; i++)
            {
                if (_borderPool[i] != null)
                {
                    _borderPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void HideWallPool()
        {
            for (int i = 0; i < _wallPool.Count; i++)
            {
                if (_wallPool[i] != null)
                {
                    _wallPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void BuildBorders()
        {
            if (borderTemplate == null)
            {
                return;
            }

            Transform parent = GetContainer();
            float cellSize = _metrics.CellSize;
            float halfCell = cellSize * 0.5f;
            float thick = cellSize * BorderThicknessRatio;
            float halfThick = thick * 0.5f;
            float span = cellSize + (thick * 2f);
            float wallHeight = WallHeight;
            int borderIndex = 0;

            for (int r = 0; r < _board.Rows; r++)
            {
                for (int c = 0; c < _board.Cols; c++)
                {
                    Cell cell = new Cell(r, c);
                    if (_board.IsWall(cell))
                    {
                        continue;
                    }

                    Vector3 center = CellToBoard(cell, FloorPlateTopY);

                    // Mép trên (+Z) ứng với hàng r - 1.
                    if (IsEmptyOrWall(r - 1, c))
                    {
                        PlaceBorder(
                            ref borderIndex,
                            parent,
                            new Vector3(center.x, center.y, center.z + halfCell + halfThick),
                            new Vector3(span, wallHeight, thick));
                    }

                    // Mép dưới (-Z) ứng với hàng r + 1.
                    if (IsEmptyOrWall(r + 1, c))
                    {
                        PlaceBorder(
                            ref borderIndex,
                            parent,
                            new Vector3(center.x, center.y, center.z - halfCell - halfThick),
                            new Vector3(span, wallHeight, thick));
                    }

                    // Mép trái (-X) ứng với cột c - 1.
                    if (IsEmptyOrWall(r, c - 1))
                    {
                        PlaceBorder(
                            ref borderIndex,
                            parent,
                            new Vector3(center.x - halfCell - halfThick, center.y, center.z),
                            new Vector3(thick, wallHeight, span));
                    }

                    // Mép phải (+X) ứng với cột c + 1.
                    if (IsEmptyOrWall(r, c + 1))
                    {
                        PlaceBorder(
                            ref borderIndex,
                            parent,
                            new Vector3(center.x + halfCell + halfThick, center.y, center.z),
                            new Vector3(thick, wallHeight, span));
                    }
                }
            }

            for (int i = borderIndex; i < _borderPool.Count; i++)
            {
                if (_borderPool[i] != null)
                {
                    _borderPool[i].gameObject.SetActive(false);
                }
            }
        }

        private bool IsEmptyOrWall(int r, int c)
        {
            Cell neighbor = new Cell(r, c);
            return !_board.InBounds(neighbor) || _board.IsWall(neighbor);
        }

        private void PlaceBorder(ref int borderIndex, Transform parent, Vector3 worldPos, Vector3 scale)
        {
            Transform piece = GetOrCreateBorder(borderIndex, parent);
            piece.gameObject.SetActive(true);
            piece.localPosition = worldPos;
            piece.localRotation = Quaternion.identity;
            piece.localScale = scale;
            borderIndex++;
        }

        private void BuildHoles()
        {
            _activeHoleCount = 0;
            if (holeTemplate == null)
            {
                return;
            }

            Transform parent = GetContainer();
            IReadOnlyList<Hole> holes = _board.Holes;
            _activeHoleCount = holes.Count;

            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                HoleView view = GetOrCreateHole(i, parent);
                view.ResetView();
                PlaceHole(view, hole);
                RefreshHoleState(hole, view);
            }

            for (int i = holes.Count; i < _holePool.Count; i++)
            {
                if (_holePool[i] != null)
                {
                    _holePool[i].gameObject.SetActive(false);
                }
            }
        }

        private void PlaceHole(HoleView view, Hole hole)
        {
            Transform holeTransform = view.transform;
            holeTransform.localPosition = CellToBoard(hole.Cell, HoleY);
            holeTransform.localRotation = Quaternion.identity;
            holeTransform.localScale = Vector3.one * _metrics.CellSize;
        }

        private void RefreshHoleState(Hole hole, HoleView view)
        {
            if (hole == null || view == null)
            {
                return;
            }

            if (_holesReceiving.TryGetValue(hole.Id, out int receiving) && receiving > 0)
            {
                return;
            }

            if (view.IsBusy)
            {
                return;
            }

            if (hole.IsGone)
            {
                view.SetGone(true);
                return;
            }

            view.SetGone(false);
            view.SetColor(ResolvePaletteColor(hole.CurrentColor));
            view.SetUsed(hole.Kind == HoleKind.Permanent && hole.IsUsed);

            int next = HoleQueuePreview.NextColor(hole);
            view.SetQueuePreview(next >= 0, next >= 0 ? ResolvePaletteColor(next) : default, hole.Colors.Count);
        }

        private void RefreshHoleById(int holeId)
        {
            if (_board != null && holeId >= 0 && holeId < _board.Holes.Count)
            {
                RefreshHoleState(_board.Holes[holeId], GetHoleView(holeId));
            }
        }

        private void RefreshAllHoles()
        {
            if (_board == null)
            {
                return;
            }

            IReadOnlyList<Hole> holes = _board.Holes;
            int count = Mathf.Min(holes.Count, _activeHoleCount);
            for (int i = 0; i < count; i++)
            {
                RefreshHoleState(holes[i], _holePool[i]);
            }
        }

        private void BuildGeckos()
        {
            _activeGeckoCount = 0;
            if (geckoTemplate == null)
            {
                return;
            }

            Transform parent = GetContainer();
            IReadOnlyList<Gecko> geckos = _board.Geckos;
            _activeGeckoCount = geckos.Count;

            GeckoSkin skinTemplate = geckoTemplate.Skin;
            for (int i = 0; i < geckos.Count; i++)
            {
                GeckoView view = GetOrCreateGecko(i, parent);
                Gecko gecko = geckos[i];
                if (gecko != null && gecko.Segments.Count > 1 && skinTemplate != null)
                {
                    view.PrewarmExtraSkins(gecko.Segments.Count - 1, skinTemplate);
                }

                view.Init(gecko, _palette, this);
            }

            for (int i = geckos.Count; i < _geckoPool.Count; i++)
            {
                GeckoView view = _geckoPool[i];
                if (view != null)
                {
                    view.KillAllTweens();
                    view.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Chọn tắc kè đang kéo (<c>null</c> để tắt): ô nó đứng giữ màu tắc kè, ô nó rời đi (và cả thân khi thả) tan dần.
        /// </summary>
        public void SetHighlightedGecko(Gecko gecko)
        {
            if (_highlightGecko == gecko)
            {
                return;
            }

            _highlightGecko = gecko;
            RefreshDragTiles(stagger: false);
            RefreshHoleHints();
        }

        // Đang cầm tắc kè: lỗ nhận được màu đầu / đuôi hiện viền dày cùng màu (hoặc viền đỏ cảnh báo nếu khay đang đầy).
        public void RefreshHoleHints()
        {
            if (_board == null)
            {
                return;
            }

            Gecko gecko = _highlightGecko;
            bool active = gecko != null && !gecko.IsGone;
            if (active)
            {
                GeckoView geckoView = GetGeckoView(gecko.Id);
                active = geckoView == null || !geckoView.HidesColor;
            }

            bool trayFull = _board.HasTraySpace != null && !_board.HasTraySpace();

            IReadOnlyList<Hole> holes = _board.Holes;
            int count = Mathf.Min(holes.Count, _activeHoleCount);
            for (int i = 0; i < count; i++)
            {
                Hole hole = holes[i];
                HoleView view = _holePool[i];
                if (view == null)
                {
                    continue;
                }

                bool match = active && !hole.IsGone && !hole.IsUsed && hole.CurrentColor >= 0
                    && (hole.CurrentColor == gecko.HeadColor || hole.CurrentColor == gecko.TailColor);
                view.SetDragHint(match, blocked: trayFull);
            }
        }

        private Color BaseTileColor(Cell cell)
        {
            bool even = ((cell.R + cell.C) & 1) == 0;
            return even ? lightTileColor : lightTileColorAlt;
        }

        // Theme sáng: tắt bệ, bóng; không dùng tường HoleOut thì đặt khung kem 9-slice quanh lưới.
        private void ApplyThemeVisuals()
        {
            if (plinthMeshFilter != null) plinthMeshFilter.gameObject.SetActive(false);
            if (boardShadow != null) boardShadow.gameObject.SetActive(false);

            if (lightFrame == null)
            {
                return;
            }

            Rect gridRect = _metrics.GridRect;
            bool show = !useSlimFrame && gridRect.width > 0f && gridRect.height > 0f;
            lightFrame.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            float pad = lightFramePadding;
            lightFrame.drawMode = SpriteDrawMode.Sliced;
            float k = lightFrameBorderScale;
            lightFrame.size = new Vector2((gridRect.width + (pad * 2f)) / k, (gridRect.height + (pad * 2f)) / k);
            Transform t = lightFrame.transform;
            t.localPosition = new Vector3(gridRect.center.x, FloorPlateTopY - 0.01f, gridRect.center.y);
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            t.localScale = new Vector3(k, k, 1f);
        }

        // Pha màu tắc kè vào sàn; tắc kè ẩn màu dùng xám để không lộ màu thật.
        private Color DragTint(Cell cell)
        {
            GeckoView view = GetGeckoView(_highlightGecko.Id);
            Color tint = view != null && view.HidesColor ? HiddenGeckoTint : ResolvePaletteColor(_highlightGecko.HeadColor);
            return Color.Lerp(BaseTileColor(cell), tint, HighlightTintAmount);
        }

        private void RefreshDragTiles(bool stagger)
        {
            int count = Mathf.Min(_activeTileCells.Count, _tilePool.Count);
            while (_tileLit.Count < count)
            {
                _tileLit.Add(false);
                _tileTrail.Add(0f);
                _tileTrailColor.Add(Color.clear);
                _tileTrailTweens.Add(null);
            }

            if (_trailFrame != Time.frameCount)
            {
                _trailFrame = Time.frameCount;
                _trailChain = 0;
            }

            bool active = _highlightGecko != null && !_highlightGecko.IsGone && _board != null;
            for (int i = 0; i < count; i++)
            {
                if (_tilePool[i] == null)
                {
                    continue;
                }

                Cell cell = _activeTileCells[i];
                if (active && _board.GeckoIdAt(cell) == _highlightGecko.Id)
                {
                    KillTileTrail(i);
                    _tileLit[i] = true;
                    _tileTrailColor[i] = DragTint(cell);
                    ApplyMatteColor(_tilePool[i], _tileTrailColor[i], TileShadowStrength);
                }
                else if (_tileLit[i])
                {
                    _tileLit[i] = false;
                    PlayTileTrail(i, stagger ? _trailChain++ * TrailStaggerSeconds : 0f);
                }
            }
        }

        private void PlayTileTrail(int i, float delay)
        {
            KillTileTrail(i);
            _tileTrail[i] = 1f;
            _tileTrailTweens[i] = DOTween
                .To(() => _tileTrail[i], v =>
                {
                    _tileTrail[i] = v;
                    if (i < _activeTileCells.Count && _tilePool[i] != null)
                    {
                        Cell cell = _activeTileCells[i];
                        ApplyMatteColor(_tilePool[i], Color.Lerp(BaseTileColor(cell), _tileTrailColor[i], v), TileShadowStrength);
                    }
                }, 0f, TrailFadeSeconds)
                .SetEase(Ease.OutSine)
                .SetDelay(delay)
                .SetLink(gameObject)
                .OnKill(() => _tileTrailTweens[i] = null);
        }

        private void KillTileTrail(int i)
        {
            Tween tween = _tileTrailTweens[i];
            _tileTrailTweens[i] = null;
            tween?.Kill();
        }

        private void ResetTileTrails()
        {
            for (int i = 0; i < _tileTrailTweens.Count; i++)
            {
                KillTileTrail(i);
                _tileLit[i] = false;
            }
        }

        private void HandleGeckoAdded(Gecko gecko)
        {
            if (_board == null || gecko == null || geckoTemplate == null)
            {
                return;
            }

            int id = gecko.Id;
            if (id < 0)
            {
                return;
            }

            Transform parent = GetContainer();
            GeckoView view = GetOrCreateGecko(id, parent);
            if (id + 1 > _activeGeckoCount)
            {
                _activeGeckoCount = id + 1;
            }

            view.Init(gecko, _palette, this);
            view.PlaySpawn();
        }

        private void HandleGeckoChanged(Gecko gecko)
        {
            if (_board == null || gecko == null)
            {
                return;
            }

            GeckoView view = GetGeckoView(gecko.Id);
            if (view == null)
            {
                if (!gecko.IsGone && geckoTemplate != null && gecko.Id >= 0)
                {
                    Transform parent = GetContainer();
                    view = GetOrCreateGecko(gecko.Id, parent);
                    if (gecko.Id + 1 > _activeGeckoCount)
                    {
                        _activeGeckoCount = gecko.Id + 1;
                    }

                    view.Init(gecko, _palette, this);
                    view.PlaySpawn();
                }

                return;
            }

            view.NotifyReplaced();
        }

        private void HandleGeckoMoved(Gecko gecko, GeckoEnd end)
        {
            if (gecko != null && gecko == _highlightGecko && !gecko.IsGone)
            {
                RefreshDragTiles(stagger: true);
            }

            if (gecko == null)
            {
                return;
            }

            GeckoView view = GetGeckoView(gecko.Id);
            if (view != null)
            {
                view.PlayStep(end);
            }
        }

        private void HandleGeckoExited(ExitInfo info)
        {
            if (_board == null)
            {
                return;
            }

            Gecko gecko = info.GeckoId >= 0 && info.GeckoId < _board.Geckos.Count
                ? _board.Geckos[info.GeckoId]
                : null;

            GeckoView view = GetGeckoView(info.GeckoId);
            if (view != null)
            {
                // Lỗ giữ hình trong lúc tắc kè chui vào; cập nhật khi hoạt ảnh xong (HandleGeckoExitVisualComplete).
                _holesReceiving.TryGetValue(info.HoleId, out int receiving);
                _holesReceiving[info.HoleId] = receiving + 1;

                // Như Gecko Out: lòng lỗ nở to khi tắc kè bắt đầu chui.
                HoleView holeView = GetHoleView(info.HoleId);
                if (holeView != null)
                {
                    holeView.PlayReceive();
                }

                view.PlayExit(info, _onGeckoExitComplete);
            }
            else
            {
                RefreshHoleById(info.HoleId);
                if (gecko != null)
                {
                    GeckoExitedVisual?.Invoke(gecko, info);
                }
            }
        }

        private void HandleGeckoRemoved(Gecko gecko)
        {
            if (gecko == null)
            {
                return;
            }

            if (_highlightGecko == gecko)
            {
                SetHighlightedGecko(null);
            }

            GeckoView view = GetGeckoView(gecko.Id);
            if (view != null)
            {
                view.PlayRemove();
            }

            // RemoveGecko đã tiêu 1 màu của lỗ: lỗ hết màu thì co lại biến mất, lỗ còn màu thì đổi sang màu kế.
            IReadOnlyList<Hole> holes = _board.Holes;
            int count = Mathf.Min(holes.Count, _activeHoleCount);
            for (int i = 0; i < count; i++)
            {
                if (_holesReceiving.ContainsKey(i))
                {
                    continue;
                }

                HoleView holeView = _holePool[i];
                if (holes[i].IsGone && holeView != null && holeView.gameObject.activeSelf)
                {
                    int holeId = i;
                    holeView.PlayConsume(true, () => RefreshHoleById(holeId));
                }
                else
                {
                    RefreshHoleState(holes[i], holeView);
                }
            }
        }

        private void HandleGeckoExitVisualComplete(Gecko gecko, ExitInfo info)
        {
            bool lastReceiver = true;
            if (_holesReceiving.TryGetValue(info.HoleId, out int receiving))
            {
                if (receiving <= 1)
                {
                    _holesReceiving.Remove(info.HoleId);
                }
                else
                {
                    _holesReceiving[info.HoleId] = receiving - 1;
                    lastReceiver = false;
                }
            }

            // Chui hết: bung hạt màu con ngoài; lỗ dùng 1 lần thì co lại rồi biến mất kèm bụi sao, lỗ còn dùng thì lòng thu về rồi cập nhật trạng thái.
            HoleView holeView = GetHoleView(info.HoleId);
            Hole hole = _board != null && info.HoleId >= 0 && info.HoleId < _board.Holes.Count ? _board.Holes[info.HoleId] : null;
            if (holeView != null && hole != null && lastReceiver)
            {
                int holeId = info.HoleId;
                Color outerColor = ResolvePaletteColor(info.Color);
                holeView.PlayConsume(hole.IsGone, () => RefreshHoleById(holeId), outerColor);
            }
            else
            {
                RefreshHoleById(info.HoleId);
            }

            if (gecko != null)
            {
                GeckoExitedVisual?.Invoke(gecko, info);
            }
        }

        private void HandleTurnAdvanced(int turns)
        {
            RefreshAllHoles();
        }

        private void HandleLayoutChanged()
        {
            StopIntro();
            if (_board == null)
            {
                return;
            }

            RecomputeMetrics();
            UpdateFloorPlate();
            EnsureTileMesh();

            for (int i = 0; i < _activeTileCells.Count; i++)
            {
                if (i < _tilePool.Count && _tilePool[i] != null)
                {
                    PlaceTile(_tilePool[i], _activeTileCells[i]);
                }
            }

            PlaceBlocks();
            BuildWallsOrBorders();
            UpdatePlinthAndShadow();
            ApplyThemeVisuals();

            IReadOnlyList<Hole> holes = _board.Holes;
            int holeCount = Mathf.Min(holes.Count, _activeHoleCount);
            for (int i = 0; i < holeCount; i++)
            {
                if (_holePool[i] != null)
                {
                    PlaceHole(_holePool[i], holes[i]);
                }
            }

            for (int i = 0; i < _activeGeckoCount; i++)
            {
                if (_geckoPool[i] != null)
                {
                    _geckoPool[i].RefreshLayout();
                }
            }
        }

        private Renderer GetOrCreateTile(int index, Transform parent)
        {
            while (_tilePool.Count <= index)
            {
                Renderer tile = Instantiate(tileTemplate, parent);
                tile.gameObject.SetActive(false);
                // Ô sàn phẳng nhìn từ trên xuống: bóng gần như không thấy mà tốn thêm 1 lượt vẽ mỗi ô vào shadow map.
                tile.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _tilePool.Add(tile);
                // Lấy 1 lần lúc tạo pool (như BoardSlimFrame) để gán mesh ô bo tròn theo cỡ ô của màn.
                _tileFilterPool.Add(tile.GetComponent<MeshFilter>());
            }

            MeshFilter filter = _tileFilterPool[index];
            if (filter != null && filter.sharedMesh != _tileMesh)
            {
                filter.sharedMesh = _tileMesh;
            }

            return _tilePool[index];
        }

        private Transform GetOrCreateBorder(int index, Transform parent)
        {
            while (_borderPool.Count <= index)
            {
                Transform border = Instantiate(borderTemplate, parent);
                border.gameObject.SetActive(false);
                _borderPool.Add(border);
            }

            return _borderPool[index];
        }

        private MeshFilter PictureWallSource => pictureWallTemplate != null ? pictureWallTemplate : wallTemplate;

        private MeshFilter GetOrCreateWall(List<MeshFilter> pool, int index, Transform parent, MeshFilter template = null)
        {
            while (pool.Count <= index)
            {
                MeshFilter wall = Instantiate(template != null ? template : wallTemplate, parent);
                wall.gameObject.SetActive(false);
                pool.Add(wall);
            }

            return pool[index];
        }

        private HoleView GetOrCreateHole(int index, Transform parent)
        {
            while (_holePool.Count <= index)
            {
                HoleView hole = Instantiate(holeTemplate, parent);
                hole.gameObject.SetActive(false);
                _holePool.Add(hole);
            }

            return _holePool[index];
        }

        private GeckoView GetOrCreateGecko(int index, Transform parent)
        {
            while (_geckoPool.Count <= index)
            {
                GeckoView gecko = Instantiate(geckoTemplate, parent);
                gecko.gameObject.SetActive(false);
                _geckoPool.Add(gecko);
            }

            return _geckoPool[index];
        }

        /// <summary>
        /// Dựng sẵn pool <see cref="GeckoView"/> phụ (và đủ số đốt thân) ngay lúc <see cref="Init"/> theo số tắc kè lồng nhau của màn,
        /// để trong lúc chơi không gọi <c>Instantiate</c>.
        /// </summary>
        private void PrewarmNestedUnderlays()
        {
            if (geckoTemplate == null || _board == null || !_board.TryGetMechanic(out NestedMechanic nested))
            {
                return;
            }

            int nestedCount = 0;
            int maxSegments = 0;
            int maxExtraSkins = 0;
            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko gecko = geckos[i];
                if (gecko == null || gecko.IsGone || !nested.HasInner(gecko.Id))
                {
                    continue;
                }

                nestedCount++;
                int segs = gecko.Cells.Count - 1;
                if (segs > maxSegments)
                {
                    maxSegments = segs;
                }

                int extraSkins = gecko.Segments.Count - 1;
                if (extraSkins > maxExtraSkins)
                {
                    maxExtraSkins = extraSkins;
                }
            }

            if (nestedCount <= 0)
            {
                return;
            }

            Transform parent = GetContainer();
            while (_nestedUnderlayPool.Count < nestedCount)
            {
                GeckoView underlay = Instantiate(geckoTemplate, parent);
                underlay.gameObject.SetActive(false);
                _nestedUnderlayPool.Add(underlay);
                _idleNestedUnderlays.Push(underlay);
            }

            GeckoSkin skinTemplate = geckoTemplate.Skin;
            if (maxSegments > 0 || (maxExtraSkins > 0 && skinTemplate != null))
            {
                for (int i = 0; i < _nestedUnderlayPool.Count; i++)
                {
                    if (_nestedUnderlayPool[i] != null)
                    {
                        if (maxSegments > 0)
                        {
                            _nestedUnderlayPool[i].PrewarmSegments(maxSegments);
                        }

                        if (maxExtraSkins > 0 && skinTemplate != null)
                        {
                            _nestedUnderlayPool[i].PrewarmExtraSkins(maxExtraSkins, skinTemplate);
                        }
                    }
                }
            }
        }

        private void ReleaseAllNestedUnderlays()
        {
            _activeNestedUnderlays.Clear();
            _idleNestedUnderlays.Clear();

            for (int i = 0; i < _nestedUnderlayPool.Count; i++)
            {
                GeckoView underlay = _nestedUnderlayPool[i];
                if (underlay == null)
                {
                    continue;
                }

                underlay.KillAllTweens();
                underlay.gameObject.SetActive(false);
                _idleNestedUnderlays.Push(underlay);
            }
        }

        private Transform GetContainer()
        {
            return container != null ? container : transform;
        }

        private void DeactivateChildTemplate(Component template)
        {
            if (template != null && template.transform.IsChildOf(transform))
            {
                template.gameObject.SetActive(false);
            }
        }

        private Color ResolvePaletteColor(int paletteIndex)
        {
            if (_palette != null && paletteIndex >= 0 && paletteIndex < _palette.Length)
            {
                return _palette[paletteIndex];
            }

            return Color.white;
        }

        private void ApplyColor(Renderer targetRenderer, Color color, float shadowStrength = 0f)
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
            _propertyBlock.SetFloat(ShadowStrengthId, shadowStrength);
            targetRenderer.SetPropertyBlock(_propertyBlock);
        }

        private static void EnsureProceduralMesh(ref Mesh mesh, MeshFilter targetFilter, string meshName)
        {
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = meshName;
                mesh.MarkDynamic();
            }

            if (targetFilter != null && targetFilter.sharedMesh != mesh)
            {
                targetFilter.sharedMesh = mesh;
            }
        }

        private static void DestroyProceduralMesh(ref Mesh mesh, MeshFilter targetFilter)
        {
            if (mesh == null)
            {
                return;
            }

            if (targetFilter != null && targetFilter.sharedMesh == mesh)
            {
                targetFilter.sharedMesh = null;
            }

            if (Application.isPlaying)
            {
                Destroy(mesh);
            }
            else
            {
                DestroyImmediate(mesh);
            }

            mesh = null;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (container == null)
            {
                container = transform;
            }

            if (floorPlate == null)
            {
                floorPlateRenderer = null;
            }
            else if (floorPlateRenderer == null || !floorPlateRenderer.transform.IsChildOf(floorPlate))
            {
                floorPlateRenderer = floorPlate.GetComponentInChildren<Renderer>(true);
            }

            plinthRenderer = plinthMeshFilter != null ? plinthMeshFilter.GetComponent<Renderer>() : null;
        }
#endif
    }
}
