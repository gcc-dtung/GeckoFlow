using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SnackyGo.Features.Gameplay
{
    /// <summary>
    /// Nhập model tắc kè gốc của Gecko Out (bản khôi phục trong <c>Assets/ThirdParty</c>) vào <c>_Project</c>:
    /// copy mesh đầu / lưỡi / chân và clip (GeckoIdle1..3, LegMove), tạo atlas đổi màu cho đầu, material, AnimatorController,
    /// rồi dựng 2 prefab <c>Prefabs/InGame/GeckoHeadModel</c> và <c>GeckoLegModel</c> (rig + Animator) để <see cref="GeckoSkin"/> gắn vào thân.
    /// Chạy lại được nhiều lần (ghi đè, giữ GUID của file đã có).
    /// </summary>
    public static class GeckoModelImporter
    {
        private const string SourceSnakePrefab =
            "Assets/ThirdParty/ModelGallery/Models/Game/Prefabs/Entities/SnakeEntities/Variants/RedSnakeEntity.prefab";

        private const string SourceClipFolder = "Assets/ThirdParty/GeckoOutRecovered/Animations/";
        private const string SourceTextureFolder = "Assets/ThirdParty/ModelGallery/Textures/Texture2D/";
        private const string SourcePatternTexture = "Assets/ThirdParty/GeckoOutRecovered/Textures/272_dragsnake-GreenSnakePattern3.png";

        private const string MeshFolder = "Assets/_Project/Source/Art/InGame/Meshes/Gecko";
        private const string ClipFolder = "Assets/_Project/Source/Art/InGame/Animations/Gecko";
        private const string TextureFolder = "Assets/_Project/Source/Art/InGame/Textures";
        private const string MaterialFolder = "Assets/_Project/Source/Effect/Materials";
        private const string PrefabFolder = "Assets/_Project/Prefabs/InGame";

        private const string HeadAtlasPath = TextureFolder + "/T_GeckoHeadAtlas.png";
        private const string PatternPath = TextureFolder + "/T_GeckoPattern.png";
        private const string HeadShaderPath = "Assets/_Project/Source/Effect/Shaders/GeckoHead.shader";
        private const string SkinShaderPath = "Assets/_Project/Source/Effect/Shaders/GeckoSkin.shader";

        /// <summary>Độ sáng (luminance) màu thân chuẩn trong atlas đỏ gốc – mốc tính độ đậm nhạt khi đổi màu.</summary>
        private const float ReferenceBodyLuminance = 0.404f;

        [MenuItem("Tools/SnackyGo/Art/Import Gecko Model")]
        public static void Import()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceSnakePrefab);
            if (source == null)
            {
                Debug.LogError($"[GeckoModelImporter] Không thấy prefab gốc: {SourceSnakePrefab} (ThirdParty/ModelGallery chỉ có ở máy chủ dự án).");
                return;
            }

            EnsureFolder(MeshFolder);
            EnsureFolder(ClipFolder);

            Mesh headMesh = CopyAsset<Mesh>("Assets/ThirdParty/ModelGallery/Meshes/GeckoHead1.asset", MeshFolder + "/SM_GeckoHead.asset");
            Mesh tongueMesh = CopyAsset<Mesh>("Assets/ThirdParty/ModelGallery/Meshes/GeckoTonque.asset", MeshFolder + "/SM_GeckoTongue.asset");
            Mesh legMesh = CopyAsset<Mesh>("Assets/ThirdParty/ModelGallery/Meshes/Leg1Test.asset", MeshFolder + "/SM_GeckoLegRig.asset");

            AnimationClip idle1 = CopyAsset<AnimationClip>(SourceClipFolder + "GeckoIdle1.anim", ClipFolder + "/GeckoIdle1.anim");
            AnimationClip idle2 = CopyAsset<AnimationClip>(SourceClipFolder + "GeckoIdle2.anim", ClipFolder + "/GeckoIdle2.anim");
            AnimationClip idle3 = CopyAsset<AnimationClip>(SourceClipFolder + "GeckoIdle3.anim", ClipFolder + "/GeckoIdle3.anim");
            AnimationClip legMove = CopyAsset<AnimationClip>(SourceClipFolder + "LegMove.anim", ClipFolder + "/LegMove.anim");

            Texture2D headAtlas = BuildHeadAtlas();
            Texture2D pattern = CopyPattern();

            Material headMat = EnsureMaterial(MaterialFolder + "/M_GeckoHead.mat", HeadShaderPath);
            headMat.SetTexture("_BaseMap", headAtlas);
            EditorUtility.SetDirty(headMat);

            Material skinMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/M_GeckoSkin.mat");
            if (skinMat != null && pattern != null)
            {
                skinMat.SetTexture("_BaseMap", pattern);
                EditorUtility.SetDirty(skinMat);
            }

            Material limbMat = EnsureMaterial(MaterialFolder + "/M_GeckoLimb.mat", SkinShaderPath);

            AnimatorController headController = BuildHeadController(idle1, idle2, idle3);
            AnimatorController legController = BuildLegController(legMove);

            BuildHeadPrefab(source, headMesh, tongueMesh, headMat, headController);
            BuildLegPrefab(source, legMesh, limbMat, legController);

            AssetDatabase.SaveAssets();
            Debug.Log("[GeckoModelImporter] Đã nhập model tắc kè gốc: GeckoHeadModel, GeckoLegModel, atlas, clip, controller.");
        }

        /// <summary>
        /// Atlas đầu đổi màu được: so atlas đỏ và xanh của bản gốc, pixel khác nhau là "màu thân" (A = 0, RGB = độ đậm nhạt / 2, lưu sRGB),
        /// pixel giống nhau giữ nguyên (mắt, lưỡi, răng…, A = 1). Shader GeckoHead tô màu tắc kè vào phần A = 0.
        /// </summary>
        private static Texture2D BuildHeadAtlas()
        {
            Texture2D red = ReadTexture(SourceTextureFolder + "ColorRed.png");
            Texture2D blue = ReadTexture(SourceTextureFolder + "ColorBlue.png");
            if (red == null || blue == null || red.width != blue.width || red.height != blue.height)
            {
                Debug.LogError("[GeckoModelImporter] Thiếu / lệch kích thước atlas ColorRed / ColorBlue.");
                return null;
            }

            Color[] r = red.GetPixels();
            Color[] b = blue.GetPixels();
            Color[] o = new Color[r.Length];
            int tinted = 0;
            for (int i = 0; i < r.Length; i++)
            {
                Color a = r[i];
                Color c = b[i];
                float diff = Mathf.Abs(a.r - c.r) + Mathf.Abs(a.g - c.g) + Mathf.Abs(a.b - c.b);
                if (diff > 0.08f)
                {
                    float lum = (0.299f * a.r) + (0.587f * a.g) + (0.114f * a.b);
                    float shade = Mathf.Clamp(lum / ReferenceBodyLuminance, 0f, 2f) * 0.5f;
                    o[i] = new Color(shade, shade, shade, 0f);
                    tinted++;
                }
                else
                {
                    o[i] = new Color(a.r, a.g, a.b, 1f);
                }
            }

            Texture2D outTex = new Texture2D(red.width, red.height, TextureFormat.RGBA32, false);
            outTex.SetPixels(o);
            outTex.Apply();
            File.WriteAllBytes(HeadAtlasPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
            Object.DestroyImmediate(red);
            Object.DestroyImmediate(blue);

            AssetDatabase.ImportAsset(HeadAtlasPath, ImportAssetOptions.ForceUpdate);
            ConfigureRawTexture(HeadAtlasPath, FilterMode.Point, true);
            Debug.Log($"[GeckoModelImporter] Atlas đầu: {tinted} pixel màu thân.");
            return AssetDatabase.LoadAssetAtPath<Texture2D>(HeadAtlasPath);
        }

        private static Texture2D CopyPattern()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(PatternPath) == null)
            {
                AssetDatabase.CopyAsset(SourcePatternTexture, PatternPath);
            }

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(PatternPath);
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(PatternPath);
        }

        private static AnimatorController BuildHeadController(AnimationClip idle1, AnimationClip idle2, AnimationClip idle3)
        {
            string path = ClipFolder + "/AC_GeckoHead.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Như bản gốc (GechoHead1AnimController): Idle1 mặc định, thỉnh thoảng chuyển Idle2 / Idle3 rồi về.
            AnimatorState s1 = sm.AddState("Idle1");
            s1.motion = idle1;
            AnimatorState s2 = sm.AddState("Idle2");
            s2.motion = idle2;
            AnimatorState s3 = sm.AddState("Idle3");
            s3.motion = idle3;
            sm.defaultState = s1;

            AddExitTimeTransition(s1, s2, 3f);
            AddExitTimeTransition(s2, s1, 1f);
            AddExitTimeTransition(s1, s3, 5f);
            AddExitTimeTransition(s3, s1, 1f);
            return controller;
        }

        private static AnimatorController BuildLegController(AnimationClip legMove)
        {
            string path = ClipFolder + "/AC_GeckoLeg.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorState move = controller.layers[0].stateMachine.AddState("LegMove");
            move.motion = legMove;
            controller.AddParameter("StridePhase", AnimatorControllerParameterType.Float);
            move.timeParameter = "StridePhase";
            move.timeParameterActive = true;
            controller.layers[0].stateMachine.defaultState = move;
            return controller;
        }

        private static void AddExitTimeTransition(AnimatorState from, AnimatorState to, float exitTime)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = 0.15f;
        }

        private static void BuildHeadPrefab(GameObject source, Mesh headMesh, Mesh tongueMesh, Material mat, RuntimeAnimatorController controller)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Transform head = instance.transform.Find("GeckoHead1");
            head.SetParent(null, false);
            Object.DestroyImmediate(instance);
            head.name = "GeckoHeadModel";

            Transform rigRoot = head.Find("GechoHead1");
            foreach (SkinnedMeshRenderer smr in head.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.gameObject.activeSelf)
                {
                    Object.DestroyImmediate(smr.gameObject);
                    continue;
                }

                smr.sharedMesh = smr.name == "GeckoTonque" ? tongueMesh : headMesh;
                smr.sharedMaterial = mat;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Animator đặt ở GechoHead1: đường dẫn trong clip bắt đầu từ "GeckoArmature/...".
            Animator animator = rigRoot.GetComponent<Animator>();
            if (animator == null)
            {
                animator = rigRoot.gameObject.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;

            PrefabUtility.SaveAsPrefabAsset(head.gameObject, PrefabFolder + "/GeckoHeadModel.prefab");
            Object.DestroyImmediate(head.gameObject);
        }

        private static void BuildLegPrefab(GameObject source, Mesh legMesh, Material mat, RuntimeAnimatorController controller)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Transform leg = instance.transform.Find("LegLeft_Model");
            leg.SetParent(null, false);
            Object.DestroyImmediate(instance);
            leg.name = "GeckoLegModel";
            leg.localPosition = Vector3.zero;
            leg.localRotation = Quaternion.identity;
            leg.localScale = Vector3.one;

            Transform rigRoot = leg.Find("Leg1Test");
            foreach (SkinnedMeshRenderer smr in leg.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMesh = legMesh;
                smr.sharedMaterial = mat;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Animator đặt ở Leg1Test: đường dẫn trong clip bắt đầu từ "Armature.002/...".
            Animator animator = rigRoot.GetComponent<Animator>();
            if (animator == null)
            {
                animator = rigRoot.gameObject.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;

            PrefabUtility.SaveAsPrefabAsset(leg.gameObject, PrefabFolder + "/GeckoLegModel.prefab");
            Object.DestroyImmediate(leg.gameObject);
        }

        private static Material EnsureMaterial(string path, string shaderPath)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            return mat;
        }

        private static T CopyAsset<T>(string from, string to) where T : Object
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(to);
            T src = AssetDatabase.LoadAssetAtPath<T>(from);
            if (src == null)
            {
                Debug.LogError($"[GeckoModelImporter] Không thấy {from}");
                return existing;
            }

            if (existing == null)
            {
                AssetDatabase.CopyAsset(from, to);
                return AssetDatabase.LoadAssetAtPath<T>(to);
            }

            EditorUtility.CopySerialized(src, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Texture2D ReadTexture(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            return tex;
        }

        private static void ConfigureRawTexture(string path, FilterMode filter, bool srgb)
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.filterMode = filter;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = srgb;
            importer.alphaIsTransparency = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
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
