using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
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
        private const float LiftHeight = 0.1f;
        private const float LiftDuration = 0.06f;
        private const float SpawnDuration = 0.3f;
        private const float PunchPeakScale = 1.18f;
        private const float PunchGrowDuration = 0.08f;
        private const float PunchReturnDuration = 0.18f;

        private const float HeadScaleRatio = 0.86f;
        private const float BodyScaleRatio = 0.78f;
        private const float TailScaleRatio = 0.62f;

        /// <summary>Tốc độ đuổi cơ bản của thân về vị trí đích khi bước không do kéo (ô / giây).</summary>
        private const float FollowBaseSpeed = 9f;

        /// <summary>Tốc độ đuổi cộng thêm theo độ lệch (ô / giây cho mỗi ô lệch).</summary>
        private const float FollowGain = 16f;

        /// <summary>Độ trễ bám ngón tay của đầu khi kéo (giây, SmoothDamp) – nhỏ = dính tay, lớn = mềm.</summary>
        private const float DragSmoothTime = 0.03f;

        /// <summary>Tốc độ tối đa của đầu khi kéo (ô / giây) – nhỉnh hơn tốc độ bước của DragController để đầu bám kịp mà không vọt.</summary>
        private const float DragMaxSpeedCells = DragController.StepsPerSecond + 3f;

        /// <summary>Độ trễ các đốt thân đuổi theo vị trí đích khi kéo (giây) – tạo độ mềm như sợi dây khi kéo nhanh.</summary>
        private const float JointSmoothTime = 0.04f;

        /// <summary>Đoạn kéo dài sau ô cuối (ô) để khi đầu lùi về phía cổ, đuôi có chỗ trượt ra.</summary>
        private const float TrailSpare = 2f;

        /// <summary>Thời gian nắn thân về tâm ô khi thả tay (giây).</summary>
        private const float SettleDuration = 0.14f;

        private const float ExitCrawlSpeed = 11f;
        private const float ExitLipApproach = 0.36f;
        private const float ExitDepthTravel = 0.4f;
        private const float ExitDipDepth = 0.95f;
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
        private readonly List<Vector3> _trail = new List<Vector3>();
        private readonly List<Vector3> _settleFrom = new List<Vector3>();
        private readonly List<Vector3> _jointVelocities = new List<Vector3>();
        private readonly List<Color> _displayColors = new List<Color>(16);
        private MaterialPropertyBlock _propertyBlock;

        private Gecko _gecko;
        private Color[] _palette;
        private BoardView _board;
        private int _activeSegmentCount;
        private bool _isLifted;

        // Trạng thái trượt theo đường (bước không do kéo).
        private int _jointCount;
        private int _headIndex;
        private float _offset;

        // Trạng thái kéo theo vết.
        private bool _dragging;
        private GeckoEnd _dragEnd;
        private Vector3 _dragHead;
        private Vector3 _dragTarget;
        private Vector3 _dragVelocity;

        // Trạng thái nắn về lưới sau khi thả tay.
        private bool _settling;
        private float _settleTime;

        // Trạng thái chui lỗ.
        private bool _exiting;
        private GeckoEnd _exitEnd;
        private int _exitHoleIndex;
        private float _exitFrom;
        private float _exitTo;
        private float _exitProgress;
        private readonly List<Vector3> _exitVisualStart = new List<Vector3>();

        private Tween _exitTween;
        private Tween _shakeTween;
        private Tween _liftTween;
        private Tween _spawnTween;
        private bool _isFrozen;
        private Color? _nestedColor;
        private Color? _pendingNestedColor;
        private bool _hasNestedReveal;
        private GeckoView _nestedUnderlay;
        private bool _nestedUnderlayVisible;
        private Tween _colorTween;
        private Sequence _punchSequence;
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
            || _dragging
            || _settling
            || Mathf.Abs(_offset) > SettleEpsilon
            || IsTweenActive(_shakeTween)
            || IsTweenActive(_liftTween)
            || IsTweenActive(_spawnTween);

        /// <summary>Đúng nếu tắc kè đang chạy hoạt ảnh chui vào lỗ.</summary>
        public bool IsExiting => _exiting;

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
            _isLifted = false;
            _exiting = false;
            _dragging = false;
            _settling = false;
            _hasColorOverride = false;
            _isFrozen = false;
            skin?.SetFrozenPose(false);
            skin?.SetEyesClosed(false, 0f);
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
            _settling = false;
            _jointCount = count;
            ResetPathToCells();
            ApplyPathJoints();

            if (useSkin)
            {
                skin.Bind(head, _segmentTransforms, cellSize);
                skin.SetActiveCount(count);
                skin.SetVisible(true);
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
        /// Bật view phụ hiển thị lớp trong đứng yên tại đúng các ô trước khi chui lỗ, đầy đủ đầu / mắt / chân / mũi tên
        /// và dải lưng màu lớp kế tiếp nếu còn.
        /// </summary>
        internal void ShowAsNestedUnderlay(Gecko gecko, Color[] palette, BoardView board, Color? nextStripeColor, bool frozen)
        {
            KillAllTweens();

            _gecko = gecko;
            _palette = palette;
            _board = board;
            _isLifted = false;
            _exiting = false;
            _dragging = false;
            _settling = false;
            _hasColorOverride = false;
            _isFrozen = frozen;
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
            skin?.SetFrozenPose(frozen);
            skin?.SetEyesClosed(false, 0f);
            SetNestedColor(nextStripeColor);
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
            _settling = false;
            _offset = 0f;

            Transform endJoint = GetPartTransform(end == GeckoEnd.Head ? 0 : _jointCount - 1);
            _dragHead = endJoint != null ? endJoint.localPosition : CellToLocal(_gecko.EndCell(end));
            _dragTarget = _dragHead;
            _dragVelocity = Vector3.zero;

            _jointVelocities.Clear();
            for (int i = 0; i < _jointCount; i++)
            {
                _jointVelocities.Add(Vector3.zero);
            }

            _dragging = true;
        }

        /// <summary>
        /// Cập nhật vị trí ngón tay khi đang kéo. Đầu được kéo nhắm tới ngón tay nhưng bị kẹp quanh tâm ô đầu hiện tại của model:
        /// mỗi hướng tối đa <paramref name="limitN"/> / <paramref name="limitE"/> / <paramref name="limitS"/> / <paramref name="limitW"/> ô
        /// (nửa ô khi ô kế bên đi được, ít hơn khi bị chặn) – không xuyên tường / tắc kè khác.
        /// </summary>
        public void UpdateDrag(Vector3 fingerWorld, float limitN, float limitE, float limitS, float limitW)
        {
            if (!_dragging || _board == null || _gecko == null || _gecko.Cells.Count == 0)
            {
                return;
            }

            float cellSize = _board.CellSize;
            Vector3 center = CellToLocal(_gecko.EndCell(_dragEnd));
            Vector3 finger = transform.parent != null ? transform.parent.InverseTransformPoint(fingerWorld) : fingerWorld;

            float dx = Mathf.Clamp((finger.x - center.x) / cellSize, -limitW, limitE);
            float dz = Mathf.Clamp((finger.z - center.z) / cellSize, -limitS, limitN);
            _dragTarget = new Vector3(center.x + (dx * cellSize), center.y, center.z + (dz * cellSize));
        }

        /// <summary>Thả tay: nắn các khớp từ vị trí đang kéo về tâm ô của model.</summary>
        public void EndDrag()
        {
            if (!_dragging)
            {
                return;
            }

            _dragging = false;
            if (_exiting || _gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                return;
            }

            if (_gecko.Cells.Count != _jointCount)
            {
                Refresh();
                return;
            }

            CaptureJointPositions(_settleFrom);
            ResetPathToCells();
            _settleTime = 0f;
            _settling = true;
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

            if (_dragging)
            {
                // Đang kéo: đường thân dựng lại từ ô model mỗi frame (cả đi tới lẫn đi lùi) nên không cần làm gì thêm.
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

                if (_headIndex > 0)
                {
                    _path.RemoveRange(0, _headIndex);
                    _headIndex = 0;
                }

                _path.Insert(0, CellToLocal(cells[0]));
                _offset += 1f;
            }
            else
            {
                int oldTailIndex = _headIndex + count - 1;
                if (count >= 2 && !SamePoint(PathAt(oldTailIndex), CellToLocal(cells[count - 2])))
                {
                    Refresh();
                    return;
                }

                int keep = oldTailIndex + 1;
                if (_path.Count > keep)
                {
                    _path.RemoveRange(keep, _path.Count - keep);
                }

                _path.Add(CellToLocal(cells[count - 1]));
                _headIndex += 1;
                _offset -= 1f;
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
            KillTween(ref _spawnTween);
            ReleaseNestedUnderlay();
            _hasNestedReveal = false;
            _pendingNestedColor = null;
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

            // Đường đi = vị trí thật hiện tại của các khớp (đầu → đuôi), lỗ nối vào phía chui.
            CaptureJointPositions(_settleFrom);
            _exitVisualStart.Clear();
            _exitVisualStart.AddRange(_settleFrom);
            _path.Clear();
            _path.AddRange(_settleFrom);
            _dragging = false;
            _settling = false;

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
            _exitEnd = info.End;
            if (exitCount == _jointCount)
            {
                _exitTo += Mathf.Sign(_exitTo) * ExitDepthTravel;
            }

            _exitProgress = 0f;
            _pendingExitInfo = info;
            _pendingExitCallback = onComplete;

            StartExitTween();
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

        /// <summary>Nhấc tắc kè lên 0,1 đơn vị theo trục Y khi đang giữ tay, hoặc hạ về 0 khi thả.</summary>
        public void Lift(bool lifted)
        {
            _isLifted = lifted;
            float targetY = _isLifted ? LiftHeight : 0f;

            KillTween(ref _shakeTween);
            KillTween(ref _liftTween);

            if (!gameObject.activeInHierarchy)
            {
                transform.localPosition = new Vector3(0f, targetY, 0f);
                return;
            }

            Tween lift = transform
                .DOLocalMoveY(targetY, LiftDuration)
                .SetEase(Ease.OutQuad)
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
            skin?.SetFrozenPose(frozen);
            SetNestedColor(_nestedColor);
            ApplyCurrentColors();
        }

        /// <summary>Nhắm hoặc mở mắt tắc kè (tắc kè bị khóa nhắm mắt, mở khóa thì mở lại).</summary>
        public void SetEyesClosed(bool closed, float duration = 0f)
        {
            skin?.SetEyesClosed(closed, duration);
        }

        /// <summary>Đổi hoặc ẩn màu dải lưng.</summary>
        public void SetNestedColor(Color? color)
        {
            _nestedColor = color;
            if (skin != null)
            {
                skin.SetNestedColor(color.HasValue ? TintFrozen(color.Value) : (Color?)null);
            }
        }

        /// <summary>
        /// Hiện ngay lớp trong bên dưới khi con ngoài bắt đầu chui lỗ (đứng yên tại các ô trước khi chui,
        /// có sẵn đầu / mắt / chân / mũi tên và dải lưng màu <paramref name="next"/> nếu còn lớp nữa);
        /// con ngoài trượt đè lên trên rồi bàn giao cho view chính khi chui xong.
        /// </summary>
        public void RevealNested(Color? next)
        {
            if (!_exiting)
            {
                SetNestedColor(next);
                Refresh();
                return;
            }

            _hasNestedReveal = true;
            _pendingNestedColor = next;
            _nestedUnderlayVisible = false;

            AlignExitPathForNested();
            SetupNestedUnderlay(next);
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
            if (_gecko == null || _board == null || _jointCount <= 0 || !gameObject.activeInHierarchy)
            {
                return;
            }

            KillSequence(ref _punchSequence);
            _punchScale = 1f;

            Sequence seq = DOTween.Sequence();
            seq.Append(DOTween.To(() => _punchScale, v => _punchScale = v, PunchPeakScale, PunchGrowDuration).SetEase(Ease.OutQuad));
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
            _pendingRespawnAfterExit = false;
            _hasNestedReveal = false;
            _pendingNestedColor = null;
            _nestedUnderlayVisible = false;
            _exitFrom = 0f;
            _spawnScale = 1f;
            _punchScale = 1f;
            ReleaseNestedUnderlay();
            if (skin != null)
            {
                skin.SetJointHeightReference(null);
                skin.SetReveal(1f);
            }
            KillTween(ref _exitTween);
            KillTween(ref _shakeTween);
            KillTween(ref _liftTween);
            KillTween(ref _spawnTween);
            KillTween(ref _colorTween);
            KillSequence(ref _punchSequence);
        }

        private void LateUpdate()
        {
            if (_jointCount <= 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_exiting)
            {
                if (skin != null)
                {
                    skin.SetJointHeightReference(transform.TransformPoint(_path[_exitHoleIndex]).y);
                }

                _offset = Mathf.Lerp(_exitFrom, _exitTo, _exitProgress);
                if (_hasNestedReveal && !_nestedUnderlayVisible && _nestedUnderlay != null && IsReadyToShowNestedUnderlay())
                {
                    _nestedUnderlayVisible = true;
                    _nestedUnderlay.gameObject.SetActive(true);
                }

                ApplyPathJoints();
            }
            else if (_dragging)
            {
                UpdateDragFollow(dt);
            }
            else if (_settling)
            {
                UpdateSettle(dt);
            }
            else if (_path.Count > 0)
            {
                _offset = GeckoPathMath.Follow(_offset, 0f, dt, FollowBaseSpeed, FollowGain);
                ApplyPathJoints();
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

        /// <summary>
        /// Đầu bám ngón tay; thân nằm trên đường nối <b>vị trí đầu theo tay → các ô thật của model</b> (bỏ ô đầu nếu đầu đã lùi
        /// về phía cổ), nên hình luôn khớp model dù đi tới, đi lùi hay đổi hướng nhanh. Các đốt đuổi mượt tới vị trí đó
        /// (<c>JointSmoothTime</c>) để thân uốn mềm như sợi dây khi kéo nhanh.
        /// </summary>
        private void UpdateDragFollow(float dt)
        {
            if (_board == null || _gecko == null || _gecko.Cells.Count != _jointCount)
            {
                return;
            }

            float cellSize = _board.CellSize;
            _dragHead = Vector3.SmoothDamp(_dragHead, _dragTarget, ref _dragVelocity, DragSmoothTime, DragMaxSpeedCells * cellSize, dt);

            BuildDragPolyline(cellSize);

            for (int k = 0; k < _jointCount; k++)
            {
                int i = _dragEnd == GeckoEnd.Head ? k : _jointCount - 1 - k;
                Vector3 target = GeckoPathMath.SampleByDistance(_trail, k * cellSize);
                Vector3 pos;
                if (k == 0)
                {
                    pos = _dragHead;
                }
                else
                {
                    Transform joint = GetPartTransform(i);
                    Vector3 current = joint != null ? joint.localPosition : target;
                    Vector3 vel = i < _jointVelocities.Count ? _jointVelocities[i] : Vector3.zero;
                    pos = Vector3.SmoothDamp(current, target, ref vel, JointSmoothTime, Mathf.Infinity, dt);
                    if (i < _jointVelocities.Count)
                    {
                        _jointVelocities[i] = vel;
                    }
                }

                SetJoint(i, pos, 1f);
            }

            UpdateHeadRotation();
        }

        /// <summary>
        /// Đường thân khi kéo (thứ tự từ đầu đang kéo): vị trí đầu theo tay, rồi tâm các ô model; ô đầu bị bỏ nếu đầu đã lùi về phía
        /// ô cổ (tránh thân gập ngược); cuối cùng kéo dài 2 ô sau ô cuối để khi đầu lùi, đuôi có chỗ trượt ra.
        /// </summary>
        private void BuildDragPolyline(float cellSize)
        {
            _trail.Clear();
            _trail.Add(_dragHead);

            List<Cell> cells = _gecko.Cells;
            int n = cells.Count;
            Vector3 e0 = CellToLocal(EndOrderedCell(cells, 0));
            int start = 0;
            if (n >= 2)
            {
                Vector3 e1 = CellToLocal(EndOrderedCell(cells, 1));
                Vector3 toHead = _dragHead - e0;
                toHead.y = 0f;
                Vector3 toNeck = e1 - e0;
                toNeck.y = 0f;
                if (Vector3.Dot(toHead, toNeck) > 0f)
                {
                    start = 1;
                }
            }

            for (int k = start; k < n; k++)
            {
                _trail.Add(CellToLocal(EndOrderedCell(cells, k)));
            }

            Vector3 last = CellToLocal(EndOrderedCell(cells, n - 1));
            Vector3 dir = n >= 2 ? last - CellToLocal(EndOrderedCell(cells, n - 2)) : last - _dragHead;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.back;
            _trail.Add(last + (dir * (TrailSpare * cellSize)));
        }

        /// <summary>Ô thứ <paramref name="k"/> tính từ đầu đang kéo.</summary>
        private Cell EndOrderedCell(List<Cell> cells, int k)
        {
            return _dragEnd == GeckoEnd.Head ? cells[k] : cells[cells.Count - 1 - k];
        }

        /// <summary>Nắn từ vị trí lúc thả tay về tâm ô (ease-out).</summary>
        private void UpdateSettle(float dt)
        {
            _settleTime += dt;
            float t = Mathf.Clamp01(_settleTime / SettleDuration);
            float e = 1f - ((1f - t) * (1f - t));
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
            }
        }

        /// <summary>Đặt các khớp theo cửa sổ hiện tại trên đường đi <c>_path</c> (bước không do kéo / chui lỗ).</summary>
        private void ApplyPathJoints()
        {
            if (_board == null || _jointCount <= 0 || _path.Count == 0)
            {
                return;
            }

            float spacing = _board.CellSize;
            for (int i = 0; i < _jointCount; i++)
            {
                float u = _headIndex + i + _offset;
                float scaleFactor = 1f;
                float dip = 0f;

                if (_exiting)
                {
                    // Thân giữ kích thước khi bò tới miệng, rồi hạ theo từng khớp.
                    float dist = _exitEnd == GeckoEnd.Head ? u - _exitHoleIndex : _exitHoleIndex - u;
                    float descent = 1f - GeckoPathMath.HoleShrink(dist, ExitLipApproach);
                    dip = descent * ExitDipDepth * spacing;
                    scaleFactor = GeckoPathMath.HoleShrink(dist + ExitDepthTravel, ExitDepthTravel);
                    if (_hasNestedReveal)
                    {
                        // Nâng vỏ ngoài dọc +Y (camera ortho nhìn thẳng xuống nên không lệch màn hình) để vẽ đè lên lớp trong
                        // không bị z-fighting; độ nâng hạ mượt về 0 khi đốt bắt đầu chìm vào miệng lỗ.
                        dip -= NestedOuterLiftCells * spacing * (1f - descent);
                    }

                    u = dist < 0f ? _exitHoleIndex : u;
                }

                Vector3 pos = GeckoPathMath.Sample(_path, u, Vector3.zero, Vector3.zero, spacing);
                pos.y -= dip;
                SetJoint(i, pos, scaleFactor);
            }

            UpdateHeadRotation();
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
            Color? nextNestedColor = _pendingNestedColor;
            GeckoView underlay = _nestedUnderlay;

            _pendingRespawnAfterExit = false;
            _hasNestedReveal = false;
            _pendingNestedColor = null;
            _nestedUnderlay = null;
            _nestedUnderlayVisible = false;
            _isLifted = false;
            _exiting = false;
            // Độ trượt lúc chui lỗ không còn ý nghĩa sau khi xong; để lại thì IsAnimating đúng mãi
            // (|_offset| > SettleEpsilon) và GameplayController không bao giờ xét thắng / thua.
            _offset = 0f;
            _exitFrom = 0f;
            if (skin != null)
            {
                skin.SetJointHeightReference(null);
            }
            transform.localPosition = Vector3.zero;

            if (_gecko == null || _gecko.IsGone || _gecko.Cells.Count == 0)
            {
                ReturnUnderlayToBoard(underlay);
                HideAllParts();
                gameObject.SetActive(false);
            }
            else
            {
                if (hadNestedReveal)
                {
                    _nestedColor = nextNestedColor;
                }

                Refresh();

                if (hadNestedReveal)
                {
                    SetNestedColor(nextNestedColor);
                    if (skin != null && underlay != null && underlay.Skin != null)
                    {
                        skin.SyncPoseFrom(underlay.Skin);
                    }

                    ReturnUnderlayToBoard(underlay);
                }
                else
                {
                    ReturnUnderlayToBoard(underlay);
                    if (respawn)
                    {
                        PlaySpawn();
                    }
                }
            }

            callback?.Invoke(_gecko, info);
        }

        private void StartExitTween()
        {
            KillTween(ref _exitTween);

            float travel = Mathf.Abs(_exitTo - _exitFrom);
            float duration = Mathf.Max(0.01f, travel / ExitCrawlSpeed);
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
                    _hasNestedReveal = false;
                    _pendingNestedColor = null;
                    _nestedUnderlayVisible = false;
                    _exitFrom = 0f;
                    ReleaseNestedUnderlay();
                    if (skin != null)
                    {
                        skin.SetJointHeightReference(null);
                    }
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

        private void SetupNestedUnderlay(Color? nextStripeColor)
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

            _nestedUnderlay.ShowAsNestedUnderlay(_gecko, _palette, _board, nextStripeColor, _isFrozen);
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
            _jointCount = 0;
            _dragging = false;
            _settling = false;
            _path.Clear();
            _trail.Clear();

            if (skin != null)
            {
                skin.SetActiveCount(0);
                skin.SetVisible(false);
            }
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
                skin.SetCellColors(_displayColors);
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
            return Color.Lerp(color, frost, 0.53f);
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
