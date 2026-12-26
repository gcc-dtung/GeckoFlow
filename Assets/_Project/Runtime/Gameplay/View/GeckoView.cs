using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị một con tắc kè trên bảng. Các "khớp" (đầu + đốt) là transform; thân thật do <see cref="GeckoSkin"/> dựng theo khớp
    /// (không có skin thì hiện quả cầu cũ).
    /// <para>
    /// <b>Đang kéo (giống Gecko Out):</b> đầu (hoặc đuôi) được kéo bám ngón tay tự do theo 2 chiều trong giới hạn ô
    /// (<see cref="UpdateDrag"/>); thân nằm trên đường "đầu theo tay → các ô thật của model" (dựng lại mỗi frame, nên luôn khớp
    /// model kể cả khi đi lùi), các đốt đuổi mượt tới đó nên thân uốn mềm khi kéo nhanh. Model vẫn bước theo ô như cũ.
    /// </para>
    /// <para>
    /// <b>Thả tay:</b> các khớp nắn từ vị trí hiện tại về tâm ô của model (<c>SettleDuration</c>).
    /// </para>
    /// <para>
    /// <b>Bước không do kéo</b> (cheat, gợi ý…): giữ đường đi <c>_path</c> theo tâm ô + vết ô vừa rời; khớp thứ i ở
    /// <c>u = _headIndex + i + _offset</c>; mỗi bước chèn ô và bù <c>_offset</c> ±1 rồi trượt về 0.
    /// </para>
    /// <para>
    /// Ngoại lệ quy ước "không lerp trong Update": bám tay / đuổi theo vị trí phụ thuộc thao tác từng frame (giống mô phỏng,
    /// ProjectConventions 15) nên chạy trong <see cref="LateUpdate"/>; hoạt ảnh rời rạc (chui lỗ, rung, nhấc) vẫn dùng DOTween.
    /// Chạy sớm hơn <see cref="GeckoSkin"/> để skin đọc vị trí khớp mới nhất trong cùng frame.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GeckoView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private const float ShakeStrength = 0.12f;
        private const float ShakeDuration = 0.25f;
        private const float LiftHeight = 0.16f;
        private const float LiftUpDuration = 0.1f;
        private const float LiftDropDuration = 0.22f;
        private const float SpawnDuration = 0.3f;
        private const float PunchPeakScale = 1.18f;
        private const float GrabPunchScale = 1.08f;
        private const float PunchGrowDuration = 0.08f;
        private const float PunchReturnDuration = 0.18f;
        private const float RemovePunchScale = 1.18f;
        private const float RemoveGrowDuration = 0.07f;
        private const float RemoveShrinkDuration = 0.18f;
        private const float RemoteExitPunchScale = 1.2f;
        private const float RemoteExitLiftCells = 0.45f;
        private const float RemoteExitGrowDuration = 0.09f;
        private const float RemoteExitShrinkDuration = 0.19f;

        private const float HeadScaleRatio = 0.86f;
        private const float BodyScaleRatio = 0.78f;
        private const float TailScaleRatio = 0.62f;

        /// <summary>Số điểm lấy mẫu dày trên mỗi ô thân (khớp <c>snakePointSampleDistance = 0.2</c> của Gecko Out).</summary>
        private const int SamplesPerCell = 5;

        /// <summary>Tốc độ trượt dọc đường Bezier (ô / giây, khớp <c>snakeMovementSpeed = 20</c> của Gecko Out).</summary>
        private const float SnakeMovementSpeed = DragController.StepsPerSecond;

        /// <summary>Hệ số tăng tốc đuổi khi khoảng cách tới ngón tay lớn (ô / giây cho mỗi ô lệch).</summary>
        private const float FollowGain = 12f;

        /// <summary>Tốc độ nội suy mượt <c>interpolatedPointsWorld → pointsWorld</c> (khớp <c>snakePointsSmoothSpeed = 20</c> của Gecko Out).</summary>
        private const float SnakePointsSmoothSpeed = 20f;

        /// <summary>Nội suy điểm dày lúc đang kéo: nhanh hơn lúc thả (đỡ cắt góc / méo, ít trễ) nhưng vẫn che bước nhảy nhỏ của đường.</summary>
        private const float DragPointsSmoothSpeed = 36f;

        /// <summary>Thời gian nắn thân về tâm ô khi thả tay (giây, dùng cho nhánh fallback).</summary>
        private const float SettleDuration = 0.12f;

        // Tốc độ chui lỗ (ô/giây): khớp video Gecko Out, mỗi đốt vào lỗ cách nhau ~0.08–0.10 giây (con 5 đốt chui hết ~0.45 giây).
        private const float ExitCrawlSpeed = 10f;

        // Trần thời gian chui lỗ: con dài (≤ 8 đốt) vẫn giữ nhịp đều, không bị ép nhanh lên.
        private const float ExitMaxDuration = 0.85f;
        private const float ExitLipApproach = 0.52f;
        private const float ExitDepthTravel = 0.24f;
        private const float ExitPartialShrinkDist = 0.24f;
        private const float ExitDetachStartDist = 0.90f;
        private const float ExitDipDepth = 0.95f;
        private const float ExitSuctionAccelBlend = 0.52f;

        /// <summary>Mỗi đốt chui vào lỗ phát 1 tiếng "bụp", tiếng sau cao hơn tiếng trước ~1.4 nửa cung (đo từ video Gecko Out: 1145 → 1258 → 1365 → 1482 → 1590 Hz).</summary>
        private const float DivePopPitchStep = 1.085f;

        /// <summary>Pitch tối đa của chuỗi "bụp": con dài (8–10 đốt) không bị the thé ở cuối.</summary>
        private const float DivePopPitchMax = 1.5f;

        /// <summary>Pitch tiếng "bụp" của đốt thứ <paramref name="segment"/> (0 = đầu), dùng chung cho chui lỗ trên bảng và về khay.</summary>
        internal static float DivePopPitch(int segment) => Mathf.Min(Mathf.Pow(DivePopPitchStep, segment), DivePopPitchMax);

        /// <summary>Phát tiếng sớm hơn lúc đốt chạm đúng miệng lỗ một chút (tính theo ô) cho cảm giác khớp tay.</summary>
        private const float DivePopLead = 0.15f;
        private const float WakeEyesOpenDuration = 0.18f;
        private const float NestedOuterLiftCells = 0.22f;
        private const float NestedRevealThreshold = 0.02f;

        private const float SettleEpsilon = 0.002f;

        [SerializeField] private Renderer segmentTemplate;
        [SerializeField] private Transform head;
        [SerializeField] private Renderer headRenderer;
        [SerializeField] private GeckoSkin skin;

        private readonly List<Renderer> _segmentPool = new List<Renderer>();
        private readonly List<Transform> _segmentTransforms = new List<Transform>();
        private readonly List<float> _baseScales = new List<float>();
        private readonly List<Vector3> _path = new List<Vector3>();
        private readonly List<Vector3> _activeGridPath = new List<Vector3>(32);
        private readonly List<Vector3> _railWindowBuffer = new List<Vector3>(32);
        private readonly List<Vector3> _targetWorldPoints = new List<Vector3>(64);
        private readonly List<Vector3> _interpWorldPoints = new List<Vector3>(64);
        private readonly List<Vector3> _denseWorldScratch = new List<Vector3>(64);
        private readonly List<Vector3> _settleFrom = new List<Vector3>();
        private readonly List<Vector3> _railSliceBuffer = new List<Vector3>(32);
        private readonly List<Color> _displayColors = new List<Color>(16);
        private readonly List<GeckoSkin> _extraSkins = new List<GeckoSkin>();
        private readonly List<LinkedSegmentLayout> _activeSegments = new List<LinkedSegmentLayout>(8);
        private readonly List<int> _activeSegmentColors = new List<int>(8);
        private readonly List<Transform> _skinJointScratch = new List<Transform>(16);
        private MaterialPropertyBlock _propertyBlock;

        private Gecko _gecko;
        private Color[] _palette;
        private BoardView _board;
        private int _activeSegmentCount;
        private int _activeSkinCount;
        // Đoạn cuối của chuỗi đuôi – đuôi còn lại một mình: đầu vẫn ở cuối ô (Cells[^1]), không lật về Cells[0].
        private bool _soloHeadAtEnd;
        private bool _eyesLocked;
        private bool _isLifted;

        // Trạng thái trượt theo đường (bước không do kéo).
        private int _jointCount;
        private int _headIndex;
        private float _offset;

        // Trạng thái kéo chuẩn Gecko Out: PathWalker dọc đường Bezier + pointsWorld -> interpolatedPointsWorld.
        private bool _dragging;
        private GeckoEnd _dragEnd;
        private Vector3 _lastDragFingerLocal;
        private Vector3 _dragFingerDir;
        private bool _hasLastDragFinger;
        private float _backAlongRailTarget;
        private bool _hasPreview;
        private GeckoEnd _previewEnd;
        private Vector3 _previewLocal;
        private float _previewLead;
        private float _previewLeadTarget;

        // Trạng thái nắn về lưới sau khi thả tay.
        private bool _settling;
        private float _settleTime;

        // Trạng thái chui lỗ.
        private bool _exiting;
        private bool _isPartialExit;
        private int _exitingSegIndex;
        private int _exitNeighborSegIndex;
        private int _exitStartJoint;
        private int _exitEndJoint;
        private int _exitTailJointIndex;
        private GeckoEnd _exitEnd;
        private int _exitHoleIndex;
        private float _exitFrom;
        private float _exitTo;
        private float _exitProgress;
        private int _divePopTotal;
        private int _divePopPlayed;
        private float _exitComboPitch = 1f;
        private readonly List<Vector3> _exitVisualStart = new List<Vector3>();
        private readonly List<Vector3> _exitBezierPath = new List<Vector3>();

        private Tween _exitTween;
        private Sequence _remoteExitSequence;
        private Sequence _removeSequence;
        private Tween _shakeTween;
        private Tween _liftTween;
        private Tween _spawnTween;
        private bool _isRemoteExit;
        private int _remoteExitStartJoint;
        private int _remoteExitEndJoint;
        private float _remoteExitScale = 1f;
        private float _remoteExitLift;
        private bool _removing;
        private bool _isFrozen;
        private Color? _nestedColor;
        private Color? _pendingNestedColor;
        /// <summary>Màu lớp kế sau lớp <see cref="_nestedColor"/> (tắc kè ≥ 3 màu): dải nhỏ ở phía đuôi nằm trong dải lưng.</summary>
        private Color? _nestedColor2;
        private Color? _pendingNestedColor2;
        private bool _hasNestedReveal;
        private GeckoView _nestedUnderlay;
        private bool _nestedUnderlayVisible;
        private Tween _colorTween;
        private Tween _outlineFlashTween;
        private Sequence _punchSequence;
        private static readonly Color TrayFullOutlineColor = new Color(1f, 0.22f, 0.22f, 1f);
        private const float TrayFullOutlineFlashDuration = 0.32f;
        private float _spawnScale = 1f;
        private float _punchScale = 1f;
        private bool _hasColorOverride;
        private Color _colorOverride;
        private float _colorBlend = 1f;
        private bool _pendingRespawnAfterExit;

        private ExitInfo _pendingExitInfo;
        private Action<Gecko, ExitInfo> _pendingExitCallback;

        /// <summary>Model tắc kè mà view này đang hiển thị.</summary>
        public Gecko Gecko => _gecko;

        /// <summary>Số khớp hiện đang hiển thị của tắc kè (0 là đầu).</summary>
        public int JointCount => _jointCount;

        /// <summary>Đúng nếu tắc kè đang được kéo / trượt / nắn / chui lỗ / rung / nhấc / xuất hiện (GameplayController chờ hết mới kiểm kết thúc).</summary>
        public bool IsAnimating =>
            _exiting
            || _removing
            || _dragging
            || _settling
            || Mathf.Abs(_offset) > SettleEpsilon
            || IsTweenActive(_shakeTween)
            || IsTweenActive(_liftTween)
            || IsTweenActive(_spawnTween)
            || IsTweenActive(_remoteExitSequence)
            || IsTweenActive(_removeSequence);

        /// <summary>Đúng nếu tắc kè đang chạy hoạt ảnh chui vào lỗ.</summary>
        public bool IsExiting => _exiting;

        /// <summary>Đang hiện màu ghi đè che màu thật (tắc kè ẩn màu): ô sàn bên dưới không được lộ màu thật.</summary>
        public bool HidesColor => _hasColorOverride && _colorBlend < 0.5f;

        /// <summary>Ước lượng thời gian (giây) để tắc kè có <paramref name="cellCount"/> đốt chui hết vào lỗ.</summary>
        public static float EstimateExitDuration(int cellCount)
        {
            int count = Mathf.Max(1, cellCount);
            return Mathf.Clamp((count + ExitDepthTravel) / ExitCrawlSpeed, 0.14f, ExitMaxDuration);
        }

        /// <summary>Đặt hệ số cao độ theo chuỗi combo cho chuỗi tiếng "bụp" chui lỗ hiện tại (1 = ngoài combo).</summary>
        public void SetExitComboPitch(float pitchScale)
        {
            _exitComboPitch = pitchScale > 0f ? pitchScale : 1f;
        }

        /// <summary>Bật / tắt viền chọn cho toàn bộ skin của tắc kè (dùng khi gợi ý mục tiêu hoặc hiệu ứng booster).</summary>
        public void SetSelectOutline(bool on)
        {
            SetAllSkinsSelectOutline(on);
        }

        /// <summary>Skin hiển thị thân tắc kè của view này (dùng để đồng bộ tư thế khi bàn giao từ skin phụ).</summary>
        internal GeckoSkin Skin => skin;

        /// <summary>Lấy vị trí thế giới hiện tại của khớp thứ <paramref name="index"/> (0 là đầu).</summary>
        public Vector3 GetJointPosition(int index)
        {
            if (_jointCount <= 0)
            {
                return transform.position;
            }

            int clamped = Mathf.Clamp(index, 0, _jointCount - 1);
            Transform joint = GetPartTransform(clamped);
            if (joint != null)
            {
                return joint.position;
            }

            if (_gecko != null && _board != null && _gecko.Cells.Count > 0)
            {
                int cellIdx = Mathf.Clamp(index, 0, _gecko.Cells.Count - 1);
                return _board.CellToWorld(_gecko.Cells[cellIdx], BoardView.GeckoY);
            }

            return transform.position;
        }

        /// <summary>
        /// Khởi tạo hoặc tái sử dụng view cho <paramref name="gecko"/> với bảng màu và <see cref="BoardView"/>.
        /// </summary>
        public void Init(Gecko gecko, Color[] palette, BoardView board)
        {
            KillAllTweens();

            _gecko = gecko;
            _palette = palette;
            _board = board;
            _soloHeadAtEnd = false;
            _isLifted = false;
            SetAllSkinsSelectOutline(false);
            SetAllSkinsSelectOutlineColor(Color.white);
            _exiting = false;
            _isPartialExit = false;
            _dragging = false;
            ClearPreview();
            _settling = false;
            _interpWorldPoints.Clear();
            ClearAllSkinsRailSlice();
            _hasColorOverride = false;
            _isFrozen = false;
            _eyesLocked = false;
            _exitComboPitch = 1f;
            SetAllSkinsFrozenPose(false);
            SetAllSkinsEyesClosed(false, 0f);
            SetAllSkinsMouthOpen(false);
            SetNestedColor(null);
            _colorBlend = 1f;
            _punchScale = 1f;
            _pendingRespawnAfterExit = false;

            if (segmentTemplate != null && segmentTemplate.transform.IsChildOf(transform))
            {
                segmentTemplate.gameObject.SetActive(false);
            }

            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (_gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                HideAllParts();
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            Refresh();
        }

        /// <summary>
        /// Đặt lại ngay lập tức đường đi, vị trí, kích thước và màu các khớp theo trạng thái hiện tại của model.
        /// </summary>
        public void Refresh()
        {
            if (_gecko == null || _board == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                HideAllParts();
                gameObject.SetActive(false);
                return;
            }

            List<Cell> cells = _gecko.Cells;
            int count = cells.Count;
            int neededSegments = count - 1;
            EnsureSegmentPool(neededSegments);

            float cellSize = _board.CellSize;
            bool useSkin = skin != null;

            _baseScales.Clear();
            _baseScales.Add(cellSize * HeadScaleRatio);

            if (head != null)
            {
                head.gameObject.SetActive(true);
                head.localScale = Vector3.one * _baseScales[0];

                if (headRenderer != null)
                {
                    headRenderer.enabled = !useSkin;
                }

                if (useSkin)
                {
                    DisableHeadPlaceholderChildren();
                }
            }

            _activeSegmentCount = neededSegments;
            for (int i = 0; i < _segmentPool.Count; i++)
            {
                Renderer seg = _segmentPool[i];
                if (seg == null)
                {
                    continue;
                }

                if (i < neededSegments)
                {
                    int cellIndex = i + 1;
                    bool isTail = cellIndex == count - 1;
                    float scale = cellSize * (isTail ? TailScaleRatio : BodyScaleRatio);
                    _baseScales.Add(scale);

                    seg.gameObject.SetActive(true);
                    seg.enabled = !useSkin;
                    seg.transform.localRotation = Quaternion.identity;
                    seg.transform.localScale = Vector3.one * scale;
                }
                else
                {
                    seg.gameObject.SetActive(false);
                }
            }

            _dragging = false;
            ClearPreview();
            _settling = false;
            _interpWorldPoints.Clear();
            ClearAllSkinsRailSlice();
            _jointCount = count;
            ResetPathToCells();
            ApplyPathJoints();

            if (useSkin)
            {
                BindSkins(cellSize);
            }
            else
            {
                _activeSkinCount = 0;
                _activeSegments.Clear();
                _activeSegmentColors.Clear();
            }

            ApplyCurrentColors();
        }

        /// <summary>
        /// Dựng sẵn pool đốt thân từ lúc nạp bảng (<see cref="BoardView.Init"/>) cho view phụ để không gọi <c>Instantiate</c> lúc chơi.
        /// </summary>
        internal void PrewarmSegments(int needed)
        {
            if (segmentTemplate != null && segmentTemplate.transform.IsChildOf(transform))
            {
                segmentTemplate.gameObject.SetActive(false);
            }

            EnsureSegmentPool(needed);
        }

        /// <summary>
        /// Dựng sẵn pool <see cref="GeckoSkin"/> phụ từ lúc nạp bảng (<see cref="BoardView.Init"/>) cho tắc kè dính nối đuôi
        /// nhiều đoạn để không gọi <c>Instantiate</c> lúc đang chơi.
        /// </summary>
        internal void PrewarmExtraSkins(int neededExtra, GeckoSkin skinTemplate)
        {
            if (skin == null || skinTemplate == null || neededExtra <= 0)
            {
                return;
            }

            Transform skinParent = skin.transform.parent != null ? skin.transform.parent : transform;
            while (_extraSkins.Count < neededExtra)
            {
                GeckoSkin extra = Instantiate(skinTemplate, skinParent);
                extra.transform.localPosition = skin.transform.localPosition;
                extra.transform.localRotation = skin.transform.localRotation;
                extra.transform.localScale = skin.transform.localScale;
                extra.SetActiveCount(0);
                extra.SetVisible(false);
                extra.gameObject.SetActive(false);
                _extraSkins.Add(extra);
            }
        }

        /// <summary>
        /// Bật view phụ hiển thị lớp trong đứng yên tại đúng các ô trước khi chui lỗ, đầy đủ đầu / mắt / chân / mũi tên
        /// và dải lưng màu lớp kế tiếp nếu còn.
        /// </summary>
        internal void ShowAsNestedUnderlay(Gecko gecko, Color[] palette, BoardView board, Color? nextStripeColor, bool frozen, Color? nextStripeColor2 = null)
        {
            KillAllTweens();

            _gecko = gecko;
            _palette = palette;
            _board = board;
            _soloHeadAtEnd = false;
            _isLifted = false;
            SetAllSkinsSelectOutline(false);
            SetAllSkinsSelectOutlineColor(Color.white);
            _exiting = false;
            _isPartialExit = false;
            _dragging = false;
            ClearPreview();
            _settling = false;
            _interpWorldPoints.Clear();
            ClearAllSkinsRailSlice();
            _hasColorOverride = false;
            _isFrozen = frozen;
            _eyesLocked = false;
            _exitComboPitch = 1f;
            _colorBlend = 1f;
            _spawnScale = 1f;
            _punchScale = 1f;
            _pendingRespawnAfterExit = false;

            if (segmentTemplate != null && segmentTemplate.transform.IsChildOf(transform))
            {
                segmentTemplate.gameObject.SetActive(false);
            }

            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (_gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                HideAllParts();
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            Refresh();
            SetAllSkinsFrozenPose(frozen);
            SetAllSkinsMouthOpen(false);
            SetEyesClosed(false, 0f);
            SetNestedColor(nextStripeColor, nextStripeColor2);
        }

        /// <summary>
        /// Cập nhật lại vị trí và tỷ lệ khi bố cục màn hình thay đổi (bỏ qua phần thân đang chui lỗ, vẫn cập nhật skin phụ nếu có).
        /// </summary>
        public void RefreshLayout()
        {
            if (_exiting)
            {
                _nestedUnderlay?.RefreshLayout();
                return;
            }

            if (_gecko == null || _gecko.IsGone)
            {
                return;
            }

            Refresh();
        }

        /// <summary>
        /// Bắt đầu kéo đầu <paramref name="end"/>: đầu xuất phát từ vị trí hiện tại, các đốt giữ vị trí hiện tại rồi đuổi mượt.
        /// </summary>
        public void BeginDrag(GeckoEnd end)
        {
            if (_gecko == null || _board == null || _exiting || _jointCount <= 0)
            {
                return;
            }

            KillTween(ref _spawnTween);
            _spawnScale = 1f;

            _dragEnd = end;
            if (_settling || _path.Count == 0)
            {
                _settling = false;
                ResetPathToCells();
            }

            ClearPreview();
            _dragFingerDir = Vector3.zero;
            _hasLastDragFinger = false;
            _dragging = true;
        }

        /// <summary>
        /// Cập nhật vị trí ngón tay khi kéo (chuẩn Gecko Out): bám 1:1 dọc đường Bezier của các ô mở hợp lệ,
        /// bỏ qua lực tỳ ngang vào tường/vật cản và dẫn đuôi mượt đúng hướng khi lùi.
        /// </summary>
        public void UpdateDrag(Vector3 fingerWorld, float limitN, float limitE, float limitS, float limitW)
        {
            if (!_dragging || _board == null || _gecko == null || _gecko.Cells.Count == 0)
            {
                return;
            }

            float cellSize = _board.CellSize;
            Cell endCell = _gecko.EndCell(_dragEnd);
            Vector3 center = CellToLocal(endCell);
            Vector3 finger = transform.parent != null ? transform.parent.InverseTransformPoint(fingerWorld) : fingerWorld;
            if (_hasLastDragFinger)
            {
                Vector3 delta = finger - _lastDragFingerLocal;
                delta.y = 0f;
                if (delta.sqrMagnitude > 1e-6f)
                {
                    _dragFingerDir = delta.normalized;
                }
            }

            _lastDragFingerLocal = finger;
            _hasLastDragFinger = true;

            float dx = (finger.x - center.x) / cellSize;
            float dz = (finger.z - center.z) / cellSize;
            float absX = Mathf.Abs(dx);
            float absZ = Mathf.Abs(dz);

            float limitX = dx >= 0f ? limitE : limitW;
            float limitZ = dz >= 0f ? limitN : limitS;

            List<Cell> cells = _gecko.Cells;
            bool hasNeck = cells.Count >= 2;
            Cell neckCell = hasNeck ? EndOrderedCell(cells, 1) : default;
            int stepX = dx >= 0f ? 1 : -1;
            int stepZ = dz >= 0f ? -1 : 1;
            bool xIsNeck = hasNeck && endCell.R == neckCell.R && (endCell.C + stepX) == neckCell.C;
            bool zIsNeck = hasNeck && endCell.C == neckCell.C && (endCell.R + stepZ) == neckCell.R;
            float currentBackOffset = _dragEnd == GeckoEnd.Head ? _offset : -_offset;

            if (currentBackOffset > 0.02f)
            {
                if (xIsNeck)
                {
                    limitX = Mathf.Max(limitX, 0.5f);
                }
                else if (zIsNeck)
                {
                    limitZ = Mathf.Max(limitZ, 0.5f);
                }
            }

            bool xOpen = limitX > 0.2f;
            bool zOpen = limitZ > 0.2f;

            // Chỉ bám theo trục đi được (mở); khi ngón tay tỳ vào mép tường/rắn khác thì bỏ qua trục bị chặn.
            bool chooseX;
            if (currentBackOffset > 0.02f && xIsNeck && absX > 0.02f && absZ < 0.5f)
            {
                chooseX = true;
            }
            else if (currentBackOffset > 0.02f && zIsNeck && absZ > 0.02f && absX < 0.5f)
            {
                chooseX = false;
            }
            else if (xOpen && !zOpen && absX > 0.02f)
            {
                chooseX = true;
            }
            else if (zOpen && !xOpen && absZ > 0.02f)
            {
                chooseX = false;
            }
            else if (!xOpen && !zOpen)
            {
                _backAlongRailTarget = 0f;
                _previewLeadTarget = 0f;
                return;
            }
            else if (_hasPreview && _previewLead > 0.02f && _previewEnd == _dragEnd)
            {
                Vector3 prevDir = _previewLocal - center;
                bool previewIsX = Mathf.Abs(prevDir.x) >= Mathf.Abs(prevDir.z);
                chooseX = previewIsX ? (absX * 1.2f >= absZ) : (absX > absZ * 1.2f);
            }
            else
            {
                chooseX = absX >= absZ;
            }

            int dr;
            int dc;
            float rawPull;
            float limit;
            if (chooseX)
            {
                dc = stepX;
                dr = 0;
                rawPull = absX;
                limit = limitX;
            }
            else
            {
                dr = stepZ;
                dc = 0;
                rawPull = absZ;
                limit = limitZ;
            }

            if (rawPull <= 0.02f || limit <= 0.2f)
            {
                _backAlongRailTarget = 0f;
                _previewLeadTarget = 0f;
                return;
            }

            Cell pullCell = new Cell(endCell.R + dr, endCell.C + dc);
            bool isNeck = hasNeck && pullCell == neckCell;
            if (isNeck)
            {
                if (currentBackOffset > 0.02f)
                {
                    // Đang hoàn tất bước trượt vào ô hiện tại (0.50 → 0.00): bám đúng 1:1 theo tay.
                    _previewLeadTarget = 0f;
                    _backAlongRailTarget = Mathf.Clamp(rawPull, 0f, 0.5f);
                    return;
                }

                // Chủ động đẩy lùi: xem trước đúng ô lùi hợp lệ ở đầu đối diện trên đường Bezier.
                _backAlongRailTarget = 0f;
                if (TryResolveReverseCell(out Cell reverseCell))
                {
                    GeckoEnd otherEnd = _dragEnd == GeckoEnd.Head ? GeckoEnd.Tail : GeckoEnd.Head;
                    Vector3 reverseLocal = CellToLocal(reverseCell);
                    SetPreviewTarget(otherEnd, reverseLocal, Mathf.Clamp(rawPull, 0f, limit));
                }
                else
                {
                    _previewLeadTarget = 0f;
                }

                return;
            }

            _backAlongRailTarget = 0f;
            SetPreviewTarget(_dragEnd, CellToLocal(pullCell), Mathf.Clamp(rawPull, 0f, limit));
        }

        private void SetPreviewTarget(GeckoEnd previewEnd, Vector3 previewLocal, float targetLead)
        {
            if (!_hasPreview || _previewLead <= 0.015f)
            {
                _hasPreview = true;
                _previewEnd = previewEnd;
                _previewLocal = previewLocal;
                _previewLeadTarget = targetLead;
            }
            else if (_previewEnd == previewEnd && SamePoint(_previewLocal, previewLocal))
            {
                _previewLeadTarget = targetLead;
            }
            else
            {
                _previewLeadTarget = 0f;
            }
        }

        /// <summary>Thả tay: đưa target về đúng ô lưới để <c>interpolatedPointsWorld</c> tự nắn mượt gọn vào ô.</summary>
        public void EndDrag()
        {
            if (!_dragging)
            {
                return;
            }

            _dragging = false;
            _backAlongRailTarget = 0f;
            _previewLeadTarget = 0f;
            if (_exiting || _gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                return;
            }

            if (_gecko.Cells.Count != _jointCount || _path.Count == 0)
            {
                Refresh();
            }
        }

        /// <summary>
        /// Model vừa tiến 1 ô ở đầu <paramref name="end"/>. Đang kéo thì vết đã tự theo tay nên bỏ qua; ngược lại chèn ô mới vào
        /// đường đi và bù độ lệch để hình liền mạch, thân sẽ tự trượt tới vị trí mới.
        /// </summary>
        public void PlayStep(GeckoEnd end)
        {
            if (_gecko == null || _board == null || _gecko.IsGone || _gecko.Cells.Count == 0 || _exiting)
            {
                return;
            }

            List<Cell> cells = _gecko.Cells;
            int count = cells.Count;
            if (!gameObject.activeInHierarchy || count != _jointCount || count < 1 || _path.Count == 0)
            {
                Refresh();
                return;
            }

            if (_settling)
            {
                // Bước mới giữa lúc đang nắn: lấy vị trí hiện tại làm điểm bắt đầu nắn tới ô mới.
                CaptureJointPositions(_settleFrom);
                ResetPathToCells();
                _settleTime = 0f;
                return;
            }

            if (end == GeckoEnd.Head)
            {
                if (count >= 2 && !SamePoint(PathAt(_headIndex), CellToLocal(cells[1])))
                {
                    Refresh();
                    return;
                }

                Vector3 newHead = CellToLocal(cells[0]);
                bool matchesPreview = _hasPreview && _previewEnd == GeckoEnd.Head && SamePoint(_previewLocal, newHead);
                float carriedPreview = matchesPreview ? _previewLead : 0f;
                ClearPreview();

                if (_headIndex > 0 && SamePoint(_path[_headIndex - 1], newHead))
                {
                    _headIndex -= 1;
                    _offset = matchesPreview ? (1f - carriedPreview) : (_offset + 1f);
                }
                else
                {
                    if (_headIndex > 0)
                    {
                        _path.RemoveRange(0, _headIndex);
                        _headIndex = 0;
                    }

                    if (_offset < 0f)
                    {
                        _offset = 0f;
                    }

                    _path.Insert(0, newHead);
                    _offset = matchesPreview ? (1f - carriedPreview) : (_offset + 1f);
                }
            }
            else
            {
                int oldTailIndex = _headIndex + count - 1;
                if (count >= 2 && !SamePoint(PathAt(oldTailIndex), CellToLocal(cells[count - 2])))
                {
                    Refresh();
                    return;
                }

                Vector3 newTail = CellToLocal(cells[count - 1]);
                bool matchesPreview = _hasPreview && _previewEnd == GeckoEnd.Tail && SamePoint(_previewLocal, newTail);
                float carriedPreview = matchesPreview ? _previewLead : 0f;
                ClearPreview();

                int nextTailSlot = oldTailIndex + 1;
                if (nextTailSlot < _path.Count && SamePoint(_path[nextTailSlot], newTail))
                {
                    _headIndex += 1;
                    _offset = matchesPreview ? -(1f - carriedPreview) : (_offset - 1f);
                }
                else
                {
                    int keep = oldTailIndex + 1;
                    if (_path.Count > keep)
                    {
                        _path.RemoveRange(keep, _path.Count - keep);
                    }

                    if (_offset > 0f)
                    {
                        _offset = 0f;
                    }

                    _path.Add(newTail);
                    _headIndex += 1;
                    _offset = matchesPreview ? -(1f - carriedPreview) : (_offset - 1f);
                }
            }

            TrimPath();
        }

        /// <summary>
        /// Chui vào lỗ theo đúng đường thân đang nằm (kể cả đường cong khi đang kéo): cả thân trượt về phía lỗ,
        /// từng đốt hạ xuống khi qua miệng lỗ. Phần còn lại trượt tới đúng ô mới của model.
        /// </summary>
        public void PlayExit(ExitInfo info, Action<Gecko, ExitInfo> onComplete)
        {
            if (_gecko == null || _board == null)
            {
                onComplete?.Invoke(_gecko, info);
                return;
            }

            KillTween(ref _shakeTween);
            KillTween(ref _liftTween);
            KillTween(ref _exitTween);
            KillSequence(ref _remoteExitSequence);
            KillSequence(ref _removeSequence);
            KillTween(ref _spawnTween);
            ReleaseNestedUnderlay();
            _removing = false;
            _isRemoteExit = false;
            _remoteExitScale = 1f;
            _remoteExitLift = 0f;
            _hasNestedReveal = false;
            _pendingNestedColor = null;
            _pendingNestedColor2 = null;
            _nestedUnderlayVisible = false;
            _spawnScale = 1f;

            int exitCount = info.Cells != null ? Mathf.Min(info.Cells.Length, _jointCount) : 0;
            if (exitCount <= 0 || _jointCount <= 0)
            {
                _dragging = false;
                _settling = false;
                FinishExitVisual(info, onComplete);
                return;
            }

            // Khi lỗ không kề đầu mút (booster Chui lỗ từ xa): nảy lên rồi thu nhỏ biến mất tại chỗ thay vì kéo dài thân qua bàn.
            if (info.Cells != null && info.Cells.Length > 0)
            {
                int manhattan = Mathf.Abs(info.HoleCell.R - info.Cells[0].R) + Mathf.Abs(info.HoleCell.C - info.Cells[0].C);
                if (manhattan > 1)
                {
                    PlayRemoteExit(info, exitCount, onComplete);
                    return;
                }
            }

            // Đường đi = vị trí thật hiện tại của các khớp (đầu → đuôi), lỗ nối vào phía chui.
            CaptureJointPositions(_settleFrom);
            _exitVisualStart.Clear();
            _exitVisualStart.AddRange(_settleFrom);
            _path.Clear();
            _path.AddRange(_settleFrom);
            _dragging = false;
            ClearPreview();
            _settling = false;
            _interpWorldPoints.Clear();
            ClearAllSkinsRailSlice();

            Vector3 holeLocal = CellToLocal(info.HoleCell);
            if (info.End == GeckoEnd.Head)
            {
                _path.Insert(0, holeLocal);
                _headIndex = 1;
                _exitHoleIndex = 0;
                _exitTo = -exitCount;
            }
            else
            {
                _path.Add(holeLocal);
                _headIndex = 0;
                _exitHoleIndex = _path.Count - 1;
                _exitTo = exitCount;
            }

            _exitFrom = 0f;
            _offset = 0f;
            _exiting = true;
            SetAllSkinsSelectOutline(false);
            _exitEnd = info.End;
            _isPartialExit = exitCount < _jointCount
                && _activeSkinCount > 1
                && _activeSegments.Count == _activeSkinCount;
            if (_isPartialExit)
            {
                if (info.End == GeckoEnd.Head)
                {
                    _exitingSegIndex = 0;
                    _exitNeighborSegIndex = 1;
                    _exitStartJoint = 0;
                    _exitEndJoint = exitCount - 1;
                    _exitTailJointIndex = exitCount - 1;
                }
                else
                {
                    _exitingSegIndex = _activeSkinCount - 1;
                    _exitNeighborSegIndex = _activeSkinCount - 2;
                    _exitStartJoint = _jointCount - exitCount;
                    _exitEndJoint = _jointCount - 1;
                    _exitTailJointIndex = _jointCount - exitCount;
                }
            }
            else if (exitCount == _jointCount)
            {
                _exitTo += Mathf.Sign(_exitTo) * ExitDepthTravel;
            }

            _exitProgress = 0f;
            _divePopTotal = exitCount;
            _divePopPlayed = 0;
            _pendingExitInfo = info;
            _pendingExitCallback = onComplete;

            StartExitTween();
        }

        /// <summary>
        /// Hiệu ứng biến mất tại chỗ khi tắc kè bị xóa trực tiếp khỏi bảng (booster Xóa màu):
        /// punch scale nhỏ rồi thu về 0 (~0,25 s) rồi ẩn và trả trạng thái pool như khi rời bảng hẳn.
        /// </summary>
        public void PlayRemove()
        {
            KillTween(ref _shakeTween);
            KillTween(ref _liftTween);
            KillTween(ref _exitTween);
            KillSequence(ref _remoteExitSequence);
            KillSequence(ref _removeSequence);
            KillTween(ref _spawnTween);
            KillSequence(ref _punchSequence);
            ReleaseNestedUnderlay();

            _dragging = false;
            ClearPreview();
            _settling = false;
            _exiting = false;
            _isRemoteExit = false;
            _isPartialExit = false;
            _pendingExitCallback = null;
            SetAllSkinsSelectOutline(false);
            SetAllSkinsMouthOpen(false);

            if (!gameObject.activeInHierarchy || _jointCount <= 0)
            {
                _removing = false;
                _spawnScale = 1f;
                HideAllParts();
                gameObject.SetActive(false);
                return;
            }

            _removing = true;
            _spawnScale = 1f;
            _punchScale = 1f;

            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => _spawnScale, v => _spawnScale = v, RemovePunchScale, RemoveGrowDuration).SetEase(Ease.OutQuad));
            seq.Append(DOTween.To(() => _spawnScale, v => _spawnScale = v, 0f, RemoveShrinkDuration).SetEase(Ease.InBack));
            seq.SetLink(gameObject);
            seq.OnUpdate(ApplyPathJoints);
            seq.OnComplete(() =>
            {
                if (_removeSequence == seq)
                {
                    _removeSequence = null;
                }

                _removing = false;
                _spawnScale = 1f;
                if (this != null)
                {
                    HideAllParts();
                    gameObject.SetActive(false);
                }
            });
            seq.OnKill(() =>
            {
                if (_removeSequence == seq)
                {
                    _removeSequence = null;
                    _removing = false;
                    _spawnScale = 1f;
                }
            });

            _removeSequence = seq;
        }

        private void PlayRemoteExit(ExitInfo info, int exitCount, Action<Gecko, ExitInfo> onComplete)
        {
            CaptureJointPositions(_settleFrom);
            _exitVisualStart.Clear();
            _exitVisualStart.AddRange(_settleFrom);
            _dragging = false;
            ClearPreview();
            _settling = false;
            _interpWorldPoints.Clear();
            ClearAllSkinsRailSlice();
            SetAllSkinsSelectOutline(false);

            _exiting = true;
            _isRemoteExit = true;
            _exitEnd = info.End;
            _isPartialExit = exitCount < _jointCount;
            if (_isPartialExit)
            {
                if (info.End == GeckoEnd.Head)
                {
                    _remoteExitStartJoint = 0;
                    _remoteExitEndJoint = exitCount - 1;
                }
                else
                {
                    _remoteExitStartJoint = _jointCount - exitCount;
                    _remoteExitEndJoint = _jointCount - 1;
                }
            }
            else
            {
                _remoteExitStartJoint = 0;
                _remoteExitEndJoint = _jointCount - 1;
            }

            _pendingExitInfo = info;
            _pendingExitCallback = onComplete;
            _remoteExitScale = 1f;
            _remoteExitLift = 0f;

            if (!gameObject.activeInHierarchy)
            {
                Action<Gecko, ExitInfo> callback = _pendingExitCallback;
                _pendingExitCallback = null;
                _exiting = false;
                FinishExitVisual(info, callback);
                return;
            }

            AudioManager.PlayPitched(SoundId.HoleDive, _exitComboPitch);

            float cellSize = _board != null ? _board.CellSize : 1f;
            float peakLift = RemoteExitLiftCells * cellSize;
            float endLift = 0.1f * cellSize;

            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => _remoteExitScale, v => _remoteExitScale = v, RemoteExitPunchScale, RemoteExitGrowDuration).SetEase(Ease.OutQuad));
            seq.Join(DOTween.To(() => _remoteExitLift, v => _remoteExitLift = v, peakLift, RemoteExitGrowDuration).SetEase(Ease.OutQuad));
            seq.Append(DOTween.To(() => _remoteExitScale, v => _remoteExitScale = v, 0f, RemoteExitShrinkDuration).SetEase(Ease.InBack));
            seq.Join(DOTween.To(() => _remoteExitLift, v => _remoteExitLift = v, endLift, RemoteExitShrinkDuration).SetEase(Ease.InQuad));
            seq.SetLink(gameObject);
            seq.OnUpdate(ApplyRemoteExitPose);
            seq.OnComplete(() =>
            {
                Action<Gecko, ExitInfo> callback = _pendingExitCallback;
                ExitInfo completedInfo = _pendingExitInfo;
                _pendingExitCallback = null;

                if (_remoteExitSequence == seq)
                {
                    _remoteExitSequence = null;
                }

                _exiting = false;
                FinishExitVisual(completedInfo, callback);
            });
            seq.OnKill(() =>
            {
                if (_remoteExitSequence == seq)
                {
                    _remoteExitSequence = null;
                    _pendingExitCallback = null;
                    _exiting = false;
                    _isRemoteExit = false;
                    _isPartialExit = false;
                    _remoteExitScale = 1f;
                    _remoteExitLift = 0f;
                    _hasNestedReveal = false;
                    _pendingNestedColor = null;
                    _pendingNestedColor2 = null;
                    _nestedUnderlayVisible = false;
                    ReleaseNestedUnderlay();
                    SetAllSkinsJointHeightReference(null);
                }
            });

            _remoteExitSequence = seq;
        }

        private void ApplyRemoteExitPose()
        {
            if (_board == null || _jointCount <= 0 || _exitVisualStart.Count < _jointCount)
            {
                return;
            }

            for (int i = 0; i < _jointCount; i++)
            {
                Vector3 pos = _exitVisualStart[i];
                float scale = 1f;
                if (i >= _remoteExitStartJoint && i <= _remoteExitEndJoint)
                {
                    pos.y += _remoteExitLift;
                    scale = _remoteExitScale;
                }

                SetJoint(i, pos, scale);
            }

            UpdateHeadRotation();
        }

        /// <summary>Rung ngang nhẹ khi bước kéo bị chặn bởi lỗ / khay / cơ chế.</summary>
        public void Shake()
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            KillTween(ref _liftTween);
            KillTween(ref _shakeTween);

            transform.localPosition = new Vector3(0f, _isLifted ? LiftHeight : 0f, 0f);

            Tween shake = transform
                .DOPunchPosition(new Vector3(ShakeStrength, 0f, 0f), ShakeDuration, 10, 1f)
                .SetLink(gameObject);

            _shakeTween = shake;
            shake.OnKill(() =>
            {
                if (_shakeTween == shake)
                {
                    _shakeTween = null;
                }

                if (this != null)
                {
                    transform.localPosition = new Vector3(0f, _isLifted ? LiftHeight : 0f, 0f);
                }
            });
        }

        /// <summary>Nhấc tắc kè lên theo trục Y khi đang giữ tay, hoặc hạ về 0 khi thả; khi nhấc thì mở miệng ở đầu được nắm.</summary>
        public void Lift(bool lifted, GeckoEnd end = GeckoEnd.Head)
        {
            _isLifted = lifted;
            float targetY = _isLifted ? LiftHeight : 0f;

            KillTween(ref _shakeTween);
            KillTween(ref _liftTween);

            SetAllSkinsSelectOutline(_isLifted && !_exiting);

            if (!gameObject.activeInHierarchy)
            {
                SetAllSkinsMouthOpen(false);
                transform.localPosition = new Vector3(0f, targetY, 0f);
                return;
            }

            float duration = _isLifted ? LiftUpDuration : LiftDropDuration;
            Ease ease = _isLifted ? Ease.OutBack : Ease.OutBounce;

            Tween lift = transform
                .DOLocalMoveY(targetY, duration)
                .SetEase(ease)
                .SetLink(gameObject);

            _liftTween = lift;
            lift.OnKill(() =>
            {
                if (_liftTween == lift)
                {
                    _liftTween = null;
                }

                if (this != null)
                {
                    transform.localPosition = new Vector3(0f, _isLifted ? LiftHeight : 0f, 0f);
                }
            });

            if (_isLifted && !_exiting)
            {
                PlayPunch(GrabPunchScale);
                SetAllSkinsMouthOpen(false);
                GetSkinForEnd(end)?.SetMouthOpen(true);
            }
            else
            {
                SetAllSkinsMouthOpen(false);
            }
        }

        /// <summary>Hoạt ảnh xuất hiện khi tắc kè vừa được sinh ra giữa ván: nở từ 0 lên 1 (OutBack, 0,3 giây).</summary>
        public void PlaySpawn()
        {
            if (_gecko == null || _board == null || _jointCount <= 0)
            {
                return;
            }

            KillTween(ref _spawnTween);

            if (!gameObject.activeInHierarchy)
            {
                _spawnScale = 1f;
                ApplyPathJoints();
                return;
            }

            _spawnScale = 0f;
            ApplyPathJoints();

            Tween tween = DOTween
                .To(() => _spawnScale, v => _spawnScale = v, 1f, SpawnDuration)
                .SetEase(Ease.OutBack)
                .SetLink(gameObject);

            _spawnTween = tween;
            tween.OnUpdate(ApplyPathJoints);
            tween.OnKill(() =>
            {
                if (_spawnTween == tween)
                {
                    _spawnTween = null;
                }

                _spawnScale = 1f;
                if (this != null && gameObject.activeInHierarchy && _gecko != null && !_gecko.IsGone && _jointCount > 0)
                {
                    ApplyPathJoints();
                }
            });
        }

        /// <summary>
        /// Ghi đè màu hiển thị toàn thân (dùng cho cơ chế giấu màu), không làm thay đổi màu thật trong model.
        /// </summary>
        public void SetDisplayColor(Color color)
        {
            KillTween(ref _colorTween);
            _hasColorOverride = true;
            _colorOverride = color;
            _colorBlend = 0f;
            ApplyCurrentColors();
        }

        /// <summary>
        /// Gỡ màu hiển thị ghi đè và trả về màu thật của model; nếu <paramref name="transitionDuration"/> &gt; 0 sẽ tween màu mượt.
        /// </summary>
        public void ClearDisplayColor(float transitionDuration = 0f)
        {
            KillTween(ref _colorTween);

            if (!_hasColorOverride)
            {
                ApplyCurrentColors();
                return;
            }

            if (transitionDuration <= 0f || !gameObject.activeInHierarchy)
            {
                _hasColorOverride = false;
                _colorBlend = 1f;
                ApplyCurrentColors();
                return;
            }

            _colorBlend = 0f;
            Tween tween = null;
            tween = DOTween
                .To(() => _colorBlend, v =>
                {
                    _colorBlend = v;
                    ApplyCurrentColors();
                }, 1f, transitionDuration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (_colorTween == tween)
                    {
                        _colorTween = null;
                    }

                    _hasColorOverride = false;
                    _colorBlend = 1f;
                    if (this != null && _gecko != null && !_gecko.IsGone)
                    {
                        ApplyCurrentColors();
                    }
                })
                .OnKill(() =>
                {
                    if (_colorTween == tween)
                    {
                        _colorTween = null;
                    }
                });

            _colorTween = tween;
        }

        /// <summary>Pha màu lạnh của da và dải lưng khi còn băng.</summary>
        public void SetFrozen(bool frozen)
        {
            _isFrozen = frozen;
            SetAllSkinsFrozenPose(frozen);
            SetNestedColor(_nestedColor, _nestedColor2);
            ApplyCurrentColors();
        }

        /// <summary>Nhắm hoặc mở mắt tắc kè (tắc kè bị khóa nhắm mắt, mở khóa thì mở lại; đầu ở khớp giữa chuỗi nối đuôi vẫn nhắm).</summary>
        public void SetEyesClosed(bool closed, float duration = 0f)
        {
            _eyesLocked = closed;
            SetAllSkinsEyesClosed(closed, duration);
        }

        /// <summary>
        /// Đổi hoặc ẩn màu dải lưng (<paramref name="color"/> = lớp kế tiếp). <paramref name="inner"/> = lớp sau nữa
        /// (tắc kè ≥ 3 màu): vẽ thêm dải nhỏ phía đuôi nằm trong dải lưng.
        /// </summary>
        public void SetNestedColor(Color? color, Color? inner = null)
        {
            _nestedColor = color;
            _nestedColor2 = color.HasValue ? inner : null;
            Color? tinted = color.HasValue ? TintFrozen(color.Value) : (Color?)null;
            Color? tinted2 = _nestedColor2.HasValue ? TintFrozen(_nestedColor2.Value) : (Color?)null;
            if (_activeSkinCount > 1)
            {
                for (int s = 0; s < _activeSkinCount; s++)
                {
                    GetSkinAt(s)?.SetNestedColor(tinted, tinted2);
                }
            }
            else if (skin != null)
            {
                skin.SetNestedColor(tinted, tinted2);
            }
        }

        /// <summary>
        /// Hiện ngay lớp trong bên dưới khi con ngoài bắt đầu chui lỗ (đứng yên tại các ô trước khi chui,
        /// có sẵn đầu / mắt / chân / mũi tên và dải lưng màu <paramref name="next"/> nếu còn lớp nữa);
        /// con ngoài trượt đè lên trên rồi bàn giao cho view chính khi chui xong.
        /// </summary>
        public void RevealNested(Color? next, Color? next2 = null)
        {
            if (!_exiting)
            {
                SetNestedColor(next, next2);
                Refresh();
                return;
            }

            _hasNestedReveal = true;
            _pendingNestedColor = next;
            _pendingNestedColor2 = next2;
            _nestedUnderlayVisible = false;

            if (_isRemoteExit)
            {
                return;
            }

            AlignExitPathForNested();
            SetupNestedUnderlay(next, next2);
        }

        /// <summary>Áp lại màu hiển thị hiện tại theo dữ liệu đoạn màu của model (và màu ghi đè nếu có).</summary>
        public void RefreshColors()
        {
            ApplyCurrentColors();
        }

        /// <summary>
        /// Nhấn nhún tỉ lệ thân tắc kè (dùng khi lộ màu thật hoặc bung lớp lồng bên trong).
        /// </summary>
        public void PlayPunch()
        {
            PlayPunch(PunchPeakScale);
        }

        private void PlayPunch(float peakScale)
        {
            if (_gecko == null || _board == null || _jointCount <= 0 || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillSequence(ref _punchSequence);
            _punchScale = 1f;

            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => _punchScale, v => _punchScale = v, peakScale, PunchGrowDuration).SetEase(Ease.OutQuad));
            seq.Append(DOTween.To(() => _punchScale, v => _punchScale = v, 1f, PunchReturnDuration).SetEase(Ease.OutBack));
            seq.SetLink(gameObject);
            seq.OnUpdate(ApplyCurrentJointScales);
            seq.OnKill(() =>
            {
                if (_punchSequence == seq)
                {
                    _punchSequence = null;
                }

                _punchScale = 1f;
                if (this != null && gameObject.activeInHierarchy && _gecko != null && !_gecko.IsGone && _jointCount > 0)
                {
                    ApplyCurrentJointScales();
                }
            });

            _punchSequence = seq;
        }

        /// <summary>
        /// Xử lý khi model hồi lại / thay thế tắc kè tại chỗ (ví dụ lớp bên trong của tắc kè lồng nhau lộ ra):
        /// nếu đang chạy hoạt ảnh chui lỗ thì chờ chui xong rồi dựng lại thân tại chỗ kèm <see cref="PlaySpawn"/>;
        /// ngược lại dựng lại ngay kèm <see cref="PlayPunch"/>.
        /// </summary>
        public void NotifyReplaced()
        {
            if (_gecko == null || _board == null)
            {
                return;
            }

            if (_exiting)
            {
                _pendingRespawnAfterExit = true;
                return;
            }

            Refresh();
            if (_gecko != null && !_gecko.IsGone && _gecko.Cells.Count > 0)
            {
                PlayPunch();
            }
        }

        /// <summary>Hủy toàn bộ tween đang chạy (gọi khi trả về pool, tắt hoặc phá hủy object).</summary>
        public void KillAllTweens()
        {
            _pendingExitCallback = null;
            _exiting = false;
            _isRemoteExit = false;
            _remoteExitScale = 1f;
            _remoteExitLift = 0f;
            _removing = false;
            _isPartialExit = false;
            _pendingRespawnAfterExit = false;
            _hasNestedReveal = false;
            _pendingNestedColor = null;
            _pendingNestedColor2 = null;
            _nestedUnderlayVisible = false;
            _exitFrom = 0f;
            _exitComboPitch = 1f;
            _spawnScale = 1f;
            _punchScale = 1f;
            ReleaseNestedUnderlay();
            SetAllSkinsJointHeightReference(null);
            SetAllSkinsReveal(1f);
            SetAllSkinsMouthOpen(false);
            KillTween(ref _exitTween);
            KillSequence(ref _remoteExitSequence);
            KillSequence(ref _removeSequence);
            KillTween(ref _shakeTween);
            KillTween(ref _liftTween);
            KillTween(ref _spawnTween);
            KillTween(ref _colorTween);
            KillTween(ref _outlineFlashTween);
            KillSequence(ref _punchSequence);
            SetAllSkinsSelectOutlineColor(Color.white);
        }

        private void LateUpdate()
        {
            if (_jointCount <= 0 || _removing || _isRemoteExit)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_exiting)
            {
                // Mốc độ cao = điểm lỗ (không chỉ y thế giới): bảng nghiêng thì y thế giới đổi theo chiều sâu (T-104).
                SetAllSkinsJointHeightReference(transform.TransformPoint(_path[_exitHoleIndex]));

                // Gia tốc lực hút mượt: đầu vào êm rồi tăng tốc hút dứt khoát khi phần đuôi tụt vào lỗ.
                float curvedProgress = Mathf.Lerp(_exitProgress, _exitProgress * _exitProgress, ExitSuctionAccelBlend);
                _offset = Mathf.Lerp(_exitFrom, _exitTo, curvedProgress);
                if (_hasNestedReveal && !_nestedUnderlayVisible && _nestedUnderlay != null && IsReadyToShowNestedUnderlay())
                {
                    _nestedUnderlayVisible = true;
                    _nestedUnderlay.gameObject.SetActive(true);
                }

                ApplyPathJoints();
                PlayDivePops();
            }
            else if (_dragging)
            {
                float targetOffset = _dragEnd == GeckoEnd.Head ? _backAlongRailTarget : -_backAlongRailTarget;
                _offset = GeckoPathMath.Follow(_offset, targetOffset, dt, SnakeMovementSpeed, FollowGain);

                float activePreviewTarget = Mathf.Abs(_offset) <= 0.02f ? _previewLeadTarget : 0f;
                _previewLead = GeckoPathMath.Follow(_previewLead, activePreviewTarget, dt, SnakeMovementSpeed, FollowGain * 1.25f);
                if (_hasPreview && _previewLead <= 0.0005f && activePreviewTarget <= 0.0005f)
                {
                    _hasPreview = false;
                    _previewLead = 0f;
                }

                ApplyPathJoints(dt, snapDense: false, DragPointsSmoothSpeed);
            }
            else if (_settling)
            {
                ClearPreview();
                ClearAllSkinsRailSlice();
                UpdateSettle(dt);
            }
            else if (_path.Count > 0)
            {
                _offset = GeckoPathMath.Follow(_offset, 0f, dt, SnakeMovementSpeed, FollowGain);
                if (_hasPreview)
                {
                    _previewLead = GeckoPathMath.Follow(_previewLead, 0f, dt, SnakeMovementSpeed, FollowGain);
                    if (_previewLead <= 0.0005f)
                    {
                        _hasPreview = false;
                        _previewLead = 0f;
                    }
                }

                ApplyPathJoints(dt, snapDense: false);
            }
        }

        private void OnDisable()
        {
            KillAllTweens();
        }

        private void OnDestroy()
        {
            KillAllTweens();
        }

        private void ClearPreview()
        {
            _hasPreview = false;
            _previewLead = 0f;
            _previewLeadTarget = 0f;
            _backAlongRailTarget = 0f;
        }

        /// <summary>
        /// Dự đoán đúng ô tiếp theo mà đầu đối diện sẽ lùi vào (khớp 100% công thức chấm điểm của <see cref="DragController"/>)
        /// để khi người chơi đẩy lùi rẽ góc, toàn thân và đuôi trượt đúng đường Bezier ngay từ đầu.
        /// </summary>
        private bool TryResolveReverseCell(out Cell bestCell)
        {
            bestCell = default;
            BoardModel model = _board != null ? _board.Board : null;
            if (model == null || _gecko == null || _gecko.Cells.Count < 2)
            {
                return false;
            }

            List<Cell> cells = _gecko.Cells;
            int n = cells.Count;
            GeckoEnd other = _dragEnd == GeckoEnd.Head ? GeckoEnd.Tail : GeckoEnd.Head;
            Cell farEnd = _gecko.EndCell(other);
            Cell farNeck = other == GeckoEnd.Head ? cells[1] : cells[n - 2];
            int straightR = farEnd.R - farNeck.R;
            int straightC = farEnd.C - farNeck.C;

            float fingerC = _dragFingerDir.x;
            float fingerR = -_dragFingerDir.z;

            bool found = false;
            float bestScore = float.NegativeInfinity;
            for (int d = 0; d < 4; d++)
            {
                int dr = d == 0 ? -1 : d == 2 ? 1 : 0;
                int dc = d == 1 ? 1 : d == 3 ? -1 : 0;
                Cell candidate = new Cell(farEnd.R + dr, farEnd.C + dc);
                if (candidate == farNeck)
                {
                    continue;
                }

                if (model.InBounds(candidate) && model.HoleIdAt(candidate) >= 0)
                {
                    continue;
                }

                if (!model.CheckStep(_gecko, other, candidate).Ok)
                {
                    continue;
                }

                float score = (2f * ((dr * straightR) + (dc * straightC))) + (dr * fingerR) + (dc * fingerC);
                if (!found || score > bestScore)
                {
                    bestCell = candidate;
                    bestScore = score;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>Ô thứ <paramref name="k"/> tính từ đầu đang kéo.</summary>
        private Cell EndOrderedCell(List<Cell> cells, int k)
        {
            return _dragEnd == GeckoEnd.Head ? cells[k] : cells[cells.Count - 1 - k];
        }

        /// <summary>Nắn từ vị trí lúc thả tay về tâm ô (ease-out bậc 3 mượt mà).</summary>
        private void UpdateSettle(float dt)
        {
            _settleTime += dt;
            float t = Mathf.Clamp01(_settleTime / SettleDuration);
            float inv = 1f - t;
            float e = 1f - (inv * inv * inv);
            float spacing = _board != null ? _board.CellSize : 1f;

            for (int i = 0; i < _jointCount; i++)
            {
                Vector3 grid = GeckoPathMath.Sample(_path, _headIndex + i, Vector3.zero, Vector3.zero, spacing);
                Vector3 from = i < _settleFrom.Count ? _settleFrom[i] : grid;
                SetJoint(i, Vector3.LerpUnclamped(from, grid, e), 1f);
            }

            UpdateHeadRotation();
            if (t >= 1f)
            {
                _settling = false;
                ApplyPathJoints();
            }
        }

        /// <summary>
        /// Cập nhật các điểm mật độ cao chuẩn Gecko Out (<c>pointsWorld</c> lấy mẫu 5 điểm/ô trên đường Bezier
        /// rồi nội suy mượt sang <c>interpolatedPointsWorld</c> ở tốc độ <c>SnakePointsSmoothSpeed = 20</c>),
        /// hoặc đặt khớp trực tiếp theo <c>_path</c> khi đang chui lỗ.
        /// </summary>
        private void ApplyPathJoints()
        {
            ApplyPathJoints(0f, true);
        }

        private void ApplyPathJoints(float dt, bool snapDense, float smoothSpeed = SnakePointsSmoothSpeed)
        {
            if (_board == null || _jointCount <= 0 || _path.Count == 0)
            {
                return;
            }

            float spacing = _board.CellSize;
            if (_exiting)
            {
                ClearAllSkinsRailSlice();
                for (int i = 0; i < _jointCount; i++)
                {
                    float u = _headIndex + i + _offset;
                    float scaleFactor = 1f;
                    float dip = 0f;

                    if (_isPartialExit)
                    {
                        if (i >= _exitStartJoint && i <= _exitEndJoint)
                        {
                            float dist = _exitEnd == GeckoEnd.Head ? u - _exitHoleIndex : _exitHoleIndex - u;
                            float descent = 1f - GeckoPathMath.HoleShrink(dist, ExitLipApproach);
                            dip = descent * ExitDipDepth * spacing;
                            scaleFactor = GeckoPathMath.HoleShrink(dist, ExitPartialShrinkDist);
                            u = dist < 0f ? _exitHoleIndex : u;
                        }
                    }
                    else
                    {
                        float dist = _exitEnd == GeckoEnd.Head ? u - _exitHoleIndex : _exitHoleIndex - u;
                        float descent = 1f - GeckoPathMath.HoleShrink(dist, ExitLipApproach);
                        dip = descent * ExitDipDepth * spacing;
                        scaleFactor = GeckoPathMath.HoleShrink(dist + ExitDepthTravel, ExitDepthTravel);
                        if (_hasNestedReveal)
                        {
                            dip -= NestedOuterLiftCells * spacing * (1f - descent);
                        }

                        u = dist < 0f ? _exitHoleIndex : u;
                    }

                    Vector3 pos = SampleExitSmooth(u, spacing);
                    pos.y -= dip;
                    SetJoint(i, pos, scaleFactor);
                }

                if (_isPartialExit)
                {
                    float tailU = _headIndex + _exitTailJointIndex + _offset;
                    float tailDist = _exitEnd == GeckoEnd.Head ? tailU - _exitHoleIndex : _exitHoleIndex - tailU;
                    float detachWeight = Mathf.Clamp01(Mathf.InverseLerp(ExitLipApproach, ExitDetachStartDist, tailDist));
                    GetSkinAt(_exitingSegIndex)?.SetTailTargetWeight(detachWeight);
                    if (_exitNeighborSegIndex >= 0
                        && _exitNeighborSegIndex < _activeSegments.Count
                        && _activeSegments[_exitNeighborSegIndex].TailJoint == LinkedTailJoint.TailToTail)
                    {
                        GetSkinAt(_exitNeighborSegIndex)?.SetTailTargetWeight(detachWeight);
                    }
                }

                UpdateHeadRotation();
                return;
            }

            List<Vector3> activePath = _path;
            int activeHeadIndex = _headIndex;
            float activeOffset = _offset;

            if (_hasPreview && _previewLead > 0.0005f && Mathf.Abs(_offset) <= 0.02f)
            {
                _activeGridPath.Clear();
                if (_previewEnd == GeckoEnd.Head)
                {
                    _activeGridPath.Add(_previewLocal);
                    for (int k = _headIndex; k < _path.Count; k++)
                    {
                        _activeGridPath.Add(_path[k]);
                    }

                    activePath = _activeGridPath;
                    activeHeadIndex = 1;
                    activeOffset = -_previewLead;
                }
                else
                {
                    int tailIdx = Mathf.Min(_headIndex + _jointCount - 1, _path.Count - 1);
                    for (int k = 0; k <= tailIdx; k++)
                    {
                        _activeGridPath.Add(_path[k]);
                    }

                    _activeGridPath.Add(_previewLocal);
                    activePath = _activeGridPath;
                    activeHeadIndex = _headIndex;
                    activeOffset = _previewLead;
                }
            }

            if (_jointCount < 2 || activePath.Count < 2)
            {
                ClearAllSkinsRailSlice();
                for (int i = 0; i < _jointCount; i++)
                {
                    Vector3 pos = GeckoPathMath.Sample(activePath, activeHeadIndex + i + activeOffset, Vector3.zero, Vector3.zero, spacing);
                    SetJoint(i, pos, 1f);
                }

                UpdateHeadRotation();
                return;
            }

            float uStart = activeHeadIndex + activeOffset;
            float uEnd = activeHeadIndex + (_jointCount - 1) + activeOffset;
            int count = activePath.Count;
            int firstIdx = Mathf.Clamp(Mathf.FloorToInt(uStart), 0, count - 1);
            int lastIdx = Mathf.Clamp(Mathf.CeilToInt(uEnd), 0, count - 1);

            _railWindowBuffer.Clear();
            float localStart = uStart - firstIdx;
            float localEnd = uEnd - firstIdx;

            if (uStart < 0f)
            {
                _railWindowBuffer.Add(GeckoPathMath.Sample(activePath, -1f, Vector3.zero, Vector3.zero, spacing));
                localStart += 1f;
                localEnd += 1f;
            }

            for (int k = firstIdx; k <= lastIdx; k++)
            {
                _railWindowBuffer.Add(activePath[k]);
            }

            if (uEnd > count - 1)
            {
                _railWindowBuffer.Add(GeckoPathMath.Sample(activePath, count, Vector3.zero, Vector3.zero, spacing));
            }

            int denseCount = ((_jointCount - 1) * SamplesPerCell) + 1;
            GeckoSkinMath.SampleSlicedBezierPath(_railWindowBuffer, localStart, localEnd, denseCount, _targetWorldPoints);

            if (snapDense || dt <= 0f || _interpWorldPoints.Count != _targetWorldPoints.Count)
            {
                _interpWorldPoints.Clear();
                for (int i = 0; i < _targetWorldPoints.Count; i++)
                {
                    _interpWorldPoints.Add(_targetWorldPoints[i]);
                }
            }
            else
            {
                float smoothT = 1f - Mathf.Exp(-smoothSpeed * dt);
                for (int i = 0; i < _targetWorldPoints.Count; i++)
                {
                    _interpWorldPoints[i] = Vector3.Lerp(_interpWorldPoints[i], _targetWorldPoints[i], smoothT);
                }
            }

            for (int i = 0; i < _jointCount; i++)
            {
                int sampleIdx = Mathf.Min(i * SamplesPerCell, _interpWorldPoints.Count - 1);
                SetJoint(i, _interpWorldPoints[sampleIdx], 1f);
            }

            SyncSkinsDenseCenterline();
            UpdateHeadRotation();
        }

        private void SyncSkinsDenseCenterline()
        {
            if (_interpWorldPoints.Count < 2)
            {
                ClearAllSkinsRailSlice();
                return;
            }

            if ((_activeSkinCount <= 1 && !_soloHeadAtEnd) || _activeSegments.Count != _activeSkinCount)
            {
                if (skin == null)
                {
                    ClearAllSkinsRailSlice();
                    return;
                }

                _denseWorldScratch.Clear();
                for (int i = 0; i < _interpWorldPoints.Count; i++)
                {
                    _denseWorldScratch.Add(transform.TransformPoint(_interpWorldPoints[i]));
                }

                skin.SetDenseCenterline(_denseWorldScratch);
                return;
            }

            for (int s = 0; s < _activeSkinCount; s++)
            {
                GeckoSkin segSkin = GetSkinAt(s);
                if (segSkin == null)
                {
                    continue;
                }

                LinkedSegmentLayout seg = _activeSegments[s];
                if (seg.TailJoint != LinkedTailJoint.Free || seg.Length < 2)
                {
                    segSkin.ClearRailSlice();
                    continue;
                }

                int startSample = Mathf.Clamp(seg.StartCell * SamplesPerCell, 0, _interpWorldPoints.Count - 1);
                int endSample = Mathf.Clamp(seg.EndCell * SamplesPerCell, startSample, _interpWorldPoints.Count - 1);
                _denseWorldScratch.Clear();
                if (seg.HeadAtStart)
                {
                    for (int i = startSample; i <= endSample; i++)
                    {
                        _denseWorldScratch.Add(transform.TransformPoint(_interpWorldPoints[i]));
                    }
                }
                else
                {
                    for (int i = endSample; i >= startSample; i--)
                    {
                        _denseWorldScratch.Add(transform.TransformPoint(_interpWorldPoints[i]));
                    }
                }

                segSkin.SetDenseCenterline(_denseWorldScratch);
            }
        }

        private void ClearAllSkinsRailSlice()
        {
            skin?.ClearRailSlice();
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.ClearRailSlice();
            }
        }

        private void SetJoint(int index, Vector3 localPos, float scaleFactor)
        {
            Transform joint = GetPartTransform(index);
            if (joint == null)
            {
                return;
            }

            joint.localPosition = localPos;
            float baseScale = index < _baseScales.Count ? _baseScales[index] : (_board != null ? _board.CellSize * BodyScaleRatio : 1f);
            float finalScale = Mathf.Max(0f, scaleFactor * _spawnScale * _punchScale);
            joint.localScale = Vector3.one * (baseScale * finalScale);
        }

        private void ApplyCurrentJointScales()
        {
            if (!_dragging && !_settling && !_exiting)
            {
                ApplyPathJoints();
            }
        }

        private void UpdateHeadRotation()
        {
            if (head == null || _jointCount < 2)
            {
                return;
            }

            Transform neck = GetPartTransform(1);
            if (neck == null)
            {
                return;
            }

            Vector3 dir = head.localPosition - neck.localPosition;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f)
            {
                head.localRotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }

        private void CaptureJointPositions(List<Vector3> output)
        {
            output.Clear();
            for (int i = 0; i < _jointCount; i++)
            {
                Transform joint = GetPartTransform(i);
                output.Add(joint != null ? joint.localPosition : Vector3.zero);
            }
        }

        private void ResetPathToCells()
        {
            _path.Clear();
            if (_gecko == null)
            {
                return;
            }

            List<Cell> cells = _gecko.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                _path.Add(CellToLocal(cells[i]));
            }

            _headIndex = 0;
            _offset = 0f;
        }

        /// <summary>Bỏ bớt điểm đường đi nằm ngoài vùng các khớp có thể tới (giữ 1 điểm dư mỗi phía).</summary>
        private void TrimPath()
        {
            float minOffset = Mathf.Min(_offset, 0f);
            float maxOffset = Mathf.Max(_offset, 0f);

            int firstNeeded = Mathf.FloorToInt(_headIndex + minOffset) - 1;
            if (firstNeeded > 0)
            {
                _path.RemoveRange(0, firstNeeded);
                _headIndex -= firstNeeded;
            }

            int lastNeeded = Mathf.CeilToInt(_headIndex + (_jointCount - 1) + maxOffset) + 1;
            int keep = lastNeeded + 1;
            if (_path.Count > keep && keep > 0)
            {
                _path.RemoveRange(keep, _path.Count - keep);
            }
        }

        private Vector3 PathAt(int index)
        {
            if (_path.Count == 0)
            {
                return Vector3.zero;
            }

            return _path[Mathf.Clamp(index, 0, _path.Count - 1)];
        }

        private bool SamePoint(Vector3 a, Vector3 b)
        {
            float tolerance = _board != null ? _board.CellSize * 0.1f : 0.01f;
            a.y = 0f;
            b.y = 0f;
            return (a - b).sqrMagnitude <= tolerance * tolerance;
        }

        private void FinishExitVisual(ExitInfo info, Action<Gecko, ExitInfo> callback)
        {
            bool respawn = _pendingRespawnAfterExit;
            bool hadNestedReveal = _hasNestedReveal;
            bool wasRemoteExit = _isRemoteExit;
            bool wasPartialLinkedExit = _isPartialExit;
            int prevSegCount = _activeSegments.Count;
            Color? nextNestedColor = _pendingNestedColor;
            Color? nextNestedColor2 = _pendingNestedColor2;
            GeckoView underlay = _nestedUnderlay;

            _pendingRespawnAfterExit = false;
            _hasNestedReveal = false;
            _pendingNestedColor = null;
            _pendingNestedColor2 = null;
            _nestedUnderlay = null;
            _nestedUnderlayVisible = false;
            _isLifted = false;
            SetAllSkinsSelectOutline(false);
            SetAllSkinsSelectOutlineColor(Color.white);
            _exiting = false;
            _isRemoteExit = false;
            _remoteExitScale = 1f;
            _remoteExitLift = 0f;
            _isPartialExit = false;
            // Độ trượt lúc chui lỗ không còn ý nghĩa sau khi xong; để lại thì IsAnimating đúng mãi
            // (|_offset| > SettleEpsilon) và GameplayController không bao giờ xét thắng / thua.
            _offset = 0f;
            _exitFrom = 0f;
            _exitComboPitch = 1f;
            SetAllSkinsJointHeightReference(null);
            SetAllSkinsMouthOpen(false);
            transform.localPosition = Vector3.zero;

            if (_gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                ReturnUnderlayToBoard(underlay);
                HideAllParts();
                gameObject.SetActive(false);
            }
            else
            {
                if (prevSegCount >= 2)
                {
                    // Chuỗi rời ở Head còn 1 đoạn: đó là đoạn có đầu ở đuôi chuỗi, giữ nguyên hướng đầu.
                    _soloHeadAtEnd = info.End == GeckoEnd.Head && _gecko.Segments.Count == 1;
                }
                else if (hadNestedReveal || respawn)
                {
                    _soloHeadAtEnd = false;
                }

                if (hadNestedReveal)
                {
                    _nestedColor = nextNestedColor;
                    _nestedColor2 = nextNestedColor2;
                }

                Refresh();

                if (hadNestedReveal)
                {
                    SetNestedColor(nextNestedColor, nextNestedColor2);
                    if (skin != null && underlay != null && underlay.Skin != null)
                    {
                        skin.SyncPoseFrom(underlay.Skin);
                    }

                    ReturnUnderlayToBoard(underlay);
                    if (wasRemoteExit)
                    {
                        PlaySpawn();
                    }
                }
                else
                {
                    ReturnUnderlayToBoard(underlay);
                    if (respawn)
                    {
                        PlaySpawn();
                    }
                    else if (wasPartialLinkedExit)
                    {
                        PlayLinkedEndWakeUp(info.End, prevSegCount);
                    }
                }
            }

            callback?.Invoke(_gecko, info);
        }

        private void RebuildExitBezierPath()
        {
            _exitBezierPath.Clear();
            if (_path.Count < 2)
            {
                return;
            }

            int denseCount = ((_path.Count - 1) * SamplesPerCell) + 1;
            GeckoSkinMath.SampleSlicedBezierPath(_path, 0f, _path.Count - 1, denseCount, _exitBezierPath);
        }

        private Vector3 SampleExitSmooth(float u, float spacing)
        {
            if (_exitBezierPath.Count >= 2 && _path.Count >= 2)
            {
                float maxU = _path.Count - 1;
                if (u >= 0f && u <= maxU)
                {
                    float denseU = u * SamplesPerCell;
                    int lo = Mathf.Clamp(Mathf.FloorToInt(denseU), 0, _exitBezierPath.Count - 1);
                    int hi = Mathf.Min(lo + 1, _exitBezierPath.Count - 1);
                    return Vector3.Lerp(_exitBezierPath[lo], _exitBezierPath[hi], denseU - lo);
                }
            }

            return GeckoPathMath.Sample(_path, u, Vector3.zero, Vector3.zero, spacing);
        }

        /// <summary>Phát tiếng "bụp" cho từng đốt vừa tới miệng lỗ trong lúc chui (đốt thứ k chạm lỗ khi thân trượt được k ô).</summary>
        private void PlayDivePops()
        {
            float travelled = Mathf.Abs(_offset - _exitFrom);
            while (_divePopPlayed < _divePopTotal && travelled >= _divePopPlayed + 1f - DivePopLead)
            {
                AudioManager.PlayPitched(SoundId.HoleDive, DivePopPitch(_divePopPlayed) * _exitComboPitch);
                AudioManager.Vibrate(HapticType.Selection);
                _divePopPlayed++;
            }
        }

        private void StartExitTween()
        {
            KillTween(ref _exitTween);
            RebuildExitBezierPath();

            float travel = Mathf.Abs(_exitTo - _exitFrom);
            float duration = Mathf.Clamp(travel / ExitCrawlSpeed, 0.12f, ExitMaxDuration);
            _exitProgress = 0f;
            _offset = _exitFrom;

            Tween tween = DOTween
                .To(() => _exitProgress, v => _exitProgress = v, 1f, duration)
                .SetEase(Ease.Linear)
                .SetLink(gameObject);

            _exitTween = tween;
            tween.OnComplete(() =>
            {
                Action<Gecko, ExitInfo> callback = _pendingExitCallback;
                ExitInfo completedInfo = _pendingExitInfo;
                _pendingExitCallback = null;

                if (_exitTween == tween)
                {
                    _exitTween = null;
                }

                _exiting = false;
                FinishExitVisual(completedInfo, callback);
            });
            tween.OnKill(() =>
            {
                if (_exitTween == tween)
                {
                    _exitTween = null;
                    _pendingExitCallback = null;
                    _exiting = false;
                    _isPartialExit = false;
                    _hasNestedReveal = false;
                    _pendingNestedColor = null;
            _pendingNestedColor2 = null;
                    _nestedUnderlayVisible = false;
                    _exitFrom = 0f;
                    ReleaseNestedUnderlay();
                    SetAllSkinsJointHeightReference(null);
                }
            });
        }

        /// <summary>
        /// Dựng lại đường chui lỗ của vỏ ngoài đi qua đúng chuỗi ô của lớp trong (<c>_gecko.Cells</c>) tới ô lỗ,
        /// để vỏ ngoài ôm đúng thân lớp trong (kể cả góc cua chữ L) và chỉ để lộ lớp trong khi vỏ ngoài đã tới đúng các ô đó.
        /// </summary>
        private void AlignExitPathForNested()
        {
            if (_board == null || _gecko == null || _gecko.IsGone || _gecko.Cells.Count != _jointCount || _jointCount <= 0)
            {
                return;
            }

            List<Cell> cells = _gecko.Cells;
            int n = cells.Count;
            float cellSize = _board.CellSize;
            float minAnchorSqr = (0.05f * cellSize) * (0.05f * cellSize);
            Vector3 holeLocal = CellToLocal(_pendingExitInfo.HoleCell);

            _path.Clear();
            if (_exitEnd == GeckoEnd.Head)
            {
                _path.Add(holeLocal);
                for (int i = 0; i < n; i++)
                {
                    _path.Add(CellToLocal(cells[i]));
                }

                _headIndex = 1;
                _exitHoleIndex = 0;

                float uHead = _exitVisualStart.Count == n
                    ? ProjectOntoPathRange(_path, _exitVisualStart[0], 0, Mathf.Min(3, _path.Count - 2))
                    : _headIndex;
                _exitFrom = Mathf.Clamp(uHead - _headIndex, -0.5f, Mathf.Max(0f, n - 1f));

                if (_exitFrom > 0.05f && _exitVisualStart.Count == n)
                {
                    Vector3 farDelta = _exitVisualStart[n - 1] - _path[_path.Count - 1];
                    farDelta.y = 0f;
                    if (farDelta.sqrMagnitude > minAnchorSqr)
                    {
                        _path.Add(_path[_path.Count - 1] + (farDelta.normalized * cellSize));
                    }
                }

                _exitTo = -n - ExitDepthTravel;
            }
            else
            {
                for (int i = 0; i < n; i++)
                {
                    _path.Add(CellToLocal(cells[i]));
                }

                _path.Add(holeLocal);
                _headIndex = 0;
                _exitHoleIndex = n;

                int tailGridIndex = n - 1;
                float uTail = _exitVisualStart.Count == n
                    ? ProjectOntoPathRange(_path, _exitVisualStart[n - 1], Mathf.Max(0, _path.Count - 5), _path.Count - 2)
                    : tailGridIndex;
                _exitFrom = Mathf.Clamp(uTail - tailGridIndex, Mathf.Min(0f, -(n - 1f)), 0.5f);

                if (_exitFrom < -0.05f && _exitVisualStart.Count == n)
                {
                    Vector3 farDelta = _exitVisualStart[0] - _path[0];
                    farDelta.y = 0f;
                    if (farDelta.sqrMagnitude > minAnchorSqr)
                    {
                        _path.Insert(0, _path[0] + (farDelta.normalized * cellSize));
                        _headIndex += 1;
                        _exitHoleIndex += 1;
                    }
                }

                _exitTo = n + ExitDepthTravel;
            }

            StartExitTween();
        }

        private void SetupNestedUnderlay(Color? nextStripeColor, Color? nextStripeColor2 = null)
        {
            ReleaseNestedUnderlay();
            if (_board == null || _gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                return;
            }

            _nestedUnderlay = _board.RentNestedUnderlay();
            if (_nestedUnderlay == null)
            {
                return;
            }

            _nestedUnderlay.ShowAsNestedUnderlay(_gecko, _palette, _board, nextStripeColor, _isFrozen, nextStripeColor2);
            bool readyNow = IsReadyToShowNestedUnderlay();
            _nestedUnderlayVisible = readyNow;
            if (!readyNow)
            {
                _nestedUnderlay.gameObject.SetActive(false);
            }
        }

        private bool IsReadyToShowNestedUnderlay()
        {
            return _exitEnd == GeckoEnd.Head
                ? _offset <= NestedRevealThreshold
                : _offset >= -NestedRevealThreshold;
        }

        private void ReleaseNestedUnderlay()
        {
            if (_nestedUnderlay == null)
            {
                return;
            }

            GeckoView underlay = _nestedUnderlay;
            _nestedUnderlay = null;
            _nestedUnderlayVisible = false;
            ReturnUnderlayToBoard(underlay);
        }

        private void ReturnUnderlayToBoard(GeckoView underlay)
        {
            if (underlay == null)
            {
                return;
            }

            if (_board != null)
            {
                _board.ReturnNestedUnderlay(underlay);
            }
            else
            {
                underlay.gameObject.SetActive(false);
            }
        }

        /// <summary>Chiếu điểm <paramref name="point"/> trên mặt phẳng XZ lên đoạn đường gấp khúc từ chỉ số <paramref name="firstSeg"/> tới <paramref name="lastSeg"/>.</summary>
        private static float ProjectOntoPathRange(IReadOnlyList<Vector3> path, Vector3 point, int firstSeg, int lastSeg)
        {
            if (path == null || path.Count < 2)
            {
                return 0f;
            }

            int start = Mathf.Clamp(firstSeg, 0, path.Count - 2);
            int end = Mathf.Clamp(lastSeg, start, path.Count - 2);

            float bestU = start;
            float bestDistSqr = float.PositiveInfinity;
            Vector2 p = new Vector2(point.x, point.z);

            for (int i = start; i <= end; i++)
            {
                Vector2 a = new Vector2(path[i].x, path[i].z);
                Vector2 b = new Vector2(path[i + 1].x, path[i + 1].z);
                Vector2 ab = b - a;
                float abSqr = ab.sqrMagnitude;
                float t = abSqr > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / abSqr) : 0f;
                Vector2 proj = a + (ab * t);
                float distSqr = (p - proj).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    bestU = i + t;
                }
            }

            return bestU;
        }

        private void EnsureSegmentPool(int needed)
        {
            if (segmentTemplate == null)
            {
                return;
            }

            bool useSkin = skin != null;
            while (_segmentPool.Count < needed)
            {
                Renderer seg = Instantiate(segmentTemplate, transform);
                seg.enabled = !useSkin;
                seg.gameObject.SetActive(false);
                _segmentPool.Add(seg);
                _segmentTransforms.Add(seg.transform);
            }
        }

        private void HideAllParts()
        {
            if (head != null)
            {
                head.gameObject.SetActive(false);
            }

            for (int i = 0; i < _segmentPool.Count; i++)
            {
                if (_segmentPool[i] != null)
                {
                    _segmentPool[i].gameObject.SetActive(false);
                }
            }

            _activeSegmentCount = 0;
            _activeSkinCount = 0;
            _jointCount = 0;
            _dragging = false;
            ClearPreview();
            _settling = false;
            _interpWorldPoints.Clear();
            ClearAllSkinsRailSlice();
            _isPartialExit = false;
            _path.Clear();
            _railSliceBuffer.Clear();
            _activeSegments.Clear();
            _activeSegmentColors.Clear();

            if (skin != null)
            {
                skin.SetActiveCount(0);
                skin.SetVisible(false);
            }

            HideExtraSkinsFrom(0);
        }

        private void DisableHeadPlaceholderChildren()
        {
            if (head == null || skin == null)
            {
                return;
            }

            Transform skinTransform = skin.transform;
            int childCount = head.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = head.GetChild(i);
                if (child != skinTransform && !skinTransform.IsChildOf(child) && child.gameObject.activeSelf)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private Transform GetPartTransform(int partIndex)
        {
            if (partIndex == 0)
            {
                return head;
            }

            int segIndex = partIndex - 1;
            if (segIndex >= 0 && segIndex < _activeSegmentCount && segIndex < _segmentPool.Count)
            {
                Renderer seg = _segmentPool[segIndex];
                return seg != null ? seg.transform : null;
            }

            return null;
        }

        private Vector3 CellToLocal(Cell cell)
        {
            Vector3 worldPos = _board.CellToWorld(cell, BoardView.GeckoY);
            return _board.WorldToContainerLocal(worldPos);
        }

        private void ApplyCurrentColors()
        {
            if (_gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                return;
            }

            int count = _gecko.Cells.Count;
            _displayColors.Clear();
            for (int i = 0; i < count; i++)
            {
                _displayColors.Add(TintFrozen(ResolveDisplayCellColor(i)));
            }

            if (skin != null)
            {
                if (_activeSkinCount > 1 && _activeSkinCount == _activeSegmentColors.Count)
                {
                    if (!_exiting && _gecko.Segments.Count == _activeSkinCount)
                    {
                        for (int s = 0; s < _activeSkinCount; s++)
                        {
                            _activeSegmentColors[s] = _gecko.Segments[s].Color;
                        }
                    }

                    for (int s = 0; s < _activeSkinCount; s++)
                    {
                        GeckoSkin segSkin = GetSkinAt(s);
                        if (segSkin == null)
                        {
                            continue;
                        }

                        Color realColor = ResolvePaletteColor(_activeSegmentColors[s]);
                        Color displayColor = _hasColorOverride ? Color.Lerp(_colorOverride, realColor, _colorBlend) : realColor;
                        segSkin.SetColor(TintFrozen(displayColor));
                        segSkin.SetMysteryAmount(_hasColorOverride ? 1f - _colorBlend : 0f);
                    }

                    return;
                }

                skin.SetCellColors(_displayColors);
                skin.SetMysteryAmount(_hasColorOverride ? 1f - _colorBlend : 0f);
                return;
            }

            if (headRenderer != null)
            {
                ApplyColor(headRenderer, _displayColors[0]);
            }

            for (int i = 0; i < _activeSegmentCount && i < _segmentPool.Count; i++)
            {
                int cellIndex = i + 1 < count ? i + 1 : count - 1;
                ApplyColor(_segmentPool[i], _displayColors[cellIndex]);
            }
        }

        private Color TintFrozen(Color color)
        {
            if (!_isFrozen)
            {
                return color;
            }

            float luminance = color.grayscale;
            Color frost = new Color(luminance * 0.55f + 0.36f, luminance * 0.55f + 0.41f, luminance * 0.55f + 0.45f, color.a);
            return Color.Lerp(color, frost, 0.22f); // nhẹ thôi: rắn trong băng vẫn phải nhận ra màu.
        }

        private Color ResolveDisplayCellColor(int cellIndex)
        {
            Color realColor = ResolveCellColor(cellIndex);
            if (!_hasColorOverride)
            {
                return realColor;
            }

            return Color.Lerp(_colorOverride, realColor, _colorBlend);
        }

        private Color ResolveCellColor(int cellIndex)
        {
            if (_gecko == null || _gecko.Segments.Count == 0)
            {
                return Color.white;
            }

            int cursor = 0;
            for (int i = 0; i < _gecko.Segments.Count; i++)
            {
                GeckoSegment seg = _gecko.Segments[i];
                if (cellIndex < cursor + seg.Length)
                {
                    return ResolvePaletteColor(seg.Color);
                }

                cursor += seg.Length;
            }

            return ResolvePaletteColor(_gecko.Segments[_gecko.Segments.Count - 1].Color);
        }

        private Color ResolvePaletteColor(int paletteIndex)
        {
            if (_palette != null && paletteIndex >= 0 && paletteIndex < _palette.Length)
            {
                return _palette[paletteIndex];
            }

            return Color.white;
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
            targetRenderer.SetPropertyBlock(_propertyBlock);
        }

        private static void KillTween(ref Tween tween)
        {
            if (tween == null)
            {
                return;
            }

            Tween prev = tween;
            tween = null;
            if (prev.IsActive())
            {
                prev.Kill(false);
            }
        }

        private static void KillSequence(ref Sequence sequence)
        {
            if (sequence == null)
            {
                return;
            }

            Sequence prev = sequence;
            sequence = null;
            if (prev.IsActive())
            {
                prev.Kill(false);
            }
        }

        private static bool IsTweenActive(Tween tween)
        {
            return tween != null && tween.IsActive();
        }

        private void BindSkins(float cellSize)
        {
            _activeSegments.Clear();
            _activeSegmentColors.Clear();

            int segCount = _gecko != null && _gecko.Segments != null ? _gecko.Segments.Count : 0;
            // Đoạn đơn đầu ở cuối đi theo nhánh nhiều đoạn (bind đầu ở EndCell, thân đảo chiều).
            bool useMultiSkins = (segCount > 1 || (segCount == 1 && _soloHeadAtEnd)) && _extraSkins.Count >= segCount - 1;

            if (!useMultiSkins)
            {
                if (segCount > 0)
                {
                    LinkedLayout.Compute(_gecko.Segments, _activeSegments);
                    for (int i = 0; i < segCount; i++)
                    {
                        _activeSegmentColors.Add(_gecko.Segments[i].Color);
                    }
                }

                skin.Bind(head, _segmentTransforms, cellSize);
                skin.SetActiveCount(_jointCount);
                skin.SetValue(_gecko != null ? _gecko.TotalValue : 0);
                skin.SetTailJoint(LinkedTailJoint.Free, null, 1f);
                skin.SetFrozenPose(_isFrozen);
                skin.SetEyesClosed(_eyesLocked, 0f);
                skin.SetNestedColor(_nestedColor.HasValue ? TintFrozen(_nestedColor.Value) : (Color?)null, _nestedColor2.HasValue ? TintFrozen(_nestedColor2.Value) : (Color?)null);
                skin.SetVisible(true);
                _activeSkinCount = 1;
                HideExtraSkinsFrom(0);
                return;
            }

            LinkedLayout.Compute(_gecko.Segments, _activeSegments, _soloHeadAtEnd);
            for (int i = 0; i < segCount; i++)
            {
                _activeSegmentColors.Add(_gecko.Segments[i].Color);
            }

            _activeSkinCount = segCount;
            Color? nestedTint = _nestedColor.HasValue ? TintFrozen(_nestedColor.Value) : (Color?)null;
            Color? nestedTint2 = _nestedColor2.HasValue ? TintFrozen(_nestedColor2.Value) : (Color?)null;

            for (int s = 0; s < segCount; s++)
            {
                LinkedSegmentLayout seg = _activeSegments[s];
                GeckoSkin targetSkin = GetSkinAt(s);
                if (targetSkin == null)
                {
                    continue;
                }

                if (s > 0 && !targetSkin.gameObject.activeSelf)
                {
                    targetSkin.gameObject.SetActive(true);
                }

                Transform segHead = GetPartTransform(seg.HeadCell);
                _skinJointScratch.Clear();
                if (seg.HeadAtStart)
                {
                    for (int c = seg.StartCell + 1; c <= seg.EndCell; c++)
                    {
                        _skinJointScratch.Add(GetPartTransform(c));
                    }
                }
                else
                {
                    for (int c = seg.EndCell - 1; c >= seg.StartCell; c--)
                    {
                        _skinJointScratch.Add(GetPartTransform(c));
                    }
                }

                targetSkin.Bind(segHead, _skinJointScratch, cellSize);
                targetSkin.SetActiveCount(seg.Length);
                targetSkin.SetValue(_gecko.Segments[s].Value);
                Transform tailTarget = seg.TailTargetCell >= 0 ? GetPartTransform(seg.TailTargetCell) : null;
                targetSkin.SetTailJoint(seg.TailJoint, tailTarget, 1f);
                targetSkin.SetFrozenPose(_isFrozen);
                // Video level 66: đầu ở khớp đuôi – đầu "cắn" đuôi đoạn trước, nhắm mắt; đầu ở mút chuỗi mở mắt.
                bool bites = !seg.HeadIsChainEnd && seg.HeadAtStart && seg.StartCell > 0;
                targetSkin.SetHeadBiteTarget(bites ? GetPartTransform(seg.StartCell - 1) : null);
                targetSkin.SetEyesClosed(_eyesLocked || !seg.HeadIsChainEnd, 0f);
                targetSkin.SetNestedColor(nestedTint, nestedTint2);
                targetSkin.SetVisible(true);
            }

            HideExtraSkinsFrom(segCount - 1);
        }

        private void PlayLinkedEndWakeUp(GeckoEnd exitedEnd, int prevSegCount)
        {
            if (skin == null || _activeSkinCount <= 0)
            {
                return;
            }

            if (exitedEnd == GeckoEnd.Head)
            {
                // Đoạn kế tiếp trở thành đầu mút mới ở Head: chớp mắt (nhắm rồi mở mượt) kèm nảy nhẹ đầu.
                if (prevSegCount >= 3 && !_eyesLocked)
                {
                    skin.SetEyesClosed(true, 0f);
                    skin.SetEyesClosed(false, WakeEyesOpenDuration);
                }

                skin.PlayHeadWakeBounce();
            }
            else if (_activeSkinCount >= 2)
            {
                // Rời ở đuôi chuỗi mà vẫn còn ≥ 2 đoạn: đoạn mút đuôi mới đổi hướng đầu sang đuôi chuỗi kèm mở mắt và nảy nhẹ.
                GeckoSkin newTailEndSkin = GetSkinAt(_activeSkinCount - 1);
                if (newTailEndSkin != null)
                {
                    if (!_eyesLocked)
                    {
                        newTailEndSkin.SetEyesClosed(true, 0f);
                        newTailEndSkin.SetEyesClosed(false, WakeEyesOpenDuration);
                    }

                    newTailEndSkin.PlayHeadWakeBounce();
                }
            }
        }

        private GeckoSkin GetSkinAt(int index)
        {
            if (index == 0)
            {
                return skin;
            }

            int extraIdx = index - 1;
            return extraIdx >= 0 && extraIdx < _extraSkins.Count ? _extraSkins[extraIdx] : null;
        }

        private void HideExtraSkinsFrom(int startExtraIndex)
        {
            int start = startExtraIndex > 0 ? startExtraIndex : 0;
            for (int i = start; i < _extraSkins.Count; i++)
            {
                GeckoSkin extra = _extraSkins[i];
                if (extra == null)
                {
                    continue;
                }

                extra.SetActiveCount(0);
                extra.SetVisible(false);
                if (extra.gameObject.activeSelf)
                {
                    extra.gameObject.SetActive(false);
                }
            }
        }

        private void SetAllSkinsFrozenPose(bool frozen)
        {
            skin?.SetFrozenPose(frozen);
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.SetFrozenPose(frozen);
            }
        }

        private void SetAllSkinsEyesClosed(bool closed, float duration)
        {
            if (_activeSkinCount > 1 && _activeSegments.Count == _activeSkinCount)
            {
                for (int s = 0; s < _activeSkinCount; s++)
                {
                    GetSkinAt(s)?.SetEyesClosed(closed || !_activeSegments[s].HeadIsChainEnd, duration);
                }

                return;
            }

            skin?.SetEyesClosed(closed, duration);
        }

        private void SetAllSkinsJointHeightReference(Vector3? worldPoint)
        {
            skin?.SetJointHeightReference(worldPoint);
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.SetJointHeightReference(worldPoint);
            }
        }

        private GeckoSkin GetSkinForEnd(GeckoEnd end)
        {
            if (_activeSkinCount > 1 && end == GeckoEnd.Tail)
            {
                return GetSkinAt(_activeSkinCount - 1);
            }

            return skin;
        }

        private void SetAllSkinsMouthOpen(bool open)
        {
            skin?.SetMouthOpen(open);
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.SetMouthOpen(open);
            }
        }

        /// <summary>Phản hồi trực tiếp trên tắc kè khi kéo đụng lỗ lúc khay đầy: nháy viền đỏ + rung nhẹ thân.</summary>
        public void PlayTrayFullReject()
        {
            if (_exiting || _removing || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillTween(ref _outlineFlashTween);
            SetAllSkinsSelectOutlineColor(TrayFullOutlineColor);

            float blend = 1f;
            Tween flash = null;
            flash = DOTween.To(() => blend, b =>
            {
                blend = b;
                SetAllSkinsSelectOutlineColor(Color.Lerp(Color.white, TrayFullOutlineColor, b));
            }, 0f, TrayFullOutlineFlashDuration)
                .SetEase(Ease.OutQuad)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_outlineFlashTween == flash)
                    {
                        _outlineFlashTween = null;
                    }

                    if (this != null)
                    {
                        SetAllSkinsSelectOutlineColor(Color.white);
                    }
                });
            _outlineFlashTween = flash;

            KillTween(ref _shakeTween);
            transform.localPosition = new Vector3(0f, _isLifted ? LiftHeight : 0f, 0f);
            Tween shake = transform
                .DOPunchPosition(new Vector3(ShakeStrength * 0.75f, 0f, 0f), 0.22f, 10, 1f)
                .SetLink(gameObject);
            _shakeTween = shake;
            shake.OnKill(() =>
            {
                if (_shakeTween == shake)
                {
                    _shakeTween = null;
                }

                if (this != null)
                {
                    transform.localPosition = new Vector3(0f, _isLifted ? LiftHeight : 0f, 0f);
                }
            });
        }

        private void SetAllSkinsSelectOutline(bool on)
        {
            skin?.SetSelectOutline(on);
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.SetSelectOutline(on);
            }
        }

        private void SetAllSkinsSelectOutlineColor(Color color)
        {
            skin?.SetSelectOutlineColor(color);
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.SetSelectOutlineColor(color);
            }
        }

        private void SetAllSkinsReveal(float reveal)
        {
            skin?.SetReveal(reveal);
            for (int i = 0; i < _extraSkins.Count; i++)
            {
                _extraSkins[i]?.SetReveal(reveal);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (headRenderer == null && head != null)
            {
                headRenderer = head.GetComponent<Renderer>();
            }

            if (skin == null)
            {
                skin = GetComponentInChildren<GeckoSkin>(true);
            }
        }
#endif
    }
}
