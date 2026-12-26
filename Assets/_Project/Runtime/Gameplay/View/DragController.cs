using System;
using System.Collections.Generic;
using SnackyGo.Core.Foundation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Điều khiển thao tác chạm / kéo tắc kè trên bảng bằng Input System (chuột trong Editor và cảm ứng trên thiết bị).
    /// Tôn trọng <see cref="InputGate.IsLocked"/> và cờ <see cref="Enabled"/>; không cấp phát bộ nhớ mỗi frame.
    /// </summary>
    public class DragController : MonoBehaviour
    {
        private const int MaxStepsPerFrame = 5;

        /// <summary>Đường vòng tối đa (ô) khi tự tìm đường tới ô ngón tay chỉ.</summary>
        private const int MaxPathLength = 24;

        /// <summary>
        /// Tốc độ bò tối đa khi kéo (ô / giây). Góp ý: 20 (Gecko Out) thấy trễ, 30 thấy nhanh và giật → 24.
        /// Ngân sách bước tích lũy theo thời gian, giữ dự trữ nhỏ để kéo nhanh vẫn bám sát tay.
        /// </summary>
        public const float StepsPerSecond = 24f;

        private const float MaxStepBudget = 2f;

        /// <summary>Khi đang bò theo đường tới ô xa, đầu nhắm về ô kế tiếp trên đường một đoạn bằng tỉ lệ này của 1 ô.</summary>
        private const float PathAimLead = 0.5f;

        /// <summary>Đầu được kéo đi tối đa bao nhiêu ô về phía ô kế bên đi được (nửa ô = ranh giới ô, qua nữa thì model bước).</summary>
        private const float OpenLimit = 0.5f;

        /// <summary>Đầu được nhích tối đa bao nhiêu ô về phía bị chặn (không xuyên tường / tắc kè khác).</summary>
        private const float BlockedWiggle = 0.12f;

        /// <summary>Vùng nhận lỗ nở thêm bấy nhiêu ô ra 4 hướng (0.5 = nửa ô) để thả hụt vẫn ăn.</summary>
        private const float HoleReach = 0.5f;
        private static readonly (int r, int c)[] HoleNeighborDeltas = { (-1, 0), (1, 0), (0, -1), (0, 1) };

        [SerializeField] private Camera cam;

        private BoardModel _board;
        private BoardView _boardView;
        private bool _enabled = true;

        private Gecko _dragGecko;

        // Thiết bị bắt đầu kéo: thả tay trên thiết bị này thì phải kết thúc kéo, không lấy trạng thái thiết bị khác thay vào.
        private InputDevice _dragDevice;
        private GeckoEnd _dragEnd;
        private bool _hasReportedBlockCell;
        private Cell _lastReportedBlockCell;
        private StepBlock _lastReportedBlockReason;
        private readonly DragPathfinder _pathfinder = new DragPathfinder();
        private Vector3 _lastFingerWorld;
        private Vector3 _fingerMoveDir;
        private float _stepBudget;

        /// <summary>Cho phép hoặc tạm tắt nhận thao tác kéo thả của controller.</summary>
        public bool Enabled
        {
            get => _enabled;
            set
            {
                _enabled = value;
                if (!_enabled && _dragGecko != null)
                {
                    EndDrag();
                }
            }
        }

        /// <summary>
        /// Bộ lọc giới hạn tắc kè được phép nắm kéo (ví dụ trong tutorial chỉ cho kéo đúng 1 con).
        /// <c>null</c> = cho phép kéo mọi tắc kè hợp lệ. Chạm con bị lọc sẽ rung nhẹ và không hiện toast.
        /// </summary>
        public Func<Gecko, bool> CanGrab { get; set; }

        /// <summary>Đúng khi người chơi đang giữ và kéo một con tắc kè.</summary>
        public bool IsDragging => _dragGecko != null;

        /// <summary>Hàm thuần kiểm tra tắc kè <paramref name="gecko"/> có vượt qua bộ lọc <paramref name="filter"/> hay không.</summary>
        public static bool IsGrabAllowed(Gecko gecko, Func<Gecko, bool> filter)
        {
            if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
            {
                return false;
            }

            return filter == null || filter(gecko);
        }

        /// <summary>Phát ra khi người chơi chạm và nắm được một tắc kè.</summary>
        public event Action<Gecko> Grabbed;

        /// <summary>Phát ra khi bước kéo bị chặn bởi lỗ / khay / cơ chế (một lần cho mỗi ô đích bị chặn).</summary>
        public event Action<Gecko, StepBlock> Blocked;

        /// <summary>Phát ra khi thao tác kéo kết thúc (thả tay, vào lỗ hoặc bị khóa input).</summary>
        public event Action<Gecko> DragEnded;

        /// <summary>Phát ra sau mỗi bước di chuyển hợp lệ (kể cả bước đi vào lỗ).</summary>
        public event Action<Gecko> Moved;

        /// <summary>Gán model bảng, view bảng và camera cho controller.</summary>
        public void Init(BoardModel board, BoardView boardView, Camera cam)
        {
            if (_dragGecko != null)
            {
                CancelDragSilently();
            }

            _board = board;
            _boardView = boardView;

            if (cam != null)
            {
                this.cam = cam;
            }
        }

        /// <summary>Hủy thao tác kéo đang dở (không phát <see cref="DragEnded"/>) khi mở popup che màn chơi.</summary>
        public void CancelDrag()
        {
            if (_dragGecko != null)
            {
                CancelDragSilently();
            }
        }

        private void OnDisable()
        {
            if (_dragGecko != null)
            {
                EndDrag();
            }
        }

        private void Update()
        {
            if (!_enabled || InputGate.IsLocked)
            {
                if (_dragGecko != null)
                {
                    EndDrag();
                }

                return;
            }

            if (_board == null || _boardView == null || cam == null)
            {
                return;
            }

            if (!TryReadPointer(out Vector2 screenPos, out bool isDown, out bool isHeld, out bool isUp, out InputDevice device))
            {
                if (_dragGecko != null)
                {
                    EndDrag();
                }

                return;
            }

            if (isDown)
            {
                if (_dragGecko != null)
                {
                    EndDrag();
                }

                _dragDevice = device;
                TryBeginDrag(screenPos);
                return;
            }

            if (_dragGecko != null)
            {
                // Simulator / máy có cả cảm ứng lẫn chuột: cảm ứng thả rồi mà chuột còn báo giữ thì kéo bị kẹt.
                if (isUp || !isHeld || device != _dragDevice)
                {
                    EndDrag();
                    return;
                }

                UpdateDrag(screenPos);
            }
        }

        private void TryBeginDrag(Vector2 screenPos)
        {
            if (!TryScreenToBoardPlane(screenPos, out Vector3 worldPoint))
            {
                return;
            }

            if (!_boardView.TryWorldToCell(worldPoint, out Cell touchedCell))
            {
                return;
            }

            int geckoId = _board.GeckoIdAt(touchedCell);
            if (geckoId < 0 || geckoId >= _board.Geckos.Count)
            {
                TryBeginRemoteDrag(screenPos, worldPoint, touchedCell);
                return;
            }

            Gecko gecko = _board.Geckos[geckoId];
            if (gecko == null || gecko.IsGone || gecko.Cells.Count == 0)
            {
                return;
            }

            if (!IsGrabAllowed(gecko, CanGrab))
            {
                GeckoView filteredView = _boardView.GetGeckoView(gecko.Id);
                if (filteredView != null)
                {
                    filteredView.Shake();
                }

                return;
            }

            StepBlock moveBlock = _board.GetMoveBlock(gecko);
            if (moveBlock != StepBlock.None)
            {
                GeckoView lockedView = _boardView.GetGeckoView(gecko.Id);
                if (lockedView != null)
                {
                    lockedView.Shake();
                }

                Blocked?.Invoke(gecko, moveBlock);
                return;
            }

            GeckoView view = _boardView.GetGeckoView(gecko.Id);
            if (view != null && view.IsExiting)
            {
                return;
            }

            int touchedIndex = FindCellIndex(gecko.Cells, touchedCell);
            if (touchedIndex < 0)
            {
                return;
            }

            // Nửa thân gần đầu (< Count / 2) kéo đầu; nửa còn lại kéo đuôi (GDD 3.3).
            _dragEnd = touchedIndex < (gecko.Cells.Count * 0.5f) ? GeckoEnd.Head : GeckoEnd.Tail;
            StartDragSession(gecko, _dragEnd, worldPoint, view);
        }

        private void StartDragSession(Gecko gecko, GeckoEnd end, Vector3 worldPoint, GeckoView view)
        {
            _dragEnd = end;
            _dragGecko = gecko;
            _lastFingerWorld = worldPoint;
            _fingerMoveDir = Vector3.zero;
            _stepBudget = 1f;
            _hasReportedBlockCell = false;

            if (view != null)
            {
                view.Lift(true, _dragEnd);
                view.BeginDrag(_dragEnd);
            }

            _boardView.SetHighlightedGecko(gecko);

            Grabbed?.Invoke(gecko);
        }

        /// <summary>
        /// Khi chạm vào ô trống hoặc ô lỗ: tìm con tắc kè hợp lệ có đường đi ngắn nhất trên toàn bảng tới ô đó
        /// (ưu tiên đầu nếu cùng độ dài) rồi bắt đầu kéo con đó về phía ngón tay.
        /// </summary>
        private void TryBeginRemoteDrag(Vector2 screenPos, Vector3 worldPoint, Cell touchedCell)
        {
            if (_board.IsWall(touchedCell))
            {
                return;
            }

            IReadOnlyList<IBoardMechanic> mechanics = _board.Mechanics;
            for (int i = 0; i < mechanics.Count; i++)
            {
                if (mechanics[i].IsCellBlocked(_board, touchedCell))
                {
                    return;
                }
            }

            int holeId = _board.HoleIdAt(touchedCell);
            Hole targetHole = holeId >= 0 && holeId < _board.Holes.Count ? _board.Holes[holeId] : null;
            bool isActiveHole = targetHole != null && !targetHole.IsGone;
            if (isActiveHole)
            {
                if (!_board.IsHoleOpen(targetHole))
                {
                    return;
                }

                if (_board.HasTraySpace != null && !_board.HasTraySpace())
                {
                    TryPlayHoleReject(touchedCell, StepBlock.TrayFull);
                    Blocked?.Invoke(null, StepBlock.TrayFull);
                    return;
                }
            }

            int boardMaxPath = Mathf.Max(MaxPathLength, _board.Rows * _board.Cols);
            Gecko bestGecko = null;
            GeckoEnd bestEnd = GeckoEnd.Head;
            int bestDist = int.MaxValue;
            GeckoView bestView = null;

            IReadOnlyList<Gecko> geckos = _board.Geckos;
            for (int i = 0; i < geckos.Count; i++)
            {
                Gecko candidate = geckos[i];
                if (!IsGrabAllowed(candidate, CanGrab) || _board.GetMoveBlock(candidate) != StepBlock.None)
                {
                    continue;
                }

                GeckoView view = _boardView.GetGeckoView(candidate.Id);
                if (view != null && view.IsExiting)
                {
                    continue;
                }

                int endCount = candidate.Cells.Count > 1 ? 2 : 1;
                for (int e = 0; e < endCount; e++)
                {
                    GeckoEnd end = e == 0 ? GeckoEnd.Head : GeckoEnd.Tail;
                    if (isActiveHole
                        && (targetHole.CurrentColor != candidate.EndColor(end) || !_board.CanExit(candidate, end)))
                    {
                        continue;
                    }

                    int limit = bestGecko != null ? bestDist : boardMaxPath;
                    if (!_pathfinder.TryGetPathLength(_board, candidate, end, touchedCell, limit, out int dist))
                    {
                        continue;
                    }

                    bool isBetter = bestGecko == null
                        || dist < bestDist
                        || (dist == bestDist && end == GeckoEnd.Head && bestEnd == GeckoEnd.Tail);
                    if (isBetter)
                    {
                        bestGecko = candidate;
                        bestEnd = end;
                        bestDist = dist;
                        bestView = view;
                    }
                }
            }

            if (bestGecko == null)
            {
                return;
            }

            StartDragSession(bestGecko, bestEnd, worldPoint, bestView);
            UpdateDrag(screenPos);
        }

        private void UpdateDrag(Vector2 screenPos)
        {
            if (_dragGecko.IsGone || _dragGecko.Cells.Count == 0 || !_board.CanMove(_dragGecko))
            {
                EndDrag();
                return;
            }

            if (!TryScreenToBoardPlane(screenPos, out Vector3 worldPoint))
            {
                return;
            }

            if (!_boardView.TryWorldToClampedCell(worldPoint, out Cell target))
            {
                return;
            }

            target = SnapToNearbyHole(target, worldPoint);

            // Hướng tay tính trong mặt phẳng bảng (bảng nghiêng theo camera).
            Vector3 fingerDelta = _boardView.WorldToContainerLocal(worldPoint) - _boardView.WorldToContainerLocal(_lastFingerWorld);
            fingerDelta.y = 0f;
            if (fingerDelta.sqrMagnitude > 1e-6f)
            {
                _fingerMoveDir = fingerDelta.normalized;
            }

            _lastFingerWorld = worldPoint;

            _stepBudget =Mathf.Min(_stepBudget + (Time.deltaTime * StepsPerSecond), MaxStepBudget);

            int steps = 0;
            while (steps < MaxStepsPerFrame && _stepBudget >= 1f)
            {
                if (_dragGecko.IsGone || _dragGecko.Cells.Count == 0)
                {
                    EndDrag();
                    return;
                }

                Cell currentEnd = _dragGecko.EndCell(_dragEnd);
                if (currentEnd == target)
                {
                    _hasReportedBlockCell = false;
                    break;
                }

                // Như Gecko Out: ô ngón tay chỉ tới được (kể cả phải vòng qua vật cản) thì đi theo đường ngắn nhất;
                // trong các đường ngắn nhất chọn đường bám đường thẳng tới ngón tay (đi chéo bậc thang, không chữ L).
                int maxPath = Mathf.Max(MaxPathLength, _board.Rows * _board.Cols);
                FingerCellCoords(currentEnd, worldPoint, out float aimR, out float aimC);
                if (_pathfinder.TryFirstStep(_board, _dragGecko, _dragEnd, target, maxPath, aimR, aimC, out Cell pathNext))
                {
                    StepResult pathResult = _board.TryStep(_dragGecko, _dragEnd, pathNext);
                    if (pathResult.Ok)
                    {
                        _hasReportedBlockCell = false;
                        steps++;
                        _stepBudget -= 1f;
                        Moved?.Invoke(_dragGecko);

                        if (pathResult.EntersHole)
                        {
                            EndDrag();
                            return;
                        }

                        continue;
                    }
                }

                int dr = target.R - currentEnd.R;
                int dc = target.C - currentEnd.C;

                Cell primaryNext;
                Cell secondaryNext;
                bool hasSecondary;

                if (Mathf.Abs(dr) >= Mathf.Abs(dc))
                {
                    primaryNext = new Cell(currentEnd.R + (dr > 0 ? 1 : -1), currentEnd.C);
                    hasSecondary = dc != 0;
                    secondaryNext = hasSecondary
                        ? new Cell(currentEnd.R, currentEnd.C + (dc > 0 ? 1 : -1))
                        : default;
                }
                else
                {
                    primaryNext = new Cell(currentEnd.R, currentEnd.C + (dc > 0 ? 1 : -1));
                    hasSecondary = dr != 0;
                    secondaryNext = hasSecondary
                        ? new Cell(currentEnd.R + (dr > 0 ? 1 : -1), currentEnd.C)
                        : default;
                }

                // Kéo đầu (hoặc đuôi) ngược vào ô cổ → cả con đi lùi: bước bằng đầu bên kia (giống Gecko Out).
                if (TryGetNeck(out Cell neckCell) && primaryNext == neckCell)
                {
                    int reverse = TryReverseStep(target);
                    if (reverse > 0)
                    {
                        _hasReportedBlockCell = false;
                        steps++;
                        _stepBudget -= 1f;
                        Moved?.Invoke(_dragGecko);
                        if (reverse == 2)
                        {
                            EndDrag();
                            return;
                        }

                        continue;
                    }

                    break;
                }

                // Chỉ cho chui vào lỗ khi ô ngón tay đang chỉ (target) chính là ô lỗ đó.
                bool skipPrimaryHole = IsNonTargetHole(primaryNext, target);
                StepResult primaryResult = skipPrimaryHole
                    ? default
                    : _board.TryStep(_dragGecko, _dragEnd, primaryNext);
                if (primaryResult.Ok)
                {
                    _hasReportedBlockCell = false;
                    steps++;
                    _stepBudget -= 1f;
                    Moved?.Invoke(_dragGecko);

                    if (primaryResult.EntersHole)
                    {
                        EndDrag();
                        return;
                    }

                    continue;
                }

                StepResult secondaryResult = default;
                bool skipSecondaryHole = hasSecondary && IsNonTargetHole(secondaryNext, target);
                if (hasSecondary && !skipSecondaryHole)
                {
                    secondaryResult = _board.TryStep(_dragGecko, _dragEnd, secondaryNext);
                    if (secondaryResult.Ok)
                    {
                        _hasReportedBlockCell = false;
                        steps++;
                        _stepBudget -= 1f;
                        Moved?.Invoke(_dragGecko);

                        if (secondaryResult.EntersHole)
                        {
                            EndDrag();
                            return;
                        }

                        continue;
                    }
                }

                // Cả hai hướng (hoặc hướng duy nhất) đều bị chặn.
                StepBlock reportReason = StepBlock.None;
                Cell reportCell = default;

                if (IsReportableBlock(primaryResult.Block))
                {
                    reportReason = primaryResult.Block;
                    reportCell = primaryNext;
                }
                else if (hasSecondary && IsReportableBlock(secondaryResult.Block))
                {
                    reportReason = secondaryResult.Block;
                    reportCell = secondaryNext;
                }

                if (reportReason != StepBlock.None)
                {
                    if (!_hasReportedBlockCell
                        || _lastReportedBlockCell != reportCell
                        || _lastReportedBlockReason != reportReason)
                    {
                        _hasReportedBlockCell = true;
                        _lastReportedBlockCell = reportCell;
                        _lastReportedBlockReason = reportReason;

                        GeckoView view = _boardView.GetGeckoView(_dragGecko.Id);
                        if (view != null)
                        {
                            view.Shake();
                        }

                        TryPlayHoleReject(reportCell, reportReason);
                        Blocked?.Invoke(_dragGecko, reportReason);
                    }
                }

                break;
            }

            UpdateViewDrag(AimPoint(worldPoint, target));
        }

        /// <summary>
        /// Điểm đầu nhắm tới: ngón tay nếu đầu đã ở ô ngón tay (hoặc kế bên); đang bò theo đường tới ô xa thì nhắm về ô kế tiếp
        /// trên đường để đầu bò lần lượt từng ô theo đường, không cắt ngang qua vật cản.
        /// </summary>
        private Vector3 AimPoint(Vector3 worldPoint, Cell target)
        {
            if (_dragGecko == null || _dragGecko.IsGone || _dragGecko.Cells.Count == 0)
            {
                return worldPoint;
            }

            Cell endCell = _dragGecko.EndCell(_dragEnd);
            int manhattan = Mathf.Abs(target.R - endCell.R) + Mathf.Abs(target.C - endCell.C);
            if (manhattan <= 1)
            {
                return worldPoint;
            }

            int maxPath = Mathf.Max(MaxPathLength, _board.Rows * _board.Cols);
            FingerCellCoords(endCell, worldPoint, out float aimR, out float aimC);
            if (_pathfinder.TryFirstStep(_board, _dragGecko, _dragEnd, target, maxPath, aimR, aimC, out Cell next))
            {
                Vector3 endWorld = _boardView.CellToWorld(endCell);
                Vector3 nextWorld = _boardView.CellToWorld(next);
                return endWorld + ((nextWorld - endWorld) * PathAimLead);
            }

            return worldPoint;
        }

        /// <summary>Vị trí ngón tay đổi sang tọa độ ô dạng số thực (hàng tăng theo -Z), lấy ô <paramref name="reference"/> làm mốc.</summary>
        /// <summary>
        /// Ngón tay thả hụt sát lỗ: nếu ngón tay nằm trong vùng lỗ nở thêm <see cref="HoleReach"/> ô về 4 hướng
        /// (hình dấu cộng) thì coi như đang chỉ vào lỗ, miễn lỗ đó mở và đúng màu đầu / đuôi đang kéo.
        /// </summary>
        private Cell SnapToNearbyHole(Cell target, Vector3 worldPoint)
        {
            if (_board.HoleIdAt(target) >= 0)
            {
                return target;
            }

            for (int i = 0; i < HoleNeighborDeltas.Length; i++)
            {
                Cell hole = new Cell(target.R + HoleNeighborDeltas[i].r, target.C + HoleNeighborDeltas[i].c);
                if (!_board.InBounds(hole))
                {
                    continue;
                }

                int holeId = _board.HoleIdAt(hole);
                Hole h = holeId >= 0 && holeId < _board.Holes.Count ? _board.Holes[holeId] : null;
                if (h == null || h.IsGone || !_board.IsHoleOpen(h) || h.CurrentColor != _dragGecko.EndColor(_dragEnd))
                {
                    continue;
                }

                FingerCellCoords(hole, worldPoint, out float fr, out float fc);
                float dr = Mathf.Abs(fr - hole.R);
                float dc = Mathf.Abs(fc - hole.C);
                bool inPlus = (dr <= 0.5f + HoleReach && dc <= 0.5f) || (dc <= 0.5f + HoleReach && dr <= 0.5f);
                if (inPlus)
                {
                    return hole;
                }
            }

            return target;
        }

        private void FingerCellCoords(Cell reference, Vector3 worldPoint, out float r, out float c)
        {
            Vector3 refLocal = _boardView.CellToBoard(reference);
            Vector3 fingerLocal = _boardView.WorldToContainerLocal(worldPoint);
            float size = _boardView.CellSize > 1e-5f ? _boardView.CellSize : 1f;
            c = reference.C + ((fingerLocal.x - refLocal.x) / size);
            r = reference.R - ((fingerLocal.z - refLocal.z) / size);
        }

        /// <summary>
        /// Cho đầu / đuôi đang kéo bám ngón tay tự do theo 2 chiều (giống Gecko Out). Mỗi hướng quanh tâm ô đầu hiện tại được đi tối đa
        /// nửa ô (tới ranh giới ô) nếu ô kế bên đi được hoặc là ô thân vừa rời; bị chặn (tường, tắc kè khác, lỗ khác màu, khay đầy…)
        /// thì chỉ nhích <see cref="BlockedWiggle"/> ô để không xuyên vật cản.
        /// </summary>
        private void UpdateViewDrag(Vector3 worldPoint)
        {
            if (_dragGecko == null || _dragGecko.IsGone || _dragGecko.Cells.Count == 0)
            {
                return;
            }

            GeckoView view = _boardView.GetGeckoView(_dragGecko.Id);
            if (view == null || view.IsExiting)
            {
                return;
            }

            Cell endCell = _dragGecko.EndCell(_dragEnd);
            float limitN = DirectionLimit(endCell, -1, 0);
            float limitE = DirectionLimit(endCell, 0, 1);
            float limitS = DirectionLimit(endCell, 1, 0);
            float limitW = DirectionLimit(endCell, 0, -1);
            view.UpdateDrag(worldPoint, limitN, limitE, limitS, limitW);
        }

        private float DirectionLimit(Cell endCell, int dr, int dc)
        {
            Cell next = new Cell(endCell.R + dr, endCell.C + dc);
            List<Cell> cells = _dragGecko.Cells;
            if (cells.Count >= 2)
            {
                Cell neck = _dragEnd == GeckoEnd.Head ? cells[1] : cells[cells.Count - 2];
                if (next == neck)
                {
                    return CanReverse() ? OpenLimit : BlockedWiggle;
                }
            }

            return _board.CheckStep(_dragGecko, _dragEnd, next).Ok ? OpenLimit : BlockedWiggle;
        }

        private bool IsNonTargetHole(Cell cell, Cell target)
        {
            return cell != target && _board.InBounds(cell) && _board.HoleIdAt(cell) >= 0;
        }

        private bool TryGetNeck(out Cell neck)
        {
            List<Cell> cells = _dragGecko.Cells;
            if (cells.Count < 2)
            {
                neck = default;
                return false;
            }

            neck = _dragEnd == GeckoEnd.Head ? cells[1] : cells[cells.Count - 2];
            return true;
        }

        /// <summary>Đầu bên kia (đầu không bị kéo) của tắc kè đang kéo.</summary>
        private GeckoEnd OtherEnd => _dragEnd == GeckoEnd.Head ? GeckoEnd.Tail : GeckoEnd.Head;

        /// <summary>
        /// Đi lùi 1 ô: đầu bên kia bước sang ô trống kề nó. Ưu tiên đi thẳng theo hướng thân, sau đó tới hướng ngón tay đang
        /// di chuyển. Trả về 0 nếu không đi được, 1 nếu đi được, 2 nếu đầu bên kia vừa chui vào lỗ.
        /// </summary>
        private int TryReverseStep(Cell target)
        {
            List<Cell> cells = _dragGecko.Cells;
            int n = cells.Count;
            if (n < 2)
            {
                return 0;
            }

            GeckoEnd other = OtherEnd;
            Cell farEnd = _dragGecko.EndCell(other);
            Cell farNeck = other == GeckoEnd.Head ? cells[1] : cells[n - 2];
            int straightR = farEnd.R - farNeck.R;
            int straightC = farEnd.C - farNeck.C;

            // Hướng tay theo hàng / cột (hàng tăng theo -Z).
            float fingerC = _fingerMoveDir.x;
            float fingerR = -_fingerMoveDir.z;

            Cell best = default;
            float bestScore = float.NegativeInfinity;
            bool found = false;
            StepBlock lastBlock = StepBlock.None;
            Cell lastBlockedCell = default;

            for (int d = 0; d < 4; d++)
            {
                int dr = d == 0 ? -1 : d == 2 ? 1 : 0;
                int dc = d == 1 ? 1 : d == 3 ? -1 : 0;
                Cell candidate = new Cell(farEnd.R + dr, farEnd.C + dc);
                if (candidate == farNeck || IsNonTargetHole(candidate, target))
                {
                    continue;
                }

                StepResult check = _board.CheckStep(_dragGecko, other, candidate);
                if (!check.Ok)
                {
                    if (IsReportableBlock(check.Block))
                    {
                        lastBlock = check.Block;
                        lastBlockedCell = candidate;
                    }

                    continue;
                }

                float score = (2f * ((dr * straightR) + (dc * straightC))) + (dr * fingerR) + (dc * fingerC);
                if (!found || score > bestScore)
                {
                    best = candidate;
                    bestScore = score;
                    found = true;
                }
            }

            if (!found)
            {
                if (lastBlock != StepBlock.None && (!_hasReportedBlockCell || _lastReportedBlockCell != lastBlockedCell))
                {
                    _hasReportedBlockCell = true;
                    _lastReportedBlockCell = lastBlockedCell;
                    _lastReportedBlockReason = lastBlock;
                    GeckoView view = _boardView.GetGeckoView(_dragGecko.Id);
                    if (view != null)
                    {
                        view.Shake();
                    }

                    TryPlayHoleReject(lastBlockedCell, lastBlock);
                    Blocked?.Invoke(_dragGecko, lastBlock);
                }

                return 0;
            }

            StepResult result = _board.TryStep(_dragGecko, other, best);
            if (!result.Ok)
            {
                return 0;
            }

            return result.EntersHole ? 2 : 1;
        }

        /// <summary>Đầu bên kia còn ô để đi lùi không (dùng để cho phép đầu được kéo lùi về phía cổ).</summary>
        private bool CanReverse()
        {
            List<Cell> cells = _dragGecko.Cells;
            int n = cells.Count;
            if (n < 2)
            {
                return false;
            }

            GeckoEnd other = OtherEnd;
            Cell farEnd = _dragGecko.EndCell(other);
            Cell farNeck = other == GeckoEnd.Head ? cells[1] : cells[n - 2];
            for (int d = 0; d < 4; d++)
            {
                int dr = d == 0 ? -1 : d == 2 ? 1 : 0;
                int dc = d == 1 ? 1 : d == 3 ? -1 : 0;
                Cell candidate = new Cell(farEnd.R + dr, farEnd.C + dc);
                if (candidate != farNeck
                    && (!_board.InBounds(candidate) || _board.HoleIdAt(candidate) < 0)
                    && _board.CheckStep(_dragGecko, other, candidate).Ok)
                {
                    return true;
                }
            }

            return false;
        }

        private void EndDrag()
        {
            Gecko released = _dragGecko;
            _dragGecko = null;
            _hasReportedBlockCell = false;

            if (released == null)
            {
                return;
            }

            if (_boardView != null)
            {
                _boardView.SetHighlightedGecko(null);

                GeckoView view = _boardView.GetGeckoView(released.Id);
                if (view != null)
                {
                    view.EndDrag();
                    view.Lift(false);
                }
            }

            DragEnded?.Invoke(released);
        }

        private void CancelDragSilently()
        {
            Gecko released = _dragGecko;
            _dragGecko = null;
            _hasReportedBlockCell = false;

            if (released != null && _boardView != null)
            {
                _boardView.SetHighlightedGecko(null);
                GeckoView view = _boardView.GetGeckoView(released.Id);
                if (view != null)
                {
                    view.EndDrag();
                    view.Lift(false);
                }
            }
        }

        private bool TryScreenToBoardPlane(Vector2 screenPos, out Vector3 worldPoint)
        {
            // Bắt ở độ cao khớp tắc kè (camera nghiêng sẽ lệch sang hàng kế nếu bắt ở sàn), trả về điểm trên sàn bảng.
            return _boardView.TryScreenToBoard(cam, screenPos, BoardView.GeckoY, out worldPoint);
        }

        private static bool TryReadPointer(
            out Vector2 screenPos,
            out bool isDown,
            out bool isHeld,
            out bool isUp,
            out InputDevice device)
        {
            Touchscreen touchscreen = Touchscreen.current;
            if (touchscreen != null)
            {
                TouchControl touch = touchscreen.primaryTouch;
                ButtonControl press = touch.press;
                if (press.wasPressedThisFrame || press.isPressed || press.wasReleasedThisFrame)
                {
                    screenPos = touch.position.ReadValue();
                    device = touchscreen;
                    isDown = press.wasPressedThisFrame;
                    isHeld = press.isPressed;
                    isUp = press.wasReleasedThisFrame;
                    return true;
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                ButtonControl left = mouse.leftButton;
                if (left.wasPressedThisFrame || left.isPressed || left.wasReleasedThisFrame)
                {
                    screenPos = mouse.position.ReadValue();
                    device = mouse;
                    isDown = left.wasPressedThisFrame;
                    isHeld = left.isPressed;
                    isUp = left.wasReleasedThisFrame;
                    return true;
                }
            }

            Pointer pointer = Pointer.current;
            if (pointer != null)
            {
                ButtonControl press = pointer.press;
                if (press.wasPressedThisFrame || press.isPressed || press.wasReleasedThisFrame)
                {
                    screenPos = pointer.position.ReadValue();
                    device = pointer;
                    isDown = press.wasPressedThisFrame;
                    isHeld = press.isPressed;
                    isUp = press.wasReleasedThisFrame;
                    return true;
                }
            }

            screenPos = default;
            device = null;
            isDown = false;
            isHeld = false;
            isUp = false;
            return false;
        }

        private static int FindCellIndex(List<Cell> cells, Cell target)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == target)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsReportableBlock(StepBlock block)
        {
            return block != StepBlock.None
                && block != StepBlock.Self
                && block != StepBlock.Occupied
                && block != StepBlock.Wall
                && block != StepBlock.OutOfBounds
                && block != StepBlock.NotAdjacent;
        }

        private void TryPlayHoleReject(Cell cell, StepBlock reason)
        {
            if (reason != StepBlock.HoleWrongColor
                && reason != StepBlock.TrayFull
                && reason != StepBlock.HoleClosed
                && reason != StepBlock.HoleFrozen)
            {
                return;
            }

            bool isTrayFull = reason == StepBlock.TrayFull;
            HoleView holeView = _boardView.GetHoleViewAt(cell);
            if (holeView != null)
            {
                holeView.PlayReject(isTrayFull);
            }

            if (isTrayFull && _dragGecko != null)
            {
                GeckoView geckoView = _boardView.GetGeckoView(_dragGecko.Id);
                geckoView?.PlayTrayFullReject();
            }
        }
    }
}
