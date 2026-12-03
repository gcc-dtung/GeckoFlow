using System.Collections.Generic;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị các tắc kè từ khay đang bò trên tranh ăn pixel bằng pool đốt thân và đầu riêng cho từng ô khay.
    /// Nội suy tuyến tính vị trí giữa <see cref="Worm.PrevBody"/> và <see cref="Worm.Body"/> theo <see cref="Worm.StepProgress"/>
    /// ở <see cref="LateUpdate"/> mà không cấp phát bộ nhớ mỗi frame (GDD 4.1 luật 6, 10, 11, 13).
    /// </summary>
    public class WormView : MonoBehaviour
    {
        private const float WormBaseHeight = 0.35f;
        private const float WormOrderHeightStep = 0.001f;
        private const float SkinBaseClearanceRatio = 0.04f;
        // Nâng cả thân / chân lên trên vòng lỗ khay (đỉnh vòng ~0,40) để chân sau không bị vòng lỗ che lúc mới chui ra.
        // Camera ortho nhìn thẳng xuống nên nâng độ cao không làm lệch vị trí trên màn hình.
        private const float SkinLiftAboveTray = 0.15f;
        private const float HoleDepthInCells = 1.25f;
        private const float MinPictureGeckoScale = 1.1f;
        private const float MaxPictureGeckoScale = 1.3f;
        // Giới hạn bề ngang để thân trên hai làn kề không chồng lên nhau.
        private const float TargetPictureGeckoSize = 0.72f;
        private const float DirectionEpsilonSqr = 1e-6f;
        private const int UnsetColorIndex = -2;
        private const int MaxTrailSegments = 4;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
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

        [Header("Thân ngắn")]
        [Tooltip("Số khớp tối thiểu hiển thị (đầu + đốt). Thân thật ngắn hơn (vừa chui ra lỗ khay) thì nối thêm đốt ảo theo vết đuôi để luôn thấy đủ 4 chân. Chỉ là hình ảnh.")]
        [SerializeField, Range(1, MaxTrailSegments + 1)] private int minVisibleJoints = 3;

        private WormSim _sim;
        private TrayModel _tray;
        private PictureView _picture;
        private TrayView _trayView;
        private Color[] _palette;
        private int _maxVisibleSegments;

        private WormVisualPool[] _pools;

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
            public bool IsLeavingHole;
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
            _sim = sim;
            _tray = tray;
            _picture = picture;
            _trayView = trayView;
            _palette = palette;
            _maxVisibleSegments = config != null && config.MaxVisibleSegments > 0
                ? config.MaxVisibleSegments
                : DefaultMaxVisibleSegments;

            if (skinTemplate != null && skinTemplate.transform.IsChildOf(transform))
            {
                skinTemplate.gameObject.SetActive(false);
            }

            if (_sim == null || _tray == null || _picture == null)
            {
                HideAllPools();
                return;
            }

            EnsurePools(_sim.Worms.Count, _maxVisibleSegments);
            HideAllPools();
            ResetCachedColors();
        }

        private void LateUpdate()
        {
            if (_sim == null || _tray == null || _picture == null || _pools == null)
            {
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
                    + (WormOrderHeightStep * worm.Order);
                float t = Mathf.Clamp01(worm.StepProgress);
                IReadOnlyList<Cell> prevBody = worm.PrevBody;
                PictureGeometry.FitResult fit = _picture.CurrentFit;
                Cell door = new Cell(WormSim.DoorRow(fit.Height), WormSim.DoorColumn(slotIndex, fit.Width));
                pool.Trail.Observe(body, door);
                Vector3 mouth = Vector3.zero;
                bool hasHole = _trayView != null && _trayView.TryGetHoleWorldPosition(slotIndex, out mouth);
                bool returning = worm.State == WormState.Back || worm.State == WormState.In;
                if (!pool.IsHeadActive && !returning)
                {
                    pool.IsLeavingHole = body[0] == door;
                }

                bool useMouth = hasHole && (returning || pool.IsLeavingHole);
                bool hasJointAtDoor = false;
                // Ở bước In đầu tiên, vị trí trước vẫn là đầu thật tại cửa.
                // Sau bước đó phần tử 0 là một đốt thân đang trượt qua cửa.
                bool headVisible = worm.State != WormState.In || worm.HeadEnteringHole;
                bool submergedAnchor = useSkin && useMouth && !headVisible;
                bool drawHeadJoint = (useSkin || headVisible) && pool.Head != null;
                int bodyStartIndex = drawHeadJoint && !submergedAnchor ? 1 : 0;
                Vector3 belowLip = new Vector3(mouth.x, Mathf.Min(y, mouth.y) - visualSize * HoleDepthInCells, mouth.z);

                if (drawHeadJoint)
                {
                    Cell currHead = body[0];
                    Cell prevHead = prevBody.Count > 0 ? prevBody[0] : currHead;
                    Vector3 prevWorld = _picture.CellToWorld(prevHead.R, prevHead.C);
                    Vector3 currWorld = _picture.CellToWorld(currHead.R, currHead.C);
                    Vector3 headPos = JointPosition(prevHead, currHead, prevWorld, currWorld);
                    Vector3 moveDir = ResolveHeadDirection(worm, prevWorld, currWorld, body);
                    if (useMouth && (prevHead == door || currHead == door))
                    {
                        Vector3 from = prevHead == door ? mouth : prevWorld;
                        Vector3 to = currHead == door ? mouth : currWorld;
                        Vector3 direction = Vector3.ProjectOnPlane(to - from, Vector3.up);
                        if (direction.sqrMagnitude > DirectionEpsilonSqr)
                        {
                            moveDir = direction.normalized;
                        }
                    }

                    if (worm.TurnSides.Count > 0 && worm.TurnSides[0] != default)
                    {
                        Cell side = worm.TurnSides[0];
                        Vector3 from = prevHead == door && useMouth ? mouth : prevWorld;
                        Vector3 to = currHead == door && useMouth ? mouth : currWorld;
                        from.y = to.y = y;
                        headPos = CornerPosition(from, to, side, fit.PixelSize, t);
                        Vector3 before = CornerPosition(from, to, side, fit.PixelSize, Mathf.Max(0f, t - 0.01f));
                        Vector3 after = CornerPosition(from, to, side, fit.PixelSize, Mathf.Min(1f, t + 0.01f));
                        moveDir = (after - before).normalized;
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
                    Vector3 prevPos = _picture.CellToWorld(prevCell.R, prevCell.C);
                    Vector3 currPos = _picture.CellToWorld(currCell.R, currCell.C);
                    Vector3 segPos = JointPosition(prevCell, currCell, prevPos, currPos);
                    if (bodyIndex < worm.TurnSides.Count && worm.TurnSides[bodyIndex] != default)
                    {
                        Vector3 from = prevCell == door && useMouth ? mouth : prevPos;
                        Vector3 to = currCell == door && useMouth ? mouth : currPos;
                        from.y = to.y = y;
                        segPos = CornerPosition(from, to, worm.TurnSides[bodyIndex], fit.PixelSize, t);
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
                    if ((!useMouth || prevCell != door || currCell != door)
                        && OverlapsBody(prevCell, currCell, prevBody, body))
                    {
                        virtualCount = v;
                        break;
                    }

                    Vector3 segPos;
                    if (useMouth && prevCell == door && currCell == door)
                    {
                        // Đốt ảo chưa ra khỏi lỗ: nằm trong lòng lỗ (thân chìm vào lỗ); GeckoSkin đặt chân theo phần đã lên mặt.
                        segPos = new Vector3(mouth.x, Mathf.Min(y, mouth.y) - (visualSize * HoleDepthInCells), mouth.z);
                    }
                    else
                    {
                        Vector3 prevPos = _picture.CellToWorld(prevCell.R, prevCell.C);
                        Vector3 currPos = _picture.CellToWorld(currCell.R, currCell.C);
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
                        + (WormOrderHeightStep * worm.Order);
                    pool.Skin.transform.position = new Vector3(0f, skinY, 0f);
                    pool.Skin.SetJointHeightReference(useMouth ? y : (float?)null);

                    bool skinActivatedNow = !pool.Skin.gameObject.activeSelf;
                    if (skinActivatedNow)
                    {
                        pool.Skin.gameObject.SetActive(true);
                    }

                    pool.Skin.SetHeadVisible(headVisible);
                    pool.Skin.SetActiveCount((drawHeadJoint ? 1 : 0) + neededSegments);
                    pool.Skin.SetVisible(true);

                    if (colorChanged || skinActivatedNow || needsBind)
                    {
                        pool.Skin.SetColor(wormColor);
                    }
                }

                pool.ActiveSegmentCount = neededSegments;
                pool.LastColorIndex = colorIndex;
                pool.IsLeavingHole = !returning && pool.IsLeavingHole && hasJointAtDoor;

                Vector3 JointPosition(Cell previous, Cell current, Vector3 from, Vector3 to)
                {
                    from.y = y;
                    to.y = y;
                    if (!useMouth || (previous != door && current != door))
                    {
                        return Vector3.LerpUnclamped(from, to, t);
                    }

                    hasJointAtDoor = true;
                    Vector3 lip = new Vector3(mouth.x, y, mouth.z);
                    if (worm.State == WormState.In && previous == door && current.R == door.R + 1)
                    {
                        return Vector3.Lerp(lip, belowLip, t);
                    }

                    if (!returning && previous == door && current == door)
                    {
                        return Vector3.Lerp(belowLip, lip, t);
                    }

                    return Vector3.Lerp(previous == door ? lip : from, current == door ? lip : to, t);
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

        private static Vector3 CornerPosition(Vector3 from, Vector3 to, Cell side, float cellSize, float t)
        {
            // P1 giữ đầu hướng vào ô lõm, P2 uốn lệch sang bên, P3 đưa đầu về hướng ra.
            Vector3 intoPocket = (from - to).normalized * cellSize;
            Vector3 sideways = new Vector3(side.C, 0f, -side.R) * cellSize;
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
            pool.IsLeavingHole = false;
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
    }
}
