using System;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Tọa độ ô nguyên trên lưới 2D (hàng R từ trên xuống, cột C từ trái sang phải).
    /// Dùng cho model C# thuần, không phụ thuộc UnityEngine.
    /// </summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        /// <summary>4 hướng kề: lên (-1,0), phải (0,1), xuống (1,0), trái (0,-1).</summary>
        public static readonly Cell[] Dirs4 =
        {
            new Cell(-1, 0),
            new Cell(0, 1),
            new Cell(1, 0),
            new Cell(0, -1),
        };

        /// <summary>Chỉ số hàng (0 là hàng trên cùng).</summary>
        public readonly int R;

        /// <summary>Chỉ số cột (0 là cột trái cùng).</summary>
        public readonly int C;

        /// <summary>Tạo tọa độ ô (r, c).</summary>
        public Cell(int r, int c)
        {
            R = r;
            C = c;
        }

        /// <summary>Trả về ô mới dịch theo vector d.</summary>
        public Cell Offset(Cell d)
        {
            return new Cell(R + d.R, C + d.C);
        }

        /// <summary>So sánh bằng theo giá trị hàng và cột.</summary>
        public bool Equals(Cell other)
        {
            return R == other.R && C == other.C;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is Cell other && Equals(other);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                return (R * 397) ^ C;
            }
        }

        /// <summary>Toán tử so sánh bằng giữa hai ô.</summary>
        public static bool operator ==(Cell a, Cell b)
        {
            return a.Equals(b);
        }

        /// <summary>Toán tử so sánh khác giữa hai ô.</summary>
        public static bool operator !=(Cell a, Cell b)
        {
            return !a.Equals(b);
        }

        /// <summary>Biểu diễn chuỗi dạng "(r,c)".</summary>
        public override string ToString()
        {
            return $"({R},{C})";
        }
    }
}
