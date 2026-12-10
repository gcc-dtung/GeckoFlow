using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Foundation;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hàm toán học thuần tính kích thước ô pixel và chuyển đổi tọa độ ô tranh sang thế giới XZ.
    /// Hàng 0 ở trên cùng (+Z), các hàng từ <c>Height</c> là hành lang dưới tranh (GDD 3.2, 4.1).
    /// </summary>
    public static class PictureGeometry
    {
        /// <summary>Chiều cao mặt trên khối pixel trên trục Y theo quy ước góc nhìn chung.</summary>
        public const float PixelHeight = 0.15f;

        /// <summary>Lề mặc định bên trong khung tranh (đơn vị thế giới) để khối pixel không sát mép.</summary>
        public const float DefaultBorder = 0.2f;

        private const float MinInnerExtent = 0.01f;

        /// <summary>
        /// Thông số khớp lưới tranh vào khung <see cref="LayoutMath.LayoutResult.Picture"/> trên mặt phẳng XZ.
        /// </summary>
        public readonly struct FitResult
        {
            /// <summary>Kích thước một ô pixel (đơn vị thế giới).</summary>
            public readonly float PixelSize;

            /// <summary>Tọa độ X mép trái của cột 0.</summary>
            public readonly float OriginX;

            /// <summary>Tọa độ Z mép trên (+Z) của hàng 0.</summary>
            public readonly float OriginZ;

            /// <summary>Tổng bề rộng lưới pixel (đơn vị thế giới).</summary>
            public readonly float GridWidth;

            /// <summary>Tổng chiều cao lưới pixel theo trục Z (đơn vị thế giới).</summary>
            public readonly float GridHeight;

            /// <summary>Tọa độ X tâm lưới tranh.</summary>
            public readonly float CenterX;

            /// <summary>Tọa độ Z tâm lưới tranh.</summary>
            public readonly float CenterZ;

            /// <summary>Số cột của tranh.</summary>
            public readonly int Width;

            /// <summary>Số hàng của tranh (không tính hàng hành lang).</summary>
            public readonly int Height;

            /// <summary>Khoảng cách 2 hàng theo trục Z (= PixelSize × hệ số giãn hàng bù camera nghiêng).</summary>
            public readonly float RowPitch;

            /// <summary>Khởi tạo kết quả khớp lưới tranh.</summary>
            public FitResult(
                float pixelSize,
                float originX,
                float originZ,
                float gridWidth,
                float gridHeight,
                float centerX,
                float centerZ,
                int width,
                int height,
                float rowPitch)
            {
                PixelSize = pixelSize;
                OriginX = originX;
                OriginZ = originZ;
                GridWidth = gridWidth;
                GridHeight = gridHeight;
                CenterX = centerX;
                CenterZ = centerZ;
                Width = width;
                Height = height;
                RowPitch = rowPitch;
            }
        }

        /// <summary>
        /// Tính kích thước ô pixel và căn giữa tranh cùng các hành lang
        /// bên trong hình chữ nhật <paramref name="pictureRect"/> sau khi trừ lề <paramref name="border"/> mỗi phía.
        /// </summary>
        /// <param name="rowStretch">Giãn khoảng cách hàng theo Z để tranh không bẹp dưới camera nghiêng (1 = không giãn).</param>
        /// <param name="centerOffsetZ">Dời cả lưới theo Z (không đổi cỡ ô), để căn phần nhìn thấy của tranh.</param>
        public static FitResult Fit(Rect pictureRect, int width, int height, float border = DefaultBorder, float rowStretch = 1f, float centerOffsetZ = 0f)
        {
            int safeWidth = width > 0 ? width : 1;
            int safeHeight = height > 0 ? height : 1;
            float safeBorder = border > 0f ? border : 0f;

            float innerWidth = Mathf.Max(MinInnerExtent, pictureRect.width - (safeBorder * 2f));
            float innerHeight = Mathf.Max(MinInnerExtent, pictureRect.height - (safeBorder * 2f));

            int corridorColumns = 2 * PictureModel.SideCorridorWidth;
            int corridorRows = PictureModel.BottomCorridorRows - PictureModel.TopCorridorRow;
            float stretch = rowStretch > 0.01f ? rowStretch : 1f;
            float pixelSize = Mathf.Min(innerWidth / (safeWidth + corridorColumns), innerHeight / ((safeHeight + corridorRows) * stretch));
            float rowPitch = pixelSize * stretch;
            float gridWidth = pixelSize * safeWidth;
            float gridHeight = rowPitch * safeHeight;

            float centerX = pictureRect.center.x;
            float centerZ = pictureRect.center.y + centerOffsetZ
                + ((PictureModel.BottomCorridorRows + PictureModel.TopCorridorRow) * rowPitch * 0.5f);
            float originX = centerX - (gridWidth * 0.5f);
            float originZ = centerZ + (gridHeight * 0.5f);

            return new FitResult(
                pixelSize,
                originX,
                originZ,
                gridWidth,
                gridHeight,
                centerX,
                centerZ,
                safeWidth,
                safeHeight,
                rowPitch);
        }

        /// <summary>
        /// Chuyển tọa độ ô (r, c) sang vị trí tâm trên mặt phẳng thế giới XZ ở độ cao <paramref name="y"/>.
        /// Hỗ trợ các hành lang xung quanh tranh.
        /// </summary>
        public static Vector3 CellToWorld(in FitResult fit, int r, int c, float y = PixelHeight)
        {
            float x = fit.OriginX + ((c + 0.5f) * fit.PixelSize);
            float z = fit.OriginZ - ((r + 0.5f) * fit.RowPitch);
            return new Vector3(x, y, z);
        }

        /// <summary>
        /// Chuyển tọa độ thế giới XZ sang tọa độ ô tranh (r, c), nghịch đảo của <see cref="CellToWorld"/>.
        /// Trả về <c>false</c> nếu điểm nằm ngoài biên tranh [0..Height-1, 0..Width-1] hoặc thông số khớp không hợp lệ.
        /// </summary>
        public static bool TryWorldToCell(in FitResult fit, Vector3 world, out int r, out int c)
        {
            if (fit.Width <= 0 || fit.Height <= 0 || fit.PixelSize <= 0f)
            {
                r = 0;
                c = 0;
                return false;
            }

            float localX = world.x - fit.OriginX;
            float localZFromTop = fit.OriginZ - world.z;

            int col = Mathf.FloorToInt(localX / fit.PixelSize);
            int row = Mathf.FloorToInt(localZFromTop / fit.RowPitch);

            if (row < 0 || row >= fit.Height || col < 0 || col >= fit.Width)
            {
                r = 0;
                c = 0;
                return false;
            }

            r = row;
            c = col;
            return true;
        }
    }

    /// <summary>
    /// Hiển thị bức tranh pixel bằng một <see cref="Mesh"/> gộp duy nhất, mặc định ghép ô vuông kín cạnh.
    /// Dùng mesh mẫu <see cref="pixelMesh"/> nếu có, kể cả khi ghép kín các pixel.
    /// lắng nghe <see cref="PictureModel.PixelEaten"/> để thu gọn đỉnh pixel bị ăn và cập nhật buffer một lần mỗi frame ở <see cref="LateUpdate"/>.
    /// Tranh 32×32 ở chế độ ghép kín dùng tối đa 20.480 đỉnh (tự chuyển sang <see cref="IndexFormat.UInt32"/> nếu vượt 65.535 đỉnh),
    /// chấp nhận được vì chỉ build 1 lần khi nạp màn/đổi bố cục và chỉ cập nhật vertex buffer khi có pixel bị ăn.
    /// </summary>
    public partial class PictureView : MonoBehaviour
    {
        private const int FallbackVertsPerPixel = 20;
        private const int FallbackIndicesPerPixel = 30;
        private const int MaxUInt16Vertices = 65535;
        private const float GapFraction = 0.01f;
        private const float SideDarkenFactor = 0.86f;
        // Tông ô tranh: mặt trước = viền × FrontShade; mức vệt sáng sau / viền bên / vạch lóe trước.
        private const float FrontShade = 0.72f;
        private const float BackRim = 0.45f;
        private const float SideShade = 0.55f;
        private const float GlintWidth = 0.68f;
        private const float GlintStrength = 0.85f;
        private const float PixelBottomY = 0.05f;
        private const float FrameThickness = 0.05f;
        private const float FrameCornerRadius = 0.45f;
        private const float SlimFrameCornerRadius = 0.30f;
        private const float SlimBackPlateCornerRadius = 0.26f;
        private const float FrameHeight = 0.22f;
        private const int FrameCornerSegments = 10;
        private const float BackPlateCornerRadius = 0.4f;
        private const float BackPlateHeight = 0.04f;
        private const int BackPlateCornerSegments = FrameCornerSegments;
        private const float BackPlateY = -0.05f;

        private bool _lightTheme;
        private bool _hasPlacedFrame;
        private Rect _lastPictureRect;
        private Rect _themeFrameRect;
        private const float ShadowYOffset = 0.02f;
        private const float HighlightPulseDuration = 0.45f;
        private const float HighlightStrength = 0.65f;
        private const float StandUpLiftFactor = 0.46f;
        private const float StandUpScaleYFactor = 0.28f;
        private const float RippleStepDelay = 0.022f;
        private const float RippleBumpDuration = 0.2f;
        private const float RippleAmplitude = 0.35f;
        private const int RippleRadius = 10;
        private const float EatBurstYOffset = 0.25f;
        private const float EatBurstFallbackSpeed = 1.6f;
        private const float EatBurstUpwardBias = 0.45f;
        private const float ClearConfettiYOffset = 0.45f;
        private const float ClearConfettiFallbackSpeed = 2.6f;
        private const float PixelPopDuration = 0.26f;
        private const float PixelPopGrowPart = 0.35f;
        private const float PixelPopScale = 1.45f;
        private const float PixelPopLift = 0.35f;

        private static readonly Color MissingPaletteColor = Color.magenta;

        [Header("References")]
        [SerializeField] private MeshFilter meshFilter;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private Transform frame;
        [SerializeField] private Mesh pixelMesh;
        [SerializeField] private MeshFilter frameMeshFilter;
        [SerializeField] private MeshFilter backPlateMeshFilter;

        [Header("Layout")]
        [Tooltip("Đặt các pixel sát nhau, không thêm khoảng trống giữa footprint của mesh mẫu.")]
        [SerializeField] private bool seamlessPixels = true;
        [SerializeField] private float innerBorder = PictureGeometry.DefaultBorder;
        [SerializeField] private float frameBorder = 0.15f;
        [Tooltip("Bề sâu khối theo Z so với khoảng cách hàng: < 1 để lộ dải mặt trước giữa 2 hàng.")]
        [SerializeField, Range(0.5f, 1f)] private float cellDepthRatio = 0.87f;

        [Header("Frame")]
        [SerializeField] private bool slimPictureFrame = true;
        [Tooltip("Dựng tường chữ U bao kín 3 cạnh Trái - Trên - Phải áp sát lưới tranh và mở đáy cho rắn bò vào.")]
        [SerializeField] private bool openBottomWall = true;

        [Header("Theme sáng")]
        [Tooltip("Khung kem 9-slice thay cho tường / tấm nền tối khi bật theme sáng (GameplayTheme).")]
        [SerializeField] private SpriteRenderer lightFrame;
        [Tooltip("Lề khung quanh vùng tranh cố định của bố cục, đơn vị màn hình: x = trái / phải, y = trên, z = dưới.")]
        [SerializeField] private Vector3 lightFrameMargin = new Vector3(0.35f, 0.4f, 0.35f);
        [Tooltip("Tỉ lệ phần viền 9-slice (1 = đúng pixel / đơn vị của sprite). Lớn hơn = viền và bo góc dày hơn.")]
        [SerializeField, Min(0.01f)] private float lightFrameBorderScale = 1.3f;

        [Header("Shadow")]
        [Tooltip("Quad nằm ngang trên mặt phẳng XZ hiển thị bóng đổ mềm dưới khung tranh (để trống nếu không dùng).")]
        [SerializeField] private Transform pictureShadow;
        [Tooltip("Tỉ lệ phóng cỡ bóng đổ so với kích thước khung ngoài của tranh.")]
        [SerializeField, Min(0f)] private float shadowScale = 1.18f;
        [Tooltip("Độ lệch bóng đổ về phía dưới màn hình (-Z), tính theo đơn vị thế giới.")]
        [SerializeField] private float shadowOffset = 0.35f;

        [Header("VFX")]
        [Tooltip("ParticleSystem dùng chung (Simulation Space = World, Play On Awake = false) phát chấm màu khi ăn pixel.")]
        [SerializeField] private ParticleSystem eatBurst;
        [Tooltip("Số hạt phát cho mỗi pixel bị ăn.")]
        [SerializeField, Min(1)] private int eatParticlesPerPixel = 4;
        [Tooltip("Giới hạn tổng số hạt ăn pixel phát ra trong cùng một frame.")]
        [SerializeField, Min(1)] private int maxEatParticlesPerFrame = 24;
        [Tooltip("Tùy chọn: ParticleSystem confetti nhẹ trên khung tranh khi ăn sạch tranh (Simulation Space = World, Play On Awake = false).")]
        [SerializeField] private ParticleSystem clearConfetti;
        [Tooltip("Số hạt confetti phát khi tranh sạch hoàn toàn.")]
        [SerializeField, Min(0)] private int clearConfettiCount = 36;

        private PictureModel _picture;
        private Color[] _palette;
        private GameplayLayout _layout;
        private BoardView _wallSource;
        private PictureGeometry.FitResult _fit;

        private Mesh _mesh;
        private Mesh _frameMesh;
        private Mesh _backPlateMesh;
        private readonly List<MeshFilter> _wallPool = new List<MeshFilter>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _baseVertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Color> _baseColors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();
        private readonly List<Cell> _highlightCells = new List<Cell>();
        private readonly List<Cell> _standUpCells = new List<Cell>();
        private int[] _pixelVertexStart = new int[0];
        private int _vertsPerPixel = FallbackVertsPerPixel;
        private int _indicesPerPixel = FallbackIndicesPerPixel;
        private bool _verticesDirty;
        private bool _colorsDirty;
        private int _highlightColorIndex = -1;
        private float _highlightBlend;
        private Tween _highlightTween;
        private int _standUpColorIndex = -1;
        private float _standUpAmount;
        private Tween _standUpTween;
        private int[] _colorCounts = new int[0];
        private readonly List<PixelPop> _pops = new List<PixelPop>();
        /// <summary>Pixel đang bị rắn hút về miệng: chỉ số pixel → frame được kéo gần nhất.</summary>
        private readonly Dictionary<int, int> _pulls = new Dictionary<int, int>();
        private readonly List<int> _pullsStale = new List<int>();

        private struct PixelPop
        {
            public int VertStart;
            public Vector3 Center;
            public Vector3 World;
            public Color Color;
            public float Start;
        }

        /// <summary>Bật thì pixel bị ăn phồng lên rồi thu nhỏ biến mất (booster Xóa màu) thay vì biến mất ngay.</summary>
        public bool PopOnEat { get; set; }
        private readonly float[] _rippleAppliedRingLift = new float[RippleRadius + 1];
        private readonly float[] _rippleNextRingLift = new float[RippleRadius + 1];
        private Cell _rippleOrigin;
        private float _rippleElapsed;
        private bool _rippleActive;
        private bool _rippleRestoreOnKill;
        private Tween _rippleTween;
        private int _eatBurstFrame = -1;
        private int _eatBurstEmittedThisFrame;
        private bool _clearConfettiPlayed;

        // Cache dữ liệu mesh mẫu để tránh cấp phát mảng lại mỗi lần RebuildMesh.
        private Mesh _cachedTemplateMesh;
        private Vector3[] _templateVertices;
        private Vector3[] _templateNormals;
        private Vector2[] _templateUvs;
        private int[] _templateTriangles;
        // Tỉ lệ pha màu mặt trên (1) → màu cạnh (0) theo pháp tuyến, chuyển mượt qua phần bo cạnh.
        // Tô 4 tông theo vị trí trên khối (mặt trên / vệt sáng mép sau / viền 2 bên / mặt trước), không phụ thuộc đèn.
        private float[] _templateBack;
        private float[] _templateSide;
        private float[] _templateGlint;
        private float[] _templateWall;
        private float[] _templateWallHeight;
        private bool[] _templateFrontWall;
        private float _templateHeight = 1f;

        /// <summary>Kích thước một ô pixel hiện tại (đơn vị thế giới).</summary>
        public float PixelSize => _fit.PixelSize;

        /// <summary>Thông số khớp hình học hiện tại của tranh.</summary>
        public PictureGeometry.FitResult CurrentFit => _fit;

        /// <summary>cot(góc nghiêng camera): 1 đơn vị cao hơn mặt bàn hiện lệch lên màn hình bằng chừng này đơn vị Z.</summary>
        public float TiltCot
        {
            get
            {
                float rad = (_layout != null ? _layout.CameraPitch : 90f) * Mathf.Deg2Rad;
                return Mathf.Sin(rad) > 0.01f ? Mathf.Cos(rad) / Mathf.Sin(rad) : 0f;
            }
        }
        public float SurfaceY => PixelBottomY + (pixelMesh != null
            ? _fit.PixelSize * (seamlessPixels ? 1f : 1f - GapFraction) * _templateHeight
            : PictureGeometry.PixelHeight);

        /// <summary>
        /// Gắn model tranh, bảng màu và bố cục màn hình; dựng mesh gộp ban đầu và đăng ký sự kiện.
        /// </summary>
        public void Init(PictureModel picture, Color[] palette, GameplayLayout layout, BoardView wallSource = null)
        {
            StopIntro();
            StopWinReveal();
            _revealing = false;
            ClearHighlightState(restoreMeshColors: false);
            ClearRippleState(restoreVertices: false);
            ClearStandUpState(restoreVertices: false);
            Unsubscribe();

            _picture = picture;
            _palette = palette;
            _layout = layout;
            _wallSource = wallSource;
            _verticesDirty = false;
            _colorsDirty = false;
            _eatBurstFrame = -1;
            _eatBurstEmittedThisFrame = 0;
            _clearConfettiPlayed = false;
            ClearParticles();

            if (_picture == null || _layout == null)
            {
                ResetColorCounts();
                HideWalls();
                HideShadow();
                ClearMesh();
                return;
            }

            InitColorCounts();
            CaptureOriginalColors();

            _picture.PixelEaten += OnPixelEaten;
            _layout.Changed += OnLayoutChanged;

            RebuildMesh();
        }

        /// <summary>
        /// Làm sáng / nhấp nháy các pixel đang lộ của màu <paramref name="colorIndex"/> bằng DOTween (không cấp phát mỗi frame).
        /// Truyền <paramref name="on"/> = <c>false</c> để tắt và trả về đúng màu gốc.
        /// </summary>
        public void SetHighlight(int colorIndex, bool on)
        {
            if (!on || _picture == null || _mesh == null || colorIndex < 0)
            {
                ClearHighlightState(restoreMeshColors: true);
                return;
            }

            if (_highlightColorIndex >= 0 && _highlightColorIndex != colorIndex)
            {
                RestoreHighlightedColors();
            }

            _highlightColorIndex = colorIndex;
            _picture.GetExposed(_highlightColorIndex, _highlightCells);
            StartHighlightPulse();
        }

        /// <summary>
        /// Khi người chơi giữ vào một con rắn màu <paramref name="colorIndex"/>: toàn bộ các khối pixel cùng màu trên tranh
        /// sẽ bật đứng dậy nhô cao (kèm nảy nhẹ OutBack); truyền <c>-1</c> khi thả tay để ngồi xuống lại.
        /// </summary>
        public void SetStandUpColor(int colorIndex)
        {
            if (_picture == null || _mesh == null || colorIndex < 0)
            {
                if (_standUpColorIndex < 0)
                {
                    return;
                }

                KillStandUpTween();
                if (!Application.isPlaying || !gameObject.activeInHierarchy)
                {
                    ClearStandUpState(restoreVertices: true);
                    return;
                }

                Tween down = null;
                down = DOTween.To(() => _standUpAmount, ApplyStandUp, 0f, 0.14f)
                    .SetEase(Ease.OutQuad)
                    .SetLink(gameObject)
                    .OnComplete(() =>
                    {
                        RestoreStandUpVertices();
                        _standUpColorIndex = -1;
                        _standUpAmount = 0f;
                        _standUpCells.Clear();
                    })
                    .OnKill(() =>
                    {
                        if (_standUpTween == down)
                        {
                            _standUpTween = null;
                        }
                    });
                _standUpTween = down;
                return;
            }

            if (_standUpColorIndex == colorIndex && _standUpAmount > 0.01f)
            {
                return;
            }

            KillStandUpTween();
            if (_standUpColorIndex >= 0 && _standUpColorIndex != colorIndex)
            {
                RestoreStandUpVertices();
            }

            _standUpColorIndex = colorIndex;
            CollectColorCells(_standUpColorIndex, _standUpCells);
            if (_standUpCells.Count == 0)
            {
                return;
            }

            if (!Application.isPlaying || !gameObject.activeInHierarchy)
            {
                ApplyStandUp(1f);
                return;
            }

            _standUpAmount = 0f;
            Tween up = null;
            up = DOTween.To(() => _standUpAmount, ApplyStandUp, 1f, 0.18f)
                .SetEase(Ease.OutBack)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_standUpTween == up)
                    {
                        _standUpTween = null;
                    }
                });
            _standUpTween = up;
        }

        private void CollectColorCells(int colorIndex, List<Cell> target)
        {
            target.Clear();
            if (_picture == null || colorIndex < 0)
            {
                return;
            }

            int h = _picture.Height;
            int w = _picture.Width;
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    if (_picture.ColorAt(r, c) == colorIndex)
                    {
                        target.Add(new Cell(r, c));
                    }
                }
            }
        }

        private void ApplyStandUp(float amount)
        {
            _standUpAmount = amount;
            if (_picture == null || _standUpCells.Count == 0 || _baseVertices.Count != _vertices.Count)
            {
                return;
            }

            float liftY = amount * (_fit.PixelSize * StandUpLiftFactor);
            float scaleY = 1f + (amount * StandUpScaleYFactor);
            int width = _picture.Width;

            for (int cIdx = 0; cIdx < _standUpCells.Count; cIdx++)
            {
                Cell cell = _standUpCells[cIdx];
                int idx = (cell.R * width) + cell.C;
                if (idx < 0 || idx >= _pixelVertexStart.Length)
                {
                    continue;
                }

                int vertStart = _pixelVertexStart[idx];
                if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                {
                    continue;
                }

                float rippleLiftY = GetActiveRippleLift(cell.R, cell.C);
                WritePixelVertices(vertStart, true, scaleY, liftY, rippleLiftY);
            }

            _verticesDirty = true;
        }

        private void RestoreStandUpVertices()
        {
            if (_picture == null || _standUpCells.Count == 0 || _baseVertices.Count != _vertices.Count)
            {
                return;
            }

            int width = _picture.Width;
            for (int cIdx = 0; cIdx < _standUpCells.Count; cIdx++)
            {
                Cell cell = _standUpCells[cIdx];
                int idx = (cell.R * width) + cell.C;
                if (idx < 0 || idx >= _pixelVertexStart.Length)
                {
                    continue;
                }

                int vertStart = _pixelVertexStart[idx];
                if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                {
                    continue;
                }

                float rippleLiftY = GetActiveRippleLift(cell.R, cell.C);
                WritePixelVertices(vertStart, false, 1f, 0f, rippleLiftY);
            }

            _verticesDirty = true;
        }

        private void ClearStandUpState(bool restoreVertices)
        {
            KillStandUpTween();
            if (restoreVertices && _standUpColorIndex >= 0)
            {
                RestoreStandUpVertices();
            }

            _standUpColorIndex = -1;
            _standUpAmount = 0f;
            _standUpCells.Clear();
        }

        private void KillStandUpTween()
        {
            _standUpTween?.Kill();
            _standUpTween = null;
        }

        /// <summary>
        /// Đếm số pixel còn lại theo từng chỉ số màu trên tranh lúc khởi tạo (tái dùng mảng <see cref="_colorCounts"/>).
        /// </summary>
        private void InitColorCounts()
        {
            if (_picture == null)
            {
                ResetColorCounts();
                return;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            int maxColor = (_palette != null ? _palette.Length : 0) - 1;
            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    int colorIndex = _picture.ColorAt(r, c);
                    if (colorIndex > maxColor)
                    {
                        maxColor = colorIndex;
                    }
                }
            }

            int required = maxColor + 1;
            if (required <= 0)
            {
                ResetColorCounts();
                return;
            }

            if (_colorCounts.Length < required)
            {
                _colorCounts = new int[required];
            }

            ResetColorCounts();

            for (int r = 0; r < height; r++)
            {
                for (int c = 0; c < width; c++)
                {
                    int colorIndex = _picture.ColorAt(r, c);
                    if (colorIndex >= 0)
                    {
                        _colorCounts[colorIndex]++;
                    }
                }
            }
        }

        private void ResetColorCounts()
        {
            for (int i = 0; i < _colorCounts.Length; i++)
            {
                _colorCounts[i] = 0;
            }
        }

        /// <summary>
        /// Phát gợn sóng lan ra từ ô <paramref name="origin"/> khi một màu vừa bị ăn sạch nhưng tranh vẫn còn pixel.
        /// Nếu đang có gợn sóng cũ thì hủy (trả đỉnh về đúng vị trí không gợn sóng) trước khi phát mới.
        /// </summary>
        private void PlayRipple(Cell origin)
        {
            ClearRippleState(restoreVertices: true);

            if (_picture == null || _mesh == null || _picture.PixelsLeft <= 0)
            {
                return;
            }

            if (!Application.isPlaying || !gameObject.activeInHierarchy)
            {
                return;
            }

            _rippleOrigin = origin;
            _rippleElapsed = 0f;
            _rippleActive = true;
            _rippleRestoreOnKill = true;
            ResetRippleAppliedLifts();

            float totalDuration = (RippleRadius * RippleStepDelay) + RippleBumpDuration;
            Tween ripple = null;
            ripple = DOVirtual.Float(0f, totalDuration, totalDuration, ApplyRipple)
                .SetEase(Ease.Linear)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_rippleTween == ripple)
                    {
                        _rippleTween = null;
                        if (_rippleRestoreOnKill)
                        {
                            RestoreRippleVertices();
                        }
                        else
                        {
                            ResetRippleTracking();
                        }
                    }
                });
            _rippleTween = ripple;
        }

        private void ApplyRipple(float elapsed)
        {
            _rippleElapsed = elapsed;
            if (!_rippleActive || _picture == null || _baseVertices.Count != _vertices.Count)
            {
                return;
            }

            float maxLift = _fit.PixelSize * RippleAmplitude;
            bool anyRingDirty = false;
            for (int d = 1; d <= RippleRadius; d++)
            {
                float lift = FeelCurves.RippleHeight(
                    d,
                    RippleRadius,
                    elapsed,
                    RippleStepDelay,
                    RippleBumpDuration,
                    maxLift);
                _rippleNextRingLift[d] = lift;
                if (lift != 0f || _rippleAppliedRingLift[d] != 0f)
                {
                    anyRingDirty = true;
                }
            }

            if (!anyRingDirty)
            {
                return;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            int originR = _rippleOrigin.R;
            int originC = _rippleOrigin.C;
            int minR = Mathf.Max(0, originR - RippleRadius);
            int maxR = Mathf.Min(height - 1, originR + RippleRadius);
            int minC = Mathf.Max(0, originC - RippleRadius);
            int maxC = Mathf.Min(width - 1, originC + RippleRadius);

            bool hasStandUp = _standUpColorIndex >= 0 && _standUpAmount != 0f;
            float standUpLiftY = hasStandUp ? _standUpAmount * (_fit.PixelSize * StandUpLiftFactor) : 0f;
            float standUpScaleY = hasStandUp ? 1f + (_standUpAmount * StandUpScaleYFactor) : 1f;

            for (int r = minR; r <= maxR; r++)
            {
                int dr = r - originR;
                if (dr < 0)
                {
                    dr = -dr;
                }

                int rowOffset = r * width;
                for (int c = minC; c <= maxC; c++)
                {
                    int dc = c - originC;
                    if (dc < 0)
                    {
                        dc = -dc;
                    }

                    int d = dr > dc ? dr : dc;
                    if (d < 1 || d > RippleRadius)
                    {
                        continue;
                    }

                    float lift = _rippleNextRingLift[d];
                    if (lift == 0f && _rippleAppliedRingLift[d] == 0f)
                    {
                        continue;
                    }

                    int idx = rowOffset + c;
                    if (idx < 0 || idx >= _pixelVertexStart.Length)
                    {
                        continue;
                    }

                    int vertStart = _pixelVertexStart[idx];
                    if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                    {
                        continue;
                    }

                    bool standUp = hasStandUp && _picture.ColorAt(r, c) == _standUpColorIndex;
                    WritePixelVertices(vertStart, standUp, standUpScaleY, standUpLiftY, lift);
                }
            }

            for (int d = 1; d <= RippleRadius; d++)
            {
                _rippleAppliedRingLift[d] = _rippleNextRingLift[d];
            }

            _verticesDirty = true;
        }

        private void RestoreRippleVertices()
        {
            bool anyApplied = false;
            for (int d = 1; d <= RippleRadius; d++)
            {
                if (_rippleAppliedRingLift[d] != 0f)
                {
                    anyApplied = true;
                    break;
                }
            }

            _rippleActive = false;
            _rippleElapsed = 0f;

            if (!anyApplied || _picture == null || _baseVertices.Count != _vertices.Count)
            {
                ResetRippleAppliedLifts();
                return;
            }

            int width = _picture.Width;
            int height = _picture.Height;
            int originR = _rippleOrigin.R;
            int originC = _rippleOrigin.C;
            int minR = Mathf.Max(0, originR - RippleRadius);
            int maxR = Mathf.Min(height - 1, originR + RippleRadius);
            int minC = Mathf.Max(0, originC - RippleRadius);
            int maxC = Mathf.Min(width - 1, originC + RippleRadius);

            bool hasStandUp = _standUpColorIndex >= 0 && _standUpAmount != 0f;
            float standUpLiftY = hasStandUp ? _standUpAmount * (_fit.PixelSize * StandUpLiftFactor) : 0f;
            float standUpScaleY = hasStandUp ? 1f + (_standUpAmount * StandUpScaleYFactor) : 1f;

            for (int r = minR; r <= maxR; r++)
            {
                int dr = r - originR;
                if (dr < 0)
                {
                    dr = -dr;
                }

                int rowOffset = r * width;
                for (int c = minC; c <= maxC; c++)
                {
                    int dc = c - originC;
                    if (dc < 0)
                    {
                        dc = -dc;
                    }

                    int d = dr > dc ? dr : dc;
                    if (d < 1 || d > RippleRadius || _rippleAppliedRingLift[d] == 0f)
                    {
                        continue;
                    }

                    int idx = rowOffset + c;
                    if (idx < 0 || idx >= _pixelVertexStart.Length)
                    {
                        continue;
                    }

                    int vertStart = _pixelVertexStart[idx];
                    if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
                    {
                        continue;
                    }

                    bool standUp = hasStandUp && _picture.ColorAt(r, c) == _standUpColorIndex;
                    WritePixelVertices(vertStart, standUp, standUpScaleY, standUpLiftY, 0f);
                }
            }

            ResetRippleAppliedLifts();
            _verticesDirty = true;
        }

        private void ClearRippleState(bool restoreVertices)
        {
            _rippleRestoreOnKill = restoreVertices;
            KillRippleTween();
            if (restoreVertices)
            {
                RestoreRippleVertices();
            }
            else
            {
                ResetRippleTracking();
            }
        }

        private void KillRippleTween()
        {
            Tween active = _rippleTween;
            _rippleTween = null;
            active?.Kill();
        }

        private void ResetRippleTracking()
        {
            _rippleActive = false;
            _rippleElapsed = 0f;
            ResetRippleAppliedLifts();
        }

        private void ResetRippleAppliedLifts()
        {
            for (int d = 0; d <= RippleRadius; d++)
            {
                _rippleAppliedRingLift[d] = 0f;
                _rippleNextRingLift[d] = 0f;
            }
        }

        private float GetActiveRippleLift(int r, int c)
        {
            if (!_rippleActive)
            {
                return 0f;
            }

            int dr = r - _rippleOrigin.R;
            if (dr < 0)
            {
                dr = -dr;
            }

            int dc = c - _rippleOrigin.C;
            if (dc < 0)
            {
                dc = -dc;
            }

            int d = dr > dc ? dr : dc;
            if (d < 1 || d > RippleRadius)
            {
                return 0f;
            }

            return _rippleAppliedRingLift[d];
        }

        /// <summary>
        /// Ghi vị trí đỉnh của một pixel từ <see cref="_baseVertices"/> với hai lớp cộng chồng độc lập:
        /// đứng dậy (scale + nâng theo Y) và độ cao gợn sóng cộng thêm.
        /// </summary>
        private void WritePixelVertices(
            int vertStart,
            bool standUp,
            float standUpScaleY,
            float standUpLiftY,
            float rippleLiftY)
        {
            if (standUp)
            {
                for (int i = 0; i < _vertsPerPixel; i++)
                {
                    Vector3 bv = _baseVertices[vertStart + i];
                    float localY = bv.y - PixelBottomY;
                    _vertices[vertStart + i] = new Vector3(
                        bv.x,
                        PixelBottomY + (localY * standUpScaleY) + standUpLiftY + rippleLiftY,
                        bv.z);
                }
            }
            else if (rippleLiftY != 0f)
            {
                for (int i = 0; i < _vertsPerPixel; i++)
                {
                    Vector3 bv = _baseVertices[vertStart + i];
                    _vertices[vertStart + i] = new Vector3(bv.x, bv.y + rippleLiftY, bv.z);
                }
            }
            else
            {
                for (int i = 0; i < _vertsPerPixel; i++)
                {
                    _vertices[vertStart + i] = _baseVertices[vertStart + i];
                }
            }
        }

        private void CopyBaseVertices()
        {
            _baseVertices.Clear();
            int count = _vertices.Count;
            if (_baseVertices.Capacity < count)
            {
                _baseVertices.Capacity = count;
            }

            for (int i = 0; i < count; i++)
            {
                _baseVertices.Add(_vertices[i]);
            }
        }

        /// <summary>
        /// Chuyển tọa độ ô (r, c) sang tọa độ thế giới 3D ở độ cao mặt pixel.
        /// Hoạt động cho <c>r</c> trong <c>0..Height</c> (với <c>r == Height</c> là hàng hành lang dưới tranh).
        /// </summary>
        public Vector3 CellToWorld(int r, int c)
        {
            return PictureGeometry.CellToWorld(_fit, r, c, SurfaceY);
        }

        private void CollapsePixel(int vertStart, Vector3 collapsedPos)
        {
            for (int i = 0; i < _vertsPerPixel; i++)
            {
                _vertices[vertStart + i] = collapsedPos;
                if (vertStart + i < _baseVertices.Count)
                {
                    _baseVertices[vertStart + i] = collapsedPos;
                }
            }
        }

        /// <summary>
        /// Thu nhỏ khối pixel sắp bị ăn và kéo về miệng rắn theo <paramref name="t"/> (0 → 1 = tiến độ bước bò vào ô).
        /// Gọi mỗi frame; frame sau không gọi nữa mà pixel chưa bị ăn thì khối trả về chỗ cũ.
        /// </summary>
        public void PullPixelToMouth(Cell cell, Vector3 mouthWorld, float t)
        {
            if (_picture == null || _mesh == null)
            {
                return;
            }

            int idx = (cell.R * _picture.Width) + cell.C;
            if (idx < 0 || idx >= _pixelVertexStart.Length)
            {
                return;
            }

            int vertStart = _pixelVertexStart[idx];
            if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
            {
                return;
            }

            Vector3 world = CellToWorld(cell.R, cell.C);
            Vector3 center = new Vector3(world.x - _fit.CenterX, (PixelBottomY + SurfaceY) * 0.5f, world.z - _fit.CenterZ);
            Vector3 mouth = new Vector3(mouthWorld.x - _fit.CenterX, mouthWorld.y, mouthWorld.z - _fit.CenterZ);
            // InQuad: khối co dần rồi bị hút nhanh khi miệng tới sát.
            float k = Mathf.Clamp01(t);
            k *= k;
            Vector3 pos = Vector3.LerpUnclamped(center, mouth, k);
            float scale = 1f - k;
            for (int i = 0; i < _vertsPerPixel; i++)
            {
                _vertices[vertStart + i] = pos + ((_baseVertices[vertStart + i] - center) * scale);
            }

            _pulls[idx] = Time.frameCount;
            _verticesDirty = true;
        }

        private void ReleaseStalePulls()
        {
            if (_pulls.Count == 0)
            {
                return;
            }

            int lastFrame = Time.frameCount - 1;
            _pullsStale.Clear();
            foreach (KeyValuePair<int, int> pull in _pulls)
            {
                if (pull.Value < lastFrame || _pixelVertexStart[pull.Key] < 0)
                {
                    _pullsStale.Add(pull.Key);
                }
            }

            for (int p = 0; p < _pullsStale.Count; p++)
            {
                int idx = _pullsStale[p];
                _pulls.Remove(idx);
                int vertStart = _pixelVertexStart[idx];
                if (vertStart < 0)
                {
                    continue;
                }

                // Bước bò bị hủy (không ăn): trả khối về chỗ cũ.
                for (int i = 0; i < _vertsPerPixel; i++)
                {
                    _vertices[vertStart + i] = _baseVertices[vertStart + i];
                }

                _verticesDirty = true;
            }
        }

        private void Update()
        {
            ReleaseStalePulls();
            if (_pops.Count == 0)
            {
                return;
            }

            float now = Time.time;
            for (int p = _pops.Count - 1; p >= 0; p--)
            {
                PixelPop pop = _pops[p];
                float t = (now - pop.Start) / PixelPopDuration;
                if (t >= 1f)
                {
                    CollapsePixel(pop.VertStart, pop.Center);
                    EmitEatBurst(pop.World, pop.Color);
                    _pops[p] = _pops[_pops.Count - 1];
                    _pops.RemoveAt(_pops.Count - 1);
                    continue;
                }

                // Phồng nhanh (OutQuad) rồi thu về 0 (InBack nhẹ), nảy lên theo Y.
                float scale;
                float lift;
                if (t < PixelPopGrowPart)
                {
                    float k = t / PixelPopGrowPart;
                    k = 1f - ((1f - k) * (1f - k));
                    scale = Mathf.LerpUnclamped(1f, PixelPopScale, k);
                    lift = PixelPopLift * k;
                }
                else
                {
                    float k = (t - PixelPopGrowPart) / (1f - PixelPopGrowPart);
                    float back = k * k * ((2.2f * k) - 1.2f);
                    scale = Mathf.Max(0f, Mathf.LerpUnclamped(PixelPopScale, 0f, back));
                    lift = PixelPopLift * (1f - (k * 0.5f));
                }

                Vector3 offset = new Vector3(0f, lift, 0f);
                for (int i = 0; i < _vertsPerPixel; i++)
                {
                    Vector3 bv = _baseVertices[pop.VertStart + i];
                    _vertices[pop.VertStart + i] = pop.Center + ((bv - pop.Center) * scale) + offset;
                }
            }

            _verticesDirty = true;
        }

        /// <summary>Kết thúc ngay mọi pixel đang pop (thu gọn đỉnh, không phát bụi).</summary>
        private void FinishPops()
        {
            for (int p = 0; p < _pops.Count; p++)
            {
                if (_pops[p].VertStart + _vertsPerPixel <= _vertices.Count)
                {
                    CollapsePixel(_pops[p].VertStart, _pops[p].Center);
                }
            }

            if (_pops.Count > 0)
            {
                _pops.Clear();
                _verticesDirty = true;
            }
        }

        private void LateUpdate()
        {
            if (_mesh == null)
            {
                return;
            }

            if (_verticesDirty)
            {
                _verticesDirty = false;
                _mesh.SetVertices(_vertices);
            }

            if (_colorsDirty)
            {
                _colorsDirty = false;
                _mesh.SetColors(_colors);
            }
        }

        private void OnDisable()
        {
            StopIntro();
            StopWinReveal();
            FinishPops();
            ClearHighlightState(restoreMeshColors: true);
            ClearRippleState(restoreVertices: true);
            ClearStandUpState(restoreVertices: true);
        }

        private void OnDestroy()
        {
            StopIntro();
            StopWinReveal();
            ClearHighlightState(restoreMeshColors: false);
            ClearRippleState(restoreVertices: false);
            ClearStandUpState(restoreVertices: false);
            Unsubscribe();
            DestroyMesh();
        }

        private void OnLayoutChanged()
        {
            StopIntro();
            StopWinReveal();
            if (_picture == null || _layout == null)
            {
                return;
            }

            RebuildMesh();
        }

        private void OnPixelEaten(Cell cell, int colorIndex)
        {
            if (_picture == null || _mesh == null)
            {
                return;
            }

            int idx = (cell.R * _picture.Width) + cell.C;
            if (idx < 0 || idx >= _pixelVertexStart.Length)
            {
                return;
            }

            int vertStart = _pixelVertexStart[idx];
            if (vertStart < 0 || vertStart + _vertsPerPixel > _vertices.Count)
            {
                return;
            }

            _pixelVertexStart[idx] = -1;

            Vector3 worldCenter = CellToWorld(cell.R, cell.C);
            Vector3 collapsedPos = new Vector3(
                worldCenter.x - _fit.CenterX,
                (PixelBottomY + SurfaceY) * 0.5f,
                worldCenter.z - _fit.CenterZ);

            if (PopOnEat)
            {
                // Giữ đỉnh gốc trong _baseVertices tới khi pop xong; _pixelVertexStart = -1 nên các lớp khác bỏ qua pixel này.
                _pops.Add(new PixelPop
                {
                    VertStart = vertStart,
                    Center = collapsedPos,
                    World = worldCenter,
                    Color = ResolvePaletteColor(colorIndex),
                    Start = Time.time,
                });
            }
            else
            {
                CollapsePixel(vertStart, collapsedPos);
                EmitEatBurst(worldCenter, ResolvePaletteColor(colorIndex));
            }

            _verticesDirty = true;

            bool colorCleared = false;
            if (colorIndex >= 0 && colorIndex < _colorCounts.Length && _colorCounts[colorIndex] > 0)
            {
                _colorCounts[colorIndex]--;
                colorCleared = _colorCounts[colorIndex] == 0;
            }

            if (_picture.PixelsLeft == 0)
            {
                ClearRippleState(restoreVertices: false);
                if (!_clearConfettiPlayed)
                {
                    _clearConfettiPlayed = true;
                    PlayClearConfetti();
                }
            }
            else if (colorCleared)
            {
                PlayRipple(cell);
            }

            if (_highlightColorIndex >= 0)
            {
                RestoreHighlightedColors();
                _picture.GetExposed(_highlightColorIndex, _highlightCells);
                ApplyHighlightBlend(_highlightBlend);
            }
        }

        private void RebuildMesh()
        {
            _pops.Clear();
            _pulls.Clear();
            Rect pictureRect = _layout.Current.Picture;
            int width = _picture.Width;
            int height = _picture.Height;

            _fit = PictureGeometry.Fit(pictureRect, width, height, innerBorder, _layout.PictureRowStretch);
            bool useTemplate = ResolveTemplate();
            // Tâm phần nhìn thấy của tranh (lưới + đỉnh khối nhô lên màn hình do camera nghiêng) trùng tâm khung kem.
            float visibleCenterZ = _fit.OriginZ - (_fit.GridHeight * 0.5f) + (SurfaceY * TiltCot * 0.5f);
            float offsetZ = LightFrameCenterZ(pictureRect) - visibleCenterZ;
            _fit = PictureGeometry.Fit(pictureRect, width, height, innerBorder, _layout.PictureRowStretch, offsetZ);

            if (meshFilter != null)
            {
                Transform meshTransform = meshFilter.transform;
                meshTransform.position = new Vector3(_fit.CenterX, 0f, _fit.CenterZ);
                meshTransform.rotation = Quaternion.identity;
                meshTransform.localScale = Vector3.one;
            }

            PlaceFrame(pictureRect);
            _vertsPerPixel = useTemplate ? _templateVertices.Length : FallbackVertsPerPixel;
            _indicesPerPixel = useTemplate ? _templateTriangles.Length : FallbackIndicesPerPixel;

            int cellCount = width * height;
            if (_pixelVertexStart.Length != cellCount)
            {
                _pixelVertexStart = new int[cellCount];
            }

            for (int i = 0; i < cellCount; i++)
            {
                _pixelVertexStart[i] = -1;
            }

            int nonEmptyCount = MeshPixelCount;
            int requiredVerts = nonEmptyCount * _vertsPerPixel;
            int requiredIndices = nonEmptyCount * _indicesPerPixel;

            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();

            if (_vertices.Capacity < requiredVerts)
            {
                _vertices.Capacity = requiredVerts;
                _normals.Capacity = requiredVerts;
                _uvs.Capacity = requiredVerts;
                _colors.Capacity = requiredVerts;
            }

            if (_triangles.Capacity < requiredIndices)
            {
                _triangles.Capacity = requiredIndices;
            }

            float pixelSpan = _fit.PixelSize * (seamlessPixels ? 1f : 1f - GapFraction);
            float half = pixelSpan * 0.5f;
            float bottomY = PixelBottomY;
            float topY = PictureGeometry.PixelHeight;
            float blockHeight = useTemplate ? pixelSpan * _templateHeight : PictureGeometry.PixelHeight;
            float templateScaleY = pixelSpan;
            topY = bottomY + blockHeight;
            bool isLinear = QualitySettings.activeColorSpace == ColorSpace.Linear;

            for (int r = 0; r < height; r++)
            {
                int rowOffset = r * width;
                for (int c = 0; c < width; c++)
                {
                    int colorIndex = MeshColorAt(r, c);
                    if (colorIndex == PictureModel.Empty)
                    {
                        continue;
                    }

                    int vertStart = _vertices.Count;
                    _pixelVertexStart[rowOffset + c] = vertStart;

                    Vector3 worldCenter = PictureGeometry.CellToWorld(_fit, r, c, topY);
                    float cx = worldCenter.x - _fit.CenterX;
                    float cz = worldCenter.z - _fit.CenterZ;

                    Color baseColor = ResolvePaletteColor(colorIndex);
                    Color topSource = baseColor;
                    Color highlightSource = baseColor;
                    Color sideSource = new Color(
                        baseColor.r * SideDarkenFactor,
                        baseColor.g * SideDarkenFactor,
                        baseColor.b * SideDarkenFactor,
                        1f);

                    // Màu thuộc bảng: 3 tông của game gốc (mặt trên / vạch sáng / viền tối) thay cho tự làm tối cạnh.
                    if (ColorBlastPalette.TryGetBlockTones(baseColor, out ColorBlastPalette.Entry tones))
                    {
                        topSource = tones.Top;
                        highlightSource = tones.Highlight;
                        sideSource = tones.Edge;
                    }

                    Color topColor = isLinear ? topSource.linear : topSource;
                    Color sideColor = isLinear ? sideSource.linear : sideSource;
                    Color highlightColor = isLinear ? highlightSource.linear : highlightSource;

                    if (useTemplate)
                    {
                        AppendPixelTemplate(cx, cz, pixelSpan, _fit.RowPitch * cellDepthRatio, templateScaleY, bottomY, topColor, sideColor, highlightColor);
                    }
                    else
                    {
                        AppendPixelBox(cx, cz, half, bottomY, topY, topColor, sideColor);
                    }

                }
            }

            EnsureMesh();
            _mesh.Clear();
            _mesh.indexFormat = _vertices.Count > MaxUInt16Vertices
                ? IndexFormat.UInt32
                : IndexFormat.UInt16;

            CopyBaseColors();
            CopyBaseVertices();
            ResetRippleAppliedLifts();
            if (_highlightColorIndex >= 0)
            {
                _picture.GetExposed(_highlightColorIndex, _highlightCells);
                ApplyHighlightBlend(_highlightBlend);
            }

            if (_standUpColorIndex >= 0)
            {
                CollectColorCells(_standUpColorIndex, _standUpCells);
                ApplyStandUp(_standUpAmount);
            }

            if (_rippleActive)
            {
                ApplyRipple(_rippleElapsed);
            }

            if (_vertices.Count > 0)
            {
                _mesh.SetVertices(_vertices);
                _mesh.SetNormals(_normals);
                _mesh.SetUVs(0, _uvs);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_triangles, 0, true);
            }

            _verticesDirty = false;
            _colorsDirty = false;
        }

        /// <summary>Bật / tắt theme sáng: khung kem thay cho tường và tấm nền tối.</summary>
        public void SetLightTheme(bool on)
        {
            _lightTheme = on;
            if (_hasPlacedFrame)
            {
                // Dựng lại khung để theme tối bật lại đúng tường / tấm nền như cũ.
                PlaceFrame(_lastPictureRect);
            }
            else
            {
                ApplyThemeVisuals();
            }
        }

        private void PlaceFrame(Rect pictureRect)
        {
            _lastPictureRect = pictureRect;
            _hasPlacedFrame = true;
            PlaceFrameCore(pictureRect);
            ApplyThemeVisuals();
        }

        // Theme sáng: tắt tường + tấm nền, đặt khung kem phủ vùng _themeFrameRect (tọa độ XZ).
        private void ApplyThemeVisuals()
        {
            Transform frameTransform = frame != null ? frame : frameMeshFilter != null ? frameMeshFilter.transform : null;
            if (_lightTheme)
            {
                if (frameTransform != null) frameTransform.gameObject.SetActive(false);
                HideWalls();
                HideShadow();
            }

            if (backPlateMeshFilter != null)
            {
                backPlateMeshFilter.gameObject.SetActive(!_lightTheme);
            }

            bool show = _lightTheme && _themeFrameRect.width > 0f && _themeFrameRect.height > 0f;
            if (lightFrame == null)
            {
                return;
            }

            lightFrame.gameObject.SetActive(show);
            if (!show)
            {
                return;
            }

            // Khung nằm phẳng dưới camera nghiêng: trục Z (lề trên / dưới, viền 9-slice) chia sin để dày đều, góc tròn trên màn hình.
            float sin = Mathf.Sin((_layout != null ? _layout.CameraPitch : 90f) * Mathf.Deg2Rad);
            float zStretch = sin > 0.01f ? 1f / sin : 1f;
            // Khung cố định theo vùng tranh của bố cục (không theo cỡ tranh); tranh co giãn bên trong.
            Rect area = _layout != null ? _layout.Current.Picture : _themeFrameRect;
            Rect r = Rect.MinMaxRect(
                area.xMin - lightFrameMargin.x,
                area.yMin - (lightFrameMargin.z * zStretch),
                area.xMax + lightFrameMargin.x,
                area.yMax + (lightFrameMargin.y * zStretch));
            float scaleX = lightFrameBorderScale;
            float scaleZ = lightFrameBorderScale * zStretch;
            lightFrame.drawMode = SpriteDrawMode.Sliced;
            lightFrame.size = new Vector2(r.width / scaleX, r.height / scaleZ);
            Transform t = lightFrame.transform;
            t.position = new Vector3(r.center.x, BackPlateY, r.center.y);
            t.rotation = Quaternion.Euler(90f, 0f, 0f);
            t.localScale = new Vector3(scaleX, scaleZ, 1f);
        }

        // Tâm Z của khung kem: vùng tranh của bố cục nới lề trên / dưới (đơn vị màn hình, chia sin góc nghiêng).
        private float LightFrameCenterZ(Rect area)
        {
            float sin = Mathf.Sin((_layout != null ? _layout.CameraPitch : 90f) * Mathf.Deg2Rad);
            float zStretch = sin > 0.01f ? 1f / sin : 1f;
            return area.center.y + ((lightFrameMargin.y - lightFrameMargin.z) * zStretch * 0.5f);
        }

        private void PlaceFrameCore(Rect pictureRect)
        {
            float safeFrameBorder = frameBorder > 0f ? frameBorder : 0f;
            float safeInnerBorder = innerBorder > 0f ? innerBorder : 0f;
            float baseY = backPlateMeshFilter != null ? BackPlateY : 0f;

            if (openBottomWall && _picture != null && _fit.PixelSize > 0f)
            {
                PlaceOpenBottomWall(safeFrameBorder, baseY);
                return;
            }

            float frameHeight = slimPictureFrame ? Mathf.Max(FrameHeight, SurfaceY + 0.03f) : FrameHeight;
            Rect panelRect = pictureRect;
            if (slimPictureFrame)
            {
                // Chỉ bù khoảng hở dọc (+Z/-Z) khi camera nghiêng làm mặt trên khối 3D dịch chiếu trên màn hình.
                float pitch = _layout != null ? _layout.CameraPitch : 90f;
                float cosPitch = Mathf.Cos(pitch * Mathf.Deg2Rad);
                if (cosPitch > 0.01f)
                {
                    float topClearance = Mathf.Max(0f, (SurfaceY - FrameHeight) * cosPitch) + 0.04f;
                    float bottomClearance = Mathf.Max(0.12f, _fit.PixelSize * 0.45f) * cosPitch;
                    panelRect = Rect.MinMaxRect(
                        panelRect.xMin,
                        panelRect.yMin - bottomClearance,
                        panelRect.xMax,
                        panelRect.yMax + topClearance);
                }
            }

            _themeFrameRect = panelRect;
            float inset = safeInnerBorder * 0.5f;
            float border = slimPictureFrame ? Mathf.Max(0.08f, safeFrameBorder) : (safeFrameBorder + inset);
            Rect opening = Rect.MinMaxRect(
                panelRect.xMin + inset, panelRect.yMin + inset,
                panelRect.xMax - inset, panelRect.yMax - inset);
            bool useWalls = !slimPictureFrame && _wallSource != null
                && _wallSource.TryBuildPictureWalls(opening, border, baseY, transform, _wallPool);
            if (!useWalls)
            {
                HideWalls();
            }

            Transform frameTransform = frame != null ? frame : frameMeshFilter != null ? frameMeshFilter.transform : null;
            if (frameTransform != null)
            {
                frameTransform.gameObject.SetActive(!useWalls);
            }

            if (!useWalls && frameMeshFilter != null)
            {
                EnsureProceduralMesh(ref _frameMesh, frameMeshFilter, "PictureFrameMesh");

                Vector2 outerSize = new Vector2(
                    panelRect.width + (safeFrameBorder * 2f),
                    panelRect.height + (safeFrameBorder * 2f));
                ProceduralMeshes.FillRoundedRectFrame(
                    _frameMesh,
                    outerSize,
                    border,
                    slimPictureFrame ? SlimFrameCornerRadius : FrameCornerRadius,
                    frameHeight,
                    FrameCornerSegments);

                frameTransform.position = new Vector3(panelRect.center.x, 0f, panelRect.center.y);
                frameTransform.rotation = Quaternion.identity;
                frameTransform.localScale = Vector3.one;
            }
            else if (!useWalls && frame != null)
            {
                float extra = safeFrameBorder * 2f;
                frame.position = new Vector3(panelRect.center.x, FrameThickness * 0.5f, panelRect.center.y);
                frame.rotation = Quaternion.identity;
                frame.localScale = new Vector3(
                    panelRect.width + extra,
                    FrameThickness,
                    panelRect.height + extra);
            }

            if (backPlateMeshFilter != null)
            {
                EnsureProceduralMesh(ref _backPlateMesh, backPlateMeshFilter, "PictureBackPlateMesh");

                Vector2 plateSize = new Vector2(
                    panelRect.width + safeFrameBorder,
                    panelRect.height + safeFrameBorder);

                ProceduralMeshes.FillRoundedRectPlate(
                    _backPlateMesh,
                    plateSize,
                    slimPictureFrame ? SlimBackPlateCornerRadius : BackPlateCornerRadius,
                    BackPlateHeight,
                    BackPlateCornerSegments);

                Transform plateTransform = backPlateMeshFilter.transform;
                plateTransform.position = new Vector3(panelRect.center.x, BackPlateY, panelRect.center.y);
                plateTransform.rotation = Quaternion.identity;
                plateTransform.localScale = Vector3.one;
            }

            // Khung ngoài gồm phần mở (opening) cộng 2 lần bề dày tường (border) = panelRect + 2 * safeFrameBorder.
            float outerWidth = opening.width + (border * 2f);
            float outerHeight = opening.height + (border * 2f);
            Rect outerFrameRect = new Rect(
                panelRect.center.x - (outerWidth * 0.5f),
                panelRect.center.y - (outerHeight * 0.5f),
                outerWidth,
                outerHeight);
            UpdatePictureShadow(outerFrameRect, baseY);
        }

        private void PlaceOpenBottomWall(float safeFrameBorder, float baseY)
        {
            HideWalls();
            HideShadow();

            const float wallClearance = 0.03f;
            float bottomCorridorHeight = PictureModel.BottomCorridorRows * _fit.RowPitch;
            // Chừa hành lang trái / phải / trên để tắc kè bò vòng quanh khung.
            float sideCorridor = PictureModel.SideCorridorWidth * _fit.PixelSize;
            float innerMinX = _fit.OriginX - sideCorridor - wallClearance;
            float innerMaxX = _fit.OriginX + _fit.GridWidth + sideCorridor + wallClearance;
            float innerMaxZ = _fit.OriginZ - (PictureModel.TopCorridorRow * _fit.RowPitch) + wallClearance;
            float innerMinZ = _fit.OriginZ - _fit.GridHeight - bottomCorridorHeight;
            // Khung kem theme sáng chỉ ôm lưới tranh (hành lang đáy nằm trong lề khung, khay ngoài khung như ảnh mẫu).
            // Camera nghiêng làm mặt trên khối nhô lên màn hình SurfaceY * cot(pitch): cộng vào mép trên cho lề trên / dưới đều nhau.
            float pitchRad = (_layout != null ? _layout.CameraPitch : 90f) * Mathf.Deg2Rad;
            float topLift = Mathf.Sin(pitchRad) > 0.01f ? SurfaceY * Mathf.Cos(pitchRad) / Mathf.Sin(pitchRad) : 0f;
            Rect pictureOnlyRect = Rect.MinMaxRect(innerMinX, _fit.OriginZ - _fit.GridHeight, innerMaxX, innerMaxZ + topLift);
            if (_layout != null)
            {
                // Khung tranh ôm luôn dải khay ngay dưới tranh (bố cục SnakyLayout), rộng ít nhất bằng dải khay dù tranh hẹp.
                Rect tray = _layout.Current.Tray;
                innerMinZ = Mathf.Min(innerMinZ, tray.yMin - 0.12f);
                innerMinX = Mathf.Min(innerMinX, tray.xMin - 0.12f);
                innerMaxX = Mathf.Max(innerMaxX, tray.xMax + 0.12f);
            }

            Rect innerRect = Rect.MinMaxRect(innerMinX, innerMinZ, innerMaxX, innerMaxZ);
            _themeFrameRect = pictureOnlyRect;

            // Phủ tường cổng vòm kín hết 2 bên trái/phải và đỉnh màn hình (phía sau HUD) giống Pixelora Flow.
            float ortho = _layout != null && _layout.Current.OrthoSize > 0.1f ? _layout.Current.OrthoSize : 14f;
            float aspect = _layout != null && _layout.GameplayCamera != null && _layout.GameplayCamera.aspect > 0.1f
                ? _layout.GameplayCamera.aspect
                : (LayoutMath.DesignWidth / LayoutMath.DesignHeight);
            float screenHalfW = ortho * Mathf.Max(aspect, 1f);
            float sideWidth = Mathf.Max(2.5f, (screenHalfW + 2f) - (innerRect.width * 0.5f));
            float topHeight = Mathf.Max(3.5f, (ortho + 2f) - innerRect.yMax);

            float wallHeight = Mathf.Max(0.32f, SurfaceY + 0.10f);
            float innerCornerRadius = Mathf.Min(0.14f, _fit.PixelSize * 0.35f);
            float bottomCornerRadius = 0f; // chân trụ vuông: bo góc sẽ khuyết tường, lộ mép tối của tấm nền bên dưới

            Transform frameTransform = frame != null ? frame : frameMeshFilter != null ? frameMeshFilter.transform : null;
            if (frameTransform != null)
            {
                frameTransform.gameObject.SetActive(true);
            }

            if (frameMeshFilter != null)
            {
                EnsureProceduralMesh(ref _frameMesh, frameMeshFilter, "PictureWallPixeloraArchMesh");
                ProceduralMeshes.FillPixeloraArchWall(
                    _frameMesh,
                    new Vector2(innerRect.width, innerRect.height),
                    sideWidth,
                    topHeight,
                    innerCornerRadius,
                    bottomCornerRadius,
                    wallHeight,
                    FrameCornerSegments);

                frameTransform.position = new Vector3(innerRect.center.x, 0f, innerRect.center.y);
                frameTransform.rotation = Quaternion.identity;
                frameTransform.localScale = Vector3.one;
            }

            if (backPlateMeshFilter != null)
            {
                EnsureProceduralMesh(ref _backPlateMesh, backPlateMeshFilter, "PictureBackPlateMesh");
                // Tấm nền giấu mép (có bóng trong) dưới tường: thừa 0.25 lên trên và 2 bên, đáy kéo tới đáy tường
                // để dưới khay không lộ dải nền ngoài khác màu.
                float tuck = 0.25f;
                float bottomCut = 0f;
                Vector2 plateSize = new Vector2(
                    innerRect.width + (tuck * 2f),
                    innerRect.height + tuck - bottomCut);
                ProceduralMeshes.FillRoundedRectPlate(
                    _backPlateMesh,
                    plateSize,
                    0.02f, // góc vuông: góc đáy bo tròn sẽ hở bóng tối cạnh chân tường
                    BackPlateHeight,
                    BackPlateCornerSegments);

                Transform plateTransform = backPlateMeshFilter.transform;
                plateTransform.position = new Vector3(
                    innerRect.center.x,
                    BackPlateY,
                    innerRect.center.y + ((tuck + bottomCut) * 0.5f));
                plateTransform.rotation = Quaternion.identity;
                plateTransform.localScale = Vector3.one;
            }
        }

        private void UpdatePictureShadow(Rect outerFrameRect, float baseY)
        {
            if (pictureShadow == null)
            {
                return;
            }

            if (outerFrameRect.width <= 0f || outerFrameRect.height <= 0f || shadowScale <= 0f)
            {
                pictureShadow.gameObject.SetActive(false);
                return;
            }

            Rect shadowRect = BoardGeometry.ComputeShadowRect(outerFrameRect, shadowScale, shadowOffset);
            Vector3 shadowWorldPos = new Vector3(
                shadowRect.center.x,
                baseY - ShadowYOffset,
                shadowRect.center.y);

            pictureShadow.localPosition = pictureShadow.parent != null
                ? pictureShadow.parent.InverseTransformPoint(shadowWorldPos)
                : shadowWorldPos;
            // Quad của Unity nằm trên mặt XY nên xoay +90° quanh X để nằm trên mặt XZ hướng mặt lên (+Y).
            pictureShadow.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pictureShadow.localScale = new Vector3(shadowRect.width, shadowRect.height, 1f);
            pictureShadow.gameObject.SetActive(true);
        }

        private void HideShadow()
        {
            if (pictureShadow != null)
            {
                pictureShadow.gameObject.SetActive(false);
            }
        }

        private void HideWalls()
        {
            foreach (MeshFilter wall in _wallPool)
            {
                if (wall != null)
                {
                    wall.gameObject.SetActive(false);
                }
            }
        }

        private bool ResolveTemplate()
        {
            if (pixelMesh == null)
            {
                _cachedTemplateMesh = null;
                _templateVertices = null;
                _templateNormals = null;
                _templateUvs = null;
                _templateTriangles = null;
                _templateBack = null;
                _templateHeight = 1f;
                return false;
            }

            if (_cachedTemplateMesh != pixelMesh)
            {
                _cachedTemplateMesh = pixelMesh;
                _templateVertices = pixelMesh.vertices;
                _templateNormals = pixelMesh.normals;
                _templateUvs = pixelMesh.uv;
                _templateTriangles = pixelMesh.triangles;

                int vertCount = _templateVertices != null ? _templateVertices.Length : 0;
                if (_templateNormals == null || _templateNormals.Length != vertCount)
                {
                    _templateNormals = new Vector3[vertCount];
                    for (int i = 0; i < vertCount; i++)
                    {
                        _templateNormals[i] = Vector3.up;
                    }
                }

                // Uniform normalization only: preserve the source mesh's proportions,
                // bevels and normals. Camera angle supplies the actual side view.
                Bounds bounds = pixelMesh.bounds;
                Vector3 size = bounds.size;
                float span = Mathf.Max(size.x, size.z, 1e-5f);
                for (int i = 0; i < vertCount; i++)
                {
                    Vector3 v = _templateVertices[i];
                    _templateVertices[i] = new Vector3(
                        (v.x - bounds.center.x) / span,
                        (v.y - bounds.min.y) / span,
                        (v.z - bounds.center.z) / span);
                }

                if (_templateUvs == null || _templateUvs.Length != vertCount)
                {
                    _templateUvs = new Vector2[vertCount];
                    float invHeight = size.y > 1e-5f ? span / size.y : 1f;
                    for (int i = 0; i < vertCount; i++)
                    {
                        Vector3 nv = _templateVertices[i];
                        Vector3 nn = _templateNormals[i];
                        if (nn.y > 0.35f)
                        {
                            _templateUvs[i] = new Vector2(nv.x + 0.5f, nv.z + 0.5f);
                        }
                        else
                        {
                            _templateUvs[i] = new Vector2(nv.x + 0.5f, nv.y * invHeight);
                        }
                    }
                }

                _templateHeight = size.y / span;
                ComputeToneWeights(vertCount);
            }

            return _templateVertices != null
                && _templateVertices.Length > 0
                && _templateTriangles != null
                && _templateTriangles.Length > 0;
        }

        private void AppendPixelTemplate(
            float cx,
            float cz,
            float scaleX,
            float scaleZ,
            float scaleY,
            float bottomY,
            Color topColor,
            Color edgeColor,
            Color highlightColor)
        {
            int vertStart = _vertices.Count;
            int vertCount = _templateVertices.Length;
            float invScaleX = scaleX > 1e-6f ? 1f / scaleX : 1f;
            float invScaleZ = scaleZ > 1e-6f ? 1f / scaleZ : 1f;
            float invScaleY = scaleY > 1e-6f ? 1f / scaleY : 1f;
            Color frontColor = edgeColor * FrontShade;
            frontColor.a = 1f;

            for (int i = 0; i < vertCount; i++)
            {
                Vector3 src = _templateVertices[i];
                Vector3 n = _templateNormals[i];
                _vertices.Add(new Vector3(
                    cx + (src.x * scaleX),
                    bottomY + (src.y * scaleY),
                    cz + (src.z * scaleZ)));
                // Mesh co giãn không đều theo 3 trục: hiệu chỉnh pháp tuyến cho phần bo.
                _normals.Add(new Vector3(n.x * invScaleX, n.y * invScaleY, n.z * invScaleZ).normalized);
                _uvs.Add(_templateUvs[i]);
                Color c = Color.LerpUnclamped(topColor, highlightColor, _templateBack[i]);
                c = Color.LerpUnclamped(c, edgeColor, _templateSide[i]);
                c = Color.LerpUnclamped(c, highlightColor, _templateGlint[i]);
                Color wall = _templateFrontWall[i]
                    ? Color.LerpUnclamped(frontColor, edgeColor, _templateWallHeight[i])
                    : edgeColor;
                _colors.Add(Color.LerpUnclamped(c, wall, _templateWall[i]));
            }

            int indexCount = _templateTriangles.Length;
            for (int i = 0; i < indexCount; i++)
            {
                _triangles.Add(vertStart + _templateTriangles[i]);
            }
        }

        /// <summary>
        /// Trọng số tô màu từng đỉnh mẫu (tọa độ đã chuẩn hóa: đáy 1 × 1, -Z là mặt hướng camera):
        /// vệt sáng mép sau, viền tối 2 bên, vạch lóe sát mép trước mặt trên, thân đứng (mặt trước tối hơn viền).
        /// </summary>
        private void ComputeToneWeights(int vertCount)
        {
            _templateBack = new float[vertCount];
            _templateSide = new float[vertCount];
            _templateGlint = new float[vertCount];
            _templateWall = new float[vertCount];
            _templateWallHeight = new float[vertCount];
            _templateFrontWall = new bool[vertCount];
            float height = Mathf.Max(1e-4f, _templateHeight);
            for (int i = 0; i < vertCount; i++)
            {
                Vector3 v = _templateVertices[i];
                Vector3 n = _templateNormals[i];
                float px = v.x * 2f;
                float pz = v.z * 2f;
                float py = Mathf.Clamp01(v.y / height);
                _templateBack[i] = Smooth(0.6f, 0.95f, pz) * BackRim;
                _templateSide[i] = Smooth(0.7f, 1f, Mathf.Abs(px)) * SideShade;
                float band = Smooth(-1f, -0.9f, pz) * (1f - Smooth(-0.74f, -0.6f, pz));
                float span = 1f - Smooth(GlintWidth - 0.15f, GlintWidth, Mathf.Abs(px));
                _templateGlint[i] = band * span * Smooth(0.75f, 0.9f, py) * GlintStrength;
                _templateWall[i] = 1f - Smooth(0.35f, 0.8f, Mathf.Clamp01(n.y));
                _templateWallHeight[i] = py;
                _templateFrontWall[i] = n.z < -0.4f;
            }
        }

        // smoothstep của shader (Mathf.SmoothStep là nội suy, khác nghĩa).
        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - (2f * t));
        }

        private void AppendPixelBox(
            float cx,
            float cz,
            float half,
            float y0,
            float y1,
            Color topColor,
            Color sideColor)
        {
            float x0 = cx - half;
            float x1 = cx + half;
            float z0 = cz - half;
            float z1 = cz + half;

            // Mặt trên (+Y).
            AddQuad(
                new Vector3(x0, y1, z0),
                new Vector3(x0, y1, z1),
                new Vector3(x1, y1, z1),
                new Vector3(x1, y1, z0),
                Vector3.up,
                topColor);

            // Mặt trước (-Z).
            AddQuad(
                new Vector3(x0, y0, z0),
                new Vector3(x0, y1, z0),
                new Vector3(x1, y1, z0),
                new Vector3(x1, y0, z0),
                Vector3.back,
                sideColor);

            // Mặt sau (+Z).
            AddQuad(
                new Vector3(x1, y0, z1),
                new Vector3(x1, y1, z1),
                new Vector3(x0, y1, z1),
                new Vector3(x0, y0, z1),
                Vector3.forward,
                sideColor);

            // Mặt trái (-X).
            AddQuad(
                new Vector3(x0, y0, z1),
                new Vector3(x0, y1, z1),
                new Vector3(x0, y1, z0),
                new Vector3(x0, y0, z0),
                Vector3.left,
                sideColor);

            // Mặt phải (+X).
            AddQuad(
                new Vector3(x1, y0, z0),
                new Vector3(x1, y1, z0),
                new Vector3(x1, y1, z1),
                new Vector3(x1, y0, z1),
                Vector3.right,
                sideColor);
        }

        private void AddQuad(
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            Vector3 v3,
            Vector3 normal,
            Color color)
        {
            int start = _vertices.Count;

            _vertices.Add(v0);
            _vertices.Add(v1);
            _vertices.Add(v2);
            _vertices.Add(v3);

            _normals.Add(normal);
            _normals.Add(normal);
            _normals.Add(normal);
            _normals.Add(normal);

            _uvs.Add(new Vector2(0f, 0f));
            _uvs.Add(new Vector2(0f, 1f));
            _uvs.Add(new Vector2(1f, 1f));
            _uvs.Add(new Vector2(1f, 0f));

            _colors.Add(color);
            _colors.Add(color);
            _colors.Add(color);
            _colors.Add(color);

            _triangles.Add(start);
            _triangles.Add(start + 1);
            _triangles.Add(start + 2);
            _triangles.Add(start);
            _triangles.Add(start + 2);
            _triangles.Add(start + 3);
        }

        /// <summary>
        /// Phát 1 đợt confetti nhẹ trên khung tranh khi tranh sạch hoàn toàn (bỏ qua nếu chưa gán <c>clearConfetti</c>).
        /// </summary>
        public void PlayClearConfetti()
        {
            if (clearConfetti == null || clearConfettiCount <= 0)
            {
                return;
            }

            ParticleSystem.MainModule main = clearConfetti.main;
            bool isWorld = main.simulationSpace == ParticleSystemSimulationSpace.World;
            Transform psTransform = clearConfetti.transform;
            float halfW = Mathf.Max(0.25f, _fit.GridWidth * 0.48f);
            float halfH = Mathf.Max(0.25f, _fit.GridHeight * 0.45f);
            float spawnY = SurfaceY + ClearConfettiYOffset;
            bool hasPalette = _palette != null && _palette.Length > 0;

            ParticleSystem.EmitParams emitParams = default;
            emitParams.applyShapeToPosition = false;

            for (int i = 0; i < clearConfettiCount; i++)
            {
                float rx = Random.Range(-halfW, halfW);
                float rz = Random.Range(-halfH, halfH);
                Vector3 spawnWorld = new Vector3(_fit.CenterX + rx, spawnY, _fit.CenterZ + rz);

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = ResolveMinMaxSpeed(main.startSpeed, ClearConfettiFallbackSpeed);
                Vector3 velWorld = new Vector3(Mathf.Cos(angle) * 0.85f, 0f, Mathf.Sin(angle) * 0.65f + 0.65f).normalized * speed;

                Color c = hasPalette
                    ? _palette[i % _palette.Length]
                    : Color.HSVToRGB((float)i / clearConfettiCount, 0.78f, 1f);
                Color32 color32 = c;
                color32.a = 255;

                emitParams.position = isWorld ? spawnWorld : psTransform.InverseTransformPoint(spawnWorld);
                emitParams.velocity = isWorld ? velWorld : psTransform.InverseTransformVector(velWorld);
                emitParams.startColor = color32;
                emitParams.rotation = Random.Range(0f, 360f);
                emitParams.angularVelocity = Random.Range(-240f, 240f);
                clearConfetti.Emit(emitParams, 1);
            }
        }

        private void EmitEatBurst(Vector3 worldCenter, Color pixelColor)
        {
            if (eatBurst == null)
            {
                return;
            }

            int frameCount = Time.frameCount;
            if (_eatBurstFrame != frameCount)
            {
                _eatBurstFrame = frameCount;
                _eatBurstEmittedThisFrame = 0;
            }

            int count = IceVisual.ClampEmitCount(eatParticlesPerPixel, _eatBurstEmittedThisFrame, maxEatParticlesPerFrame);
            if (count <= 0)
            {
                return;
            }

            _eatBurstEmittedThisFrame += count;

            ParticleSystem.MainModule main = eatBurst.main;
            bool isWorld = main.simulationSpace == ParticleSystemSimulationSpace.World;
            Transform psTransform = eatBurst.transform;
            Vector3 spawnWorld = new Vector3(worldCenter.x, worldCenter.y + EatBurstYOffset, worldCenter.z);
            Vector3 basePos = isWorld ? spawnWorld : psTransform.InverseTransformPoint(spawnWorld);
            float jitterRadius = _fit.PixelSize * 0.22f;

            Color32 color32 = pixelColor;
            color32.a = 255;

            float angleStep = (Mathf.PI * 2f) / count;
            float baseAngle = Random.Range(0f, Mathf.PI * 2f);

            ParticleSystem.EmitParams emitParams = default;
            emitParams.applyShapeToPosition = false;
            emitParams.startColor = color32;

            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i * angleStep) + Random.Range(-angleStep * 0.3f, angleStep * 0.3f);
                float cosA = Mathf.Cos(angle);
                float sinA = Mathf.Sin(angle);
                float speed = ResolveMinMaxSpeed(main.startSpeed, EatBurstFallbackSpeed);

                Vector3 offset = new Vector3(cosA * jitterRadius, 0f, sinA * jitterRadius);
                // Tỏa tròn trên mặt XZ kèm nảy nhẹ lên trên màn hình (+Z) để nhìn rõ trên camera ortho nhìn thẳng xuống.
                Vector3 velWorld = new Vector3(cosA, 0f, sinA + EatBurstUpwardBias).normalized * speed;

                emitParams.position = isWorld ? (spawnWorld + offset) : (basePos + psTransform.InverseTransformVector(offset));
                emitParams.velocity = isWorld ? velWorld : psTransform.InverseTransformVector(velWorld);
                eatBurst.Emit(emitParams, 1);
            }
        }

        private void ClearParticles()
        {
            if (eatBurst != null)
            {
                eatBurst.Clear(true);
            }

            if (clearConfetti != null)
            {
                clearConfetti.Clear(true);
            }
        }

        private static float ResolveMinMaxSpeed(ParticleSystem.MinMaxCurve curve, float fallback)
        {
            float speed;
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.TwoConstants:
                    speed = Random.Range(curve.constantMin, curve.constantMax);
                    break;
                case ParticleSystemCurveMode.Constant:
                    speed = curve.constant;
                    break;
                default:
                    speed = curve.constantMax;
                    break;
            }

            return speed > 0.01f ? speed : fallback;
        }

        private Color ResolvePaletteColor(int colorIndex)
        {
            if (_palette != null && colorIndex >= 0 && colorIndex < _palette.Length)
            {
                return _palette[colorIndex];
            }

            return MissingPaletteColor;
        }

        private void EnsureMesh()
        {
            EnsureProceduralMesh(ref _mesh, meshFilter, "PictureCombinedMesh");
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

        private void ClearMesh()
        {
            if (_mesh != null)
            {
                _mesh.Clear();
            }

            _vertices.Clear();
            _normals.Clear();
            _colors.Clear();
            _baseColors.Clear();
            _triangles.Clear();
            _highlightCells.Clear();
            _verticesDirty = false;
            _colorsDirty = false;
        }

        private void CopyBaseColors()
        {
            _baseColors.Clear();
            if (_baseColors.Capacity < _colors.Count)
            {
                _baseColors.Capacity = _colors.Count;
            }

            for (int i = 0; i < _colors.Count; i++)
            {
                _baseColors.Add(_colors[i]);
            }
        }

        private void StartHighlightPulse()
        {
            KillHighlightTween();
            _highlightBlend = 0f;
            ApplyHighlightBlend(0f);

            Tween pulse = null;
            pulse = DOTween.To(() => _highlightBlend, ApplyHighlightBlend, 1f, HighlightPulseDuration)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_highlightTween == pulse)
                    {
                        _highlightTween = null;
                    }
                });

            _highlightTween = pulse;
        }

        private void ApplyHighlightBlend(float blend)
        {
            _highlightBlend = blend;
            if (_picture == null || _highlightCells.Count == 0 || _baseColors.Count != _colors.Count)
            {
                return;
            }

            float t = Mathf.Clamp01(blend) * HighlightStrength;
            int width = _picture.Width;
            for (int cIdx = 0; cIdx < _highlightCells.Count; cIdx++)
            {
                Cell cell = _highlightCells[cIdx];
                int idx = (cell.R * width) + cell.C;
                if (idx < 0 || idx >= _pixelVertexStart.Length)
                {
                    continue;
                }

                int vertStart = _pixelVertexStart[idx];
                if (vertStart < 0 || vertStart + _vertsPerPixel > _colors.Count)
                {
                    continue;
                }

                for (int v = 0; v < _vertsPerPixel; v++)
                {
                    int vi = vertStart + v;
                    Color src = _baseColors[vi];
                    _colors[vi] = Color.LerpUnclamped(src, Color.white, t);
                }
            }

            _colorsDirty = true;
        }

        private void RestoreHighlightedColors()
        {
            if (_picture == null || _highlightCells.Count == 0 || _baseColors.Count != _colors.Count)
            {
                return;
            }

            int width = _picture.Width;
            for (int cIdx = 0; cIdx < _highlightCells.Count; cIdx++)
            {
                Cell cell = _highlightCells[cIdx];
                int idx = (cell.R * width) + cell.C;
                if (idx < 0 || idx >= _pixelVertexStart.Length)
                {
                    continue;
                }

                int vertStart = _pixelVertexStart[idx];
                if (vertStart < 0 || vertStart + _vertsPerPixel > _colors.Count)
                {
                    continue;
                }

                for (int v = 0; v < _vertsPerPixel; v++)
                {
                    int vi = vertStart + v;
                    _colors[vi] = _baseColors[vi];
                }
            }

            _colorsDirty = true;
        }

        private void ClearHighlightState(bool restoreMeshColors)
        {
            KillHighlightTween();
            if (restoreMeshColors && _highlightColorIndex >= 0)
            {
                RestoreHighlightedColors();
            }

            _highlightColorIndex = -1;
            _highlightBlend = 0f;
            _highlightCells.Clear();
        }

        private void KillHighlightTween()
        {
            _highlightTween?.Kill();
            _highlightTween = null;
        }

        private void DestroyMesh()
        {
            DestroyProceduralMesh(ref _mesh, meshFilter);
            DestroyProceduralMesh(ref _frameMesh, frameMeshFilter);
            DestroyProceduralMesh(ref _backPlateMesh, backPlateMeshFilter);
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

        private void Unsubscribe()
        {
            if (_picture != null)
            {
                _picture.PixelEaten -= OnPixelEaten;
                _picture = null;
            }

            if (_layout != null)
            {
                _layout.Changed -= OnLayoutChanged;
                _layout = null;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (meshFilter == null)
            {
                meshFilter = GetComponent<MeshFilter>();
            }

            if (meshRenderer == null)
            {
                meshRenderer = GetComponent<MeshRenderer>();
            }
        }
#endif
    }
}
