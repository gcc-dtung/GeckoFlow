using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Nhập model khóa &amp; chìa (ổ khóa + xích quanh đầu, vòng xích quấn thân, chìa buộc dây thừng, hiệu ứng xích vỡ, âm thanh)
    /// từ <c>Assets/ThirdParty</c> (chỉ có trên máy chủ dự án, không lên git) vào <c>_Project</c>:
    /// chép mesh / material / texture sang <c>Source/Art/InGame/LockKey</c>, bỏ script + Animator gốc,
    /// rồi lưu prefab sạch vào <c>Prefabs/InGame/Mechanics/LockKey</c> (gán vào <c>MechanicMarker</c> / <c>MechanicsView</c> qua field, không tải bằng Resources).
    /// Chạy lại được nhiều lần (ghi đè).
    /// </summary>
    public static class LockKeyModelImporter
    {
        private const string Src = "Assets/ThirdParty/ModelGallery/Models/";
        private const string SrcAudio = "Assets/ThirdParty/GeckoOutRecovered/Audio/";

        private const string ArtFolder = "Assets/_Project/Source/Art/InGame/LockKey";
        private const string MeshFolder = ArtFolder + "/Meshes";
        private const string MaterialFolder = ArtFolder + "/Materials";
        private const string TextureFolder = ArtFolder + "/Textures";
        private const string ResourceFolder = "Assets/_Project/Prefabs/InGame/Mechanics/LockKey";
        private const string AudioFolder = "Assets/_Project/Source/Audio/LockKey";

        private static readonly (string src, string dst)[] Prefabs =
        {
            (Src + "Game/Prefabs/Entities/SnakeLocking/SnakeLock/Variants/SilverSnakeLockEntity.prefab", "LockRig_Silver"),
            (Src + "Game/Prefabs/Entities/SnakeLocking/SnakeLock/Variants/GoldSnakeLockEntity.prefab", "LockRig_Gold"),
            (Src + "Game/Prefabs/Entities/SnakeLocking/SnakeKey/Variants/SilverSnakeKeyEntity.prefab", "KeyRig_Silver"),
            (Src + "Game/Prefabs/Entities/SnakeLocking/SnakeKey/Variants/GoldSnakeKeyEntity.prefab", "KeyRig_Gold"),
            (Src + "GameObject/SilverSnakeLockChainEntity.prefab", "ChainRing_Silver"),
            (Src + "GameObject/GoldSnakeLockChainEntity.prefab", "ChainRing_Gold"),
            (Src + "GameObject/SilverChainExplosive.prefab", "ChainBreakFx_Silver"),
            (Src + "GameObject/GoldChainExplosive.prefab", "ChainBreakFx_Gold"),
        };

        private static readonly (string src, string dst)[] Clips =
        {
            (SrcAudio + "chain_sound.ogg", "SFX_ChainBreak.ogg"),
            (SrcAudio + "lock_sound2.ogg", "SFX_LockOpen.ogg"),
            (SrcAudio + "locked-gecko-chain.ogg", "SFX_KeyInsert.ogg"),
        };

        private static readonly Dictionary<Object, Object> Copied = new Dictionary<Object, Object>();

        [MenuItem("Tools/SnackyGo/Art/Import Lock-Key Models")]
        public static void Import()
        {
            Copied.Clear();
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);
            EnsureFolder(ResourceFolder);
            EnsureFolder(AudioFolder);

            int ok = 0;
            foreach ((string src, string dst) in Prefabs)
            {
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(src);
                if (source == null)
                {
                    Debug.LogError($"[LockKeyModelImporter] Không thấy prefab gốc: {src} (ThirdParty chỉ có ở máy chủ dự án).");
                    continue;
                }

                GameObject clone = Object.Instantiate(source);
                clone.name = dst;
                Clean(clone);
                PrefabUtility.SaveAsPrefabAsset(clone, $"{ResourceFolder}/{dst}.prefab");
                Object.DestroyImmediate(clone);
                ok++;
            }

            foreach ((string src, string dst) in Clips)
            {
                string to = $"{AudioFolder}/{dst}";
                if (AssetDatabase.LoadAssetAtPath<AudioClip>(src) == null)
                {
                    Debug.LogWarning($"[LockKeyModelImporter] Không thấy âm thanh {src}");
                    continue;
                }

                if (AssetDatabase.LoadAssetAtPath<AudioClip>(to) == null)
                {
                    AssetDatabase.CopyAsset(src, to);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LockKeyModelImporter] Đã nhập {ok}/{Prefabs.Length} prefab khóa & chìa vào {ResourceFolder}.");
        }

        /// <summary>Bỏ script / Animator / collider gốc, chép mesh + material + texture sang _Project.</summary>
        private static void Clean(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is ParticleSystem
                        || c is ParticleSystemRenderer || c is TrailRenderer)
                    {
                        continue;
                    }

                    Object.DestroyImmediate(c);
                }

                if (t.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    mf.sharedMesh = CopyMesh(mf.sharedMesh);
                }

                if (t.TryGetComponent(out ParticleSystemRenderer psr) && psr.mesh != null)
                {
                    psr.mesh = CopyMesh(psr.mesh);
                }

                if (t.TryGetComponent(out Renderer r))
                {
                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = CopyMaterial(mats[i]);
                    }

                    r.sharedMaterials = mats;
                    if (r is ParticleSystemRenderer p && p.trailMaterial != null)
                    {
                        p.trailMaterial = CopyMaterial(p.trailMaterial);
                    }
                }
            }
        }

        private static Mesh CopyMesh(Mesh mesh)
        {
            string path = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/ThirdParty"))
            {
                return mesh;                                     // mesh dựng sẵn của Unity / đã ở _Project
            }

            return CopyTo(mesh, $"{MeshFolder}/{Safe(mesh.name)}.asset");
        }

        private static Material CopyMaterial(Material mat)
        {
            if (mat == null)
            {
                return null;
            }

            string path = AssetDatabase.GetAssetPath(mat);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/ThirdParty"))
            {
                return mat;
            }

            Material copy = CopyTo(mat, $"{MaterialFolder}/{Safe(mat.name)}.mat");
            if (copy == null)
            {
                return mat;
            }

            // shader gốc không chạy được (thiếu / lỗi) → dùng URP Lit, giữ màu
            if (copy.shader == null || !copy.shader.isSupported || copy.shader.name.Contains("InternalErrorShader"))
            {
                Color c = copy.HasProperty("_BaseColor") ? copy.GetColor("_BaseColor") : copy.HasProperty("_Color") ? copy.GetColor("_Color") : Color.white;
                copy.shader = Shader.Find("Universal Render Pipeline/Lit");
                copy.SetColor("_BaseColor", c);
            }

            foreach (string prop in copy.GetTexturePropertyNames())
            {
                Texture tex = copy.GetTexture(prop);
                string tp = tex != null ? AssetDatabase.GetAssetPath(tex) : null;
                if (string.IsNullOrEmpty(tp) || !tp.StartsWith("Assets/ThirdParty"))
                {
                    continue;
                }

                copy.SetTexture(prop, CopyTo(tex, $"{TextureFolder}/{Path.GetFileName(tp)}"));
            }

            EditorUtility.SetDirty(copy);
            return copy;
        }

        private static T CopyTo<T>(T src, string to) where T : Object
        {
            if (Copied.TryGetValue(src, out Object done))
            {
                return (T)done;
            }

            string from = AssetDatabase.GetAssetPath(src);
            if (AssetDatabase.LoadAssetAtPath<T>(to) == null && !AssetDatabase.CopyAsset(from, to))
            {
                Debug.LogError($"[LockKeyModelImporter] Không chép được {from} → {to}");
                return src;
            }

            T result = AssetDatabase.LoadAssetAtPath<T>(to);
            Copied[src] = result;
            return result;
        }

        private static string Safe(string n)
        {
            foreach (char ch in Path.GetInvalidFileNameChars())
            {
                n = n.Replace(ch, '_');
            }

            return n;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
