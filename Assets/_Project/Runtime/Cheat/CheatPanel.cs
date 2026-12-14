#if !DISABLE_CHEATS
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SnackyGo.Game
{
    /// <summary>
    /// Cheat Panel trong game (chạy cả bản build APK): bấm nhanh 3 lần vào góc trên trái màn hình
    /// (hoặc phím F1 / ` khi có bàn phím) để mở. Vẽ các tab của <see cref="CheatMenu.Current"/> nên giống hệt Debug Panel trong Editor.
    /// Vẽ bằng IMGUI, tự tạo lúc mở game, không cần đặt gì vào scene. Lúc mở có 1 Canvas trong suốt phủ
    /// toàn màn hình để chặn chạm xuống UI / màn chơi bên dưới.
    /// Muốn bỏ hẳn khỏi bản phát hành: thêm Scripting Define Symbol DISABLE_CHEATS.
    /// </summary>
    public class CheatPanel : MonoBehaviour
    {
        // Vùng bấm mở panel: góc trên trái (tỉ lệ theo màn hình), đủ 3 lần, mỗi lần cách nhau không quá TapGap giây
        private const float ZoneWidth = 0.25f;
        private const float ZoneHeight = 0.08f;
        private const int TapsToOpen = 3;
        private const float TapGap = 0.5f;

        private const int TabsPerRow = 4;
        private const float RefWidth = 720f; // kích thước tham chiếu để phóng chữ / nút theo màn hình
        private const string PrefShowFps = "Debug_ShowFps";

        private bool _open;
        private int _tab;
        private int _taps;
        private float _lastTap;
        private Vector2 _scroll;
        private object _confirming; // nút Confirm đang chờ bấm lần 2

        private float _fpsTimer;
        private int _fpsFrames;
        private float _worstFrame;

        private GameObject _blocker;
        private bool _stylesReady;
        private float _stylesScale;
        private GUIStyle _box, _title, _label, _small, _button, _tabOn, _tabOff, _tabEmpty, _fpsStyle;

        public static CheatPanel Instance { get; private set; }

        /// <summary>FPS đo được (cập nhật mỗi 0.5 giây).</summary>
        public static float Fps { get; private set; }

        /// <summary>Frame lâu nhất trong 0.5 giây gần nhất (ms), để bắt giật mà FPS trung bình che mất.</summary>
        public static float WorstMs { get; private set; }

        /// <summary>Hiện bộ đếm FPS góc trên phải (nhớ qua lần mở sau).</summary>
        public static bool ShowFps
        {
            get => PlayerPrefs.GetInt(PrefShowFps, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(PrefShowFps, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public bool IsOpen => _open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("[CheatPanel]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CheatPanel>();
        }

        private void OnDestroy()
        {
            if (_blocker != null) Destroy(_blocker);
            if (Instance == this) Instance = null;
            PerfStats.Dispose();
        }

        private void Update()
        {
            UpdateFps();
            if (!_open) DetectOpenGesture();
        }

        // ---------- Mở panel ----------

        private void DetectOpenGesture()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.f1Key.wasPressedThisFrame || kb.backquoteKey.wasPressedThisFrame))
            {
                SetOpen(true);
                return;
            }

            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            Vector2 p = pointer.position.ReadValue();
            bool inZone = p.x <= Screen.width * ZoneWidth && p.y >= Screen.height * (1f - ZoneHeight);
            if (!inZone)
            {
                _taps = 0;
                return;
            }

            float now = Time.unscaledTime;
            _taps = now - _lastTap <= TapGap ? _taps + 1 : 1;
            _lastTap = now;
            if (_taps < TapsToOpen) return;
            _taps = 0;
            SetOpen(true);
        }

        public void SetOpen(bool open)
        {
            if (open && CheatMenu.Current == null) return; // chưa cài cheat (scene không có GameBootstrap)
            _open = open;
            _confirming = null;
            if (open)
            {
                CheatMenu.Current.ResetPickers();
                _scroll = Vector2.zero;
            }
            SetBlocker(open);
        }

        // Canvas trong suốt sortingOrder cao nhất: Button / popup bên dưới không nhận chạm,
        // input của màn chơi thấy con trỏ đang trên UI nên cũng không nhận thao tác
        private void SetBlocker(bool on)
        {
            if (on && _blocker == null)
            {
                _blocker = new GameObject("[CheatPanel Blocker]", typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
                DontDestroyOnLoad(_blocker);
                Canvas canvas = _blocker.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = short.MaxValue;
                _blocker.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            }
            if (_blocker != null) _blocker.SetActive(on);
        }

        // ---------- FPS ----------

        private void UpdateFps()
        {
            _fpsFrames++;
            float dt = Time.unscaledDeltaTime;
            _fpsTimer += dt;
            if (dt > _worstFrame) _worstFrame = dt;
            if (_fpsTimer < 0.5f) return;
            Fps = _fpsFrames / _fpsTimer;
            WorstMs = _worstFrame * 1000f;
            _fpsFrames = 0;
            _fpsTimer = 0f;
            _worstFrame = 0f;
            PerfStats.Sync(ShowFps);
        }

        // ---------- Vẽ ----------

        private void OnGUI()
        {
            bool showFps = ShowFps;
            if (!_open && !showFps) return;

            float scale = Mathf.Max(0.75f, Mathf.Min(Screen.width, Screen.height) / RefWidth);
            BuildStyles(scale);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            // Chừa tai thỏ / thanh trạng thái (safeArea tính từ dưới lên)
            Rect safe = Screen.safeArea;
            float top = (Screen.height - safe.yMax) / scale;
            float bottom = safe.yMin / scale;

            if (showFps)
            {
                GUI.Label(new Rect(w - 330f, top + 6f, 320f, 108f), $"{Fps:0} FPS · tệ nhất {WorstMs:0} ms\n{PerfStats.Line()}", _fpsStyle);
            }

            CheatMenu menu = CheatMenu.Current;
            if (!_open || menu == null) return;

            Rect panel = new Rect(12f, top + 12f, w - 24f, h - top - bottom - 24f);
            GUI.Box(panel, GUIContent.none, _box);
            GUILayout.BeginArea(new Rect(panel.x + 12f, panel.y + 12f, panel.width - 24f, panel.height - 24f));
            float tabWidth = (panel.width - 24f - 4f * (TabsPerRow + 1)) / TabsPerRow; // margin 4 giữa các nút (IMGUI gộp margin kề nhau) và 2 mép

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Cheat Panel", _title);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Đóng ✕", _button, GUILayout.Width(150f))) SetOpen(false);
            }
            string status = StatusText(menu);
            if (status.Length > 0) GUILayout.Label(status, _small);
            GUILayout.Space(6f);

            IReadOnlyList<CheatMenu.Tab> tabs = menu.Tabs;
            _tab = Mathf.Clamp(_tab, 0, Mathf.Max(0, tabs.Count - 1));
            // Nhiều tab thì xuống dòng, mỗi hàng TabsPerRow tab cho vừa màn điện thoại dọc
            for (int row = 0; row < tabs.Count; row += TabsPerRow)
            {
                using (new GUILayout.HorizontalScope())
                {
                    for (int i = row; i < row + TabsPerRow; i++)
                    {
                        if (i >= tabs.Count)
                        {
                            GUILayout.Label(GUIContent.none, _tabEmpty, GUILayout.Width(tabWidth)); // ô trống giữ độ rộng tab đều
                            continue;
                        }
                        if (GUILayout.Button(tabs[i].Name, i == _tab ? _tabOn : _tabOff, GUILayout.Width(tabWidth)))
                        {
                            _tab = i;
                            _scroll = Vector2.zero;
                            _confirming = null;
                        }
                    }
                }
            }
            GUILayout.Space(8f);

            HandleDragScroll();
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUIStyle.none);
            if (tabs.Count > 0) DrawTab(tabs[_tab]);
            GUILayout.Space(20f);
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        // IMGUI không tự cuộn bằng ngón tay: kéo dọc thì dịch nội dung
        private void HandleDragScroll()
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDrag)
            {
                _scroll.y = Mathf.Max(0f, _scroll.y - e.delta.y);
                e.Use();
            }
            else if (e.type == EventType.ScrollWheel)
            {
                _scroll.y = Mathf.Max(0f, _scroll.y + e.delta.y * 20f);
                e.Use();
            }
        }

        public static string StatusText(CheatMenu menu)
        {
            var lines = new List<string>();
            foreach (var line in menu.StatusLines)
            {
                string s = line();
                if (!string.IsNullOrEmpty(s)) lines.Add(s);
            }
            return string.Join("\n", lines);
        }

        private void DrawTab(CheatMenu.Tab tab)
        {
            List<CheatMenu.Item> items = tab.Items;
            for (int i = 0; i < items.Count; i++)
            {
                CheatMenu.Item item = items[i];
                bool enabled = CheatMenu.IsEnabled(item);
                GUI.enabled = enabled;
                switch (item.Kind)
                {
                    case CheatMenu.Kind.Header:
                        GUI.enabled = true;
                        Header(item.Text());
                        break;
                    case CheatMenu.Kind.Note:
                        GUILayout.Label(item.Text(), _small);
                        break;
                    case CheatMenu.Kind.Row:
                        DrawRow(item);
                        break;
                    case CheatMenu.Kind.Picker:
                        DrawPicker(item);
                        break;
                }
                GUI.enabled = true;

                // Ghi chú "chỉ dùng được khi..." hiện 1 lần, sau mục cuối của nhóm bị tắt
                bool lastOfGroup = i + 1 >= items.Count || items[i + 1].Enabled != item.Enabled;
                if (!enabled && lastOfGroup && !string.IsNullOrEmpty(item.DisabledNote)) GUILayout.Label(item.DisabledNote, _small);
            }
        }

        private void DrawRow(CheatMenu.Item item)
        {
            CheatButton[] buttons = item.Buttons;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (_confirming != null && _confirming == (object)buttons[i].Click && buttons[i].Confirm != null)
                {
                    // Bấm 2 lần mới chạy (lần 1 hiện câu hỏi) để không lỡ tay
                    GUILayout.Label(buttons[i].Confirm, _small);
                    using (new GUILayout.HorizontalScope())
                    {
                        if (Btn("XÁC NHẬN")) Run(buttons[i], null, 0);
                        if (Btn("Hủy")) _confirming = null;
                    }
                    return;
                }
            }
            using (new GUILayout.HorizontalScope())
            {
                foreach (CheatButton b in buttons)
                {
                    if (!Btn(b.Text)) continue;
                    if (b.Confirm != null) _confirming = b.Click;
                    else Run(b, null, 0);
                }
            }
        }

        private void DrawPicker(CheatMenu.Item item)
        {
            item.Value = CheatMenu.Clamp(item, item.Value);
            GUILayout.Label(item.Text(), _small); // nhãn dài để dòng riêng, giữa hàng chỉ hiện số
            using (new GUILayout.HorizontalScope())
            {
                if (Btn("-10")) item.Value = CheatMenu.Clamp(item, item.Value - 10);
                if (Btn("-1")) item.Value = CheatMenu.Clamp(item, item.Value - 1);
                GUILayout.Label(item.Value.ToString(), _title, GUILayout.Width(110f));
                if (Btn("+1")) item.Value = CheatMenu.Clamp(item, item.Value + 1);
                if (Btn("+10")) item.Value = CheatMenu.Clamp(item, item.Value + 10);
            }
            using (new GUILayout.HorizontalScope())
            {
                for (int i = 0; i < item.Buttons.Length; i++)
                {
                    if (Btn(item.Buttons[i].Text)) Run(item.Buttons[i], item.PickerApply[i], item.Value);
                }
            }
        }

        private void Run(CheatButton button, System.Action<int> apply, int value)
        {
            _confirming = null;
            if (button.ClosePanel) SetOpen(false);
            button.Click?.Invoke();
            apply?.Invoke(value);
        }

        // ---------- Style ----------

        private bool Btn(string text) => GUILayout.Button(text, _button);

        private void Header(string text)
        {
            GUILayout.Space(10f);
            GUILayout.Label(text, _label);
        }

        private void BuildStyles(float scale)
        {
            if (_stylesReady && Mathf.Approximately(_stylesScale, scale)) return;
            _stylesReady = true;
            _stylesScale = scale;

            Texture2D bg = Solid(new Color(0.08f, 0.09f, 0.12f, 0.96f));
            Texture2D btn = Solid(new Color(0.22f, 0.25f, 0.32f, 1f));
            Texture2D btnDown = Solid(new Color(0.35f, 0.55f, 0.9f, 1f));
            Texture2D tabOn = Solid(new Color(0.3f, 0.5f, 0.85f, 1f));

            _box = new GUIStyle { normal = { background = bg } };
            _title = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, normal = { textColor = Color.white } };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.4f) } };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true, normal = { textColor = new Color(0.8f, 0.82f, 0.88f) } };
            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 21,
                fixedHeight = 60f,
                margin = new RectOffset(4, 4, 4, 4),
                normal = { background = btn, textColor = Color.white },
                hover = { background = btn, textColor = Color.white },
                active = { background = btnDown, textColor = Color.white },
            };
            _tabOff = new GUIStyle(_button) { fontStyle = FontStyle.Bold, fontSize = 19, fixedHeight = 52f };
            _tabEmpty = new GUIStyle(_tabOff) { normal = { background = null }, hover = { background = null }, active = { background = null } };
            _tabOn = new GUIStyle(_tabOff) { normal = { background = tabOn, textColor = Color.white }, hover = { background = tabOn, textColor = Color.white } };
            _fpsStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { background = Solid(new Color(0f, 0f, 0f, 0.55f)), textColor = Color.green },
            };
        }

        private static Texture2D Solid(Color c)
        {
            Texture2D t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }
}
#endif
