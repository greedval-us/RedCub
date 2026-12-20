using System;
using System.IO;
using System.Linq;
using System.Xml;
using RedCub.Bootstrap;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RedCub.Editor
{
    public static class ProductionAndroid
    {
        public const string OutputRoot="Builds/Android/SmoothSwipe";
        public static bool ActiveBuild { get; private set; }
        [MenuItem("Tools/RedCub/Production/Prepare Android Identity")]
        public static void Prepare()
        {
            const string root="Assets/_RedCub/Art/Launcher/";
            foreach(string name in new[]{"legacy","adaptive-background","adaptive-foreground","monochrome"})
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(root+name+".png");
                if(importer==null)throw new BuildFailedException("Missing derived launcher asset: "+name);
                importer.textureType=TextureImporterType.Default;importer.mipmapEnabled=false;importer.isReadable=false;importer.alphaIsTransparency=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            }
            var background=AssetDatabase.LoadAssetAtPath<Texture2D>(root+"adaptive-background.png");var foreground=AssetDatabase.LoadAssetAtPath<Texture2D>(root+"adaptive-foreground.png");var legacy=AssetDatabase.LoadAssetAtPath<Texture2D>(root+"legacy.png");
            var target=NamedBuildTarget.Android;var icons=PlayerSettings.GetPlatformIcons(target,AndroidPlatformIconKind.Adaptive);
            foreach(var icon in icons)icon.SetTextures(background,foreground);PlayerSettings.SetPlatformIcons(target,AndroidPlatformIconKind.Adaptive,icons);
            #pragma warning disable 618
            foreach(var kind in new[]{AndroidPlatformIconKind.Legacy,AndroidPlatformIconKind.Round}){icons=PlayerSettings.GetPlatformIcons(target,kind);foreach(var icon in icons)icon.SetTexture(legacy);PlayerSettings.SetPlatformIcons(target,kind,icons);}
            #pragma warning restore 618
            // Keep identifier, display version and signing identity. Baseline versionCode was 1.
            if(PlayerSettings.Android.bundleVersionCode<7)PlayerSettings.Android.bundleVersionCode=7;
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/RedCub/Production/Build Development APK")]
        public static void BuildDevelopment()=>Build("development",false,true,false);
        [MenuItem("Tools/RedCub/Production/Build Nondevelopment Test APK")]
        public static void BuildReleaseTest()=>Build("release-test",false,false,false);
        [MenuItem("Tools/RedCub/Production/Build Review AAB")]
        public static void BuildReviewBundle()=>Build("review",true,false,false);
        public static void BuildDistributionBundle()=>Build("distribution",true,false,true);
        [MenuItem("Tools/RedCub/Production/Build All Review Flavors")]
        public static void BuildAllReviewFlavors(){BuildReleaseTest();BuildReviewBundle();BuildDevelopment();}
        private static void Build(string flavor,bool bundle,bool development,bool requireProductionKey)
        {
            if(EditorApplication.isPlaying)throw new BuildFailedException("Stop Play Mode before building.");
            if(requireProductionKey&&!PlayerSettings.Android.useCustomKeystore)throw new BuildFailedException("Authorized production signing identity is not configured. No credentials were created.");
            ProductionValidation.Validate();Prepare();
            bool oldBundle=EditorUserBuildSettings.buildAppBundle,oldDevelopment=EditorUserBuildSettings.development,oldDebug=EditorUserBuildSettings.allowDebugging,oldProfiler=EditorUserBuildSettings.connectProfiler;
            var oldBackend=PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);var oldArchitectures=PlayerSettings.Android.targetArchitectures;var oldTarget=PlayerSettings.Android.targetSdkVersion;
            var priorLevel = UnityEditor.Android.UserBuildSettings.DebugSymbols.level;
            var priorFormat = UnityEditor.Android.UserBuildSettings.DebugSymbols.format;
            bool oldInternetPermission=PlayerSettings.Android.forceInternetPermission;
            string signing=PlayerSettings.Android.useCustomKeystore?"custom-key":"debug-signed";
            string path=OutputRoot+"/RedCub-"+flavor+"-"+signing+(bundle?".aab":".apk");Directory.CreateDirectory(OutputRoot);
            try
            {
                PlayerSettings.Android.forceInternetPermission=true; // Crashlytics uploads queued reports when online.
                ActiveBuild=true;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.level = Unity.Android.Types.DebugSymbolLevel.SymbolTable;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.format = Unity.Android.Types.DebugSymbolFormat.Zip;
                if (bundle) UnityEditor.Android.UserBuildSettings.DebugSymbols.format |= Unity.Android.Types.DebugSymbolFormat.IncludeInBundle;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64;
                PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
                EditorUserBuildSettings.buildAppBundle=bundle;EditorUserBuildSettings.development=development;EditorUserBuildSettings.allowDebugging=false;EditorUserBuildSettings.connectProfiler=false;
                var options=BuildOptions.DetailedBuildReport|BuildOptions.CompressWithLz4;if(development)options|=BuildOptions.Development;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ProductionPreparation.ScenePath},target=BuildTarget.Android,locationPathName=path,options=options});
                File.WriteAllText(path+".report.txt","Result: "+report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nWarnings: "+report.summary.totalWarnings+"\nBytes: "+report.summary.totalSize+"\nDuration: "+report.summary.totalTime+"\nUnity: "+UnityEngine.Application.unityVersion+"\nDevelopment: "+development+"\nSigning: "+signing+"\nApplication ID: "+PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)+"\nVersionCode: "+PlayerSettings.Android.bundleVersionCode+"\nTarget SDK: 36\nMinimum SDK: "+(int)PlayerSettings.Android.minSdkVersion+"\nBackend: IL2CPP ARM64\n");
                if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("Build failed: "+path);
                File.AppendAllText(path+".report.txt","Artifact bytes: "+new FileInfo(path).Length+"\nNote: summary size may include separate debug symbols and DoNotShip outputs.\n");
                Debug.Log("Built "+Path.GetFullPath(path)+". Signing status: "+signing+". Installation/device/store gates are separate.");
            }
            finally
            {
                ActiveBuild=false;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.level = priorLevel;
                UnityEditor.Android.UserBuildSettings.DebugSymbols.format = priorFormat;
                PlayerSettings.Android.forceInternetPermission=oldInternetPermission;
                EditorUserBuildSettings.buildAppBundle=oldBundle;EditorUserBuildSettings.development=oldDevelopment;EditorUserBuildSettings.allowDebugging=oldDebug;EditorUserBuildSettings.connectProfiler=oldProfiler;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,oldBackend);PlayerSettings.Android.targetArchitectures=oldArchitectures;PlayerSettings.Android.targetSdkVersion=oldTarget;
            }
        }

        private static bool BuildSceneHasAdProvider()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ProductionPreparation.ScenePath);
            try
            {
                return scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<EndlessBootstrap>(true))
                    .Any(bootstrap => bootstrap.HasAdProvider);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
    // Only generated Gradle output is modified. Source manifests/plugins are untouched.
    public sealed class ProductionAndroidResources:IPostGenerateGradleAndroidProject
    {
        public int callbackOrder=>100;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if(!ProductionAndroid.ActiveBuild)return;
            var root=Path.GetFullPath(Path.Combine(path,"..","launcher","src","main","res"));
            if(!Directory.Exists(root))throw new BuildFailedException("Generated launcher resource folder missing.");
            string manifestPath=Path.GetFullPath(Path.Combine(root,"..","AndroidManifest.xml"));
            SetInternetPermission(manifestPath, PlayerSettings.Android.forceInternetPermission);
            foreach(var locale in new[]{new[]{"values","Color Puzzle"},new[]{"values-ru","Цветовая головоломка"},new[]{"values-en","Color Puzzle"}})
            {
                string directory=Path.Combine(root,locale[0]);Directory.CreateDirectory(directory);string file=Path.Combine(directory,"strings.xml");var doc=new XmlDocument();
                if(File.Exists(file))doc.Load(file);else doc.LoadXml("<resources />");var node=doc.SelectSingleNode("/resources/string[@name='app_name']");
                if(node==null){node=doc.CreateElement("string");var attr=doc.CreateAttribute("name");attr.Value="app_name";node.Attributes.Append(attr);doc.DocumentElement.AppendChild(node);}node.InnerText=locale[1];doc.Save(file);
            }
            string drawable=Path.Combine(root,"drawable-nodpi");Directory.CreateDirectory(drawable);File.Copy("Assets/_RedCub/Art/Launcher/monochrome.png",Path.Combine(drawable,"redcub_monochrome.png"),true);
            string adaptive=Path.Combine(root,"mipmap-anydpi-v26");if(!Directory.Exists(adaptive))throw new BuildFailedException("Adaptive launcher resources not generated.");
            string modern=Path.Combine(root,"mipmap-anydpi-v33");Directory.CreateDirectory(modern);
            foreach(string file in Directory.GetFiles(adaptive,"*.xml"))
            {
                var doc=new XmlDocument();doc.Load(file);if(doc.DocumentElement.Name!="adaptive-icon")continue;
                var mono=doc.CreateElement("monochrome");var attr=doc.CreateAttribute("android","drawable","http://schemas.android.com/apk/res/android");attr.Value="@drawable/redcub_monochrome";mono.Attributes.Append(attr);doc.DocumentElement.AppendChild(mono);doc.Save(Path.Combine(modern,Path.GetFileName(file)));
            }
        }

        private static void SetInternetPermission(string path, bool enabled)
        {
            const string android = "http://schemas.android.com/apk/res/android";
            const string tools = "http://schemas.android.com/tools";
            const string internet = "android.permission.INTERNET";
            var document = new XmlDocument();
            document.Load(path);
            var root = document.DocumentElement;
            // Incremental Gradle output can still contain entries from earlier builds.
            var previous = root.ChildNodes.OfType<XmlElement>()
                .Where(node => node.Name == "uses-permission" && node.GetAttribute("name", android) == internet)
                .ToArray();
            foreach (var node in previous) root.RemoveChild(node);

            var permission = document.CreateElement("uses-permission");
            var name = document.CreateAttribute("android", "name", android);
            name.Value = internet;
            permission.Attributes.Append(name);
            if (!enabled)
            {
                var marker = document.CreateAttribute("tools", "node", tools);
                marker.Value = "remove";
                permission.Attributes.Append(marker);
            }
            root.AppendChild(permission);
            document.Save(path);
        }
    }
}
