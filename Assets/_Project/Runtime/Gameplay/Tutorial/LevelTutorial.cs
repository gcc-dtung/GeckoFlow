using System;
using System.Collections.Generic;
using DG.Tweening;
using GeckoGo.Core.Contracts;
using GeckoGo.Core.Foundation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace GeckoGo.Features.Gameplay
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

        [SerializeField] private TutorialView view;
        [SerializeField] private TutorialHand hand;
        [Tooltip("Độ trễ (giây) sau khi nạp màn / xong popup cơ chế trước khi bắt đầu bước tutorial đầu tiên.")]
        [SerializeField] private float startDelay = 0.2f;

        private readonly DragPathfinder _pathfinder = new DragPathfinder();
        private readonly List<Cell> _cellPathScratch = new List<Cell>();
        private readonly List<Cell> _bestPathScratch = new List<Cell>();
        private readonly List<Cell> _exposedScratch = new List<Cell>();

        private TutorialProgress _progress;
        private GameplayController _gameplay;
        private LevelIntroContext _context;
        private Action _onDone;

        private int _stepIndex = -1;
        private int _activeDragGeckoId = -1;
        private int _lastDraggedGeckoId = -1;
        private int _waitEatSlotIndex = -1;
        private int _activeHighlightColor = -1;
        private bool _waitingInfoTap;
        private bool _waitingEat;
        private bool _waitEatSawBusy;
        private float _waitEatElapsed;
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

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ISaveService save, GameplayController gameplay)
        {
            _progress = new TutorialProgress(save);
            _gameplay = gameplay;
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

            SubscribeView();
            AdvanceStep();
        }

        /// <summary>Người chơi bấm nút "Bỏ qua": kết thúc tutorial ngay và lưu trạng thái đã xong.</summary>
        public void Skip()
        {
            if (!IsActive)
            {
                return;
            }

            CompleteTutorial();
        }

        public void Cancel()
        {
            CleanupStep();
            UnsubscribeView();

            if (view != null)
            {
                view.Hide();
            }

            if (hand != null)
            {
                hand.Stop();
            }

            ClearDragFilter();
            InputGate.Unlock(this);

            IsActive = false;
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
                CompleteTutorial();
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
        }

        private void BeginWaitEatStep(TutorialStepData step)
        {
            ClearDragFilter();
            InputGate.Lock(this);

            if (view != null)
            {
                view.Show(step.message, showTapHint: false);
            }

            PointHandAtPicture(step.highlightColor);

            TrayModel tray = _gameplay != null ? _gameplay.Tray : null;
            WormSim sim = _gameplay != null ? _gameplay.Sim : null;
            if (tray == null || sim == null)
            {
                AdvanceStep();
                return;
            }

            _waitEatSlotIndex = FindTrackedTraySlot(tray, _lastDraggedGeckoId);
            if (_waitEatSlotIndex < 0 && !sim.IsBusy)
            {
                AdvanceStep();
                return;
            }

            _waitingEat = true;
            _waitEatSawBusy = sim.IsBusy;
            _waitEatElapsed = 0f;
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

            bool busy = sim.IsBusy;
            if (busy)
            {
                _waitEatSawBusy = true;
                return;
            }

            if (_waitEatSawBusy)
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
            if (hand == null || _gameplay == null || _gameplay.BoardView == null)
            {
                return;
            }

            BoardView boardView = _gameplay.BoardView;
            if (!TryComputeHandCellPath(board, gecko, _bestPathScratch))
            {
                hand.Stop();
                return;
            }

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

        private void PointHandAtPicture(string highlightColorKey)
        {
            if (hand == null || _gameplay == null || _gameplay.PictureView == null || _gameplay.Picture == null)
            {
                return;
            }

            PictureModel picture = _gameplay.Picture;
            PictureView pictureView = _gameplay.PictureView;

            int colorIndex = _gameplay.PaletteIndexOf(highlightColorKey);
            if (colorIndex >= 0)
            {
                picture.GetExposed(colorIndex, _exposedScratch);
                if (_exposedScratch.Count > 0)
                {
                    Vector3 sum = Vector3.zero;
                    for (int i = 0; i < _exposedScratch.Count; i++)
                    {
                        Cell cell = _exposedScratch[i];
                        sum += pictureView.CellToWorld(cell.R, cell.C);
                    }

                    hand.PlayPoint(sum / _exposedScratch.Count);
                    return;
                }
            }

            Vector3 center = pictureView.CellToWorld(picture.Height / 2, picture.Width / 2);
            hand.PlayPoint(center);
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

        private void CompleteTutorial()
        {
            CleanupStep();
            UnsubscribeView();

            if (view != null)
            {
                view.Hide();
            }

            if (hand != null)
            {
                hand.Stop();
            }

            ClearDragFilter();
            InputGate.Unlock(this);

            IsActive = false;
            _stepIndex = -1;

            if (_progress != null && _context.Level != null)
            {
                _progress.MarkLevelTutorialCompleted(_context.Level.id, _context.LevelIndex, _context.IsPlayTest);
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
            if (slotIndex == _waitEatSlotIndex || (sim != null && !sim.IsBusy))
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
