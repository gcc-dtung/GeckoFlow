namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Một đoạn màu của tắc kè (tắc kè thường có 1 đoạn; tắc kè dính nối đuôi có nhiều đoạn).
    /// </summary>
    public struct GeckoSegment
    {
        /// <summary>Chỉ số màu của đoạn tắc kè.</summary>
        public int Color;

        /// <summary>Số pixel đoạn tắc kè này sẽ ăn trên tranh khi lên khay.</summary>
        public int Value;

        /// <summary>Số ô thân mà đoạn này chiếm trên bảng.</summary>
        public int Length;

        /// <summary>Khởi tạo một đoạn tắc kè với màu, giá trị pixel và độ dài thân.</summary>
        public GeckoSegment(int color, int value, int length)
        {
            Color = color;
            Value = value;
            Length = length;
        }
    }
}
