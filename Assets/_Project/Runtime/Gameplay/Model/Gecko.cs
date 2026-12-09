using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Trạng thái một con tắc kè trên bảng: danh sách ô thân từ đầu tới đuôi và các đoạn màu.
    /// </summary>
    public sealed class Gecko
    {
        /// <summary>Mã định danh duy nhất của tắc kè trên bảng.</summary>
        public int Id { get; }

        /// <summary>Các ô thân hiện tại trên bảng theo thứ tự từ đầu (chỉ số 0) tới đuôi (chỉ số cuối).</summary>
        public List<Cell> Cells { get; }

        /// <summary>Các đoạn màu của tắc kè theo thứ tự từ phía đầu (chỉ số 0) tới phía đuôi.</summary>
        public List<GeckoSegment> Segments { get; }

        /// <summary>Đúng nếu toàn bộ tắc kè đã chui vào lỗ và rời khỏi bảng.</summary>
        public bool IsGone { get; internal set; }

        /// <summary>Màu của đoạn ở phía đầu (-1 nếu không còn đoạn nào).</summary>
        public int HeadColor => Segments.Count > 0 ? Segments[0].Color : -1;

        /// <summary>Màu của đoạn ở phía đuôi (-1 nếu không còn đoạn nào).</summary>
        public int TailColor => Segments.Count > 0 ? Segments[Segments.Count - 1].Color : -1;

        /// <summary>Tổng số pixel của tất cả các đoạn còn lại trên tắc kè.</summary>
        public int TotalValue
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Segments.Count; i++)
                {
                    total += Segments[i].Value;
                }

                return total;
            }
        }

        /// <summary>Khởi tạo tắc kè với mã định danh, chuỗi ô thân và danh sách đoạn màu.</summary>
        internal Gecko(int id, IEnumerable<Cell> cells, IEnumerable<GeckoSegment> segments)
        {
            if (cells == null)
            {
                throw new ArgumentNullException(nameof(cells));
            }

            if (segments == null)
            {
                throw new ArgumentNullException(nameof(segments));
            }

            Id = id;
            Cells = new List<Cell>(cells);
            Segments = new List<GeckoSegment>(segments);
            IsGone = false;
        }

        private Gecko(int id, List<Cell> cells, List<GeckoSegment> segments, bool isGone)
        {
            Id = id;
            Cells = cells;
            Segments = segments;
            IsGone = isGone;
        }

        /// <summary>Lấy tọa độ ô tại đầu mút <paramref name="end"/> của tắc kè.</summary>
        public Cell EndCell(GeckoEnd end)
        {
            if (Cells.Count == 0)
            {
                throw new InvalidOperationException("Tắc kè không còn ô nào trên bảng.");
            }

            return end == GeckoEnd.Head ? Cells[0] : Cells[Cells.Count - 1];
        }

        /// <summary>Lấy màu của đoạn nằm tại đầu mút <paramref name="end"/>.</summary>
        public int EndColor(GeckoEnd end)
        {
            return end == GeckoEnd.Head ? HeadColor : TailColor;
        }

        /// <summary>Tạo bản sao độc lập của tắc kè (sao chép sâu danh sách ô và đoạn màu).</summary>
        public Gecko Clone()
        {
            List<Cell> clonedCells = new List<Cell>(Cells.Count);
            for (int i = 0; i < Cells.Count; i++)
            {
                clonedCells.Add(Cells[i]);
            }

            List<GeckoSegment> clonedSegments = new List<GeckoSegment>(Segments.Count);
            for (int i = 0; i < Segments.Count; i++)
            {
                clonedSegments.Add(Segments[i]);
            }

            return new Gecko(Id, clonedCells, clonedSegments, IsGone);
        }
    }
}
