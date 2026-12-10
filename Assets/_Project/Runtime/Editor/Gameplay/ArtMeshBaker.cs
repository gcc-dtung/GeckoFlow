using System.IO;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Công cụ Editor bake sẵn các mesh bo tròn dùng chung cho in-game vào thư mục <c>Source/Art/InGame/Meshes</c>.
    /// Ghi đè nội dung trực tiếp lên asset cũ nếu đã tồn tại để giữ nguyên GUID.
    /// </summary>
    public static class ArtMeshBaker
    {
        private const string OutputFolder = "Assets/_Project/Source/Art/InGame/Meshes";

        /// <summary>Bake toàn bộ bộ mesh in-game và lưu asset.</summary>
        [MenuItem("Tools/SnackyGo/Art/Bake Meshes")]
        public static void BakeAll()
        {
            EnsureFolder(OutputFolder);

            SaveOrUpdateMesh(
                OutputFolder + "/SM_PixelBlock.asset",
                // Khối tranh kiểu khối lập phương nhựa mờ: cạnh bo đều 0,24, 4 đoạn bo cho mượt (104 đỉnh / khối).
                ProceduralMeshes.RoundedBox(new Vector3(1f, 0.5f, 1f), 0.24f, 4, false));

            SaveOrUpdateMesh(
                OutputFolder + "/SM_PictureCell.asset",
                // Ô tranh đầu bo tròn rộng (bo 60 % nửa cạnh), chân vuông, cao 0,95 ô; 4 đoạn bo, 3 đoạn góc, 1 đoạn thân (97 đỉnh / ô, ngang SM_PixelBlock).
                ProceduralMeshes.PictureCell(0.95f, 0.6f, 4, 3, 1));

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

            BakePixelChibi();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArtMeshBaker] Đã bake xong các mesh in-game vào " + OutputFolder);
        }

        /// <summary>
        /// Bake mesh khối pixel nhân vật chibi (thân gối bo tròn bóng + 2 chân nhỏ dễ thương ở đáy, UV chuẩn cho mặt trước & mặt trên).
        /// </summary>
        [MenuItem("Tools/SnackyGo/Art/Bake Pixel Chibi Mesh")]
        public static Mesh BakePixelChibi()
        {
            const string folder = OutputFolder + "/DataGame";
            EnsureFolder(folder);
            string path = folder + "/SM_PixelChibi.asset";

            Mesh mesh = BuildPixelChibiMesh();
            SaveOrUpdateMesh(path, mesh);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        private static Mesh BuildPixelChibiMesh()
        {
            const float totalHeight = 0.96f;
            const float bodyBottomY = 0.22f;
            const float bodyHeight = totalHeight - bodyBottomY;

            // Thân gối vuông bo tròn mượt (1.0 x 0.74 x 1.0) đặt từ y = 0.22 đến y = 0.96.
            Mesh body = ProceduralMeshes.RoundedBox(new Vector3(1f, bodyHeight, 1f), 0.17f, 3, true);
            // Hai chân tròn nhỏ dễ thương ở phía trước-đáy (y = 0..0.28) tạo vòm rõ giữa 2 chân.
            Mesh foot = ProceduralMeshes.RoundedBox(new Vector3(0.35f, 0.28f, 0.44f), 0.11f, 2, false);

            var verts = new System.Collections.Generic.List<Vector3>(256);
            var norms = new System.Collections.Generic.List<Vector3>(256);
            var uvs = new System.Collections.Generic.List<Vector2>(256);
            var colors = new System.Collections.Generic.List<Color>(256);
            var tris = new System.Collections.Generic.List<int>(512);

            AppendPart(body, new Vector3(0f, bodyBottomY, 0f), totalHeight, verts, norms, uvs, colors, tris);
            AppendPart(foot, new Vector3(-0.28f, 0f, -0.18f), totalHeight, verts, norms, uvs, colors, tris);
            AppendPart(foot, new Vector3(0.28f, 0f, -0.18f), totalHeight, verts, norms, uvs, colors, tris);

            Object.DestroyImmediate(body);
            Object.DestroyImmediate(foot);

            Mesh result = new Mesh { name = "SM_PixelChibi" };
            result.SetVertices(verts);
            result.SetNormals(norms);
            result.SetUVs(0, uvs);
            result.SetColors(colors);
            result.SetTriangles(tris, 0, true);
            result.RecalculateBounds();
            return result;
        }

        private static void AppendPart(
            Mesh part,
            Vector3 offset,
            float totalHeight,
            System.Collections.Generic.List<Vector3> verts,
            System.Collections.Generic.List<Vector3> norms,
            System.Collections.Generic.List<Vector2> uvs,
            System.Collections.Generic.List<Color> colors,
            System.Collections.Generic.List<int> tris)
        {
            int baseIndex = verts.Count;
            Vector3[] pv = part.vertices;
            Vector3[] pn = part.normals;
            int[] pt = part.triangles;

            for (int i = 0; i < pv.Length; i++)
            {
                Vector3 pos = pv[i] + offset;
                Vector3 n = pn[i];
                verts.Add(pos);
                norms.Add(n);
                colors.Add(Color.white);

                // UV riêng theo hướng pháp tuyến: mặt trên dùng XZ (0..1), mặt trước/bên dùng X & Y (0..1).
                if (n.y > 0.35f)
                {
                    uvs.Add(new Vector2(pos.x + 0.5f, pos.z + 0.5f));
                }
                else if (Mathf.Abs(n.z) >= Mathf.Abs(n.x))
                {
                    uvs.Add(new Vector2(pos.x + 0.5f, Mathf.Clamp01(pos.y / totalHeight)));
                }
                else
                {
                    uvs.Add(new Vector2(pos.z + 0.5f, Mathf.Clamp01(pos.y / totalHeight)));
                }
            }

            for (int i = 0; i < pt.Length; i++)
            {
                tris.Add(baseIndex + pt[i]);
            }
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
