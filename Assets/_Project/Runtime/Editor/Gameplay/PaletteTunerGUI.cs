using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Bảng chỉnh màu hiển thị của <see cref="ColorBlastPalette"/>: mỗi dòng là 1 mã màu, đổi 3 tông (mặt trên / vạch sáng / viền tối)
    /// là đổi mọi khối tranh, tắc kè, lỗ, khay cùng mã trong mọi màn. Màu khối (khóa tra cứu của tranh) không đổi.
    /// Đang Play thì tự chơi lại màn để xem ngay; bấm "Lưu" để ghi hex vào <c>ColorBlastPalette.cs</c>.
    /// Dùng trong <see cref="PaletteTunerWindow"/> và mục "Chỉnh màu" của <see cref="LevelEditorWindow"/>.
    /// </summary>
    public static class PaletteTunerGUI
    {
        private const string MaterialsFolder = "Assets/_Project/Source/Effect/Materials";
        private const string SnakeSaturationProperty = "_ColorSaturation";
        private const string PictureSaturationProperty = "_Saturation";
        private const string PictureDepthProperty = "_ColorDepth";
        private const string PictureCellShaderName = "SnackyGo/PictureCellUnlit";
        private const string PictureShaderName = "SnackyGo/PicturePixel";
        private const double ReplayDelaySeconds = 0.35;
        private const float NameWidth = 92f;
        private const float BlockSwatchWidth = 22f;

        private static readonly string[] SnakeShaderNames = { "SnackyGo/GeckoSkin", "SnackyGo/GeckoHead", "SnackyGo/HoleRing" };
        private static readonly GUIContent TopLabel = new GUIContent("Mặt trên", "Màu chính của khối tranh và tắc kè");
        private static readonly GUIContent HighlightLabel = new GUIContent("Vạch sáng", "Vạch sáng / ánh bóng");
        private static readonly GUIContent EdgeLabel = new GUIContent("Viền tối", "Cạnh / viền tối phía dưới");

        // Màu đang lưu trong file (để biết dòng nào đã sửa và hoàn tác).
        private static ColorBlastPalette.Entry[] _saved;
        private static bool _showAll;
        private static bool _autoReplay = true;
        private static double _replayAt = -1;
        private static bool _updateHooked;
        private static List<Material> _snakeMaterials;
        private static Material _pictureMaterial;

        /// <summary><c>true</c> khi có màu đã đổi mà chưa ghi vào <c>ColorBlastPalette.cs</c> (nạp lại code sẽ mất).</summary>
        public static bool HasUnsavedChanges
        {
            get
            {
                EnsureSaved();
                for (int i = 0; i < _saved.Length; i++)
                {
                    if (IsChanged(i))
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Vẽ bảng chỉnh màu. <paramref name="picture"/> khác null thì mặc định chỉ hiện các màu tranh đó dùng.</summary>
        public static void Draw(PictureData picture)
        {
            EnsureSaved();
            HookUpdate();

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Đổi 1 màu là đổi mọi khối / tắc kè / lỗ cùng mã màu đó trong mọi màn. Đang Play thì màn tự chơi lại để xem.",
                    EditorStyles.wordWrappedMiniLabel);

                DrawSaturationSliders();
                EditorGUILayout.Space(4f);

                Dictionary<int, string> usedKeys = CollectUsedEntries(picture, out List<string> unknownKeys);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(picture == null))
                    {
                        bool toggled = EditorGUILayout.ToggleLeft("Hiện cả 28 màu", _showAll || picture == null, GUILayout.Width(130f));
                        if (picture != null)
                        {
                            _showAll = toggled;
                        }
                    }

                    _autoReplay = EditorGUILayout.ToggleLeft("Tự chơi lại màn khi đổi (Play)", _autoReplay);
                }

                bool showAll = _showAll || picture == null;
                for (int i = 0; i < ColorBlastPalette.Entries.Length; i++)
                {
                    bool used = usedKeys.TryGetValue(i, out string keys);
                    if (!showAll && !used)
                    {
                        continue;
                    }

                    DrawEntryRow(i, used ? keys : null);
                }

                if (unknownKeys.Count > 0)
                {
                    EditorGUILayout.HelpBox(
                        "Màu không thuộc bảng 28 màu (không chỉnh ở đây được): " + string.Join(", ", unknownKeys),
                        MessageType.Info);
                }

                EditorGUILayout.Space(4f);
                bool dirty = HasUnsavedChanges;
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!dirty))
                    {
                        if (GUILayout.Button("Lưu vào ColorBlastPalette.cs", GUILayout.Height(24f)))
                        {
                            SaveToScript();
                        }

                        if (GUILayout.Button("Hoàn tác tất cả", GUILayout.Width(120f), GUILayout.Height(24f)))
                        {
                            RevertAll();
                        }
                    }
                }

                if (dirty)
                {
                    EditorGUILayout.HelpBox("Có màu chưa lưu: Unity nạp lại code (sửa script) sẽ mất các thay đổi này.", MessageType.Warning);
                }
            }
        }

        private static void DrawEntryRow(int index, string keys)
        {
            ColorBlastPalette.Entry e = ColorBlastPalette.Entries[index];
            bool changed = IsChanged(index);

            using (new EditorGUILayout.HorizontalScope())
            {
                string label = (changed ? "● " : string.Empty) + e.Name + (keys != null ? " (" + keys + ")" : string.Empty);
                EditorGUILayout.LabelField(new GUIContent(label, "Mã màu khối: #" + ColorUtility.ToHtmlStringRGB(e.Block)), GUILayout.Width(NameWidth + 40f));

                Rect swatch = GUILayoutUtility.GetRect(BlockSwatchWidth, EditorGUIUtility.singleLineHeight, GUILayout.Width(BlockSwatchWidth));
                EditorGUI.DrawRect(swatch, e.Block);
                GUI.Label(swatch, new GUIContent(string.Empty, "Màu khối lưu trong tranh (khóa tra cứu, không đổi)"));

                EditorGUI.BeginChangeCheck();
                Color top = EditorGUILayout.ColorField(TopLabel, e.Top, true, false, false, GUILayout.MinWidth(60f));
                Color highlight = EditorGUILayout.ColorField(HighlightLabel, e.Highlight, true, false, false, GUILayout.MinWidth(60f));
                Color edge = EditorGUILayout.ColorField(EdgeLabel, e.Edge, true, false, false, GUILayout.MinWidth(60f));
                if (EditorGUI.EndChangeCheck())
                {
                    ColorBlastPalette.SetTones(index, Opaque(top), Opaque(highlight), Opaque(edge));
                    OnPaletteChanged();
                }

                using (new EditorGUI.DisabledScope(!changed))
                {
                    if (GUILayout.Button(new GUIContent("↺", "Trả về màu đang lưu trong file"), GUILayout.Width(24f)))
                    {
                        ColorBlastPalette.Entry s = _saved[index];
                        ColorBlastPalette.SetTones(index, s.Top, s.Highlight, s.Edge);
                        OnPaletteChanged();
                    }
                }
            }
        }

        private static void DrawSaturationSliders()
        {
            EnsureMaterials();
            if (_snakeMaterials.Count > 0)
            {
                float current = _snakeMaterials[0].GetFloat(SnakeSaturationProperty);
                EditorGUI.BeginChangeCheck();
                float next = EditorGUILayout.Slider(new GUIContent("Độ bão hòa tắc kè & lỗ", "1 = đúng màu bảng, nhỏ hơn thì dịu hơn"), current, 0.5f, 1.2f);
                if (EditorGUI.EndChangeCheck())
                {
                    foreach (Material m in _snakeMaterials)
                    {
                        Undo.RecordObject(m, "Đổi độ bão hòa tắc kè");
                        m.SetFloat(SnakeSaturationProperty, next);
                        EditorUtility.SetDirty(m);
                    }
                }
            }

            if (_pictureMaterial != null)
            {
                if (_pictureMaterial.HasProperty(PictureSaturationProperty))
                {
                    float current = _pictureMaterial.GetFloat(PictureSaturationProperty);
                    EditorGUI.BeginChangeCheck();
                    float next = EditorGUILayout.Slider(new GUIContent("Độ bão hòa tranh", "1 = đúng màu bảng, lớn hơn thì tươi hơn"), current, 0.5f, 1.5f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_pictureMaterial, "Đổi độ bão hòa tranh");
                        _pictureMaterial.SetFloat(PictureSaturationProperty, next);
                        EditorUtility.SetDirty(_pictureMaterial);
                    }
                }

                if (_pictureMaterial.HasProperty(PictureDepthProperty))
                {
                    float currentDepth = _pictureMaterial.GetFloat(PictureDepthProperty);
                    EditorGUI.BeginChangeCheck();
                    float nextDepth = EditorGUILayout.Slider(new GUIContent("Độ đậm tranh", "1 = nguyên bản, lớn hơn thì màu chắc và sâu hơn"), currentDepth, 0.8f, 1.5f);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_pictureMaterial, "Đổi độ đậm tranh");
                        _pictureMaterial.SetFloat(PictureDepthProperty, nextDepth);
                        EditorUtility.SetDirty(_pictureMaterial);
                    }
                }
            }
        }

        // Mã màu bảng → các ký tự tranh dùng màu đó ("P, Q").
        private static Dictionary<int, string> CollectUsedEntries(PictureData picture, out List<string> unknownKeys)
        {
            var result = new Dictionary<int, string>();
            unknownKeys = new List<string>();
            if (picture?.palette == null)
            {
                return result;
            }

            foreach (PaletteEntry p in picture.palette)
            {
                if (p == null)
                {
                    continue;
                }

                Color block = PaletteColors.ParseHex(p.color);
                int index = IndexOfBlock(block);
                if (index < 0)
                {
                    unknownKeys.Add(p.key + " " + p.color);
                    continue;
                }

                result[index] = result.TryGetValue(index, out string keys) ? keys + ", " + p.key : p.key;
            }

            return result;
        }

        private static int IndexOfBlock(Color block)
        {
            if (!ColorBlastPalette.TryGetBlockTones(block, out ColorBlastPalette.Entry found))
            {
                return -1;
            }

            for (int i = 0; i < ColorBlastPalette.Entries.Length; i++)
            {
                if (ColorBlastPalette.Entries[i].Name == found.Name)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void OnPaletteChanged()
        {
            if (_autoReplay && Application.isPlaying)
            {
                _replayAt = EditorApplication.timeSinceStartup + ReplayDelaySeconds;
            }
        }

        // Chờ ngừng kéo bảng màu một chút rồi mới chơi lại màn, tránh nạp lại liên tục.
        private static void HookUpdate()
        {
            if (_updateHooked)
            {
                return;
            }

            _updateHooked = true;
            EditorApplication.update += () =>
            {
                if (_replayAt < 0 || EditorApplication.timeSinceStartup < _replayAt)
                {
                    return;
                }

                _replayAt = -1;
                if (!Application.isPlaying)
                {
                    return;
                }

                GameplayController gameplay = Object.FindObjectOfType<GameplayController>();
                if (gameplay != null && gameplay.CurrentLevelData != null)
                {
                    gameplay.Restart();
                }
            };
        }

        private static void RevertAll()
        {
            for (int i = 0; i < _saved.Length; i++)
            {
                ColorBlastPalette.SetTones(i, _saved[i].Top, _saved[i].Highlight, _saved[i].Edge);
            }

            OnPaletteChanged();
        }

        private static void SaveToScript()
        {
            string path = FindPaletteScriptPath();
            if (path == null)
            {
                Debug.LogError("[PaletteTuner] Không tìm thấy ColorBlastPalette.cs.");
                return;
            }

            byte[] bytes = File.ReadAllBytes(path);
            bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = new UTF8Encoding(bom).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));

            int written = 0;
            foreach (ColorBlastPalette.Entry e in ColorBlastPalette.Entries)
            {
                string pattern = "new Entry\\(\"" + Regex.Escape(e.Name) + "\", (\"#[0-9A-Fa-f]{6}\"), \"#[0-9A-Fa-f]{6}\", \"#[0-9A-Fa-f]{6}\", \"#[0-9A-Fa-f]{6}\"\\)";
                string replacement = "new Entry(\"" + e.Name + "\", $1, \"#" + ColorUtility.ToHtmlStringRGB(e.Top) + "\", \"#"
                    + ColorUtility.ToHtmlStringRGB(e.Highlight) + "\", \"#" + ColorUtility.ToHtmlStringRGB(e.Edge) + "\")";
                if (Regex.IsMatch(text, pattern))
                {
                    written++;
                    text = Regex.Replace(text, pattern, replacement);
                }
            }

            File.WriteAllText(path, text, new UTF8Encoding(bom));
            _saved = (ColorBlastPalette.Entry[])ColorBlastPalette.Entries.Clone();
            AssetDatabase.ImportAsset(path);
            Debug.Log($"[PaletteTuner] Đã lưu {written}/{ColorBlastPalette.Entries.Length} màu vào {path}.");
        }

        private static string FindPaletteScriptPath()
        {
            foreach (string guid in AssetDatabase.FindAssets("ColorBlastPalette t:MonoScript"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path) == "ColorBlastPalette.cs")
                {
                    return path;
                }
            }

            return null;
        }

        private static void EnsureSaved()
        {
            if (_saved == null || _saved.Length != ColorBlastPalette.Entries.Length)
            {
                _saved = (ColorBlastPalette.Entry[])ColorBlastPalette.Entries.Clone();
            }
        }

        private static void EnsureMaterials()
        {
            if (_snakeMaterials != null)
            {
                return;
            }

            _snakeMaterials = new List<Material>();
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialsFolder }))
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || m.shader == null)
                {
                    continue;
                }

                if (System.Array.IndexOf(SnakeShaderNames, m.shader.name) >= 0 && m.HasProperty(SnakeSaturationProperty))
                {
                    _snakeMaterials.Add(m);
                }
                else if (m.shader.name == PictureCellShaderName)
                {
                    _pictureMaterial = m;
                }
                else if (_pictureMaterial == null && m.shader.name == PictureShaderName)
                {
                    _pictureMaterial = m;
                }
            }
        }

        private static bool IsChanged(int i)
        {
            ColorBlastPalette.Entry a = ColorBlastPalette.Entries[i];
            ColorBlastPalette.Entry b = _saved[i];
            return a.Top != b.Top || a.Highlight != b.Highlight || a.Edge != b.Edge;
        }

        private static Color Opaque(Color c)
        {
            c.a = 1f;
            return c;
        }
    }

    /// <summary>Cửa sổ riêng của <see cref="PaletteTunerGUI"/>: đang Play thì hiện các màu của màn đang chơi.</summary>
    public class PaletteTunerWindow : EditorWindow
    {
        private Vector2 _scroll;

        [MenuItem("Tools/SnackyGo/Gameplay/Palette Tuner", priority = 121)]
        private static void Open()
        {
            GetWindow<PaletteTunerWindow>("Palette Tuner").minSize = new Vector2(560f, 300f);
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            PictureData picture = null;
            if (Application.isPlaying)
            {
                GameplayController gameplay = FindObjectOfType<GameplayController>();
                picture = gameplay != null ? gameplay.CurrentPictureData : null;
                EditorGUILayout.LabelField(
                    gameplay != null && gameplay.CurrentLevelData != null ? "Màn đang chơi: " + (gameplay.CurrentLevelIndex + 1) : "Chưa vào màn",
                    EditorStyles.boldLabel);
            }
            else
            {
                EditorGUILayout.LabelField("Bấm Play và vào màn để xem màu trực tiếp (chạm đúp chữ Level để đổi màn).", EditorStyles.wordWrappedMiniLabel);
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            PaletteTunerGUI.Draw(picture);
            EditorGUILayout.EndScrollView();
        }
    }
}
