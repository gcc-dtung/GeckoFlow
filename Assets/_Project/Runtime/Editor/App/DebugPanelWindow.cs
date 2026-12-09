using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Game
{
    /// <summary>
    /// Tools → SnackyGo → Debug Panel (Ctrl + Shift + D): cùng nội dung với Cheat Panel trong game (<see cref="CheatMenu.Current"/>),
    /// mỗi tab là 1 mục gập / mở, nên không che Game view. Dùng trong Play mode (ngoài Play chỉ xem hướng dẫn).
    /// Gọi cùng lệnh cheat nên hiệu ứng, popup, lưu save chạy như chơi thật. Có thể gắn (dock) cạnh Game view.
    /// </summary>
    public class DebugPanelWindow : EditorWindow
    {
        private Vector2 _scroll;
        private readonly Dictionary<string, bool> _folds = new Dictionary<string, bool>();
        private object _confirming;
#if !DISABLE_CHEATS
        private CheatMenu _menu;
#endif

        [MenuItem("Tools/SnackyGo/Debug Panel %#d", priority = 20)] // Ctrl + Shift + D
        public static void Open()
        {
            DebugPanelWindow w = GetWindow<DebugPanelWindow>("Debug Panel");
            w.minSize = new Vector2(300, 360);
        }

        // Cập nhật số liệu hiển thị khi đang chơi
        private void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying) Repaint();
        }

#if !DISABLE_CHEATS
        private void OnGUI()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Bấm Play để dùng Debug Panel.\nPhím tắt mở cửa sổ: Ctrl + Shift + D.\nTrong game / bản build: bấm nhanh 3 lần góc trên trái (hoặc F1).", MessageType.Info);
                if (GUILayout.Button("Play", GUILayout.Height(28))) EditorApplication.isPlaying = true;
                return;
            }

            CheatMenu menu = CheatMenu.Current;
            if (menu == null)
            {
                EditorGUILayout.HelpBox("Chưa cài cheat: scene đang chạy không có GameBootstrap.", MessageType.Warning);
                return;
            }

            if (_menu != menu)
            {
                _menu = menu; // lần Play mới: Picker về số hiện tại (vd level đang chơi)
                menu.ResetPickers();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            string status = CheatPanel.StatusText(menu);
            if (status.Length > 0) EditorGUILayout.HelpBox(status, MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Mở Cheat Panel trong Game view") && CheatPanel.Instance != null) CheatPanel.Instance.SetOpen(true);
            }
            foreach (CheatMenu.Tab tab in menu.Tabs) DrawTab(tab);
            EditorGUILayout.EndScrollView();
        }

        private void DrawTab(CheatMenu.Tab tab)
        {
            if (!_folds.TryGetValue(tab.Name, out bool fold)) fold = true;
            EditorGUILayout.Space(4);
            fold = EditorGUILayout.Foldout(fold, tab.Name, true, EditorStyles.foldoutHeader);
            _folds[tab.Name] = fold;
            if (!fold) return;

            List<CheatMenu.Item> items = tab.Items;
            for (int i = 0; i < items.Count; i++)
            {
                CheatMenu.Item item = items[i];
                bool enabled = CheatMenu.IsEnabled(item);
                using (new EditorGUI.DisabledScope(!enabled && item.Kind != CheatMenu.Kind.Header))
                {
                    switch (item.Kind)
                    {
                        case CheatMenu.Kind.Header:
                            EditorGUILayout.LabelField(item.Text(), EditorStyles.miniBoldLabel);
                            break;
                        case CheatMenu.Kind.Note:
                            EditorGUILayout.LabelField(item.Text(), EditorStyles.wordWrappedMiniLabel);
                            break;
                        case CheatMenu.Kind.Row:
                            DrawRow(item);
                            break;
                        case CheatMenu.Kind.Picker:
                            DrawPicker(item);
                            break;
                    }
                }
                bool lastOfGroup = i + 1 >= items.Count || items[i + 1].Enabled != item.Enabled;
                if (!enabled && lastOfGroup && !string.IsNullOrEmpty(item.DisabledNote)) EditorGUILayout.LabelField(item.DisabledNote, EditorStyles.miniLabel);
            }
        }

        private void DrawRow(CheatMenu.Item item)
        {
            foreach (CheatButton b in item.Buttons)
            {
                if (_confirming == null || _confirming != (object)b.Click || b.Confirm == null) continue;
                EditorGUILayout.HelpBox(b.Confirm, MessageType.Warning);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("XÁC NHẬN")) Run(b, null, 0);
                    if (GUILayout.Button("Hủy")) _confirming = null;
                }
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (CheatButton b in item.Buttons)
                {
                    if (!GUILayout.Button(b.Text)) continue;
                    if (b.Confirm != null) _confirming = b.Click;
                    else Run(b, null, 0);
                }
            }
        }

        private static void DrawPicker(CheatMenu.Item item)
        {
            int max = item.Max != null ? Mathf.Max(item.Min, item.Max()) : item.Min + 100;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(item.Text(), GUILayout.Width(60));
                item.Value = EditorGUILayout.IntSlider(CheatMenu.Clamp(item, item.Value), item.Min, max);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < item.Buttons.Length; i++)
                {
                    if (GUILayout.Button(item.Buttons[i].Text)) item.PickerApply[i]?.Invoke(item.Value);
                }
            }
        }

        // Editor window không che Game view nên ClosePanel chỉ đóng Cheat Panel trong game (nếu đang mở)
        private void Run(CheatButton b, System.Action<int> apply, int value)
        {
            _confirming = null;
            if (b.ClosePanel && CheatPanel.Instance != null && CheatPanel.Instance.IsOpen) CheatPanel.Instance.SetOpen(false);
            b.Click?.Invoke();
            apply?.Invoke(value);
        }
#else
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Cheat đang tắt (DISABLE_CHEATS). Bật lại: Tools/SnackyGo/Cheats/Enable Cheats.", MessageType.Info);
        }
#endif
    }
}
