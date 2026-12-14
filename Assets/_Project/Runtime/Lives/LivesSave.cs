using System;

namespace SnackyGo.Features.Lives
{
    /// <summary>Section "lives" trong save: số tim và mốc bắt đầu đếm lượt hồi kế tiếp (unix giây).</summary>
    [Serializable]
    public class LivesSave
    {
        public const string Key = "lives";

        public int lives = -1; // -1 = người chơi mới: đầy
        public long refillStart;
    }
}
