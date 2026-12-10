using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cửa sổ Editor thiết kế màn chơi SnackyGo (<c>Tools/SnackyGo/Level Editor</c>):
    /// vẽ tường / lỗ / tắc kè trực tiếp trên lưới, sửa thuộc tính và đoạn màu,
    /// xem bảng cân bằng màu theo thời gian thực, kiểm tra bằng <see cref="LevelValidator"/> và chạy Play-test ngay trên scene Main.
    /// </summary>
    public class LevelEditorWindow : EditorWindow
    {
        private const string LevelsFolder = "Assets/_Project/Data/Levels";
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        private const string FallbackDatabasePath = "Assets/_Project/Data/Config/LevelDatabase.asset";
        private const string LastPathPrefKey = "SnackyGo.LevelEditor.LastAssetPath";
        private const int MaxUndoSteps = 50;

        private const float MinCellSize = 24f;
        private const float MaxCellSize = 40f;
        private const float SwatchWidth = 42f;
        private const float SwatchHeight = 28f;

        private static readonly int BoardGridControlHint = "SnackyGoLevelEditorBoardGrid".GetHashCode();

        private static readonly string[] ToolLabels = { "Tường", "Lỗ", "Tắc kè", "Đá", "Ổ nhả", "Sàn màu", "Xóa", "Chọn" };
        private static readonly string[] HoleKindLabels = { "Thường (normal)", "Vĩnh viễn (perm)" };
        private static readonly string[] HoleKindValues = { "normal", "perm" };
        private static readonly string[] LockColorLabels = { "Không", "Vàng (gold)", "Bạc (silver)", "Đồng (bronze)" };
        private static readonly string[] LockColorValues =
        {
            string.Empty,
            MechanicKeys.LockGold,
            MechanicKeys.LockSilver,
            MechanicKeys.LockBronze,
        };
        private static readonly string[] IntroMechanicSuggestions =
        {
            "frozen_gecko",
            "frozen_hole",
            "rock",
            "lock_key",
            "spawner",
            MechanicKeys.HiddenColor,
            MechanicKeys.Nested,
            MechanicKeys.ColorFloor,
            MechanicKeys.Linked,
        };

        private static readonly Color GridBorderColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        private static readonly Color EmptyCellColor = new Color(0.28f, 0.28f, 0.31f, 1f);
        private static readonly Color WallCellColor = new Color(0.13f, 0.13f, 0.16f, 1f);
        private static readonly Color WallCrossColor = new Color(0.32f, 0.32f, 0.36f, 1f);
        private static readonly Color RockCellColor = new Color(0.55f, 0.57f, 0.62f, 1f);
        private static readonly Color IceBorderColor = new Color(0.55f, 0.88f, 1f, 1f);
        private static readonly Color IceBadgeBgColor = new Color(0.14f, 0.52f, 0.78f, 0.92f);
        private static readonly Color HiddenBadgeBgColor = new Color(242f / 255f, 240f / 255f, 234f / 255f, 1f);
        private static readonly Color LockGoldColor = new Color(255f / 255f, 201f / 255f, 40f / 255f, 1f);
        private static readonly Color LockSilverColor = new Color(212f / 255f, 221f / 255f, 232f / 255f, 1f);
        private static readonly Color LockBronzeColor = new Color(208f / 255f, 138f / 255f, 74f / 255f, 1f);
        private static readonly Color SelectionHighlightColor = new Color(1f, 0.88f, 0.18f, 1f);
        private static readonly Color ErrorRowTint = new Color(0.85f, 0.2f, 0.2f, 0.22f);
        private static readonly Color ErrorTextColor = new Color(1f, 0.42f, 0.42f, 1f);
        private static readonly Color OkTextColor = new Color(0.45f, 0.9f, 0.48f, 1f);

        private enum EditTool
        {
            Wall = 0,
            Hole = 1,
            Gecko = 2,
            Rock = 3,
            Spawner = 4,
            Floor = 5,
            Erase = 6,
            Select = 7,
        }

        private readonly struct PictureOption
        {
            public readonly string Id;
            public readonly string Label;
            public readonly PictureData Data;

            public PictureOption(string id, string label, PictureData data)
            {
                Id = id;
                Label = label;
                Data = data;
            }
        }

        private LevelData _level;
        private string _assetPath = string.Empty;
        private bool _dirty;

        private readonly List<LevelData> _undoStack = new List<LevelData>();
        private readonly List<PictureOption> _pictureOptions = new List<PictureOption>();
        private readonly Dictionary<string, Color> _paletteColorMap = new Dictionary<string, Color>();
        private readonly List<string> _validationErrors = new List<string>();

        private LevelDatabase _database;
        private string[] _pictureLabels = Array.Empty<string>();
        private PictureData _currentPicture;
        private bool _paletteTunerOpen;
        private int _widenPerSide = -1;
        private int _widenFillIndex = -1;
        private List<ColorBalance> _balance = new List<ColorBalance>();
        private bool _validationDirty = true;

        private EditTool _tool = EditTool.Gecko;
        private string _selectedColorKey = string.Empty;
        private string _holeKind = "normal";
        private int _geckoValue = 10;
        private bool _autoSuggestValue = true;
        private int _rockN = 3;
        private int _spawnerN = 2;
        private int _spawnerValue = 10;
        private int _spawnerLen = 3;
        private int _introSuggestionIdx;
        private bool _eraseFloors;

        private CellKind _selectedKind = CellKind.Empty;
        private int _selectedIndex = -1;

        private bool _isDraggingBoard;
        private bool _wallDragTargetState;
        private bool _floorDragRemoveMode;
        private int _activeGeckoIndex = -1;
        private int _lastDragRow = -1;
        private int _lastDragCol = -1;
        private bool _dragModified;
        private LevelData _dragPreState;

        private Vector2 _scrollPos;

        private GUIStyle _centeredBoldStyle;
        private GUIStyle _errorLabelStyle;
        private GUIStyle _okLabelStyle;
        private GUIStyle _miniBoldCenteredStyle;

        /// <summary>Mở hoặc đưa cửa sổ Level Editor lên phía trước.</summary>
        [MenuItem("Tools/SnackyGo/Level Editor", priority = 110)]
        public static void Open()
        {
            LevelEditorWindow window = GetWindow<LevelEditorWindow>("Level Editor");
            window.minSize = new Vector2(460f, 560f);
            window.Show();
        }

        /// <summary>Lưu các thay đổi chưa lưu khi Unity yêu cầu đóng cửa sổ có cờ <c>hasUnsavedChanges</c>.</summary>
        public override void SaveChanges()
        {
            if (SaveLevel(saveAs: false))
            {
                base.SaveChanges();
            }
        }

        private void OnEnable()
        {
            saveChangesMessage = "Màn chơi đang sửa có thay đổi chưa lưu. Bạn có muốn lưu lại không?";
            RefreshDatabaseAndPictures();

            if (_level == null)
            {
                string lastPath = EditorPrefs.GetString(LastPathPrefKey, string.Empty);
                if (!string.IsNullOrEmpty(lastPath) && LoadFromAssetPath(lastPath, recordPref: false))
                {
                    return;
                }

                CreateNewLevelInternal();
            }
            else
            {
                ResolveCurrentPicture();
                UpdateTitle();
            }
        }

        private void OnFocus()
        {
            RefreshDatabaseAndPictures();
            ResolveCurrentPicture();
            _validationDirty = true;
        }

        private void OnGUI()
        {
            EnsureStyles();

            if (_level == null)
            {
                CreateNewLevelInternal();
            }

            if (_level.board == null)
            {
                _level.board = new BoardData { rows = 7, cols = 7 };
            }

            HandleKeyboardShortcuts();
            EnsureValidationFresh();

            DrawToolbar();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            DrawLevelProperties();
            EditorGUILayout.Space(6f);
            DrawToolAndPalette();
            EditorGUILayout.Space(6f);
            _paletteTunerOpen = EditorGUILayout.Foldout(_paletteTunerOpen, "Chỉnh màu hiển thị (áp cho cả game)", true, EditorStyles.foldoutHeader);
            if (_paletteTunerOpen)
            {
                PaletteTunerGUI.Draw(_currentPicture);
            }

            EditorGUILayout.Space(6f);
            DrawBoardGrid();
            EditorGUILayout.Space(8f);
            DrawSelectedObjectInspector();
            EditorGUILayout.Space(8f);
            DrawValidationSection();
            EditorGUILayout.Space(10f);
            EditorGUILayout.EndScrollView();
        }

        // ---------- 1. Thanh công cụ ----------

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Mới", EditorStyles.toolbarButton, GUILayout.Width(42f)))
                {
                    if (ConfirmDiscardIfDirty())
                    {
                        CreateNewLevelInternal();
                    }
                }

                Rect openRect = GUILayoutUtility.GetRect(new GUIContent("Mở…"), EditorStyles.toolbarDropDown, GUILayout.Width(54f));
                if (EditorGUI.DropdownButton(openRect, new GUIContent("Mở…"), FocusType.Passive, EditorStyles.toolbarDropDown))
                {
                    ShowOpenMenu(openRect);
                }

                if (GUILayout.Button("Lưu", EditorStyles.toolbarButton, GUILayout.Width(42f)))
                {
                    SaveLevel(saveAs: false);
                }

                if (GUILayout.Button("Lưu thành…", EditorStyles.toolbarButton, GUILayout.Width(76f)))
                {
                    SaveLevel(saveAs: true);
                }

                using (new EditorGUI.DisabledScope(_undoStack.Count == 0))
                {
                    string undoLabel = _undoStack.Count > 0 ? $"Hoàn tác ({_undoStack.Count})" : "Hoàn tác";
                    if (GUILayout.Button(undoLabel, EditorStyles.toolbarButton, GUILayout.Width(86f)))
                    {
                        PerformUndo();
                    }
                }

                GUILayout.FlexibleSpace();

                string fileLabel = GetDisplayFileName() + (_dirty ? "*" : string.Empty);
                GUILayout.Label(fileLabel, EditorStyles.miniLabel);

                GUILayout.Space(6f);

                if (GUILayout.Button("▶ Play-test", EditorStyles.toolbarButton, GUILayout.Width(82f)))
                {
                    RunPlayTest();
                }
            }
        }

        private void ShowOpenMenu(Rect dropdownRect)
        {
            GenericMenu menu = new GenericMenu();
            string levelsDir = GetLevelsAbsoluteDirectory();

            if (Directory.Exists(levelsDir))
            {
                string[] files = Directory.GetFiles(levelsDir, "*.json", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < files.Length; i++)
                {
                    string fileName = Path.GetFileName(files[i]);
                    string assetPath = $"{LevelsFolder}/{fileName}";
                    bool isCurrent = string.Equals(assetPath, _assetPath, StringComparison.OrdinalIgnoreCase);
                    menu.AddItem(new GUIContent(fileName), isCurrent, () =>
                    {
                        if (ConfirmDiscardIfDirty())
                        {
                            LoadFromAssetPath(assetPath, recordPref: true);
                        }
                    });
                }

                if (files.Length > 0)
                {
                    menu.AddSeparator(string.Empty);
                }
            }

            menu.AddItem(new GUIContent("Chọn file JSON khác…"), false, OpenFileWithPanel);
            menu.DropDown(dropdownRect);
        }

        private void OpenFileWithPanel()
        {
            if (!ConfirmDiscardIfDirty())
            {
                return;
            }

            string levelsDir = GetLevelsAbsoluteDirectory();
            if (!Directory.Exists(levelsDir))
            {
                levelsDir = Application.dataPath;
            }

            string fullPath = EditorUtility.OpenFilePanel("Mở file màn chơi JSON", levelsDir, "json");
            if (string.IsNullOrEmpty(fullPath))
            {
                return;
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string normalizedFull = Path.GetFullPath(fullPath).Replace('\\', '/');
            string normalizedRoot = Path.GetFullPath(projectRoot).Replace('\\', '/').TrimEnd('/') + "/";

            if (normalizedFull.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                string relativePath = normalizedFull.Substring(normalizedRoot.Length);
                LoadFromAssetPath(relativePath, recordPref: true);
            }
            else
            {
                LoadFromExternalFile(fullPath);
            }
        }

        // ---------- 2. Thuộc tính màn ----------

        private void DrawLevelProperties()
        {
            EditorGUILayout.LabelField("Thuộc tính màn", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUI.BeginChangeCheck();
                string newId = EditorGUILayout.TextField("Mã màn (id)", _level.id ?? string.Empty);
                if (EditorGUI.EndChangeCheck())
                {
                    PushUndo();
                    _level.id = newId;
                    MarkDirty();
                }

                DrawPictureSelector();

                EditorGUI.BeginChangeCheck();
                bool newHard = EditorGUILayout.Toggle("Màn khó (hard)", _level.hard);
                int newTraySlots = EditorGUILayout.IntSlider("Số ô khay (traySlots)", _level.traySlots, 1, TrayModel.MaxSlots);
                int newTimeLimit = Mathf.Max(0, EditorGUILayout.IntField(
                    new GUIContent("Thời gian (giây)", "Timer đếm ngược của màn; 0 = mặc định " + GameplayController.DefaultTimeLimitSeconds + " giây"),
                    _level.timeLimit));
                if (EditorGUI.EndChangeCheck())
                {
                    PushUndo();
                    _level.hard = newHard;
                    _level.traySlots = newTraySlots;
                    _level.timeLimit = newTimeLimit;
                    MarkDirty();
                }

                EditorGUI.BeginChangeCheck();
                int newRows = EditorGUILayout.IntSlider("Số hàng (rows)", _level.board.rows, LevelEditOps.MinBoardSize, LevelEditOps.MaxBoardSize);
                int newCols = EditorGUILayout.IntSlider("Số cột (cols)", _level.board.cols, LevelEditOps.MinBoardSize, LevelEditOps.MaxBoardCols);
                if (EditorGUI.EndChangeCheck())
                {
                    PushUndo();
                    LevelEditOps.ResizeBoard(_level.board, newRows, newCols);
                    ValidateSelection();
                    MarkDirty();
                }

                DrawIntroMechanicsEditor();
            }
        }

        private void DrawIntroMechanicsEditor()
        {
            if (_level.introMechanics == null)
            {
                _level.introMechanics = new List<string>();
            }

            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField("Cơ chế giới thiệu (introMechanics)", EditorStyles.miniBoldLabel);

            for (int i = 0; i < _level.introMechanics.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    string nextKey = EditorGUILayout.TextField(_level.introMechanics[i] ?? string.Empty);
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        _level.introMechanics[i] = nextKey;
                        MarkDirty();
                    }

                    if (GUILayout.Button("-", GUILayout.Width(24f)))
                    {
                        PushUndo();
                        _level.introMechanics.RemoveAt(i);
                        MarkDirty();
                        break;
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _introSuggestionIdx = EditorGUILayout.Popup(_introSuggestionIdx, IntroMechanicSuggestions);
                if (GUILayout.Button("+ Thêm", GUILayout.Width(68f)))
                {
                    string suggestion = IntroMechanicSuggestions[_introSuggestionIdx];
                    if (!_level.introMechanics.Contains(suggestion))
                    {
                        PushUndo();
                        _level.introMechanics.Add(suggestion);
                        MarkDirty();
                    }
                }
            }
        }

        private void DrawPictureSelector()
        {
            if (_pictureOptions.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Không tìm thấy tranh nào trong LevelDatabase. Hãy kiểm tra Assets/_Project/Data/Config/LevelDatabase.asset.",
                    MessageType.Warning);
                return;
            }

            int currentIdx = FindPictureOptionIndex(_level.pictureId);
            if (currentIdx < 0)
            {
                EditorGUILayout.HelpBox(
                    $"Tranh '{_level.pictureId}' không có trong LevelDatabase.",
                    MessageType.Warning);
            }

            EditorGUI.BeginChangeCheck();
            int nextIdx = EditorGUILayout.Popup("Tranh (pictureId)", currentIdx, _pictureLabels);
            if (EditorGUI.EndChangeCheck() && nextIdx >= 0 && nextIdx < _pictureOptions.Count)
            {
                PushUndo();
                _level.pictureId = _pictureOptions[nextIdx].Id;
                ResolveCurrentPicture();
                MarkDirty();
            }
            if (_currentPicture != null)
            {
                EditorGUILayout.LabelField("Kích thước tranh", $"{_currentPicture.width} × {_currentPicture.height} ô (tự vừa khung)");
                DrawWidenPicture();
            }
            EditorGUILayout.HelpBox("Chọn tranh riêng cho từng level. Tranh rộng 15–30 ô, cao 15–32 ô (nới 2 bên tối đa tới 30 cột).", MessageType.Info);
        }

        /// <summary>Nới tranh 2 bên bằng pixel thật cho tranh lấp khung rộng (<see cref="PictureWiden"/>), lưu luôn tranh + màn.</summary>
        private void DrawWidenPicture()
        {
            int suggested = PictureWiden.SuggestColumnsPerSide(_currentPicture.width, _currentPicture.height);
            var keys = new List<string> { "Gương" };
            foreach (PaletteEntry entry in _currentPicture.palette)
            {
                keys.Add(entry.key);
            }

            if (_widenPerSide < 0)
            {
                _widenPerSide = suggested;
            }

            if (_widenFillIndex < 0 || _widenFillIndex >= keys.Count)
            {
                _widenFillIndex = 0;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                _widenPerSide = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Nới 2 bên (cột / bên)", $"Gợi ý {suggested} cột để tranh gần tỉ lệ {PictureWiden.TargetAspect}"), _widenPerSide));
                _widenFillIndex = EditorGUILayout.Popup(_widenFillIndex, keys.ToArray(), GUILayout.Width(64f));
                using (new EditorGUI.DisabledScope(_widenPerSide <= 0 || keys.Count == 0))
                {
                    if (GUILayout.Button("Nới tranh", GUILayout.Width(80f)))
                    {
                        WidenCurrentPicture(_widenPerSide, _widenFillIndex == 0 ? PictureWiden.MirrorFill : keys[_widenFillIndex][0]);
                    }
                }
            }

            int boardSuggested = BoardWiden.SuggestColumnsPerSide(_level, _currentPicture);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent($"Nới bảng: gợi ý {boardSuggested} cột / bên",
                    "Thêm cột trống 2 bên khi bảng đang bị giới hạn theo chiều cao (ô bảng không nhỏ đi)."));
                using (new EditorGUI.DisabledScope(boardSuggested <= 0))
                {
                    if (GUILayout.Button("Nới bảng", GUILayout.Width(80f)))
                    {
                        PushUndo();
                        if (BoardWiden.TryWiden(_level, boardSuggested, out string boardError))
                        {
                            MarkDirty();
                        }
                        else
                        {
                            EditorUtility.DisplayDialog("Nới bảng", boardError, "OK");
                        }
                    }
                }
            }
        }

        private void WidenCurrentPicture(int perSide, char fillKey)
        {
            string path = FindPictureAssetPath(_currentPicture.id);
            if (path == null)
            {
                EditorUtility.DisplayDialog("Nới tranh", $"Không tìm thấy file tranh '{_currentPicture.id}'.", "OK");
                return;
            }

            string how = fillKey == PictureWiden.MirrorFill ? "soi gương cột mép" : $"màu '{fillKey}'";
            if (!EditorUtility.DisplayDialog("Nới tranh",
                    $"Thêm {perSide} cột mỗi bên ({how}). Pixel thêm là pixel thật, cộng đều vào tắc kè cùng màu.\n" +
                    "Ghi thẳng file tranh và lưu màn, không Undo được (dùng git để hoàn tác).", "Nới", "Hủy"))
            {
                return;
            }

            if (!PictureWiden.TryWiden(_currentPicture, _level, perSide, fillKey, out string error))
            {
                EditorUtility.DisplayDialog("Nới tranh", error, "OK");
                return;
            }

            System.IO.File.WriteAllText(path, _currentPicture.ToJson());
            AssetDatabase.ImportAsset(path);
            _widenPerSide = -1;
            MarkDirty();
            SaveLevel(saveAs: false);
        }

        private static string FindPictureAssetPath(string pictureId)
        {
            foreach (string guid in AssetDatabase.FindAssets(pictureId + " t:TextAsset"))
            {
                string candidate = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(candidate) == pictureId)
                {
                    return candidate;
                }
            }

            return null;
        }

        // ---------- 3. Công cụ & Bảng màu ----------

        private void DrawToolAndPalette()
        {
            EditorGUILayout.LabelField("Công cụ", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _tool = (EditTool)GUILayout.Toolbar((int)_tool, ToolLabels, GUILayout.Height(26f));

                EditorGUILayout.Space(4f);
                DrawPaletteSwatches();

                if (_tool == EditTool.Hole)
                {
                    EditorGUILayout.Space(4f);
                    int kindIdx = _holeKind == "perm" ? 1 : 0;
                    int nextKindIdx = EditorGUILayout.Popup("Loại lỗ (kind)", kindIdx, HoleKindLabels);
                    _holeKind = HoleKindValues[nextKindIdx];
                }
                else if (_tool == EditTool.Gecko)
                {
                    EditorGUILayout.Space(4f);
                    _autoSuggestValue = EditorGUILayout.Toggle("Tự tính value còn thiếu", _autoSuggestValue);
                    if (_autoSuggestValue)
                    {
                        int suggested = Mathf.Max(1, LevelEditOps.SuggestValue(_level, _currentPicture, _selectedColorKey));
                        using (new EditorGUI.DisabledScope(true))
                        {
                            EditorGUILayout.IntField("Giá trị (value)", suggested);
                        }
                    }
                    else
                    {
                        _geckoValue = Mathf.Max(1, EditorGUILayout.IntField("Giá trị (value)", _geckoValue));
                    }
                }
                else if (_tool == EditTool.Rock)
                {
                    EditorGUILayout.Space(4f);
                    _rockN = Mathf.Max(1, EditorGUILayout.IntField("Số lượt vỡ (n)", _rockN));
                }
                else if (_tool == EditTool.Spawner)
                {
                    EditorGUILayout.Space(4f);
                    _spawnerN = Mathf.Max(0, EditorGUILayout.IntField("Số lượt chờ (n)", _spawnerN));
                    _spawnerLen = EditorGUILayout.IntSlider("Độ dài thân (len)", _spawnerLen, 1, LevelEditOps.MaxBoardSize);
                    _autoSuggestValue = EditorGUILayout.Toggle("Tự tính value còn thiếu", _autoSuggestValue);
                    if (_autoSuggestValue)
                    {
                        int suggested = Mathf.Max(1, LevelEditOps.SuggestValue(_level, _currentPicture, _selectedColorKey));
                        using (new EditorGUI.DisabledScope(true))
                        {
                            EditorGUILayout.IntField("Giá trị (value)", suggested);
                        }
                    }
                    else
                    {
                        _spawnerValue = Mathf.Max(1, EditorGUILayout.IntField("Giá trị (value)", _spawnerValue));
                    }
                }
                else if (_tool == EditTool.Floor)
                {
                    EditorGUILayout.Space(4f);
                    EditorGUILayout.LabelField(
                        "Bấm / kéo lên ô trống hoặc ô tắc kè để đặt sàn màu đang chọn; bấm lại cùng màu để gỡ.",
                        EditorStyles.wordWrappedMiniLabel);
                }
                else if (_tool == EditTool.Erase)
                {
                    EditorGUILayout.Space(4f);
                    _eraseFloors = EditorGUILayout.Toggle("Xóa sàn màu", _eraseFloors);
                }
            }
        }

        private void DrawPaletteSwatches()
        {
            if (_currentPicture == null || _currentPicture.palette == null || _currentPicture.palette.Count == 0)
            {
                EditorGUILayout.LabelField("Bảng màu: (chưa có tranh)", EditorStyles.miniLabel);
                return;
            }

            EditorGUILayout.LabelField("Bảng màu tranh", EditorStyles.miniBoldLabel);

            float usableWidth = Mathf.Max(160f, position.width - 42f);
            int perRow = Mathf.Max(1, Mathf.FloorToInt(usableWidth / (SwatchWidth + 4f)));
            int count = _currentPicture.palette.Count;

            for (int rowStart = 0; rowStart < count; rowStart += perRow)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    int rowEnd = Mathf.Min(count, rowStart + perRow);
                    for (int i = rowStart; i < rowEnd; i++)
                    {
                        PaletteEntry entry = _currentPicture.palette[i];
                        if (entry == null || string.IsNullOrEmpty(entry.key))
                        {
                            continue;
                        }

                        DrawPaletteSwatchButton(entry.key, ResolveColor(entry.key));
                    }

                    GUILayout.FlexibleSpace();
                }
            }
        }

        private void DrawPaletteSwatchButton(string key, Color color)
        {
            Rect rect = GUILayoutUtility.GetRect(SwatchWidth, SwatchHeight, GUILayout.Width(SwatchWidth), GUILayout.Height(SwatchHeight));
            bool isSelected = string.Equals(_selectedColorKey, key, StringComparison.Ordinal);

            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && rect.Contains(Event.current.mousePosition))
            {
                _selectedColorKey = key;
                Event.current.Use();
                Repaint();
            }

            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, isSelected ? SelectionHighlightColor : GridBorderColor);
                float pad = isSelected ? 3f : 1f;
                Rect inner = new Rect(rect.x + pad, rect.y + pad, rect.width - pad * 2f, rect.height - pad * 2f);
                EditorGUI.DrawRect(inner, color);

                Color prevColor = GUI.contentColor;
                GUI.contentColor = GetContrastTextColor(color);
                GUI.Label(inner, key, _centeredBoldStyle);
                GUI.contentColor = prevColor;
            }
        }

        // ---------- 4. Lưới bảng ----------

        private void DrawBoardGrid()
        {
            BoardData board = _level.board;
            int rows = Mathf.Clamp(board.rows, LevelEditOps.MinBoardSize, LevelEditOps.MaxBoardSize);
            int cols = Mathf.Clamp(board.cols, LevelEditOps.MinBoardSize, LevelEditOps.MaxBoardCols);

            EditorGUILayout.LabelField($"Lưới bảng ({rows}×{cols})", EditorStyles.boldLabel);

            float availableWidth = Mathf.Max(200f, position.width - 44f);
            float cellSize = Mathf.Clamp(Mathf.Floor(availableWidth / cols), MinCellSize, MaxCellSize);
            float gridWidth = cols * cellSize;
            float gridHeight = rows * cellSize;

            Rect gridRect;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                gridRect = GUILayoutUtility.GetRect(gridWidth, gridHeight, GUILayout.Width(gridWidth), GUILayout.Height(gridHeight));
                GUILayout.FlexibleSpace();
            }

            HandleBoardMouseEvents(gridRect, rows, cols, cellSize);

            if (Event.current.type == EventType.Repaint)
            {
                RenderBoardGrid(gridRect, board, rows, cols, cellSize);
            }
        }

        private void HandleBoardMouseEvents(Rect gridRect, int rows, int cols, float cellSize)
        {
            Event e = Event.current;
            int controlId = GUIUtility.GetControlID(BoardGridControlHint, FocusType.Passive, gridRect);

            bool hasCell = TryGetCellFromMouse(gridRect, e.mousePosition, rows, cols, cellSize, out int r, out int c);

            switch (e.type)
            {
                case EventType.MouseDown:
                    if (e.button == 0 && hasCell)
                    {
                        GUIUtility.keyboardControl = 0;
                        GUIUtility.hotControl = controlId;
                        _isDraggingBoard = true;
                        _lastDragRow = r;
                        _lastDragCol = c;
                        _dragModified = false;
                        _activeGeckoIndex = -1;
                        _dragPreState = LevelEditOps.Clone(_level);

                        ApplyToolMouseDown(r, c);

                        e.Use();
                        Repaint();
                    }
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == controlId && _isDraggingBoard)
                    {
                        if (hasCell && (r != _lastDragRow || c != _lastDragCol))
                        {
                            _lastDragRow = r;
                            _lastDragCol = c;
                            ApplyToolMouseDrag(r, c);
                            Repaint();
                        }

                        e.Use();
                    }
                    break;

                case EventType.MouseUp:
                case EventType.Ignore:
                    if (GUIUtility.hotControl == controlId)
                    {
                        GUIUtility.hotControl = 0;
                        FinishBoardDrag();
                        if (e.type == EventType.MouseUp)
                        {
                            e.Use();
                        }

                        Repaint();
                    }
                    break;
            }
        }

        private void ApplyToolMouseDown(int r, int c)
        {
            BoardData board = _level.board;

            switch (_tool)
            {
                case EditTool.Wall:
                {
                    CellKind kind = LevelEditOps.GetCell(board, r, c, out _);
                    if (kind == CellKind.Wall)
                    {
                        _wallDragTargetState = false;
                        if (LevelEditOps.SetWall(board, r, c, false))
                        {
                            _dragModified = true;
                            MarkDirty();
                        }
                    }
                    else if (kind == CellKind.Empty)
                    {
                        _wallDragTargetState = true;
                        if (LevelEditOps.SetWall(board, r, c, true))
                        {
                            _dragModified = true;
                            MarkDirty();
                        }
                    }
                    else
                    {
                        _isDraggingBoard = false;
                    }
                    break;
                }

                case EditTool.Hole:
                {
                    if (!string.IsNullOrEmpty(_selectedColorKey)
                        && LevelEditOps.PlaceHole(board, r, c, _selectedColorKey, _holeKind))
                    {
                        _dragModified = true;
                        _selectedKind = CellKind.Hole;
                        _selectedIndex = board.holes.Count - 1;
                        MarkDirty();
                    }
                    break;
                }

                case EditTool.Gecko:
                {
                    if (string.IsNullOrEmpty(_selectedColorKey))
                    {
                        break;
                    }

                    int value = _autoSuggestValue
                        ? Mathf.Max(1, LevelEditOps.SuggestValue(_level, _currentPicture, _selectedColorKey))
                        : Mathf.Max(1, _geckoValue);
                    int geckoIdx = LevelEditOps.BeginGecko(board, r, c, _selectedColorKey, value);
                    if (geckoIdx >= 0)
                    {
                        _activeGeckoIndex = geckoIdx;
                        _dragModified = true;
                        _selectedKind = CellKind.Gecko;
                        _selectedIndex = geckoIdx;
                        MarkDirty();
                    }
                    break;
                }

                case EditTool.Rock:
                {
                    if (LevelEditOps.PlaceRock(board, r, c, Mathf.Max(1, _rockN)))
                    {
                        _dragModified = true;
                        _selectedKind = CellKind.Object;
                        _selectedIndex = board.objects.Count - 1;
                        MarkDirty();
                    }
                    break;
                }

                case EditTool.Spawner:
                {
                    if (string.IsNullOrEmpty(_selectedColorKey))
                    {
                        break;
                    }

                    int value = _autoSuggestValue
                        ? Mathf.Max(1, LevelEditOps.SuggestValue(_level, _currentPicture, _selectedColorKey))
                        : Mathf.Max(1, _spawnerValue);
                    int len = Mathf.Clamp(_spawnerLen, 1, LevelEditOps.MaxBoardSize);
                    if (LevelEditOps.PlaceSpawner(board, r, c, Mathf.Max(0, _spawnerN), _selectedColorKey, value, len))
                    {
                        _dragModified = true;
                        _selectedKind = CellKind.Object;
                        _selectedIndex = board.objects.Count - 1;
                        MarkDirty();
                    }
                    break;
                }

                case EditTool.Floor:
                {
                    int existingIdx = LevelEditOps.FindFloor(board, r, c);
                    if (existingIdx >= 0
                        && string.Equals(board.floors[existingIdx].color, _selectedColorKey, StringComparison.Ordinal))
                    {
                        _floorDragRemoveMode = true;
                        if (LevelEditOps.RemoveFloor(board, r, c))
                        {
                            _dragModified = true;
                            MarkDirty();
                        }
                    }
                    else if (!string.IsNullOrEmpty(_selectedColorKey))
                    {
                        _floorDragRemoveMode = false;
                        if (LevelEditOps.SetFloor(board, r, c, _selectedColorKey))
                        {
                            _dragModified = true;
                            MarkDirty();
                        }
                    }
                    break;
                }

                case EditTool.Erase:
                {
                    bool erased = LevelEditOps.EraseAt(board, r, c);
                    if (_eraseFloors && LevelEditOps.RemoveFloor(board, r, c))
                    {
                        erased = true;
                    }

                    if (erased)
                    {
                        _dragModified = true;
                        ValidateSelection();
                        MarkDirty();
                    }
                    break;
                }

                case EditTool.Select:
                {
                    CellKind kind = LevelEditOps.GetCell(board, r, c, out int idx);
                    if (kind == CellKind.Gecko || kind == CellKind.Hole || kind == CellKind.Object)
                    {
                        _selectedKind = kind;
                        _selectedIndex = idx;
                    }
                    else
                    {
                        _selectedKind = CellKind.Empty;
                        _selectedIndex = -1;
                    }
                    break;
                }
            }
        }

        private void ApplyToolMouseDrag(int r, int c)
        {
            BoardData board = _level.board;

            switch (_tool)
            {
                case EditTool.Wall:
                    if (LevelEditOps.SetWall(board, r, c, _wallDragTargetState))
                    {
                        _dragModified = true;
                        MarkDirty();
                    }
                    break;

                case EditTool.Gecko:
                    if (_activeGeckoIndex >= 0 && LevelEditOps.ExtendGecko(board, _activeGeckoIndex, r, c))
                    {
                        _dragModified = true;
                        MarkDirty();
                    }
                    break;

                case EditTool.Floor:
                    if (_floorDragRemoveMode)
                    {
                        if (LevelEditOps.RemoveFloor(board, r, c))
                        {
                            _dragModified = true;
                            MarkDirty();
                        }
                    }
                    else if (!string.IsNullOrEmpty(_selectedColorKey)
                        && LevelEditOps.SetFloor(board, r, c, _selectedColorKey))
                    {
                        _dragModified = true;
                        MarkDirty();
                    }
                    break;

                case EditTool.Erase:
                {
                    bool erased = LevelEditOps.EraseAt(board, r, c);
                    if (_eraseFloors && LevelEditOps.RemoveFloor(board, r, c))
                    {
                        erased = true;
                    }

                    if (erased)
                    {
                        _dragModified = true;
                        ValidateSelection();
                        MarkDirty();
                    }
                    break;
                }
            }
        }

        private void FinishBoardDrag()
        {
            if (_dragModified && _dragPreState != null)
            {
                PushUndoSnapshot(_dragPreState);
            }

            _isDraggingBoard = false;
            _activeGeckoIndex = -1;
            _dragModified = false;
            _dragPreState = null;
        }

        private void RenderBoardGrid(Rect gridRect, BoardData board, int rows, int cols, float cellSize)
        {
            // Khung viền lưới.
            EditorGUI.DrawRect(new Rect(gridRect.x - 1f, gridRect.y - 1f, gridRect.width + 2f, gridRect.height + 2f), GridBorderColor);

            // Vẽ các ô nền trống.
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Rect cellRect = GetCellRect(gridRect, r, c, cellSize);
                    EditorGUI.DrawRect(InsetRect(cellRect, 1f), EmptyCellColor);
                }
            }

            // Vẽ nền nhạt của sàn màu trước khi vẽ tắc kè.
            if (board.floors != null)
            {
                for (int i = 0; i < board.floors.Count; i++)
                {
                    FloorData floor = board.floors[i];
                    if (floor == null || floor.r < 0 || floor.r >= rows || floor.c < 0 || floor.c >= cols)
                    {
                        continue;
                    }

                    Rect cellRect = InsetRect(GetCellRect(gridRect, floor.r, floor.c, cellSize), 1f);
                    Color floorColor = ResolveColor(floor.color);
                    Color tint = new Color(floorColor.r, floorColor.g, floorColor.b, 0.25f);
                    EditorGUI.DrawRect(cellRect, tint);
                }
            }

            // Vẽ tường.
            if (board.walls != null)
            {
                Color prevHandleColor = Handles.color;
                for (int i = 0; i < board.walls.Count; i++)
                {
                    CellData wall = board.walls[i];
                    if (wall == null || wall.r < 0 || wall.r >= rows || wall.c < 0 || wall.c >= cols)
                    {
                        continue;
                    }

                    Rect cellRect = InsetRect(GetCellRect(gridRect, wall.r, wall.c, cellSize), 1f);
                    EditorGUI.DrawRect(cellRect, WallCellColor);

                    Handles.color = WallCrossColor;
                    Handles.DrawLine(new Vector3(cellRect.xMin + 3f, cellRect.yMin + 3f), new Vector3(cellRect.xMax - 3f, cellRect.yMax - 3f));
                    Handles.DrawLine(new Vector3(cellRect.xMax - 3f, cellRect.yMin + 3f), new Vector3(cellRect.xMin + 3f, cellRect.yMax - 3f));

                    Color prevContent = GUI.contentColor;
                    GUI.contentColor = new Color(0.75f, 0.75f, 0.8f, 1f);
                    GUI.Label(cellRect, "#", _centeredBoldStyle);
                    GUI.contentColor = prevContent;
                }

                Handles.color = prevHandleColor;
            }

            // Vẽ lỗ.
            if (board.holes != null)
            {
                for (int i = 0; i < board.holes.Count; i++)
                {
                    HoleData hole = board.holes[i];
                    if (hole == null || hole.r < 0 || hole.r >= rows || hole.c < 0 || hole.c >= cols)
                    {
                        continue;
                    }

                    DrawHoleCell(gridRect, hole, i, cellSize);
                }
            }

            // Vẽ tắc kè.
            if (board.geckos != null)
            {
                for (int i = 0; i < board.geckos.Count; i++)
                {
                    GeckoData gecko = board.geckos[i];
                    if (gecko == null || gecko.cells == null || gecko.cells.Count == 0)
                    {
                        continue;
                    }

                    DrawGecko(gridRect, gecko, i, rows, cols, cellSize);
                }
            }

            // Vẽ vật thể cơ chế (đá có số, ổ nhả tắc kè).
            if (board.objects != null)
            {
                for (int i = 0; i < board.objects.Count; i++)
                {
                    ObjectData obj = board.objects[i];
                    if (obj == null || obj.cells == null || obj.cells.Count == 0 || obj.cells[0] == null)
                    {
                        continue;
                    }

                    CellData cell = obj.cells[0];
                    if (cell.r < 0 || cell.r >= rows || cell.c < 0 || cell.c >= cols)
                    {
                        continue;
                    }

                    DrawObjectCell(gridRect, obj, i, cellSize);
                }
            }

            // Vẽ viền màu dày quanh ô sàn màu (vẽ sau cùng để luôn nhìn rõ kể cả khi có tắc kè đứng trên).
            if (board.floors != null)
            {
                for (int i = 0; i < board.floors.Count; i++)
                {
                    FloorData floor = board.floors[i];
                    if (floor == null || floor.r < 0 || floor.r >= rows || floor.c < 0 || floor.c >= cols)
                    {
                        continue;
                    }

                    Rect cellRect = InsetRect(GetCellRect(gridRect, floor.r, floor.c, cellSize), 1f);
                    Color floorColor = ResolveColor(floor.color);
                    DrawRectOutline(cellRect, 3f, floorColor);
                }
            }
        }

        private void DrawObjectCell(Rect gridRect, ObjectData obj, int objectIndex, float cellSize)
        {
            CellData cell = obj.cells[0];
            Rect cellRect = GetCellRect(gridRect, cell.r, cell.c, cellSize);
            bool isSelected = _selectedKind == CellKind.Object && _selectedIndex == objectIndex;

            if (obj.type == MechanicKeys.Rock)
            {
                EditorGUI.DrawRect(InsetRect(cellRect, 1f), isSelected ? SelectionHighlightColor : GridBorderColor);
                EditorGUI.DrawRect(InsetRect(cellRect, isSelected ? 3.5f : 2.5f), RockCellColor);

                Color prevContent = GUI.contentColor;
                GUI.contentColor = GetContrastTextColor(RockCellColor);
                GUI.Label(cellRect, obj.n.ToString(), _centeredBoldStyle);
                GUI.contentColor = prevContent;
                return;
            }

            if (obj.type == MechanicKeys.Spawner)
            {
                string colorKey = obj.spec != null ? obj.spec.color : string.Empty;
                Color spawnerColor = ResolveColor(colorKey);

                EditorGUI.DrawRect(InsetRect(cellRect, 1f), isSelected ? SelectionHighlightColor : Color.white);
                EditorGUI.DrawRect(InsetRect(cellRect, 3f), GridBorderColor);
                EditorGUI.DrawRect(InsetRect(cellRect, 4.5f), spawnerColor);

                Color prevContent = GUI.contentColor;
                GUI.contentColor = GetContrastTextColor(spawnerColor);
                GUI.Label(cellRect, $"S{obj.n}", _miniBoldCenteredStyle);
                GUI.contentColor = prevContent;
            }
        }

        private void DrawHoleCell(Rect gridRect, HoleData hole, int holeIndex, float cellSize)
        {
            Rect cellRect = GetCellRect(gridRect, hole.r, hole.c, cellSize);
            Vector3 center = new Vector3(cellRect.center.x, cellRect.center.y, 0f);
            bool isSelected = _selectedKind == CellKind.Hole && _selectedIndex == holeIndex;

            string primaryKey = hole.colors != null && hole.colors.Count > 0 ? hole.colors[0] : "?";
            Color primaryColor = ResolveColor(primaryKey);

            Color prevHandleColor = Handles.color;

            if (isSelected)
            {
                Handles.color = SelectionHighlightColor;
                Handles.DrawSolidDisc(center, Vector3.forward, cellSize * 0.46f);
            }

            Handles.color = GridBorderColor;
            Handles.DrawSolidDisc(center, Vector3.forward, cellSize * 0.41f);

            Handles.color = primaryColor;
            Handles.DrawSolidDisc(center, Vector3.forward, cellSize * 0.36f);

            // Chấm báo màu kế tiếp nếu lỗ có hàng đợi nhiều màu.
            if (hole.colors != null && hole.colors.Count > 1)
            {
                Color nextColor = ResolveColor(hole.colors[1]);
                Vector3 badgeCenter = new Vector3(cellRect.xMax - cellSize * 0.2f, cellRect.yMin + cellSize * 0.2f, 0f);
                Handles.color = GridBorderColor;
                Handles.DrawSolidDisc(badgeCenter, Vector3.forward, cellSize * 0.14f);
                Handles.color = nextColor;
                Handles.DrawSolidDisc(badgeCenter, Vector3.forward, cellSize * 0.10f);
            }

            Handles.color = prevHandleColor;

            string label = hole.kind == "perm" ? $"{primaryKey}∞" : primaryKey;
            Color prevContent = GUI.contentColor;
            GUI.contentColor = GetContrastTextColor(primaryColor);
            GUI.Label(cellRect, label, _miniBoldCenteredStyle);
            GUI.contentColor = prevContent;

            if (hole.frozen > 0)
            {
                DrawRectOutline(InsetRect(cellRect, 1.5f), 2f, IceBorderColor);
                Rect badgeRect = new Rect(cellRect.xMax - 15f, cellRect.yMax - 13f, 14f, 12f);
                DrawCornerBadge(badgeRect, hole.frozen.ToString(), IceBadgeBgColor, Color.white);
            }
        }

        private void DrawGecko(Rect gridRect, GeckoData gecko, int geckoIndex, int rows, int cols, float cellSize)
        {
            bool isSelected = _selectedKind == CellKind.Gecko && _selectedIndex == geckoIndex;

            // Vẽ từng ô thân theo màu đoạn tương ứng.
            for (int j = 0; j < gecko.cells.Count; j++)
            {
                CellData cell = gecko.cells[j];
                if (cell == null || cell.r < 0 || cell.r >= rows || cell.c < 0 || cell.c >= cols)
                {
                    continue;
                }

                string colorKey = GetGeckoCellColorKey(gecko, j);
                Color cellColor = ResolveColor(colorKey);
                Rect cellRect = GetCellRect(gridRect, cell.r, cell.c, cellSize);

                if (isSelected)
                {
                    EditorGUI.DrawRect(InsetRect(cellRect, 1f), SelectionHighlightColor);
                    EditorGUI.DrawRect(InsetRect(cellRect, 3.5f), cellColor);
                }
                else
                {
                    EditorGUI.DrawRect(InsetRect(cellRect, 2.5f), cellColor);
                }

                if (gecko.frozen > 0)
                {
                    DrawRectOutline(InsetRect(cellRect, isSelected ? 3.5f : 1.5f), 2f, IceBorderColor);
                }
            }

            // Vẽ đường nối giữa tâm các ô liên tiếp để thấy rõ thứ tự đầu -> đuôi.
            if (gecko.cells.Count >= 2)
            {
                Color prevHandleColor = Handles.color;

                for (int j = 0; j < gecko.cells.Count - 1; j++)
                {
                    CellData a = gecko.cells[j];
                    CellData b = gecko.cells[j + 1];
                    if (a == null || b == null)
                    {
                        continue;
                    }

                    Rect rectA = GetCellRect(gridRect, a.r, a.c, cellSize);
                    Rect rectB = GetCellRect(gridRect, b.r, b.c, cellSize);
                    Vector3 pA = new Vector3(rectA.center.x, rectA.center.y, 0f);
                    Vector3 pB = new Vector3(rectB.center.x, rectB.center.y, 0f);

                    Handles.color = new Color(0f, 0f, 0f, 0.55f);
                    Handles.DrawAAPolyLine(5f, pA, pB);

                    Handles.color = new Color(1f, 1f, 1f, 0.85f);
                    Handles.DrawAAPolyLine(2.5f, pA, pB);
                }

                Handles.color = prevHandleColor;
            }

            // Vẽ chữ "H" ở ô đầu tiên (cells[0]) cùng huy hiệu băng / chìa nếu có.
            CellData head = gecko.cells[0];
            if (head != null && head.r >= 0 && head.r < rows && head.c >= 0 && head.c < cols)
            {
                Rect headRect = GetCellRect(gridRect, head.r, head.c, cellSize);
                Color headColor = ResolveColor(GetGeckoCellColorKey(gecko, 0));
                Color prevContent = GUI.contentColor;
                GUI.contentColor = GetContrastTextColor(headColor);
                GUI.Label(headRect, "H", _centeredBoldStyle);
                GUI.contentColor = prevContent;

                if (gecko.frozen > 0)
                {
                    Rect iceBadge = new Rect(headRect.xMin + 1f, headRect.yMax - 13f, 20f, 12f);
                    DrawCornerBadge(iceBadge, $"B{gecko.frozen}", IceBadgeBgColor, Color.white);
                }

                if (gecko.hidden > 0)
                {
                    Rect hiddenBadge = new Rect(headRect.xMin + 1f, headRect.yMin + 1f, 20f, 12f);
                    DrawCornerBadge(hiddenBadge, $"?{gecko.hidden}", HiddenBadgeBgColor, Color.black);
                }

                if (!string.IsNullOrEmpty(gecko.keyColor))
                {
                    Color keyBg = ResolveLockEditorColor(gecko.keyColor);
                    Rect keyBadge = new Rect(headRect.xMax - 14f, headRect.yMin + 1f, 13f, 12f);
                    DrawCornerBadge(keyBadge, "C", keyBg, GetContrastTextColor(keyBg));
                }
            }

            // Vẽ huy hiệu lõi màu lồng nhau ở ô giữa thân nếu có lớp bên trong.
            if (gecko.inner != null && gecko.inner.Count > 0 && gecko.inner[0] != null)
            {
                CellData mid = gecko.cells[gecko.cells.Count / 2];
                if (mid != null && mid.r >= 0 && mid.r < rows && mid.c >= 0 && mid.c < cols)
                {
                    Rect midRect = GetCellRect(gridRect, mid.r, mid.c, cellSize);
                    Vector3 midCenter = new Vector3(midRect.center.x, midRect.center.y, 0f);
                    Color innerColor = ResolveColor(gecko.inner[0].color);
                    Color prevHandleColor = Handles.color;
                    Handles.color = GridBorderColor;
                    Handles.DrawSolidDisc(midCenter, Vector3.forward, cellSize * 0.24f);
                    Handles.color = innerColor;
                    Handles.DrawSolidDisc(midCenter, Vector3.forward, cellSize * 0.19f);
                    Handles.color = prevHandleColor;

                    if (gecko.inner.Count > 1)
                    {
                        Color prevContent = GUI.contentColor;
                        GUI.contentColor = GetContrastTextColor(innerColor);
                        GUI.Label(midRect, gecko.inner.Count.ToString(), _miniBoldCenteredStyle);
                        GUI.contentColor = prevContent;
                    }
                }
            }

            // Vẽ huy hiệu khóa "K" ở ô giữa thân nếu tắc kè bị khóa.
            if (!string.IsNullOrEmpty(gecko.lockColor))
            {
                CellData mid = gecko.cells[gecko.cells.Count / 2];
                if (mid != null && mid.r >= 0 && mid.r < rows && mid.c >= 0 && mid.c < cols)
                {
                    Rect midRect = GetCellRect(gridRect, mid.r, mid.c, cellSize);
                    Color lockBg = ResolveLockEditorColor(gecko.lockColor);
                    Rect lockBadge = new Rect(midRect.xMax - 14f, midRect.yMax - 13f, 13f, 12f);
                    DrawCornerBadge(lockBadge, "K", lockBg, GetContrastTextColor(lockBg));
                }
            }
        }

        // ---------- 5. Đối tượng đang chọn ----------

        private void DrawSelectedObjectInspector()
        {
            EditorGUILayout.LabelField("Đối tượng đang chọn", EditorStyles.boldLabel);
            ValidateSelection();

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (_selectedKind == CellKind.Gecko)
                {
                    DrawSelectedGeckoInspector(_level.board.geckos[_selectedIndex]);
                }
                else if (_selectedKind == CellKind.Hole)
                {
                    DrawSelectedHoleInspector(_level.board.holes[_selectedIndex]);
                }
                else if (_selectedKind == CellKind.Object)
                {
                    DrawSelectedBoardObjectInspector(_level.board.objects[_selectedIndex]);
                }
                else
                {
                    EditorGUILayout.LabelField(
                        "Chưa chọn đối tượng. Dùng công cụ Chọn rồi bấm vào tắc kè, lỗ, đá hoặc ổ nhả trên bảng.",
                        EditorStyles.wordWrappedMiniLabel);
                }
            }
        }

        private void DrawSelectedGeckoInspector(GeckoData gecko)
        {
            int cellCount = gecko.cells != null ? gecko.cells.Count : 0;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Tắc kè #{_selectedIndex} ({cellCount} ô thân)", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(cellCount < 2))
                {
                    if (GUILayout.Button("Đảo đầu ↔ đuôi", GUILayout.Width(115f)))
                    {
                        PushUndo();
                        LevelEditOps.ReverseGecko(gecko);
                        MarkDirty();
                    }
                }

                if (GUILayout.Button("Xóa", GUILayout.Width(54f)))
                {
                    PushUndo();
                    _level.board.geckos.RemoveAt(_selectedIndex);
                    ClearSelection();
                    MarkDirty();
                    return;
                }
            }

            if (gecko.segs == null)
            {
                gecko.segs = new List<SegmentData>();
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Cơ chế tắc kè:", EditorStyles.miniBoldLabel);

            EditorGUI.BeginChangeCheck();
            int nextFrozen = EditorGUILayout.IntSlider("Đóng băng (frozen)", gecko.frozen, 0, 9);
            int nextHidden = EditorGUILayout.IntSlider("Giấu màu (hidden)", gecko.hidden, 0, 9);
            string nextLock = DrawLockColorPopup("Ổ khóa (lockColor)", gecko.lockColor);
            string nextKey = DrawLockColorPopup("Mang chìa (keyColor)", gecko.keyColor);
            if (EditorGUI.EndChangeCheck())
            {
                PushUndo();
                gecko.frozen = nextFrozen;
                gecko.hidden = nextHidden;
                gecko.lockColor = nextLock;
                gecko.keyColor = nextKey;
                MarkDirty();
            }

            if (gecko.inner == null)
            {
                gecko.inner = new List<InnerLayerData>();
            }

            string[] paletteKeys = GetPaletteKeysArray();

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Các lớp bên trong (lồng nhau, từ ngoài vào trong):", EditorStyles.miniBoldLabel);

            for (int i = 0; i < gecko.inner.Count; i++)
            {
                InnerLayerData layer = gecko.inner[i];
                if (layer == null)
                {
                    continue;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"#{i + 1}", GUILayout.Width(24f));

                    EditorGUI.BeginChangeCheck();
                    string nextLayerColor = DrawColorKeyPopup(layer.color, paletteKeys, 58f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        layer.color = nextLayerColor;
                        MarkDirty();
                    }

                    EditorGUILayout.LabelField("Value", GUILayout.Width(38f));
                    EditorGUI.BeginChangeCheck();
                    int nextLayerValue = EditorGUILayout.IntField(layer.value, GUILayout.Width(56f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        layer.value = Mathf.Max(1, nextLayerValue);
                        MarkDirty();
                    }

                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button("-", GUILayout.Width(24f)))
                    {
                        PushUndo();
                        gecko.inner.RemoveAt(i);
                        MarkDirty();
                        break;
                    }
                }
            }

            using (new EditorGUI.DisabledScope(paletteKeys.Length == 0))
            {
                if (GUILayout.Button("+ Thêm lớp trong", GUILayout.Width(130f)))
                {
                    PushUndo();
                    string layerColor = !string.IsNullOrEmpty(_selectedColorKey) ? _selectedColorKey : paletteKeys[0];
                    int suggested = Mathf.Max(1, LevelEditOps.SuggestValue(_level, _currentPicture, layerColor));
                    gecko.inner.Add(new InnerLayerData
                    {
                        color = layerColor,
                        value = suggested,
                    });
                    MarkDirty();
                }
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Các đoạn màu (từ đầu tới đuôi):", EditorStyles.miniBoldLabel);

            for (int i = 0; i < gecko.segs.Count; i++)
            {
                SegmentData seg = gecko.segs[i];
                if (seg == null)
                {
                    continue;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"#{i + 1}", GUILayout.Width(24f));

                    // Chọn màu theo palette.
                    EditorGUI.BeginChangeCheck();
                    string nextColor = DrawColorKeyPopup(seg.color, paletteKeys, 58f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        seg.color = nextColor;
                        LevelEditOps.NormalizeSegments(gecko);
                        MarkDirty();
                    }

                    EditorGUILayout.LabelField("Value", GUILayout.Width(38f));
                    EditorGUI.BeginChangeCheck();
                    int nextValue = EditorGUILayout.IntField(seg.value, GUILayout.Width(56f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        seg.value = Mathf.Max(1, nextValue);
                        LevelEditOps.NormalizeSegments(gecko);
                        MarkDirty();
                    }

                    EditorGUILayout.LabelField("Len", GUILayout.Width(26f));
                    EditorGUI.BeginChangeCheck();
                    int nextLen = EditorGUILayout.IntField(seg.len, GUILayout.Width(42f));
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        ApplySegmentLengthEdit(gecko, i, Mathf.Max(1, nextLen));
                        LevelEditOps.NormalizeSegments(gecko);
                        MarkDirty();
                        break;
                    }

                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(gecko.segs.Count <= 1))
                    {
                        if (GUILayout.Button("-", GUILayout.Width(24f)))
                        {
                            PushUndo();
                            gecko.segs.RemoveAt(i);
                            LevelEditOps.NormalizeSegments(gecko);
                            MarkDirty();
                            break;
                        }
                    }
                }
            }

            EditorGUILayout.Space(2f);
            bool canAddSeg = cellCount > gecko.segs.Count && paletteKeys.Length > 0;
            using (new EditorGUI.DisabledScope(!canAddSeg))
            {
                if (GUILayout.Button("+ Thêm đoạn màu", GUILayout.Width(130f)))
                {
                    PushUndo();
                    AddSegmentToGecko(gecko, paletteKeys);
                    LevelEditOps.NormalizeSegments(gecko);
                    MarkDirty();
                }
            }
        }

        private void ApplySegmentLengthEdit(GeckoData gecko, int segIndex, int newLen)
        {
            int oldLen = gecko.segs[segIndex].len;
            int delta = newLen - oldLen;
            gecko.segs[segIndex].len = newLen;

            // Khi sửa độ dài của chính đoạn cuối, bù trừ lần lượt vào các đoạn đứng trước (giữ mỗi đoạn >= 1).
            if (segIndex == gecko.segs.Count - 1 && gecko.segs.Count > 1 && delta != 0)
            {
                if (delta > 0)
                {
                    int remaining = delta;
                    for (int i = segIndex - 1; i >= 0 && remaining > 0; i--)
                    {
                        int available = gecko.segs[i].len - 1;
                        if (available > 0)
                        {
                            int take = Mathf.Min(available, remaining);
                            gecko.segs[i].len -= take;
                            remaining -= take;
                        }
                    }
                }
                else
                {
                    gecko.segs[segIndex - 1].len -= delta;
                }
            }
        }

        private void AddSegmentToGecko(GeckoData gecko, string[] paletteKeys)
        {
            // Chia đôi đoạn dài nhất (ưu tiên từ cuối lên) có len > 1 để nhường chỗ cho đoạn mới (vd 4 ô → [2, 2]).
            int donorIdx = -1;
            int maxLen = 1;
            for (int i = gecko.segs.Count - 1; i >= 0; i--)
            {
                if (gecko.segs[i] != null && gecko.segs[i].len > maxLen)
                {
                    maxLen = gecko.segs[i].len;
                    donorIdx = i;
                }
            }

            int newLen = 1;
            if (donorIdx >= 0)
            {
                int take = Mathf.Max(1, gecko.segs[donorIdx].len / 2);
                gecko.segs[donorIdx].len -= take;
                newLen = take;
            }

            string lastColor = gecko.segs.Count > 0 && gecko.segs[gecko.segs.Count - 1] != null
                ? gecko.segs[gecko.segs.Count - 1].color
                : string.Empty;
            string colorKey = !string.IsNullOrEmpty(_selectedColorKey) ? _selectedColorKey : paletteKeys[0];
            if (string.Equals(colorKey, lastColor, StringComparison.Ordinal) && paletteKeys.Length > 1)
            {
                int currentIdx = Array.IndexOf(paletteKeys, colorKey);
                colorKey = paletteKeys[(currentIdx + 1) % paletteKeys.Length];
            }

            int suggested = Mathf.Max(1, LevelEditOps.SuggestValue(_level, _currentPicture, colorKey));
            gecko.segs.Add(new SegmentData
            {
                color = colorKey,
                value = suggested,
                len = newLen,
            });
        }

        private void DrawSelectedHoleInspector(HoleData hole)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Lỗ #{_selectedIndex} tại ({hole.r}, {hole.c})", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Xóa", GUILayout.Width(54f)))
                {
                    PushUndo();
                    _level.board.holes.RemoveAt(_selectedIndex);
                    ClearSelection();
                    MarkDirty();
                    return;
                }
            }

            EditorGUI.BeginChangeCheck();
            int kindIdx = hole.kind == "perm" ? 1 : 0;
            int nextKindIdx = EditorGUILayout.Popup("Loại lỗ (kind)", kindIdx, HoleKindLabels);
            int nextFrozen = EditorGUILayout.IntSlider("Đóng băng (frozen)", hole.frozen, 0, 9);
            if (EditorGUI.EndChangeCheck())
            {
                PushUndo();
                hole.kind = HoleKindValues[nextKindIdx];
                hole.frozen = nextFrozen;
                MarkDirty();
            }

            if (hole.colors == null)
            {
                hole.colors = new List<string>();
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Hàng đợi màu:", EditorStyles.miniBoldLabel);

            string[] paletteKeys = GetPaletteKeysArray();
            for (int i = 0; i < hole.colors.Count; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField($"#{i + 1}", GUILayout.Width(24f));

                    EditorGUI.BeginChangeCheck();
                    string nextColor = DrawColorKeyPopup(hole.colors[i], paletteKeys, 70f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        hole.colors[i] = nextColor;
                        MarkDirty();
                    }

                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(hole.colors.Count <= 1))
                    {
                        if (GUILayout.Button("-", GUILayout.Width(24f)))
                        {
                            PushUndo();
                            hole.colors.RemoveAt(i);
                            MarkDirty();
                            break;
                        }
                    }
                }
            }

            using (new EditorGUI.DisabledScope(paletteKeys.Length == 0))
            {
                if (GUILayout.Button("+ Thêm màu vào hàng đợi", GUILayout.Width(170f)))
                {
                    PushUndo();
                    string nextKey = !string.IsNullOrEmpty(_selectedColorKey) ? _selectedColorKey : paletteKeys[0];
                    hole.colors.Add(nextKey);
                    MarkDirty();
                }
            }
        }

        private void DrawSelectedBoardObjectInspector(ObjectData obj)
        {
            if (obj == null)
            {
                ClearSelection();
                return;
            }

            string coordText = obj.cells != null && obj.cells.Count > 0 && obj.cells[0] != null
                ? $"({obj.cells[0].r}, {obj.cells[0].c})"
                : "(?)";
            string typeLabel = obj.type == MechanicKeys.Rock
                ? "Đá có số"
                : obj.type == MechanicKeys.Spawner
                    ? "Ổ nhả tắc kè"
                    : $"Vật thể ({obj.type})";

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"{typeLabel} #{_selectedIndex} tại {coordText}", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Xóa", GUILayout.Width(54f)))
                {
                    PushUndo();
                    _level.board.objects.RemoveAt(_selectedIndex);
                    ClearSelection();
                    MarkDirty();
                    return;
                }
            }

            if (obj.type == MechanicKeys.Rock)
            {
                EditorGUI.BeginChangeCheck();
                int nextN = EditorGUILayout.IntField("Số lượt vỡ (n)", obj.n);
                if (EditorGUI.EndChangeCheck())
                {
                    PushUndo();
                    obj.n = Mathf.Max(1, nextN);
                    MarkDirty();
                }
            }
            else if (obj.type == MechanicKeys.Spawner)
            {
                if (obj.spec == null)
                {
                    obj.spec = new SpawnSpec
                    {
                        color = _selectedColorKey,
                        value = 1,
                        len = 3,
                    };
                }

                string[] paletteKeys = GetPaletteKeysArray();

                EditorGUI.BeginChangeCheck();
                int nextN = EditorGUILayout.IntField("Số lượt chờ (n)", obj.n);
                if (EditorGUI.EndChangeCheck())
                {
                    PushUndo();
                    obj.n = Mathf.Max(0, nextN);
                    MarkDirty();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel("Màu tắc kè (color)");
                    EditorGUI.BeginChangeCheck();
                    string nextColor = DrawColorKeyPopup(obj.spec.color, paletteKeys, 80f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        PushUndo();
                        obj.spec.color = nextColor;
                        MarkDirty();
                    }
                }

                EditorGUI.BeginChangeCheck();
                int nextValue = EditorGUILayout.IntField("Giá trị (value)", obj.spec.value);
                int nextLen = EditorGUILayout.IntSlider("Độ dài thân (len)", obj.spec.len, 1, LevelEditOps.MaxBoardSize);
                if (EditorGUI.EndChangeCheck())
                {
                    PushUndo();
                    obj.spec.value = Mathf.Max(1, nextValue);
                    obj.spec.len = Mathf.Clamp(nextLen, 1, LevelEditOps.MaxBoardSize);
                    MarkDirty();
                }
            }
        }

        private static string DrawLockColorPopup(string label, string currentColor)
        {
            int idx = 0;
            for (int i = 1; i < LockColorValues.Length; i++)
            {
                if (string.Equals(LockColorValues[i], currentColor, StringComparison.Ordinal))
                {
                    idx = i;
                    break;
                }
            }

            int nextIdx = EditorGUILayout.Popup(label, idx, LockColorLabels);
            return LockColorValues[nextIdx];
        }

        private string DrawColorKeyPopup(string currentKey, string[] paletteKeys, float width)
        {
            if (paletteKeys.Length == 0)
            {
                return EditorGUILayout.TextField(currentKey ?? string.Empty, GUILayout.Width(width));
            }

            int selectedIdx = Array.IndexOf(paletteKeys, currentKey);
            if (selectedIdx >= 0)
            {
                int nextIdx = EditorGUILayout.Popup(selectedIdx, paletteKeys, GUILayout.Width(width));
                return paletteKeys[nextIdx];
            }

            string[] extended = new string[paletteKeys.Length + 1];
            extended[0] = string.IsNullOrEmpty(currentKey) ? "(trống)" : $"{currentKey} (!)";
            Array.Copy(paletteKeys, 0, extended, 1, paletteKeys.Length);

            int nextExtendedIdx = EditorGUILayout.Popup(0, extended, GUILayout.Width(width));
            return nextExtendedIdx == 0 ? currentKey : paletteKeys[nextExtendedIdx - 1];
        }

        // ---------- 6. Kiểm tra (Bảng cân bằng & Validator) ----------

        private void DrawValidationSection()
        {
            EditorGUILayout.LabelField("Kiểm tra & Cân bằng màu", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Màu", EditorStyles.miniBoldLabel, GUILayout.Width(32f));
                    EditorGUILayout.LabelField("Khóa", EditorStyles.miniBoldLabel, GUILayout.Width(42f));
                    EditorGUILayout.LabelField("Tranh", EditorStyles.miniBoldLabel, GUILayout.Width(54f));
                    EditorGUILayout.LabelField("Tắc kè", EditorStyles.miniBoldLabel, GUILayout.Width(54f));
                    EditorGUILayout.LabelField("Số con", EditorStyles.miniBoldLabel, GUILayout.Width(50f));
                    EditorGUILayout.LabelField("Số lỗ", EditorStyles.miniBoldLabel, GUILayout.Width(46f));
                    EditorGUILayout.LabelField("Lệch", EditorStyles.miniBoldLabel, GUILayout.ExpandWidth(true));
                }

                for (int i = 0; i < _balance.Count; i++)
                {
                    ColorBalance item = _balance[i];
                    Rect rowRect = EditorGUILayout.BeginHorizontal();
                    if (!item.IsBalanced && Event.current.type == EventType.Repaint)
                    {
                        EditorGUI.DrawRect(rowRect, ErrorRowTint);
                    }

                    Rect swatchRect = GUILayoutUtility.GetRect(24f, 16f, GUILayout.Width(32f));
                    if (Event.current.type == EventType.Repaint)
                    {
                        Rect box = new Rect(swatchRect.x + 2f, swatchRect.y + 1f, 20f, 14f);
                        EditorGUI.DrawRect(box, GridBorderColor);
                        EditorGUI.DrawRect(InsetRect(box, 1f), ResolveColor(item.key));
                    }

                    GUIStyle rowStyle = item.IsBalanced ? EditorStyles.label : _errorLabelStyle;
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(item.key) ? "(trống)" : item.key, rowStyle, GUILayout.Width(42f));
                    EditorGUILayout.LabelField(item.picturePixels.ToString(), rowStyle, GUILayout.Width(54f));
                    EditorGUILayout.LabelField(item.geckoValue.ToString(), rowStyle, GUILayout.Width(54f));
                    EditorGUILayout.LabelField(item.geckoCount.ToString(), rowStyle, GUILayout.Width(50f));
                    EditorGUILayout.LabelField(item.holeCount.ToString(), rowStyle, GUILayout.Width(46f));

                    int delta = item.geckoValue - item.picturePixels;
                    string deltaText = item.IsBalanced ? "Khớp" : delta.ToString("+#;-#;0");
                    EditorGUILayout.LabelField(deltaText, item.IsBalanced ? _okLabelStyle : _errorLabelStyle, GUILayout.ExpandWidth(true));
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUILayout.Space(6f);

                if (_validationErrors.Count == 0)
                {
                    EditorGUILayout.HelpBox("Hợp lệ", MessageType.Info);
                }
                else
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append($"Có {_validationErrors.Count} lỗi:");
                    for (int i = 0; i < _validationErrors.Count; i++)
                    {
                        sb.Append("\n• ").Append(_validationErrors[i]);
                    }

                    EditorGUILayout.HelpBox(sb.ToString(), MessageType.Error);
                }
            }
        }

        // ---------- Nạp / Lưu / Hoàn tác / Play-test ----------

        private void CreateNewLevelInternal()
        {
            string firstPictureId = _pictureOptions.Count > 0 ? _pictureOptions[0].Id : string.Empty;
            _level = new LevelData
            {
                id = "level_new",
                pictureId = firstPictureId,
                hard = false,
                introMechanics = new List<string>(),
                traySlots = 4,
                board = new BoardData
                {
                    rows = 7,
                    cols = 7,
                    walls = new List<CellData>(),
                    holes = new List<HoleData>(),
                    geckos = new List<GeckoData>(),
                    objects = new List<ObjectData>(),
                    floors = new List<FloorData>(),
                },
            };

            _assetPath = string.Empty;
            _undoStack.Clear();
            ClearSelection();
            ResolveCurrentPicture();
            SetDirty(false);
            _validationDirty = true;
            Repaint();
        }

        private bool LoadFromAssetPath(string assetPath, bool recordPref)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return false;
            }

            string fullPath = ToAbsolutePath(assetPath);
            if (!File.Exists(fullPath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(fullPath, Encoding.UTF8);
                LevelData loaded = LevelData.FromJson(json);
                if (loaded.board == null)
                {
                    loaded.board = new BoardData { rows = 7, cols = 7 };
                }

                _level = loaded;
                _assetPath = assetPath.Replace('\\', '/');
                if (recordPref)
                {
                    EditorPrefs.SetString(LastPathPrefKey, _assetPath);
                }

                _undoStack.Clear();
                ClearSelection();
                ResolveCurrentPicture();
                SetDirty(false);
                _validationDirty = true;
                Repaint();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LevelEditorWindow] Không thể mở '{assetPath}': {ex.Message}");
                return false;
            }
        }

        private void LoadFromExternalFile(string fullPath)
        {
            try
            {
                string json = File.ReadAllText(fullPath, Encoding.UTF8);
                LevelData loaded = LevelData.FromJson(json);
                if (loaded.board == null)
                {
                    loaded.board = new BoardData { rows = 7, cols = 7 };
                }

                _level = loaded;
                _assetPath = string.Empty;
                _undoStack.Clear();
                ClearSelection();
                ResolveCurrentPicture();
                SetDirty(true);
                _validationDirty = true;
                Repaint();
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Lỗi mở file", $"Không thể đọc JSON từ '{fullPath}':\n{ex.Message}", "Đóng");
            }
        }

        private bool SaveLevel(bool saveAs)
        {
            if (_level == null)
            {
                return false;
            }

            EnsureValidationFresh();
            if (_validationErrors.Count > 0)
            {
                bool proceed = EditorUtility.DisplayDialog(
                    "Màn chơi còn lỗi kiểm tra",
                    $"Màn chơi hiện có {_validationErrors.Count} lỗi. Bạn vẫn muốn lưu file chứ?",
                    "Vẫn lưu",
                    "Hủy");
                if (!proceed)
                {
                    return false;
                }
            }

            string targetAssetPath;
            if (saveAs)
            {
                Directory.CreateDirectory(GetLevelsAbsoluteDirectory());
                string defaultName = !string.IsNullOrEmpty(_level.id) ? _level.id : "level_new";
                targetAssetPath = EditorUtility.SaveFilePanelInProject(
                    "Lưu màn chơi thành…",
                    defaultName,
                    "json",
                    "Chọn tên file JSON trong thư mục Levels",
                    LevelsFolder);
                if (string.IsNullOrEmpty(targetAssetPath))
                {
                    return false;
                }
            }
            else if (!string.IsNullOrEmpty(_assetPath))
            {
                targetAssetPath = _assetPath;
            }
            else
            {
                string safeId = SanitizeFileName(_level.id);
                targetAssetPath = $"{LevelsFolder}/{safeId}.json";
                string fullCheck = ToAbsolutePath(targetAssetPath);
                if (File.Exists(fullCheck))
                {
                    bool overwrite = EditorUtility.DisplayDialog(
                        "Ghi đè file?",
                        $"File '{targetAssetPath}' đã tồn tại. Bạn có muốn ghi đè không?",
                        "Ghi đè",
                        "Hủy");
                    if (!overwrite)
                    {
                        return false;
                    }
                }
            }

            try
            {
                string fullTargetPath = ToAbsolutePath(targetAssetPath);
                string parentDir = Path.GetDirectoryName(fullTargetPath);
                if (!string.IsNullOrEmpty(parentDir))
                {
                    Directory.CreateDirectory(parentDir);
                }

                UTF8Encoding utf8NoBom = new UTF8Encoding(false);
                File.WriteAllText(fullTargetPath, _level.ToJson(), utf8NoBom);
                AssetDatabase.ImportAsset(targetAssetPath, ImportAssetOptions.ForceUpdate);

                _assetPath = targetAssetPath.Replace('\\', '/');
                EditorPrefs.SetString(LastPathPrefKey, _assetPath);
                SetDirty(false);

                OfferAddToLevelDatabase(_assetPath);
                return true;
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Lỗi lưu file", $"Không thể lưu '{targetAssetPath}':\n{ex.Message}", "Đóng");
                return false;
            }
        }

        private void OfferAddToLevelDatabase(string assetPath)
        {
            if (_database == null)
            {
                RefreshDatabaseAndPictures();
            }

            if (_database == null)
            {
                return;
            }

            TextAsset levelAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            if (levelAsset == null || IsLevelAssetInDatabase(_database, levelAsset))
            {
                return;
            }

            bool add = EditorUtility.DisplayDialog(
                "Thêm vào LevelDatabase?",
                $"Màn '{Path.GetFileName(assetPath)}' chưa có trong danh sách levels của LevelDatabase.\nBạn có muốn thêm vào cuối danh sách không?",
                "Thêm",
                "Không");
            if (!add)
            {
                return;
            }

            SerializedObject so = new SerializedObject(_database);
            SerializedProperty levelsProp = so.FindProperty("levels");
            if (levelsProp == null)
            {
                return;
            }

            int insertIndex = levelsProp.arraySize;
            levelsProp.InsertArrayElementAtIndex(insertIndex);
            levelsProp.GetArrayElementAtIndex(insertIndex).objectReferenceValue = levelAsset;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(_database);
            AssetDatabase.SaveAssets();
        }

        private void RunPlayTest()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog(
                    "Đang chạy Play mode",
                    "Hãy dừng Play mode trước khi bấm Play-test màn đang sửa.",
                    "Đóng");
                return;
            }

            if (_level == null)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !string.Equals(activeScene.path, MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            PlayTestLevel.Set(_level.ToJson());
            EditorApplication.isPlaying = true;
        }

        private void HandleKeyboardShortcuts()
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown)
            {
                return;
            }

            bool modifier = e.control || e.command;
            if (modifier && !e.shift && e.keyCode == KeyCode.Z && !EditorGUIUtility.editingTextField)
            {
                if (_undoStack.Count > 0)
                {
                    PerformUndo();
                    e.Use();
                }
            }
            else if (modifier && !e.shift && e.keyCode == KeyCode.S)
            {
                SaveLevel(saveAs: false);
                e.Use();
            }
        }

        private void PushUndo()
        {
            if (_level == null)
            {
                return;
            }

            PushUndoSnapshot(LevelEditOps.Clone(_level));
        }

        private void PushUndoSnapshot(LevelData snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            _undoStack.Add(snapshot);
            while (_undoStack.Count > MaxUndoSteps)
            {
                _undoStack.RemoveAt(0);
            }
        }

        private void PerformUndo()
        {
            if (_undoStack.Count == 0)
            {
                return;
            }

            int lastIndex = _undoStack.Count - 1;
            _level = _undoStack[lastIndex];
            _undoStack.RemoveAt(lastIndex);

            ResolveCurrentPicture();
            ValidateSelection();
            MarkDirty();
            Repaint();
        }

        private bool ConfirmDiscardIfDirty()
        {
            if (!_dirty)
            {
                return true;
            }

            int choice = EditorUtility.DisplayDialogComplex(
                "Chưa lưu thay đổi",
                $"Màn '{GetDisplayFileName()}' có thay đổi chưa lưu. Bạn có muốn lưu trước không?",
                "Lưu",
                "Hủy",
                "Không lưu");
            if (choice == 0)
            {
                return SaveLevel(saveAs: false);
            }

            return choice == 2;
        }

        // ---------- Quản lý dữ liệu Database & Tranh ----------

        private void RefreshDatabaseAndPictures()
        {
            _database = FindLevelDatabase();
            _pictureOptions.Clear();

            if (_database != null)
            {
                SerializedObject so = new SerializedObject(_database);
                SerializedProperty picturesProp = so.FindProperty("pictures");
                if (picturesProp != null && picturesProp.isArray)
                {
                    for (int i = 0; i < picturesProp.arraySize; i++)
                    {
                        TextAsset asset = picturesProp.GetArrayElementAtIndex(i).objectReferenceValue as TextAsset;
                        if (asset == null || string.IsNullOrWhiteSpace(asset.text))
                        {
                            continue;
                        }

                        try
                        {
                            PictureData parsed = PictureData.FromJson(asset.text);
                            string id = !string.IsNullOrEmpty(parsed.id) ? parsed.id : asset.name;
                            string label = $"{id} ({parsed.width}x{parsed.height})";
                            _pictureOptions.Add(new PictureOption(id, label, parsed));
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[LevelEditorWindow] Bỏ qua tranh lỗi '{asset.name}': {ex.Message}");
                        }
                    }
                }
            }

            _pictureLabels = new string[_pictureOptions.Count];
            for (int i = 0; i < _pictureOptions.Count; i++)
            {
                _pictureLabels[i] = _pictureOptions[i].Label;
            }
        }

        private void ResolveCurrentPicture()
        {
            _currentPicture = null;
            _paletteColorMap.Clear();

            if (_level != null && !string.IsNullOrEmpty(_level.pictureId))
            {
                int idx = FindPictureOptionIndex(_level.pictureId);
                if (idx >= 0)
                {
                    _currentPicture = _pictureOptions[idx].Data;
                }
            }

            if (_currentPicture != null && _currentPicture.palette != null)
            {
                for (int i = 0; i < _currentPicture.palette.Count; i++)
                {
                    PaletteEntry entry = _currentPicture.palette[i];
                    if (entry != null && !string.IsNullOrEmpty(entry.key))
                    {
                        _paletteColorMap[entry.key] = PaletteColors.ParseHex(entry.color);
                    }
                }
            }

            if (string.IsNullOrEmpty(_selectedColorKey) || !_paletteColorMap.ContainsKey(_selectedColorKey))
            {
                _selectedColorKey = _currentPicture != null
                    && _currentPicture.palette != null
                    && _currentPicture.palette.Count > 0
                    && _currentPicture.palette[0] != null
                        ? _currentPicture.palette[0].key
                        : string.Empty;
            }

            _validationDirty = true;
        }

        private void EnsureValidationFresh()
        {
            if (!_validationDirty)
            {
                return;
            }

            _validationDirty = false;
            _balance = LevelEditOps.ComputeBalance(_level, _currentPicture);
            _validationErrors.Clear();
            LevelValidator.CheckStructure(_level, _currentPicture, _validationErrors);
            LevelValidator.CheckColorInvariant(_level, _currentPicture, _validationErrors);
        }

        // ---------- Hàm tiện ích ----------

        private void MarkDirty()
        {
            SetDirty(true);
            _validationDirty = true;
        }

        private void SetDirty(bool dirty)
        {
            _dirty = dirty;
            hasUnsavedChanges = dirty;
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            titleContent = new GUIContent($"Level Editor – {GetDisplayFileName()}");
        }

        private string GetDisplayFileName()
        {
            if (!string.IsNullOrEmpty(_assetPath))
            {
                return Path.GetFileName(_assetPath);
            }

            string id = _level != null && !string.IsNullOrEmpty(_level.id) ? _level.id : "level_new";
            return $"{id}.json (mới)";
        }

        private void ClearSelection()
        {
            _selectedKind = CellKind.Empty;
            _selectedIndex = -1;
        }

        private void ValidateSelection()
        {
            if (_level == null || _level.board == null)
            {
                ClearSelection();
                return;
            }

            if (_selectedKind == CellKind.Gecko)
            {
                if (_level.board.geckos == null || _selectedIndex < 0 || _selectedIndex >= _level.board.geckos.Count)
                {
                    ClearSelection();
                }
            }
            else if (_selectedKind == CellKind.Hole)
            {
                if (_level.board.holes == null || _selectedIndex < 0 || _selectedIndex >= _level.board.holes.Count)
                {
                    ClearSelection();
                }
            }
            else if (_selectedKind == CellKind.Object)
            {
                if (_level.board.objects == null || _selectedIndex < 0 || _selectedIndex >= _level.board.objects.Count)
                {
                    ClearSelection();
                }
            }
            else
            {
                ClearSelection();
            }
        }

        private int FindPictureOptionIndex(string pictureId)
        {
            if (string.IsNullOrEmpty(pictureId))
            {
                return -1;
            }

            for (int i = 0; i < _pictureOptions.Count; i++)
            {
                if (string.Equals(_pictureOptions[i].Id, pictureId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private string[] GetPaletteKeysArray()
        {
            if (_currentPicture == null || _currentPicture.palette == null || _currentPicture.palette.Count == 0)
            {
                return Array.Empty<string>();
            }

            List<string> keys = new List<string>(_currentPicture.palette.Count);
            for (int i = 0; i < _currentPicture.palette.Count; i++)
            {
                PaletteEntry entry = _currentPicture.palette[i];
                if (entry != null && !string.IsNullOrEmpty(entry.key))
                {
                    keys.Add(entry.key);
                }
            }

            return keys.ToArray();
        }

        private Color ResolveColor(string key)
        {
            if (!string.IsNullOrEmpty(key) && _paletteColorMap.TryGetValue(key, out Color color))
            {
                return color;
            }

            return PaletteColors.MissingColor;
        }

        private static string GetGeckoCellColorKey(GeckoData gecko, int cellIndex)
        {
            if (gecko.segs == null || gecko.segs.Count == 0)
            {
                return string.Empty;
            }

            int cursor = 0;
            for (int i = 0; i < gecko.segs.Count; i++)
            {
                SegmentData seg = gecko.segs[i];
                if (seg == null)
                {
                    continue;
                }

                cursor += seg.len;
                if (cellIndex < cursor)
                {
                    return seg.color ?? string.Empty;
                }
            }

            SegmentData last = gecko.segs[gecko.segs.Count - 1];
            return last != null ? (last.color ?? string.Empty) : string.Empty;
        }

        private static bool TryGetCellFromMouse(
            Rect gridRect,
            Vector2 mousePos,
            int rows,
            int cols,
            float cellSize,
            out int r,
            out int c)
        {
            r = -1;
            c = -1;
            if (!gridRect.Contains(mousePos))
            {
                return false;
            }

            c = Mathf.FloorToInt((mousePos.x - gridRect.x) / cellSize);
            r = Mathf.FloorToInt((mousePos.y - gridRect.y) / cellSize);
            return r >= 0 && r < rows && c >= 0 && c < cols;
        }

        private static Rect GetCellRect(Rect gridRect, int r, int c, float cellSize)
        {
            return new Rect(gridRect.x + c * cellSize, gridRect.y + r * cellSize, cellSize, cellSize);
        }

        private static Rect InsetRect(Rect rect, float inset)
        {
            return new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2f, rect.height - inset * 2f);
        }

        private static void DrawRectOutline(Rect rect, float thickness, Color color)
        {
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMin, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMax - thickness, rect.width, thickness), color);
            EditorGUI.DrawRect(new Rect(rect.xMin, rect.yMin, thickness, rect.height), color);
            EditorGUI.DrawRect(new Rect(rect.xMax - thickness, rect.yMin, thickness, rect.height), color);
        }

        private void DrawCornerBadge(Rect rect, string text, Color bgColor, Color textColor)
        {
            EditorGUI.DrawRect(rect, GridBorderColor);
            EditorGUI.DrawRect(InsetRect(rect, 1f), bgColor);

            Color prevContent = GUI.contentColor;
            GUI.contentColor = textColor;
            GUI.Label(rect, text, _miniBoldCenteredStyle);
            GUI.contentColor = prevContent;
        }

        private static Color ResolveLockEditorColor(string lockColor)
        {
            switch (lockColor)
            {
                case MechanicKeys.LockGold:
                    return LockGoldColor;
                case MechanicKeys.LockSilver:
                    return LockSilverColor;
                case MechanicKeys.LockBronze:
                    return LockBronzeColor;
                default:
                    return LockGoldColor;
            }
        }

        private static Color GetContrastTextColor(Color bg)
        {
            float luminance = 0.299f * bg.r + 0.587f * bg.g + 0.114f * bg.b;
            return luminance > 0.55f ? Color.black : Color.white;
        }

        private static LevelDatabase FindLevelDatabase()
        {
            string[] guids = AssetDatabase.FindAssets("t:LevelDatabase");
            if (guids != null && guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                LevelDatabase found = AssetDatabase.LoadAssetAtPath<LevelDatabase>(path);
                if (found != null)
                {
                    return found;
                }
            }

            return AssetDatabase.LoadAssetAtPath<LevelDatabase>(FallbackDatabasePath);
        }

        private static bool IsLevelAssetInDatabase(LevelDatabase database, TextAsset asset)
        {
            SerializedObject so = new SerializedObject(database);
            SerializedProperty levelsProp = so.FindProperty("levels");
            if (levelsProp == null || !levelsProp.isArray)
            {
                return false;
            }

            for (int i = 0; i < levelsProp.arraySize; i++)
            {
                if (levelsProp.GetArrayElementAtIndex(i).objectReferenceValue == asset)
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetLevelsAbsoluteDirectory()
        {
            return ToAbsolutePath(LevelsFolder);
        }

        private static string ToAbsolutePath(string assetRelativePath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            return Path.Combine(projectRoot, assetRelativePath);
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "level_new";
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(raw.Length);
            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (Array.IndexOf(invalidChars, ch) < 0 && ch != '/' && ch != '\\')
                {
                    sb.Append(ch);
                }
            }

            return sb.Length > 0 ? sb.ToString() : "level_new";
        }

        private void EnsureStyles()
        {
            if (_centeredBoldStyle == null)
            {
                _centeredBoldStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                };
            }

            if (_miniBoldCenteredStyle == null)
            {
                _miniBoldCenteredStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                };
            }

            if (_errorLabelStyle == null)
            {
                _errorLabelStyle = new GUIStyle(EditorStyles.label);
                _errorLabelStyle.normal.textColor = ErrorTextColor;
            }

            if (_okLabelStyle == null)
            {
                _okLabelStyle = new GUIStyle(EditorStyles.label);
                _okLabelStyle.normal.textColor = OkTextColor;
            }
        }
    }
}
