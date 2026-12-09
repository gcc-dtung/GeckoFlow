using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Trạng thái chỉ đọc của một ô sàn màu trên bảng.</summary>
    public readonly struct ColorFloorState
    {
        /// <summary>Tọa độ ô sàn màu.</summary>
        public readonly Cell Cell;

        /// <summary>Chỉ số màu (theo bảng màu tranh) được phép đi vào ô sàn này.</summary>
        public readonly int Color;

        /// <summary>Khởi tạo một ô sàn màu tại <paramref name="cell"/> với chỉ số màu <paramref name="color"/>.</summary>
        public ColorFloorState(Cell cell, int color)
        {
            Cell = cell;
            Color = color;
        }
    }

    /// <summary>
    /// Cơ chế sàn màu (GDD mục 5.2): chỉ cho phép đầu mút đang kéo đi vào ô sàn màu X
    /// khi màu của đoạn ở đầu mút đó bằng X; khác màu thì chặn bằng <see cref="StepBlock.ColorFloor"/>.
    /// Các đốt thân trượt theo phía sau không bị kiểm tra; tắc kè giấu màu dùng màu thật.
    /// </summary>
    public sealed class ColorFloorMechanic : BoardMechanicBase
    {
        private readonly List<ColorFloorState> _floors;
        private readonly Dictionary<Cell, int> _floorColors;

        /// <summary>Danh sách toàn bộ các ô sàn màu trên bảng theo thứ tự đã thêm.</summary>
        public IReadOnlyList<ColorFloorState> Floors => _floors;

        /// <summary>Khởi tạo cơ chế sàn màu trống.</summary>
        public ColorFloorMechanic()
        {
            _floors = new List<ColorFloorState>();
            _floorColors = new Dictionary<Cell, int>();
        }

        private ColorFloorMechanic(List<ColorFloorState> floors, Dictionary<Cell, int> floorColors)
        {
            _floors = floors;
            _floorColors = floorColors;
        }

        /// <summary>Đặt (hoặc cập nhật) một ô sàn màu tại <paramref name="cell"/> với chỉ số màu <paramref name="color"/>.</summary>
        public void AddFloor(Cell cell, int color)
        {
            if (_floorColors.ContainsKey(cell))
            {
                _floorColors[cell] = color;
                for (int i = 0; i < _floors.Count; i++)
                {
                    if (_floors[i].Cell == cell)
                    {
                        _floors[i] = new ColorFloorState(cell, color);
                        return;
                    }
                }
            }

            _floorColors[cell] = color;
            _floors.Add(new ColorFloorState(cell, color));
        }

        /// <summary>Tra màu sàn tại ô <paramref name="cell"/>; trả về <c>false</c> nếu ô không có sàn màu.</summary>
        public bool TryGetColor(Cell cell, out int color)
        {
            return _floorColors.TryGetValue(cell, out color);
        }

        /// <summary>Lấy chỉ số màu sàn tại ô <paramref name="cell"/>, hoặc -1 nếu ô không có sàn màu.</summary>
        public int GetColor(Cell cell)
        {
            return _floorColors.TryGetValue(cell, out int color) ? color : -1;
        }

        /// <inheritdoc />
        public override StepBlock CheckEnterCell(BoardModel board, Gecko gecko, GeckoEnd end, Cell cell, int dir)
        {
            if (gecko == null)
            {
                return StepBlock.None;
            }

            if (_floorColors.TryGetValue(cell, out int floorColor) && gecko.EndColor(end) != floorColor)
            {
                return StepBlock.ColorFloor;
            }

            return StepBlock.None;
        }

        /// <inheritdoc />
        public override IBoardMechanic Clone()
        {
            List<ColorFloorState> floorsCopy = new List<ColorFloorState>(_floors.Count);
            Dictionary<Cell, int> mapCopy = new Dictionary<Cell, int>(_floorColors.Count);
            for (int i = 0; i < _floors.Count; i++)
            {
                ColorFloorState state = _floors[i];
                floorsCopy.Add(state);
                mapCopy[state.Cell] = state.Color;
            }

            return new ColorFloorMechanic(floorsCopy, mapCopy);
        }
    }
}
