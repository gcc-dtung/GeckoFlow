using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>Kiểu khớp nối tại phía đuôi của một đoạn trong chuỗi tắc kè dính nối đuôi.</summary>
    public enum LinkedTailJoint
    {
        /// <summary>Đuôi tự do (tắc kè 1 đoạn hoặc đoạn cuối còn lại của chuỗi).</summary>
        Free = 0,

        /// <summary>Khớp đuôi – đuôi: gặp đuôi đoạn kế cận ngay ranh giới ô, cắt phẳng kín, không có đầu.</summary>
        TailToTail = 1,

        /// <summary>Khớp đuôi – đầu: đuôi đoạn này kéo tới tâm ô đầu đoạn sau và luồn xuống dưới đầu đó.</summary>
        TailToHead = 2,
    }

    /// <summary>
    /// Bố cục hiển thị cho một đoạn trong chuỗi tắc kè (dải chỉ số ô trong <see cref="Gecko.Cells"/>,
    /// hướng đặt đầu, trạng thái đầu mút chuỗi và kiểu khớp ở phía đuôi).
    /// </summary>
    public readonly struct LinkedSegmentLayout
    {
        /// <summary>Chỉ số ô đầu tiên của đoạn trong <see cref="Gecko.Cells"/> (bao gồm).</summary>
        public int StartCell { get; }

        /// <summary>Chỉ số ô cuối cùng của đoạn trong <see cref="Gecko.Cells"/> (bao gồm).</summary>
        public int EndCell { get; }

        /// <summary>Đúng nếu đầu đoạn nằm ở <see cref="StartCell"/> (hướng về phía đầu chuỗi); sai nếu ở <see cref="EndCell"/> (phía đuôi chuỗi).</summary>
        public bool HeadAtStart { get; }

        /// <summary>Đúng nếu đầu đoạn nằm ở một trong hai đầu mút ngoài của chuỗi (mắt mở, không nằm trong khớp nối).</summary>
        public bool HeadIsChainEnd { get; }

        /// <summary>Kiểu khớp nối ở phía đuôi của đoạn này.</summary>
        public LinkedTailJoint TailJoint { get; }

        /// <summary>Chỉ số ô kế cận mà phía đuôi đoạn này nối tới (-1 nếu <see cref="TailJoint"/> là <see cref="LinkedTailJoint.Free"/>).</summary>
        public int TailTargetCell { get; }

        /// <summary>Số ô thân của đoạn này.</summary>
        public int Length => EndCell - StartCell + 1;

        /// <summary>Chỉ số ô đặt đầu của đoạn này.</summary>
        public int HeadCell => HeadAtStart ? StartCell : EndCell;

        /// <summary>Chỉ số ô đặt đuôi của đoạn này.</summary>
        public int TailCell => HeadAtStart ? EndCell : StartCell;

        /// <summary>Khởi tạo thông số bố cục hiển thị cho một đoạn tắc kè.</summary>
        public LinkedSegmentLayout(
            int startCell,
            int endCell,
            bool headAtStart,
            bool headIsChainEnd,
            LinkedTailJoint tailJoint,
            int tailTargetCell)
        {
            StartCell = startCell;
            EndCell = endCell;
            HeadAtStart = headAtStart;
            HeadIsChainEnd = headIsChainEnd;
            TailJoint = tailJoint;
            TailTargetCell = tailTargetCell;
        }
    }

    /// <summary>
    /// Hàm thuần tính bố cục hướng đầu và khớp nối cho từng đoạn tắc kè dính nối đuôi theo danh sách độ dài đoạn
    /// (đánh số <c>0..n-1</c> từ phía <see cref="GeckoEnd.Head"/> tới <see cref="GeckoEnd.Tail"/>):
    /// <list type="bullet">
    /// <item>Đoạn <c>0</c>: đầu ở đầu chuỗi (<c>HeadAtStart = true</c>).</item>
    /// <item>Đoạn cuối <c>n - 1</c> (với <c>n ≥ 2</c>): đầu ở đuôi chuỗi (<c>HeadAtStart = false</c>), khớp đuôi – đuôi với đoạn <c>n - 2</c>.</item>
    /// <item>Các đoạn giữa <c>1..n - 2</c>: đầu hướng về phía đầu chuỗi (<c>HeadAtStart = true</c>), nằm ở khớp đuôi – đầu sau đoạn trước.</item>
    /// </list>
    /// </summary>
    public static class LinkedLayout
    {
        /// <summary>Tính mảng bố cục đoạn từ danh sách độ dài <paramref name="segLens"/>.</summary>
        public static LinkedSegmentLayout[] Compute(IReadOnlyList<int> segLens)
        {
            if (segLens == null || segLens.Count == 0)
            {
                return Array.Empty<LinkedSegmentLayout>();
            }

            List<LinkedSegmentLayout> list = new List<LinkedSegmentLayout>(segLens.Count);
            Compute(segLens, list);
            return list.ToArray();
        }

        /// <summary>Tính bố cục đoạn từ <paramref name="segLens"/> vào <paramref name="output"/> mà không cấp phát bộ nhớ.</summary>
        public static void Compute(IReadOnlyList<int> segLens, List<LinkedSegmentLayout> output)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();
            if (segLens == null || segLens.Count == 0)
            {
                return;
            }

            int count = segLens.Count;
            int cursor = 0;

            for (int i = 0; i < count; i++)
            {
                int len = segLens[i];
                if (len <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(segLens), $"Độ dài đoạn #{i} phải lớn hơn 0 (nhận {len}).");
                }

                int startCell = cursor;
                int endCell = cursor + len - 1;
                cursor += len;

                BuildSegmentLayout(i, count, startCell, endCell, out LinkedSegmentLayout layout);
                output.Add(layout);
            }
        }

        /// <summary>
        /// Tính bố cục đoạn trực tiếp từ danh sách <see cref="GeckoSegment"/> vào <paramref name="output"/> mà không cấp phát bộ nhớ.
        /// <paramref name="soloHeadAtEnd"/>: chỉ còn 1 đoạn và đó là đoạn có đầu ở đuôi chuỗi (chuỗi đuôi – đuôi vừa rời ở Head) thì giữ đầu ở cuối, không lật.
        /// </summary>
        public static void Compute(IReadOnlyList<GeckoSegment> segments, List<LinkedSegmentLayout> output, bool soloHeadAtEnd = false)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();
            if (segments == null || segments.Count == 0)
            {
                return;
            }

            int count = segments.Count;
            int cursor = 0;

            for (int i = 0; i < count; i++)
            {
                int len = segments[i].Length;
                if (len <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(segments), $"Độ dài đoạn #{i} phải lớn hơn 0 (nhận {len}).");
                }

                int startCell = cursor;
                int endCell = cursor + len - 1;
                cursor += len;

                BuildSegmentLayout(i, count, startCell, endCell, out LinkedSegmentLayout layout, soloHeadAtEnd);
                output.Add(layout);
            }
        }

        private static void BuildSegmentLayout(
            int index,
            int count,
            int startCell,
            int endCell,
            out LinkedSegmentLayout layout,
            bool soloHeadAtEnd = false)
        {
            if (count == 1)
            {
                layout = new LinkedSegmentLayout(
                    startCell,
                    endCell,
                    headAtStart: !soloHeadAtEnd,
                    headIsChainEnd: true,
                    tailJoint: LinkedTailJoint.Free,
                    tailTargetCell: -1);
                return;
            }

            bool isFirst = index == 0;
            bool isLast = index == count - 1;
            bool headAtStart = !isLast;
            bool headIsChainEnd = isFirst || isLast;

            LinkedTailJoint tailJoint;
            int tailTargetCell;
            if (isLast)
            {
                tailJoint = LinkedTailJoint.TailToTail;
                tailTargetCell = startCell - 1;
            }
            else if (index == count - 2)
            {
                tailJoint = LinkedTailJoint.TailToTail;
                tailTargetCell = endCell + 1;
            }
            else
            {
                tailJoint = LinkedTailJoint.TailToHead;
                tailTargetCell = endCell + 1;
            }

            layout = new LinkedSegmentLayout(
                startCell,
                endCell,
                headAtStart,
                headIsChainEnd,
                tailJoint,
                tailTargetCell);
        }
    }
}
