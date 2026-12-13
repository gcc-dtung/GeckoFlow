using System.Collections.Generic;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị các tắc kè từ khay đang bò trên tranh ăn pixel bằng pool đốt thân và đầu riêng cho từng ô khay.
    /// Nội suy tuyến tính vị trí giữa <see cref="Worm.PrevBody"/> và <see cref="Worm.Body"/> theo <see cref="Worm.StepProgress"/>
    /// ở <see cref="LateUpdate"/> mà không cấp phát bộ nhớ mỗi frame (GDD 4.1 luật 6, 10, 11, 13).
    /// </summary>
    public class WormView : MonoBehaviour
    {
        private const float WormBaseHeight = 0.35f;
        private const float WormSlotHeightStep = 0.045f;
        private const float SkinBaseClearanceRatio = 0.04f;
        // Nâng cả thân / chân lên trên vòng lỗ khay (đỉnh vòng ~0,40) để chân sau không bị vòng lỗ che lúc mới chui ra.
        // Camera ortho nhìn thẳng xuống nên nâng độ cao không làm lệch vị trí trên màn hình.
        private const float SkinLiftAboveTray = 0.15f;
        private const float HoleDepthInCells = 1.25f;
        /// <summary>Tâm thân cao hơn đáy tranh bao nhiêu lần cỡ rắn: bụng chạm đáy, bò trong rãnh giữa các khối.</summary>
        private const float WormBellyRatio = 0.5f;
        // Rắn trên tranh to hơn khối pixel một chút (khối cao 0,95 ô che bớt thân).
        private const float MinPictureGeckoScale = 1.5f;
        private const float MaxPictureGeckoScale = 1.8f;
        // Giới hạn bề ngang để thân trên hai làn kề không chồng lên nhau.
        private const float TargetPictureGeckoSize = 0.72f;
        private const float DirectionEpsilonSqr = 1e-6f;
        private const int UnsetColorIndex = -2;
        private const int MaxTrailSegments = 4;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int UseVertexColorId = Shader.PropertyToID("_UseVertexColor");
        private static readonly int ShowFaceId = Shader.PropertyToID("_ShowFace");
        private static readonly int DefaultMaxVisibleSegments = new WormConfig().MaxVisibleSegments;
        private static readonly Color MissingPaletteColor = Color.magenta;
        private static MaterialPropertyBlock _sharedPropBlock;

        [Header("Templates")]
        [SerializeField] private Renderer segmentTemplate;
        [SerializeField] private Renderer headTemplate;
        [SerializeField] private GeckoSkin skinTemplate;
        [SerializeField] private Transform container;

        [Header("Scale")]
        [SerializeField] private float segmentScaleFactor = 0.85f;
        [SerializeField] private float headScaleFactor = 1f;
        /// <summary>Miệng rắn cách khớp đầu bao nhiêu ô theo hướng bò (đích hút khối pixel khi ăn).</summary>
        private const float MouthAheadCells = 0.35f;
        /// <summary>Đỉnh cú nhảy nâng lên theo độ dài quãng nhảy.</summary>
        private const float DoorArcLiftRatio = 0.6f;
        /// <summary>
        /// Đỉnh lệch ngang ra phía ngoài tranh: camera trực giao, ô cửa và lỗ cùng cột màn hình
        /// nên chỉ nâng cao thì cung trùng đường thẳng.
        /// </summary>
        private const float DoorArcSideRatio = 0.2f;
        private const int DoorArcSamples = 20;

        [Header("Thân ngắn")]
        [Tooltip("Số khớp tối thiểu hiển thị (đầu + đốt). Thân thật ngắn hơn (vừa chui ra lỗ khay) thì nối thêm đốt ảo theo vết đuôi để luôn thấy đủ 4 chân. Chỉ là hình ảnh.")]
        [SerializeField, Range(1, MaxTrailSegments + 1)] private int minVisibleJoints = 3;

        [Header("Khối chạy về miệng rắn")]
        [Tooltip("Bật: khối pixel tự chạy (kèm 2 chân chạy) từ tranh lao vào miệng rắn trên khay thay vì sâu bò lên tranh.")]
        [SerializeField] private bool runBlocksToMouth = false;
        [Tooltip("Material cho khối chibi chạy (nên gán M_PicturePixel để giữ đúng màu & mặt chibi).")]
        [SerializeField] private Material runnerMaterial;
        [Tooltip("Tốc độ chạy của khối pixel về miệng rắn (đơn vị thế giới / giây).")]
        [SerializeField, Min(1f)] private float runnerSpeed = 6.4f;
        [Tooltip("Độ nhảy vòm lên khi khối lao vào miệng rắn.")]
        [SerializeField, Min(0f)] private float runnerDiveArcHeight = 1.45f;
        [Tooltip("Tốc độ guồng 2 chân khi chạy (rad/giây).")]
        [SerializeField, Min(1f)] private float runnerStrideFreq = 30f;

        private WormSim _sim;
        private TrayModel _tray;
        private PictureView _picture;
        private TrayView _trayView;
        private Color[] _palette;
        private int _maxVisibleSegments;
        private readonly Vector3[] _arcPoints = new Vector3[DoorArcSamples + 1];
        private readonly float[] _arcLengths = new float[DoorArcSamples + 1];

        private WormVisualPool[] _pools;
        private readonly List<PixelRunner> _runnerPool = new List<PixelRunner>(64);
        private readonly float[] _lastEatPulseTime = new float[TrayModel.MaxSlots];
        private Mesh _runnerBodyMesh;
        private Mesh _runnerFootMesh;
        private ParticleSystem _runnerDustFx;
        private Material _runnerDustMat;

        private sealed class PixelRunner
        {
            public Transform Root;
            public Transform Body;
            public Transform LeftFoot;
            public Transform RightFoot;
            public MeshRenderer BodyRenderer;
            public MeshRenderer LeftFootRenderer;
            public MeshRenderer RightFootRenderer;
            public readonly List<Vector3> Waypoints = new List<Vector3>(32);
            public readonly List<float> CumulativeDist = new List<float>(32);
            public float TotalPathLength;
            public bool Active;
            public int SlotIndex;
            public Vector3 StartPos;
            public Vector3 StagePos;
            public Vector3 EndPos;
            public float Elapsed;
            public float RunDuration;
            public float LeapDuration;
            public float BaseScale;
            public float StridePhase;
            public float DustTimer;
            public float FloorY;
        }

        private sealed class WormVisualPool
        {
            public Renderer Head;
            public Transform HeadTransform;
            public Renderer[] Segments;
            public Transform[] SegmentTransforms;
            public GeckoSkin Skin;
            public float BoundCellSize;
            public int BoundSegmentCapacity;
            public bool IsHeadActive;
            public int ActiveSegmentCount;
            public int LastColorIndex;
            public WormTrail Trail;
        }

        /// <summary>
        /// Gắn mô phỏng <see cref="WormSim"/>, khay, view tranh và bảng màu; khởi tạo hoặc tái dùng pool đốt thân cho mỗi ô khay.
        /// </summary>
        public void Init(
            WormSim sim,
            TrayModel tray,
            PictureView picture,
            Color[] palette,
            WormConfig config = null,
            TrayView trayView = null)
        {
            if (_sim != null)
            {
                _sim.RunnerLaunched -= OnRunnerLaunched;
            }

            HideAllRunners();

            _sim = sim;
            _tray = tray;
            _picture = picture;
            _trayView = trayView;
            _palette = palette;
            _maxVisibleSegments = config != null && config.MaxVisibleSegments > 0
                ? config.MaxVisibleSegments
                : DefaultMaxVisibleSegments;

            if (_trayView != null)
            {
                _trayView.KeepHeadOpenInTray = runBlocksToMouth;
            }

            if (skinTemplate != null && skinTemplate.transform.IsChildOf(transform))
            {
                skinTemplate.gameObject.SetActive(false);
            }

            if (_sim == null || _tray == null || _picture == null)
            {
                HideAllPools();
                return;
            }

            _sim.SimultaneousRunnerMode = runBlocksToMouth;
            _sim.RunnerLaunched += OnRunnerLaunched;
            EnsurePools(_sim.Worms.Count, _maxVisibleSegments);
            HideAllPools();
            ResetCachedColors();
        }

        private void OnDestroy()
        {
            if (_sim != null)
            {
                _sim.RunnerLaunched -= OnRunnerLaunched;
            }

            if (_runnerBodyMesh != null)
            {
                Destroy(_runnerBodyMesh);
                _runnerBodyMesh = null;
            }

            if (_runnerFootMesh != null)
            {
                Destroy(_runnerFootMesh);
                _runnerFootMesh = null;
            }

            if (_runnerDustMat != null)
            {
                Destroy(_runnerDustMat);
                _runnerDustMat = null;
            }
        }

        private void LateUpdate()
        {
            if (_sim == null || _tray == null || _picture == null || _pools == null)
            {
                return;
            }

            if (runBlocksToMouth)
            {
                HideAllPools();
                UpdateRunners(Time.deltaTime);
                return;
            }

            float pixelSize = _picture.PixelSize;
            if (pixelSize <= 0f)
            {
                HideAllPools();
                return;
            }

            IReadOnlyList<Worm> worms = _sim.Worms;
            IReadOnlyList<TraySlot> slots = _tray.Slots;
            int count = worms.Count < _pools.Length ? worms.Count : _pools.Length;

            float visualScale = Mathf.Clamp(TargetPictureGeckoSize / pixelSize, MinPictureGeckoScale, MaxPictureGeckoScale);
            float visualSize = pixelSize * visualScale;
            float segDiameter = visualSize * segmentScaleFactor;
            float headDiameter = visualSize * headScaleFactor;
            Vector3 segScale = new Vector3(segDiameter, segDiameter, segDiameter);
            Vector3 headScale = new Vector3(headDiameter, headDiameter, headDiameter);
            // Hạ rắn từ trên mặt khối xuống rãnh: bụng chạm đáy tranh (khối hai bên che bớt hông).
            float sinkToFloor = Mathf.Max(0f,
                (_picture.SurfaceY + WormBaseHeight - PictureGeometry.PixelHeight) - (_picture.FloorY + (WormBellyRatio * visualSize)));

            for (int w = 0; w < count; w++)
            {
                Worm worm = worms[w];
                WormVisualPool pool = _pools[w];

                IReadOnlyList<Cell> body = worm.Body;
                int bodyCount = body.Count;
                int slotIndex = worm.SlotIndex;

                if (bodyCount == 0 || slotIndex < 0 || slotIndex >= slots.Count || !slots[slotIndex].IsOccupied)
                {
                    HidePool(pool);
                    continue;
                }

                TraySlot slot = slots[slotIndex];
                int colorIndex = slot.Color;
                bool colorChanged = pool.LastColorIndex != colorIndex;
                Color wormColor = ResolvePaletteColor(colorIndex);
                bool useSkin = pool.Skin != null;

                if (!useSkin)
                {
                    if (_sharedPropBlock == null)
                    {
                        _sharedPropBlock = new MaterialPropertyBlock();
                    }

                    _sharedPropBlock.Clear();
                    _sharedPropBlock.SetColor(BaseColorId, wormColor);
                }

                int drawCount = bodyCount < _maxVisibleSegments ? bodyCount : _maxVisibleSegments;
                float y = _picture.SurfaceY + (WormBaseHeight - PictureGeometry.PixelHeight)
                    + (WormSlotHeightStep * slotIndex) - sinkToFloor;
                // Camera nghiêng: rắn cao hơn mặt khối thì hiện lệch lên màn hình; dời về phía camera cho khớp khe đang ăn.
                Vector3 tiltShift = Vector3.back * ((y - _picture.SurfaceY) * _picture.TiltCot);
                float t = Mathf.Clamp01(worm.StepProgress);
                IReadOnlyList<Cell> prevBody = worm.PrevBody;
                PictureGeometry.FitResult fit = _picture.CurrentFit;
                Cell door = new Cell(WormSim.DoorRow(fit.Height), WormSim.DoorColumn(slotIndex, fit.Width));
                // Ô ảo dưới ô cửa = đoạn nhảy xuống lỗ khay (WormSim.HopSteps); cửa.R + HopSteps + 1 là lòng lỗ.
                Cell inHole = new Cell(door.R + WormSim.HopSteps + 1, door.C);
                pool.Trail.Observe(body, inHole);
                Vector3 mouth = Vector3.zero;
                bool hasHole = _trayView != null && _trayView.TryGetHoleWorldPosition(slotIndex, out mouth);
                bool returning = worm.State == WormState.Back || worm.State == WormState.In;
                bool useMouth = hasHole;
                // Ở bước In đầu tiên, vị trí trước vẫn là đầu thật tại cửa.
                // Sau bước đó phần tử 0 là một đốt thân đang trượt qua cửa.
                bool headVisible = worm.State != WormState.In || worm.HeadEnteringHole;
                bool submergedAnchor = useSkin && useMouth && !headVisible;
                bool drawHeadJoint = (useSkin || headVisible) && pool.Head != null;
                int bodyStartIndex = drawHeadJoint && !submergedAnchor ? 1 : 0;
                // Chìm theo hướng nhìn camera (không thẳng đứng): camera nghiêng thì phần dưới mép vẫn nằm trong vòng lỗ trên màn hình.
                Vector3 belowLip = new Vector3(mouth.x, Mathf.Min(y, mouth.y), mouth.z)
                    + (GeckoSkin.CameraFacingRotation * Vector3.forward * (visualSize * HoleDepthInCells));

                // Cung nhảy ô cửa (mép tranh ngay trên lỗ) ↔ miệng lỗ; khớp ở ô ảo k bước dưới cửa nằm ở k / HopSteps cung.
                Vector3 lipPoint = new Vector3(mouth.x, y, mouth.z);
                if (hasHole)
                {
                    BuildDoorArc(CellWorld(door), lipPoint, door);
                }

                if (drawHeadJoint)
                {
                    Cell currHead = body[0];
                    Cell prevHead = prevBody.Count > 0 ? prevBody[0] : currHead;
                    Vector3 prevWorld = (_picture.CellToWorld(prevHead.R, prevHead.C) + tiltShift);
                    Vector3 currWorld = (_picture.CellToWorld(currHead.R, currHead.C) + tiltShift);
                    Vector3 headPos = JointPosition(prevHead, currHead, prevWorld, currWorld);
                    Vector3 moveDir = ResolveHeadDirection(worm, prevWorld, currWorld, body);

                    if (worm.TurnSides.Count > 0 && worm.TurnSides[0] != default)
                    {
                        Cell side = worm.TurnSides[0];
                        Vector3 from = prevWorld;
                        Vector3 to = currWorld;
                        from.y = to.y = y;
                        headPos = CornerPosition(from, to, side, fit.PixelSize, fit.RowPitch, t);
                        Vector3 before = CornerPosition(from, to, side, fit.PixelSize, fit.RowPitch, Mathf.Max(0f, t - 0.01f));
                        Vector3 after = CornerPosition(from, to, side, fit.PixelSize, fit.RowPitch, Mathf.Min(1f, t + 0.01f));
                        moveDir = (after - before).normalized;
                    }

                    if (!submergedAnchor && TryHopJoint(prevHead, currHead, out Vector3 arcHead, out Vector3 arcHeadDir))
                    {
                        headPos = arcHead;
                        Vector3 flatDir = Vector3.ProjectOnPlane(arcHeadDir, Vector3.up);
                        if (flatDir.sqrMagnitude > DirectionEpsilonSqr)
                        {
                            moveDir = flatDir.normalized;
                        }
                    }

                    bool headActivatedNow = !pool.IsHeadActive;
                    if (headActivatedNow)
                    {
                        pool.Head.gameObject.SetActive(true);
                        pool.IsHeadActive = true;
                    }

                    pool.HeadTransform.position = submergedAnchor ? belowLip : headPos;
                    pool.HeadTransform.rotation = Quaternion.LookRotation(moveDir, Vector3.up);
                    pool.HeadTransform.localScale = headScale;
                    if (worm.PendingEat && !submergedAnchor)
                    {
                        // Khối sắp ăn co lại rồi bị hút vào mũi đầu (trước khớp đầu theo hướng bò).
                        _picture.PullPixelToMouth(currHead, headPos + (moveDir * (MouthAheadCells * visualSize)), t);
                    }

                    if (!useSkin && (colorChanged || headActivatedNow))
                    {
                        pool.Head.SetPropertyBlock(_sharedPropBlock);
                    }
                }
                else if (pool.IsHeadActive && pool.Head != null)
                {
                    pool.Head.gameObject.SetActive(false);
                    pool.IsHeadActive = false;
                }

                int neededSegments = drawCount - bodyStartIndex;
                if (neededSegments > pool.Segments.Length)
                {
                    neededSegments = pool.Segments.Length;
                }

                for (int s = 0; s < neededSegments; s++)
                {
                    int bodyIndex = bodyStartIndex + s;
                    Cell currCell = body[bodyIndex];
                    Cell prevCell = bodyIndex < prevBody.Count ? prevBody[bodyIndex] : currCell;
                    Vector3 prevPos = (_picture.CellToWorld(prevCell.R, prevCell.C) + tiltShift);
                    Vector3 currPos = (_picture.CellToWorld(currCell.R, currCell.C) + tiltShift);
                    Vector3 segPos = JointPosition(prevCell, currCell, prevPos, currPos);
                    if (bodyIndex < worm.TurnSides.Count && worm.TurnSides[bodyIndex] != default)
                    {
                        Vector3 from = prevPos;
                        Vector3 to = currPos;
                        from.y = to.y = y;
                        segPos = CornerPosition(from, to, worm.TurnSides[bodyIndex], fit.PixelSize, fit.RowPitch, t);
                    }

                    if (TryHopJoint(prevCell, currCell, out Vector3 arcSeg, out _))
                    {
                        segPos = arcSeg;
                    }

                    bool segActivatedNow = s >= pool.ActiveSegmentCount;
                    if (segActivatedNow)
                    {
                        pool.Segments[s].gameObject.SetActive(true);
                    }

                    pool.SegmentTransforms[s].position = segPos;
                    pool.SegmentTransforms[s].localScale = segScale;

                    if (!useSkin && (colorChanged || segActivatedNow))
                    {
                        pool.Segments[s].SetPropertyBlock(_sharedPropBlock);
                    }
                }

                // Thân ngắn: nối thêm đốt ảo theo vết đuôi (lúc mới chui ra thì nằm trong lòng lỗ) để đủ 4 chân.
                int jointCount = bodyStartIndex + neededSegments;
                int virtualCount = returning ? 0 : minVisibleJoints - jointCount;
                if (virtualCount > pool.Trail.Capacity)
                {
                    virtualCount = pool.Trail.Capacity;
                }

                if (virtualCount > pool.Segments.Length - neededSegments)
                {
                    virtualCount = pool.Segments.Length - neededSegments;
                }

                for (int v = 0; v < virtualCount; v++)
                {
                    int s = neededSegments + v;
                    Cell prevCell = pool.Trail.Prev(v);
                    Cell currCell = pool.Trail.Curr(v);
                    // Đốt ảo còn trong đoạn nhảy / lòng lỗ được chồng lên thân (đang trồi dần ra).
                    if ((prevCell.R <= door.R || currCell.R <= door.R)
                        && OverlapsBody(prevCell, currCell, prevBody, body))
                    {
                        virtualCount = v;
                        break;
                    }

                    if (!TryHopJoint(prevCell, currCell, out Vector3 segPos, out _))
                    {
                        Vector3 prevPos = (_picture.CellToWorld(prevCell.R, prevCell.C) + tiltShift);
                        Vector3 currPos = (_picture.CellToWorld(currCell.R, currCell.C) + tiltShift);
                        segPos = JointPosition(prevCell, currCell, prevPos, currPos);
                    }

                    bool segActivatedNow = s >= pool.ActiveSegmentCount;
                    if (segActivatedNow)
                    {
                        pool.Segments[s].gameObject.SetActive(true);
                    }

                    pool.SegmentTransforms[s].position = segPos;
                    pool.SegmentTransforms[s].localScale = segScale;

                    if (!useSkin && (colorChanged || segActivatedNow))
                    {
                        pool.Segments[s].SetPropertyBlock(_sharedPropBlock);
                    }
                }

                if (virtualCount > 0)
                {
                    neededSegments += virtualCount;
                }

                for (int s = neededSegments; s < pool.ActiveSegmentCount; s++)
                {
                    pool.Segments[s].gameObject.SetActive(false);
                }

                if (useSkin)
                {
                    bool needsBind = !Mathf.Approximately(pool.BoundCellSize, pixelSize)
                        || pool.BoundSegmentCapacity != pool.SegmentTransforms.Length;
                    if (needsBind)
                    {
                        pool.HeadTransform.localScale = headScale;
                        for (int s = 0; s < pool.SegmentTransforms.Length; s++)
                        {
                            pool.SegmentTransforms[s].localScale = segScale;
                        }

                        pool.Skin.Bind(pool.HeadTransform, pool.SegmentTransforms, pixelSize, visualScale);
                        pool.BoundCellSize = pixelSize;
                        pool.BoundSegmentCapacity = pool.SegmentTransforms.Length;
                    }

                    float skinY = _picture.SurfaceY
                        + SkinLiftAboveTray
                        + (SkinBaseClearanceRatio * pixelSize)
                        + (WormSlotHeightStep * slotIndex)
                        - sinkToFloor;
                    pool.Skin.transform.position = new Vector3(0f, skinY, 0f);
                    pool.Skin.SetJointHeightReference(useMouth ? y : (float?)null);

                    bool skinActivatedNow = !pool.Skin.gameObject.activeSelf;
                    if (skinActivatedNow)
                    {
                        pool.Skin.gameObject.SetActive(true);
                    }

                    pool.Skin.SetHeadVisible(headVisible);
                    pool.Skin.SetMouthOpen(worm.PendingEat);
                    pool.Skin.SetActiveCount((drawHeadJoint ? 1 : 0) + neededSegments);
                    pool.Skin.SetVisible(true);

                    if (colorChanged || skinActivatedNow || needsBind)
                    {
                        pool.Skin.SetColor(wormColor);
                    }
                }

                pool.ActiveSegmentCount = neededSegments;
                pool.LastColorIndex = colorIndex;

                Vector3 CellWorld(Cell cell)
                {
                    Vector3 world = _picture.CellToWorld(cell.R, cell.C) + tiltShift;
                    world.y = y;
                    return world;
                }

                // Khớp đi giữa hai ô mà có ô ảo dưới cửa (đoạn nhảy / lòng lỗ): vị trí trên cung và hướng đi.
                bool TryHopJoint(Cell previous, Cell current, out Vector3 position, out Vector3 direction)
                {
                    position = default;
                    direction = default;
                    if (!hasHole || (previous.R <= door.R && current.R <= door.R))
                    {
                        return false;
                    }

                    float kPrevious = Mathf.Max(0, previous.R - door.R);
                    float kCurrent = Mathf.Max(0, current.R - door.R);
                    float k = Mathf.Lerp(kPrevious, kCurrent, t);
                    position = HopPoint(k);
                    direction = HopPoint(k + (kCurrent >= kPrevious ? 0.05f : -0.05f)) - position;
                    return true;
                }

                // k = số bước dưới ô cửa: 0 ô cửa, HopSteps miệng lỗ, HopSteps + 1 lòng lỗ.
                Vector3 HopPoint(float k)
                {
                    if (k <= 0f)
                    {
                        return CellWorld(door);
                    }

                    if (k <= WormSim.HopSteps)
                    {
                        return SampleDoorArc(k / WormSim.HopSteps, out _);
                    }

                    return Vector3.Lerp(lipPoint, belowLip, Mathf.Clamp01(k - WormSim.HopSteps));
                }

                Vector3 JointPosition(Cell previous, Cell current, Vector3 from, Vector3 to)
                {
                    from.y = y;
                    to.y = y;
                    return Vector3.LerpUnclamped(from, to, t);
                }
            }
        }

        private static bool OverlapsBody(Cell previous, Cell current, IReadOnlyList<Cell> prevBody, IReadOnlyList<Cell> body)
        {
            for (int i = 0; i < body.Count; i++)
            {
                Cell previousJoint = i < prevBody.Count ? prevBody[i] : body[i];
                if (body[i] == current || previousJoint == previous || (body[i] == previous && previousJoint == current))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 CornerPosition(Vector3 from, Vector3 to, Cell side, float cellSize, float rowPitch, float t)
        {
            // P1 giữ đầu hướng vào ô lõm, P2 uốn lệch sang bên, P3 đưa đầu về hướng ra.
            Vector3 intoPocket = (from - to).normalized * cellSize;
            Vector3 sideways = new Vector3(side.C * cellSize, 0f, -side.R * rowPitch);
            Vector3 p1 = from + intoPocket * 0.35f;
            Vector3 p2 = p1 + sideways * 0.55f;
            Vector3 p3 = to + intoPocket * 0.25f;
            float u = 1f - t;
            return from * (u * u * u * u) + p1 * (4f * u * u * u * t)
                + p2 * (6f * u * u * t * t) + p3 * (4f * u * t * t * t) + to * (t * t * t * t);
        }

        private Vector3 ResolveHeadDirection(
            Worm worm,
            Vector3 prevHeadWorld,
            Vector3 currHeadWorld,
            IReadOnlyList<Cell> body)
        {
            Vector3 delta = currHeadWorld - prevHeadWorld;
            delta.y = 0f;
            if (delta.sqrMagnitude > DirectionEpsilonSqr)
            {
                return delta.normalized;
            }

            // Dùng hướng di chuyển lưu trong model khi vừa chui ra cửa hoặc đứng chờ (kể cả khi thân chỉ có 1 đốt, luật 11).
            Cell dir = worm.Direction;
            if (dir.R != 0 || dir.C != 0)
            {
                Vector3 modelDir = new Vector3(dir.C, 0f, -dir.R);
                if (modelDir.sqrMagnitude > DirectionEpsilonSqr)
                {
                    return modelDir.normalized;
                }
            }

            if (body.Count >= 2)
            {
                Vector3 neckWorld = _picture.CellToWorld(body[1].R, body[1].C);
                Vector3 bodyDir = currHeadWorld - neckWorld;
                bodyDir.y = 0f;
                if (bodyDir.sqrMagnitude > DirectionEpsilonSqr)
                {
                    return bodyDir.normalized;
                }
            }

            return Vector3.forward;
        }

        private void EnsurePools(int wormCount, int maxSegments)
        {
            if (segmentTemplate == null || headTemplate == null)
            {
                Debug.LogError($"[{name}] Thiếu segmentTemplate hoặc headTemplate trong WormView.", this);
                return;
            }

            Transform parent = container != null ? container : transform;

            if (_pools == null || _pools.Length < wormCount)
            {
                WormVisualPool[] grown = new WormVisualPool[wormCount];
                int existing = _pools != null ? _pools.Length : 0;
                for (int i = 0; i < existing; i++)
                {
                    grown[i] = _pools[i];
                }

                _pools = grown;
            }

            for (int w = 0; w < wormCount; w++)
            {
                WormVisualPool pool = _pools[w];
                if (pool == null)
                {
                    Renderer headInstance = Instantiate(headTemplate, parent);
                    headInstance.gameObject.SetActive(false);

                    GeckoSkin skinInstance = null;
                    if (skinTemplate != null)
                    {
                        skinInstance = Instantiate(skinTemplate, parent);
                        skinInstance.SetVisible(false);
                        skinInstance.HeadLiesFlat = true;
                        skinInstance.gameObject.SetActive(false);
                        headInstance.enabled = false;
                        DisablePlaceholderChildren(headInstance.transform);
                    }

                    pool = new WormVisualPool
                    {
                        Head = headInstance,
                        HeadTransform = headInstance.transform,
                        Segments = new Renderer[maxSegments],
                        SegmentTransforms = new Transform[maxSegments],
                        Skin = skinInstance,
                        BoundCellSize = -1f,
                        BoundSegmentCapacity = 0,
                        IsHeadActive = false,
                        ActiveSegmentCount = 0,
                        LastColorIndex = UnsetColorIndex,
                        Trail = new WormTrail(MaxTrailSegments),
                    };

                    for (int s = 0; s < maxSegments; s++)
                    {
                        Renderer segInstance = Instantiate(segmentTemplate, parent);
                        if (skinInstance != null)
                        {
                            segInstance.enabled = false;
                        }

                        segInstance.gameObject.SetActive(false);
                        pool.Segments[s] = segInstance;
                        pool.SegmentTransforms[s] = segInstance.transform;
                    }

                    _pools[w] = pool;
                }
                else
                {
                    if (pool.Skin == null && skinTemplate != null)
                    {
                        GeckoSkin skinInstance = Instantiate(skinTemplate, parent);
                        skinInstance.SetVisible(false);
                        skinInstance.HeadLiesFlat = true;
                        skinInstance.gameObject.SetActive(false);
                        pool.Skin = skinInstance;
                        pool.BoundCellSize = -1f;
                        pool.BoundSegmentCapacity = 0;

                        if (pool.Head != null)
                        {
                            pool.Head.enabled = false;
                            DisablePlaceholderChildren(pool.HeadTransform);
                        }

                        for (int s = 0; s < pool.Segments.Length; s++)
                        {
                            if (pool.Segments[s] != null)
                            {
                                pool.Segments[s].enabled = false;
                            }
                        }
                    }

                    if (pool.Segments.Length < maxSegments)
                    {
                        int oldLen = pool.Segments.Length;
                        Renderer[] grownSegs = new Renderer[maxSegments];
                        Transform[] grownTransforms = new Transform[maxSegments];

                        for (int s = 0; s < oldLen; s++)
                        {
                            grownSegs[s] = pool.Segments[s];
                            grownTransforms[s] = pool.SegmentTransforms[s];
                        }

                        for (int s = oldLen; s < maxSegments; s++)
                        {
                            Renderer segInstance = Instantiate(segmentTemplate, parent);
                            if (pool.Skin != null)
                            {
                                segInstance.enabled = false;
                            }

                            segInstance.gameObject.SetActive(false);
                            grownSegs[s] = segInstance;
                            grownTransforms[s] = segInstance.transform;
                        }

                        pool.Segments = grownSegs;
                        pool.SegmentTransforms = grownTransforms;
                        pool.BoundSegmentCapacity = 0;
                    }
                }
            }
        }

        private void HideAllPools()
        {
            if (_pools == null)
            {
                return;
            }

            for (int i = 0; i < _pools.Length; i++)
            {
                if (_pools[i] != null)
                {
                    HidePool(_pools[i]);
                }
            }
        }

        /// <summary>
        /// Dựng vòng cung Bezier bậc 2 từ điểm cất cánh <paramref name="start"/> tới miệng lỗ <paramref name="lip"/>,
        /// đỉnh nâng lên và lệch ra phía ngoài tranh; lập bảng độ dài để lấy mẫu đều theo quãng đường.
        /// </summary>
        private void BuildDoorArc(Vector3 start, Vector3 lip, Cell door)
        {
            float span = Vector3.ProjectOnPlane(lip - start, Vector3.up).magnitude;
            int width = _picture.CurrentFit.Width;
            float side = door.C < (width - 1) * 0.5f ? -1f : 1f;
            Vector3 control = ((start + lip) * 0.5f)
                + (Vector3.up * (span * DoorArcLiftRatio))
                + (Vector3.right * (side * span * DoorArcSideRatio));

            float total = 0f;
            Vector3 previous = start;
            for (int i = 0; i <= DoorArcSamples; i++)
            {
                float u = i / (float)DoorArcSamples;
                float a = 1f - u;
                Vector3 point = (a * a * start) + (2f * a * u * control) + (u * u * lip);
                total += i == 0 ? 0f : Vector3.Distance(previous, point);
                _arcPoints[i] = point;
                _arcLengths[i] = total;
                previous = point;
            }
        }

        /// <summary>Lấy điểm trên vòng cung ở tỉ lệ quãng đường <paramref name="fraction"/> (0 = cất cánh, 1 = miệng lỗ).</summary>
        private Vector3 SampleDoorArc(float fraction, out Vector3 tangent)
        {
            float target = Mathf.Clamp01(fraction) * _arcLengths[DoorArcSamples];
            int i = 1;
            while (i < DoorArcSamples && _arcLengths[i] < target)
            {
                i++;
            }

            float segment = _arcLengths[i] - _arcLengths[i - 1];
            float k = segment > 1e-6f ? (target - _arcLengths[i - 1]) / segment : 0f;
            tangent = _arcPoints[i] - _arcPoints[i - 1];
            return Vector3.Lerp(_arcPoints[i - 1], _arcPoints[i], k);
        }

        private static void HidePool(WormVisualPool pool)
        {
            if (pool.IsHeadActive && pool.Head != null)
            {
                pool.Head.gameObject.SetActive(false);
                pool.IsHeadActive = false;
            }

            for (int s = 0; s < pool.ActiveSegmentCount; s++)
            {
                pool.Segments[s].gameObject.SetActive(false);
            }

            pool.ActiveSegmentCount = 0;
            pool.Trail?.Reset();

            if (pool.Skin != null)
            {
                pool.Skin.SetActiveCount(0);
                pool.Skin.SetVisible(false);
                if (pool.Skin.gameObject.activeSelf)
                {
                    pool.Skin.gameObject.SetActive(false);
                }
            }
        }

        private static void DisablePlaceholderChildren(Transform parentTransform)
        {
            if (parentTransform == null)
            {
                return;
            }

            int childCount = parentTransform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                parentTransform.GetChild(i).gameObject.SetActive(false);
            }
        }

        private void ResetCachedColors()
        {
            if (_pools == null)
            {
                return;
            }

            for (int i = 0; i < _pools.Length; i++)
            {
                if (_pools[i] != null)
                {
                    _pools[i].LastColorIndex = UnsetColorIndex;
                }
            }
        }

        private Color ResolvePaletteColor(int colorIndex)
        {
            if (_palette != null && colorIndex >= 0 && colorIndex < _palette.Length)
            {
                return _palette[colorIndex];
            }

            return MissingPaletteColor;
        }

        private void OnRunnerLaunched(int slotIndex, Cell pixelCell, IReadOnlyList<Cell> gridPath)
        {
            if (!runBlocksToMouth || _picture == null || _tray == null)
            {
                return;
            }

            if (slotIndex < 0 || slotIndex >= _tray.Slots.Count)
            {
                return;
            }

            float pixelSize = _picture.PixelSize;
            if (pixelSize <= 0f)
            {
                return;
            }

            Vector3 startPos = _picture.CellToWorld(pixelCell.R, pixelCell.C);
            startPos.y = _picture.SurfaceY;

            Vector3 endPos;
            if (_trayView != null && _trayView.TryGetMouthWorldPosition(slotIndex, out Vector3 mouthPos))
            {
                endPos = mouthPos;
            }
            else if (_trayView != null)
            {
                endPos = _trayView.SlotWorldPosition(slotIndex);
            }
            else
            {
                endPos = startPos + Vector3.back * 2f;
            }

            Color blockColor = ResolvePaletteColor(_tray.Slots[slotIndex].Color);
            SpawnRunner(slotIndex, startPos, endPos, pixelSize, blockColor, gridPath);
        }

        private void SpawnRunner(int slotIndex, Vector3 startPos, Vector3 endPos, float pixelSize, Color color, IReadOnlyList<Cell> gridPath)
        {
            PixelRunner runner = AcquireRunner();
            if (runner == null)
            {
                return;
            }

            float floorY = startPos.y;
            runner.Waypoints.Clear();
            runner.CumulativeDist.Clear();

            // Dựng chuỗi điểm chạy đúng theo đường BFS qua các ô trống & hành lang (tuyệt đối không cắt qua khối tĩnh).
            float jitterScale = pixelSize * 0.14f;
            if (gridPath != null && gridPath.Count > 0)
            {
                for (int i = 0; i < gridPath.Count; i++)
                {
                    Cell c = gridPath[i];
                    Vector3 wp = _picture.CellToWorld(c.R, c.C);
                    wp.y = floorY;
                    if (i > 0 && i < gridPath.Count - 1)
                    {
                        wp.x += UnityEngine.Random.Range(-jitterScale, jitterScale);
                        wp.z += UnityEngine.Random.Range(-jitterScale, jitterScale);
                    }

                    if (runner.Waypoints.Count == 0 || (wp - runner.Waypoints[runner.Waypoints.Count - 1]).sqrMagnitude > 0.0004f)
                    {
                        runner.Waypoints.Add(wp);
                    }
                }
            }
            else
            {
                runner.Waypoints.Add(startPos);
            }

            // Điểm lấy đà ngay trên hành lang phía trước miệng rắn (giữ trục Z >= hành lang để không cắt ngang khung).
            Vector3 lastWp = runner.Waypoints[runner.Waypoints.Count - 1];
            Vector3 stagePos = new Vector3(
                endPos.x + UnityEngine.Random.Range(-0.20f, 0.20f),
                floorY,
                Mathf.Min(lastWp.z, endPos.z + 0.90f));
            if ((stagePos - lastWp).sqrMagnitude > 0.001f)
            {
                runner.Waypoints.Add(stagePos);
            }
            else
            {
                stagePos = lastWp;
            }

            // Tính độ dài tích lũy dọc đường đi.
            float totalLen = 0f;
            runner.CumulativeDist.Add(0f);
            for (int i = 1; i < runner.Waypoints.Count; i++)
            {
                totalLen += Vector3.Distance(runner.Waypoints[i - 1], runner.Waypoints[i]);
                runner.CumulativeDist.Add(totalLen);
            }

            runner.TotalPathLength = totalLen;
            runner.Active = true;
            runner.SlotIndex = slotIndex;
            runner.StartPos = runner.Waypoints[0];
            runner.StagePos = stagePos;
            runner.EndPos = endPos;
            runner.FloorY = floorY;
            runner.Elapsed = 0f;
            runner.RunDuration = Mathf.Clamp(totalLen / Mathf.Max(1f, runnerSpeed), 0.14f, 1.35f);
            runner.LeapDuration = 0.28f;
            runner.BaseScale = Mathf.Max(0.22f, pixelSize * 1.06f);
            runner.StridePhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            runner.DustTimer = UnityEngine.Random.Range(0f, 0.05f);

            ApplyRunnerColor(runner, color);

            runner.Root.position = runner.StartPos;
            runner.Root.rotation = Quaternion.identity;
            runner.Root.localScale = Vector3.one * runner.BaseScale;
            runner.Root.gameObject.SetActive(true);
        }

        private static void SampleWaypoints(PixelRunner r, float dist, out Vector3 position, out Vector3 tangent)
        {
            int count = r.Waypoints.Count;
            if (count == 0)
            {
                position = r.StartPos;
                tangent = Vector3.back;
                return;
            }

            if (count == 1 || r.TotalPathLength <= 0.0001f)
            {
                position = r.Waypoints[0];
                tangent = Vector3.back;
                return;
            }

            float clamped = Mathf.Clamp(dist, 0f, r.TotalPathLength);
            int seg = 0;
            while (seg < count - 2 && r.CumulativeDist[seg + 1] < clamped)
            {
                seg++;
            }

            float d0 = r.CumulativeDist[seg];
            float d1 = r.CumulativeDist[seg + 1];
            float span = d1 - d0;
            float f = span > 0.0001f ? Mathf.Clamp01((clamped - d0) / span) : 0f;
            Vector3 p0 = r.Waypoints[seg];
            Vector3 p1 = r.Waypoints[seg + 1];
            position = Vector3.Lerp(p0, p1, f);
            Vector3 dir = p1 - p0;
            dir.y = 0f;
            tangent = dir.sqrMagnitude > DirectionEpsilonSqr ? dir.normalized : Vector3.back;
        }

        private void UpdateRunners(float dt)
        {
            if (dt <= 0f || _runnerPool.Count == 0)
            {
                return;
            }

            const float standUpDuration = 0.09f;

            for (int i = 0; i < _runnerPool.Count; i++)
            {
                PixelRunner r = _runnerPool[i];
                if (!r.Active || r.Root == null)
                {
                    continue;
                }

                r.Elapsed += dt;

                // Cập nhật đích theo miệng rắn (nếu bố cục thay đổi).
                if (_trayView != null && _trayView.TryGetMouthWorldPosition(r.SlotIndex, out Vector3 liveMouth))
                {
                    r.EndPos = liveMouth;
                }

                // Pha 0: Bật đứng dậy + squash-stretch tại chỗ trước khi lao chạy.
                if (r.Elapsed < standUpDuration)
                {
                    float s = r.Elapsed / standUpDuration;
                    float wave = Mathf.Sin(s * Mathf.PI);
                    float popY = wave * 0.28f * r.BaseScale;
                    float stretchY = 1f + (wave * 0.26f);
                    float squashXZ = 1f - (wave * 0.12f);
                    r.Root.position = new Vector3(r.StartPos.x, r.StartPos.y + popY, r.StartPos.z);
                    r.Root.localScale = new Vector3(r.BaseScale * squashXZ, r.BaseScale * stretchY, r.BaseScale * squashXZ);
                    continue;
                }

                float afterStand = r.Elapsed - standUpDuration;

                // Pha 1: Chạy lon ton dọc theo chuỗi ô trống (tránh khối tĩnh) về sát phía trên miệng rắn.
                if (afterStand < r.RunDuration)
                {
                    float u = r.RunDuration > 0.001f ? afterStand / r.RunDuration : 1f;
                    SampleWaypoints(r, u * r.TotalPathLength, out Vector3 pos, out Vector3 tangent);

                    r.StridePhase += dt * runnerStrideFreq;
                    float strideSin = Mathf.Sin(r.StridePhase);
                    float stepHop = Mathf.Abs(strideSin) * 0.15f * r.BaseScale;
                    pos.y = r.FloorY + stepHop;

                    Quaternion targetFacing = tangent.sqrMagnitude > DirectionEpsilonSqr
                        ? Quaternion.LookRotation(-tangent, Vector3.up)
                        : Quaternion.identity;
                    float waddleRoll = strideSin * 18f;
                    Quaternion targetRot = targetFacing * Quaternion.Euler(-14f, 0f, waddleRoll);
                    r.Root.position = pos;
                    r.Root.rotation = Quaternion.Slerp(r.Root.rotation, targetRot, Mathf.Clamp01(dt * 20f));
                    r.Root.localScale = Vector3.one * r.BaseScale;

                    ApplyRunnerFeet(r, strideSin);

                    r.DustTimer -= dt;
                    if (r.DustTimer <= 0f)
                    {
                        r.DustTimer = 0.075f;
                        EmitRunnerDust(new Vector3(pos.x, r.FloorY + 0.04f, pos.z) - (tangent * (0.18f * r.BaseScale)), r.BaseScale);
                    }

                    continue;
                }

                // Pha 2A: Nhún lấy đà nhanh (crouch anticipation) trước khi bật nhảy vào miệng rắn.
                const float crouchDuration = 0.065f;
                float afterRun = afterStand - r.RunDuration;
                Vector3 diveDir = r.EndPos - r.StagePos;
                diveDir.y = 0f;
                Quaternion diveFacing = diveDir.sqrMagnitude > DirectionEpsilonSqr
                    ? Quaternion.LookRotation(-diveDir.normalized, Vector3.up)
                    : Quaternion.identity;

                if (afterRun < crouchDuration)
                {
                    float c = afterRun / crouchDuration;
                    float squash = Mathf.Sin(c * Mathf.PI);
                    float sy = 1f - (squash * 0.28f);
                    float sxz = 1f + (squash * 0.18f);
                    r.Root.position = new Vector3(r.StagePos.x, r.FloorY - (squash * 0.05f * r.BaseScale), r.StagePos.z);
                    r.Root.rotation = diveFacing * Quaternion.Euler(10f * squash, 0f, 0f);
                    r.Root.localScale = new Vector3(r.BaseScale * sxz, r.BaseScale * sy, r.BaseScale * sxz);
                    ApplyRunnerFeet(r, 0f);
                    continue;
                }

                // Pha 2B: Bật nhảy vòm cao qua mép khung, co 2 chân về sau rồi chúi đầu lao tọt vào miệng rắn.
                float leapElapsed = afterRun - crouchDuration;
                float lt = r.LeapDuration > 0.001f ? leapElapsed / r.LeapDuration : 1f;
                if (lt >= 1f)
                {
                    r.Active = false;
                    r.Root.gameObject.SetActive(false);
                    _sim?.NotifyRunnerArrived(r.SlotIndex);
                    PulseSlotEatThrottled(r.SlotIndex);
                    continue;
                }

                // Quỹ đạo parabol rõ nét (đỉnh cao ở lt = 0.45 để thấy rõ cú bật nhảy từ camera nghiêng 45°).
                float arc = 4f * lt * (1f - lt);
                Vector3 leapPos = Vector3.Lerp(r.StagePos, r.EndPos, lt);
                leapPos.y = Mathf.Lerp(r.FloorY, r.EndPos.y, lt) + (arc * runnerDiveArcHeight);

                float takeoffStretch = lt < 0.35f ? Mathf.Sin((lt / 0.35f) * Mathf.PI) : 0f;
                float divePitch = Mathf.Lerp(-12f, -118f, lt * lt);
                r.Root.position = leapPos;
                r.Root.rotation = diveFacing * Quaternion.Euler(divePitch, 0f, 0f);

                float scaleMult = lt > 0.62f ? Mathf.Lerp(1f, 0.16f, (lt - 0.62f) / 0.38f) : 1f;
                float sxzLeap = scaleMult * (1f - (takeoffStretch * 0.15f));
                float syLeap = scaleMult * (1f + (takeoffStretch * 0.28f));
                r.Root.localScale = new Vector3(r.BaseScale * sxzLeap, r.BaseScale * syLeap, r.BaseScale * sxzLeap);

                // Tư thế nhảy trên không: cả 2 chân cùng đá/co ngược về sau.
                if (r.LeftFoot != null)
                {
                    r.LeftFoot.localPosition = new Vector3(-0.28f, 0.12f, -0.06f);
                    r.LeftFoot.localRotation = Quaternion.Euler(52f, 0f, 0f);
                }

                if (r.RightFoot != null)
                {
                    r.RightFoot.localPosition = new Vector3(0.28f, 0.12f, -0.06f);
                    r.RightFoot.localRotation = Quaternion.Euler(52f, 0f, 0f);
                }
            }
        }

        private static void ApplyRunnerFeet(PixelRunner r, float strideSin)
        {
            float legSwing = strideSin * 50f;
            float legShift = strideSin * 0.15f;
            if (r.LeftFoot != null)
            {
                r.LeftFoot.localPosition = new Vector3(-0.28f, 0.08f, -0.18f + legShift);
                r.LeftFoot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            }

            if (r.RightFoot != null)
            {
                r.RightFoot.localPosition = new Vector3(0.28f, 0.08f, -0.18f - legShift);
                r.RightFoot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
            }
        }

        private void EmitRunnerDust(Vector3 worldPos, float baseScale)
        {
            EnsureRunnerDustFx();
            if (_runnerDustFx == null)
            {
                return;
            }

            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams
            {
                position = worldPos,
                velocity = new Vector3(
                    UnityEngine.Random.Range(-0.28f, 0.28f),
                    UnityEngine.Random.Range(0.25f, 0.55f),
                    UnityEngine.Random.Range(0.15f, 0.45f)),
                startSize = baseScale * UnityEngine.Random.Range(0.22f, 0.36f),
                startLifetime = UnityEngine.Random.Range(0.20f, 0.32f),
                startColor = new Color(0.86f, 0.88f, 1f, 0.72f),
            };
            _runnerDustFx.Emit(ep, 1);
        }

        private void EnsureRunnerDustFx()
        {
            if (_runnerDustFx != null)
            {
                return;
            }

            GameObject go = new GameObject("RunnerFootstepDust");
            go.transform.SetParent(container != null ? container : transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.88f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 1.35f));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                _runnerDustMat = new Material(shader);
                _runnerDustMat.name = "RunnerDustMat";
                _runnerDustMat.SetColor("_BaseColor", Color.white);
                psr.sharedMaterial = _runnerDustMat;
            }

            _runnerDustFx = ps;
        }

        private void PulseSlotEatThrottled(int slotIndex)
        {
            if (_trayView == null || slotIndex < 0 || slotIndex >= _lastEatPulseTime.Length)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastEatPulseTime[slotIndex] < 0.09f)
            {
                return;
            }

            _lastEatPulseTime[slotIndex] = now;
            _trayView.PulseSlotEat(slotIndex);
            // Khối pixel chui vào miệng tắc kè trên khay: phát cùng nhịp nảy ô (đã giới hạn 0.09 giây / ô).
            AudioManager.Play(SoundId.RunnerArrive);
        }

        private PixelRunner AcquireRunner()
        {
            for (int i = 0; i < _runnerPool.Count; i++)
            {
                if (!_runnerPool[i].Active)
                {
                    return _runnerPool[i];
                }
            }

            EnsureRunnerMeshes();
            Material mat = ResolveRunnerMaterial();
            Transform parent = container != null ? container : transform;

            GameObject rootGo = new GameObject("PixelChibiRunner");
            rootGo.transform.SetParent(parent, false);
            rootGo.SetActive(false);

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(rootGo.transform, false);
            bodyGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            MeshFilter bodyMf = bodyGo.AddComponent<MeshFilter>();
            bodyMf.sharedMesh = _runnerBodyMesh;
            MeshRenderer bodyMr = bodyGo.AddComponent<MeshRenderer>();
            if (mat != null)
            {
                bodyMr.sharedMaterial = mat;
            }

            GameObject leftFootGo = new GameObject("LeftFoot");
            leftFootGo.transform.SetParent(rootGo.transform, false);
            leftFootGo.transform.localPosition = new Vector3(-0.28f, 0.08f, -0.18f);
            MeshFilter leftMf = leftFootGo.AddComponent<MeshFilter>();
            leftMf.sharedMesh = _runnerFootMesh;
            MeshRenderer leftMr = leftFootGo.AddComponent<MeshRenderer>();
            if (mat != null)
            {
                leftMr.sharedMaterial = mat;
            }

            GameObject rightFootGo = new GameObject("RightFoot");
            rightFootGo.transform.SetParent(rootGo.transform, false);
            rightFootGo.transform.localPosition = new Vector3(0.28f, 0.08f, -0.18f);
            MeshFilter rightMf = rightFootGo.AddComponent<MeshFilter>();
            rightMf.sharedMesh = _runnerFootMesh;
            MeshRenderer rightMr = rightFootGo.AddComponent<MeshRenderer>();
            if (mat != null)
            {
                rightMr.sharedMaterial = mat;
            }

            PixelRunner runner = new PixelRunner
            {
                Root = rootGo.transform,
                Body = bodyGo.transform,
                LeftFoot = leftFootGo.transform,
                RightFoot = rightFootGo.transform,
                BodyRenderer = bodyMr,
                LeftFootRenderer = leftMr,
                RightFootRenderer = rightMr,
            };
            _runnerPool.Add(runner);
            return runner;
        }

        private void EnsureRunnerMeshes()
        {
            if (_runnerBodyMesh == null)
            {
                _runnerBodyMesh = BuildRunnerPartMesh(new Vector3(1f, 0.74f, 1f), 0.17f, 3, true, 0.22f, 0.96f, "PixelRunnerBody");
            }

            if (_runnerFootMesh == null)
            {
                _runnerFootMesh = BuildRunnerPartMesh(new Vector3(0.35f, 0.28f, 0.44f), 0.11f, 2, false, 0f, 0.96f, "PixelRunnerFoot");
            }
        }

        private static Mesh BuildRunnerPartMesh(Vector3 size, float radius, int segs, bool bottomFace, float yOffsetForUv, float totalHeight, string meshName)
        {
            Mesh raw = ProceduralMeshes.RoundedBox(size, radius, segs, bottomFace);
            raw.name = meshName;
            Vector3[] verts = raw.vertices;
            Vector3[] norms = raw.normals;
            Vector2[] uvs = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = verts[i];
                if (norms[i].y > 0.35f)
                {
                    uvs[i] = new Vector2(p.x + 0.5f, p.z + 0.5f);
                }
                else
                {
                    uvs[i] = new Vector2(p.x + 0.5f, Mathf.Clamp01((p.y + yOffsetForUv) / totalHeight));
                }
            }

            raw.uv = uvs;
            return raw;
        }

        private Material ResolveRunnerMaterial()
        {
            if (runnerMaterial != null)
            {
                return runnerMaterial;
            }

            if (_picture != null)
            {
                MeshRenderer picMr = _picture.GetComponentInChildren<MeshRenderer>(true);
                if (picMr != null && picMr.sharedMaterial != null)
                {
                    return picMr.sharedMaterial;
                }
            }

            return segmentTemplate != null ? segmentTemplate.sharedMaterial : null;
        }

        private static void ApplyRunnerColor(PixelRunner runner, Color color)
        {
            if (_sharedPropBlock == null)
            {
                _sharedPropBlock = new MaterialPropertyBlock();
            }

            if (runner.BodyRenderer != null)
            {
                runner.BodyRenderer.GetPropertyBlock(_sharedPropBlock);
                _sharedPropBlock.SetColor(BaseColorId, color);
                _sharedPropBlock.SetFloat(UseVertexColorId, 0f);
                _sharedPropBlock.SetFloat(ShowFaceId, 1f);
                runner.BodyRenderer.SetPropertyBlock(_sharedPropBlock);
            }

            if (runner.LeftFootRenderer != null)
            {
                runner.LeftFootRenderer.GetPropertyBlock(_sharedPropBlock);
                _sharedPropBlock.SetColor(BaseColorId, color);
                _sharedPropBlock.SetFloat(UseVertexColorId, 0f);
                _sharedPropBlock.SetFloat(ShowFaceId, 0f);
                runner.LeftFootRenderer.SetPropertyBlock(_sharedPropBlock);
            }

            if (runner.RightFootRenderer != null)
            {
                runner.RightFootRenderer.GetPropertyBlock(_sharedPropBlock);
                _sharedPropBlock.SetColor(BaseColorId, color);
                _sharedPropBlock.SetFloat(UseVertexColorId, 0f);
                _sharedPropBlock.SetFloat(ShowFaceId, 0f);
                runner.RightFootRenderer.SetPropertyBlock(_sharedPropBlock);
            }
        }

        private void HideAllRunners()
        {
            for (int i = 0; i < _runnerPool.Count; i++)
            {
                PixelRunner r = _runnerPool[i];
                if (r != null)
                {
                    r.Active = false;
                    if (r.Root != null)
                    {
                        r.Root.gameObject.SetActive(false);
                    }
                }
            }
        }
    }
}
