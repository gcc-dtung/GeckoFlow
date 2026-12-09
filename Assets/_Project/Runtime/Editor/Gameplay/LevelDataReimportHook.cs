using UnityEditor;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// File JSON màn / tranh trong <c>Assets/_Project/Data/</c> vừa import lại (Level Editor lưu, nới tranh, sửa tay)
    /// thì xóa cache của mọi <see cref="LevelDatabase"/>, để Play / test không đọc bản tranh cũ.
    /// </summary>
    internal sealed class LevelDataReimportHook : AssetPostprocessor
    {
        private const string DataFolder = "Assets/_Project/Data/";

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
            {
                if (path.StartsWith(DataFolder) && path.EndsWith(".json"))
                {
                    foreach (string guid in AssetDatabase.FindAssets("t:LevelDatabase"))
                    {
                        AssetDatabase.LoadAssetAtPath<LevelDatabase>(AssetDatabase.GUIDToAssetPath(guid))?.ResetCache();
                    }

                    return;
                }
            }
        }
    }
}
