using System;
using System.Collections.Generic;
using SnackyGo.Core.Foundation;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Intro thứ tự <c>Order = 30</c> (sau <see cref="MechanicIntro"/> 10 và <see cref="LevelTutorial"/> 20):
    /// hướng dẫn người chơi lần đầu dùng từng booster khi mở khóa (mỗi màn tối đa 1 tutorial, ưu tiên booster mở sớm nhất;
    /// Chui lỗ không chạy trước màn 3 để tránh đè tutorial kéo rắn ở màn 1–2).
    /// Bước 1: khoét sáng nút booster + bàn tay chỉ nút + lời nhắc; chỉ nút đó bấm được.
    /// Bước 2: sau khi bấm nút → ẩn nền tối, vào chế độ chọn bình thường, bàn tay chỉ vào 1 mục tiêu hợp lệ (bỏ qua nếu không có).
    /// Dùng xong hoặc hủy ở bước 2 → lưu <see cref="BoosterSave.tutorialDone"/> và hoàn tất.
    /// </summary>
    public class BoosterTutorial : MonoBehaviour, ILevelIntro, ISelfManagedInputIntro
    {
        public const int IntroOrder = 30;

        /// <summary>Chỉ số màn tối thiểu (0-based) để chạy tutorial Chui lỗ (màn 3 = chỉ số 2, tránh màn 1–2).</summary>
        public const int MinPullTutorialLevelIndex = 2;

        [Tooltip("Độ trễ (giây) sau khi nạp màn / các intro trước xong rồi mới hiện tutorial booster.")]
        [SerializeField] private float startDelay = 0.4f;
        [Tooltip("Độ nới thêm (pixel màn hình) quanh nút booster khi khoét lỗ sáng spotlight.")]
        [SerializeField] private float buttonSpotlightPadding = 16f;

        private readonly List<Rect> _holesScratch = new List<Rect>(1);
        private readonly List<Cell> _cellsScratch = new List<Cell>();
        private readonly Dictionary<int, int> _colorCountsScratch = new Dictionary<int, int>();

        private ISaveService _save;
        private BoosterSave _boosterSave;
        private BoosterBar _bar;
        private TutorialView _view;
        private TutorialHand _hand;

        private bool _active;
        private int _step;
        private BoosterType _target;
        private Action _onDone;
        private bool _subscribed;

        /// <summary>Thứ tự ưu tiên: chạy sau MechanicIntro (10) và LevelTutorial (20).</summary>
        public int Order => IntroOrder;

        /// <summary>Độ trễ trước khi bắt đầu tutorial mở khóa booster.</summary>
        public float StartDelay => startDelay;

        /// <summary>Đúng nếu tutorial booster hiện đang chạy.</summary>
        public bool IsActive => _active;

        /// <summary>GameBootstrap gọi trước Awake / OnEnable / Start.</summary>
        public void Init(ISaveService save, BoosterBar bar, TutorialView view, TutorialHand hand)
        {
            Cancel();
            _save = save;
            _boosterSave = _save != null ? _save.Get<BoosterSave>(BoosterSave.Key) : null;
            _boosterSave?.EnsureArrays();
            _bar = bar;
            _view = view;
            _hand = hand;
        }

        /// <summary>
        /// Hàm thuần chọn booster kế tiếp cần chạy tutorial ở màn <paramref name="levelIndex"/>:
        /// bỏ qua khi Play-test; chọn booster đã mở khóa, chưa xong tutorial và có màn mở khóa nhỏ nhất;
        /// riêng Chui lỗ không chạy trước màn 3 (chỉ số 2).
        /// </summary>
        public static bool TryPickNextBooster(
            BoosterSave save,
            int levelIndex,
            bool isPlayTest,
            out BoosterType nextBooster)
        {
            nextBooster = BoosterType.Pull;
            if (isPlayTest || save == null)
            {
                return false;
            }

            save.EnsureArrays();
            bool found = false;
            int bestUnlock = int.MaxValue;
            BoosterType bestType = BoosterType.Pull;

            for (int i = 0; i < BoosterRules.Count; i++)
            {
                BoosterType type = (BoosterType)i;
                if (!BoosterRules.IsUnlocked(type, levelIndex))
                {
                    continue;
                }

                if (type == BoosterType.Pull && levelIndex < MinPullTutorialLevelIndex)
                {
                    continue;
                }

                if (save.IsTutorialDone(type))
                {
                    continue;
                }

                int unlockLevel = BoosterRules.UnlockLevelIndex(type);
                if (!found || unlockLevel < bestUnlock)
                {
                    found = true;
                    bestUnlock = unlockLevel;
                    bestType = type;
                }
            }

            if (!found)
            {
                return false;
            }

            nextBooster = bestType;
            return true;
        }

        public bool ShouldPlay(LevelIntroContext context)
        {
            return TryPickNextBooster(_boosterSave, context.LevelIndex, context.IsPlayTest, out _);
        }

        public void Play(LevelIntroContext context, Action onDone)
        {
            Cancel();

            if (!TryPickNextBooster(_boosterSave, context.LevelIndex, context.IsPlayTest, out BoosterType nextBooster))
            {
                onDone?.Invoke();
                return;
            }

            if (_bar == null || _view == null)
            {
                onDone?.Invoke();
                return;
            }

            _target = nextBooster;
            _active = true;
            HoldTimer(true);
            _step = 1;
            _onDone = onDone;

            Subscribe();

            // Bước 1: khóa thao tác bảng, chỉ cho bấm đúng nút booster đang hướng dẫn.
            InputGate.Lock(this);
            GameplayController controller = _bar.Controller;
            if (controller != null && controller.Drag != null)
            {
                controller.Drag.Enabled = false;
            }

            _bar.BeginTutorial(_target);

            // Bật TutorialView trước để đảm bảo dim.canvas hợp lệ rồi mới khoét spotlight quanh nút.
            _view.Show(Step1MessageFor(_target));

            if (_bar.TryGetSlotScreenRect(_target, out Rect btnRect))
            {
                float pad = Mathf.Max(0f, buttonSpotlightPadding);
                Rect hole = Rect.MinMaxRect(
                    btnRect.xMin - pad,
                    btnRect.yMin - pad,
                    btnRect.xMax + pad,
                    btnRect.yMax + pad);
                _holesScratch.Clear();
                _holesScratch.Add(hole);
                _view.ShowDim(_holesScratch);
                // Tắt raycast của lớp tối để nút booster phía dưới nhận được cú chạm (BoosterBar + Drag.Enabled chặn phần còn lại).
                _view.SetDimRaycast(false);
                _hand?.PlayPointScreen(btnRect.center);
            }
            else
            {
                _view.HideDim();
            }
        }

        public void Cancel()
        {
            bool wasStep1 = _step == 1;
            bool wasActive = _active || _onDone != null;

            Unsubscribe();

            if (wasActive)
            {
                if (_view != null)
                {
                    _view.HideDim();
                    _view.Hide();
                }

                _hand?.Stop();
                _bar?.EndTutorial();

                if (wasStep1)
                {
                    RestoreDragIfPlaying();
                }
            }

            InputGate.Unlock(this);
            _active = false;
            HoldTimer(false);
            _step = 0;
            _onDone = null;
        }

        private void OnDisable()
        {
            Cancel();
        }

        private void OnDestroy()
        {
            Cancel();
        }

        private void HandleSelectionEntered(BoosterType type)
        {
            if (!_active || _step != 1 || type != _target)
            {
                return;
            }

            _step = 2;
            InputGate.Unlock(this);

            _view?.HideDim();
            _hand?.Stop();

            if (!TryFindTargetWorld(_target, out Vector3 targetWorld))
            {
                // Không có mục tiêu hợp lệ trên màn hiện tại: bỏ bước 2 và hoàn tất luôn.
                CompleteTutorial();
                return;
            }

            // Bước 2 chỉ còn tay chỉ: banner chọn mục tiêu đã nói việc cần làm, bong bóng sẽ đè lên banner.
            _view?.Hide();
            _hand?.PlayPoint(targetWorld);
        }

        private void HandleBoosterUsed(BoosterType type)
        {
            if (!_active || type != _target)
            {
                return;
            }

            CompleteTutorial();
        }

        private void HandleSelectionCancelled(BoosterType type)
        {
            if (!_active || _step < 2 || type != _target)
            {
                return;
            }

            // Người chơi hủy ở bước 2 vẫn coi như đã xem xong tutorial (không ép).
            CompleteTutorial();
        }

        private void HandleSkipClicked()
        {
            if (!_active)
            {
                return;
            }

            CompleteTutorial();
        }

        private void CompleteTutorial()
        {
            bool wasStep1 = _step == 1;
            BoosterType finishedType = _target;

            Unsubscribe();

            if (_view != null)
            {
                _view.HideDim();
                _view.Hide();
            }

            _hand?.Stop();
            _bar?.EndTutorial();
            InputGate.Unlock(this);

            if (wasStep1)
            {
                RestoreDragIfPlaying();
            }

            _active = false;
            HoldTimer(false);
            _step = 0;

            if (_boosterSave != null)
            {
                _boosterSave.MarkTutorialDone(finishedType);
                _save?.MarkDirty();
            }

            Action callback = _onDone;
            _onDone = null;
            callback?.Invoke();
        }

        private void RestoreDragIfPlaying()
        {
            GameplayController controller = _bar != null ? _bar.Controller : null;
            if (controller != null && controller.IsPlaying && controller.Drag != null && !_bar.IsSelecting)
            {
                controller.Drag.Enabled = true;
            }
        }

        private bool TryFindTargetWorld(BoosterType type, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            GameplayController controller = _bar != null ? _bar.Controller : null;
            if (controller == null)
            {
                return false;
            }

            switch (type)
            {
                case BoosterType.Pull:
                    return TryFindPullTargetWorld(controller, out worldPos);

                case BoosterType.ClearColor:
                    return TryFindClearColorTargetWorld(controller, out worldPos);

                case BoosterType.Hammer:
                    return TryFindHammerTargetWorld(controller, out worldPos);

                default:
                    return false;
            }
        }

        // Timer đếm ngược dừng suốt lúc hướng dẫn booster (GDD 2.3).
        private void HoldTimer(bool hold)
        {
            GameplayController controller = _bar != null ? _bar.Controller : null;
            if (controller != null)
            {
                controller.SetTimerHold(this, hold);
            }
        }

        private static bool TryFindPullTargetWorld(GameplayController controller, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            BoardModel board = controller.Board;
            BoardView boardView = controller.BoardView;
            if (board == null || boardView == null)
            {
                return false;
            }

            if (controller.Tray != null && !controller.Tray.HasSpace)
            {
                return false;
            }

            IReadOnlyList<Gecko> geckos = board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko g = geckos[i];
                if (g == null || g.IsGone || g.Cells.Count == 0)
                {
                    continue;
                }

                GeckoView gv = boardView.GetGeckoView(g.Id);
                if (gv != null && gv.IsExiting)
                {
                    continue;
                }

                if (BoosterRules.TryFindPullTarget(board, g, out _, out _, out _))
                {
                    worldPos = boardView.CellToWorld(g.EndCell(GeckoEnd.Head), BoardView.GeckoY);
                    return true;
                }
            }

            return false;
        }

        private bool TryFindClearColorTargetWorld(GameplayController controller, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            BoardModel board = controller.Board;
            BoardView boardView = controller.BoardView;
            PictureModel picture = controller.Picture;
            PictureView pictureView = controller.PictureView;
            if (board == null || picture == null || pictureView == null)
            {
                return false;
            }

            _colorCountsScratch.Clear();
            IReadOnlyList<Gecko> geckos = board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko g = geckos[i];
                if (!BoosterRules.IsSingleColorGecko(board, g, out int color))
                {
                    continue;
                }

                if (boardView != null)
                {
                    GeckoView gv = boardView.GetGeckoView(g.Id);
                    if (gv != null && gv.IsExiting)
                    {
                        continue;
                    }
                }

                _colorCountsScratch.TryGetValue(color, out int count);
                _colorCountsScratch[color] = count + 1;
            }

            int bestColor = PictureModel.Empty;
            int bestGeckoCount = 0;
            foreach (KeyValuePair<int, int> pair in _colorCountsScratch)
            {
                if (pair.Value <= bestGeckoCount)
                {
                    continue;
                }

                picture.CollectColorCells(pair.Key, _cellsScratch);
                if (_cellsScratch.Count == 0)
                {
                    continue;
                }

                bestColor = pair.Key;
                bestGeckoCount = pair.Value;
            }

            if (bestColor == PictureModel.Empty)
            {
                return false;
            }

            picture.CollectColorCells(bestColor, _cellsScratch);
            if (_cellsScratch.Count == 0)
            {
                return false;
            }

            // Chọn ô gần trọng tâm mảng màu để bàn tay chỉ tự nhiên vào giữa mảng màu trên tranh.
            float sumR = 0f;
            float sumC = 0f;
            for (int i = 0; i < _cellsScratch.Count; i++)
            {
                sumR += _cellsScratch[i].R;
                sumC += _cellsScratch[i].C;
            }

            float avgR = sumR / _cellsScratch.Count;
            float avgC = sumC / _cellsScratch.Count;
            Cell bestCell = _cellsScratch[0];
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _cellsScratch.Count; i++)
            {
                Cell c = _cellsScratch[i];
                float dr = c.R - avgR;
                float dc = c.C - avgC;
                float distSq = (dr * dr) + (dc * dc);
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestCell = c;
                }
            }

            worldPos = pictureView.CellToWorld(bestCell.R, bestCell.C);
            return true;
        }

        private static bool TryFindHammerTargetWorld(GameplayController controller, out Vector3 worldPos)
        {
            worldPos = Vector3.zero;
            BoardModel board = controller.Board;
            BoardView boardView = controller.BoardView;
            if (board == null || boardView == null)
            {
                return false;
            }

            BoardModel probe = board.Clone();

            // 1. Ưu tiên rắn đang bị băng / khóa.
            IReadOnlyList<Gecko> geckos = board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko g = geckos[i];
                if (g == null || g.IsGone || g.Cells.Count == 0)
                {
                    continue;
                }

                GeckoView gv = boardView.GetGeckoView(g.Id);
                if (gv != null && gv.IsExiting)
                {
                    continue;
                }

                for (int c = 0; c < g.Cells.Count; c++)
                {
                    if (probe.TryHammer(g.Cells[c]))
                    {
                        worldPos = boardView.CellToWorld(g.Cells[c], BoardView.GeckoY);
                        return true;
                    }
                }
            }

            // 2. Sau đó tìm ô đá chưa vỡ.
            if (board.TryGetMechanic(out RockMechanic rocks))
            {
                IReadOnlyList<RockState> list = rocks.Rocks;
                for (int i = 0; i < list.Count; i++)
                {
                    if (!list[i].IsBroken)
                    {
                        worldPos = boardView.CellToWorld(list[i].Cell, BoardView.TileY);
                        return true;
                    }
                }
            }

            // 3. Dự phòng: lỗ đóng băng.
            IReadOnlyList<Hole> holes = board.Holes;
            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                if (hole != null && !hole.IsGone && probe.TryHammer(hole.Cell))
                {
                    worldPos = boardView.CellToWorld(hole.Cell, BoardView.HoleY);
                    return true;
                }
            }

            return false;
        }

        private static string Step1MessageFor(BoosterType type)
        {
            switch (type)
            {
                case BoosterType.Pull:
                    return "Rắn bị kẹt? Dùng Chui lỗ để đưa nó thẳng vào lỗ!";
                case BoosterType.ClearColor:
                    return "Xóa màu: chọn 1 màu trên tranh, mọi rắn màu đó biến mất!";
                case BoosterType.Hammer:
                    return "Búa phá băng, đá và khóa!";
                default:
                    return string.Empty;
            }
        }

        private void Subscribe()
        {
            if (_subscribed)
            {
                return;
            }

            if (_bar != null)
            {
                _bar.SelectionEntered += HandleSelectionEntered;
                _bar.SelectionCancelled += HandleSelectionCancelled;
                _bar.BoosterUsed += HandleBoosterUsed;
            }

            if (_view != null)
            {
                _view.SkipClicked += HandleSkipClicked;
            }

            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
            {
                return;
            }

            if (_bar != null)
            {
                _bar.SelectionEntered -= HandleSelectionEntered;
                _bar.SelectionCancelled -= HandleSelectionCancelled;
                _bar.BoosterUsed -= HandleBoosterUsed;
            }

            if (_view != null)
            {
                _view.SkipClicked -= HandleSkipClicked;
            }

            _subscribed = false;
        }
    }
}
