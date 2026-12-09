using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Thông tin chỉ đọc của một lớp màu bên trong của tắc kè lồng nhau.</summary>
    public readonly struct InnerLayer
    {
        /// <summary>Chỉ số màu (theo bảng màu tranh) của lớp bên trong.</summary>
        public readonly int Color;

        /// <summary>Số pixel lớp này sẽ ăn trên tranh khi vào lỗ.</summary>
        public readonly int Value;

        /// <summary>Khởi tạo một lớp lồng bên trong với chỉ số màu và giá trị pixel.</summary>
        public InnerLayer(int color, int value)
        {
            Color = color;
            Value = value;
        }
    }

    /// <summary>
    /// Cơ chế tắc kè lồng nhau (GDD mục 5.2): khi đoạn cuối cùng của tắc kè vào lỗ, nếu còn lớp bên trong
    /// thì tắc kè không biến mất mà hồi lại toàn bộ ô thân tại vị trí trước khi vào lỗ với màu / giá trị của lớp kế tiếp.
    /// </summary>
    public sealed class NestedMechanic : BoardMechanicBase
    {
        private readonly Dictionary<int, List<InnerLayer>> _layers;
        private bool _hasPendingReveal;
        private int _pendingGeckoId = -1;
        private int _pendingColor = -1;

        /// <summary>Phát ra sau khi lớp bên ngoài vào lỗ và lớp bên trong đã được lộ ra tại chỗ (geckoId, chỉ số màu mới).</summary>
        public event Action<int, int> LayerRevealed;

        /// <summary>Khởi tạo cơ chế tắc kè lồng nhau trống.</summary>
        public NestedMechanic()
        {
            _layers = new Dictionary<int, List<InnerLayer>>();
        }

        private NestedMechanic(Dictionary<int, List<InnerLayer>> layers)
        {
            _layers = layers;
        }

        /// <summary>
        /// Gắn danh sách các lớp bên trong cho tắc kè <paramref name="geckoId"/> theo thứ tự từ ngoài vào trong.
        /// </summary>
        public void AddInner(int geckoId, IReadOnlyList<(int color, int value)> layers)
        {
            if (layers == null || layers.Count == 0)
            {
                return;
            }

            List<InnerLayer> list = GetOrCreateList(geckoId, layers.Count);
            for (int i = 0; i < layers.Count; i++)
            {
                (int color, int value) layer = layers[i];
                list.Add(new InnerLayer(layer.color, layer.value));
            }
        }

        /// <summary>Thêm một lớp bên trong (màu và giá trị pixel) vào cuối danh sách lớp của tắc kè <paramref name="geckoId"/>.</summary>
        public void AddInnerLayer(int geckoId, int color, int value)
        {
            List<InnerLayer> list = GetOrCreateList(geckoId, 1);
            list.Add(new InnerLayer(color, value));
        }

        /// <summary>Lấy số lớp bên trong còn lại của tắc kè <paramref name="geckoId"/> (0 nếu không còn).</summary>
        public int GetLayerCount(int geckoId)
        {
            return _layers.TryGetValue(geckoId, out List<InnerLayer> list) ? list.Count : 0;
        }

        /// <summary>Kiểm tra tắc kè <paramref name="geckoId"/> còn ít nhất một lớp bên trong hay không.</summary>
        public bool HasInner(int geckoId)
        {
            return GetLayerCount(geckoId) > 0;
        }

        /// <summary>Xem trước lớp bên trong kế tiếp của tắc kè <paramref name="geckoId"/> (dùng để view vẽ màu lõi trên sống lưng).</summary>
        public bool TryPeekNext(int geckoId, out InnerLayer layer)
        {
            if (_layers.TryGetValue(geckoId, out List<InnerLayer> list) && list.Count > 0)
            {
                layer = list[0];
                return true;
            }

            layer = default;
            return false;
        }

        /// <summary>Lấy chỉ số màu của lớp bên trong kế tiếp, hoặc -1 nếu không còn lớp nào.</summary>
        public int GetNextColor(int geckoId)
        {
            return TryPeekNext(geckoId, out InnerLayer layer) ? layer.Color : -1;
        }

        /// <summary>Lấy danh sách chỉ đọc các lớp bên trong còn lại của tắc kè <paramref name="geckoId"/> (từ ngoài vào trong).</summary>
        public IReadOnlyList<InnerLayer> GetLayers(int geckoId)
        {
            if (_layers.TryGetValue(geckoId, out List<InnerLayer> list))
            {
                return list;
            }

            return Array.Empty<InnerLayer>();
        }

        /// <inheritdoc />
        public override bool TryKeepGeckoAfterLastExit(
            BoardModel board,
            Gecko gecko,
            IReadOnlyList<Cell> cellsBefore,
            out GeckoSegment replacement)
        {
            if (gecko == null || cellsBefore == null || cellsBefore.Count == 0)
            {
                replacement = default;
                return false;
            }

            if (!_layers.TryGetValue(gecko.Id, out List<InnerLayer> list) || list.Count == 0)
            {
                replacement = default;
                return false;
            }

            InnerLayer next = list[0];
            list.RemoveAt(0);
            if (list.Count == 0)
            {
                _layers.Remove(gecko.Id);
            }

            replacement = new GeckoSegment(next.Color, next.Value, cellsBefore.Count);
            _hasPendingReveal = true;
            _pendingGeckoId = gecko.Id;
            _pendingColor = next.Color;
            return true;
        }

        /// <inheritdoc />
        public override void OnGeckoExited(BoardModel board, Gecko gecko, ExitInfo info)
        {
            // Phát LayerRevealed sau khi BoardModel đã hồi thân tắc kè, cập nhật lưới chiếm chỗ và phát GeckoExited/GeckoChanged.
            if (_hasPendingReveal && info.GeckoId == _pendingGeckoId)
            {
                int geckoId = _pendingGeckoId;
                int color = _pendingColor;
                _hasPendingReveal = false;
                _pendingGeckoId = -1;
                _pendingColor = -1;
                LayerRevealed?.Invoke(geckoId, color);
            }
        }

        /// <inheritdoc />
        public override IBoardMechanic Clone()
        {
            Dictionary<int, List<InnerLayer>> copy = new Dictionary<int, List<InnerLayer>>(_layers.Count);
            foreach (KeyValuePair<int, List<InnerLayer>> pair in _layers)
            {
                List<InnerLayer> src = pair.Value;
                List<InnerLayer> listCopy = new List<InnerLayer>(src.Count);
                for (int i = 0; i < src.Count; i++)
                {
                    listCopy.Add(src[i]);
                }

                copy.Add(pair.Key, listCopy);
            }

            return new NestedMechanic(copy);
        }

        private List<InnerLayer> GetOrCreateList(int geckoId, int initialCapacity)
        {
            if (!_layers.TryGetValue(geckoId, out List<InnerLayer> list))
            {
                list = new List<InnerLayer>(initialCapacity);
                _layers.Add(geckoId, list);
            }

            return list;
        }
    }
}
