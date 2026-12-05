using GeckoGo.Shared;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GeckoGo.Features.Gameplay
{
    public static class DataGameThemeBuilder
    {
        private const string Art="Assets/_Project/Source/Art/UI/Gameplay/DataGame/";
        private const string Mats="Assets/_Project/Source/Effect/Materials/";
        private static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex,out var color); return color; }

        [MenuItem("Tools/GeckoGo/Gameplay/Apply DataGame Indigo UI")]
        public static void Apply()
        {
            Import("BackgroundPattern",Vector4.zero);
            Import("SettingsGear",Vector4.zero);
            Import("ProgressTrack",new Vector4(22,18,22,18));
            Import("PurplePanel",new Vector4(32,40,32,40));
            Import("BoosterSocket",new Vector4(26,26,26,26));
            Import("PurpleButton",new Vector4(54,64,54,64));
            var border=MakeMaterial("M_IndigoBorder","#6D4D99");
            var panel=MakeMaterial("M_IndigoPanel","#242033");
            var picturePanel=MakeMaterial("M_IndigoPicture","#302440");
            var background=GameObject.Find("Canvas_Background/Background").GetComponent<Image>();
            background.sprite=Sprite("BackgroundPattern");
            background.material=null;
            background.color=Hex("#8CAAFF");
            background.preserveAspect=false;
            var board=Object.FindObjectOfType<BoardView>(true);
            var so=new SerializedObject(board);
            SetColor(so,"tileColor","#3B354B");SetColor(so,"tileColorAlt","#3E384F");
            SetColor(so,"floorLineColor","#282234");SetColor(so,"dragHighlightColor","#766091");
            SetMaterial(so,"wallTemplate",border);SetMaterial(so,"pictureWallTemplate",border);
            SetMaterial(so,"plinthMeshFilter",border);SetMaterial(so,"borderTemplate",border);
            so.ApplyModifiedPropertiesWithoutUndo();
            var pictureSo=new SerializedObject(Object.FindObjectOfType<PictureView>(true));
            pictureSo.FindProperty("pixelMesh").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Source/Art/InGame/Meshes/DataGame/PixelBlockSource.asset");
            pictureSo.FindProperty("seamlessPixels").boolValue=true;
            pictureSo.ApplyModifiedPropertiesWithoutUndo();
            SetMaterial(pictureSo,"frameMeshFilter",border);SetMaterial(pictureSo,"backPlateMeshFilter",picturePanel);
            ApplyPictureStyle(Object.FindObjectOfType<PictureView>(true));
            var traySo=new SerializedObject(Object.FindObjectOfType<TrayView>(true));
            traySo.FindProperty("panelMaterial").objectReferenceValue=panel;
            traySo.FindProperty("frameMaterial").objectReferenceValue=border;
            var slotSo=new SerializedObject(traySo.FindProperty("slotTemplate").objectReferenceValue);
            SetColor(slotSo,"emptyBaseColor","#3D324F");SetColor(slotSo,"lockedBaseColor","#2B243D");SetColor(slotSo,"occupiedBaseColor","#51416C");
            slotSo.ApplyModifiedPropertiesWithoutUndo();traySo.ApplyModifiedPropertiesWithoutUndo();
            ApplyHud(Object.FindObjectOfType<GameplayHUD>(true));
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
            EditorSceneManager.SaveScene(board.gameObject.scene);
        }

        public static void ApplyPictureStyle(PictureView picture)
        {
            var blockMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/Source/Art/InGame/Meshes/DataGame/PixelBlockSource.asset");

            var so = new SerializedObject(picture);
            if (blockMesh != null) so.FindProperty("pixelMesh").objectReferenceValue = blockMesh;
            so.FindProperty("seamlessPixels").boolValue = true;
            so.FindProperty("slimPictureFrame").boolValue = true;
            so.FindProperty("frameBorder").floatValue = 0.105f;
            so.FindProperty("innerBorder").floatValue = 0.10f;
            so.FindProperty("shadowScale").floatValue = 1.07f;
            so.FindProperty("shadowOffset").floatValue = 0.18f;

            var frame = MakeMaterial("M_PictureGalleryFrame", "#9672F0");
            frame.SetColor("_Ambient", new Color(0.50f, 0.40f, 0.76f, 1f));
            frame.SetColor("_ShadowTint", new Color(0.45f, 0.32f, 0.78f, 1f));
            frame.SetColor("_SpecColor", new Color(0.98f, 0.92f, 1f, 0.72f));
            frame.SetFloat("_Gloss", 52f);
            frame.SetColor("_RimColor", new Color(0.90f, 0.80f, 1f, 0.52f));
            frame.SetFloat("_RimPower", 2.0f);
            SetMaterial(so, "frameMeshFilter", frame);

            var backing = AssetDatabase.LoadAssetAtPath<Material>(Mats + "M_PictureGalleryBacking.mat");
            var backingShader = Shader.Find("GeckoGo/PictureBacking");
            if (backing == null)
            {
                backing = new Material(backingShader != null ? backingShader : Shader.Find("GeckoGo/SoftToy")) { name = "M_PictureGalleryBacking" };
                AssetDatabase.CreateAsset(backing, Mats + "M_PictureGalleryBacking.mat");
            }
            else if (backingShader != null)
            {
                backing.shader = backingShader;
            }
            backing.SetColor("_BaseColor", Hex("#191242"));
            backing.SetColor("_EdgeShadowColor", Hex("#09051F"));
            backing.SetFloat("_ShadowWidthX", 0.08f);
            backing.SetFloat("_ShadowWidthZ", 0.11f);
            backing.SetFloat("_TopShadowBoost", 0.5f);
            backing.SetFloat("_CenterGlow", 0.045f);
            SetMaterial(so, "backPlateMeshFilter", backing);

            so.ApplyModifiedPropertiesWithoutUndo();

            var pixel = AssetDatabase.LoadAssetAtPath<Material>(Mats + "M_PicturePixel.mat");
            var pixelShader = Shader.Find("GeckoGo/PicturePixel");
            if (pixel != null)
            {
                if (pixelShader != null) pixel.shader = pixelShader;
                pixel.SetColor("_BaseColor", Color.white);
                pixel.SetFloat("_TopBrightness", 1.06f);
                pixel.SetFloat("_SideShade", 0.80f);
                pixel.SetFloat("_GridSeamStrength", 0f);
                pixel.SetFloat("_GridSeamWidth", 0.055f);
                pixel.SetColor("_SpecColor", new Color(1f, 1f, 1f, 0.42f));
                pixel.SetFloat("_Gloss", 36f);
                pixel.SetFloat("_TopSheen", 0f);
                pixel.SetColor("_RimColor", new Color(1f, 1f, 1f, 0.12f));
                pixel.SetFloat("_RimPower", 3f);
                pixel.SetColor("_EyeColor", new Color(0.10f, 0.08f, 0.16f, 1f));
                pixel.SetColor("_EyeHighlight", new Color(1f, 1f, 1f, 0.92f));
                pixel.SetFloat("_ShowFace", 0f);
                pixel.SetFloat("_BottomAO", 0f);
                EditorUtility.SetDirty(pixel);
            }
            EditorUtility.SetDirty(frame);
            EditorUtility.SetDirty(backing);
        }

        public static void ApplyHud(GameplayHUD hud)
        {
            var root=hud.transform;
            var safe=root.GetComponent<SafeAreaZone>();
            var safeSo=new SerializedObject(safe);safeSo.FindProperty("bottom").boolValue=true;safeSo.ApplyModifiedPropertiesWithoutUndo();
            var top=root.Find("TopBar") as RectTransform;
            var pill=top.Find("LevelPill") as RectTransform;
            var progress=top.Find("ProgressBar") as RectTransform;
            if(progress==null)progress=pill.Find("ProgressBar") as RectTransform;
            var level=pill.GetComponentInChildren<TextMeshProUGUI>(true);
            if(level.name!="LevelText")level=pill.Find("LevelText").GetComponent<TextMeshProUGUI>();
            var image=pill.GetComponent<Image>();image.enabled=false;
            var frame=pill.Find("RibbonFrame") as RectTransform;
            if(frame==null)frame=CreateRect(pill,"RibbonFrame");
            frame.anchorMin=Vector2.zero;frame.anchorMax=Vector2.one;frame.offsetMin=Vector2.zero;frame.offsetMax=Vector2.zero;
            var ribbon=frame.GetComponent<LevelProgressRibbon>();
            if(ribbon==null)ribbon=frame.gameObject.AddComponent<LevelProgressRibbon>();
            ribbon.color=Hex("#9972CE");ribbon.raycastTarget=true;
            pill.GetComponent<Button>().targetGraphic=ribbon;
            pill.anchorMin=new Vector2(0,1);pill.anchorMax=new Vector2(1,1);pill.pivot=new Vector2(0.5f,1);
            pill.sizeDelta=new Vector2(-156,112);pill.anchoredPosition=new Vector2(-48,-8);
            progress.SetParent(pill,false);progress.SetAsFirstSibling();
            frame.SetAsFirstSibling();
            Rect(progress,new Vector2(0,0),new Vector2(0,0),new Vector2(20,13),new Vector2(0,40));
            progress.anchorMax=new Vector2(1,0);progress.sizeDelta=new Vector2(-128,40);
            var track=progress.GetComponent<Image>();track.sprite=Sprite("ProgressTrack");track.type=Image.Type.Sliced;track.color=Color.white;
            var fill=progress.Find("Fill").GetComponent<Image>();fill.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");fill.color=Hex("#B995ED");
            var percent=progress.Find("ProgressText").GetComponent<TextMeshProUGUI>();
            Rect(percent.rectTransform,new Vector2(1,0.5f),new Vector2(0,0.5f),new Vector2(14,0),new Vector2(84,42));percent.fontSize=25;percent.alignment=TextAlignmentOptions.Center;
            Rect(level.rectTransform,new Vector2(0.5f,1),new Vector2(0.5f,1),new Vector2(0,-5),new Vector2(270,38));level.fontSize=30;level.color=Color.white;level.transform.SetAsLastSibling();
            var settings=top.Find("SettingsButton") as RectTransform;
            Rect(settings,new Vector2(1,1),new Vector2(1,1),new Vector2(-18,-18),new Vector2(92,92));
            // Nút cài đặt dùng chung kiểu nút vuông + bánh răng trắng (ColorBlast) như prefab SettingsButton.
            var settingsImage=settings.GetComponent<Image>();settingsImage.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Source/Art/UI/Settings/ColorBlast/UI_PanelBlue.png");settingsImage.type=Image.Type.Simple;settingsImage.preserveAspect=true;settingsImage.color=Color.white;
            var gear=settings.Find("Gear").GetComponent<Image>();gear.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Source/Art/UI/Settings/ColorBlast/UI_IconGearWhite.png");gear.preserveAspect=true;gear.color=Color.white;
            var restart=top.Find("RestartButton");if(restart!=null)restart.gameObject.SetActive(false);
            var hudSo=new SerializedObject(hud);hudSo.FindProperty("restartButton").objectReferenceValue=null;hudSo.ApplyModifiedPropertiesWithoutUndo();
            var dock=root.Find("BoosterDock") as RectTransform;
            if(dock==null)dock=CreateRect(root,"BoosterDock");
            Rect(dock,new Vector2(0.5f,0),new Vector2(0.5f,0),new Vector2(0,14),new Vector2(740,156));
            var dockImage=dock.GetComponent<Image>();if(dockImage==null)dockImage=dock.gameObject.AddComponent<Image>();
            dockImage.sprite=Sprite("PurpleButton");dockImage.type=Image.Type.Sliced;dockImage.color=Hex("#C3AEDB");dockImage.raycastTarget=false;
            for(int i=0;i<3;i++)
            {
                var socket=dock.Find("BoosterSlot"+(i+1)) as RectTransform;
                if(socket==null)socket=CreateRect(dock,"BoosterSlot"+(i+1));
                Rect(socket,new Vector2(0.5f,0.5f),new Vector2(0.5f,0.5f),new Vector2((i-1)*222,0),new Vector2(126,126));
                var graphic=socket.GetComponent<Image>();if(graphic==null)graphic=socket.gameObject.AddComponent<Image>();
                graphic.sprite=Sprite("BoosterSocket");graphic.type=Image.Type.Sliced;graphic.color=Hex("#C2A6E4");graphic.raycastTarget=false;
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(settings);
            PrefabUtility.RecordPrefabInstancePropertyModifications(settingsImage);
            PrefabUtility.RecordPrefabInstancePropertyModifications(gear);
            EditorUtility.SetDirty(hud);
        }

        private static void Import(string name,Vector4 border)
        {
            var importer=AssetImporter.GetAtPath(Art+name+".png") as TextureImporter;
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spriteBorder=border;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        }
        private static Sprite Sprite(string name)=>AssetDatabase.LoadAssetAtPath<Sprite>(Art+name+".png");
        private static Material MakeMaterial(string name,string hex)
        {
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Mats+name+".mat");
            if(mat==null){mat=new Material(AssetDatabase.LoadAssetAtPath<Material>(Mats+"M_PanelPlate.mat")){name=name};AssetDatabase.CreateAsset(mat,Mats+name+".mat");}
            mat.SetColor("_BaseColor",Hex(hex));mat.SetTexture("_BaseMap",null);
            mat.SetColor("_SpecColor",Color.clear);mat.SetColor("_RimColor",Color.clear);EditorUtility.SetDirty(mat);return mat;
        }
        private static void SetColor(SerializedObject so,string name,string hex)=>so.FindProperty(name).colorValue=Hex(hex);
        private static void SetMaterial(SerializedObject so,string field,Material mat)
        {
            var target=so.FindProperty(field).objectReferenceValue as Component;if(target==null)return;
            foreach(var renderer in target.GetComponentsInChildren<Renderer>(true))
            {var list=renderer.sharedMaterials;for(int i=0;i<list.Length;i++)list[i]=mat;renderer.sharedMaterials=list;PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);EditorUtility.SetDirty(renderer);}
        }
        private static RectTransform CreateRect(Transform parent,string name){var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);return rect;}
        private static void Rect(RectTransform r,Vector2 anchor,Vector2 pivot,Vector2 pos,Vector2 size){r.anchorMin=anchor;r.anchorMax=anchor;r.pivot=pivot;r.anchoredPosition=pos;r.sizeDelta=size;r.localScale=Vector3.one;}
    }
}
