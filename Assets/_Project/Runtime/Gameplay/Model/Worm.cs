using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Trạng thái vòng đời của một tắc kè trên khay trong mô phỏng ăn pixel (GDD mục 4.1).
    /// </summary>
    public enum WormState
    {
        /// <summary>Nằm yên trong ô khay, chưa chui ra tranh.</summary>
        Home,

        /// <summary>Đang bò trên tranh tới pixel mục tiêu cùng màu để ăn.</summary>
        Seek,

        /// <summary>Đang bò theo đường ngắn nhất về ô cửa của ô khay mình.</summary>
        Back,

        /// <summary>Đầu đã vào cửa, từng đốt thân đang trượt vào khay và giảm số hiển thị.</summary>
        In,
    }

    /// <summary>
    /// Trạng thái mô phỏng của một tắc kè ứng với một ô trên khay.
    /// </summary>
    public sealed class Worm
    {
        internal readonly List<Cell> BodyList;
        internal readonly List<Cell> PrevBodyList;
        internal readonly List<WormStep> Path;
        internal readonly List<WormStep> ReturnPath;
        internal readonly List<Cell> TurnSides;
        internal int PathIndex;
        internal float StepAccumulator;
        internal bool HeadEnteringHole;
        internal int InStartCount;
        internal bool PendingEat;
        internal bool PendingGrowth;
        internal int FailedAtPixels = -1;
        internal int FailedAtTraffic;
        internal int FailedGeckoId;
        internal int FailedColor;
        internal bool FailedSteal;
        internal float TimeAtHome;
        internal int YieldToSlot = -1;
        internal Cell Direction;

        /// <summary>Chỉ số ô khay sở hữu tắc kè này (0 .. <see cref="TrayModel.MaxSlots"/> - 1).</summary>
        public int SlotIndex { get; }

        /// <summary>Trạng thái hiện tại của tắc kè.</summary>
        public WormState State { get; internal set; }

        /// <summary>Danh sách các ô thân hiện tại trên lưới mô phỏng (đầu ở phần tử 0).</summary>
        public IReadOnlyList<Cell> Body => BodyList;

        /// <summary>Vị trí các đốt ở bước trước (cùng độ dài với <see cref="Body"/>) để view nội suy mượt.</summary>
        public IReadOnlyList<Cell> PrevBody => PrevBodyList;

        /// <summary>Tiến độ nội suy tuyến tính trong khoảng 0..1 giữa <see cref="PrevBody"/> và <see cref="Body"/>.</summary>
        public float StepProgress { get; internal set; }

        /// <summary>Ô pixel mục tiêu đang được giữ chỗ (chỉ có ý nghĩa khi <see cref="HasTarget"/> là <c>true</c>).</summary>
        public Cell Target;

        /// <summary>Cho biết tắc kè hiện đang giữ chỗ một pixel mục tiêu hay không.</summary>
        public bool HasTarget;

        /// <summary>Số pixel đã ăn trong chuyến ra này nhưng chưa trả về khay.</summary>
        public int Eaten { get; internal set; }

        /// <summary>Thứ tự vẽ (z-order): tăng mỗi khi tắc kè rời khay hoặc ăn pixel (GDD 4.1 luật 13).</summary>
        public int Order { get; internal set; }

        internal bool HasRemainingPath => PathIndex < Path.Count;

        internal Worm(int slotIndex, int initialSegmentCapacity, int initialPathCapacity)
        {
            SlotIndex = slotIndex;
            State = WormState.Home;
            BodyList = new List<Cell>(initialSegmentCapacity);
            PrevBodyList = new List<Cell>(initialSegmentCapacity);
            Path = new List<WormStep>(initialPathCapacity);
            ReturnPath = new List<WormStep>(initialPathCapacity);
            TurnSides = new List<Cell>(initialSegmentCapacity);
            PathIndex = 0;
            StepProgress = 1f;
            Direction = new Cell(-1, 0);
        }

        internal void ClearPath()
        {
            Path.Clear();
            PathIndex = 0;
        }
    }
}
