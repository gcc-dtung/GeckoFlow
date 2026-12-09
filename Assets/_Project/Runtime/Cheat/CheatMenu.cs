#if !DISABLE_CHEATS
using System;
using System.Collections.Generic;

namespace SnackyGo.Game
{
    /// <summary>Một nút trong hàng cheat. <see cref="ClosePanel"/>: đóng panel trước khi chạy (mở popup, kết thúc ván...).
    /// <see cref="Confirm"/>: bấm 2 lần mới chạy (lần 1 hiện câu hỏi) để không lỡ tay (xóa save...).</summary>
    public readonly struct CheatButton
    {
        public readonly string Label;
        public readonly Func<string> DynamicLabel;
        public readonly Action Click;
        public readonly bool ClosePanel;
        public readonly string Confirm;

        public CheatButton(string label, Action click, bool closePanel = false, string confirm = null)
        {
            Label = label;
            DynamicLabel = null;
            Click = click;
            ClosePanel = closePanel;
            Confirm = confirm;
        }

        public CheatButton(Func<string> label, Action click, bool closePanel = false)
        {
            Label = null;
            DynamicLabel = label;
            Click = click;
            ClosePanel = closePanel;
            Confirm = null;
        }

        public string Text => DynamicLabel != null ? DynamicLabel() : Label;
    }

    /// <summary>
    /// Danh sách cheat chia theo tab (thứ tự thêm = thứ tự hiện). Cheat Panel trong game (<see cref="CheatPanel"/>) và
    /// Debug Panel trong Editor (Tools/SnackyGo/Debug Panel, Ctrl + Shift + D) cùng đọc <see cref="Current"/> nên luôn giống nhau.
    /// Mỗi feature có 1 class XxxCheats trong Runtime/Cheat với hàm Register(CheatMenu, ...) gọi từ <see cref="Cheats.Install"/>.
    /// Bố cục 1 tab: Header (chữ vàng) rồi các hàng nút (Row: nhiều nút 1 hàng, Button: 1 nút cả hàng), Picker (chọn số),
    /// Note (chữ nhỏ). <see cref="When"/> làm mờ các mục thêm sau nó tới Header kế tiếp khi điều kiện sai.
    /// </summary>
    public sealed class CheatMenu
    {
        /// <summary>Menu của game đang chạy (null ngoài Play mode hoặc khi chưa cài cheat).</summary>
        public static CheatMenu Current { get; internal set; }

        public enum Kind
        {
            Header,
            Row,
            Picker,
            Note
        }

        public sealed class Item
        {
            public Kind Kind;
            public Func<string> Text;          // Header / Note / nhãn Picker
            public CheatButton[] Buttons;      // Row; Picker: nút áp dụng số đang chọn
            public Action<int>[] PickerApply;  // Picker: hành động nhận số đang chọn (song song Buttons)
            public Func<bool> Enabled;         // null = luôn bật
            public string DisabledNote;        // hiện dưới mục khi bị tắt
            public int Min;
            public Func<int> Max;
            public Func<int> Initial;
            public int Value;                  // Picker: số đang chọn (panel giữ giữa các frame)
        }

        public sealed class Tab
        {
            public string Name;
            public readonly List<Item> Items = new List<Item>();
        }

        private readonly List<Tab> _tabs = new List<Tab>();
        private readonly List<Func<string>> _status = new List<Func<string>>();
        private Func<bool> _when;
        private string _whenNote;

        public IReadOnlyList<Tab> Tabs => _tabs;

        /// <summary>Dòng trạng thái ở đầu panel (vd "Level 3/50 · Trong ván"), mỗi hàm 1 dòng.</summary>
        public IReadOnlyList<Func<string>> StatusLines => _status;

        public void Status(Func<string> line) => _status.Add(line);

        /// <summary>Tiêu đề nhóm (chữ vàng). Kết thúc phạm vi của <see cref="When"/>.</summary>
        public void Header(string tab, string text) => Header(tab, () => text);

        public void Header(string tab, Func<string> text)
        {
            _when = null;
            _whenNote = null;
            Add(tab, new Item { Kind = Kind.Header, Text = text });
        }

        /// <summary>Các mục thêm sau (tới Header kế tiếp) chỉ bấm được khi <paramref name="enabled"/> đúng; sai thì hiện <paramref name="note"/>.</summary>
        public void When(Func<bool> enabled, string note = null)
        {
            _when = enabled;
            _whenNote = note;
        }

        /// <summary>1 hàng nhiều nút chia đều chiều ngang.</summary>
        public void Row(string tab, params CheatButton[] buttons) => Add(tab, new Item { Kind = Kind.Row, Buttons = buttons });

        /// <summary>1 nút cả hàng.</summary>
        public void Button(string tab, string label, Action click, bool closePanel = false, string confirm = null) =>
            Row(tab, new CheatButton(label, click, closePanel, confirm));

        /// <summary>Nút bật / tắt: nhãn "<paramref name="label"/>: BẬT / TẮT".</summary>
        public void Toggle(string tab, string label, Func<bool> get, Action<bool> set) =>
            Row(tab, new CheatButton(() => $"{label}: {(get() ? "BẬT" : "TẮT")}", () => set(!get())));

        /// <summary>
        /// Chọn 1 số trong [min, max] bằng -10 / -1 / +1 / +10 (vd level), rồi 1 hàng nút dùng số đó.
        /// <paramref name="initial"/>: số hiện lúc mở panel (vd level hiện tại).
        /// </summary>
        public void Picker(string tab, string label, int min, Func<int> max, Func<int> initial, params (string label, Action<int> apply, bool closePanel)[] actions)
        {
            var buttons = new CheatButton[actions.Length];
            var apply = new Action<int>[actions.Length];
            for (int i = 0; i < actions.Length; i++)
            {
                buttons[i] = new CheatButton(actions[i].label, null, actions[i].closePanel);
                apply[i] = actions[i].apply;
            }
            Add(tab, new Item
            {
                Kind = Kind.Picker, Text = () => label, Min = min, Max = max, Initial = initial, Value = min,
                Buttons = buttons, PickerApply = apply
            });
        }

        /// <summary>Chữ nhỏ (giải thích, số liệu).</summary>
        public void Note(string tab, Func<string> text) => Add(tab, new Item { Kind = Kind.Note, Text = text });

        /// <summary>Đặt lại số đang chọn của mọi Picker về <c>Initial</c> (panel gọi lúc mở).</summary>
        public void ResetPickers()
        {
            foreach (Tab t in _tabs)
            {
                foreach (Item item in t.Items)
                {
                    if (item.Kind == Kind.Picker) item.Value = Clamp(item, item.Initial != null ? item.Initial() : item.Min);
                }
            }
        }

        public static int Clamp(Item picker, int value)
        {
            int max = picker.Max != null ? Math.Max(picker.Min, picker.Max()) : int.MaxValue;
            return Math.Min(max, Math.Max(picker.Min, value));
        }

        public static bool IsEnabled(Item item) => item.Enabled == null || item.Enabled();

        private void Add(string tab, Item item)
        {
            if (item.Kind != Kind.Header)
            {
                item.Enabled = _when;
                item.DisabledNote = _whenNote;
            }
            GetTab(tab).Items.Add(item);
        }

        private Tab GetTab(string name)
        {
            foreach (Tab t in _tabs)
            {
                if (t.Name == name) return t;
            }
            var tab = new Tab { Name = name };
            _tabs.Add(tab);
            return tab;
        }
    }
}
#endif
