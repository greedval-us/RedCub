using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using RedCub.Application;
using RedCub.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace RedCub.Editor
{
    public sealed class ProductionValidation:IPreprocessBuildWithReport
    {
        public int callbackOrder=>0;
        public void OnPreprocessBuild(BuildReport report){Validate(true);}
        [MenuItem("Tools/RedCub/Endless/Validate Current Product")]
        public static void Validate()=>Validate(false);
        public static void Validate(bool requireCapture)
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ProductionPreparation.ScenePath);bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ProductionPreparation.ScenePath,OpenSceneMode.Additive);
            try
            {
                var bootstrap=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<EndlessBootstrap>(true)).Single();
                if(bootstrap.view==null||bootstrap.view.theme==null||bootstrap.localization==null)throw new BuildFailedException("Unassigned production references.");
                var theme=bootstrap.view.theme;var loc=bootstrap.localization;
                var allowed=new HashSet<string>(EndlessText.Rows.Select(r=>r[0]));if(loc.russian.Count!=allowed.Count||loc.english.Count!=allowed.Count||loc.russian.SharedData.Entries.Count!=allowed.Count)throw new BuildFailedException("Localization includes missing or obsolete product text.");
                foreach(var row in EndlessText.Rows)
                {
                    string ru=loc.russian.GetEntry(row[0])?.Value,en=loc.english.GetEntry(row[0])?.Value;
                    if(string.IsNullOrWhiteSpace(ru)||string.IsNullOrWhiteSpace(en)||Regex.IsMatch(en,"[А-Яа-яЁё]"))throw new BuildFailedException("Invalid bilingual key: "+row[0]);
                    if(!Parameters(ru).SetEquals(Parameters(en)))throw new BuildFailedException("Placeholder mismatch: "+row[0]);
                    foreach(char c in ru+en)if(!char.IsControl(c)&&(!theme.body.HasCharacter(c,true)||!theme.display.HasCharacter(c,true)))throw new BuildFailedException("Missing glyph "+c+" in "+row[0]);
                }
                foreach(var id in FreeModes.All){var game=GameSession.Start(id,1704);GameSession.Restore(game.Snapshot());}
                foreach(var sprite in theme.sprites)if(sprite.sprite==null)throw new BuildFailedException("Missing sprite "+sprite.id);
                if(EditorBuildSettings.scenes.Count(s=>s.enabled)!=1||!EditorBuildSettings.scenes.Any(s=>s.enabled&&s.path==ProductionPreparation.ScenePath))throw new BuildFailedException("Build must contain only the current production scene.");
                if(requireCapture)
                {const string audit="Docs/Captures/Endless/CaptureAudit.txt";if(!File.Exists(audit)||File.ReadAllLines(audit).Length<32||Regex.IsMatch(File.ReadAllText(audit),"FAIL|overflow=[1-9]"))throw new BuildFailedException("Current responsive RU/EN capture audit is missing or failing.");}
                Debug.Log("Endless validation passed: four modes; bilingual keys, glyphs, art, saves and build scene.");
            }
            finally{if(opened)EditorSceneManager.CloseScene(scene,true);}
        }
        private static HashSet<string> Parameters(string s)=>new HashSet<string>(Regex.Matches(s,@"\{([A-Za-z][A-Za-z0-9_]*)").Cast<Match>().Select(m=>m.Groups[1].Value));
    }
}
