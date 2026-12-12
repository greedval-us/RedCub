using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using RedCub.Bootstrap;
using RedCub.Infrastructure;
using RedCub.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Localization;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;

namespace RedCub.Editor
{
    public static class ProductionPreparation
    {
        public const string ScenePath="Assets/_RedCub/Scenes/RedCubProduction.unity";
        private const string Root="Assets/_RedCub";
        [MenuItem("Tools/RedCub/Endless/Prepare Current Product")]
        public static void Prepare()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save existing scene edits before explicit preparation.");
            EndlessArt.Prepare();var resources=Localization();var theme=Theme(resources);
            var scene=EditorSceneManager.OpenScene(ScenePath);
            resources=AssetDatabase.LoadAssetAtPath<LocalizationResources>(Root+"/Localization/LocalizationResources.asset");
            theme=AssetDatabase.LoadAssetAtPath<VisualTheme>(Root+"/Configs/EndlessTheme.asset");
            // This scene is the reviewed replacement target. No unrelated scene is touched.
            foreach(var root in scene.GetRootGameObjects())UnityEngine.Object.DestroyImmediate(root);
            var cameraObject=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));cameraObject.tag="MainCamera";var camera=cameraObject.GetComponent<Camera>();camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color32(255,247,226,255);cameraObject.transform.position=new Vector3(0,0,-10);
            var eventObject=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
            var ui=new GameObject("RedCub Endless Product");var view=ui.AddComponent<EndlessView>();view.theme=theme;view.EditorPreview(resources.CreateCatalog());
            var bootstrap=ui.AddComponent<EndlessBootstrap>();bootstrap.view=view;bootstrap.localization=resources;
            Prefabs(theme);EditorSceneManager.SaveScene(scene);EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};AssetDatabase.SaveAssets();
            Debug.Log("Endless product prepared: four modes, one production scene; explicit preparation only.");
        }
        private static LocalizationResources Localization()
        {
            const string path=Root+"/Localization";
            var locales=new[]{LocalizationEditorSettings.GetLocale(new LocaleIdentifier("ru")),LocalizationEditorSettings.GetLocale(new LocaleIdentifier("en"))};
            if(locales.Any(x=>x==null))throw new InvalidOperationException("Existing RU/EN locales are required.");
            var collection=LocalizationEditorSettings.GetStringTableCollection("RedCub");
            if(collection==null)throw new InvalidOperationException("Existing RedCub string collection missing.");
            var ru=(StringTable)collection.GetTable(locales[0].Identifier);var en=(StringTable)collection.GetTable(locales[1].Identifier);
            var allowed=new HashSet<string>(EndlessText.Rows.Select(x=>x[0]));
            foreach(var entry in collection.SharedData.Entries.ToArray())if(!allowed.Contains(entry.Key)){ru.RemoveEntry(entry.Id);en.RemoveEntry(entry.Id);collection.SharedData.RemoveKey(entry.Id);}
            foreach(var row in EndlessText.Rows)
            {var r=ru.GetEntry(row[0])??ru.AddEntry(row[0],row[1]);var e=en.GetEntry(row[0])??en.AddEntry(row[0],row[2]);r.Value=row[1];e.Value=row[2];r.IsSmart=e.IsSmart=row[1].Contains("{");}
            LocalizationEditorSettings.SetPreloadTableFlag(ru,true);LocalizationEditorSettings.SetPreloadTableFlag(en,true);EditorUtility.SetDirty(ru);EditorUtility.SetDirty(en);EditorUtility.SetDirty(collection.SharedData);
            var resources=AssetDatabase.LoadAssetAtPath<LocalizationResources>(path+"/LocalizationResources.asset");resources.russian=ru;resources.english=en;resources.russianLocale=locales[0];resources.englishLocale=locales[1];EditorUtility.SetDirty(resources);AssetDatabase.SaveAssets();return resources;
        }
        private static VisualTheme Theme(LocalizationResources resources)
        {
            string path=Root+"/Configs/EndlessTheme.asset";var theme=AssetDatabase.LoadAssetAtPath<VisualTheme>(path);
            if(theme==null){theme=ScriptableObject.CreateInstance<VisualTheme>();AssetDatabase.CreateAsset(theme,path);}
            string chars=new string((string.Concat(EndlessText.Rows.SelectMany(r=>r))+"0123456789 ×·→‹●▲◆ /+—Ёё").Where(c=>!char.IsControl(c)).Distinct().ToArray());
            var fallback=Font("Symbols","Assets/TextMesh Pro/Fonts/LiberationSans.ttf",chars,false);
            theme.body=Font("NunitoBody",Root+"/Fonts/Nunito-400.ttf",chars,true);theme.display=Font("NunitoDisplay",Root+"/Fonts/Nunito-900.ttf",chars,true);
            theme.body.fallbackFontAssetTable=new List<TMP_FontAsset>{fallback};theme.display.fallbackFontAssetTable=new List<TMP_FontAsset>{fallback};
            theme.sprites=Directory.GetFiles(EndlessArt.Root,"*.png").OrderBy(x=>x).Select(p=>new VisualTheme.NamedSprite{id=Path.GetFileNameWithoutExtension(p),sprite=AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\','/'))}).ToArray();
            EditorUtility.SetDirty(theme.body);EditorUtility.SetDirty(theme.display);EditorUtility.SetDirty(theme);
            string atlasPath=EndlessArt.Root+"/Endless.spriteatlas";var atlas=AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            if(atlas==null){atlas=new SpriteAtlas();AssetDatabase.CreateAsset(atlas,atlasPath);}var existing=atlas.GetPackables();if(existing.Length>0)atlas.Remove(existing);atlas.Add(theme.sprites.Select(x=>(UnityEngine.Object)x.sprite).ToArray());
            atlas.SetPackingSettings(new SpriteAtlasPackingSettings{padding=4,enableRotation=false,enableTightPacking=false});atlas.SetTextureSettings(new SpriteAtlasTextureSettings{readable=false,generateMipMaps=false,sRGB=true,filterMode=FilterMode.Bilinear});EditorUtility.SetDirty(atlas);AssetDatabase.SaveAssets();return theme;
        }
        private static TMP_FontAsset Font(string name,string source,string chars,bool permitFallback)
        {
            string path=Root+"/Fonts/"+name+".asset";var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if(font==null)
            {
                var input=AssetDatabase.LoadAssetAtPath<UnityEngine.Font>(source);if(input==null)throw new InvalidOperationException("Missing font: "+source);
                font=TMP_FontAsset.CreateFontAsset(input,90,12,GlyphRenderMode.SDFAA,2048,2048,AtlasPopulationMode.Dynamic,true);font.name=name;
                font.TryAddCharacters(chars,out string missing);AssetDatabase.CreateAsset(font,path);foreach(var texture in font.atlasTextures)AssetDatabase.AddObjectToAsset(texture,font);AssetDatabase.AddObjectToAsset(font.material,font);
                if(!string.IsNullOrEmpty(missing))Debug.Log("Font "+name+" fallback characters: "+missing);
            }
            font.TryAddCharacters(chars,out _);var serialized=new SerializedObject(font);serialized.FindProperty("m_ClearDynamicDataOnBuild").boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(font);return font;
        }
        private static void Prefabs(VisualTheme theme)
        {
            foreach(var item in new[]{new[]{"EndlessPanel","panel"},new[]{"EndlessCell","cell"},new[]{"EndlessTile","tile-blue"},new[]{"EndlessPrimary","primary"}})
            {
                var root=new GameObject(item[0],typeof(RectTransform));EndlessView.Picture("Surface",root.transform,theme.Get(item[1]),new Rect(0,0,160,160));
                PrefabUtility.SaveAsPrefabAsset(root,Root+"/Prefabs/"+item[0]+".prefab");UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
