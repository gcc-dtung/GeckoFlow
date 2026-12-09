using System;
using System.Collections.Generic;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Trạng thái một ô trên khay chờ tắc kè ăn pixel (GDD mục 3.2).
    /// </summary>
    public sealed class TraySlot
    {
        /// <summary>Đúng nếu ô đang chứa một tắc kè.</summary>
        public bool IsOccupied { get; internal set; }

        /// <summary>Chỉ số màu trong palette của tắc kè trong ô; -1 khi ô trống.</summary>
        public int Color { get; internal set; }

        /// <summary>Mã định danh của tắc kè trên bảng đã vào ô này; -1 khi ô trống.</summary>
        public int GeckoId { get; internal set; }

        /// <summary>Số pixel ban đầu tắc kè mang theo khi vào khay.</summary>
        public int Value { get; internal set; }

        /// <summary>Số pixel còn phải ăn (giảm ngay khi một pixel trên tranh bị ăn).</summary>
        public int Remaining { get; internal set; }

        /// <summary>Số hiển thị trên ô khay (chỉ giảm khi từng đốt thân bò về tới khay).</summary>
        public int Shown { get; internal set; }

        /// <summary>Khởi tạo ô khay trống.</summary>
        internal TraySlot()
        {
            IsOccupied = false;
            Color = -1;
            GeckoId = -1;
            Value = 0;
            Remaining = 0;
            Shown = 0;
        }

        private TraySlot(bool isOccupied, int color, int geckoId, int value, int remaining, int shown)
        {
            IsOccupied = isOccupied;
            Color = color;
            GeckoId = geckoId;
            Value = value;
            Remaining = remaining;
            Shown = shown;
        }

        /// <summary>Tạo bản sao độc lập của ô khay.</summary>
        internal TraySlot Clone()
        {
            return new TraySlot(IsOccupied, Color, GeckoId, Value, Remaining, Shown);
        }
    }

    /// <summary>
    /// Model C# thuần của khay chờ tắc kè: luôn có <see cref="MaxSlots"/> ô (mặc định mở <see cref="DefaultUnlocked"/> ô),
    /// nhận tắc kè vào ô trống bên trái nhất, theo dõi số cần ăn và số hiển thị (GDD mục 3.2).
    /// </summary>
    public sealed class TrayModel
    {
        /// <summary>Tổng số ô tối đa trên khay (4 ô mở mặc định + 1 ô khóa).</summary>
        public const int MaxSlots = 5;

        /// <summary>Số ô mở mặc định khi bắt đầu màn chơi.</summary>
        public const int DefaultUnlocked = 4;

        private readonly TraySlot[] _slots;

        /// <summary>Danh sách toàn bộ các ô khay (luôn có đúng <see cref="MaxSlots"/> phần tử).</summary>
        public IReadOnlyList<TraySlot> Slots => _slots;

        /// <summary>Số ô đang mở khóa (từ 0 tới <see cref="MaxSlots"/>).</summary>
        public int UnlockedCount { get; private set; }

        /// <summary>Đúng nếu còn ít nhất một ô đang mở khóa chưa bị chiếm.</summary>
        public bool HasSpace
        {
            get
            {
                for (int i = 0; i < UnlockedCount; i++)
                {
                    if (!_slots[i].IsOccupied)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Đúng nếu mọi ô đang mở khóa đều đã bị chiếm.</summary>
        public bool IsFull => !HasSpace;

        /// <summary>Đúng nếu không có ô nào trên khay đang bị chiếm.</summary>
        public bool IsEmpty
        {
            get
            {
                for (int i = 0; i < MaxSlots; i++)
                {
                    if (_slots[i].IsOccupied)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Phát ra sau khi một tắc kè được đưa vào ô khay (tham số: chỉ số ô).</summary>
        public event Action<int> SlotFilled;

        /// <summary>Phát ra khi <see cref="TraySlot.Remaining"/> hoặc <see cref="TraySlot.Shown"/> của một ô thay đổi (tham số: chỉ số ô).</summary>
        public event Action<int> SlotChanged;

        /// <summary>Phát ra sau khi một ô khay được dọn trống (tham số: chỉ số ô).</summary>
        public event Action<int> SlotCleared;

        /// <summary>Khởi tạo khay với <paramref name="unlocked"/> ô được mở sẵn.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Ném ra khi <paramref name="unlocked"/> nằm ngoài khoảng [0, <see cref="MaxSlots"/>].</exception>
        public TrayModel(int unlocked = DefaultUnlocked)
        {
            if (unlocked < 0 || unlocked > MaxSlots)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unlocked),
                    $"Số ô mở khóa phải nằm trong khoảng 0..{MaxSlots}.");
            }

            UnlockedCount = unlocked;
            _slots = new TraySlot[MaxSlots];
            for (int i = 0; i < MaxSlots; i++)
            {
                _slots[i] = new TraySlot();
            }
        }

        private TrayModel(int unlocked, TraySlot[] slots)
        {
            UnlockedCount = unlocked;
            _slots = slots;
        }

        /// <summary>
        /// Đưa tắc kè vào ô trống đang mở khóa nằm bên trái nhất.
        /// Đặt <c>Remaining = Shown = Value = value</c> và phát <see cref="SlotFilled"/> nếu thành công.
        /// </summary>
        public bool TryPush(int color, int value, int geckoId, out int slotIndex)
        {
            for (int i = 0; i < UnlockedCount; i++)
            {
                TraySlot slot = _slots[i];
                if (!slot.IsOccupied)
                {
                    int clampedValue = value < 0 ? 0 : value;
                    slot.IsOccupied = true;
                    slot.Color = color;
                    slot.GeckoId = geckoId;
                    slot.Value = clampedValue;
                    slot.Remaining = clampedValue;
                    slot.Shown = clampedValue;

                    slotIndex = i;
                    SlotFilled?.Invoke(i);
                    return true;
                }
            }

            slotIndex = -1;
            return false;
        }

        /// <summary>Mở khóa thêm 1 ô khay (tối đa <see cref="MaxSlots"/>). Trả về <c>false</c> nếu đã mở hết.</summary>
        public bool UnlockSlot()
        {
            if (UnlockedCount >= MaxSlots)
            {
                return false;
            }

            UnlockedCount++;
            return true;
        }

        /// <summary>Giảm <see cref="TraySlot.Remaining"/> của ô <paramref name="slot"/> đi <paramref name="count"/> (kẹp tối thiểu 0).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Ném ra khi chỉ số ô nằm ngoài [0, <see cref="MaxSlots"/>).</exception>
        public void ConsumeRemaining(int slot, int count)
        {
            ValidateSlotIndex(slot);
            if (count <= 0)
            {
                return;
            }

            TraySlot entry = _slots[slot];
            if (!entry.IsOccupied)
            {
                return;
            }

            int next = entry.Remaining - count;
            if (next < 0)
            {
                next = 0;
            }

            if (next != entry.Remaining)
            {
                entry.Remaining = next;
                SlotChanged?.Invoke(slot);
            }
        }

        /// <summary>Giảm <see cref="TraySlot.Shown"/> của ô <paramref name="slot"/> đi <paramref name="count"/> (kẹp tối thiểu 0).</summary>
        /// <exception cref="ArgumentOutOfRangeException">Ném ra khi chỉ số ô nằm ngoài [0, <see cref="MaxSlots"/>).</exception>
        public void ReturnShown(int slot, int count)
        {
            ValidateSlotIndex(slot);
            if (count <= 0)
            {
                return;
            }

            TraySlot entry = _slots[slot];
            if (!entry.IsOccupied)
            {
                return;
            }

            int next = entry.Shown - count;
            if (next < 0)
            {
                next = 0;
            }

            if (next != entry.Shown)
            {
                entry.Shown = next;
                SlotChanged?.Invoke(slot);
            }
        }

        /// <summary>Dọn trống ô <paramref name="slot"/> (đặt lại Color = -1, GeckoId = -1 và các bộ đếm về 0) và phát <see cref="SlotCleared"/>.</summary>
        /// <exception cref="ArgumentOutOfRangeException">Ném ra khi chỉ số ô nằm ngoài [0, <see cref="MaxSlots"/>).</exception>
        public void Clear(int slot)
        {
            ValidateSlotIndex(slot);
            TraySlot entry = _slots[slot];
            if (!entry.IsOccupied)
            {
                return;
            }

            entry.IsOccupied = false;
            entry.Color = -1;
            entry.GeckoId = -1;
            entry.Value = 0;
            entry.Remaining = 0;
            entry.Shown = 0;

            SlotCleared?.Invoke(slot);
        }

        /// <summary>Tạo bản sao sâu độc lập của khay (không sao chép các sự kiện C#).</summary>
        public TrayModel Clone()
        {
            TraySlot[] copy = new TraySlot[MaxSlots];
            for (int i = 0; i < MaxSlots; i++)
            {
                copy[i] = _slots[i].Clone();
            }

            return new TrayModel(UnlockedCount, copy);
        }

        private static void ValidateSlotIndex(int slot)
        {
            if (slot < 0 || slot >= MaxSlots)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(slot),
                    $"Chỉ số ô khay {slot} nằm ngoài khoảng 0..{MaxSlots - 1}.");
            }
        }
    }
}
