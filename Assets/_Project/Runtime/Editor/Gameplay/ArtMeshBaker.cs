using System.IO;
using UnityEditor;
using UnityEngine;

namespace GeckoGo.Features.Gameplay
{
    /// <summary>
    /// Công cụ Editor bake sẵn các mesh bo tròn dùng chung cho in-game vào thư mục <c>Source/Art/InGame/Meshes</c>.
    /// Ghi đè nội dung trực tiếp lên asset cũ nếu đã tồn tại để giữ nguyên GUID.
    /// </summary>
    public static class ArtMeshBaker
    {
        private const string OutputFolder = "Assets/_Project/Source/Art/InGame/Meshes";

        /// <summary>Bake toàn bộ bộ mesh in-game và lưu asset.</summary>
        [MenuItem("Tools/GeckoGo/Art/Bake Meshes")]
        public static void BakeAll()
        {
            EnsureFolder(OutputFolder);

            SaveOrUpdateMesh(
                OutputFolder + "/SM_PixelBlock.asset",
                // Khối tranh kiểu khối lập phương nhựa mờ: cạnh bo đều 0,24, 4 đoạn bo cho mượt (104 đỉnh / khối).
                ProceduralMeshes.RoundedBox(new Vector3(1f, 0.5f, 1f), 0.24f, 4, false));

            SaveOrUpdateMesh(
                OutputFolder + "/SM_RoundedBox.asset",
                ProceduralMeshes.RoundedBox(Vector3.one, 0.2f, 3, true));

            SaveOrUpdateMesh(
                OutputFolder + "/SM_BoardTile.asset",
                ProceduralMeshes.RoundedBox(new Vector3(1f, 0.12f, 1f), 0.06f, 2, false));

            SaveOrUpdateMesh(
                OutputFolder + "/SM_HoleRing.asset",
                ProceduralMeshes.Ring(0.46f, 0.27f, 0.16f, 32, 6));

            SaveOrUpdateMesh(
                OutputFolder + "/SM_HoleCore.asset",
                ProceduralMeshes.Disc(0.3f, 32, 0.02f));

            SaveOrUpdateMesh(
                OutputFolder + "/SM_TraySlot.asset",
                ProceduralMeshes.RoundedBox(new Vector3(1f, 0.12f, 1f), 0.2f, 3, false));

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArtMeshBaker] Đã bake xong 6 mesh in-game vào " + OutputFolder);
        }

        private static void SaveOrUpdateMesh(string assetPath, Mesh generated)
        {
            string meshName = Path.GetFileNameWithoutExtension(assetPath);
            generated.name = meshName;

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(generated, existing);
                existing.name = meshName;
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(generated);

                Debug.Log($"[ArtMeshBaker] Cập nhật {meshName}: {existing.vertexCount} đỉnh, {existing.triangles.Length / 3} tam giác.");
            }
            else
            {
                AssetDatabase.CreateAsset(generated, assetPath);
                Debug.Log($"[ArtMeshBaker] Tạo mới {meshName}: {generated.vertexCount} đỉnh, {generated.triangles.Length / 3} tam giác.");
            }
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
