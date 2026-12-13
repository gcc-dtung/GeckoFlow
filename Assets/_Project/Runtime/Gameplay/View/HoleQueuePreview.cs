namespace SnackyGo.Features.Gameplay
{
    /// <summary>Quy tắc hiện đĩa lỗ phụ (màu kế tiếp trong hàng đợi của lỗ) – hàm thuần để test.</summary>
    public static class HoleQueuePreview
    {
        /// <summary>
        /// Màu kế tiếp (<c>Colors[1]</c>) của lỗ, hoặc -1 nếu không cần hiện: lỗ null, đã biến mất,
        /// lỗ vĩnh viễn đã dùng, hoặc hàng đợi dưới 2 màu.
        /// </summary>
        public static int NextColor(Hole hole)
        {
            if (hole == null || hole.IsGone || (hole.Kind == HoleKind.Permanent && hole.IsUsed) || hole.Colors.Count < 2)
            {
                return -1;
            }

            return hole.Colors[1];
        }
    }
}
