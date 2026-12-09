using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using SysRandom = System.Random;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Cửa sổ Editor phòng thí nghiệm sinh bản nháp và đo độ khó màn chơi (<c>Tools/SnackyGo/Level Lab</c>, T-024):
    /// chọn tranh từ <see cref="LevelDatabase"/>, nhập <see cref="DraftParams"/>, gắn cơ chế an toàn,
    /// sinh bản nháp kiểm chứng bằng <see cref="LevelPlaytester"/>, xem nhanh lưới, gửi sang Level Editor hoặc lưu JSON.
    /// </summary>
    public class LevelLabWindow : EditorWindow
    {
        private const string LevelsFolder = "Assets/_Project/Data/Levels";
        private const string TempDraftAssetPath = "Assets/_Project/Data/Levels/_levellab_draft.json";
        private const string FallbackDatabasePath = "Assets/_Project/Data/Config/LevelDatabase.asset";
        private const string LevelEditorLastPathPrefKey = "SnackyGo.LevelEditor.LastAssetPath";
        private const int DefaultRandomBotRuns = 50;

        private const float MinCellSize = 24f;
        private const float MaxCellSize = 38f;

        private static readonly string[] LockColorLabels = { "Vàng (gold)", "Bạc (silver)", "Đồng (bronze)" };
        private static readonly string[] LockColorValues =
        {
            MechanicKeys.LockGold,
            MechanicKeys.LockSilver,
            MechanicKeys.LockBronze,
        };

        private static readonly Color GridBorderColor = new Color(0.14f, 0.14f, 0.16f, 1f);
        private static readonly Color EmptyCellColor = new Color(0.28f, 0.28f, 0.31f, 1f);
        private static readonly Color WallCellColor = new Color(0.13f, 0.13f, 0.16f, 1f);
        private static readonly Color RockCellColor = new Color(0.55f, 0.57f, 0.62f, 1f);
        private static readonly Color IceBorderColor = new Color(0.55f, 0.88f, 1f, 1f);
        private static readonly Color IceBadgeBgColor = new Color(0.14f, 0.52f, 0.78f, 0.92f);
        private static readonly Color HiddenOverlayColor = new Color(0.92f, 0.92f, 0.95f, 0.85f);
        private static readonly Color MissingPaletteColor = new Color(0.85f, 0.2f, 0.85f, 1f);
        private static readonly Color OkTextColor = new Color(0.45f, 0.9f, 0.48f, 1f);
        private static readonly Color ErrorTextColor = new Color(1f, 0.42f, 0.42f, 1f);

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

        private LevelDatabase _database;
        private readonly List<PictureOption> _pictureOptions = new List<PictureOption>();
        private string[] _pictureLabels = Array.Empty<string>();
        private int _selectedPictureIndex;
        private readonly Dictionary<string, Color> _paletteColorMap = new Dictionary<string, Color>();

        // Tham số sinh bản nháp.
        private string _levelId = "level_draft_01";
        private int _rows = 7;
        private int _cols = 7;
        private int _geckoCount = 8;
        private int _minLen = 2;
        private int _maxLen = 4;
        private int _wallCount = 2;
        private float _innerHoleRatio = 0.35f;
        private float _outerScale = 2f;
        private float _innerScale = 0.7f;
        private int _traySlots = 4;
        private int _seed = 1;
        private int _maxAttempts = 80;
        private int _maxSeedsToTry = 20;
        private int _holeCount;
        private bool _hard;
        private int _botRuns = DefaultRandomBotRuns;

        // Tùy chọn cơ chế gắn thêm qua MechanicPlacer.
        private bool _showMechanicsFoldout = true;
        private bool _addFrozenGecko;
        private int _frozenGeckoCount = 1;
        private int _frozenGeckoMaxN = 2;

        private bool _addFrozenHole;
        private int _frozenHoleCount = 1;
        private int _frozenHoleMaxN = 2;

        private bool _addRock;
        private int _rockCount = 1;
        private int _rockMaxN = 2;

        private bool _addLockKey;
        private int _lockKeyCount = 1;
        private int _lockColorIndex;

        private bool _addSpawner;
        private int _spawnerLen = 2;

        private bool _addHidden;
        private int _hiddenCount = 1;
        private int _hiddenMaxN = 2;

        private bool _addNested;
        private int _nestedCount = 1;

        private bool _addColorFloor;
        private int _colorFloorCells = 2;

        private bool _addLinked;
        private int _linkedCount = 1;

        // Kết quả bản nháp hiện tại.
        private LevelData _currentDraft;
        private PictureData _currentPicture;
        private List<int> _currentOrder = new List<int>();
        private int _lastUsedSeed;
        private bool _hasMetrics;
        private VerifyResult _verifyResult;
        private BotResult _randomBotResult;
        private BotResult _greedyBotResult;
        private readonly List<string> _validationErrors = new List<string>();
        private readonly List<string> _mechanicLogs = new List<string>();
        private string _statusMessage = string.Empty;
        private MessageType _statusType = MessageType.Info;

        private Vector2 _scrollPos;
        private GUIStyle _centeredBoldStyle;
        private GUIStyle _miniBoldCenteredStyle;
        private GUIStyle _okLabelStyle;
        private GUIStyle _errorLabelStyle;

        /// <summary>Mở cửa sổ Level Lab trong Unity Editor.</summary>
        [MenuItem("Tools/SnackyGo/Level Lab", priority = 115)]
        public static void Open()
        {
            LevelLabWindow window = GetWindow<LevelLabWindow>("Level Lab");
            window.minSize = new Vector2(460f, 580f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshDatabaseAndPictures();
        }

        private void OnFocus()
        {
            RefreshDatabaseAndPictures();
        }

        private void OnGUI()
        {
            EnsureStyles();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawPictureSection();
            EditorGUILayout.Space(6f);
            DrawDraftParamsSection();
            EditorGUILayout.Space(6f);
            DrawMechanicsSection();
            EditorGUILayout.Space(8f);
            DrawActionButtons();

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_statusMessage, _statusType);
            }

            if (_currentDraft != null)
            {
                EditorGUILayout.Space(8f);
                DrawMetricsSection();
                EditorGUILayout.Space(8f);
                DrawGridPreviewSection();
            }

            EditorGUILayout.Space(12f);
            EditorGUILayout.EndScrollView();
        }

        // ---------- 1. Chọn tranh ----------

        private void DrawPictureSection()
        {
            EditorGUILayout.LabelField("Tranh pixel (LevelDatabase)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (_pictureOptions.Count == 0)
                    {
                        EditorGUILayout.HelpBox(
                            "Không tìm thấy tranh trong LevelDatabase. Kiểm tra Assets/_Project/Data/Config/LevelDatabase.asset.",
                            MessageType.Warning);
                    }
                    else
                    {
                        _selectedPictureIndex = Mathf.Clamp(_selectedPictureIndex, 0, _pictureOptions.Count - 1);
                        _selectedPictureIndex = EditorGUILayout.Popup("Tranh", _selectedPictureIndex, _pictureLabels);
                    }

                    if (GUILayout.Button("Nạp lại", GUILayout.Width(64f)))
                    {
                        RefreshDatabaseAndPictures();
                    }
                }

                PictureData selected = GetSelectedPicture();
                if (selected != null)
                {
                    int colorCount = selected.palette != null ? selected.palette.Count : 0;
                    int totalPx = 0;
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < colorCount; i++)
                    {
                        int cnt = selected.CountColor(i);
                        totalPx += cnt;
                        if (i > 0)
                        {
                            sb.Append("  ");
                        }

                        sb.Append(selected.palette[i].key).Append(':').Append(cnt);
                    }

                    EditorGUILayout.LabelField(
                        $"Kích thước: {selected.width}×{selected.height} | Tổng pixel: {totalPx} | Màu ({colorCount}): {sb}",
                        EditorStyles.miniLabel);
                }
            }
        }

        // ---------- 2. Tham số sinh ----------

        private void DrawDraftParamsSection()
        {
            EditorGUILayout.LabelField("Tham số bản nháp (DraftParams)", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                _levelId = EditorGUILayout.TextField("Mã màn (id)", _levelId ?? string.Empty);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _rows = EditorGUILayout.IntSlider("Số hàng (rows)", _rows, 3, 9);
                    _cols = EditorGUILayout.IntSlider("Số cột (cols)", _cols, 3, 9);
                }

                _geckoCount = EditorGUILayout.IntSlider("Số tắc kè (geckoCount)", _geckoCount, 2, 16);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _minLen = EditorGUILayout.IntSlider("Độ dài min", _minLen, 1, 6);
                    _maxLen = EditorGUILayout.IntSlider("Độ dài max", _maxLen, _minLen, 6);
                }

                if (_maxLen < _minLen)
                {
                    _maxLen = _minLen;
                }

                _wallCount = EditorGUILayout.IntSlider("Số tường (wallCount)", _wallCount, 0, 15);
                _holeCount = EditorGUILayout.IntSlider("Số lỗ (0 = tự chọn)", _holeCount, 0, _geckoCount);
                _innerHoleRatio = EditorGUILayout.Slider("Tỉ lệ lỗ trong bảng", _innerHoleRatio, 0f, 1f);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _outerScale = Mathf.Max(0.2f, EditorGUILayout.FloatField("outerScale", _outerScale));
                    _innerScale = Mathf.Max(0.2f, EditorGUILayout.FloatField("innerScale", _innerScale));
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _traySlots = EditorGUILayout.IntSlider("Số ô khay", _traySlots, 1, TrayModel.MaxSlots);
                    _hard = EditorGUILayout.ToggleLeft("Màn khó (☠)", _hard, GUILayout.Width(100f));
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _seed = EditorGUILayout.IntField("Seed bắt đầu", _seed);
                    if (GUILayout.Button("+1", GUILayout.Width(32f)))
                    {
                        _seed++;
                    }

                    _maxSeedsToTry = Mathf.Clamp(EditorGUILayout.IntField("Thử tối đa (seed)", _maxSeedsToTry), 1, 200);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _maxAttempts = Mathf.Clamp(EditorGUILayout.IntField("maxAttempts / seed", _maxAttempts), 10, 300);
                    _botRuns = Mathf.Clamp(EditorGUILayout.IntField("RandomBot (ván)", _botRuns), 5, 200);
                }
            }
        }

        // ---------- 3. Cơ chế gắn thêm ----------

        private void DrawMechanicsSection()
        {
            _showMechanicsFoldout = EditorGUILayout.Foldout(_showMechanicsFoldout, "Gắn cơ chế an toàn (MechanicPlacer)", true, EditorStyles.foldoutHeader);
            if (!_showMechanicsFoldout)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawCountAndMaxNRow("Tắc kè đóng băng", ref _addFrozenGecko, ref _frozenGeckoCount, 1, 3, "n ≤", ref _frozenGeckoMaxN, 1, 5);
                DrawCountAndMaxNRow("Lỗ đóng băng", ref _addFrozenHole, ref _frozenHoleCount, 1, 2, "n ≤", ref _frozenHoleMaxN, 1, 5);
                DrawCountAndMaxNRow("Đá có số", ref _addRock, ref _rockCount, 1, 3, "n ≤", ref _rockMaxN, 1, 5);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _addLockKey = EditorGUILayout.ToggleLeft("Khóa & chìa", _addLockKey, GUILayout.Width(135f));
                    using (new EditorGUI.DisabledScope(!_addLockKey))
                    {
                        EditorGUILayout.LabelField("Chìa:", GUILayout.Width(34f));
                        _lockKeyCount = Mathf.Clamp(EditorGUILayout.IntField(_lockKeyCount, GUILayout.Width(32f)), 1, 3);
                        _lockColorIndex = EditorGUILayout.Popup(_lockColorIndex, LockColorLabels);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _addSpawner = EditorGUILayout.ToggleLeft("Lỗ nhả tắc kè", _addSpawner, GUILayout.Width(135f));
                    using (new EditorGUI.DisabledScope(!_addSpawner))
                    {
                        EditorGUILayout.LabelField("Dài:", GUILayout.Width(34f));
                        _spawnerLen = Mathf.Clamp(EditorGUILayout.IntField(_spawnerLen, GUILayout.Width(32f)), 1, 5);
                    }
                }

                DrawCountAndMaxNRow("Giấu màu", ref _addHidden, ref _hiddenCount, 1, 2, "n ≤", ref _hiddenMaxN, 1, 5);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _addNested = EditorGUILayout.ToggleLeft("Lồng nhau", _addNested, GUILayout.Width(135f));
                    using (new EditorGUI.DisabledScope(!_addNested))
                    {
                        EditorGUILayout.LabelField("Số:", GUILayout.Width(34f));
                        _nestedCount = Mathf.Clamp(EditorGUILayout.IntField(_nestedCount, GUILayout.Width(32f)), 1, 2);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _addColorFloor = EditorGUILayout.ToggleLeft("Sàn màu", _addColorFloor, GUILayout.Width(135f));
                    using (new EditorGUI.DisabledScope(!_addColorFloor))
                    {
                        EditorGUILayout.LabelField("Ô:", GUILayout.Width(34f));
                        _colorFloorCells = Mathf.Clamp(EditorGUILayout.IntField(_colorFloorCells, GUILayout.Width(32f)), 1, 5);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _addLinked = EditorGUILayout.ToggleLeft("Dính nối đuôi", _addLinked, GUILayout.Width(135f));
                    using (new EditorGUI.DisabledScope(!_addLinked))
                    {
                        EditorGUILayout.LabelField("Cặp:", GUILayout.Width(34f));
                        _linkedCount = Mathf.Clamp(EditorGUILayout.IntField(_linkedCount, GUILayout.Width(32f)), 1, 2);
                    }
                }
            }
        }

        private static void DrawCountAndMaxNRow(
            string label,
            ref bool enabled,
            ref int count,
            int minCount,
            int maxCount,
            string nLabel,
            ref int maxN,
            int minN,
            int maxNLimit)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                enabled = EditorGUILayout.ToggleLeft(label, enabled, GUILayout.Width(135f));
                using (new EditorGUI.DisabledScope(!enabled))
                {
                    EditorGUILayout.LabelField("SL:", GUILayout.Width(24f));
                    count = Mathf.Clamp(EditorGUILayout.IntField(count, GUILayout.Width(32f)), minCount, maxCount);
                    EditorGUILayout.LabelField(nLabel, GUILayout.Width(28f));
                    maxN = Mathf.Clamp(EditorGUILayout.IntField(maxN, GUILayout.Width(32f)), minN, maxNLimit);
                }
            }
        }

        // ---------- 4. Nút thao tác ----------

        private void DrawActionButtons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(GetSelectedPicture() == null))
                {
                    if (GUILayout.Button("Sinh", GUILayout.Height(30f)))
                    {
                        GenerateAndEvaluate();
                    }
                }

                using (new EditorGUI.DisabledScope(_currentDraft == null || _currentPicture == null))
                {
                    if (GUILayout.Button("Đo lại Bot", GUILayout.Height(30f), GUILayout.Width(86f)))
                    {
                        EvaluateCurrentDraft();
                    }

                    if (GUILayout.Button("Gửi sang Level Editor", GUILayout.Height(30f), GUILayout.Width(150f)))
                    {
                        SendToLevelEditor();
                    }

                    if (GUILayout.Button("Lưu JSON", GUILayout.Height(30f), GUILayout.Width(84f)))
                    {
                        SaveDraftJson();
                    }
                }
            }
        }

        // ---------- 5. Số liệu kiểm chứng & Bot ----------

        private void DrawMetricsSection()
        {
            EditorGUILayout.LabelField($"Kết quả (Seed {_lastUsedSeed})", EditorStyles.boldLabel);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (_hasMetrics)
                {
                    EditorGUILayout.LabelField(_verifyResult.ToString(), _verifyResult.Won ? _okLabelStyle : _errorLabelStyle);
                    EditorGUILayout.LabelField($"RandomBot ({_randomBotResult.Runs} ván): {_randomBotResult}", EditorStyles.label);
                    EditorGUILayout.LabelField($"GreedyBot: {_greedyBotResult}", _greedyBotResult.Wins > 0 ? _okLabelStyle : _errorLabelStyle);
                }

                if (_currentOrder != null && _currentOrder.Count > 0)
                {
                    StringBuilder sb = new StringBuilder("Thứ tự giải: ");
                    for (int i = 0; i < _currentOrder.Count; i++)
                    {
                        if (i > 0)
                        {
                            sb.Append(" → ");
                        }

                        sb.Append('#').Append(_currentOrder[i]);
                    }

                    EditorGUILayout.LabelField(sb.ToString(), EditorStyles.wordWrappedMiniLabel);
                }

                if (_mechanicLogs.Count > 0)
                {
                    EditorGUILayout.Space(2f);
                    EditorGUILayout.LabelField("Cơ chế đã thử gắn:", EditorStyles.miniBoldLabel);
                    for (int i = 0; i < _mechanicLogs.Count; i++)
                    {
                        EditorGUILayout.LabelField("• " + _mechanicLogs[i], EditorStyles.miniLabel);
                    }
                }

                if (_validationErrors.Count == 0)
                {
                    EditorGUILayout.LabelField("LevelValidator: Hợp lệ (cấu trúc + bất biến màu).", _okLabelStyle);
                }
                else
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("Lỗi LevelValidator:");
                    for (int i = 0; i < _validationErrors.Count; i++)
                    {
                        sb.Append("\n• ").Append(_validationErrors[i]);
                    }

                    EditorGUILayout.HelpBox(sb.ToString(), MessageType.Error);
                }
            }
        }

        // ---------- 6. Xem nhanh lưới ----------

        private void DrawGridPreviewSection()
        {
            BoardData board = _currentDraft.board;
            if (board == null)
            {
                return;
            }

            int rows = Mathf.Clamp(board.rows, 1, 9);
            int cols = Mathf.Clamp(board.cols, 1, 9);
            int geckoCount = board.geckos != null ? board.geckos.Count : 0;
            int holeCount = board.holes != null ? board.holes.Count : 0;
            int objCount = board.objects != null ? board.objects.Count : 0;

            EditorGUILayout.LabelField(
                $"Xem nhanh lưới ({rows}×{cols} | {geckoCount} tắc kè, {holeCount} lỗ, {objCount} vật thể)",
                EditorStyles.boldLabel);

            float availableWidth = Mathf.Max(180f, position.width - 44f);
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

            if (Event.current.type == EventType.Repaint)
            {
                RenderPreviewGrid(gridRect, board, rows, cols, cellSize);
            }
        }

        private void RenderPreviewGrid(Rect gridRect, BoardData board, int rows, int cols, float cellSize)
        {
            EditorGUI.DrawRect(new Rect(gridRect.x - 1f, gridRect.y - 1f, gridRect.width + 2f, gridRect.height + 2f), GridBorderColor);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Rect cellRect = GetCellRect(gridRect, r, c, cellSize);
                    EditorGUI.DrawRect(InsetRect(cellRect, 1f), EmptyCellColor);
                }
            }

            // Vẽ sàn màu trước.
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
                    Color fc = ResolveColor(floor.color);
                    Color tint = Color.Lerp(EmptyCellColor, fc, 0.35f);
                    EditorGUI.DrawRect(cellRect, tint);
                    DrawRectOutline(cellRect, 1.5f, fc);
                }
            }

            // Vẽ tường.
            if (board.walls != null)
            {
                for (int i = 0; i < board.walls.Count; i++)
                {
                    CellData wall = board.walls[i];
                    if (wall == null || wall.r < 0 || wall.r >= rows || wall.c < 0 || wall.c >= cols)
                    {
                        continue;
                    }

                    Rect cellRect = InsetRect(GetCellRect(gridRect, wall.r, wall.c, cellSize), 1f);
                    EditorGUI.DrawRect(cellRect, WallCellColor);
                    Color prev = GUI.contentColor;
                    GUI.contentColor = new Color(0.75f, 0.75f, 0.8f, 1f);
                    GUI.Label(cellRect, "#", _centeredBoldStyle);
                    GUI.contentColor = prev;
                }
            }

            // Vẽ lỗ.
            if (board.holes != null)
            {
                Color prevHandle = Handles.color;
                for (int i = 0; i < board.holes.Count; i++)
                {
                    HoleData hole = board.holes[i];
                    if (hole == null || hole.r < 0 || hole.r >= rows || hole.c < 0 || hole.c >= cols)
                    {
                        continue;
                    }

                    Rect cellRect = GetCellRect(gridRect, hole.r, hole.c, cellSize);
                    Vector3 center = new Vector3(cellRect.center.x, cellRect.center.y, 0f);
                    string key = hole.colors != null && hole.colors.Count > 0 ? hole.colors[0] : "?";
                    Color col = ResolveColor(key);

                    Handles.color = GridBorderColor;
                    Handles.DrawSolidDisc(center, Vector3.forward, cellSize * 0.41f);
                    Handles.color = col;
                    Handles.DrawSolidDisc(center, Vector3.forward, cellSize * 0.35f);

                    string label = hole.colors != null && hole.colors.Count > 1
                        ? $"{key}×{hole.colors.Count}"
                        : key;

                    Color prevContent = GUI.contentColor;
                    GUI.contentColor = GetContrastTextColor(col);
                    GUI.Label(cellRect, label, _miniBoldCenteredStyle);
                    GUI.contentColor = prevContent;

                    if (hole.frozen > 0)
                    {
                        DrawRectOutline(InsetRect(cellRect, 1.5f), 2f, IceBorderColor);
                        DrawCornerBadge(new Rect(cellRect.xMax - 14f, cellRect.yMax - 13f, 13f, 12f), hole.frozen.ToString(), IceBadgeBgColor, Color.white);
                    }
                }

                Handles.color = prevHandle;
            }

            // Vẽ tắc kè.
            if (board.geckos != null)
            {
                Color prevHandle = Handles.color;
                for (int i = 0; i < board.geckos.Count; i++)
                {
                    GeckoData g = board.geckos[i];
                    if (g == null || g.cells == null || g.cells.Count == 0)
                    {
                        continue;
                    }

                    for (int j = 0; j < g.cells.Count; j++)
                    {
                        CellData cell = g.cells[j];
                        if (cell == null || cell.r < 0 || cell.r >= rows || cell.c < 0 || cell.c >= cols)
                        {
                            continue;
                        }

                        string segKey = GetGeckoCellColorKey(g, j);
                        Color col = ResolveColor(segKey);
                        Rect cellRect = GetCellRect(gridRect, cell.r, cell.c, cellSize);
                        EditorGUI.DrawRect(InsetRect(cellRect, 2.5f), col);

                        if (g.hidden > 0)
                        {
                            EditorGUI.DrawRect(InsetRect(cellRect, 5f), HiddenOverlayColor);
                        }

                        if (g.frozen > 0)
                        {
                            DrawRectOutline(InsetRect(cellRect, 1.5f), 2f, IceBorderColor);
                        }
                    }

                    if (g.cells.Count >= 2)
                    {
                        for (int j = 0; j < g.cells.Count - 1; j++)
                        {
                            Rect rA = GetCellRect(gridRect, g.cells[j].r, g.cells[j].c, cellSize);
                            Rect rB = GetCellRect(gridRect, g.cells[j + 1].r, g.cells[j + 1].c, cellSize);
                            Handles.color = new Color(1f, 1f, 1f, 0.55f);
                            Handles.DrawLine(new Vector3(rA.center.x, rA.center.y, 0f), new Vector3(rB.center.x, rB.center.y, 0f));
                        }
                    }

                    // Nhãn đầu: chỉ số + tổng giá trị.
                    CellData head = g.cells[0];
                    if (head != null && head.r >= 0 && head.r < rows && head.c >= 0 && head.c < cols)
                    {
                        Rect headRect = GetCellRect(gridRect, head.r, head.c, cellSize);
                        Color headCol = g.hidden > 0 ? HiddenOverlayColor : ResolveColor(GetGeckoCellColorKey(g, 0));
                        int totalVal = 0;
                        if (g.segs != null)
                        {
                            for (int s = 0; s < g.segs.Count; s++)
                            {
                                totalVal += g.segs[s].value;
                            }
                        }

                        Color prevContent = GUI.contentColor;
                        GUI.contentColor = GetContrastTextColor(headCol);
                        GUI.Label(headRect, totalVal.ToString(), _miniBoldCenteredStyle);
                        GUI.contentColor = prevContent;

                        // Góc trên trái: chỉ số tắc kè.
                        DrawCornerBadge(new Rect(headRect.xMin + 1f, headRect.yMin + 1f, 13f, 11f), i.ToString(), new Color(0f, 0f, 0f, 0.65f), Color.white);

                        // Góc dưới phải: băng / giấu / khóa / chìa / lồng.
                        string badge = BuildGeckoBadge(g);
                        if (!string.IsNullOrEmpty(badge))
                        {
                            DrawCornerBadge(new Rect(headRect.xMax - 16f, headRect.yMax - 12f, 15f, 11f), badge, IceBadgeBgColor, Color.white);
                        }
                    }
                }

                Handles.color = prevHandle;
            }

            // Vẽ vật thể cơ chế (đá, lỗ nhả).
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

                    Rect cellRect = GetCellRect(gridRect, cell.r, cell.c, cellSize);
                    if (obj.type == MechanicKeys.Rock)
                    {
                        EditorGUI.DrawRect(InsetRect(cellRect, 2f), RockCellColor);
                        Color prev = GUI.contentColor;
                        GUI.contentColor = GetContrastTextColor(RockCellColor);
                        GUI.Label(cellRect, $"R{obj.n}", _miniBoldCenteredStyle);
                        GUI.contentColor = prev;
                    }
                    else if (obj.type == MechanicKeys.Spawner)
                    {
                        string key = obj.spec != null ? obj.spec.color : string.Empty;
                        Color sc = ResolveColor(key);
                        EditorGUI.DrawRect(InsetRect(cellRect, 1.5f), Color.white);
                        EditorGUI.DrawRect(InsetRect(cellRect, 3.5f), sc);
                        Color prev = GUI.contentColor;
                        GUI.contentColor = GetContrastTextColor(sc);
                        GUI.Label(cellRect, $"S{obj.n}", _miniBoldCenteredStyle);
                        GUI.contentColor = prev;
                    }
                }
            }
        }

        // ---------- Logic Sinh / Kiểm chứng / Xuất ----------

        private void GenerateAndEvaluate()
        {
            PictureData picture = GetSelectedPicture();
            if (picture == null)
            {
                SetStatus("Chưa chọn tranh hợp lệ.", MessageType.Error);
                return;
            }

            string lastError = string.Empty;
            int startSeed = _seed;
            int maxSeeds = Mathf.Max(1, _maxSeedsToTry);

            for (int offset = 0; offset < maxSeeds; offset++)
            {
                int trySeed = startSeed + offset;
                DraftParams p = new DraftParams
                {
                    levelId = string.IsNullOrWhiteSpace(_levelId) ? $"draft_{picture.id}_s{trySeed}" : _levelId.Trim(),
                    pictureId = picture.id,
                    picture = picture,
                    rows = _rows,
                    cols = _cols,
                    geckoCount = _geckoCount,
                    minLen = _minLen,
                    maxLen = _maxLen,
                    wallCount = _wallCount,
                    innerHoleRatio = _innerHoleRatio,
                    outerScale = _outerScale,
                    innerScale = _innerScale,
                    traySlots = _traySlots,
                    seed = trySeed,
                    maxAttempts = _maxAttempts,
                    holeCount = _holeCount,
                    hard = _hard,
                };

                LevelData draft = LevelDraftGenerator.Generate(p, out List<int> order, out string err);
                if (draft == null)
                {
                    lastError = err;
                    continue;
                }

                List<string> mechLogs = new List<string>();
                ApplySelectedMechanics(draft, picture, order, new SysRandom(trySeed * 31 + 17), mechLogs);

                VerifyResult verify = LevelPlaytester.Verify(draft, picture, order);
                if (!verify.Won)
                {
                    lastError = verify.FailureReason;
                    continue;
                }

                _currentDraft = draft;
                _currentPicture = picture;
                _currentOrder = order;
                _lastUsedSeed = trySeed;
                _seed = trySeed + 1;
                _mechanicLogs.Clear();
                _mechanicLogs.AddRange(mechLogs);
                RebuildPaletteMap(picture);

                _verifyResult = verify;
                _randomBotResult = LevelPlaytester.RandomBot(draft, picture, _botRuns, trySeed * 13 + 7);
                _greedyBotResult = LevelPlaytester.GreedyBot(draft, picture);
                _hasMetrics = true;

                RefreshValidation();
                SetStatus($"Đã sinh bản nháp hợp lệ tại seed {trySeed} (Verify thắng).", MessageType.Info);
                Repaint();
                return;
            }

            SetStatus(
                $"Không sinh được bản nháp Verify thắng sau {maxSeeds} seed (từ {startSeed}). Lỗi gần nhất: {lastError}",
                MessageType.Error);
            Repaint();
        }

        private void ApplySelectedMechanics(
            LevelData draft,
            PictureData picture,
            List<int> order,
            SysRandom rng,
            List<string> logs)
        {
            if (_addLinked)
            {
                for (int i = 0; i < _linkedCount; i++)
                {
                    PlaceResult res = MechanicPlacer.TryMakeLinked(draft, picture, order, rng);
                    logs.Add(res.ToString());
                }
            }

            if (_addFrozenGecko)
            {
                for (int i = 0; i < _frozenGeckoCount; i++)
                {
                    PlaceResult res = MechanicPlacer.TryAddFrozenGecko(draft, picture, order, _frozenGeckoMaxN, rng);
                    logs.Add(res.ToString());
                }
            }

            if (_addFrozenHole)
            {
                for (int i = 0; i < _frozenHoleCount; i++)
                {
                    PlaceResult res = MechanicPlacer.TryAddFrozenHole(draft, picture, order, _frozenHoleMaxN, rng);
                    logs.Add(res.ToString());
                }
            }

            if (_addRock)
            {
                for (int i = 0; i < _rockCount; i++)
                {
                    PlaceResult res = MechanicPlacer.TryAddRock(draft, picture, order, _rockMaxN, rng);
                    logs.Add(res.ToString());
                }
            }

            if (_addLockKey)
            {
                string lockColor = LockColorValues[Mathf.Clamp(_lockColorIndex, 0, LockColorValues.Length - 1)];
                PlaceResult res = MechanicPlacer.TryAddLockKey(draft, picture, order, _lockKeyCount, lockColor, rng);
                logs.Add(res.ToString());
            }

            if (_addHidden)
            {
                for (int i = 0; i < _hiddenCount; i++)
                {
                    PlaceResult res = MechanicPlacer.TryAddHidden(draft, picture, order, _hiddenMaxN, rng);
                    logs.Add(res.ToString());
                }
            }

            if (_addNested)
            {
                for (int i = 0; i < _nestedCount; i++)
                {
                    PlaceResult res = MechanicPlacer.TryAddNested(draft, picture, order, rng);
                    logs.Add(res.ToString());
                }
            }

            if (_addColorFloor)
            {
                PlaceResult res = MechanicPlacer.TryAddColorFloor(draft, picture, order, _colorFloorCells, rng);
                logs.Add(res.ToString());
            }

            if (_addSpawner)
            {
                PlaceResult res = MechanicPlacer.TryAddSpawner(draft, picture, order, _spawnerLen, rng);
                logs.Add(res.ToString());
            }
        }

        private void EvaluateCurrentDraft()
        {
            if (_currentDraft == null || _currentPicture == null)
            {
                return;
            }

            _verifyResult = LevelPlaytester.Verify(_currentDraft, _currentPicture, _currentOrder);
            _randomBotResult = LevelPlaytester.RandomBot(_currentDraft, _currentPicture, _botRuns, _lastUsedSeed * 13 + 7);
            _greedyBotResult = LevelPlaytester.GreedyBot(_currentDraft, _currentPicture);
            _hasMetrics = true;
            RefreshValidation();
            SetStatus("Đã đo lại Verify / RandomBot / GreedyBot.", MessageType.Info);
            Repaint();
        }

        private void SendToLevelEditor()
        {
            if (_currentDraft == null)
            {
                return;
            }

            try
            {
                WriteJsonAsset(TempDraftAssetPath, _currentDraft.ToJson());
                EditorPrefs.SetString(LevelEditorLastPathPrefKey, TempDraftAssetPath);

                LevelEditorWindow[] openEditors = Resources.FindObjectsOfTypeAll<LevelEditorWindow>();
                if (openEditors != null && openEditors.Length > 0)
                {
                    LevelEditorWindow existing = openEditors[0];
                    if (!existing.hasUnsavedChanges)
                    {
                        existing.Close();
                        LevelEditorWindow.Open();
                    }
                    else
                    {
                        EditorUtility.DisplayDialog(
                            "Level Editor đang có thay đổi chưa lưu",
                            $"Bản nháp đã ghi vào '{TempDraftAssetPath}'.\nHãy lưu/đóng màn đang sửa trong Level Editor rồi mở file này từ menu Mở…",
                            "Đóng");
                        existing.Focus();
                    }
                }
                else
                {
                    LevelEditorWindow.Open();
                }

                SetStatus($"Đã gửi bản nháp sang Level Editor ({TempDraftAssetPath}).", MessageType.Info);
            }
            catch (Exception ex)
            {
                SetStatus($"Lỗi gửi sang Level Editor: {ex.Message}", MessageType.Error);
            }
        }

        private void SaveDraftJson()
        {
            if (_currentDraft == null)
            {
                return;
            }

            string id = !string.IsNullOrWhiteSpace(_levelId) ? _levelId.Trim() : _currentDraft.id;
            string safeId = SanitizeFileName(id);
            _currentDraft.id = safeId;

            string assetPath = $"{LevelsFolder}/{safeId}.json";
            string fullPath = ToAbsolutePath(assetPath);
            if (File.Exists(fullPath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Ghi đè file JSON?",
                    $"File '{assetPath}' đã tồn tại. Bạn có muốn ghi đè không?",
                    "Ghi đè",
                    "Hủy");
                if (!overwrite)
                {
                    return;
                }
            }

            try
            {
                WriteJsonAsset(assetPath, _currentDraft.ToJson());
                SetStatus($"Đã lưu màn chơi vào '{assetPath}'.", MessageType.Info);
            }
            catch (Exception ex)
            {
                SetStatus($"Lỗi lưu JSON: {ex.Message}", MessageType.Error);
            }
        }

        // ---------- Tiện ích Database, Màu & Vẽ ----------

        private void RefreshDatabaseAndPictures()
        {
            _database = FindLevelDatabase();
            string prevId = _pictureOptions.Count > 0 && _selectedPictureIndex >= 0 && _selectedPictureIndex < _pictureOptions.Count
                ? _pictureOptions[_selectedPictureIndex].Id
                : string.Empty;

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
                            string label = $"{id} ({parsed.width}×{parsed.height})";
                            _pictureOptions.Add(new PictureOption(id, label, parsed));
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[LevelLabWindow] Bỏ qua tranh lỗi '{asset.name}': {ex.Message}");
                        }
                    }
                }
            }

            _pictureLabels = new string[_pictureOptions.Count];
            int restoredIdx = 0;
            for (int i = 0; i < _pictureOptions.Count; i++)
            {
                _pictureLabels[i] = _pictureOptions[i].Label;
                if (!string.IsNullOrEmpty(prevId) && _pictureOptions[i].Id == prevId)
                {
                    restoredIdx = i;
                }
            }

            _selectedPictureIndex = restoredIdx;
        }

        private PictureData GetSelectedPicture()
        {
            if (_pictureOptions.Count == 0 || _selectedPictureIndex < 0 || _selectedPictureIndex >= _pictureOptions.Count)
            {
                return null;
            }

            return _pictureOptions[_selectedPictureIndex].Data;
        }

        private void RefreshValidation()
        {
            _validationErrors.Clear();
            if (_currentDraft != null && _currentPicture != null)
            {
                LevelValidator.CheckStructure(_currentDraft, _currentPicture, _validationErrors);
                LevelValidator.CheckColorInvariant(_currentDraft, _currentPicture, _validationErrors);
            }
        }

        private void RebuildPaletteMap(PictureData picture)
        {
            _paletteColorMap.Clear();
            if (picture == null || picture.palette == null)
            {
                return;
            }

            for (int i = 0; i < picture.palette.Count; i++)
            {
                PaletteEntry entry = picture.palette[i];
                if (entry == null || string.IsNullOrEmpty(entry.key))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(entry.color) && ColorUtility.TryParseHtmlString(entry.color, out Color parsed))
                {
                    _paletteColorMap[entry.key] = parsed;
                }
                else
                {
                    _paletteColorMap[entry.key] = MissingPaletteColor;
                }
            }
        }

        private Color ResolveColor(string key)
        {
            if (!string.IsNullOrEmpty(key) && _paletteColorMap.TryGetValue(key, out Color color))
            {
                return color;
            }

            return MissingPaletteColor;
        }

        private void SetStatus(string message, MessageType type)
        {
            _statusMessage = message;
            _statusType = type;
        }

        private static string BuildGeckoBadge(GeckoData g)
        {
            if (g.frozen > 0)
            {
                return "F" + g.frozen.ToString(CultureInfo.InvariantCulture);
            }

            if (g.hidden > 0)
            {
                return "?" + g.hidden.ToString(CultureInfo.InvariantCulture);
            }

            if (!string.IsNullOrEmpty(g.lockColor))
            {
                return "L";
            }

            if (!string.IsNullOrEmpty(g.keyColor))
            {
                return "K";
            }

            if (g.inner != null && g.inner.Count > 0)
            {
                return "N" + g.inner.Count.ToString(CultureInfo.InvariantCulture);
            }

            return string.Empty;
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

            return gecko.segs[gecko.segs.Count - 1].color ?? string.Empty;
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

        private static void WriteJsonAsset(string assetPath, string json)
        {
            string fullPath = ToAbsolutePath(assetPath);
            string parentDir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            UTF8Encoding utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(fullPath, json, utf8NoBom);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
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
                return "level_draft";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(raw.Length);
            string trimmed = raw.Trim();
            for (int i = 0; i < trimmed.Length; i++)
            {
                char ch = trimmed[i];
                if (Array.IndexOf(invalid, ch) < 0 && ch != '/' && ch != '\\')
                {
                    sb.Append(ch);
                }
            }

            return sb.Length > 0 ? sb.ToString() : "level_draft";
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
            Color prev = GUI.contentColor;
            GUI.contentColor = textColor;
            GUI.Label(rect, text, _miniBoldCenteredStyle);
            GUI.contentColor = prev;
        }

        private static Color GetContrastTextColor(Color bg)
        {
            float luminance = 0.299f * bg.r + 0.587f * bg.g + 0.114f * bg.b;
            return luminance > 0.55f ? Color.black : Color.white;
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

            if (_okLabelStyle == null)
            {
                _okLabelStyle = new GUIStyle(EditorStyles.label);
                _okLabelStyle.normal.textColor = OkTextColor;
            }

            if (_errorLabelStyle == null)
            {
                _errorLabelStyle = new GUIStyle(EditorStyles.label);
                _errorLabelStyle.normal.textColor = ErrorTextColor;
            }
        }
    }
}
