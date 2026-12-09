using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Trạng thái chỉ đọc của một viên đá có số trên bảng.</summary>
    public readonly struct RockState
    {
        /// <summary>Tọa độ ô đặt đá.</summary>
        public readonly Cell Cell;

        /// <summary>Số lượt còn lại trước khi đá vỡ (0 nghĩa là đã vỡ).</summary>
        public readonly int Count;

        /// <summary>Đúng nếu đá đã vỡ và không còn chặn ô.</summary>
        public bool IsBroken => Count <= 0;

        /// <summary>Khởi tạo trạng thái một viên đá tại <paramref name="cell"/> với số lượt <paramref name="count"/>.</summary>
        public RockState(Cell cell, int count)
        {
            Cell = cell;
            Count = count > 0 ? count : 0;
        }
    }

    /// <summary>
    /// Cơ chế đá có số (GDD mục 5.2): vật cản 1×1 chặn đường khi số lượt N > 0.
    /// Mỗi lượt giảm N đi 1; khi N về 0 thì đá vỡ và ô trở thành trống.
    /// </summary>
    public sealed class RockMechanic : BoardMechanicBase
    {
        private readonly List<RockState> _rocks;

        /// <summary>Danh sách toàn bộ viên đá trên bảng theo thứ tự đã thêm.</summary>
        public IReadOnlyList<RockState> Rocks => _rocks;

        /// <summary>Phát ra sau mỗi lượt khi số đếm của viên đá tại chỉ số <c>rockIndex</c> giảm (kể cả lúc vỡ về 0).</summary>
        public event Action<int> Changed;

        /// <summary>Khởi tạo cơ chế đá có số trống.</summary>
        public RockMechanic()
        {
            _rocks = new List<RockState>();
        }

        private RockMechanic(List<RockState> rocks)
        {
            _rocks = rocks;
        }

        /// <summary>Thêm một viên đá tại ô <paramref name="cell"/> với số lượt <paramref name="n"/>.</summary>
        public void AddRock(Cell cell, int n)
        {
            _rocks.Add(new RockState(cell, n));
        }

        /// <inheritdoc />
        public override bool IsCellBlocked(BoardModel board, Cell cell)
        {
            for (int i = 0; i < _rocks.Count; i++)
            {
                RockState rock = _rocks[i];
                if (!rock.IsBroken && rock.Cell == cell)
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public override void OnTurn(BoardModel board)
        {
            for (int i = 0; i < _rocks.Count; i++)
            {
                RockState rock = _rocks[i];
                if (rock.IsBroken)
                {
                    continue;
                }

                _rocks[i] = new RockState(rock.Cell, rock.Count - 1);
                Changed?.Invoke(i);
            }
        }

        /// <inheritdoc />
        public override bool TryHammer(BoardModel board, Cell cell)
        {
            for (int i = 0; i < _rocks.Count; i++)
            {
                RockState rock = _rocks[i];
                if (!rock.IsBroken && rock.Cell == cell)
                {
                    _rocks[i] = new RockState(rock.Cell, 0);
                    Changed?.Invoke(i);
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public override IBoardMechanic Clone()
        {
            List<RockState> copy = new List<RockState>(_rocks.Count);
            for (int i = 0; i < _rocks.Count; i++)
            {
                copy.Add(_rocks[i]);
            }

            return new RockMechanic(copy);
        }
    }
}
