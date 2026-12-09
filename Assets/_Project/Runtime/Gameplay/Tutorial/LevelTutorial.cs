using System;
using System.Collections.Generic;
using DG.Tweening;
using SnackyGo.Core.Contracts;
using SnackyGo.Core.Foundation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Intro thứ tự <c>Order = 20</c>: chạy chuỗi bước tutorial data-driven từ <see cref="LevelData.tutorial"/>
    /// (<c>drag</c>, <c>wait_eat</c>, <c>info</c>), điều khiển <see cref="TutorialView"/>, <see cref="TutorialHand"/>,
    /// highlight pixel trên <see cref="PictureView"/> và bộ lọc <see cref="DragController.CanGrab"/>.
    /// Đồng thời lắng nghe <see cref="LevelCompletedEvent"/> để bật <see cref="TutorialSave.tutorialDone"/> khi người chơi thắng màn 2.
    /// </summary>
    public class LevelTutorial : MonoBehaviour, ILevelIntro, ISelfManagedInputIntro
    {
        public const int IntroOrder = 20;

        private const int MaxHandPathLength = 24;
        private const float InfoTapDebounceSeconds = 0.15f;
        private const float WaitEatIdleTimeoutSeconds = 0.55f;
        private const float WaitEatLaunchTimeoutSeconds = 2.5f;
        private const float DragSpotlightPaddingCells = 0.25f;
        private const float PictureSpotlightPaddingCells = 0.5f;

        [SerializeField] private TutorialView view;
        [SerializeField] private TutorialHand hand;
        [SerializeField] private ToastView toast;
        [SerializeField] private string finishPraise = "Perfect!";
        [Tooltip("Độ trễ (giây) sau khi nạp màn / xong popup cơ chế trước khi bắt đầu bước tutorial đầu tiên.")]
        [SerializeField] private float startDelay = 0.2f;

        private readonly DragPathfinder _pathfinder = new DragPathfinder();
        private readonly List<Cell> _cellPathScratch = new List<Cell>();
        private readonly List<Cell> _bestPathScratch = new List<Cell>();
        private readonly List<Rect> _holesScratch = new List<Rect>(4);

        private TutorialProgress _progress;
        private GameplayController _gameplay;
        private Camera _camera;
        private LevelIntroContext _context;
        private Action _onDone;
        private Func<Cell, Vector2> _projectBoardCell;
        private Func<Cell, Vector2> _projectPictureCell;

        private int _stepIndex = -1;
        private int _activeDragGeckoId = -1;
        private Gecko _activeDragGecko;
        private Cell _targetHoleCell;
        private bool _hasTargetHoleCell;
        private int _lastDraggedGeckoId = -1;
        private int _waitEatSlotIndex = -1;
        private int _activeHighlightColor = -1;
        private bool _waitingInfoTap;
        private bool _waitingEat;
        private bool _waitEatSawBusy;
        private float _waitEatElapsed;
        private float _waitEatLaunchElapsed;
        private bool _viewSubscribed;
        private bool _boardSubscribed;
        private bool _simSubscribed;
        private bool _dragSubscribed;
        private bool _levelCompletedSubscribed;
        private Tween _stepTween;

        /// <summary>Thứ tự ưu tiên: chạy sau <see cref="MechanicIntro"/> (Order 10).</summary>
        public int Order => IntroOrder;

        /// <summary>Độ trễ trước khi bắt đầu tutorial.</summary>
        public float StartDelay => startDelay;

        /// <summary>Đúng khi chuỗi bước tutorial của màn hiện tại đang chạy.</summary>
        public bool IsActive { get; private set; }

        // Timer đếm ngược dừng suốt lúc hướng dẫn (GDD 2.3).
        private void HoldTimer(bool hold)
        {
            if (_gameplay != null)
            {
                _gameplay.SetTimerHold(this, hold);
            }
        }

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ISaveService save, GameplayController gameplay, Camera cam)
        {
            _progress = new TutorialProgress(save);
            _gameplay = gameplay;
            _camera = cam;
        }

        private void OnEnable()
        {
            if (!_levelCompletedSubscribed)
            {
                EventBus<LevelCompletedEvent>.Subscribe(HandleLevelCompleted);
                _levelCompletedSubscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_levelCompletedSubscribed)
            {
                EventBus<LevelCompletedEvent>.Unsubscribe(HandleLevelCompleted);
                _levelCompletedSubscribed = false;
            }

            Cancel();
        }

        private void OnDestroy()
        {
            if (_levelCompletedSubscribed)
            {
                EventBus<LevelCompletedEvent>.Unsubscribe(HandleLevelCompleted);
                _levelCompletedSubscribed = false;
            }

            Cancel();
        }

        public bool ShouldPlay(LevelIntroContext context)
        {
            if (_progress == null)
            {
                return false;
            }

            return _progress.ShouldPlayLevelTutorial(context.Level, context.LevelIndex, context.IsPlayTest);
        }

        public void Play(LevelIntroContext context, Action onDone)
        {
            Cancel();

            if (_progress == null || !_progress.ShouldPlayLevelTutorial(context.Level, context.LevelIndex, context.IsPlayTest))
            {
                onDone?.Invoke();
                return;
            }

            _context = context;
            _onDone = onDone;
            _stepIndex = -1;
            _lastDraggedGeckoId = -1;
            IsActive = true;
            HoldTimer(true);

            SubscribeView();
            AdvanceStep();
        }

        /// <summary>Người chơi bấm nút "Bỏ qua": kết thúc tutorial ngay và lưu trạng thái đã xong (không hiện toast khen).</summary>
        public void Skip()
        {
            if (!IsActive)
            {
                return;
            }

            CompleteTutorial(showPraise: false);
        }

        public void Cancel()
        {
            CleanupStep();
            UnsubscribeView();

            if (view != null)
            {
                view.HideDim();
                view.Hide();
            }

            if (hand != null)
            {
                hand.Stop();
            }

            ClearDragFilter();
            InputGate.Unlock(this);

            IsActive = false;
            HoldTimer(false);
            _stepIndex = -1;
            _lastDraggedGeckoId = -1;
            _onDone = null;
        }

        private void Update()
        {
            if (!IsActive)
            {
                return;
            }

            if (_activeDragGeckoId >= 0)
            {
                UpdateDragSpotlight();
                return;
            }

            if (_waitingEat)
            {
                UpdateWaitEat();
                return;
            }

            if (_waitingInfoTap && (view == null || !view.HasTapCatcher) && WasPointerPressedThisFrame())
            {
                AdvanceStep();
            }
        }

        private void AdvanceStep()
        {
            CleanupStep();

            List<TutorialStepData> steps = _context.Level != null ? _context.Level.tutorial : null;
            _stepIndex++;

            if (steps == null || _stepIndex >= steps.Count)
            {
                CompleteTutorial(showPraise: true);
                return;
            }

            TutorialStepData step = steps[_stepIndex];
            if (step == null || !TutorialStepKinds.IsValid(step.kind))
            {
                AdvanceStep();
                return;
            }

            ApplyStepHighlight(step.highlightColor);

            switch (step.kind)
            {
                case TutorialStepKinds.Drag:
                    BeginDragStep(step);
                    break;
                case TutorialStepKinds.WaitEat:
                    BeginWaitEatStep(step);
                    break;
                case TutorialStepKinds.Info:
                    BeginInfoStep(step);
                    break;
                default:
                    AdvanceStep();
                    break;
            }
        }

        private void BeginDragStep(TutorialStepData step)
        {
            BoardModel board = _context.Board ?? (_gameplay != null ? _gameplay.Board : null);
            if (board == null || step.gecko < 0 || step.gecko >= board.Geckos.Count)
            {
                AdvanceStep();
                return;
            }

            Gecko targetGecko = board.Geckos[step.gecko];
            if (targetGecko == null || targetGecko.IsGone || targetGecko.Cells.Count == 0)
            {
                AdvanceStep();
                return;
            }

            _activeDragGecko = targetGecko;
            _activeDragGeckoId = targetGecko.Id;
            if (view != null)
            {
                view.Show(step.message, showTapHint: false);
            }

            // Bước drag: mở InputGate nhưng giới hạn chỉ cho phép kéo đúng tắc kè mục tiêu.
            if (_gameplay != null && _gameplay.Drag != null)
            {
                int allowedId = _activeDragGeckoId;
                _gameplay.Drag.CanGrab = gecko => gecko != null && gecko.Id == allowedId;
                SubscribeDrag();
            }

            InputGate.Unlock(this);
            SubscribeBoard();
            PlayHandForGecko(board, targetGecko);
            UpdateDragSpotlight();
        }

        private void BeginWaitEatStep(TutorialStepData step)
        {
            ClearDragFilter();
            InputGate.Lock(this);

            if (hand != null)
            {
                hand.Stop();
            }

            if (view != null)
            {
                view.Show(step.message, showTapHint: false);
            }

            ShowPictureSpotlight();

            TrayModel tray = _gameplay != null ? _gameplay.Tray : null;
            WormSim sim = _gameplay != null ? _gameplay.Sim : null;
            if (tray == null || sim == null)
            {
                AdvanceStep();
                return;
            }

            // Tắc kè vừa vào lỗ còn chạy hoạt ảnh chui lỗ / bay lên khay nên có thể chưa có ô khay: UpdateWaitEat tìm lại.
            _waitEatSlotIndex = FindTrackedTraySlot(tray, _lastDraggedGeckoId);

            _waitingEat = true;
            _waitEatSawBusy = sim.IsBusy;
            _waitEatElapsed = 0f;
            _waitEatLaunchElapsed = 0f;
            SubscribeSimAndTray();
        }

        private void BeginInfoStep(TutorialStepData step)
        {
            ClearDragFilter();
            InputGate.Lock(this);

            if (hand != null)
            {
                hand.Stop();
            }

            if (view != null)
            {
                view.HideDim();
                view.Show(step.message, showTapHint: false);
            }

            if (step.duration > 0f)
            {
                ScheduleStepTimer(step.duration, AdvanceStep);
                return;
            }

            // Chờ một nhịp ngắn rồi mới mở chạm màn hình để cú chạm trước đó không lỡ bỏ qua câu hướng dẫn.
            ScheduleStepTimer(InfoTapDebounceSeconds, EnableInfoTap);
        }

        private void EnableInfoTap()
        {
            if (!IsActive)
            {
                return;
            }

            _waitingInfoTap = true;
            if (view != null)
            {
                view.SetTapToContinue(true);
            }
        }

        private void UpdateWaitEat()
        {
            TrayModel tray = _gameplay != null ? _gameplay.Tray : null;
            WormSim sim = _gameplay != null ? _gameplay.Sim : null;
            if (tray == null || sim == null)
            {
                AdvanceStep();
                return;
            }

            if (_waitEatSlotIndex >= 0
                && _waitEatSlotIndex < tray.Slots.Count
                && !tray.Slots[_waitEatSlotIndex].IsOccupied)
            {
                AdvanceStep();
                return;
            }

            if (_waitEatSlotIndex < 0 && _lastDraggedGeckoId >= 0)
            {
                _waitEatSlotIndex = FindTrackedTraySlot(tray, _lastDraggedGeckoId);
                if (_waitEatSlotIndex < 0 && !sim.IsBusy && _waitEatLaunchElapsed < WaitEatLaunchTimeoutSeconds)
                {
                    _waitEatLaunchElapsed += Time.deltaTime;
                    return;
                }
            }

            bool busy = sim.IsBusy;
            if (busy)
            {
                _waitEatSawBusy = true;
                return;
            }

            // Đã biết ô khay thì chờ tới khi ô đó xong hẳn (giống video: tối nền tới khi cả nhóm ăn xong), chỉ thoát sớm khi kẹt.
            if (_waitEatSawBusy && _waitEatSlotIndex < 0)
            {
                AdvanceStep();
                return;
            }

            _waitEatElapsed += Time.deltaTime;
            if (_waitEatElapsed >= WaitEatIdleTimeoutSeconds && !sim.CanAnyHomeWormEat())
            {
                AdvanceStep();
            }
        }

        private void PlayHandForGecko(BoardModel board, Gecko gecko)
        {
            _hasTargetHoleCell = false;
            if (!TryComputeHandCellPath(board, gecko, _bestPathScratch))
            {
                if (hand != null)
                {
                    hand.Stop();
                }

                return;
            }

            _targetHoleCell = _bestPathScratch[_bestPathScratch.Count - 1];
            _hasTargetHoleCell = true;

            if (hand == null || _gameplay == null || _gameplay.BoardView == null)
            {
                return;
            }

            BoardView boardView = _gameplay.BoardView;
            Vector3 fromWorld = boardView.CellToWorld(_bestPathScratch[0], BoardView.GeckoY);
            Vector3[] worldPath = new Vector3[_bestPathScratch.Count - 1];
            for (int i = 1; i < _bestPathScratch.Count; i++)
            {
                worldPath[i - 1] = boardView.CellToWorld(_bestPathScratch[i], BoardView.GeckoY);
            }

            hand.PlayDrag(fromWorld, worldPath);
        }

        private bool TryComputeHandCellPath(BoardModel board, Gecko gecko, List<Cell> result)
        {
            result.Clear();
            if (board == null || gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
            {
                return false;
            }

            // Ưu tiên tìm đường ngắn nhất từ đầu tắc kè tới lỗ cùng màu đang mở; không có thì thử từ đuôi.
            if (TryFindShortestHolePath(board, gecko, GeckoEnd.Head, result))
            {
                return true;
            }

            if (TryFindShortestHolePath(board, gecko, GeckoEnd.Tail, result))
            {
                return true;
            }

            // Dự phòng khi đường bị che tạm thời: nối thẳng từ đầu tắc kè tới lỗ cùng màu gần nhất.
            Cell head = gecko.EndCell(GeckoEnd.Head);
            Hole fallbackHole = FindNearestMatchingHole(board, gecko.HeadColor, head);
            if (fallbackHole == null && gecko.TailColor != gecko.HeadColor)
            {
                head = gecko.EndCell(GeckoEnd.Tail);
                fallbackHole = FindNearestMatchingHole(board, gecko.TailColor, head);
            }

            if (fallbackHole == null)
            {
                return false;
            }

            result.Add(head);
            result.Add(fallbackHole.Cell);
            return true;
        }

        private bool TryFindShortestHolePath(BoardModel board, Gecko gecko, GeckoEnd end, List<Cell> bestPath)
        {
            int endColor = gecko.EndColor(end);
            IReadOnlyList<Hole> holes = board.Holes;
            int bestLen = int.MaxValue;

            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                if (hole == null || hole.IsGone || hole.CurrentColor != endColor || !board.IsHoleOpen(hole))
                {
                    continue;
                }

                if (_pathfinder.TryFindPath(board, gecko, end, hole.Cell, MaxHandPathLength, _cellPathScratch)
                    && _cellPathScratch.Count < bestLen)
                {
                    bestLen = _cellPathScratch.Count;
                    bestPath.Clear();
                    for (int k = 0; k < _cellPathScratch.Count; k++)
                    {
                        bestPath.Add(_cellPathScratch[k]);
                    }
                }
            }

            return bestPath.Count > 1;
        }

        private static Hole FindNearestMatchingHole(BoardModel board, int color, Cell origin)
        {
            Hole nearest = null;
            int bestDist = int.MaxValue;
            IReadOnlyList<Hole> holes = board.Holes;

            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                if (hole == null || hole.IsGone || hole.CurrentColor != color)
                {
                    continue;
                }

                int dist = Mathf.Abs(hole.Cell.R - origin.R) + Mathf.Abs(hole.Cell.C - origin.C);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = hole;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Tính hình chữ nhật pixel màn hình bao toàn bộ các ô trong <paramref name="cells"/>
        /// (gồm nửa cạnh mỗi ô về các phía) rồi nới thêm <paramref name="paddingCells"/> × cạnh 1 ô mỗi bên.
        /// Hàm thuần dùng <paramref name="projectCell"/> (chiếu tâm ô ra pixel màn hình) để kiểm thử được độc lập.
        /// </summary>
        public static Rect ComputeCellsScreenRect(
            IReadOnlyList<Cell> cells,
            Func<Cell, Vector2> projectCell,
            float paddingCells = DragSpotlightPaddingCells)
        {
            if (cells == null || cells.Count == 0 || projectCell == null)
            {
                return Rect.zero;
            }

            Vector2 first = projectCell(cells[0]);
            float minX = first.x;
            float maxX = first.x;
            float minY = first.y;
            float maxY = first.y;

            for (int i = 1; i < cells.Count; i++)
            {
                Vector2 p = projectCell(cells[i]);
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.y > maxY) maxY = p.y;
            }

            float cellPx = ComputeCellPixelSize(cells[0], first, projectCell);
            float margin = (0.5f + Mathf.Max(0f, paddingCells)) * cellPx;
            return Rect.MinMaxRect(minX - margin, minY - margin, maxX + margin, maxY + margin);
        }

        /// <summary>
        /// Tính hình chữ nhật pixel màn hình cho 1 ô <paramref name="cell"/> (kích cỡ 1 ô rồi nới thêm <paramref name="paddingCells"/> mỗi bên).
        /// </summary>
        public static Rect ComputeSingleCellScreenRect(
            Cell cell,
            Func<Cell, Vector2> projectCell,
            float paddingCells = DragSpotlightPaddingCells)
        {
            if (projectCell == null)
            {
                return Rect.zero;
            }

            Vector2 center = projectCell(cell);
            float cellPx = ComputeCellPixelSize(cell, center, projectCell);
            float margin = (0.5f + Mathf.Max(0f, paddingCells)) * cellPx;
            return Rect.MinMaxRect(center.x - margin, center.y - margin, center.x + margin, center.y + margin);
        }

        /// <summary>
        /// Điền các khung spotlight (pixel màn hình) cho bước <c>drag</c>:
        /// khung 1 bao mọi ô của tắc kè mục tiêu, khung 2 (nếu có) bao ô lỗ đích, đều nới thêm <paramref name="paddingCells"/> ô mỗi bên.
        /// </summary>
        public static void ComputeDragSpotlights(
            IReadOnlyList<Cell> geckoCells,
            bool hasTargetHole,
            Cell targetHoleCell,
            Func<Cell, Vector2> projectCell,
            List<Rect> output,
            float paddingCells = DragSpotlightPaddingCells)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();
            if (projectCell == null)
            {
                return;
            }

            if (geckoCells != null && geckoCells.Count > 0)
            {
                output.Add(ComputeCellsScreenRect(geckoCells, projectCell, paddingCells));
            }

            if (hasTargetHole)
            {
                output.Add(ComputeSingleCellScreenRect(targetHoleCell, projectCell, paddingCells));
            }
        }

        /// <summary>
        /// Tính hình chữ nhật pixel màn hình bao toàn bộ khung tranh từ ô <c>(0,0)</c> tới <c>(height-1, width-1)</c>
        /// rồi nới thêm <paramref name="paddingCells"/> ô mỗi bên.
        /// </summary>
        public static Rect ComputePictureScreenRect(
            int height,
            int width,
            Func<Cell, Vector2> projectCell,
            float paddingCells = PictureSpotlightPaddingCells)
        {
            if (height <= 0 || width <= 0 || projectCell == null)
            {
                return Rect.zero;
            }

            Cell topLeftCell = new Cell(0, 0);
            Vector2 topLeft = projectCell(topLeftCell);
            Vector2 bottomRight = projectCell(new Cell(height - 1, width - 1));
            float minX = Mathf.Min(topLeft.x, bottomRight.x);
            float maxX = Mathf.Max(topLeft.x, bottomRight.x);
            float minY = Mathf.Min(topLeft.y, bottomRight.y);
            float maxY = Mathf.Max(topLeft.y, bottomRight.y);

            float cellPx = ComputeCellPixelSize(topLeftCell, topLeft, projectCell);
            float margin = (0.5f + Mathf.Max(0f, paddingCells)) * cellPx;
            return Rect.MinMaxRect(minX - margin, minY - margin, maxX + margin, maxY + margin);
        }

        private static float ComputeCellPixelSize(Cell origin, Vector2 originScreen, Func<Cell, Vector2> projectCell)
        {
            Vector2 nextCol = projectCell(new Cell(origin.R, origin.C + 1));
            float px = Vector2.Distance(originScreen, nextCol);
            if (px > 1e-4f)
            {
                return px;
            }

            Vector2 nextRow = projectCell(new Cell(origin.R + 1, origin.C));
            return Vector2.Distance(originScreen, nextRow);
        }

        private void UpdateDragSpotlight()
        {
            if (view == null || _camera == null || _gameplay == null || _gameplay.BoardView == null)
            {
                return;
            }

            Gecko gecko = _activeDragGecko;
            if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
            {
                return;
            }

            if (_projectBoardCell == null)
            {
                _projectBoardCell = ProjectBoardCellToScreen;
            }

            ComputeDragSpotlights(
                gecko.Cells,
                _hasTargetHoleCell,
                _targetHoleCell,
                _projectBoardCell,
                _holesScratch,
                DragSpotlightPaddingCells);

            view.ShowDim(_holesScratch);
        }

        private void ShowPictureSpotlight()
        {
            if (view == null || _camera == null || _gameplay == null
                || _gameplay.Picture == null || _gameplay.PictureView == null)
            {
                return;
            }

            PictureModel picture = _gameplay.Picture;
            if (picture.Height <= 0 || picture.Width <= 0)
            {
                return;
            }

            if (_projectPictureCell == null)
            {
                _projectPictureCell = ProjectPictureCellToScreen;
            }

            _holesScratch.Clear();
            _holesScratch.Add(ComputePictureScreenRect(
                picture.Height,
                picture.Width,
                _projectPictureCell,
                PictureSpotlightPaddingCells));

            view.ShowDim(_holesScratch);
        }

        private Vector2 ProjectBoardCellToScreen(Cell cell)
        {
            Vector3 world = _gameplay.BoardView.CellToWorld(cell, BoardView.GeckoY);
            Vector3 screen = _camera.WorldToScreenPoint(world);
            return new Vector2(screen.x, screen.y);
        }

        private Vector2 ProjectPictureCellToScreen(Cell cell)
        {
            Vector3 world = _gameplay.PictureView.CellToWorld(cell.R, cell.C);
            Vector3 screen = _camera.WorldToScreenPoint(world);
            return new Vector2(screen.x, screen.y);
        }

        private void ApplyStepHighlight(string highlightColorKey)
        {
            ClearStepHighlight();

            if (string.IsNullOrEmpty(highlightColorKey) || _gameplay == null || _gameplay.PictureView == null)
            {
                return;
            }

            int colorIndex = _gameplay.PaletteIndexOf(highlightColorKey);
            if (colorIndex < 0)
            {
                return;
            }

            _activeHighlightColor = colorIndex;
            _gameplay.PictureView.SetHighlight(colorIndex, true);
        }

        private void ClearStepHighlight()
        {
            if (_activeHighlightColor < 0)
            {
                return;
            }

            if (_gameplay != null && _gameplay.PictureView != null)
            {
                _gameplay.PictureView.SetHighlight(_activeHighlightColor, false);
            }

            _activeHighlightColor = -1;
        }

        private void CompleteTutorial(bool showPraise)
        {
            CleanupStep();
            UnsubscribeView();

            if (view != null)
            {
                view.HideDim();
                view.Hide();
            }

            if (hand != null)
            {
                hand.Stop();
            }

            ClearDragFilter();
            InputGate.Unlock(this);

            IsActive = false;
            HoldTimer(false);
            _stepIndex = -1;

            if (_progress != null && _context.Level != null)
            {
                _progress.MarkLevelTutorialCompleted(_context.Level.id, _context.LevelIndex, _context.IsPlayTest);
            }

            if (showPraise && !string.IsNullOrEmpty(finishPraise))
            {
                toast?.Show(finishPraise);
            }

            Action callback = _onDone;
            _onDone = null;
            callback?.Invoke();
        }

        private void CleanupStep()
        {
            KillStepTimer();
            ClearStepHighlight();
            UnsubscribeBoard();
            UnsubscribeSimAndTray();
            UnsubscribeDrag();

            if (view != null)
            {
                view.SetTapToContinue(false);
            }

            _activeDragGeckoId = -1;
            _activeDragGecko = null;
            _targetHoleCell = default;
            _hasTargetHoleCell = false;
            _waitEatSlotIndex = -1;
            _waitingEat = false;
            _waitEatSawBusy = false;
            _waitEatElapsed = 0f;
            _waitingInfoTap = false;
        }

        private void ClearDragFilter()
        {
            if (_gameplay != null && _gameplay.Drag != null)
            {
                _gameplay.Drag.CanGrab = null;
            }
        }

        private void HandleBoardGeckoExited(ExitInfo info)
        {
            if (!IsActive || _activeDragGeckoId < 0 || info.GeckoId != _activeDragGeckoId)
            {
                return;
            }

            _lastDraggedGeckoId = info.GeckoId;
            ClearDragFilter();
            InputGate.Lock(this);
            if (hand != null)
            {
                hand.Stop();
            }

            AdvanceStep();
        }

        private void HandleDragEnded(Gecko gecko)
        {
            if (!IsActive || _activeDragGeckoId < 0 || gecko == null || gecko.Id != _activeDragGeckoId || gecko.IsGone)
            {
                return;
            }

            // Người chơi thả tay giữa chừng trước khi vào lỗ: tính lại đường ngắn nhất cho bàn tay từ vị trí mới.
            BoardModel board = _context.Board ?? (_gameplay != null ? _gameplay.Board : null);
            if (board != null)
            {
                PlayHandForGecko(board, gecko);
            }
        }

        private void HandleWormReturned(int slotIndex)
        {
            if (!IsActive || !_waitingEat)
            {
                return;
            }

            WormSim sim = _gameplay != null ? _gameplay.Sim : null;
            if (_waitEatSlotIndex < 0 && sim != null && !sim.IsBusy)
            {
                AdvanceStep();
            }
        }

        private void HandleTraySlotCleared(int slotIndex)
        {
            if (!IsActive || !_waitingEat)
            {
                return;
            }

            if (_waitEatSlotIndex < 0 || slotIndex == _waitEatSlotIndex)
            {
                AdvanceStep();
            }
        }

        private void HandleViewTapClicked()
        {
            if (IsActive && _waitingInfoTap)
            {
                AdvanceStep();
            }
        }

        private void HandleLevelCompleted(LevelCompletedEvent evt)
        {
            // Thắng màn 2 (chỉ số 1) trở đi ở chế độ thường thì đánh dấu đã xong tutorial màn 1–2.
            if (evt.LevelIndex >= TutorialProgress.FinalTutorialLevelIndex)
            {
                _progress?.MarkTutorialDone(isPlayTest: false);
            }
        }

        private void ScheduleStepTimer(float seconds, Action onComplete)
        {
            KillStepTimer();
            Tween timer = null;
            timer = DOVirtual.DelayedCall(seconds, () => onComplete?.Invoke(), ignoreTimeScale: true)
                .SetLink(gameObject)
                .OnKill(() =>
                {
                    if (_stepTween == timer)
                    {
                        _stepTween = null;
                    }
                });

            _stepTween = timer;
        }

        private void KillStepTimer()
        {
            _stepTween?.Kill();
            _stepTween = null;
        }

        private void SubscribeView()
        {
            if (_viewSubscribed || view == null)
            {
                return;
            }

            view.SkipClicked += Skip;
            view.TapClicked += HandleViewTapClicked;
            _viewSubscribed = true;
        }

        private void UnsubscribeView()
        {
            if (!_viewSubscribed || view == null)
            {
                return;
            }

            view.SkipClicked -= Skip;
            view.TapClicked -= HandleViewTapClicked;
            _viewSubscribed = false;
        }

        private void SubscribeBoard()
        {
            BoardModel board = _context.Board ?? (_gameplay != null ? _gameplay.Board : null);
            if (_boardSubscribed || board == null)
            {
                return;
            }

            board.GeckoExited += HandleBoardGeckoExited;
            _boardSubscribed = true;
        }

        private void UnsubscribeBoard()
        {
            if (!_boardSubscribed)
            {
                return;
            }

            BoardModel board = _context.Board ?? (_gameplay != null ? _gameplay.Board : null);
            if (board != null)
            {
                board.GeckoExited -= HandleBoardGeckoExited;
            }

            _boardSubscribed = false;
        }

        private void SubscribeDrag()
        {
            if (_dragSubscribed || _gameplay == null || _gameplay.Drag == null)
            {
                return;
            }

            _gameplay.Drag.DragEnded += HandleDragEnded;
            _dragSubscribed = true;
        }

        private void UnsubscribeDrag()
        {
            if (!_dragSubscribed)
            {
                return;
            }

            if (_gameplay != null && _gameplay.Drag != null)
            {
                _gameplay.Drag.DragEnded -= HandleDragEnded;
            }

            _dragSubscribed = false;
        }

        private void SubscribeSimAndTray()
        {
            if (_simSubscribed || _gameplay == null)
            {
                return;
            }

            if (_gameplay.Sim != null)
            {
                _gameplay.Sim.WormReturned += HandleWormReturned;
            }

            if (_gameplay.Tray != null)
            {
                _gameplay.Tray.SlotCleared += HandleTraySlotCleared;
            }

            _simSubscribed = true;
        }

        private void UnsubscribeSimAndTray()
        {
            if (!_simSubscribed)
            {
                return;
            }

            if (_gameplay != null)
            {
                if (_gameplay.Sim != null)
                {
                    _gameplay.Sim.WormReturned -= HandleWormReturned;
                }

                if (_gameplay.Tray != null)
                {
                    _gameplay.Tray.SlotCleared -= HandleTraySlotCleared;
                }
            }

            _simSubscribed = false;
        }

        private static int FindTrackedTraySlot(TrayModel tray, int geckoId)
        {
            if (geckoId >= 0)
            {
                for (int i = 0; i < tray.Slots.Count; i++)
                {
                    TraySlot slot = tray.Slots[i];
                    if (slot.IsOccupied && slot.GeckoId == geckoId)
                    {
                        return i;
                    }
                }
            }

            for (int i = 0; i < tray.Slots.Count; i++)
            {
                if (tray.Slots[i].IsOccupied)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool WasPointerPressedThisFrame()
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
            {
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                return true;
            }

            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                ButtonControl press = pointer.press;
                if (press != null && press.wasPressedThisFrame)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
