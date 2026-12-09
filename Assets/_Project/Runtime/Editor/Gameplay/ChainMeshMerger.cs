using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Gộp các mắt xích rời (mỗi mắt 1 MeshRenderer, 15 mắt / nhóm) trong prefab ổ khóa / vòng xích thành 1 mesh nhiều submesh
    /// (mỗi vật liệu 1 submesh), cắt từ ~30 draw call / nhóm xuống 2. Xích không có animation nên gộp an toàn.
    /// Các mắt cũ chỉ bị tắt (SetActive false) vì thuộc prefab model lồng nhau, không xóa được.
    /// Chạy lại nhiều lần không sao: nhóm đã gộp (chỉ còn 1 renderer) được bỏ qua.
    /// </summary>
    public static class ChainMeshMerger
    {
        private const string PrefabFolder = "Assets/_Project/Prefabs/InGame/Mechanics/LockKey/";
        private const string MeshFolder = "Assets/_Project/Source/Art/InGame/Meshes/LockKey/";
        private static readonly string[] Prefabs = { "ChainRing_Gold", "ChainRing_Silver", "LockRig_Gold", "LockRig_Silver" };

        [MenuItem("Tools/SnackyGo/Art/Merge Chain Meshes")]
        public static void MergeAll()
        {
            int merged = 0;
            foreach (string name in Prefabs)
            {
                merged += MergePrefab(PrefabFolder + name + ".prefab", name);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChainMeshMerger] Đã gộp " + merged + " nhóm xích");
        }

        private static int MergePrefab(string path, string name)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int merged = 0;
            try
            {
                // Nhóm = Transform cha trực tiếp của các mắt xích (tên bắt đầu "Chain").
                var groups = new List<Transform>();
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Transform parent = r.transform.parent;
                    if (parent != null && parent.name.StartsWith("Chain") && !groups.Contains(parent))
                    {
                        groups.Add(parent);
                    }
                }

                var removed = new HashSet<Renderer>();
                var kept = new List<Renderer>();
                foreach (Transform group in groups)
                {
                    MeshRenderer survivor = MergeGroup(group, name + "_" + group.name, removed);
                    if (survivor != null)
                    {
                        kept.Add(survivor);
                        merged++;
                    }
                }

                RetargetTint(root, removed, kept);
                if (merged > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            return merged;
        }

        private static MeshRenderer MergeGroup(Transform group, string meshName, HashSet<Renderer> removed)
        {
            var links = new List<MeshRenderer>();
            foreach (Transform child in group)
            {
                MeshRenderer mr = child.GetComponent<MeshRenderer>();
                if (mr != null && child.gameObject.activeSelf && child.GetComponent<MeshFilter>() != null)
                {
                    links.Add(mr);
                }
            }

            if (links.Count < 2)
            {
                return null;
            }

            Material[] mats = links[0].sharedMaterials;
            for (int i = 1; i < links.Count; i++)
            {
                if (!SameMaterials(mats, links[i].sharedMaterials))
                {
                    Debug.LogWarning("[ChainMeshMerger] " + group.name + ": vật liệu các mắt khác nhau, bỏ qua nhóm này");
                    return null;
                }
            }

            // Mỗi vật liệu 1 mesh (gộp theo submesh tương ứng), rồi ghép các mesh đó thành 1 mesh nhiều submesh.
            Matrix4x4 toGroup = group.worldToLocalMatrix;
            var perMaterial = new CombineInstance[mats.Length];
            for (int m = 0; m < mats.Length; m++)
            {
                var combines = new CombineInstance[links.Count];
                for (int i = 0; i < links.Count; i++)
                {
                    combines[i] = new CombineInstance
                    {
                        mesh = links[i].GetComponent<MeshFilter>().sharedMesh,
                        subMeshIndex = Mathf.Min(m, links[i].GetComponent<MeshFilter>().sharedMesh.subMeshCount - 1),
                        transform = toGroup * links[i].transform.localToWorldMatrix,
                    };
                }

                var part = new Mesh();
                part.CombineMeshes(combines, true, true);
                perMaterial[m] = new CombineInstance { mesh = part, subMeshIndex = 0, transform = Matrix4x4.identity };
            }

            var result = new Mesh { name = meshName };
            result.CombineMeshes(perMaterial, false, false);
            result.RecalculateBounds();
            result.UploadMeshData(false);

            EnsureFolder(MeshFolder);
            string assetPath = MeshFolder + meshName + ".asset";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(result, assetPath);

            // Mắt đầu tiên giữ lại làm renderer gộp (đặt về gốc nhóm), các mắt còn lại tắt.
            MeshRenderer survivor = links[0];
            survivor.GetComponent<MeshFilter>().sharedMesh = result;
            Transform t = survivor.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one;
            survivor.sharedMaterials = mats;
            for (int i = 1; i < links.Count; i++)
            {
                removed.Add(links[i]);
                links[i].gameObject.SetActive(false); // mắt thuộc prefab model lồng nhau nên không xóa được, tắt đi là đủ
            }

            return survivor;
        }

        // ChainRingView.tintRenderers trỏ vào từng mắt: thay bằng renderer gộp (giữ các renderer không bị xóa).
        private static void RetargetTint(GameObject root, HashSet<Renderer> removed, List<Renderer> kept)
        {
            if (removed.Count == 0)
            {
                return;
            }

            ChainRingView view = root.GetComponent<ChainRingView>();
            if (view == null)
            {
                return;
            }

            var so = new SerializedObject(view);
            SerializedProperty list = so.FindProperty("tintRenderers");
            var result = new List<Object>();
            for (int i = 0; i < list.arraySize; i++)
            {
                Object o = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (o != null && !removed.Contains(o as Renderer) && !result.Contains(o))
                {
                    result.Add(o);
                }
            }

            foreach (Renderer r in kept)
            {
                if (!result.Contains(r))
                {
                    result.Add(r);
                }
            }

            list.arraySize = result.Count;
            for (int i = 0; i < result.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = result[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool SameMaterials(Material[] a, Material[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static void EnsureFolder(string folder)
        {
            string trimmed = folder.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(trimmed))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(trimmed).Replace('\\', '/');
            EnsureFolder(parent + "/");
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(trimmed));
        }
    }
}
