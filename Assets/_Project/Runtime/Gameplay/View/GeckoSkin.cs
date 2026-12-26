using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Hiển thị thân tắc kè dạng ống liền mạch bo cong ở góc rẽ, đầu tròn có mắt, 4 chân (hoặc 2 chân khi ngắn)
    /// và mũi tên đuôi chỉ hướng kéo. Dùng chung cho cả <see cref="GeckoView"/> trên bảng và <see cref="WormView"/> trên tranh.
    /// Toàn bộ mesh và bộ đệm được tái sử dụng không cấp phát GC mỗi frame trong <see cref="LateUpdate"/>.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class GeckoSkin : MonoBehaviour
    {
        private const int CornerSamples = 9;
        private const int HeadCapRings = 8;
        private const int TailCapRings = 7;
        private const int SingleJointLatRings = 16;
        private const int LegPoolCount = 4;

        private const float DuplicateEpsilon = 1e-4f;
        private const float DuplicateEpsilonSqr = DuplicateEpsilon * DuplicateEpsilon;
        private const float ChangeEpsilon = 1e-5f;
        private const float ChangeEpsilonSqr = ChangeEpsilon * ChangeEpsilon;
        private const float MinVisibleScale = 0.01f;

        /// <summary>Đường tâm tụt quá chừng này (ô) so với mặt thì coi là đã chìm vào lỗ, không đặt chân ở đó.</summary>
        private const float LegSurfaceDropCells = 0.25f;

        private const float EyeHeightFactor = 0.64f;
        private const float LegSideOffsetFactor = 0.81f;
        private const float LegForwardAngleDeg = 35f;
        private const float FrontLegRatio = 0.22f;
        private const float BackLegRatio = 0.78f;
        private const float MidLegRatio = 0.50f;
        private const float FrontLegDistanceCells = 0.75f;
        private const float BackLegDistanceCells = 0.55f;
        private const float TwoLegLengthThreshold = 2f;

        private const float ArrowOffsetFromTailCells = 0.28f;
        private const float ArrowSurfaceBiasCells = 0.012f;
        private const float ArrowStrokeWidth = 0.09f;
        private const float ArrowStrokeLength = 0.22f;
        private const float ArrowDarkenFactor = 0.55f;
        private const float TailTipLengthRatio = 0.85f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int HighlightTintId = Shader.PropertyToID("_HighlightTint");
        private static readonly int NestedColorId = Shader.PropertyToID("_NestedColor");
        private static readonly int NestedColor2Id = Shader.PropertyToID("_NestedColor2");
        private static readonly int RevealId = Shader.PropertyToID("_Reveal");
        private static readonly int UseVertexColorId = Shader.PropertyToID("_UseVertexColor");
        private static readonly int MysteryAmountId = Shader.PropertyToID("_MysteryAmount");
        private static readonly int MysteryCellSizeId = Shader.PropertyToID("_MysteryCellSize");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int GuiZTestModeId = Shader.PropertyToID("unity_GUIZTestMode");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int FaceDilateId = Shader.PropertyToID("_FaceDilate");
        private static readonly int SelectOutlineId = Shader.PropertyToID("_SelectOutline");
        private static readonly int SelectOutlineColorId = Shader.PropertyToID("_SelectOutlineColor");

        /// <summary>Độ dày viền khi chọn, tính theo cỡ ô.</summary>
        private const float SelectOutlineCells = 0.08f;
        /// <summary>Hướng số trên thân = hướng camera để chữ không dẹt dưới camera nghiêng (GameplayLayout đặt khi chỉnh camera).</summary>
        public static Quaternion CameraFacingRotation { get; set; } = Quaternion.Euler(90f, 0f, 0f);
        /// <summary>
        /// Model đầu dựng mũi chếch lên ~45° cho camera nhìn thẳng xuống (bảng). Rắn trên tranh (camera nghiêng 38°)
        /// bật cờ này để cúi mũi xuống, đầu nằm phẳng thay vì ngửa lên.
        /// </summary>
        public bool HeadLiesFlat { get; set; }
        private const float FlatHeadPitch = 40f;
        private static Material _sharedValueMaterial;
        private static TMP_FontAsset _sharedValueMaterialFont;
        private float _mysteryAmount;
        private const float MysteryHidesValue = 0.5f;

        [Header("References")]
        [SerializeField] private MeshFilter bodyFilter;
        [SerializeField] private MeshRenderer bodyRenderer;
        [SerializeField] private Transform eyesRoot;
        [SerializeField] private Renderer legTemplate;
        [SerializeField] private MeshFilter arrowFilter;
        [SerializeField] private MeshRenderer arrowRenderer;

        [Header("Model gốc Gecko Out (tùy chọn – có thì thay mắt / chân tự dựng)")]
        [Tooltip("Đầu rig gốc (GeckoHeadModel), trục +Z là hướng nhìn, gốc ở mặt sàn dưới tâm đầu.")]
        [SerializeField] private Transform headModel;
        [Tooltip("Animator đầu (AC_GeckoHead: idle + chớp mắt). Editor tự điền từ headModel.")]
        [SerializeField] private Animator headAnimator;
        [Tooltip("Tốc độ idle / chớp mắt ngẫu nhiên mỗi con, để các con lệch nhịp dần, không chớp cùng lúc.")]
        [SerializeField] private Vector2 headIdleSpeedRange = new Vector2(0.8f, 1.2f);
        [SerializeField] private Renderer[] headModelRenderers;
        [SerializeField] private float headModelScale = 1f;
        [SerializeField] private float headModelLift;
        [Tooltip("Thân bắt đầu lùi sau điểm đầu bao nhiêu ô để đầu model không bị ống thân che (bản gốc bodyOffsetFromStart = 0.4).")]
        [SerializeField] private float bodyStartOffset = 0.4f;

        [Tooltip("Bật/tắt hiển thị chân tắc kè (tắt để chỉ hiện đầu và thân).")]
        [SerializeField] private bool showLegs;
        [Tooltip("4 chân rig gốc (GeckoLegModel) theo thứ tự: trước trái, trước phải, sau trái, sau phải.")]
        [SerializeField] private Transform[] legModels;
        [SerializeField] private Renderer[] legModelRenderers;
        [SerializeField] private Animator[] legAnimators;
        [SerializeField] private float legModelScale = 0.8f;
        [SerializeField] private float legSideOffset = 0.25f;
        [SerializeField] private float legModelLift = 0.3f;
        [Tooltip("Góc nghiêng chi ra ngoài thân (độ): chi gốc treo thẳng từ vai xuống, nghiêng ra để nhìn từ trên thấy bàn chân.")]
        [SerializeField] private float legSplayDeg = 55f;
        [Tooltip("Vị trí cặp chân trước / sau theo tỉ lệ chiều dài thân tính từ đầu (bản gốc: 0.2, 0.6).")]
        [SerializeField] private float[] legPositionsT = { 0.2f, 0.6f };
        [Tooltip("Hệ số tốc độ clip bước chân so với tốc độ bò (ô / giây).")]
        [SerializeField] private float legAnimationSpeed = 0.45f;

        [Tooltip("Đường cong bán kính thân theo tỉ lệ chiều dài (bản gốc lineRadiusCurve). Trống thì dùng RadiusProfile.")]
        [SerializeField] private AnimationCurve radiusCurve;

        [Header("Dimensions (theo cellSize)")]
        [SerializeField] private float headRadius = 0.44f;
        [SerializeField] private float bodyRadius = 0.34f;
        [SerializeField] private float tailRadius = 0.29f;
        [SerializeField] private float tailExtend = 0.06f;
        [SerializeField] private float cornerRadius = 0.42f;
        [SerializeField] private int ringSegments = 28;
        [SerializeField] private float uvTiling = 1.2f;
        [SerializeField] private float bodyHeight = 0.32f;
        [SerializeField] private float flatten = 0.8f;

        [Header("Khớp nối đuôi (dính nối đuôi)")]
        [Tooltip("Khớp đuôi – đầu: thân con trước kéo tới phần này của khoảng cách tới tâm ô đầu con sau (0,5 = đúng ranh giới ô); gáy đầu che mép nối.")]
        [SerializeField, Range(0.5f, 0.95f)] private float tailIntoHeadReach = 0.9f;
        [Tooltip("Khớp đuôi – đầu: độ hạ trục Y (theo cellSize) của phần đuôi đã vào trong đầu, để mõm che kín (đuôi \"chui vào miệng\").")]
        [SerializeField] private float tailInMouthDip = 0.14f;
        [Tooltip("Khớp đuôi – đầu: bán kính chóp đuôi trong miệng so với thân (0..1).")]
        [SerializeField, Range(0.2f, 1f)] private float tailInMouthTaper = 0.5f;
        private const float TailInMouthCapScale = 0.45f;
        [Tooltip("Biên độ nảy đầu khi đoạn kế tiếp thức dậy thành đầu mút mới.")]
        [SerializeField] private float headWakeBouncePeak = 1.22f;
        [SerializeField] private float headWakeBounceGrow = 0.07f;
        [SerializeField] private float headWakeBounceReturn = 0.15f;

        [Header("Hiển thị số (giá trị)")]
        [Tooltip("Bật/tắt số giá trị trên lưng rắn.")]
        [SerializeField] private bool showValue = true;
        [Tooltip("TMP 3D hiển thị số trên lưng rắn (để trống thì tự tạo khi có giá trị > 0).")]
        [SerializeField] private TextMeshPro valueText;
        [Tooltip("Font chữ cho số trên lưng rắn (mặc định Baloo2 SDF).")]
        [SerializeField] private TMP_FontAsset valueFont;
        [Tooltip("Vị trí đặt số dọc theo chiều dài thân riêng (0 = sau đầu, 1 = đuôi).")]
        [SerializeField, Range(0f, 1f)] private float valuePositionT = 0.42f;
        [Tooltip("Độ nâng trục Y so với mặt lưng thân (theo cellSize) để chữ không lún vào mesh.")]
        [SerializeField] private float valueSurfaceLift = 0.045f;
        [Tooltip("Cỡ chữ cơ bản (tỉ lệ theo cellSize).")]
        [SerializeField] private float valueFontScale = 4.2f;

        private Transform _head;
        private readonly List<Transform> _segments = new List<Transform>(16);
        private readonly List<float> _bindScales = new List<float>(16);

        private readonly List<Vector3> _rawJoints = new List<Vector3>(16);
        private readonly List<float> _rawScales = new List<float>(16);
        private readonly List<Vector3> _prevJoints = new List<Vector3>(16);
        private readonly List<float> _prevScales = new List<float>(16);

        private readonly List<Vector3> _cleanJoints = new List<Vector3>(16);
        private readonly List<float> _cleanScales = new List<float>(16);
        private readonly List<int> _cleanJointIndices = new List<int>(16);
        private readonly List<Vector3> _jointsWithTail = new List<Vector3>(16);
        private readonly List<float> _jointsWithTailScales = new List<float>(16);
        private readonly List<int> _jointsWithTailIndices = new List<int>(16);
        private readonly List<float> _jointArcLengths = new List<float>(16);

        private readonly List<Vector3> _centerline = new List<Vector3>(96);
        private readonly List<float> _centerArcLengths = new List<float>(96);
        private readonly List<float> _centerScales = new List<float>(96);
        private readonly List<float> _centerRadii = new List<float>(96);
        private readonly List<Vector3> _centerTangents = new List<Vector3>(96);
        private readonly List<Color32> _centerColors = new List<Color32>(96);

        private readonly List<Vector3> _vertices = new List<Vector3>(1024);
        private readonly List<Vector3> _normals = new List<Vector3>(1024);
        private readonly List<Vector3> _bodyArcUvs = new List<Vector3>(1024);
        private float _arcStart;
        private float _arcSpan;
        private float _arcUvToCells;
        private float _stripLength;
        private float _reveal = 1f;
        private bool _frozenPose;
        private Color _nestedColor = Color.clear;
        private Color _nestedColor2 = Color.clear;

        private readonly List<Vector2> _uvs = new List<Vector2>(1024);
        private readonly List<Color32> _vertexColors = new List<Color32>(1024);
        private readonly List<int> _triangles = new List<int>(4096);

        private readonly List<Vector3> _railWorldPoints = new List<Vector3>(32);
        private readonly List<Vector3> _railLocalPoints = new List<Vector3>(32);
        private bool _hasRailSlice;
        private bool _railIsDenseCenterline;
        private float _railStart;
        private float _railEnd;
        private const float HeadRotateRate = 24f;
        private bool _hasSmoothedHeadForward;
        private Vector3 _smoothedHeadForward = Vector3.forward;
        private Vector3 _targetHeadForward = Vector3.forward;

        private readonly List<Color> _cellColors = new List<Color>(16);

        private readonly Renderer[] _legs = new Renderer[LegPoolCount];
        private bool _legsCreated;

        private Mesh _bodyMesh;
        private Mesh _arrowMesh;
        private MaterialPropertyBlock _propertyBlock;

        private float _cellSize;
        private float _visualScale = 1f;
        private Vector3? _jointHeightReference;
        private static readonly int StridePhaseId = Animator.StringToHash("StridePhase");
        private static readonly int HeadIdleStateId = Animator.StringToHash("Base Layer.Idle1");
        private static readonly int MouthOpenId = Animator.StringToHash("MouthOpen");
        private float _stridePhase;
        private float _legCycleDuration;
        private bool _pendingLegPhaseSync;
        private bool _hasPendingHeadSync;
        private int _pendingHeadStateHash;
        private float _pendingHeadNormalizedTime;
        private float _pendingHeadSpeed = 1f;
        private int _activeCount;
        private Vector3 _prevHeadWorld;
        private bool _hasPrevHead;
        private Vector3 _headPoint;
        private Vector3 _headForward;
        private Color _color = Color.white;
        private Color _tailColor = Color.white;
        private bool _useMultiColor;
        private bool _hasColor;
        private bool _visible = true;
        private bool _headVisible = true;
        private bool _dirty = true;
        private int _value;
        private int _displayedValue = -1;

        private LinkedTailJoint _tailJoint = LinkedTailJoint.Free;
        private Transform _tailTarget;
        private float _tailTargetWeight = 1f;
        private bool _hasTailTargetPos;
        private Vector3 _tailTargetLocal;
        private bool _prevHasTailTargetPos;
        private Vector3 _prevTailTargetLocal;
        private Transform _biteTarget;
        private bool _hasBiteTargetPos;
        private Vector3 _biteTargetLocal;
        private bool _prevHasBiteTargetPos;
        private Vector3 _prevBiteTargetLocal;
        private float _ownBodyLength;
        private Sequence _headBounceSequence;
        private float _headBounceScale = 1f;
        private bool _pendingIdleDesync;
        private bool _bitePoseApplied;
        private bool _mouthOpen;

        /// <summary>
        /// Gắn các khớp theo kích thước ô. visualScale phóng phần hiển thị quanh đường tâm.
        /// </summary>
        public void Bind(Transform head, IReadOnlyList<Transform> segments, float cellSize, float visualScale = 1f)
        {
            _head = head;
            _pendingLegPhaseSync = false;
            _hasPendingHeadSync = false;
            KillHeadBounceTween();
            _headBounceScale = 1f;
            _tailJoint = LinkedTailJoint.Free;
            _tailTarget = null;
            _tailTargetWeight = 1f;
            _hasTailTargetPos = false;
            _prevHasTailTargetPos = false;
            _biteTarget = null;
            _hasBiteTargetPos = false;
            _prevHasBiteTargetPos = false;
            ReleaseBitePose();
            _mouthOpen = false;
            ApplyMouthOpen();
            DesyncHeadIdle();
            _cellSize = cellSize;
            _mysteryAmount = 0f;
            _visualScale = visualScale;
            _value = 0;
            SetValueActive(false);

            _segments.Clear();
            _bindScales.Clear();

            _bindScales.Add(ReadSafeScale(head));

            if (segments != null)
            {
                int segCount = segments.Count;
                for (int i = 0; i < segCount; i++)
                {
                    Transform seg = segments[i];
                    _segments.Add(seg);
                    _bindScales.Add(ReadSafeScale(seg));
                }
            }

            EnsureBodyMesh();
            EnsureArrowMesh();
            if (showLegs)
            {
                EnsureLegs();
            }
            else
            {
                HideAllLegs();
                HideLegModels();
            }

            if (_hasColor)
            {
                ApplyColors();
            }

            _dirty = true;
        }

        /// <summary>
        /// Đặt tổng số khớp đang hoạt động (gồm 1 đầu + n đốt thân).
        /// </summary>
        public void SetActiveCount(int jointCount)
        {
            int clamped = jointCount > 0 ? jointCount : 0;
            if (_activeCount != clamped)
            {
                _activeCount = clamped;
                _dirty = true;
            }
        }

        /// <summary>Ẩn đầu và mắt khi các khớp còn lại chỉ là thân đang chui vào lỗ.</summary>
        public void SetHeadVisible(bool visible)
        {
            if (_headVisible != visible)
            {
                _headVisible = visible;
                if (!visible)
                {
                    SetModelActive(headModel, false);
                    SetEyesActive(false);
                }

                _dirty = true;
            }
        }

        /// <summary>Cho các khớp lệch lên hoặc xuống so với độ cao bò bình thường.</summary>
        public void SetJointHeightReference(float? worldHeight)
        {
            _jointHeightReference = worldHeight.HasValue
                ? new Vector3(transform.position.x, worldHeight.Value, transform.position.z)
                : (Vector3?)null;
        }

        /// <summary>
        /// Mốc độ cao là một điểm thế giới (vd. tâm lỗ): đổi sang không gian skin nên đúng cả khi bảng nghiêng (T-104).
        /// Bản <see cref="SetJointHeightReference(float?)"/> lấy y thế giới, chỉ đúng khi mặt phẳng nằm ngang.
        /// </summary>
        public void SetJointHeightReference(Vector3? worldPoint)
        {
            _jointHeightReference = worldPoint;
        }

        /// <summary>
        /// Cấu hình khớp nối tại phía đuôi (dành cho tắc kè dính nối đuôi):
        /// <see cref="LinkedTailJoint.Free"/> giữ đuôi thuôn và mũi tên bình thường;
        /// <see cref="LinkedTailJoint.TailToTail"/> kéo tới đúng ranh giới ô và cắt phẳng kín;
        /// <see cref="LinkedTailJoint.TailToHead"/> giữ nguyên bề ngang thân, kéo qua ranh giới ô tới gáy đầu đoạn kế tiếp rồi đổi màu.
        /// </summary>
        public void SetTailJoint(LinkedTailJoint joint, Transform target, float weight = 1f)
        {
            float clampedWeight = Mathf.Clamp01(weight);
            if (_tailJoint == joint
                && _tailTarget == target
                && Mathf.Abs(_tailTargetWeight - clampedWeight) <= ChangeEpsilon)
            {
                return;
            }

            _tailJoint = joint;
            _tailTarget = target;
            _tailTargetWeight = clampedWeight;
            _dirty = true;
        }

        /// <summary>
        /// Khớp đuôi – đầu (video level 66): đầu đoạn này "cắn" đuôi đoạn trước – quay mõm về khớp <paramref name="target"/>
        /// (ô đuôi đoạn trước). <c>null</c> = đầu nhìn theo thân như bình thường.
        /// </summary>
        public void SetHeadBiteTarget(Transform target)
        {
            if (_biteTarget == target)
            {
                return;
            }

            _biteTarget = target;
            _dirty = true;
        }

        /// <summary>Điều chỉnh mức độ kéo dài đuôi tới khớp nối (<c>1</c> = dính khít, <c>0</c> = tách hẳn khi chui lỗ).</summary>
        public void SetTailTargetWeight(float weight)
        {
            float clampedWeight = Mathf.Clamp01(weight);
            if (Mathf.Abs(_tailTargetWeight - clampedWeight) <= ChangeEpsilon)
            {
                return;
            }

            _tailTargetWeight = clampedWeight;
            _dirty = true;
        }

        /// <summary>Nảy nhẹ đầu (~0,2 s) khi đoạn kế tiếp trở thành đầu mút mới của chuỗi.</summary>
        public void PlayHeadWakeBounce()
        {
            KillHeadBounceTween();
            _headBounceScale = 1f;

            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            float peak = Mathf.Max(1f, headWakeBouncePeak);
            float grow = Mathf.Max(0.01f, headWakeBounceGrow);
            float ret = Mathf.Max(0.01f, headWakeBounceReturn);

            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => _headBounceScale, v => _headBounceScale = v, peak, grow).SetEase(Ease.OutQuad));
            seq.Append(DOTween.To(() => _headBounceScale, v => _headBounceScale = v, 1f, ret).SetEase(Ease.OutBack));
            seq.SetLink(gameObject);
            seq.OnUpdate(() => _dirty = true);
            seq.OnKill(() =>
            {
                if (_headBounceSequence == seq)
                {
                    _headBounceSequence = null;
                }

                _headBounceScale = 1f;
                _dirty = true;
            });

            _headBounceSequence = seq;
        }

        private void KillHeadBounceTween()
        {
            if (_headBounceSequence == null)
            {
                return;
            }

            Sequence prev = _headBounceSequence;
            _headBounceSequence = null;
            if (prev.IsActive())
            {
                prev.Kill(false);
            }

            _headBounceScale = 1f;
        }

        /// <summary>Há hoặc ngậm miệng đầu tắc kè qua tham số bool <c>MouthOpen</c> của <c>AC_GeckoHead</c>.</summary>
        public void SetMouthOpen(bool open)
        {
            if (_mouthOpen == open)
            {
                return;
            }

            _mouthOpen = open;
            ApplyMouthOpen();
        }

        /// <summary>Bật / tắt viền chọn (pass SelectOutline của shader thân và đầu) khi người chơi nhấc tắc kè.</summary>
        public void SetSelectOutline(bool on)
        {
            float width = on ? SelectOutlineCells * _cellSize : 0f;
            SetSelectOutline(bodyRenderer, width);
            if (headModelRenderers == null)
            {
                return;
            }

            for (int i = 0; i < headModelRenderers.Length; i++)
            {
                Renderer r = headModelRenderers[i];
                if (r != null && IsMouthOrEyePart(r.name))
                {
                    SetSelectOutline(r, 0f);
                    continue;
                }

                SetSelectOutline(r, width);
            }
        }

        private static bool IsMouthOrEyePart(string partName)
        {
            if (string.IsNullOrEmpty(partName))
            {
                return false;
            }

            return partName.IndexOf("Tonque", System.StringComparison.OrdinalIgnoreCase) >= 0
                || partName.IndexOf("Tongue", System.StringComparison.OrdinalIgnoreCase) >= 0
                || partName.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Đổi màu viền chọn (ví dụ nháy đỏ khi đụng lỗ lúc khay đầy).</summary>
        public void SetSelectOutlineColor(Color color)
        {
            SetSelectOutlineColor(bodyRenderer, color);
            if (headModelRenderers == null)
            {
                return;
            }

            for (int i = 0; i < headModelRenderers.Length; i++)
            {
                SetSelectOutlineColor(headModelRenderers[i], color);
            }
        }

        private void SetSelectOutline(Renderer target, float width)
        {
            if (target == null)
            {
                return;
            }

            _propertyBlock ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(SelectOutlineId, width);
            target.SetPropertyBlock(_propertyBlock);
        }

        private void SetSelectOutlineColor(Renderer target, Color color)
        {
            if (target == null)
            {
                return;
            }

            _propertyBlock ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(SelectOutlineColorId, color);
            target.SetPropertyBlock(_propertyBlock);
        }

        private void ApplyMouthOpen()
        {
            if (_bitePoseApplied
                || headAnimator == null
                || !headAnimator.isActiveAndEnabled
                || headAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            headAnimator.SetBool(MouthOpenId, _mouthOpen);
        }

        /// <summary>Độ phủ vân giấu màu (1 = che kín, 0 = màu thật), không thay material dùng chung.</summary>
        public void SetMysteryAmount(float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (Mathf.Approximately(_mysteryAmount, amount))
            {
                return;
            }

            // Qua ngưỡng ẩn / lộ màu: dựng lại để ẩn / hiện số giá trị (nhãn "? N" đứng thay chỗ số).
            if ((_mysteryAmount >= MysteryHidesValue) != (amount >= MysteryHidesValue))
            {
                _dirty = true;
            }

            _mysteryAmount = amount;
            ApplyColors();
        }

        /// <summary>
        /// Đổi màu thân và chân bằng <see cref="MaterialPropertyBlock"/> (<c>_BaseColor</c>); mũi tên dùng màu tối hơn (×0,55); mắt không đổi.
        /// </summary>
        public void SetColor(Color c)
        {
            bool wasMulti = _useMultiColor;
            _useMultiColor = false;
            _cellColors.Clear();
            _color = c;
            _tailColor = c;
            _hasColor = true;
            ApplyColors();

            if (wasMulti)
            {
                _dirty = true;
            }
        }

        /// <summary>
        /// Tô màu từng ô thân (từ đầu đến đuôi) cho tắc kè dính nối đuôi nhiều đoạn bằng màu đỉnh (<c>_UseVertexColor</c>).
        /// Nếu toàn bộ ô có cùng một màu thì tự chuyển về chế độ đơn màu <see cref="SetColor"/> để không tốn thêm đỉnh ranh giới.
        /// </summary>
        public void SetCellColors(IReadOnlyList<Color> cellColors)
        {
            if (cellColors == null || cellColors.Count == 0)
            {
                return;
            }

            Color first = cellColors[0];
            bool allSame = true;
            for (int i = 1; i < cellColors.Count; i++)
            {
                if (!ColorsApproxEqual(first, cellColors[i]))
                {
                    allSame = false;
                    break;
                }
            }

            if (allSame)
            {
                SetColor(first);
                return;
            }

            bool unchanged = _useMultiColor && _cellColors.Count == cellColors.Count;
            if (unchanged)
            {
                for (int i = 0; i < cellColors.Count; i++)
                {
                    if (!ColorsApproxEqual(_cellColors[i], cellColors[i]))
                    {
                        unchanged = false;
                        break;
                    }
                }
            }

            if (unchanged)
            {
                return;
            }

            _cellColors.Clear();
            for (int i = 0; i < cellColors.Count; i++)
            {
                _cellColors.Add(cellColors[i]);
            }

            _useMultiColor = true;
            _color = first;
            _tailColor = cellColors[cellColors.Count - 1];
            _hasColor = true;
            _dirty = true;
            ApplyColors();
        }

        /// <summary>Model đầu (gốc ở mặt sàn dưới tâm đầu, +Z là hướng nhìn) – để gắn đồ (ổ khóa, chìa…) bám theo đầu.</summary>
        internal Transform HeadModel => headModel;

        private static readonly string[] EyeLidNames = { "LeftEyesLid1", "LeftEyesLid2", "RightEyesLid1", "RightEyesLid2" };
        private Transform[] _eyeLids;
        private Quaternion[] _eyeLidsClosed;
        private Vector3[] _eyeLidsClosedPosition;
        private Vector3[] _eyeLidsClosedScale;
        private float _eyesClosed;
        private float _eyesClosedTarget;
        private float _eyesCloseSpeed = 999f;

        /// <summary>
        /// Nhắm / mở mắt (tắc kè bị khóa nhắm mắt). Tư thế nhắm lấy từ khung chớp mắt khép nhất trong clip idle của đầu,
        /// áp lên xương mí sau khi Animator chạy nên không cần clip riêng.
        /// </summary>
        public void SetEyesClosed(bool closed, float duration = 0f)
        {
            _eyesClosedTarget = closed ? 1f : 0f;
            _eyesCloseSpeed = duration > 0f ? 1f / duration : 999f;
            if (duration <= 0f)
            {
                _eyesClosed = _eyesClosedTarget;
            }

            if (closed)
            {
                EnsureEyeLidPose();
            }
        }

        private void EnsureEyeLidPose()
        {
            if (_eyeLids != null || headModel == null || headAnimator == null || headAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            Transform[] lids = new Transform[EyeLidNames.Length];
            for (int i = 0; i < EyeLidNames.Length; i++)
            {
                lids[i] = FindDeep(headModel, EyeLidNames[i]);
                if (lids[i] == null)
                {
                    return;
                }
            }

            // SampleAnimation thay đổi toàn bộ rig, nên phải trả lại cả tư thế đầu sau khi dò.
            Transform[] sampledTransforms = headAnimator.GetComponentsInChildren<Transform>(true);
            Quaternion[] saved = new Quaternion[sampledTransforms.Length];
            Vector3[] savedPosition = new Vector3[sampledTransforms.Length];
            Vector3[] savedScale = new Vector3[sampledTransforms.Length];
            for (int i = 0; i < sampledTransforms.Length; i++)
            {
                saved[i] = sampledTransforms[i].localRotation;
                savedPosition[i] = sampledTransforms[i].localPosition;
                savedScale[i] = sampledTransforms[i].localScale;
            }

            // Dò khung mí khép nhất: mí xoay xa tư thế gốc (identity) nhất và đang hiện (scale > 0).
            // Không so với khung t = 0 vì khung đầu clip idle có thể đang chớp mắt (khi đó tư thế "nhắm" bắt được gần như mở).
            Quaternion[] best = new Quaternion[lids.Length];
            Vector3[] bestPosition = new Vector3[lids.Length];
            Vector3[] bestScale = new Vector3[lids.Length];
            float bestScore = -1f;
            foreach (AnimationClip clip in headAnimator.runtimeAnimatorController.animationClips)
            {
                const int steps = 96;
                for (int s = 0; s <= steps; s++)
                {
                    clip.SampleAnimation(headAnimator.gameObject, clip.length * s / steps);
                    float score = 0f;
                    for (int i = 0; i < lids.Length; i++)
                    {
                        float visible = Mathf.Min(1f, lids[i].localScale.x);
                        score += Quaternion.Angle(Quaternion.identity, lids[i].localRotation) * visible;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        for (int i = 0; i < lids.Length; i++)
                        {
                            best[i] = lids[i].localRotation;
                            bestPosition[i] = lids[i].localPosition;
                            bestScale[i] = lids[i].localScale;
                        }
                    }
                }
            }

            for (int i = 0; i < sampledTransforms.Length; i++)
            {
                sampledTransforms[i].localRotation = saved[i];
                sampledTransforms[i].localPosition = savedPosition[i];
                sampledTransforms[i].localScale = savedScale[i];
            }

            if (bestScore > 1f)
            {
                _eyeLids = lids;
                _eyeLidsClosed = best;
                _eyeLidsClosedPosition = bestPosition;
                _eyeLidsClosedScale = bestScale;
            }
        }

        private void ApplyEyeLids()
        {
            if (!Mathf.Approximately(_eyesClosed, _eyesClosedTarget))
            {
                _eyesClosed = Mathf.MoveTowards(_eyesClosed, _eyesClosedTarget, Time.deltaTime * _eyesCloseSpeed);
            }

            if (_eyesClosed <= 0f || _eyeLids == null)
            {
                return;
            }

            for (int i = 0; i < _eyeLids.Length; i++)
            {
                // Vị trí, góc xoay và scale phải cùng một khung: vị trí idle có thể nằm rất xa
                // khi mí bị thu nhỏ; ghép nó với scale nhắm mắt sẽ kéo mesh thành gai dài.
                _eyeLids[i].localPosition = Vector3.Lerp(_eyeLids[i].localPosition, _eyeLidsClosedPosition[i], _eyesClosed);
                _eyeLids[i].localRotation = Quaternion.Slerp(_eyeLids[i].localRotation, _eyeLidsClosed[i], _eyesClosed);
                _eyeLids[i].localScale = Vector3.Lerp(_eyeLids[i].localScale, _eyeLidsClosedScale[i], _eyesClosed);
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindDeep(root.GetChild(i), name);
                if (hit != null)
                {
                    return hit;
                }
            }

            return null;
        }

        /// <summary>Thu chân gần thân một chút để chúng nằm dưới vỏ băng.</summary>
        public void SetFrozenPose(bool frozen)
        {
            if (_frozenPose != frozen)
            {
                _frozenPose = frozen;
                _dirty = true;
            }
        }

        /// <summary>Đặt màu sống lưng theo lớp bên trong kế tiếp.</summary>
        public void SetNestedColor(Color? color, Color? inner = null)
        {
            _nestedColor = color.HasValue ? new Color(color.Value.r, color.Value.g, color.Value.b, 1f) : Color.clear;
            // Tắc kè ≥ 3 màu: dải nhỏ phía đuôi (lớp sau nữa) nằm trong dải lưng.
            _nestedColor2 = color.HasValue && inner.HasValue ? new Color(inner.Value.r, inner.Value.g, inner.Value.b, 1f) : Color.clear;
            _dirty = true;
            ApplyBodyColor(_useMultiColor ? Color.white : _color, _useMultiColor);
        }

        /// <summary>
        /// Cung cấp đường ray liên tục (tọa độ thế giới) cùng cửa sổ cắt [<paramref name="localStart"/>..<paramref name="localEnd"/>]
        /// để giữ nguyên đỉnh góc cua và bán kính bo góc khi rắn trượt qua các ô.
        /// </summary>
        public void SetRailSlice(IReadOnlyList<Vector3> worldPoints, float localStart, float localEnd)
        {
            if (worldPoints == null || worldPoints.Count < 2)
            {
                ClearRailSlice();
                return;
            }

            bool changed = !_hasRailSlice
                || _railWorldPoints.Count != worldPoints.Count
                || Mathf.Abs(_railStart - localStart) > ChangeEpsilon
                || Mathf.Abs(_railEnd - localEnd) > ChangeEpsilon;

            if (!changed)
            {
                for (int i = 0; i < worldPoints.Count; i++)
                {
                    if ((_railWorldPoints[i] - worldPoints[i]).sqrMagnitude > ChangeEpsilonSqr)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
            {
                return;
            }

            _railWorldPoints.Clear();
            for (int i = 0; i < worldPoints.Count; i++)
            {
                _railWorldPoints.Add(worldPoints[i]);
            }

            _railStart = localStart;
            _railEnd = localEnd;
            _railIsDenseCenterline = false;
            _hasRailSlice = true;
            _dirty = true;
        }

        /// <summary>
        /// Cung cấp trực tiếp chuỗi điểm mật độ cao đã làm mượt (<c>interpolatedPointsWorld</c>, 5 điểm/ô chuẩn Gecko Out)
        /// làm đường tâm dựng ống thân và hướng xoay đầu.
        /// </summary>
        public void SetDenseCenterline(IReadOnlyList<Vector3> worldPoints)
        {
            if (worldPoints == null || worldPoints.Count < 2)
            {
                ClearRailSlice();
                return;
            }

            bool changed = !_hasRailSlice
                || !_railIsDenseCenterline
                || _railWorldPoints.Count != worldPoints.Count;

            if (!changed)
            {
                for (int i = 0; i < worldPoints.Count; i++)
                {
                    if ((_railWorldPoints[i] - worldPoints[i]).sqrMagnitude > ChangeEpsilonSqr)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (!changed)
            {
                return;
            }

            _railWorldPoints.Clear();
            for (int i = 0; i < worldPoints.Count; i++)
            {
                _railWorldPoints.Add(worldPoints[i]);
            }

            _railIsDenseCenterline = true;
            _hasRailSlice = true;
            _dirty = true;
        }

        /// <summary>Tắt chế độ đường ray liên tục (quay lại dựng đường tâm trực tiếp từ các khớp).</summary>
        public void ClearRailSlice()
        {
            if (!_hasRailSlice)
            {
                return;
            }

            _hasRailSlice = false;
            _railIsDenseCenterline = false;
            _railWorldPoints.Clear();
            _dirty = true;
        }

        /// <summary>Mở phần da và chi của lớp trong từ đuôi lên đầu.</summary>
        public void SetReveal(float visible)
        {
            _reveal = Mathf.Clamp01(visible);
            _dirty = true;
            ApplyBodyColor(_useMultiColor ? Color.white : _color, _useMultiColor);
        }

        /// <summary>
        /// Sao chép nhịp hoạt ảnh đầu và pha bước chân từ <paramref name="source"/> để chuyển từ skin phụ
        /// sang skin chính trong cùng một khung hình mà không bị nháy hoặc nhảy tư thế.
        /// Nếu đầu / chân chính đang tạm ẩn ở cuối pha chui lỗ thì lưu lại để áp ngay khi <see cref="RebuildVisuals"/> bật lại trong cùng frame.
        /// </summary>
        public void SyncPoseFrom(GeckoSkin source)
        {
            if (source == null)
            {
                return;
            }

            _stridePhase = source._stridePhase;
            _hasPrevHead = false;
            _pendingLegPhaseSync = true;
            ApplyLegStridePhase();

            if (source.headAnimator != null
                && source.headAnimator.isActiveAndEnabled
                && source.headAnimator.isInitialized)
            {
                AnimatorStateInfo srcState = source.headAnimator.GetCurrentAnimatorStateInfo(0);
                _pendingHeadSpeed = source.headAnimator.speed;
                _pendingHeadStateHash = srcState.fullPathHash != 0 ? srcState.fullPathHash : HeadIdleStateId;
                _pendingHeadNormalizedTime = Mathf.Repeat(srcState.normalizedTime, 1f);
                _hasPendingHeadSync = true;
                ApplyPendingHeadSync();
            }
            else
            {
                _hasPendingHeadSync = false;
            }
        }

        /// <summary>
        /// Đặt giá trị số hiển thị trên lưng rắn (≤ 0 sẽ ẩn).
        /// </summary>
        public void SetValue(int value)
        {
            int clamped = value > 0 ? value : 0;
            if (_value == clamped)
            {
                return;
            }

            _value = clamped;
            if (_value <= 0)
            {
                SetValueActive(false);
            }

            _dirty = true;
        }

        /// <summary>
        /// Bật hoặc tắt toàn bộ hiển thị skin (thân, mắt, chân, mũi tên).
        /// </summary>
        public void SetVisible(bool v)
        {
            bool changed = _visible != v;
            _visible = v;

            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = v;
            }

            if (!v)
            {
                KillHeadBounceTween();
                _mouthOpen = false;
                _hasSmoothedHeadForward = false;
                SetEyesActive(false);
                HideAllLegs();
                HideLegModels();
                SetModelActive(headModel, false);
                SetArrowActive(false);
                SetValueActive(false);
            }
            else if (changed)
            {
                _dirty = true;
            }
        }

        private void OnEnable()
        {
            _hasPrevHead = false;
            _hasSmoothedHeadForward = false;
            _dirty = true;
            if (!showLegs)
            {
                HideAllLegs();
                HideLegModels();
            }
        }

        private void OnDisable()
        {
            _mouthOpen = false;
            KillHeadBounceTween();
        }

        private void OnDestroy()
        {
            KillHeadBounceTween();
            DestroyMesh(ref _bodyMesh, bodyFilter);
            DestroyMesh(ref _arrowMesh, arrowFilter);
        }

        private void LateUpdate()
        {
            if (showLegs)
            {
                UpdateLegAnimation();
            }

            ApplyEyeLids();

            if (!_visible || _activeCount <= 0 || _head == null || _cellSize <= DuplicateEpsilon)
            {
                if (_visible && _bodyMesh != null && _bodyMesh.vertexCount > 0)
                {
                    _bodyMesh.Clear();
                }

                SetEyesActive(false);
                HideAllLegs();
                HideLegModels();
                SetArrowActive(false);
                SetValueActive(false);
                return;
            }

            float centerY = bodyHeight * _cellSize;
            CollectRawJoints(centerY);

            if (!_dirty && !HasJointStateChanged())
            {
                TickSmoothHeadRotation();
                return;
            }

            CachePreviousJointState();
            _dirty = false;

            RebuildVisuals();
        }

        private void CollectRawJoints(float centerY)
        {
            _rawJoints.Clear();
            _rawScales.Clear();

            int maxAvailable = 1 + _segments.Count;
            int count = _activeCount < maxAvailable ? _activeCount : maxAvailable;
            float? referenceY = null;
            if (_jointHeightReference.HasValue)
            {
                referenceY = transform.InverseTransformPoint(_jointHeightReference.Value).y;
            }

            Vector3 headLocal = transform.InverseTransformPoint(_head.position);
            headLocal.y = centerY + (headLocal.y - (referenceY ?? headLocal.y));
            _rawJoints.Add(headLocal);
            _rawScales.Add(ComputeScaleFactor(_head, 0));

            for (int i = 1; i < count; i++)
            {
                Transform seg = _segments[i - 1];
                if (seg == null)
                {
                    continue;
                }

                Vector3 segLocal = transform.InverseTransformPoint(seg.position);
                segLocal.y = centerY + (segLocal.y - (referenceY ?? segLocal.y));
                _rawJoints.Add(segLocal);
                _rawScales.Add(ComputeScaleFactor(seg, i));
            }

            if (_tailJoint != LinkedTailJoint.Free && _tailTarget != null)
            {
                Vector3 targetLocal = transform.InverseTransformPoint(_tailTarget.position);
                targetLocal.y = centerY + (targetLocal.y - (referenceY ?? targetLocal.y));
                _tailTargetLocal = targetLocal;
                _hasTailTargetPos = true;
            }
            else
            {
                _hasTailTargetPos = false;
            }

            if (_biteTarget != null)
            {
                Vector3 biteLocal = transform.InverseTransformPoint(_biteTarget.position);
                biteLocal.y = centerY;
                _biteTargetLocal = biteLocal;
                _hasBiteTargetPos = true;
            }
            else
            {
                _hasBiteTargetPos = false;
            }
        }

        private bool HasJointStateChanged()
        {
            if (_hasTailTargetPos != _prevHasTailTargetPos)
            {
                return true;
            }

            if (_hasTailTargetPos && (_tailTargetLocal - _prevTailTargetLocal).sqrMagnitude > ChangeEpsilonSqr)
            {
                return true;
            }

            if (_hasBiteTargetPos != _prevHasBiteTargetPos
                || (_hasBiteTargetPos && (_biteTargetLocal - _prevBiteTargetLocal).sqrMagnitude > ChangeEpsilonSqr))
            {
                return true;
            }

            int count = _rawJoints.Count;
            if (count != _prevJoints.Count)
            {
                return true;
            }

            for (int i = 0; i < count; i++)
            {
                if ((_rawJoints[i] - _prevJoints[i]).sqrMagnitude > ChangeEpsilonSqr)
                {
                    return true;
                }

                if (Mathf.Abs(_rawScales[i] - _prevScales[i]) > ChangeEpsilon)
                {
                    return true;
                }
            }

            return false;
        }

        private void CachePreviousJointState()
        {
            _prevJoints.Clear();
            _prevScales.Clear();

            int count = _rawJoints.Count;
            for (int i = 0; i < count; i++)
            {
                _prevJoints.Add(_rawJoints[i]);
                _prevScales.Add(_rawScales[i]);
            }

            _prevHasTailTargetPos = _hasTailTargetPos;
            _prevHasBiteTargetPos = _hasBiteTargetPos;
            _prevBiteTargetLocal = _biteTargetLocal;
            _prevTailTargetLocal = _tailTargetLocal;
        }

        private void RebuildVisuals()
        {
            EnsureBodyMesh();
            EnsureArrowMesh();
            if (showLegs)
            {
                EnsureLegs();
            }
            else
            {
                HideAllLegs();
                HideLegModels();
            }

            if (_hasColor)
            {
                ApplyColors();
            }

            if (_rawJoints.Count == 0)
            {
                ClearVisuals();
                return;
            }

            // Gộp các khớp trùng nhau (xảy ra khi các đốt chồng lên nhau trong hoạt ảnh) nhưng vẫn giữ chỉ số ô gốc để tô đúng màu đoạn.
            _cleanJoints.Clear();
            _cleanScales.Clear();
            _cleanJointIndices.Clear();
            _cleanJoints.Add(_rawJoints[0]);
            _cleanScales.Add(_rawScales[0]);
            _cleanJointIndices.Add(0);

            float maxScale = _rawScales[0];
            for (int i = 1; i < _rawJoints.Count; i++)
            {
                float s = _rawScales[i];
                if (s > maxScale)
                {
                    maxScale = s;
                }

                int lastIdx = _cleanJoints.Count - 1;
                if ((_rawJoints[i] - _cleanJoints[lastIdx]).sqrMagnitude >= DuplicateEpsilonSqr)
                {
                    _cleanJoints.Add(_rawJoints[i]);
                    _cleanScales.Add(s);
                    _cleanJointIndices.Add(i);
                }
                else if (s > _cleanScales[lastIdx])
                {
                    _cleanScales[lastIdx] = s;
                    _cleanJointIndices[lastIdx] = i;
                }
            }

            if (maxScale <= MinVisibleScale)
            {
                ClearVisuals();
                return;
            }

            int safeRings = Mathf.Max(3, ringSegments);
            float safeFlatten = Mathf.Clamp(flatten, 0.1f, 2f);
            float uvScale = Mathf.Max(DuplicateEpsilon, _cellSize * Mathf.Max(0.01f, uvTiling));

            bool useTailTarget = _tailJoint != LinkedTailJoint.Free
                && _hasTailTargetPos
                && _tailTargetWeight > DuplicateEpsilon;
            int cleanCount = _cleanJoints.Count;
            bool singleJointFallback = cleanCount == 1
                && (!useTailTarget || (_tailTargetLocal - _cleanJoints[0]).sqrMagnitude <= DuplicateEpsilonSqr);

            if (singleJointFallback)
            {
                BuildSingleJointSphere(_cleanJoints[0], _cleanScales[0], safeRings, safeFlatten, uvScale);
                if (headModel != null)
                {
                    SetEyesActive(false);
                    Vector3 forward = transform.InverseTransformDirection(_head.forward);
                    UpdateHeadModel(_cleanJoints[0], forward, _cleanScales[0]);
                }
                else
                {
                    UpdateEyesSingleJoint(_cleanJoints[0], _cleanScales[0]);
                }

                HideAllLegs();
                HideLegModels();
                SetArrowActive(false);
                SetValueActive(false);
                return;
            }

            // Dựng đường tâm kèm đoạn kéo dài chóp đuôi (hoặc khớp nối sang đoạn kế cận).
            _jointsWithTail.Clear();
            _jointsWithTailScales.Clear();
            _jointsWithTailIndices.Clear();
            for (int i = 0; i < cleanCount; i++)
            {
                _jointsWithTail.Add(_cleanJoints[i]);
                _jointsWithTailScales.Add(_cleanScales[i]);
                _jointsWithTailIndices.Add(_cleanJointIndices[i]);
            }

            float tailScale = _cleanScales[cleanCount - 1];
            float tailTargetSegLen = 0f;
            if (useTailTarget)
            {
                Vector3 toTarget = _tailTargetLocal - _cleanJoints[cleanCount - 1];
                float toTargetLen = toTarget.magnitude;
                if (toTargetLen > DuplicateEpsilon)
                {
                    _jointsWithTail.Add(_tailTargetLocal);
                    _jointsWithTailScales.Add(tailScale);
                    _jointsWithTailIndices.Add(_cleanJointIndices[cleanCount - 1]);
                    tailTargetSegLen = toTargetLen;
                }
            }
            else if (_tailJoint == LinkedTailJoint.Free && cleanCount >= 2)
            {
                Vector3 tailVec = _cleanJoints[cleanCount - 1] - _cleanJoints[cleanCount - 2];
                tailVec.y = 0f;
                float tailVecLen = tailVec.magnitude;
                float extendDist = tailExtend * _cellSize * Mathf.Clamp01(tailScale);
                if (tailVecLen > DuplicateEpsilon && extendDist > DuplicateEpsilon)
                {
                    Vector3 tailTip = _cleanJoints[cleanCount - 1] + ((tailVec / tailVecLen) * extendDist);
                    _jointsWithTail.Add(tailTip);
                    _jointsWithTailScales.Add(tailScale);
                    _jointsWithTailIndices.Add(_cleanJointIndices[cleanCount - 1]);
                }
            }

            float jointTotalLength = GeckoSkinMath.ComputeArcLengths(_jointsWithTail, _jointArcLengths);
            if (_hasRailSlice && _railWorldPoints.Count >= 2 && !useTailTarget)
            {
                float centerY = bodyHeight * _cellSize;
                if (_railIsDenseCenterline)
                {
                    _centerline.Clear();
                    for (int i = 0; i < _railWorldPoints.Count; i++)
                    {
                        Vector3 localPt = transform.InverseTransformPoint(_railWorldPoints[i]);
                        localPt.y = centerY;
                        if (_centerline.Count == 0
                            || (localPt - _centerline[_centerline.Count - 1]).sqrMagnitude >= DuplicateEpsilonSqr)
                        {
                            _centerline.Add(localPt);
                        }
                    }
                }
                else
                {
                    _railLocalPoints.Clear();
                    for (int i = 0; i < _railWorldPoints.Count; i++)
                    {
                        Vector3 localPt = transform.InverseTransformPoint(_railWorldPoints[i]);
                        localPt.y = centerY;
                        _railLocalPoints.Add(localPt);
                    }

                    GeckoSkinMath.BuildSlicedCenterline(
                        _railLocalPoints,
                        _railStart,
                        _railEnd,
                        cornerRadius * _cellSize,
                        CornerSamples,
                        _cellSize * 0.25f,
                        _centerline);
                }

                if (_tailJoint == LinkedTailJoint.Free && _centerline.Count >= 2)
                {
                    int lastIdx = _centerline.Count - 1;
                    Vector3 tailVec = _centerline[lastIdx] - _centerline[lastIdx - 1];
                    tailVec.y = 0f;
                    float tailVecLen = tailVec.magnitude;
                    float extendDist = tailExtend * _cellSize * Mathf.Clamp01(tailScale);
                    if (tailVecLen > DuplicateEpsilon && extendDist > DuplicateEpsilon)
                    {
                        _centerline.Add(_centerline[lastIdx] + ((tailVec / tailVecLen) * extendDist));
                    }
                }
            }
            else
            {
                GeckoSkinMath.BuildCenterline(
                    _jointsWithTail,
                    cornerRadius * _cellSize,
                    CornerSamples,
                    _centerline,
                    _cellSize * 0.25f);
            }

            float totalLength = GeckoSkinMath.ComputeArcLengths(_centerline, _centerArcLengths);
            float fullLengthBeforeTrim = totalLength;
            float trimmedTailDist = 0f;
            float underHeadLen = 0f;

            // Nối đủ tới ô kế để giữ nguyên bán kính bo góc cornerRadius, rồi cắt bớt phần thừa ở cuối đúng ranh giới khớp.
            if (useTailTarget && tailTargetSegLen > DuplicateEpsilon)
            {
                if (_tailJoint == LinkedTailJoint.TailToTail)
                {
                    float extFrac = 0.5f * _tailTargetWeight;
                    trimmedTailDist = (1f - extFrac) * tailTargetSegLen;
                    totalLength = TrimCenterlineEnd(trimmedTailDist);
                }
                else if (_tailJoint == LinkedTailJoint.TailToHead)
                {
                    // Chủ dự án (2026-11-30, video level 66): thân con trước giữ nguyên bề ngang chạy thẳng tới gáy đầu con sau
                    // rồi đổi màu (như khớp đuôi – đuôi), không thuôn / hạ xuống dưới đầu. Kéo quá ranh giới ô một chút để gáy đầu che mép.
                    float extFrac = Mathf.Clamp01(tailIntoHeadReach) * _tailTargetWeight;
                    trimmedTailDist = (1f - extFrac) * tailTargetSegLen;
                    totalLength = TrimCenterlineEnd(trimmedTailDist);
                    underHeadLen = Mathf.Max(0f, (extFrac - 0.5f) * tailTargetSegLen);
                }
            }

            if (_centerline.Count < 2 || totalLength <= DuplicateEpsilon)
            {
                BuildSingleJointSphere(_cleanJoints[0], _cleanScales[0], safeRings, safeFlatten, uvScale);
                if (headModel != null)
                {
                    SetEyesActive(false);
                    Vector3 forward = transform.InverseTransformDirection(_head.forward);
                    UpdateHeadModel(_cleanJoints[0], forward, _cleanScales[0]);
                }
                else
                {
                    UpdateEyesSingleJoint(_cleanJoints[0], _cleanScales[0]);
                }

                HideAllLegs();
                HideLegModels();
                SetArrowActive(false);
                SetValueActive(false);
                return;
            }

            _headPoint = _centerline[0];
            float headLookDist = Mathf.Min(totalLength, _cellSize * 0.40f);
            if (headLookDist > DuplicateEpsilon)
            {
                GeckoSkinMath.SamplePolyline(_centerline, _centerArcLengths, headLookDist, out Vector3 behindHead, out _, out _);
                Vector3 tangentForward = _headPoint - behindHead;
                tangentForward.y = 0f;
                _headForward = tangentForward.sqrMagnitude > DuplicateEpsilonSqr
                    ? tangentForward
                    : _centerline[0] - _centerline[1];
            }
            else
            {
                _headForward = _centerline[0] - _centerline[1];
            }
            if (_hasBiteTargetPos)
            {
                // Cắn đuôi: mõm quay về ô đuôi đoạn trước (kể cả khi khớp nằm ở góc rẽ).
                Vector3 biteDir = _biteTargetLocal - _headPoint;
                biteDir.y = 0f;
                if (biteDir.sqrMagnitude > DuplicateEpsilonSqr)
                {
                    _headForward = biteDir;
                }
            }
            float trimmedHeadDist = 0f;
            if (_headVisible && headModel != null && bodyStartOffset > 0f)
            {
                float cut = Mathf.Min(bodyStartOffset * _cellSize * _cleanScales[0], totalLength * 0.5f);
                trimmedHeadDist = cut;
                totalLength = TrimCenterlineStart(cut);
            }

            _ownBodyLength = Mathf.Max(0f, totalLength - underHeadLen);

            InterpolateCenterlineAttributes(
                totalLength,
                jointTotalLength,
                trimmedHeadDist,
                fullLengthBeforeTrim,
                trimmedTailDist > DuplicateEpsilon);

            if (_tailJoint == LinkedTailJoint.TailToHead && underHeadLen > DuplicateEpsilon)
            {
                ApplyTailIntoMouth(totalLength, underHeadLen);
            }

            BuildTubeMesh(totalLength, safeRings, safeFlatten, uvScale);

            if (headModel != null)
            {
                SetEyesActive(false);
                UpdateHeadModel(_headPoint, _headForward, _centerScales[0]);
            }
            else
            {
                UpdateEyesMultiJoint();
            }

            if (!showLegs)
            {
                HideAllLegs();
                HideLegModels();
            }
            else if (HasLegModels)
            {
                HideAllLegs();
                UpdateLegModels(_ownBodyLength);
            }
            else
            {
                UpdateLegs(_ownBodyLength);
            }

            UpdateArrow(totalLength, safeFlatten);
            UpdateValueText(_ownBodyLength, safeFlatten);
        }

        private void InterpolateCenterlineAttributes(
            float totalLength,
            float jointTotalLength,
            float trimmedHeadDist,
            float originalTotalLength,
            bool useFullArcForScale)
        {
            _centerScales.Clear();
            _centerRadii.Clear();
            _centerTangents.Clear();
            _centerColors.Clear();

            int count = _centerline.Count;
            int jointCount = _jointsWithTail.Count;
            int jointCursor = 0;
            int colorJointCursor = 0;
            bool computeColors = _useMultiColor && _cellColors.Count > 0;
            bool blendTailSeamRadius = (_tailJoint == LinkedTailJoint.TailToTail || _tailJoint == LinkedTailJoint.TailToHead) && _tailTargetWeight > DuplicateEpsilon;
            float seamRadius = blendTailSeamRadius ? EvaluateTailToTailRadius() : 0f;

            for (int i = 0; i < count; i++)
            {
                float t01 = totalLength > DuplicateEpsilon ? _centerArcLengths[i] / totalLength : 0f;

                float scaleFactor;
                if (jointCount <= 1 || jointTotalLength <= DuplicateEpsilon)
                {
                    scaleFactor = _jointsWithTailScales[0];
                }
                else
                {
                    float scaleT01 = t01;
                    if (useFullArcForScale && originalTotalLength > DuplicateEpsilon)
                    {
                        scaleT01 = Mathf.Clamp01((trimmedHeadDist + _centerArcLengths[i]) / originalTotalLength);
                    }

                    float mappedJointDist = scaleT01 * jointTotalLength;
                    while (jointCursor < jointCount - 2 && _jointArcLengths[jointCursor + 1] < mappedJointDist)
                    {
                        jointCursor++;
                    }

                    float j0 = _jointArcLengths[jointCursor];
                    float j1 = _jointArcLengths[jointCursor + 1];
                    float span = j1 - j0;
                    float frac = span > DuplicateEpsilon ? Mathf.Clamp01((mappedJointDist - j0) / span) : 0f;
                    scaleFactor = Mathf.Lerp(_jointsWithTailScales[jointCursor], _jointsWithTailScales[jointCursor + 1], frac);
                }

                if (computeColors)
                {
                    int cellIdx;
                    if (jointCount <= 1 || jointTotalLength <= DuplicateEpsilon)
                    {
                        cellIdx = _jointsWithTailIndices.Count > 0 ? _jointsWithTailIndices[0] : 0;
                    }
                    else
                    {
                        float fullDist = trimmedHeadDist + _centerArcLengths[i];
                        float fullT01 = originalTotalLength > DuplicateEpsilon
                            ? Mathf.Clamp01(fullDist / originalTotalLength)
                            : t01;
                        float mappedColorDist = fullT01 * jointTotalLength;
                        while (colorJointCursor < jointCount - 2 && _jointArcLengths[colorJointCursor + 1] < mappedColorDist)
                        {
                            colorJointCursor++;
                        }

                        float cj0 = _jointArcLengths[colorJointCursor];
                        float cj1 = _jointArcLengths[colorJointCursor + 1];
                        float cSpan = cj1 - cj0;
                        float cFrac = cSpan > DuplicateEpsilon ? Mathf.Clamp01((mappedColorDist - cj0) / cSpan) : 0f;
                        float origJointF = Mathf.Lerp(
                            _jointsWithTailIndices[colorJointCursor],
                            _jointsWithTailIndices[colorJointCursor + 1],
                            cFrac);
                        cellIdx = Mathf.RoundToInt(origJointF);
                    }

                    cellIdx = Mathf.Clamp(cellIdx, 0, _cellColors.Count - 1);
                    _centerColors.Add(_cellColors[cellIdx]);
                }

                float profileRadius = EvaluateRadius(t01);
                if (blendTailSeamRadius)
                {
                    // Chuyển mượt về bán kính khớp chung ở nửa cuối để hai ống gặp nhau phẳng mịn, không thắt eo và cùng pháp tuyến.
                    float seamBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.85f, t01)) * _tailTargetWeight;
                    profileRadius = Mathf.Lerp(profileRadius, seamRadius, seamBlend);
                }

                float radius = profileRadius * _cellSize * scaleFactor;
                _centerScales.Add(scaleFactor);
                _centerRadii.Add(radius);

                Vector3 tangent;
                if (i == 0)
                {
                    tangent = _centerline[1] - _centerline[0];
                }
                else if (i == count - 1)
                {
                    tangent = _centerline[count - 1] - _centerline[count - 2];
                }
                else
                {
                    tangent = _centerline[i + 1] - _centerline[i - 1];
                }

                tangent.y = 0f;
                if (tangent.sqrMagnitude > DuplicateEpsilonSqr)
                {
                    tangent.Normalize();
                }
                else if (i > 0)
                {
                    tangent = _centerTangents[i - 1];
                }
                else
                {
                    tangent = Vector3.forward;
                }

                _centerTangents.Add(tangent);
            }
        }

        private void BuildTubeMesh(float totalLength, int segments, float yFlatten, float uvScale)
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _bodyArcUvs.Clear();
            _vertexColors.Clear();
            _triangles.Clear();

            int ringVerts = segments + 1;
            int centerCount = _centerline.Count;
            bool writeColors = _useMultiColor && _centerColors.Count == centerCount;

            int boundaryCount = 0;
            if (writeColors)
            {
                for (int i = 1; i < centerCount; i++)
                {
                    if (!Color32Equal(_centerColors[i], _centerColors[i - 1]))
                    {
                        boundaryCount++;
                    }
                }
            }

            float tailCapScale = _tailJoint == LinkedTailJoint.Free ? 1f : Mathf.Clamp01(1f - _tailTargetWeight);
            if (_tailJoint == LinkedTailJoint.TailToHead)
            {
                // Đuôi bị cắn: bo tròn đầu mút (không cắt phẳng) để mép nằm gọn trong miệng đầu con sau, không lộ góc vuông.
                tailCapScale = Mathf.Max(TailInMouthCapScale, tailCapScale);
            }

            bool flatTailCap = tailCapScale <= 0.02f;
            int tailCapRings = flatTailCap ? 1 : TailCapRings;

            int totalRings = HeadCapRings + centerCount + boundaryCount + tailCapRings;
            EnsureMeshBufferCapacity(totalRings * ringVerts, (totalRings - 1) * segments * 6, writeColors);

            // 1. Nắp bán cầu đầu (từ đỉnh mũi về vòng 0 dọc theo hướng +T0).
            Vector3 pHead = _centerline[0];
            Vector3 tHead = _centerTangents[0];
            Vector3 rHead = Vector3.Cross(Vector3.up, tHead);
            float radHead = _centerRadii[0];
            float tailCapSpan = flatTailCap ? 0f : _centerRadii[centerCount - 1] * TailTipLengthRatio * tailCapScale;
            _arcStart = -radHead / uvScale;
            _arcSpan = Mathf.Max(DuplicateEpsilon, (radHead + totalLength + tailCapSpan) / uvScale);
            _arcUvToCells = uvScale / _cellSize;
            _stripLength = totalLength / _cellSize;
            Color32 headColor = writeColors ? _centerColors[0] : (Color32)Color.white;

            for (int k = 0; k < HeadCapRings; k++)
            {
                float phi = (Mathf.PI * 0.5f) * (1f - ((float)k / HeadCapRings));
                float cosPhi = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);
                Vector3 ringCenter = pHead - (tHead * (sinPhi * radHead));
                float ringRadius = cosPhi * radHead;
                float vCoord = -(sinPhi * radHead) / uvScale;

                AppendCapRing(ringCenter, rHead, tHead, ringRadius, cosPhi, -sinPhi, segments, yFlatten, vCoord, writeColors, headColor);
            }

            // 2. Các vòng dọc thân ống từ đầu đến cuối đường tâm; chèn thêm 1 vòng trùng vị trí tại ranh giới màu để đường chuyển màu sắc nét.
            for (int i = 0; i < centerCount; i++)
            {
                Vector3 center = _centerline[i];
                Vector3 tangent = _centerTangents[i];
                Vector3 right = Vector3.Cross(Vector3.up, tangent);
                float radius = _centerRadii[i];
                float vCoord = _centerArcLengths[i] / uvScale;

                float slope = 0f;
                if (i > 0 && i < centerCount - 1)
                {
                    float ds = _centerArcLengths[i + 1] - _centerArcLengths[i - 1];
                    if (ds > DuplicateEpsilon)
                    {
                        slope = Mathf.Clamp((_centerRadii[i + 1] - _centerRadii[i - 1]) / ds, -1f, 1f);
                    }
                }

                if (writeColors && i > 0 && !Color32Equal(_centerColors[i], _centerColors[i - 1]))
                {
                    AppendTubeRing(center, right, tangent, radius, slope, segments, yFlatten, vCoord, true, _centerColors[i - 1]);
                }

                Color32 ringColor = writeColors ? _centerColors[i] : (Color32)Color.white;
                AppendTubeRing(center, right, tangent, radius, slope, segments, yFlatten, vCoord, writeColors, ringColor);
            }

            // 3. Nắp cuối đuôi: cắt phẳng kín tại khớp nối (không thò sang đoạn kế), bo tròn bình thường khi đuôi tự do.
            int lastIdx = centerCount - 1;
            Vector3 pTail = _centerline[lastIdx];
            Vector3 tTail = _centerTangents[lastIdx];
            Vector3 rTail = Vector3.Cross(Vector3.up, tTail);
            float radTail = _centerRadii[lastIdx];
            Color32 tailColor = writeColors ? _centerColors[lastIdx] : (Color32)Color.white;

            if (flatTailCap)
            {
                float vCoord = totalLength / uvScale;
                AppendCapRing(pTail, rTail, tTail, 0f, 0f, 1f, segments, yFlatten, vCoord, writeColors, tailColor);
            }
            else
            {
                float effectiveTipRatio = TailTipLengthRatio * tailCapScale;
                float tailTipLen = radTail * effectiveTipRatio;
                for (int k = 1; k <= TailCapRings; k++)
                {
                    float phi = (Mathf.PI * 0.5f) * ((float)k / TailCapRings);
                    float cosPhi = Mathf.Cos(phi);
                    float sinPhi = Mathf.Sin(phi);
                    Vector3 ringCenter = pTail + (tTail * (sinPhi * tailTipLen));
                    float ringRadius = cosPhi * radTail;
                    float vCoord = (totalLength + (sinPhi * tailTipLen)) / uvScale;

                    AppendCapRing(ringCenter, rTail, tTail, ringRadius, cosPhi, sinPhi / effectiveTipRatio, segments, yFlatten, vCoord, writeColors, tailColor);
                }
            }

            ConnectAllRings(totalRings, segments);
            UploadBodyMesh();
        }

        private void BuildSingleJointSphere(
            Vector3 center,
            float scaleFactor,
            int segments,
            float yFlatten,
            float uvScale)
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _bodyArcUvs.Clear();
            _vertexColors.Clear();
            _triangles.Clear();

            float radius = headRadius * _cellSize * scaleFactor;
            if (radius <= DuplicateEpsilon)
            {
                if (_bodyMesh != null)
                {
                    _bodyMesh.Clear();
                }

                return;
            }

            // Với 1 khớp, mắt nhìn hướng -Z nên trục thân đi từ mũi (-Z) về sau (+Z).
            Vector3 tangent = Vector3.forward;
            Vector3 right = Vector3.right;
            _arcStart = -radius / uvScale;
            _arcSpan = 2f * radius / uvScale;
            _arcUvToCells = uvScale / _cellSize;
            _stripLength = 0f;
            int totalRings = SingleJointLatRings + 1;
            bool writeColors = _useMultiColor && _cellColors.Count > 0;
            Color32 sphereColor = writeColors ? (Color32)_cellColors[0] : (Color32)Color.white;

            EnsureMeshBufferCapacity(totalRings * (segments + 1), SingleJointLatRings * segments * 6, writeColors);

            for (int k = 0; k <= SingleJointLatRings; k++)
            {
                float phi = (-Mathf.PI * 0.5f) + (Mathf.PI * ((float)k / SingleJointLatRings));
                float cosPhi = Mathf.Cos(phi);
                float sinPhi = Mathf.Sin(phi);
                Vector3 ringCenter = center + (tangent * (sinPhi * radius));
                float ringRadius = cosPhi * radius;
                float vCoord = (sinPhi * radius) / uvScale;

                AppendCapRing(ringCenter, right, tangent, ringRadius, cosPhi, sinPhi, segments, yFlatten, vCoord, writeColors, sphereColor);
            }

            ConnectAllRings(totalRings, segments);
            UploadBodyMesh();
        }

        private void AppendTubeRing(
            Vector3 center,
            Vector3 right,
            Vector3 tangent,
            float radius,
            float radiusSlope,
            int segments,
            float yFlatten,
            float vCoord,
            bool writeColor,
            Color32 ringColor)
        {
            float angleStep = (Mathf.PI * 2f) / segments;
            for (int j = 0; j <= segments; j++)
            {
                float theta = j == segments ? 0f : j * angleStep;
                float cosT = Mathf.Cos(theta);
                float sinT = Mathf.Sin(theta);

                Vector3 pos = center
                    + (right * (cosT * radius))
                    + (Vector3.up * (sinT * radius * yFlatten));

                Vector3 normal = (right * (cosT * yFlatten))
                    + (Vector3.up * sinT)
                    - (tangent * (radiusSlope * yFlatten));
                float nMag = normal.magnitude;
                normal = nMag > DuplicateEpsilon ? normal / nMag : Vector3.up;

                _vertices.Add(pos);
                _normals.Add(normal);
                _uvs.Add(new Vector2((float)j / segments, vCoord));
                _bodyArcUvs.Add(new Vector3((vCoord - _arcStart) / _arcSpan, vCoord * _arcUvToCells, _stripLength));
                if (writeColor)
                {
                    _vertexColors.Add(ringColor);
                }
            }
        }

        private void AppendCapRing(
            Vector3 ringCenter,
            Vector3 right,
            Vector3 tangent,
            float ringRadius,
            float cosPhi,
            float sinPhiSigned,
            int segments,
            float yFlatten,
            float vCoord,
            bool writeColor,
            Color32 ringColor)
        {
            float angleStep = (Mathf.PI * 2f) / segments;
            for (int j = 0; j <= segments; j++)
            {
                float theta = j == segments ? 0f : j * angleStep;
                float cosT = Mathf.Cos(theta);
                float sinT = Mathf.Sin(theta);

                Vector3 pos = ringCenter
                    + (right * (cosT * ringRadius))
                    + (Vector3.up * (sinT * ringRadius * yFlatten));

                Vector3 normal = (right * (cosPhi * cosT * yFlatten))
                    + (Vector3.up * (cosPhi * sinT))
                    + (tangent * (sinPhiSigned * yFlatten));
                float nMag = normal.magnitude;
                normal = nMag > DuplicateEpsilon ? normal / nMag : Vector3.up;

                _vertices.Add(pos);
                _normals.Add(normal);
                _uvs.Add(new Vector2((float)j / segments, vCoord));
                _bodyArcUvs.Add(new Vector3((vCoord - _arcStart) / _arcSpan, vCoord * _arcUvToCells, _stripLength));
                if (writeColor)
                {
                    _vertexColors.Add(ringColor);
                }
            }
        }

        private void ConnectAllRings(int totalRings, int segments)
        {
            int ringVerts = segments + 1;
            for (int r = 0; r < totalRings - 1; r++)
            {
                int row0 = r * ringVerts;
                int row1 = row0 + ringVerts;

                for (int j = 0; j < segments; j++)
                {
                    int a = row0 + j;
                    int b = a + 1;
                    int c = row1 + j;
                    int d = c + 1;

                    _triangles.Add(a);
                    _triangles.Add(b);
                    _triangles.Add(c);

                    _triangles.Add(b);
                    _triangles.Add(d);
                    _triangles.Add(c);
                }
            }
        }

        private void UploadBodyMesh()
        {
            if (_bodyMesh == null)
            {
                return;
            }

            _bodyMesh.Clear();
            if (_vertices.Count == 0)
            {
                return;
            }

            _bodyMesh.SetVertices(_vertices);
            _bodyMesh.SetNormals(_normals);
            _bodyMesh.SetUVs(0, _uvs);
            _bodyMesh.SetUVs(1, _bodyArcUvs);
            if (_vertexColors.Count == _vertices.Count)
            {
                _bodyMesh.SetColors(_vertexColors);
            }

            _bodyMesh.SetTriangles(_triangles, 0, true);
        }

        private void UpdateEyesSingleJoint(Vector3 headPos, float headScale)
        {
            if (eyesRoot == null)
            {
                return;
            }

            headScale *= RevealPartScale(0.05f);
            if (!_headVisible || headScale <= MinVisibleScale)
            {
                SetEyesActive(false);
                return;
            }

            SetEyesActive(true);
            float eyeY = headPos.y + (headRadius * _cellSize * EyeHeightFactor * headScale);
            eyesRoot.localPosition = new Vector3(headPos.x, eyeY, headPos.z);
            eyesRoot.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            eyesRoot.localScale = Vector3.one * (_cellSize * headScale * _headBounceScale);
        }

        private void UpdateEyesMultiJoint()
        {
            if (eyesRoot == null)
            {
                return;
            }

            float headScale = _cleanScales[0] * RevealPartScale(0.05f);
            if (!_headVisible || headScale <= MinVisibleScale)
            {
                SetEyesActive(false);
                return;
            }

            Vector3 headPos = _cleanJoints[0];
            Vector3 lookDir = _headForward;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > DuplicateEpsilonSqr)
            {
                lookDir.Normalize();
            }
            else
            {
                lookDir = Vector3.back;
            }

            SetEyesActive(true);
            float eyeY = headPos.y + (headRadius * _cellSize * EyeHeightFactor * headScale);
            eyesRoot.localPosition = new Vector3(headPos.x, eyeY, headPos.z);
            eyesRoot.localRotation = Quaternion.LookRotation(lookDir, Vector3.up);
            eyesRoot.localScale = Vector3.one * (_cellSize * headScale * _headBounceScale);
        }

        private void UpdateLegs(float totalLength)
        {
            if (!_legsCreated)
            {
                return;
            }

            if (_cleanJoints.Count == 1 && totalLength < (0.45f * _cellSize))
            {
                HideAllLegs();
                return;
            }

            bool twoLegsOnly = totalLength < (TwoLegLengthThreshold * _cellSize);
            if (twoLegsOnly)
            {
                PlaceLegPair(0, totalLength * MidLegRatio, false);
                SetLegActive(2, false);
                SetLegActive(3, false);
            }
            else
            {
                // Như Gecko Out: chân trước ngay sau đầu chĩa về trước, chân sau gần đuôi chĩa về sau.
                float front = Mathf.Min(FrontLegDistanceCells * _cellSize, totalLength * FrontLegRatio * 1.6f);
                float back = Mathf.Max(totalLength - (BackLegDistanceCells * _cellSize), totalLength * BackLegRatio * 0.85f);
                PlaceLegPair(0, front, false);
                PlaceLegPair(2, back, true);
            }
        }

        private void PlaceLegPair(int startIndex, float sampleDist, bool pointBackward)
        {
            GeckoSkinMath.SamplePolyline(
                _centerline,
                _centerArcLengths,
                sampleDist,
                out Vector3 pos,
                out Vector3 tangent,
                out float t01);

            float scaleFactor = SampleCenterScale(t01) * RevealPartScale(t01);
            if (scaleFactor <= MinVisibleScale)
            {
                SetLegActive(startIndex, false);
                SetLegActive(startIndex + 1, false);
                return;
            }

            Vector3 forward = pointBackward ? tangent : -tangent;
            Vector3 sideRight = Vector3.Cross(Vector3.up, tangent);
            float sideOffset = bodyRadius * LegSideOffsetFactor * _cellSize * scaleFactor * (_frozenPose ? 0.74f : 1f);
            float angleRad = LegForwardAngleDeg * Mathf.Deg2Rad;
            float cosA = Mathf.Cos(angleRad);
            float sinA = Mathf.Sin(angleRad);
            Vector3 legScale = Vector3.one * (_cellSize * scaleFactor * (_frozenPose ? 0.84f : 1f));

            PlaceSingleLeg(startIndex, pos, sideRight, forward, sideOffset, cosA, sinA, legScale);
            PlaceSingleLeg(startIndex + 1, pos, -sideRight, forward, sideOffset, cosA, sinA, legScale);

            if (_useMultiColor && _centerColors.Count > 0)
            {
                Color pairColor = SampleCenterColor(t01);
                ApplyColor(_legs[startIndex], pairColor);
                ApplyColor(_legs[startIndex + 1], pairColor);
            }
        }

        private void PlaceSingleLeg(
            int legIndex,
            Vector3 spinePos,
            Vector3 sideDir,
            Vector3 forwardDir,
            float sideOffset,
            float cosAngle,
            float sinAngle,
            Vector3 legScale)
        {
            Renderer leg = _legs[legIndex];
            if (leg == null)
            {
                return;
            }

            // Trục +X của mẫu chân hướng ra ngoài, hơi chéo về phía đầu 25°.
            Vector3 outDir = (sideDir * cosAngle) + (forwardDir * sinAngle);
            outDir.y = 0f;
            if (outDir.sqrMagnitude > DuplicateEpsilonSqr)
            {
                outDir.Normalize();
            }
            else
            {
                outDir = sideDir;
            }

            Vector3 localForward = Vector3.Cross(outDir, Vector3.up);
            Transform legTransform = leg.transform;
            legTransform.localPosition = new Vector3(
                spinePos.x + (sideDir.x * sideOffset),
                spinePos.y - (0.06f * legScale.y),
                spinePos.z + (sideDir.z * sideOffset));
            legTransform.localRotation = Quaternion.LookRotation(localForward, Vector3.up);
            legTransform.localScale = legScale;

            SetLegActive(legIndex, true);
        }

        private void UpdateArrow(float totalLength, float yFlatten)
        {
            if (arrowFilter == null || arrowRenderer == null)
            {
                return;
            }

            // Không hiện mũi tên ở khớp nối trong chuỗi dính nối đuôi; chỉ hiện trên đuôi tự do.
            // Với rắn ngắn 2 ô đang hiện số trên lưng, ẩn mũi tên để không đè lên số.
            if (_tailJoint != LinkedTailJoint.Free || (showValue && _value > 0 && _ownBodyLength < 1.15f * _cellSize))
            {
                SetArrowActive(false);
                return;
            }

            float sampleDist = Mathf.Max(0f, totalLength - (ArrowOffsetFromTailCells * _cellSize));
            GeckoSkinMath.SamplePolyline(
                _centerline,
                _centerArcLengths,
                sampleDist,
                out Vector3 pos,
                out Vector3 tangent,
                out float t01);

            float scaleFactor = SampleCenterScale(t01) * RevealPartScale(t01);
            if (scaleFactor <= MinVisibleScale)
            {
                SetArrowActive(false);
                return;
            }

            float tubeRadius = EvaluateRadius(t01) * _cellSize * scaleFactor;
            float topY = pos.y + (tubeRadius * yFlatten) + (ArrowSurfaceBiasCells * _cellSize * scaleFactor);

            Transform arrowTransform = arrowFilter.transform;
            arrowTransform.localPosition = new Vector3(pos.x, topY, pos.z);
            arrowTransform.localRotation = Quaternion.LookRotation(tangent, Vector3.up);
            arrowTransform.localScale = Vector3.one * (_cellSize * scaleFactor);

            SetArrowActive(true);
        }

        private void EnsureValueText()
        {
            if (valueText != null)
            {
                return;
            }

            GameObject go = new GameObject("ValueText");
            go.transform.SetParent(transform, false);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            TMP_FontAsset font = valueFont != null ? valueFont : TMP_Settings.defaultFontAsset;
            if (font != null)
            {
                tmp.font = font;
                Material sharedMat = GetOrCreateValueMaterial(font);
                if (sharedMat != null)
                {
                    tmp.fontSharedMaterial = sharedMat;
                }
            }

            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.sortingOrder = 5;
            tmp.rectTransform.sizeDelta = new Vector2(2f, 1f);
            go.SetActive(false);
            valueText = tmp;
        }

        private static Material GetOrCreateValueMaterial(TMP_FontAsset font)
        {
            if (font == null || font.material == null)
            {
                return null;
            }

            if (_sharedValueMaterial == null || _sharedValueMaterialFont != font)
            {
                _sharedValueMaterial = new Material(font.material);
                _sharedValueMaterial.name = "GeckoSkinValueTextMat";
                _sharedValueMaterial.EnableKeyword("OUTLINE_ON");
                if (_sharedValueMaterial.HasProperty(OutlineWidthId))
                {
                    _sharedValueMaterial.SetFloat(OutlineWidthId, 0.24f);
                }

                if (_sharedValueMaterial.HasProperty(OutlineColorId))
                {
                    _sharedValueMaterial.SetColor(OutlineColorId, new Color(0.08f, 0.09f, 0.14f, 1f));
                }

                if (_sharedValueMaterial.HasProperty(FaceDilateId))
                {
                    _sharedValueMaterial.SetFloat(FaceDilateId, 0.08f);
                }

                // Số luôn vẽ trên cùng, không bị xích / ổ khóa che (T-105).
                _sharedValueMaterial.SetFloat(GuiZTestModeId, (float)UnityEngine.Rendering.CompareFunction.Always);
                _sharedValueMaterialFont = font;
            }

            return _sharedValueMaterial;
        }

        private void UpdateValueText(float maxBodyLength, float yFlatten)
        {
            if (!showValue || _value <= 0 || _mysteryAmount >= MysteryHidesValue || maxBodyLength <= DuplicateEpsilon || _centerline.Count < 2)
            {
                SetValueActive(false);
                return;
            }

            float surfaceLength = GeckoSkinMath.SurfacePrefixLength(_centerline, _centerArcLengths, LegSurfaceDropCells * _cellSize);
            float usableLength = surfaceLength > DuplicateEpsilon
                ? Mathf.Min(surfaceLength, maxBodyLength)
                : maxBodyLength;
            if (usableLength <= 0.2f * _cellSize)
            {
                SetValueActive(false);
                return;
            }

            // Rắn ngắn 2 ô: đặt hơi lùi về phía đuôi (mũi tên đã ẩn) để tránh sát đầu.
            bool isShortBody = maxBodyLength < 1.15f * _cellSize;
            float targetT = isShortBody
                ? Mathf.Max(valuePositionT, 0.56f)
                : valuePositionT;
            float sampleDist = Mathf.Clamp01(targetT) * usableLength;

            GeckoSkinMath.SamplePolyline(
                _centerline,
                _centerArcLengths,
                sampleDist,
                out Vector3 pos,
                out _,
                out float t01);

            float scaleFactor = SampleCenterScale(t01) * RevealPartScale(t01);
            if (scaleFactor <= MinVisibleScale)
            {
                SetValueActive(false);
                return;
            }

            EnsureValueText();
            if (valueText == null)
            {
                return;
            }

            if (_displayedValue != _value)
            {
                _displayedValue = _value;
                valueText.SetText("{0:0}", _value);
            }

            float digitFactor = _value >= 100 ? 0.78f : (_value >= 10 ? 0.92f : 1f);
            float nestedFactor = isShortBody && _nestedColor.a > 0.01f ? 0.78f : 1f;
            valueText.fontSize = Mathf.Max(0.5f, valueFontScale * _cellSize * digitFactor * nestedFactor);

            float tubeRadius = EvaluateRadius(t01) * _cellSize * scaleFactor;
            float topY = pos.y + (tubeRadius * yFlatten) + (valueSurfaceLift * _cellSize * scaleFactor);

            Transform textTransform = valueText.transform;
            textTransform.localPosition = new Vector3(pos.x, topY, pos.z);
            textTransform.rotation = CameraFacingRotation;
            textTransform.localScale = Vector3.one * scaleFactor;

            SetValueActive(true);
        }

        private void SetValueActive(bool active)
        {
            if (valueText != null && valueText.gameObject.activeSelf != active)
            {
                valueText.gameObject.SetActive(active);
            }
        }

        private float RevealPartScale(float t01)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_reveal + t01 - 0.89f) * 9.1f));
        }

        private float SampleCenterScale(float t01)
        {
            int count = _centerScales.Count;
            if (count == 0)
            {
                return 1f;
            }

            if (count == 1)
            {
                return _centerScales[0];
            }

            float clamped = Mathf.Clamp01(t01);
            float fIdx = clamped * (count - 1);
            int i0 = Mathf.FloorToInt(fIdx);
            int i1 = Mathf.Min(count - 1, i0 + 1);
            return Mathf.Lerp(_centerScales[i0], _centerScales[i1], fIdx - i0);
        }

        private float ComputeScaleFactor(Transform jointTransform, int bindIndex)
        {
            if (jointTransform == null)
            {
                return 0f;
            }

            float baseScale = bindIndex >= 0 && bindIndex < _bindScales.Count ? _bindScales[bindIndex] : 1f;
            if (baseScale <= DuplicateEpsilon)
            {
                return _visualScale;
            }

            return Mathf.Max(0f, jointTransform.localScale.x / baseScale) * _visualScale;
        }

        private static float ReadSafeScale(Transform t)
        {
            if (t == null)
            {
                return 1f;
            }

            float sx = t.localScale.x;
            return sx > DuplicateEpsilon ? sx : 1f;
        }

        private void EnsureBodyMesh()
        {
            if (bodyFilter == null)
            {
                return;
            }

            if (_bodyMesh == null)
            {
                _bodyMesh = new Mesh();
                _bodyMesh.name = "GeckoSkinBody";
                _bodyMesh.MarkDynamic();
            }

            if (bodyFilter.sharedMesh != _bodyMesh)
            {
                bodyFilter.sharedMesh = _bodyMesh;
            }
        }

        private void EnsureArrowMesh()
        {
            if (arrowFilter == null)
            {
                return;
            }

            if (_arrowMesh == null)
            {
                _arrowMesh = BuildChevronArrowMesh();
            }

            if (arrowFilter.sharedMesh != _arrowMesh)
            {
                arrowFilter.sharedMesh = _arrowMesh;
            }
        }

        private void EnsureLegs()
        {
            if (_legsCreated || legTemplate == null)
            {
                return;
            }

            _legsCreated = true;
            if (legTemplate.transform.IsChildOf(transform))
            {
                legTemplate.gameObject.SetActive(false);
            }

            for (int i = 0; i < LegPoolCount; i++)
            {
                Renderer leg = Instantiate(legTemplate, transform);
                leg.gameObject.SetActive(false);
                _legs[i] = leg;
            }
        }

        private void ApplyColors()
        {
            ApplyBodyColor(_useMultiColor ? Color.white : _color, _useMultiColor);

            if (headModelRenderers != null)
            {
                for (int i = 0; i < headModelRenderers.Length; i++)
                {
                    ApplyColor(headModelRenderers[i], _color);
                }
            }

            if (legModelRenderers != null)
            {
                for (int i = 0; i < legModelRenderers.Length; i++)
                {
                    Color legCol = _useMultiColor && i >= 2 ? _tailColor : _color;
                    ApplyColor(legModelRenderers[i], legCol);
                }
            }

            if (_legsCreated)
            {
                for (int i = 0; i < LegPoolCount; i++)
                {
                    Color legCol = _useMultiColor && i >= 2 ? _tailColor : _color;
                    ApplyColor(_legs[i], legCol);
                }
            }

            Color arrowColor = new Color(
                _tailColor.r * ArrowDarkenFactor,
                _tailColor.g * ArrowDarkenFactor,
                _tailColor.b * ArrowDarkenFactor,
                _tailColor.a);
            ApplyColor(arrowRenderer, arrowColor);
        }

        private void ApplyBodyColor(Color color, bool useVertexColor)
        {
            if (bodyRenderer == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            bodyRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, color);
            _propertyBlock.SetFloat(UseVertexColorId, useVertexColor ? 1f : 0f);
            _propertyBlock.SetColor(ShadowTintId, useVertexColor ? Color.clear : ShadowTintFor(color));
            _propertyBlock.SetColor(HighlightTintId, useVertexColor ? Color.clear : HighlightTintFor(color));
            _propertyBlock.SetColor(NestedColorId, _nestedColor);
            _propertyBlock.SetColor(NestedColor2Id, _nestedColor2);
            _propertyBlock.SetFloat(RevealId, _reveal);
            _propertyBlock.SetFloat(MysteryAmountId, _mysteryAmount);
            _propertyBlock.SetFloat(MysteryCellSizeId, Mathf.Max(_cellSize, 0.0001f));
            SetColorStrength(_propertyBlock);
            bodyRenderer.SetPropertyBlock(_propertyBlock);
        }

        // Màu thuộc bảng (mặt trên) thì vùng tối dùng Viền tối, ánh bóng dùng Vạch sáng; màu khác (đóng băng, nhiều màu) giữ cách cũ.
        private static Color ShadowTintFor(Color color)
        {
            return ColorBlastPalette.TryGetTopTones(color, out ColorBlastPalette.Entry e) ? new Color(e.Edge.r, e.Edge.g, e.Edge.b, 1f) : Color.clear;
        }

        private static Color HighlightTintFor(Color color)
        {
            return ColorBlastPalette.TryGetTopTones(color, out ColorBlastPalette.Entry e) ? new Color(e.Highlight.r, e.Highlight.g, e.Highlight.b, 1f) : Color.clear;
        }

        private void ApplyColor(Renderer target, Color color)
        {
            if (target == null)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            target.GetPropertyBlock(_propertyBlock);
            bool isArrow = target == arrowRenderer;
            _propertyBlock.SetColor(BaseColorId, isArrow ? Color.Lerp(color, Color.white, _mysteryAmount) : color);
            _propertyBlock.SetFloat(MysteryAmountId, isArrow ? 0f : _mysteryAmount);
            _propertyBlock.SetColor(ShadowTintId, isArrow ? Color.clear : ShadowTintFor(color));
            _propertyBlock.SetColor(HighlightTintId, isArrow ? Color.clear : HighlightTintFor(color));
            _propertyBlock.SetFloat(MysteryCellSizeId, Mathf.Max(_cellSize, 0.0001f));
            SetColorStrength(_propertyBlock);
            target.SetPropertyBlock(_propertyBlock);
        }

        private static readonly int ColorSaturationId = Shader.PropertyToID("_ColorSaturation");
        private static readonly int SpotLightenId = Shader.PropertyToID("_SpotLighten");

        // Tông màu cũ (T-111 chốt, bỏ màu đậm HoleOut): giảm bão hòa 0,87, đốm sáng 0,2.
        private static void SetColorStrength(MaterialPropertyBlock block)
        {
            block.SetFloat(ColorSaturationId, 0.87f);
            block.SetFloat(SpotLightenId, 0.2f);
        }

        private void ClearVisuals()
        {
            if (_bodyMesh != null)
            {
                _bodyMesh.Clear();
            }

            SetEyesActive(false);
            HideAllLegs();
            HideLegModels();
            SetModelActive(headModel, false);
            SetArrowActive(false);
            SetValueActive(false);
        }

        private bool HasLegModels => legModels != null && legModels.Length >= 4;

        /// <summary>Bỏ đoạn đầu đường tâm dài <paramref name="cut"/> (đơn vị thế giới), chèn điểm nội suy tại chỗ cắt; trả về chiều dài mới.</summary>
        private float TrimCenterlineStart(float cut)
        {
            int count = _centerline.Count;
            if (cut <= DuplicateEpsilon || count < 2)
            {
                return count > 0 ? _centerArcLengths[count - 1] : 0f;
            }

            int i = 1;
            while (i < count - 1 && _centerArcLengths[i] <= cut)
            {
                i++;
            }

            float a0 = _centerArcLengths[i - 1];
            float a1 = _centerArcLengths[i];
            float f = a1 - a0 > DuplicateEpsilon ? Mathf.Clamp01((cut - a0) / (a1 - a0)) : 0f;
            Vector3 start = Vector3.Lerp(_centerline[i - 1], _centerline[i], f);

            _centerline.RemoveRange(0, i);
            _centerline.Insert(0, start);
            return GeckoSkinMath.ComputeArcLengths(_centerline, _centerArcLengths);
        }

        /// <summary>Bỏ đoạn cuối đường tâm dài <paramref name="cut"/> (đơn vị thế giới), chèn điểm nội suy tại chỗ cắt; trả về chiều dài mới.</summary>
        private float TrimCenterlineEnd(float cut)
        {
            int count = _centerline.Count;
            if (cut <= DuplicateEpsilon || count < 2)
            {
                return count > 0 ? _centerArcLengths[count - 1] : 0f;
            }

            float total = _centerArcLengths[count - 1];
            float keepLen = Mathf.Max(0f, total - cut);
            if (keepLen <= DuplicateEpsilon)
            {
                Vector3 first = _centerline[0];
                _centerline.Clear();
                _centerline.Add(first);
                _centerArcLengths.Clear();
                _centerArcLengths.Add(0f);
                return 0f;
            }

            int i = count - 2;
            while (i > 0 && _centerArcLengths[i] >= keepLen)
            {
                i--;
            }

            float a0 = _centerArcLengths[i];
            float a1 = _centerArcLengths[i + 1];
            float f = a1 - a0 > DuplicateEpsilon ? Mathf.Clamp01((keepLen - a0) / (a1 - a0)) : 0f;
            Vector3 end = Vector3.Lerp(_centerline[i], _centerline[i + 1], f);

            int removeStart = i + 1;
            _centerline.RemoveRange(removeStart, count - removeStart);
            if ((end - _centerline[_centerline.Count - 1]).sqrMagnitude > DuplicateEpsilonSqr)
            {
                _centerline.Add(end);
            }

            return GeckoSkinMath.ComputeArcLengths(_centerline, _centerArcLengths);
        }

        /// <summary>
        /// Khớp đuôi – đầu ("cắn đuôi"): chỉ phần đuôi đã qua ranh giới ô (nằm trong đầu con sau) mới hạ thấp và thu nhỏ dần,
        /// để mõm che kín – nhìn như đuôi chui hẳn vào miệng. Phần ngoài đầu giữ nguyên bề ngang.
        /// </summary>
        private void ApplyTailIntoMouth(float totalLength, float inHeadLen)
        {
            int count = _centerline.Count;
            float start = totalLength - inHeadLen;
            if (count < 2 || inHeadLen <= DuplicateEpsilon || start < 0f)
            {
                return;
            }

            float dipAmount = Mathf.Max(0f, tailInMouthDip) * _cellSize;
            float taperTarget = Mathf.Clamp(tailInMouthTaper, 0.2f, 1f);
            for (int i = 0; i < count; i++)
            {
                float arc = _centerArcLengths[i];
                if (arc <= start)
                {
                    continue;
                }

                float u = Mathf.Clamp01((arc - start) / inHeadLen);
                float smooth = u * u * (3f - (2f * u)) * _tailTargetWeight;
                Vector3 pt = _centerline[i];
                pt.y -= dipAmount * _centerScales[i] * smooth;
                _centerline[i] = pt;
                _centerRadii[i] *= Mathf.Lerp(1f, taperTarget, smooth);
            }
        }

        private float EvaluateTailToTailRadius()
        {
            if (radiusCurve != null && radiusCurve.length > 0)
            {
                return bodyRadius * radiusCurve.Evaluate(0.5f);
            }

            return bodyRadius;
        }

        private float EvaluateRadius(float t01)
        {
            if (radiusCurve != null && radiusCurve.length > 0)
            {
                return bodyRadius * radiusCurve.Evaluate(t01);
            }

            return GeckoSkinMath.RadiusProfile(t01, headRadius, bodyRadius, tailRadius);
        }

        /// <summary>Đặt đầu rig gốc tại đầu đường tâm, nhìn theo <paramref name="forward"/>, thu nhỏ theo khớp đầu (chui lỗ).</summary>
        private void UpdateHeadModel(Vector3 headPos, Vector3 forward, float scaleFactor)
        {
            if (headModel == null)
            {
                return;
            }

            scaleFactor *= RevealPartScale(0.05f);
            if (!_headVisible || scaleFactor <= MinVisibleScale)
            {
                SetModelActive(headModel, false);
                return;
            }

            forward.y = 0f;
            if (forward.sqrMagnitude < DuplicateEpsilonSqr)
            {
                forward = Vector3.back;
            }

            SetModelActive(headModel, true);
            UpdateBitePose();
            if (_mouthOpen)
            {
                ApplyMouthOpen();
            }
            if (_pendingIdleDesync && !_bitePoseApplied && headModel.gameObject.activeInHierarchy)
            {
                // Skin phụ (nối đuôi) bind lúc đầu còn ẩn nên animator chưa chạy: lệch nhịp idle khi đầu vừa hiện,
                // tránh các đầu trong chuỗi chớp mắt đồng loạt (nhìn như đang nhắm).
                DesyncHeadIdle();
            }
            float height = headPos.y + ((headModelLift - bodyHeight) * _cellSize);
            headModel.localPosition = new Vector3(headPos.x, height, headPos.z);

            Vector3 targetDir = forward.normalized;
            _targetHeadForward = targetDir;
            if (!_hasSmoothedHeadForward || !Application.isPlaying)
            {
                _smoothedHeadForward = targetDir;
                _hasSmoothedHeadForward = true;
            }
            else
            {
                float rotT = 1f - Mathf.Exp(-HeadRotateRate * Time.deltaTime);
                _smoothedHeadForward = SlerpPlanarDirection(_smoothedHeadForward, targetDir, rotT);
            }

            headModel.localRotation = HeadRotation(_smoothedHeadForward);
            headModel.localScale = Vector3.one * (_cellSize * headModelScale * scaleFactor * _headBounceScale);
            if (_hasPendingHeadSync)
            {
                ApplyPendingHeadSync();
            }
        }

        /// <summary>Hướng đầu theo <paramref name="forward"/>; bật <see cref="HeadLiesFlat"/> thì cúi mũi theo trục ngang của đầu.</summary>
        private Quaternion HeadRotation(Vector3 forward)
        {
            Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
            return HeadLiesFlat ? look * Quaternion.Euler(FlatHeadPitch, 0f, 0f) : look;
        }

        private void TickSmoothHeadRotation()
        {
            if (headModel == null || !headModel.gameObject.activeSelf || !_hasSmoothedHeadForward || !Application.isPlaying)
            {
                return;
            }

            if (Vector3.Dot(_smoothedHeadForward, _targetHeadForward) >= 0.99995f)
            {
                return;
            }

            float rotT = 1f - Mathf.Exp(-HeadRotateRate * Time.deltaTime);
            _smoothedHeadForward = SlerpPlanarDirection(_smoothedHeadForward, _targetHeadForward, rotT);
            headModel.localRotation = HeadRotation(_smoothedHeadForward);
        }

        private static Vector3 SlerpPlanarDirection(Vector3 current, Vector3 target, float t)
        {
            current.y = 0f;
            target.y = 0f;
            if (current.sqrMagnitude < DuplicateEpsilonSqr)
            {
                return target.sqrMagnitude >= DuplicateEpsilonSqr ? target.normalized : Vector3.forward;
            }

            if (target.sqrMagnitude < DuplicateEpsilonSqr)
            {
                return current.normalized;
            }

            current.Normalize();
            target.Normalize();
            float angle = Vector3.SignedAngle(current, target, Vector3.up);
            return Quaternion.AngleAxis(angle * Mathf.Clamp01(t), Vector3.up) * current;
        }

        /// <summary>
        /// Đặt 4 chân rig gốc dọc thân như bản gốc (snakeLegPositionsT): cặp trước nhìn về phía đầu, cặp sau nhìn về phía đuôi;
        /// model chân gốc là chân trái (lệch -X khi nhìn +Z) nên chân phía còn lại lật trục X.
        /// </summary>
        private void UpdateLegModels(float maxBodyLength)
        {
            if (_cleanJoints.Count == 1 && maxBodyLength < (0.45f * _cellSize))
            {
                HideLegModels();
                return;
            }

            int pairCount = legPositionsT != null ? Mathf.Min(2, legPositionsT.Length) : 0;

            // Đuôi còn chìm trong lỗ (vừa chui ra khỏi lỗ khay): đặt chân theo phần thân đã lên mặt để thấy đủ 4 chân,
            // đồng thời không vượt quá chiều dài thân riêng của đoạn để chân không thò sang đầu đoạn kế tiếp.
            float surfaceLength = GeckoSkinMath.SurfacePrefixLength(_centerline, _centerArcLengths, LegSurfaceDropCells * _cellSize);
            float legLength = surfaceLength > DuplicateEpsilon
                ? Mathf.Min(surfaceLength, maxBodyLength)
                : maxBodyLength;
            if (legLength <= DuplicateEpsilon)
            {
                HideLegModels();
                return;
            }

            for (int pair = 0; pair < 2; pair++)
            {
                if (pair >= pairCount)
                {
                    SetModelActive(legModels[pair * 2], false);
                    SetModelActive(legModels[(pair * 2) + 1], false);
                    continue;
                }

                GeckoSkinMath.SamplePolyline(
                    _centerline,
                    _centerArcLengths,
                    Mathf.Clamp01(legPositionsT[pair]) * legLength,
                    out Vector3 pos,
                    out Vector3 tangent,
                    out float t01);

                float scaleFactor = SampleCenterScale(t01) * RevealPartScale(t01);
                Vector3 bodyForward = -tangent;
                bodyForward.y = 0f;
                if (scaleFactor <= MinVisibleScale || bodyForward.sqrMagnitude < DuplicateEpsilonSqr)
                {
                    SetModelActive(legModels[pair * 2], false);
                    SetModelActive(legModels[(pair * 2) + 1], false);
                    continue;
                }

                bodyForward.Normalize();
                Vector3 facing = pair == 0 ? bodyForward : -bodyForward;
                Vector3 bodyLeft = -Vector3.Cross(Vector3.up, bodyForward);
                Vector3 modelLeft = -Vector3.Cross(Vector3.up, facing);
                Quaternion baseRotation = Quaternion.LookRotation(facing, Vector3.up);
                Vector3 facingRight = Vector3.Cross(Vector3.up, facing);
                float scale = _cellSize * legModelScale * scaleFactor * (_frozenPose ? 0.84f : 1f);
                float side = legSideOffset * _cellSize * scaleFactor * (_frozenPose ? 0.74f : 1f);

                for (int k = 0; k < 2; k++)
                {
                    Transform leg = legModels[(pair * 2) + k];
                    if (leg == null)
                    {
                        continue;
                    }

                    Vector3 sideDir = k == 0 ? bodyLeft : -bodyLeft;
                    bool mirror = Vector3.Dot(modelLeft, sideDir) < 0f;

                    // Nghiêng chi (trục -Y của model) về phía ngoài thân: xoay quanh trục nhìn (+Z) theo dấu của phía đặt chân.
                    float roll = Vector3.Dot(sideDir, facingRight) >= 0f ? legSplayDeg : -legSplayDeg;

                    SetModelActive(leg, true);
                    float height = pos.y + ((legModelLift - bodyHeight) * _cellSize);
                    leg.localPosition = new Vector3(pos.x + (sideDir.x * side), height, pos.z + (sideDir.z * side));
                    leg.localRotation = baseRotation * Quaternion.Euler(0f, 0f, roll);
                    leg.localScale = new Vector3(mirror ? -scale : scale, scale, scale);
                }

                if (_useMultiColor && _centerColors.Count > 0 && legModelRenderers != null)
                {
                    Color pairColor = SampleCenterColor(t01);
                    int r0 = pair * 2;
                    if (r0 < legModelRenderers.Length)
                    {
                        ApplyColor(legModelRenderers[r0], pairColor);
                    }

                    if (r0 + 1 < legModelRenderers.Length)
                    {
                        ApplyColor(legModelRenderers[r0 + 1], pairColor);
                    }
                }
            }

            if (_pendingLegPhaseSync)
            {
                ApplyLegStridePhase();
            }
        }

        private void ApplyLegStridePhase()
        {
            if (!showLegs || legAnimators == null || legAnimators.Length == 0)
            {
                _pendingLegPhaseSync = false;
                return;
            }

            bool appliedAny = false;
            for (int i = 0; i < legAnimators.Length; i++)
            {
                Animator animator = legAnimators[i];
                if (animator != null && animator.isActiveAndEnabled && animator.isInitialized)
                {
                    float phaseOffset = i == 0 || i == 3 ? 0.5f : 0f;
                    animator.SetFloat(StridePhaseId, Mathf.Repeat(_stridePhase + phaseOffset, 1f));
                    animator.Update(0f);
                    appliedAny = true;
                }
            }

            if (appliedAny)
            {
                _pendingLegPhaseSync = false;
            }
        }

        private void ApplyPendingHeadSync()
        {
            if (!_hasPendingHeadSync
                || headAnimator == null
                || !headAnimator.isActiveAndEnabled
                || headAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            headAnimator.speed = _pendingHeadSpeed;
            headAnimator.Play(_pendingHeadStateHash, 0, _pendingHeadNormalizedTime);
            headAnimator.Update(0f);
            _hasPendingHeadSync = false;
        }

        /// <summary>Hai cặp chân chéo dùng chung một chu kỳ và lệch nhau nửa nhịp.</summary>
        private void UpdateLegAnimation()
        {
            if (legAnimators == null || legAnimators.Length == 0 || _head == null)
            {
                return;
            }

            Vector3 headWorld = _head.position;
            float speedCells = 0f;
            float dt = Time.deltaTime;
            if (_hasPrevHead && dt > 0f && _cellSize > DuplicateEpsilon)
            {
                Vector3 delta = headWorld - _prevHeadWorld;
                delta.y = 0f;
                speedCells = delta.magnitude / dt / _cellSize;
            }

            _prevHeadWorld = headWorld;
            _hasPrevHead = true;

            if (_legCycleDuration <= DuplicateEpsilon)
            {
                foreach (Animator animator in legAnimators)
                {
                    if (animator != null && animator.isActiveAndEnabled && animator.isInitialized)
                    {
                        _legCycleDuration = animator.GetCurrentAnimatorStateInfo(0).length;
                        break;
                    }
                }
            }

            if (_legCycleDuration <= DuplicateEpsilon)
            {
                return;
            }

            float animSpeed = Mathf.Clamp(speedCells * legAnimationSpeed, 0f, 4f);
            _stridePhase = Mathf.Repeat(_stridePhase + (dt * animSpeed / _legCycleDuration), 1f);
            for (int i = 0; i < legAnimators.Length; i++)
            {
                Animator animator = legAnimators[i];
                if (animator != null && animator.isActiveAndEnabled && animator.isInitialized)
                {
                    // Thứ tự chân: trước trái, trước phải, sau trái, sau phải.
                    float phaseOffset = i == 0 || i == 3 ? 0.5f : 0f;
                    animator.SetFloat(StridePhaseId, Mathf.Repeat(_stridePhase + phaseOffset, 1f));
                }
            }
        }

        private void HideLegModels()
        {
            if (legModels == null)
            {
                return;
            }

            for (int i = 0; i < legModels.Length; i++)
            {
                SetModelActive(legModels[i], false);
            }
        }

        private static void SetModelActive(Transform model, bool active)
        {
            if (model != null && model.gameObject.activeSelf != active)
            {
                model.gameObject.SetActive(active);
            }
        }

        private void SetEyesActive(bool active)
        {
            if (eyesRoot != null && eyesRoot.gameObject != gameObject && eyesRoot.gameObject.activeSelf != active)
            {
                eyesRoot.gameObject.SetActive(active);
            }
        }

        private void HideAllLegs()
        {
            if (!_legsCreated)
            {
                return;
            }

            for (int i = 0; i < LegPoolCount; i++)
            {
                SetLegActive(i, false);
            }
        }

        private void SetLegActive(int index, bool active)
        {
            Renderer leg = _legs[index];
            if (leg != null && leg.gameObject.activeSelf != active)
            {
                leg.gameObject.SetActive(active);
            }
        }

        private void SetArrowActive(bool active)
        {
            if (arrowRenderer == null)
            {
                return;
            }

            if (arrowRenderer.gameObject != gameObject)
            {
                if (arrowRenderer.gameObject.activeSelf != active)
                {
                    arrowRenderer.gameObject.SetActive(active);
                }
            }
            else if (arrowRenderer.enabled != active)
            {
                arrowRenderer.enabled = active;
            }
        }

        private void EnsureMeshBufferCapacity(int vertCount, int triCount, bool includeColors = false)
        {
            if (_vertices.Capacity < vertCount)
            {
                _vertices.Capacity = vertCount;
                _normals.Capacity = vertCount;
                _uvs.Capacity = vertCount;
            }

            if (includeColors && _vertexColors.Capacity < vertCount)
            {
                _vertexColors.Capacity = vertCount;
            }

            if (_triangles.Capacity < triCount)
            {
                _triangles.Capacity = triCount;
            }
        }

        private Color SampleCenterColor(float t01)
        {
            int count = _centerColors.Count;
            if (count == 0)
            {
                return _color;
            }

            int idx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(t01) * (count - 1)), 0, count - 1);
            return _centerColors[idx];
        }

        private static bool Color32Equal(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        private static bool ColorsApproxEqual(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) <= 0.002f
                && Mathf.Abs(a.g - b.g) <= 0.002f
                && Mathf.Abs(a.b - b.b) <= 0.002f
                && Mathf.Abs(a.a - b.a) <= 0.002f;
        }

        private static Mesh BuildChevronArrowMesh()
        {
            // Dựng mesh mũi tên "^" phẳng trên mặt XZ, tâm ở gốc, mũi chỉ +Z, 2 nét dài 0,22, dày 0,09, góc 90°, bo tròn đầu nét và đỉnh.
            float hw = ArrowStrokeWidth * 0.5f;
            float invSqrt2 = 1f / Mathf.Sqrt(2f);
            float armProj = ArrowStrokeLength * invSqrt2;
            float apexZ = armProj * 0.5f;

            Vector3 apex = new Vector3(0f, 0f, apexZ);
            Vector3 leftDir = new Vector3(-invSqrt2, 0f, -invSqrt2);
            Vector3 rightDir = new Vector3(invSqrt2, 0f, -invSqrt2);
            Vector3 leftOutNormal = new Vector3(-invSqrt2, 0f, invSqrt2);
            Vector3 rightOutNormal = new Vector3(invSqrt2, 0f, invSqrt2);

            Vector3 leftEnd = apex + (leftDir * ArrowStrokeLength);
            Vector3 rightEnd = apex + (rightDir * ArrowStrokeLength);

            // Giao điểm mép trong hai nét.
            Vector3 innerApex = new Vector3(0f, 0f, apexZ - (hw * Mathf.Sqrt(2f)));
            Vector3 apexOuterLeft = apex + (leftOutNormal * hw);
            Vector3 apexOuterRight = apex + (rightOutNormal * hw);

            Vector3 leftEndOuter = leftEnd + (leftOutNormal * hw);
            Vector3 leftEndInner = leftEnd - (leftOutNormal * hw);
            Vector3 rightEndOuter = rightEnd + (rightOutNormal * hw);
            Vector3 rightEndInner = rightEnd - (rightOutNormal * hw);

            List<Vector3> verts = new List<Vector3>(64);
            List<Vector3> norms = new List<Vector3>(64);
            List<Vector2> uvs = new List<Vector2>(64);
            List<int> tris = new List<int>(128);

            // Nét trái (hình thang nối từ đỉnh trong ra đầu nét trái).
            AddUpQuad(verts, norms, uvs, tris, innerApex, apexOuterLeft, leftEndOuter, leftEndInner);

            // Nét phải (hình thang nối từ đỉnh trong ra đầu nét phải).
            AddUpQuad(verts, norms, uvs, tris, innerApex, rightEndInner, rightEndOuter, apexOuterRight);

            // Bo tròn đỉnh mũi tên (cung 90° từ phải sang trái quanh apex, nối xuống innerApex).
            const int apexSteps = 4;
            AddUpTriangle(verts, norms, uvs, tris, innerApex, apexOuterRight, apex);
            AddUpTriangle(verts, norms, uvs, tris, innerApex, apex, apexOuterLeft);
            AddUpFan(verts, norms, uvs, tris, apex, hw, Mathf.PI * 0.25f, Mathf.PI * 0.75f, apexSteps);

            // Bo tròn đầu nét trái (nửa đường tròn 180° hướng theo leftDir).
            const int capSteps = 5;
            AddUpFan(verts, norms, uvs, tris, leftEnd, hw, Mathf.PI * 0.75f, Mathf.PI * 1.75f, capSteps);

            // Bo tròn đầu nét phải (nửa đường tròn 180° hướng theo rightDir).
            AddUpFan(verts, norms, uvs, tris, rightEnd, hw, -Mathf.PI * 0.75f, Mathf.PI * 0.25f, capSteps);

            Mesh mesh = new Mesh();
            mesh.name = "GeckoSkinArrow";
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0, true);
            return mesh;
        }

        private static void AddUpQuad(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 a,
            Vector3 b,
            Vector3 c,
            Vector3 d)
        {
            AddUpTriangle(verts, norms, uvs, tris, a, b, c);
            AddUpTriangle(verts, norms, uvs, tris, a, c, d);
        }

        private static void AddUpFan(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            float radius,
            float startAngle,
            float endAngle,
            int steps)
        {
            Vector3 prev = center + new Vector3(Mathf.Cos(startAngle) * radius, 0f, Mathf.Sin(startAngle) * radius);
            for (int i = 1; i <= steps; i++)
            {
                float angle = Mathf.Lerp(startAngle, endAngle, (float)i / steps);
                Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                AddUpTriangle(verts, norms, uvs, tris, center, prev, next);
                prev = next;
            }
        }

        private static void AddUpTriangle(
            List<Vector3> verts,
            List<Vector3> norms,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 a,
            Vector3 b,
            Vector3 c)
        {
            // Đảm bảo mặt tam giác luôn hướng lên +Y (chiều camera nhìn xuống).
            if (Vector3.Cross(b - a, c - a).y < 0f)
            {
                Vector3 tmp = b;
                b = c;
                c = tmp;
            }

            int start = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);

            norms.Add(Vector3.up);
            norms.Add(Vector3.up);
            norms.Add(Vector3.up);

            uvs.Add(new Vector2(a.x + 0.5f, a.z + 0.5f));
            uvs.Add(new Vector2(b.x + 0.5f, b.z + 0.5f));
            uvs.Add(new Vector2(c.x + 0.5f, c.z + 0.5f));

            tris.Add(start);
            tris.Add(start + 1);
            tris.Add(start + 2);
        }

        private static void DestroyMesh(ref Mesh mesh, MeshFilter filter)
        {
            if (mesh == null)
            {
                return;
            }

            if (filter != null && filter.sharedMesh == mesh)
            {
                filter.sharedMesh = null;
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

        /// <summary>
        /// Mọi con nạp cùng lúc nên animator đầu bắt đầu cùng nhịp → chớp mắt đồng loạt.
        /// Cho mỗi con bắt đầu ở điểm ngẫu nhiên trong clip idle đầu và tốc độ hơi khác nhau.
        /// </summary>
        /// <summary>
        /// Đầu đang cắn đuôi: dừng animator đầu và đặt cố định khung đầu clip idle (mí khép, ngậm miệng, không thè lưỡi / đảo mắt).
        /// Hết cắn (thành đầu mút chuỗi): bật lại animator và lệch nhịp idle.
        /// </summary>
        private void UpdateBitePose()
        {
            if (_biteTarget != null)
            {
                if (!_bitePoseApplied && headAnimator != null && headAnimator.runtimeAnimatorController != null)
                {
                    AnimationClip[] clips = headAnimator.runtimeAnimatorController.animationClips;
                    if (clips.Length > 0)
                    {
                        headAnimator.enabled = false;
                        clips[0].SampleAnimation(headAnimator.gameObject, 0f);
                        _bitePoseApplied = true;
                    }
                }
            }
            else
            {
                ReleaseBitePose();
            }
        }

        private void ReleaseBitePose()
        {
            if (!_bitePoseApplied)
            {
                return;
            }

            _bitePoseApplied = false;
            if (headAnimator != null)
            {
                headAnimator.enabled = true;
            }

            _pendingIdleDesync = true;
        }

        private void DesyncHeadIdle()
        {
            if (headAnimator == null || headAnimator.runtimeAnimatorController == null)
            {
                return;
            }

            if (!headAnimator.isActiveAndEnabled)
            {
                _pendingIdleDesync = true;
                return;
            }

            _pendingIdleDesync = false;

            float min = Mathf.Min(headIdleSpeedRange.x, headIdleSpeedRange.y);
            float max = Mathf.Max(headIdleSpeedRange.x, headIdleSpeedRange.y);
            headAnimator.speed = UnityEngine.Random.Range(min, max);
            // Gọi ngay sau khi bật object thì animator có thể chưa có state hiện tại: dùng state mặc định Idle1.
            int state = headAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            if (state == 0)
            {
                state = HeadIdleStateId;
            }

            headAnimator.Play(state, 0, UnityEngine.Random.value);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _dirty = true;

            if (headAnimator == null && headModel != null)
            {
                headAnimator = headModel.GetComponentInChildren<Animator>(true);
            }

            if (ringSegments < 3)
            {
                ringSegments = 3;
            }

            if (flatten < 0.1f)
            {
                flatten = 0.1f;
            }

            if (uvTiling < 0.01f)
            {
                uvTiling = 0.01f;
            }

            if (bodyFilter == null)
            {
                MeshFilter ownFilter = GetComponent<MeshFilter>();
                if (ownFilter != null && ownFilter != arrowFilter)
                {
                    bodyFilter = ownFilter;
                }
            }

            if (bodyRenderer == null)
            {
                MeshRenderer ownRenderer = GetComponent<MeshRenderer>();
                if (ownRenderer != null && ownRenderer != arrowRenderer)
                {
                    bodyRenderer = ownRenderer;
                }
            }
        }
#endif
    }
}
