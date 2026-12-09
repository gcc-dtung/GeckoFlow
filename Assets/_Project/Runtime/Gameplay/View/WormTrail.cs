using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Vết đuôi của 1 tắc kè trên tranh, dùng để vẽ thêm "đốt ảo" sau đuôi khi thân thật còn ngắn
    /// (vừa chui ra khỏi lỗ khay chỉ có 1 đốt) để luôn thấy đủ 4 chân. Chỉ là hình ảnh: model và số trên khay không đổi.
    /// Mỗi bước của model (đầu đổi ô): nếu đuôi rời ô cũ thì ô đó thành đốt ảo thứ 0, các đốt ảo lùi 1; đuôi đứng yên (vừa ăn)
    /// thì đốt ảo đứng yên. <see cref="Prev"/> / <see cref="Curr"/> để nội suy theo <see cref="Worm.StepProgress"/>.
    /// C# thuần, không cấp phát sau khi tạo.
    /// </summary>
    public sealed class WormTrail
    {
        private readonly Cell[] _prev;
        private readonly Cell[] _curr;
        private Cell _lastHead;
        private Cell _lastTail;
        private bool _ready;

        public WormTrail(int capacity)
        {
            int size = capacity > 0 ? capacity : 0;
            _prev = new Cell[size];
            _curr = new Cell[size];
        }

        /// <summary>Số đốt ảo tối đa giữ được.</summary>
        public int Capacity => _curr.Length;

        /// <summary>Đã có dữ liệu (đã gọi <see cref="Observe"/> sau lần <see cref="Reset"/> gần nhất).</summary>
        public bool IsReady => _ready;

        /// <summary>Ô của đốt ảo <paramref name="index"/> ở đầu bước hiện tại.</summary>
        public Cell Prev(int index) => _prev[index];

        /// <summary>Ô của đốt ảo <paramref name="index"/> ở cuối bước hiện tại.</summary>
        public Cell Curr(int index) => _curr[index];

        /// <summary>Xóa vết (tắc kè ẩn đi / về khay); lần <see cref="Observe"/> sau sẽ khởi tạo lại.</summary>
        public void Reset()
        {
            _ready = false;
        }

        /// <summary>
        /// Cập nhật theo thân hiện tại. Lần đầu sau <see cref="Reset"/>: mọi đốt ảo nằm ở <paramref name="spawn"/> (ô cửa, trong lòng lỗ).
        /// </summary>
        public void Observe(IReadOnlyList<Cell> body, Cell spawn)
        {
            if (body == null || body.Count == 0)
            {
                return;
            }

            Cell head = body[0];
            Cell tail = body[body.Count - 1];

            if (!_ready)
            {
                for (int i = 0; i < _curr.Length; i++)
                {
                    _prev[i] = spawn;
                    _curr[i] = spawn;
                }

                _lastHead = head;
                _lastTail = tail;
                _ready = true;
                return;
            }

            if (head == _lastHead && tail == _lastTail)
            {
                return;
            }

            for (int i = 0; i < _curr.Length; i++)
            {
                _prev[i] = _curr[i];
            }

            if (tail != _lastTail)
            {
                for (int i = _curr.Length - 1; i > 0; i--)
                {
                    _curr[i] = _curr[i - 1];
                }

                if (_curr.Length > 0)
                {
                    _curr[0] = _lastTail;
                }
            }

            _lastHead = head;
            _lastTail = tail;
        }
    }
}
