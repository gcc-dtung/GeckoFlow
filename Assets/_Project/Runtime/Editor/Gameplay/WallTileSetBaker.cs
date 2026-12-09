using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Công cụ Editor bake bộ 15 mesh tường TileFace từ <c>ThirdParty/ModelGallery</c> sang <c>_Project</c>,
    /// tự phân tích chữ ký hình học (cạnh hở và miếng lượn góc lõm), lập bảng tra cứu 256 mask vào
    /// <see cref="WallTileSet"/>, tạo texture atlas tường đã chỉnh bảng màu và material <c>M_Wall</c>.
    /// </summary>
    public static class WallTileSetBaker
    {
        private const string SourcePrefabFolder = "Assets/ThirdParty/ModelGallery/Models/GameObject";
        private const string SourceAtlasPath = "Assets/ThirdParty/ModelGallery/Textures/Texture2D/272_DragSnakeAtlas.png";
        private const string PrefabPrefix = "TileFace";

        private const string WallMeshFolder = "Assets/_Project/Source/Art/InGame/Meshes/Walls";
        private const string WallTileSetFolder = "Assets/_Project/Data/Config";
        private const string WallTileSetPath = "Assets/_Project/Data/Config/WallTileSet.asset";
        private const string WallTextureFolder = "Assets/_Project/Source/Art/InGame/Textures";
        private const string WallAtlasPath = "Assets/_Project/Source/Art/InGame/Textures/T_WallAtlas.png";
        private const string WallMaterialFolder = "Assets/_Project/Source/Effect/Materials";
        private const string WallMaterialPath = "Assets/_Project/Source/Effect/Materials/M_Wall.mat";
        private const string SoftToyShaderName = "SnackyGo/SoftToy";

        // Ngưỡng phân tích hình học của gạch tường trên ô đơn vị [-0.5..0.5].
        private const float SideNormalThreshold = 0.9f;
        private const float OpenSideMinOffset = 0.3f;
        private const float SideTopMargin = 0.02f;
        private const float CellHalfWithEpsilon = 0.501f;
        private const float FilletQuadrantThreshold = 0.30f;
        private const float FilletProtrudeThreshold = 0.53f;

        // Vị trí dải 5 pixel màu tường trong atlas 64×64: hàng y = 6 tính từ TRÊN xuống (Texture2D y = 57), cột x = 1..5.
        private const int WallBandRowFromTop = 6;
        private const int WallBandStartX = 1;

        // 5 màu dải gradient của gạch tường theo thứ tự từ lòng ra mặt bên (cột x = 1..5).
        private static readonly Color32 WallInnerColor = new Color32(215, 229, 238, 255);    // Cột 1: lòng mặt trên
        private static readonly Color32 WallRimColor = new Color32(255, 255, 255, 255);      // Cột 2: viền sáng
        private static readonly Color32 WallEdgeRimColor = new Color32(250, 253, 255, 255);  // Cột 3: viền mép
        private static readonly Color32 WallBevelColor = new Color32(176, 198, 218, 255);    // Cột 4: vát bo cạnh
        private static readonly Color32 WallSideColor = new Color32(150, 174, 197, 255);     // Cột 5: mặt bên

        // Thông số material M_Wall (shader SnackyGo/SoftToy).
        private static readonly Color WallSpecColor = new Color(1f, 1f, 1f, 0.05f);
        private static readonly Color WallRimLightColor = new Color(1f, 1f, 1f, 0f);
        private static readonly Color WallAmbientColor = new Color(0.7f, 0.72f, 0.78f, 1f);
        private const float WallWrapValue = 0.7f;

        private static readonly string[] SourcePrefabNames =
        {
            "TileFace0000Corner____",
            "TileFace0010Corner____",
            "TileFace0011Corner__1_",
            "TileFace0110Corner_0__",
            "TileFace0111Corner_01_",
            "TileFace0111Corner_11_",
            "TileFace1010Corner____",
            "TileFace1011Corner__10",
            "TileFace1110Corner00__",
            "TileFace1111Corner0000",
            "TileFace1111Corner0010",
            "TileFace1111Corner0110",
            "TileFace1111Corner1010",
            "TileFace1111Corner1110",
            "TileFace1111Corner1111",
        };

        /// <summary>
        /// Bake toàn bộ 15 mesh tường, asset <c>WallTileSet</c>, texture <c>T_WallAtlas</c> và material <c>M_Wall</c>.
        /// </summary>
        [MenuItem("Tools/SnackyGo/Art/Bake Wall Tiles")]
        public static void BakeAll()
        {
            EnsureFolder(WallMeshFolder);
            EnsureFolder(WallTileSetFolder);
            EnsureFolder(WallTextureFolder);
            EnsureFolder(WallMaterialFolder);

            List<Mesh> bakedMeshes = new List<Mesh>(SourcePrefabNames.Length);
            List<int> signatures = new List<int>(SourcePrefabNames.Length);

            // Bước 1 & 2: Copy + biến đổi 15 mesh từ prefab nguồn và phân tích chữ ký hình học.
            for (int i = 0; i < SourcePrefabNames.Length; i++)
            {
                string prefabName = SourcePrefabNames[i];
                string prefabPath = SourcePrefabFolder + "/" + prefabName + ".prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                {
                    Debug.LogError("[WallTileSetBaker] Không tìm thấy prefab nguồn: " + prefabPath);
                    continue;
                }

                MeshFilter meshFilter = prefab.GetComponentInChildren<MeshFilter>(true);
                if (meshFilter == null || meshFilter.sharedMesh == null)
                {
                    Debug.LogError("[WallTileSetBaker] Prefab không có MeshFilter / sharedMesh: " + prefabPath);
                    continue;
                }

                Matrix4x4 meshToRoot = ComputeMeshToRootMatrix(prefab.transform, meshFilter.transform);
                Mesh transformed = CreateTransformedMesh(meshFilter.sharedMesh, meshToRoot);

                string shortName = prefabName.StartsWith(PrefabPrefix)
                    ? prefabName.Substring(PrefabPrefix.Length)
                    : prefabName;
                string meshAssetPath = WallMeshFolder + "/SM_Wall_" + shortName + ".asset";
                Mesh savedMesh = SaveOrUpdateMesh(meshAssetPath, transformed);

                int signature = AnalyzeSignature(savedMesh);
                bakedMeshes.Add(savedMesh);
                signatures.Add(signature);

                Debug.Log(
                    $"[WallTileSetBaker] [{bakedMeshes.Count - 1}] {savedMesh.name}: "
                    + $"{WallTileMath.FormatSignature(signature)} "
                    + $"(verts={savedMesh.vertexCount}, topY={savedMesh.bounds.max.y:F3})");
            }

            // Bước 3: Lập bảng tra cứu 256 mask → (mesh, quarterTurns), ưu tiên mesh ít đỉnh nhất.
            byte[] meshIndexByMask = new byte[WallTileSet.MaskTableSize];
            byte[] quarterTurnsByMask = new byte[WallTileSet.MaskTableSize];
            HashSet<int> missingCanonicalMasks = new HashSet<int>();

            for (int mask = 0; mask < WallTileSet.MaskTableSize; mask++)
            {
                int canonical = WallTileMath.Canonicalize(mask);
                int expectedSignature = WallTileMath.Expected(canonical);

                int bestMeshIndex = -1;
                int bestQuarterTurns = 0;
                int bestVertexCount = int.MaxValue;

                for (int i = 0; i < bakedMeshes.Count; i++)
                {
                    int sig = signatures[i];
                    int vertCount = bakedMeshes[i].vertexCount;

                    for (int q = 0; q < 4; q++)
                    {
                        if (WallTileMath.RotateCW(sig, q) == expectedSignature && vertCount < bestVertexCount)
                        {
                            bestMeshIndex = i;
                            bestQuarterTurns = q;
                            bestVertexCount = vertCount;
                        }
                    }
                }

                if (bestMeshIndex >= 0)
                {
                    meshIndexByMask[mask] = (byte)bestMeshIndex;
                    quarterTurnsByMask[mask] = (byte)bestQuarterTurns;
                }
                else
                {
                    meshIndexByMask[mask] = WallTileSet.MissingMeshIndex;
                    quarterTurnsByMask[mask] = 0;
                    missingCanonicalMasks.Add(canonical);
                }
            }

            if (missingCanonicalMasks.Count > 0)
            {
                foreach (int missingMask in missingCanonicalMasks)
                {
                    Debug.LogError(
                        $"[WallTileSetBaker] Không tìm được mesh khớp cho mask canonical {missingMask} "
                        + $"({WallTileMath.FormatSignature(WallTileMath.Expected(missingMask))}).");
                }
            }
            else
            {
                Debug.Log("[WallTileSetBaker] Toàn bộ 256 mask (47 giá trị canonical) đều đã khớp mesh.");
            }

            // Bước 4: Tạo / cập nhật asset WallTileSet.
            SaveOrUpdateTileSet(bakedMeshes.ToArray(), meshIndexByMask, quarterTurnsByMask);

            // Bước 5: Tạo / cập nhật texture atlas tường T_WallAtlas.png với 5 pixel bảng màu tường mới.
            Texture2D wallAtlas = BakeWallAtlasTexture();

            // Bước 6: Tạo / cập nhật material M_Wall.mat dùng shader SnackyGo/SoftToy.
            BakeWallMaterial(wallAtlas);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WallTileSetBaker] Hoàn tất bake tường: " + WallTileSetPath);
        }

        /// <summary>
        /// Tính ma trận biến đổi từ không gian mesh sang không gian root prefab (gồm xoay/tỉ lệ của root và con, bỏ vị trí root).
        /// </summary>
        private static Matrix4x4 ComputeMeshToRootMatrix(Transform root, Transform meshTransform)
        {
            Matrix4x4 matrix = Matrix4x4.identity;
            Transform current = meshTransform;

            while (current != null && current != root)
            {
                matrix = Matrix4x4.TRS(current.localPosition, current.localRotation, current.localScale) * matrix;
                current = current.parent;
            }

            matrix = Matrix4x4.TRS(Vector3.zero, root.localRotation, root.localScale) * matrix;
            return matrix;
        }

        /// <summary>
        /// Tạo bản sao mesh đã biến đổi đỉnh, pháp tuyến và tiếp tuyến theo <paramref name="matrix"/>, giữ nguyên UV và tam giác.
        /// </summary>
        private static Mesh CreateTransformedMesh(Mesh source, Matrix4x4 matrix)
        {
            Mesh copy = new Mesh
            {
                indexFormat = source.indexFormat,
            };

            Vector3[] srcVertices = source.vertices;
            int vertexCount = srcVertices.Length;
            Vector3[] dstVertices = new Vector3[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                dstVertices[i] = matrix.MultiplyPoint3x4(srcVertices[i]);
            }

            copy.vertices = dstVertices;

            Matrix4x4 normalMatrix = matrix.inverse.transpose;
            bool flipWinding = matrix.determinant < 0f;

            Vector3[] srcNormals = source.normals;
            bool hasNormals = srcNormals != null && srcNormals.Length == vertexCount;
            if (hasNormals)
            {
                Vector3[] dstNormals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++)
                {
                    dstNormals[i] = normalMatrix.MultiplyVector(srcNormals[i]).normalized;
                }

                copy.normals = dstNormals;
            }

            Vector4[] srcTangents = source.tangents;
            if (srcTangents != null && srcTangents.Length == vertexCount)
            {
                Vector4[] dstTangents = new Vector4[vertexCount];
                float handednessSign = flipWinding ? -1f : 1f;
                for (int i = 0; i < vertexCount; i++)
                {
                    Vector4 t = srcTangents[i];
                    Vector3 dir = normalMatrix.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                    dstTangents[i] = new Vector4(dir.x, dir.y, dir.z, t.w * handednessSign);
                }

                copy.tangents = dstTangents;
            }

            Vector2[] srcUv = source.uv;
            if (srcUv != null && srcUv.Length == vertexCount)
            {
                copy.uv = srcUv;
            }

            Vector2[] srcUv2 = source.uv2;
            if (srcUv2 != null && srcUv2.Length == vertexCount)
            {
                copy.uv2 = srcUv2;
            }

            Color32[] srcColors = source.colors32;
            if (srcColors != null && srcColors.Length == vertexCount)
            {
                copy.colors32 = srcColors;
            }

            int subMeshCount = source.subMeshCount;
            copy.subMeshCount = subMeshCount;
            for (int s = 0; s < subMeshCount; s++)
            {
                int[] triangles = source.GetTriangles(s);
                if (flipWinding)
                {
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        int tmp = triangles[t + 1];
                        triangles[t + 1] = triangles[t + 2];
                        triangles[t + 2] = tmp;
                    }
                }

                copy.SetTriangles(triangles, s);
            }

            if (!hasNormals)
            {
                copy.RecalculateNormals();
            }

            copy.RecalculateBounds();
            return copy;
        }

        /// <summary>
        /// Phân tích chữ ký hình học của mesh gạch tường dựa trên vị trí đỉnh thực tế (cạnh hở và miếng lượn góc lõm).
        /// </summary>
        private static int AnalyzeSignature(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;

            bool openN = false;
            bool openE = false;
            bool openS = false;
            bool openW = false;
            bool filletNE = false;
            bool filletSE = false;
            bool filletSW = false;
            bool filletNW = false;

            Vector3[] normals = mesh.normals;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];

                // Cạnh hở: có mặt bên đi xuống, pháp tuyến hướng thẳng ra cạnh đó, đỉnh nằm trong biên ô.
                // Mặt bên thẳng chỉ có đỉnh ở 2 đầu (x hoặc z = ±0.5) nên không lọc theo giữa cạnh;
                // đầu miếng lượn cũng có pháp tuyến thẳng nhưng nằm ngoài biên ô (> 0.5) nên bị loại.
                if (normals != null && normals.Length == vertices.Length && v.y < mesh.bounds.max.y - SideTopMargin)
                {
                    Vector3 n = normals[i];
                    bool insideX = Mathf.Abs(v.x) <= CellHalfWithEpsilon;
                    bool insideZ = Mathf.Abs(v.z) <= CellHalfWithEpsilon;

                    if (n.z > SideNormalThreshold && v.z > OpenSideMinOffset && insideX && insideZ)
                    {
                        openN = true;
                    }

                    if (n.x > SideNormalThreshold && v.x > OpenSideMinOffset && insideX && insideZ)
                    {
                        openE = true;
                    }

                    if (n.z < -SideNormalThreshold && v.z < -OpenSideMinOffset && insideX && insideZ)
                    {
                        openS = true;
                    }

                    if (n.x < -SideNormalThreshold && v.x < -OpenSideMinOffset && insideX && insideZ)
                    {
                        openW = true;
                    }
                }

                // Miếng lượn góc lõm (fillet): thò ra ngoài biên ô (> 0.53) trong góc phần tư tương ứng.
                if (v.x > FilletQuadrantThreshold && v.z > FilletQuadrantThreshold
                    && (v.x > FilletProtrudeThreshold || v.z > FilletProtrudeThreshold))
                {
                    filletNE = true;
                }

                if (v.x > FilletQuadrantThreshold && v.z < -FilletQuadrantThreshold
                    && (v.x > FilletProtrudeThreshold || v.z < -FilletProtrudeThreshold))
                {
                    filletSE = true;
                }

                if (v.x < -FilletQuadrantThreshold && v.z < -FilletQuadrantThreshold
                    && (v.x < -FilletProtrudeThreshold || v.z < -FilletProtrudeThreshold))
                {
                    filletSW = true;
                }

                if (v.x < -FilletQuadrantThreshold && v.z > FilletQuadrantThreshold
                    && (v.x < -FilletProtrudeThreshold || v.z > FilletProtrudeThreshold))
                {
                    filletNW = true;
                }
            }

            return WallTileMath.Signature(openN, openE, openS, openW, filletNE, filletSE, filletSW, filletNW);
        }

        private static Mesh SaveOrUpdateMesh(string assetPath, Mesh generated)
        {
            string meshName = Path.GetFileNameWithoutExtension(assetPath);
            generated.name = meshName;

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(generated, existing);
                existing.name = meshName;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(generated);
                return existing;
            }

            AssetDatabase.CreateAsset(generated, assetPath);
            return generated;
        }

        private static void SaveOrUpdateTileSet(Mesh[] meshes, byte[] meshIndexByMask, byte[] quarterTurnsByMask)
        {
            WallTileSet existing = AssetDatabase.LoadAssetAtPath<WallTileSet>(WallTileSetPath);
            if (existing != null)
            {
                existing.SetBakedData(meshes, meshIndexByMask, quarterTurnsByMask);
                EditorUtility.SetDirty(existing);
                return;
            }

            WallTileSet created = ScriptableObject.CreateInstance<WallTileSet>();
            created.SetBakedData(meshes, meshIndexByMask, quarterTurnsByMask);
            AssetDatabase.CreateAsset(created, WallTileSetPath);
        }

        /// <summary>
        /// Copy texture atlas nguồn sang <c>_Project</c> (nếu chưa có), cập nhật 5 pixel dải màu tường
        /// bằng bản đọc tạm <c>isReadable</c> và thiết lập importer Point / không mipmap / Clamp / không nén / sRGB.
        /// </summary>
        private static Texture2D BakeWallAtlasTexture()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? string.Empty;
            string destFullPath = Path.Combine(projectRoot, WallAtlasPath);

            if (!File.Exists(destFullPath))
            {
                if (!AssetDatabase.CopyAsset(SourceAtlasPath, WallAtlasPath))
                {
                    Debug.LogError("[WallTileSetBaker] Không thể copy texture nguồn: " + SourceAtlasPath);
                    return null;
                }
            }

            // Đọc bản copy vào Texture2D tạm có quyền đọc/ghi để sửa đúng 5 pixel dải màu tường không bị suy hao nén.
            byte[] sourceBytes = File.ReadAllBytes(destFullPath);
            Texture2D tempTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(tempTexture, sourceBytes, false))
                {
                    Debug.LogError("[WallTileSetBaker] Không giải mã được PNG tại: " + WallAtlasPath);
                    return null;
                }

                int pixelY = tempTexture.height - 1 - WallBandRowFromTop;
                Color32[] wallBandColors =
                {
                    WallInnerColor,
                    WallRimColor,
                    WallEdgeRimColor,
                    WallBevelColor,
                    WallSideColor,
                };

                if (pixelY >= 0 && pixelY < tempTexture.height
                    && WallBandStartX + wallBandColors.Length <= tempTexture.width)
                {
                    for (int i = 0; i < wallBandColors.Length; i++)
                    {
                        tempTexture.SetPixel(WallBandStartX + i, pixelY, wallBandColors[i]);
                    }

                    tempTexture.Apply(false, false);
                    byte[] encoded = ImageConversion.EncodeToPNG(tempTexture);
                    File.WriteAllBytes(destFullPath, encoded);
                }
                else
                {
                    Debug.LogError(
                        $"[WallTileSetBaker] Kích thước atlas {tempTexture.width}×{tempTexture.height} "
                        + $"không chứa được dải tường tại x={WallBandStartX}..{WallBandStartX + wallBandColors.Length - 1}, y={pixelY}.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTexture);
            }

            AssetDatabase.ImportAsset(WallAtlasPath, ImportAssetOptions.ForceUpdate);

            TextureImporter importer = AssetImporter.GetAtPath(WallAtlasPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.sRGBTexture = true;
                importer.isReadable = false;

                // Gỡ override nén theo nền tảng (nếu kế thừa từ bản gốc / preset) để giữ đúng không nén.
                ClearPlatformOverride(importer, "Android");
                ClearPlatformOverride(importer, "Standalone");
                ClearPlatformOverride(importer, "iPhone");

                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(WallAtlasPath);
        }

        private static void ClearPlatformOverride(TextureImporter importer, string platformName)
        {
            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platformName);
            if (settings.overridden)
            {
                settings.overridden = false;
                importer.SetPlatformTextureSettings(settings);
            }
        }

        private static void BakeWallMaterial(Texture2D wallAtlas)
        {
            Shader shader = Shader.Find(SoftToyShaderName);
            if (shader == null)
            {
                Debug.LogError("[WallTileSetBaker] Không tìm thấy shader: " + SoftToyShaderName);
                return;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath);
            bool isNew = material == null;
            if (isNew)
            {
                material = new Material(shader);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_BaseMap", wallAtlas);
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_SpecColor", WallSpecColor);
            material.SetColor("_RimColor", WallRimLightColor);
            material.SetFloat("_Wrap", WallWrapValue);
            material.SetColor("_Ambient", WallAmbientColor);
            material.enableInstancing = true;

            if (isNew)
            {
                AssetDatabase.CreateAsset(material, WallMaterialPath);
            }
            else
            {
                EditorUtility.SetDirty(material);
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
