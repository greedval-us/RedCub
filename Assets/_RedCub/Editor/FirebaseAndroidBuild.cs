#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace RedCub.Editor
{
    public sealed class FirebaseAndroidBuild : AndroidProjectFilesModifier
    {
        public override AndroidProjectFilesModifierContext Setup()
        {
            string config = Path.Combine(UnityEngine.Application.dataPath, "google-services.json");
            if (!File.Exists(config))
                throw new BuildFailedException("Add the Firebase Android configuration for com.asteriagroup.colorpuzzle to Assets/google-services.json.");

            // Declare the input so incremental builds also pick up a changed Firebase project.
            // The Google Services Gradle plugin selects and validates the launcher package's client.
            var context = new AndroidProjectFilesModifierContext();
            context.AddFileToCopy(config, "launcher/google-services.json");
            var sources = Path.Combine(UnityEngine.Application.dataPath, "_RedCub/Editor");
            context.AddFileToCopy(Path.Combine(sources, "GameApplication.java.txt"),
                "launcher/src/main/java/com/asteriagroup/play/GameApplication.java");
            context.AddFileToCopy(Path.Combine(sources, "PlayGames.xml"),
                "launcher/src/main/res/values/asteria_games.xml");
            return context;
        }

        public override void OnModifyAndroidProjectFiles(AndroidProjectFiles projectFiles) {}
    }
}
#endif
