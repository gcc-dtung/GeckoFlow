using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Model C# thuần của bức tranh pixel: quản lý màu từng ô, vùng ô trống thông ra hành lang quanh khung (4 mép),
    /// trạng thái lộ của pixel và thứ tự chọn pixel mục tiêu (GDD mục 3.1).
    /// </summary>
    public sealed class PictureModel
    {
        /// <summary>Giá trị biểu thị ô trống hoặc pixel đã bị ăn.</summary>
        public const int Empty = -1;

        /// <summary>Mỗi mép trái / phải có 1 cột hành lang để tắc kè bò vòng quanh khung và ăn từ mép đó.</summary>
        public const int SideCorridorWidth = 1;

        /// <summary>Cột hành lang trái nằm ngay ngoài lưới pixel.</summary>
        public const int LeftCorridorColumn = -SideCorridorWidth;

        /// <summary>Hàng hành lang trên nối hai làn bên, nằm ngay ngoài lưới pixel.</summary>
        public const int TopCorridorRow = -1;

        /// <summary>Hai hàng trống dưới pixel để rắn từ khay bò vào tranh và quay về cửa khay.</summary>
        public const int BottomCorridorRows = 2;

        private readonly int[] _colors;
        private readonly bool[] _open;
        private readonly int[] _stack;

        /// <summary>Chiều rộng tranh (số cột).</summary>
        public int Width { get; }

        /// <summary>Chiều cao tranh (số hàng, hàng 0 ở trên cùng).</summary>
        public int Height { get; }

        /// <summary>Số pixel chưa bị ăn còn lại trên tranh.</summary>
        public int PixelsLeft { get; private set; }

        /// <summary>Phát ra sau khi một pixel bị ăn thành công: (ô bị ăn, chỉ số màu trước khi ăn).</summary>
        public event Action<Cell, int> PixelEaten;

        /// <summary>
        /// Khởi tạo bức tranh từ mảng màu phẳng theo hàng (row-major, hàng 0 ở trên cùng).
        /// Mảng đầu vào được sao chép; giá trị &gt;= 0 là chỉ số màu trong palette, <see cref="Empty"/> là ô trống.
        /// </summary>
        /// <param name="width">Số cột (&gt; 0).</param>
        /// <param name="height">Số hàng (&gt; 0).</param>
        /// <param name="colors">Mảng màu có độ dài đúng bằng <c>width * height</c>.</param>
        /// <exception cref="ArgumentException">Ném ra khi kích thước không hợp lệ hoặc độ dài mảng không khớp.</exception>
        public PictureModel(int width, int height, int[] colors)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentException("Kích thước tranh phải lớn hơn 0.");
            }

            if (colors == null || (long)width * height != colors.Length)
            {
                throw new ArgumentException("Độ dài mảng màu phải đúng bằng width * height.", nameof(colors));
            }

            Width = width;
            Height = height;

            int count = width * height;
            _colors = new int[count];
            Array.Copy(colors, _colors, count);

            int remaining = 0;
            for (int i = 0; i < count; i++)
            {
                if (_colors[i] != Empty)
                {
                    remaining++;
                }
            }

            PixelsLeft = remaining;
            _open = new bool[count];
            _stack = new int[count];

            ComputeInitialOpen();
        }

        /// <summary>Kiểm tra tọa độ (r, c) có nằm trong biên tranh hay không.</summary>
        public bool InBounds(int r, int c)
        {
            return r >= 0 && r < Height && c >= 0 && c < Width;
        }

        /// <summary>Lấy chỉ số màu tại (r, c), hoặc <see cref="Empty"/> nếu ô trống / đã ăn / ngoài biên.</summary>
        public int ColorAt(int r, int c)
        {
            if (!InBounds(r, c))
            {
                return Empty;
            }

            return _colors[r * Width + c];
        }

        /// <summary>
        /// Kiểm tra ô (r, c) có phải là ô trống thông (4 hướng qua các ô trống) ra mép khung (bất kỳ phía nào) hay không.
        /// Túi trống bị bọc kín hoàn toàn bởi pixel trả về <c>false</c>.
        /// </summary>
        public bool IsOpen(int r, int c)
        {
            if (!InBounds(r, c))
            {
                return false;
            }

            return _open[r * Width + c];
        }

        /// <summary>
        /// Kiểm tra ô (r, c) có chứa pixel đang lộ ra hay không:
        /// pixel không trống nằm trên mép khung (trái / trên / phải / dưới) hoặc kề 4 hướng với một ô trống đang thông (<see cref="IsOpen"/>).
        /// </summary>
        public bool IsExposed(int r, int c)
        {
            if (!InBounds(r, c))
            {
                return false;
            }

            if (_colors[r * Width + c] == Empty)
            {
                return false;
            }

            return IsExposedInternal(r, c);
        }

        /// <summary>Đếm số pixel đang lộ có màu <paramref name="color"/>.</summary>
        public int CountExposed(int color)
        {
            if (color == Empty)
            {
                return 0;
            }

            int count = 0;
            for (int r = 0; r < Height; r++)
            {
                int rowOffset = r * Width;
                for (int c = 0; c < Width; c++)
                {
                    if (_colors[rowOffset + c] == color && IsExposedInternal(r, c))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>Xóa danh sách <paramref name="result"/> rồi điền toàn bộ tọa độ pixel đang lộ có màu <paramref name="color"/>.</summary>
        public void GetExposed(int color, List<Cell> result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            result.Clear();
            if (color == Empty)
            {
                return;
            }

            for (int r = 0; r < Height; r++)
            {
                int rowOffset = r * Width;
                for (int c = 0; c < Width; c++)
                {
                    if (_colors[rowOffset + c] == color && IsExposedInternal(r, c))
                    {
                        result.Add(new Cell(r, c));
                    }
                }
            }
        }

        /// <summary>Xóa danh sách <paramref name="result"/> rồi điền toàn bộ tọa độ pixel chưa ăn có màu <paramref name="color"/> (kể cả pixel bị bọc).</summary>
        public void CollectColorCells(int color, List<Cell> result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            result.Clear();
            if (color == Empty)
            {
                return;
            }

            for (int r = 0; r < Height; r++)
            {
                int rowOffset = r * Width;
                for (int c = 0; c < Width; c++)
                {
                    if (_colors[rowOffset + c] == color)
                    {
                        result.Add(new Cell(r, c));
                    }
                }
            }
        }

        /// <summary>Khoảng cách từ ô (r, c) tới mép khung tranh gần nhất (0 = ngay trên mép).</summary>
        public static int EdgeDist(int r, int c, int width, int height)
        {
            int distBottom = height - 1 - r;
            int distRight = width - 1 - c;
            int minVertical = r < distBottom ? r : distBottom;
            int minHorizontal = c < distRight ? c : distRight;
            return minVertical < minHorizontal ? minVertical : minHorizontal;
        }

        /// <summary>Khoảng cách từ ô (r, c) tới mép khung của tranh hiện tại.</summary>
        public int EdgeDist(int r, int c)
        {
            return EdgeDist(r, c, Width, Height);
        }

        /// <summary>
        /// Chọn một pixel đang lộ của màu <paramref name="color"/> theo thứ tự ưu tiên:
        /// 1) <see cref="EdgeDist(int, int)"/> nhỏ nhất (gần mép khung nhất);
        /// 2) Hàng <c>r</c> lớn hơn (gần mép dưới hơn);
        /// 3) <c>|c - (Width - 1) / 2.0|</c> nhỏ hơn (gần giữa ngang hơn);
        /// 4) Cột <c>c</c> nhỏ hơn (bên trái hơn).
        /// </summary>
        public bool TryPickPixel(int color, out Cell cell)
        {
            return TryPickPixelInternal(color, requireExposed: true, out cell);
        }

        private bool TryPickPixelInternal(int color, bool requireExposed, out Cell cell)
        {
            if (color == Empty)
            {
                cell = default;
                return false;
            }

            bool found = false;
            int bestEdgeDist = 0;
            int bestR = 0;
            int bestCenterDist2 = 0;
            int bestC = 0;
            int widthMinusOne = Width - 1;

            for (int r = 0; r < Height; r++)
            {
                int rowOffset = r * Width;
                for (int c = 0; c < Width; c++)
                {
                    if (_colors[rowOffset + c] != color)
                    {
                        continue;
                    }

                    if (requireExposed && !IsExposedInternal(r, c))
                    {
                        continue;
                    }

                    int edgeDist = EdgeDist(r, c, Width, Height);
                    // Nhân đôi |c - (Width - 1) / 2.0| = |2 * c - (Width - 1)| để so sánh nguyên chính xác.
                    int centerDelta = 2 * c - widthMinusOne;
                    int centerDist2 = centerDelta < 0 ? -centerDelta : centerDelta;

                    bool isBetter;
                    if (!found)
                    {
                        isBetter = true;
                    }
                    else if (edgeDist != bestEdgeDist)
                    {
                        isBetter = edgeDist < bestEdgeDist;
                    }
                    else if (r != bestR)
                    {
                        isBetter = r > bestR;
                    }
                    else if (centerDist2 != bestCenterDist2)
                    {
                        isBetter = centerDist2 < bestCenterDist2;
                    }
                    else
                    {
                        isBetter = c < bestC;
                    }

                    if (isBetter)
                    {
                        found = true;
                        bestEdgeDist = edgeDist;
                        bestR = r;
                        bestCenterDist2 = centerDist2;
                        bestC = c;
                    }
                }
            }

            if (!found)
            {
                cell = default;
                return false;
            }

            cell = new Cell(bestR, bestC);
            return true;
        }

        /// <summary>
        /// Ăn pixel tại (r, c). Trả về <c>false</c> và không thay đổi trạng thái nếu ô không lộ hoặc trống.
        /// Khi ăn thành công: đặt ô thành <see cref="Empty"/>, giảm <see cref="PixelsLeft"/>,
        /// loang cập nhật cục bộ vùng thông bằng buffer tái dùng và phát <see cref="PixelEaten"/>.
        /// </summary>
        public bool EatPixel(int r, int c)
        {
            if (!IsExposed(r, c))
            {
                return false;
            }

            EatPixelInternal(r, c);
            return true;
        }

        /// <summary>
        /// Ăn trực tiếp một pixel tại (r, c) bất kể đang lộ hay bị bọc kín (dùng cho booster Xóa màu).
        /// Giữ đúng <see cref="PixelsLeft"/>, cập nhật vùng thông khi chạm vùng thông và phát <see cref="PixelEaten"/>.
        /// Trả về <c>false</c> nếu tọa độ ngoài biên hoặc ô đã trống.
        /// </summary>
        public bool ForceEatPixel(int r, int c)
        {
            if (!InBounds(r, c) || _colors[r * Width + c] == Empty)
            {
                return false;
            }

            EatPixelInternal(r, c);
            return true;
        }

        /// <summary>
        /// Ăn tối đa <paramref name="count"/> pixel màu <paramref name="color"/> (dùng cho booster Xóa màu):
        /// ưu tiên ăn pixel đang lộ trước theo thứ tự <see cref="TryPickPixel"/>; hết pixel lộ thì ăn cả pixel bị bọc
        /// (ưu tiên gần mép). Cập nhật <see cref="PixelsLeft"/>, vùng thông và phát <see cref="PixelEaten"/> cho từng pixel.
        /// Trả về tổng số pixel đã ăn.
        /// </summary>
        public int ForceEatColor(int color, int count)
        {
            if (color == Empty || count <= 0 || PixelsLeft <= 0)
            {
                return 0;
            }

            int eaten = 0;
            while (eaten < count && PixelsLeft > 0)
            {
                Cell target;
                if (TryPickPixelInternal(color, requireExposed: true, out target))
                {
                    EatPixelInternal(target.R, target.C);
                    eaten++;
                }
                else if (TryPickPixelInternal(color, requireExposed: false, out target))
                {
                    EatPixelInternal(target.R, target.C);
                    eaten++;
                }
                else
                {
                    break;
                }
            }

            return eaten;
        }

        private void EatPixelInternal(int r, int c)
        {
            int idx = r * Width + c;
            int eatenColor = _colors[idx];
            _colors[idx] = Empty;
            PixelsLeft--;

            if (TouchesOpen(r, c))
            {
                FloodOpenFrom(idx);
            }

            PixelEaten?.Invoke(new Cell(r, c), eatenColor);
        }

        /// <summary>Tính vùng thông ban đầu bằng BFS từ các ô trống trên cả 4 mép khung (hành lang bao quanh tranh).</summary>
        private void ComputeInitialOpen()
        {
            int head = 0;
            int tail = 0;

            for (int c = 0; c < Width; c++)
            {
                TryMarkOpen(0, c, ref tail);
                TryMarkOpen(Height - 1, c, ref tail);
            }

            for (int r = 0; r < Height; r++)
            {
                TryMarkOpen(r, 0, ref tail);
                TryMarkOpen(r, Width - 1, ref tail);
            }

            while (head < tail)
            {
                int idx = _stack[head++];
                int r = idx / Width;
                int c = idx - r * Width;

                TryMarkOpen(r - 1, c, ref tail);
                TryMarkOpen(r + 1, c, ref tail);
                TryMarkOpen(r, c - 1, ref tail);
                TryMarkOpen(r, c + 1, ref tail);
            }
        }

        /// <summary>Loang cục bộ từ ô mới ăn sang các ô trống kề chưa mở, dùng mảng <c>_stack</c> tái dùng.</summary>
        private void FloodOpenFrom(int startIdx)
        {
            int top = 0;
            _open[startIdx] = true;
            _stack[top++] = startIdx;

            while (top > 0)
            {
                int idx = _stack[--top];
                int r = idx / Width;
                int c = idx - r * Width;

                TryMarkOpen(r - 1, c, ref top);
                TryMarkOpen(r + 1, c, ref top);
                TryMarkOpen(r, c - 1, ref top);
                TryMarkOpen(r, c + 1, ref top);
            }
        }

        private void TryMarkOpen(int r, int c, ref int cursor)
        {
            if (r < 0 || r >= Height || c < 0 || c >= Width)
            {
                return;
            }

            int idx = r * Width + c;
            if (_open[idx] || _colors[idx] != Empty)
            {
                return;
            }

            _open[idx] = true;
            _stack[cursor++] = idx;
        }

        private bool IsExposedInternal(int r, int c)
        {
            return TouchesOpen(r, c);
        }

        private bool TouchesOpen(int r, int c)
        {
            if (r == 0 || r == Height - 1 || c == 0 || c == Width - 1)
            {
                return true;
            }

            if (r > 0 && _open[(r - 1) * Width + c])
            {
                return true;
            }

            if (r + 1 < Height && _open[(r + 1) * Width + c])
            {
                return true;
            }

            if (c > 0 && _open[r * Width + (c - 1)])
            {
                return true;
            }

            if (c + 1 < Width && _open[r * Width + (c + 1)])
            {
                return true;
            }

            return false;
        }
    }
}
