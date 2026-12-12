#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RedCub.Application;
using RedCub.Domain;
using RedCub.Infrastructure;
using RedCub.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RedCub.Tests
{
    public class EndlessScreensTests
    {
        sealed class Options:IUserOptions
        {public bool Sound{get;set;}public bool ReducedMotion{get;set;}=true;public string LastMode{get;set;}=FreeModes.Flow;public event Action Changed{add{}remove{}}public bool HasSeen(string key)=>false;public void MarkSeen(string key){}}
        GameObject root;EndlessView view;Options options;SessionFileStore repo;ITextCatalog catalog;string directory,key;bool background;
        [UnitySetUp]public IEnumerator Setup()
        {
            background=UnityEngine.Application.runInBackground;UnityEngine.Application.runInBackground=true;
            directory=Path.Combine(Path.GetTempPath(),"redcub-ui-"+Guid.NewGuid().ToString("N"));key="redcub.qa."+Guid.NewGuid().ToString("N");
            root=new GameObject("Isolated current-product test");view=root.AddComponent<EndlessView>();view.theme=AssetDatabase.LoadAssetAtPath<VisualTheme>("Assets/_RedCub/Configs/EndlessTheme.asset");
            catalog=AssetDatabase.LoadAssetAtPath<LocalizationResources>("Assets/_RedCub/Localization/LocalizationResources.asset").CreateCatalog(key);options=new Options();repo=new SessionFileStore(directory);view.Initialize(catalog,options,repo,()=>1729);yield return null;
        }
        [UnityTearDown]public IEnumerator Cleanup()
        {UnityEngine.Object.Destroy(root);yield return null;PlayerPrefs.DeleteKey(key);Directory.Delete(directory,true);EndlessView.EditorSafeArea=null;UnityEngine.Application.runInBackground=background;}
        [UnityTest]public IEnumerator HomeHasSinglePrimaryAndNoRemovedRoutes(){Assert.AreEqual(1,root.GetComponentsInChildren<Button>().Count(b=>b.name=="Primary"));Assert.Throws<ArgumentException>(()=>view.Navigate("challenges"));Assert.Throws<ArgumentException>(()=>view.Runs.Open("classic"));yield return null;}
        [UnityTest]public IEnumerator BrowsingDoesNotSelectMode(){view.Navigate("modes");view.Navigate("records");Assert.AreEqual(FreeModes.Flow,options.LastMode);Assert.IsNull(view.Runs.Session);yield return null;}
        [UnityTest]public IEnumerator ModesOpenIndependentResumableRuns(){var ids=new Dictionary<string,string>();foreach(var mode in FreeModes.All){view.StartMode(mode);ids[mode]=view.Runs.Session.RunId;view.Navigate("home");}foreach(var mode in FreeModes.All){view.StartMode(mode);Assert.AreEqual(ids[mode],view.Runs.Session.RunId);}yield return null;}
        [UnityTest]public IEnumerator RestartCancelPreservesRunAndConfirmChangesSeed(){view.StartMode(FreeModes.Flow);var id=view.Runs.Session.RunId;int seed=view.Runs.Session.Snapshot().seed;view.RequestRestart();view.ConfirmRestart(false);Assert.AreEqual(id,view.Runs.Session.RunId);view.RequestRestart();view.ConfirmRestart(true);Assert.AreNotEqual(id,view.Runs.Session.RunId);Assert.AreNotEqual(seed,view.Runs.Session.Snapshot().seed);yield return null;}
        [UnityTest]public IEnumerator PausePreventsMoveAndResumes(){view.StartMode(FreeModes.Flow);view.Navigate("pause");long moves=view.Runs.Session.Moves;view.Move(Direction.Left);Assert.AreEqual(moves,view.Runs.Session.Moves);view.Back();Assert.IsTrue(view.CanMove);yield return null;}
        [UnityTest]public IEnumerator BackgroundDuringMoveReleasesCanvasAndRestoresSavedTurn()
        {
            options.ReducedMotion=false;
            view.StartMode(FreeModes.Cascade);
            Direction Valid()=>Enum.GetValues(typeof(Direction)).Cast<Direction>().First(d=>view.Runs.Session.Predict(d).Changed);
            view.Move(Valid());
            view.Move(Valid());
            string committed=JsonUtility.ToJson(view.Runs.Session.Snapshot());
            view.SendMessage("OnApplicationPause",true);
            view.SendMessage("HandleLowMemory");
            view.Back();
            view.Rebuild();
            yield return null;
            Assert.AreEqual("pause",view.Route);
            Assert.IsFalse(view.CanMove);
            Assert.IsNull(view.Board);
            Assert.AreEqual(0,root.GetComponentsInChildren<Canvas>(true).Length);
            Assert.AreEqual(SaveLoadResult.Loaded,repo.Load(FreeModes.Cascade,out var saved));
            Assert.AreEqual(committed,JsonUtility.ToJson(saved));

            view.SendMessage("OnApplicationPause",false);
            yield return null;
            Assert.AreEqual("pause",view.Route);
            Assert.AreEqual(1,root.GetComponentsInChildren<Canvas>().Length);
            view.Back();
            Assert.IsTrue(view.CanMove);
            Assert.AreEqual(committed,JsonUtility.ToJson(view.Runs.Session.Snapshot()));
            view.Move(Valid());
            Assert.AreEqual(2,view.Runs.Session.Moves);
        }
        [UnityTest]public IEnumerator LowMemoryPreservesVisibleBoardAndTheme()
        {
            view.StartMode(FreeModes.Flow);
            var board=view.Board;
            view.SendMessage("HandleLowMemory");
            view.SendMessage("HandleLowMemory");
            yield return Resources.UnloadUnusedAssets();
            Assert.AreSame(board,view.Board);
            Assert.IsTrue(view.CanMove);
            Assert.IsTrue(view.theme.Get("background")!=null);
            Assert.IsTrue(view.theme.body!=null);
        }
        [UnityTest]public IEnumerator OneFollowUpSwipeRunsAndPauseDiscardsPendingInput()
        {
            options.ReducedMotion=false;
            view.StartMode(FreeModes.Flow);
            var directions=Enum.GetValues(typeof(Direction)).Cast<Direction>();
            Direction Valid()=>directions.First(d=>view.Runs.Session.Predict(d).Changed);
            view.Move(Valid());
            var second=Valid();
            view.Move(second);
            view.Move(second);
            Assert.AreEqual(1,view.Runs.Session.Moves);
            yield return new WaitForSecondsRealtime(.8f);
            Assert.AreEqual(2,view.Runs.Session.Moves);
            Assert.IsTrue(view.CanMove);
            view.Move(Valid());
            view.Move(Valid());
            view.Navigate("pause");
            view.Back();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(3,view.Runs.Session.Moves);
        }
        [UnityTest]public IEnumerator HintShowsScoringSwipeAndKeepsBoardAndCanvas()
        {
            catalog.Select(LanguageChoice.English);
            view.StartMode(FreeModes.Flow);
            var before=JsonUtility.ToJson(view.Runs.Session.Snapshot());
            var board=view.Board;
            var canvas=root.GetComponentInChildren<Canvas>();
            Assert.IsTrue(view.Runs.Session.TrySuggestMove(out var suggestion));
            Assert.Greater(suggestion.ScoreDelta,0);
            root.GetComponentsInChildren<Button>().Single(b=>b.name=="Hint").onClick.Invoke();
            Assert.AreEqual(before,JsonUtility.ToJson(view.Runs.Session.Snapshot()));
            string hint="Swipe "+suggestion.Direction.ToString().ToLowerInvariant()+" for +";
            Assert.IsTrue(root.GetComponentsInChildren<TextMeshProUGUI>().Any(t=>t.text.StartsWith(hint)));
            view.Move(suggestion.Direction);
            Assert.AreEqual(suggestion.ScoreDelta,view.Runs.Session.Score);
            Assert.AreSame(board,view.Board);
            Assert.AreSame(canvas,root.GetComponentInChildren<Canvas>());
            Assert.IsFalse(root.GetComponentsInChildren<TextMeshProUGUI>().Any(t=>t.text.StartsWith(hint)));
            yield return null;
        }
        [UnityTest]public IEnumerator NormalMotionCompletesAndUnlocksInput(){options.ReducedMotion=false;view.StartMode(FreeModes.Cascade);var d=Enum.GetValues(typeof(Direction)).Cast<Direction>().First(x=>view.Runs.Session.Predict(x).Changed);view.Move(d);Assert.IsFalse(view.CanMove);yield return new WaitForSecondsRealtime(.7f);Assert.IsTrue(view.CanMove||view.Route=="result");}
        [UnityTest]public IEnumerator LanguageSwitchPreservesLiveRun(){view.StartMode(FreeModes.Orders);string id=view.Runs.Session.RunId;catalog.Select(LanguageChoice.English);yield return null;Assert.AreEqual(id,view.Runs.Session.RunId);Assert.IsTrue(root.GetComponentsInChildren<TextMeshProUGUI>().Any(t=>t.text=="Orders"));catalog.Select(LanguageChoice.Russian);yield return null;Assert.IsTrue(root.GetComponentsInChildren<TextMeshProUGUI>().Any(t=>t.text=="Заказы"));}
        [UnityTest]public IEnumerator ReducedMotionCommitsImmediately(){view.StartMode(FreeModes.Flow);view.Move(Enum.GetValues(typeof(Direction)).Cast<Direction>().First(x=>view.Runs.Session.Predict(x).Changed));Assert.AreEqual(1,view.Runs.Session.Moves);Assert.IsTrue(view.CanMove);yield return null;}
        [UnityTest]public IEnumerator ResumeDuringAnimationRestoresCommittedState()
        {options.ReducedMotion=false;view.StartMode(FreeModes.Cascade);view.Move(Enum.GetValues(typeof(Direction)).Cast<Direction>().First(x=>view.Runs.Session.Predict(x).Changed));string committed=JsonUtility.ToJson(view.Runs.Session.Snapshot());view.Navigate("home");yield return null;view.StartMode(FreeModes.Cascade);Assert.AreEqual(committed,JsonUtility.ToJson(view.Runs.Session.Snapshot()));Assert.IsTrue(view.CanMove);}
        [UnityTest]public IEnumerator RedPreviewAndSpectrumRailRemainReadableAfterMove()
        {
            view.StartMode(FreeModes.Cascade);var s=view.Runs.Session.Snapshot();s.queue[0]=6;s.queue[1]=6;
            typeof(RunCoordinator).GetField("<Session>k__BackingField",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(view.Runs,GameSession.Restore(s));view.Navigate("game");yield return null;
            var reds=root.GetComponentsInChildren<Image>().Where(i=>i.name=="Tile decoration"&&i.sprite==view.theme.Get("red")).ToArray();
            Assert.AreEqual(2,reds.Length);foreach(var red in reds)Assert.AreEqual(0,red.GetComponentsInChildren<TextMeshProUGUI>().Length);
            view.StartMode(FreeModes.Spectrum);options.ReducedMotion=false;view.Move(Enum.GetValues(typeof(Direction)).Cast<Direction>().First(x=>view.Runs.Session.Predict(x).Changed));yield return new WaitForSecondsRealtime(.7f);
            var rail=root.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Spectrum boundary");Assert.AreEqual(rail.parent.childCount-1,rail.GetSiblingIndex());Assert.GreaterOrEqual(rail.rect.width,10);
            Assert.AreEqual(view.theme.Get("spectrum-ribbon"),rail.GetComponentInChildren<Image>().sprite);Assert.AreEqual(view.Board.GetComponent<RectTransform>().rect.width/5*view.Runs.Session.SpectrumBoundary-6,rail.anchoredPosition.x,.1f);
            yield return new WaitForEndOfFrame();Directory.CreateDirectory("Docs/Captures/Endless");Capture("Docs/Captures/Endless","Adaptive-red-preview-spectrum");
        }
        [UnityTest]public IEnumerator ButtonsAcknowledgePressAndCancelWithoutNavigating()
        {
            options.ReducedMotion=false;view.Navigate("home");yield return null;
            var b=root.GetComponentsInChildren<Button>().Single(x=>x.name=="Modes");var rect=(RectTransform)b.transform;
            Vector3 center=rect.position;var events=UnityEngine.EventSystems.EventSystem.current;if(events==null)events=new GameObject("QA EventSystem").AddComponent<UnityEngine.EventSystems.EventSystem>();
            var e=new UnityEngine.EventSystems.PointerEventData(events){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
            UnityEngine.EventSystems.ExecuteEvents.Execute(b.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);yield return new WaitForSecondsRealtime(.09f);
            Assert.Less(rect.localScale.x,.99f);Assert.Less((center-rect.position).magnitude,.01f);Assert.AreEqual("home",view.Route);
            yield return new WaitForEndOfFrame();Capture("Docs/Captures/Endless","Button-pressed");
            UnityEngine.EventSystems.ExecuteEvents.Execute(b.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);yield return new WaitForSecondsRealtime(.09f);Assert.AreEqual(1,rect.localScale.x,.001f);Assert.AreEqual("home",view.Route);
            b.onClick.Invoke();Assert.AreEqual("modes",view.Route);yield return null;Assert.IsTrue(root.GetComponentsInChildren<Button>().All(x=>x.GetComponent<ButtonPressFeedback>()!=null));
            options.ReducedMotion=true;view.Navigate("home");yield return null;b=root.GetComponentsInChildren<Button>().Single(x=>x.name=="Modes");
            UnityEngine.EventSystems.ExecuteEvents.Execute(b.gameObject,e,UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);yield return new WaitForSecondsRealtime(.09f);Assert.AreEqual(Vector3.one,b.transform.localScale);
            if(events.name=="QA EventSystem")UnityEngine.Object.Destroy(events.gameObject);
        }
        [UnityTest]public IEnumerator EventCapturesAndRealButtons()
        {
            var windowType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");var window=EditorWindow.GetWindow(windowType);window.Focus();windowType.GetMethod("SetCustomResolution",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic).Invoke(window,new object[]{new Vector2(390,844),"Endless event QA"});yield return null;
            catalog.Select(LanguageChoice.Russian);view.Navigate("home");root.GetComponentsInChildren<Button>().Single(b=>b.name=="Primary").onClick.Invoke();Assert.AreEqual("game",view.Route);
            root.GetComponentsInChildren<Button>().Single(b=>b.name=="Pause").onClick.Invoke();Assert.AreEqual("pause",view.Route);root.GetComponentsInChildren<Button>().Single(b=>b.name=="Home").onClick.Invoke();Assert.AreEqual("home",view.Route);
            string folder="Docs/Captures/Endless/Events";Directory.CreateDirectory(folder);var report=new List<string>();
            foreach(string id in new[]{"merge","combo-record","red-move","red-damage","red-destroy","cascade-waves","spectrum-right-forward","spectrum-right-reverse","spectrum-left-forward","spectrum-left-reverse","spectrum-denied","order-one","order-two"})
            {
                string mode=id.StartsWith("spectrum")?FreeModes.Spectrum:id.StartsWith("order")?FreeModes.Orders:id=="cascade-waves"||id=="red-damage"||id=="red-destroy"?FreeModes.Cascade:FreeModes.Flow;
                var s=GameSession.Start(mode,982).Snapshot();s.tiles.Clear();s.spectrumBoundary=2;s.nextId=100;s.reverse=id.EndsWith("reverse");
                Action<int,int,int,int,int> tile=(n,x,y,c,v)=>s.tiles.Add(new TileSnapshot{id=n,x=x,y=y,color=c,number=v});
                Action<int,int,int,int> red=(n,x,y,d)=>s.tiles.Add(new TileSnapshot{id=n,x=x,y=y,red=true,damage=d});
                Direction direction=Direction.Left;
                if(id=="red-move")red(1,4,0,0);
                else if(id=="spectrum-denied"){red(9,0,0,0);tile(1,1,0,0,1);tile(2,2,0,0,2);}
                else if(id.StartsWith("spectrum"))
                {bool right=id.Contains("right");direction=right?Direction.Right:Direction.Left;tile(1,right?4:0,0,s.reverse?2:1,1);tile(2,right?1:3,0,0,2);}
                else
                {
                    tile(1,0,0,0,1);tile(2,1,0,0,id=="merge"?1:2);
                    if(id=="combo-record"||id=="order-two"){tile(3,0,2,1,1);tile(4,1,2,1,2);}
                    if(id.StartsWith("red-")||id=="cascade-waves")red(3,4,1,id=="red-damage"?0:1);
                    if(id=="cascade-waves")red(4,4,2,1);
                    if(mode==FreeModes.Orders){s.orders[0].progress=1;if(id=="order-two")s.orders[1].progress=1;}
                }
                typeof(RunCoordinator).GetField("<Session>k__BackingField",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(view.Runs,GameSession.Restore(s));options.ReducedMotion=false;view.Navigate("game");yield return null;
                string before=JsonUtility.ToJson(view.Runs.Session.Snapshot());long oldScore=view.Runs.Session.Score;
                yield return new WaitForEndOfFrame();Capture(folder,id+"-before");view.Move(direction);yield return new WaitForSecondsRealtime(.06f);yield return new WaitForEndOfFrame();Capture(folder,id+"-moving");yield return new WaitForSecondsRealtime(.55f);yield return new WaitForEndOfFrame();Capture(folder,id+"-after");
                Assert.AreEqual("game",view.Route);Assert.IsTrue(view.CanMove);
                if(id=="spectrum-denied")Assert.AreEqual(before,JsonUtility.ToJson(view.Runs.Session.Snapshot()));
                if(id=="order-two")Assert.AreEqual(2,view.Runs.Session.Snapshot().totalOrders);
                if(id=="order-one")Assert.AreEqual(1,view.Runs.Session.Snapshot().totalOrders);
                if(id=="combo-record")Assert.Greater(view.Runs.Session.Score,oldScore);
                report.Add(id+" route="+view.Route+" score="+view.Runs.Session.Score+" moves="+view.Runs.Session.Moves+" PASS");
            }
            File.WriteAllLines(Path.Combine(folder,"EventAudit.txt"),report);
        }
        static void Capture(string folder,string name){var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());UnityEngine.Object.Destroy(texture);}
        [UnityTest]public IEnumerator ResponsiveCaptureMatrix()
        {
            string folder="Docs/Captures/Endless";Directory.CreateDirectory(folder);var audit=new List<string>();var failures=new List<string>();
            var gameType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");var window=EditorWindow.GetWindow(gameType);window.Focus();
            var method=gameType.GetMethod("SetCustomResolution",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
            foreach(var resolution in new[]{new Vector2(360,640),new Vector2(390,844),new Vector2(412,915),new Vector2(768,1024)})
            {
                method.Invoke(window,new object[]{resolution,"Endless responsive QA"});yield return null;yield return null;
                EndlessView.EditorSafeArea=resolution.x==390?new Rect(0,24,390,780):new Rect(0,0,resolution.x,resolution.y);
                foreach(var language in new[]{LanguageChoice.Russian,LanguageChoice.English})
                {
                    catalog.Select(language);
                    foreach(string screen in new[]{"home","modes","records",FreeModes.Flow,FreeModes.Cascade,FreeModes.Spectrum,FreeModes.Orders,"pause","settings","rules","result"})
                    {
                        if(screen.StartsWith("free."))view.StartMode(screen);
                        else if(screen=="result")
                        {
                            var s=GameSession.Start(FreeModes.Flow,7).Snapshot();s.tiles.Clear();for(int y=0;y<5;y++)for(int x=0;x<5;x++)s.tiles.Add(new TileSnapshot{id=y*5+x+1,x=x,y=y,red=true,damage=(x+y)%2});s.finished=true;
                            // Open a real terminal fixture through the coordinator's supported session restoration boundary.
                            var field=typeof(RunCoordinator).GetField("<Session>k__BackingField",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);field.SetValue(view.Runs,GameSession.Restore(s));view.Navigate("result");
                        }
                        else view.Navigate(screen);
                        yield return null;Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
                        var overflow=new List<string>();foreach(var label in root.GetComponentsInChildren<TextMeshProUGUI>())
                        {label.ForceMeshUpdate();if(label.isTextOverflowing)overflow.Add(label.name+"="+label.text.Replace("\n"," "));}
                        string id=language+"-"+(int)resolution.x+"x"+(int)resolution.y+"-"+screen;
                        var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,id+".png"),texture.EncodeToPNG());UnityEngine.Object.Destroy(texture);
                        audit.Add(id+" overflow="+overflow.Count+" "+string.Join(" | ",overflow));if(overflow.Count>0)failures.Add(audit[audit.Count-1]);
                    }
                }
            }
            File.WriteAllLines(Path.Combine(folder,"CaptureAudit.txt"),audit);Assert.IsEmpty(failures,string.Join("\n",failures));
        }
    }
}
#endif
