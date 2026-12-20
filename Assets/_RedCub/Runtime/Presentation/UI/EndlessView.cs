using System;
using RedCub.Application;
using RedCub.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RedCub.Presentation
{
    public sealed partial class EndlessView:MonoBehaviour
    {
        public VisualTheme theme;
        private ITextCatalog text;private IUserOptions options;private RunCoordinator runs;
        private RectTransform canvasRect,safe,content;private Canvas canvas;private SwipeInput input;private GameFeedback feedback;
        private float width,height,lastWidth,lastHeight;private Rect lastSafe;
        private BoardView board;
        private AdPlacements ads;
        private bool bannerVisible, suspended;
        private AsyncOperation unusedAssetCleanup;
        private string route="home",confirmMode,returnRoute="home",rulesOrigin="settings";
        private string hintKey="tutorial.pair", noticeKey;
        private SessionTurn lastTurn;
        private MoveHint? suggestion;
        private Direction? bufferedSwipe;
        private bool newRecord,recovery;
        public string Route=>route;public RunCoordinator Runs=>runs;public BoardView Board=>board;
        private bool AcceptsSwipes=>route=="game"&&!suspended&&confirmMode==null&&runs?.Session!=null&&!runs.Session.Finished&&board!=null;
        public bool CanMove=>AcceptsSwipes&&!board.Busy;
#if UNITY_EDITOR
        public static Rect? EditorSafeArea;
#endif
        public void Initialize(ITextCatalog catalog,IUserOptions preferences,IRunRepository repository,Func<int> seed, AdPlacements placements=null)
        {
            ads = placements ?? new AdPlacements();
            text=catalog;options=preferences;runs=new RunCoordinator(repository,preferences,seed);text.Changed+=Rebuild;
            input=GetComponent<SwipeInput>();if(input==null)input=gameObject.AddComponent<SwipeInput>();input.Initialize(()=>AcceptsSwipes,Move,Back,.032f);
            feedback=GetComponent<GameFeedback>();if(feedback==null)feedback=gameObject.AddComponent<GameFeedback>();feedback.Initialize(options);
            route="home";Rebuild();
            SyncRecords();
        }
        public void EditorPreview(ITextCatalog catalog){text=catalog;route="home";Rebuild();}
        public string T(string key,object args=null)=>text.Text(key,args);
        private string Name(string mode)=>T("mode."+FreeModes.Key(mode)+".name");
        private string Number(long value)=>value>999999999?value.ToString("0.##E+0",text.Culture):value.ToString("N0",text.Culture);
        private Rect SafeArea
        {
            get{
#if UNITY_EDITOR
                if(EditorSafeArea.HasValue)return EditorSafeArea.Value;
#endif
                return Screen.safeArea;
            }
        }
        private static void SendRecords(int screen, int mask, long[] scores, string message)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new UnityEngine.AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<UnityEngine.AndroidJavaObject>("currentActivity");
                using var bridge = new UnityEngine.AndroidJavaClass("com.asteriagroup.play.GameApplication");
                bridge.CallStatic("records", activity, screen, mask, scores, message);
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("Play Games unavailable: " + e.GetType().Name);
            }
#endif
        }

        private float nextReport;
        private string Local(string ru,string en,string es,string pt)
        {
            switch (text.Culture.TwoLetterISOLanguageName)
            {
                case "ru":return ru;
                case "es":return es;
                case "pt":return pt;
                default:return en;
            }
        }

        private void SyncRecords(int screen = 0)
        {
            if (runs == null) return;
            var modes = new[] { FreeModes.Flow, FreeModes.Cascade, FreeModes.Spectrum, FreeModes.Orders };
            var scores = new long[modes.Length];
            int mask = 0;
            bool all = true;
            for (int i = 0; i < modes.Length; i++)
            {
                var record = runs.Record(modes[i]);
                all &= record.hasResult;
                scores[i] = record.score;
                if (record.bestPairs > 0) mask |= 1;
                if (modes[i] == FreeModes.Flow && record.bestStreak >= 4) mask |= 2;
                if (modes[i] == FreeModes.Cascade && record.bestRed > 0) mask |= 4;
                if (record.score >= 10000) mask |= 16;
            }
            if (all) mask |= 8;
            SendRecords(screen, mask, scores, Local("Google Play Игры недоступны. Рекорды сохранены на устройстве.",
                "Play Games unavailable. Your records are saved on this device.",
                "Play Juegos no disponible. Récords guardados en el dispositivo.",
                "Play Games indisponível. Recordes salvos no dispositivo."));
        }

        private void Update()
        {
            if(suspended)return;
            ads?.Tick(Time.unscaledDeltaTime);
            var saveError=runs?.TakeSaveError();
            if(saveError!=null)
            {
                Debug.LogException(saveError);
                noticeKey="storage.error";
                if(route=="game" && feedbackLabel!=null)feedbackLabel.text=T(noticeKey);
            }
            if(text!=null&&(Screen.width!=lastWidth||Screen.height!=lastHeight||SafeArea!=lastSafe||ShouldShowBanner()!=bannerVisible))Rebuild();
        }
        private bool ShouldShowBanner() => route=="home" && confirmMode==null && !suspended && ads?.MenuBannerReady==true;
        private void ReleaseCanvas()
        {
            CancelSwipes();board=null;refreshModeDetail=null;
            scoreLabel=recordLabel=movesLabel=streakLabel=feedbackLabel=null;
            Array.Clear(multiplierSteps,0,multiplierSteps.Length);
            Array.Clear(previewTiles,0,previewTiles.Length);
            // The scene contains an authored preview of the canvas before the first runtime build.
            var previous=canvas!=null?canvas.transform:transform.Find("Endless Canvas");
            if(previous!=null)
            {
                previous.gameObject.SetActive(false);
                if(UnityEngine.Application.isPlaying)Destroy(previous.gameObject);
                else DestroyImmediate(previous.gameObject);
            }
            canvas=null;
            canvasRect=safe=content=null;
        }
        public void Rebuild()
        {
            if(suspended||theme==null||text==null)return;
            if ((route=="game" || route=="pause") && runs?.Session?.Finished==true) route="result";
            ReleaseCanvas();
            lastWidth=Screen.width;lastHeight=Screen.height;lastSafe=SafeArea;
            var go=new GameObject("Endless Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));go.transform.SetParent(transform,false);
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            float designWidth=Screen.width/(float)Math.Max(1,Screen.height)>.65f?540:390;
            Rect bounds = SafeArea.width > 0 && SafeArea.height > 0 ? SafeArea : new Rect(0,0,Math.Max(1,Screen.width),Math.Max(1,Screen.height));
            float scale=Mathf.Min(bounds.width/designWidth,bounds.height/620f);
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;scaler.scaleFactor=scale;
            canvasRect=(RectTransform)go.transform;
            var background=Picture("Cream waves",canvasRect,theme.Get("background"),new Rect(0,0,Screen.width/scale,Screen.height/scale));background.type=Image.Type.Simple;
            width=designWidth;height=bounds.height/scale;
            float left=bounds.center.x/scale-width/2;
            safe=RectNode("Safe area",canvasRect,new Rect(left,(Screen.height-bounds.yMax)/scale,width,height));
            bannerVisible=ShouldShowBanner();
            if (bannerVisible)
            {
                const int bannerHeight=60;
                RectNode("Menu banner placement",safe,new Rect(0,height-bannerHeight,width,bannerHeight));
                ads.SetMenuBanner(new AdPixelRect(Mathf.CeilToInt(left*scale), Mathf.CeilToInt(bounds.yMin),
                    Mathf.FloorToInt(width*scale), Mathf.FloorToInt(bannerHeight*scale)));
                height-=bannerHeight;
            }
            else ads?.SetMenuBanner(null);
            content=RectNode("Route "+route,safe,new Rect(0,0,width,height));
            if(route!="game" && route!="pause")DrawLeaves();
            switch(route)
            {
                case "home":DrawHome();break;case "modes":DrawModes();break;case "records":DrawRecords();break;
                case "game":DrawGame();break;case "pause":DrawGame();DrawPause();break;
                case "result":DrawResult();break;case "settings":DrawSettings();break;case "rules":DrawRules();break;
                default:throw new InvalidOperationException("Unsupported route: "+route);
            }
            if(confirmMode!=null)DrawConfirmation();Canvas.ForceUpdateCanvases();
        }
        public event Action CloudCheckpoint;
        public bool CanRestoreCloud => !suspended && confirmMode == null &&
            (route == "home" || route == "modes" || route == "records");
        public void RefreshCloud()
        {
            SyncRecords();
            if (CanRestoreCloud) Rebuild();
        }

        public void Navigate(string destination)
        {
            if (route == "game" || destination == "records") SyncRecords();
            if (ads?.IsBusy==true) return;
            if(destination!="home"&&destination!="modes"&&destination!="records"&&destination!="game"&&destination!="pause"&&destination!="result"&&destination!="settings"&&destination!="rules")throw new ArgumentException("Unsupported route.");
            if((destination=="game"||destination=="pause"||destination=="result")&&runs?.Session==null)return;
            if(route=="game"||route=="pause")Persist();
            if(destination=="settings")returnRoute=route=="pause"?"pause":"home";
            if(destination=="rules")rulesOrigin=route=="home"?"home":"settings";
            route=destination;confirmMode=null;Rebuild();
            if (CanRestoreCloud) CloudCheckpoint?.Invoke();
        }
        public void StartMode(string mode,bool replace=false)
        {
            if (ads?.IsBusy==true) return;
            try
            {
                if(!runs.Open(mode,replace)){confirmMode=mode;recovery=true;Rebuild();return;}
                hintKey=!options.HasSeen("mode."+mode)?"tutorial."+FreeModes.Key(mode):"tutorial.pair";options.MarkSeen("mode."+mode);
                lastTurn=null;suggestion=null;newRecord=false;
                noticeKey=runs.LastLoad==SaveLoadResult.Recovered?"storage.recovered":null;
                route="game";confirmMode=null;recovery=false;Rebuild();
            }
            catch(Exception e){Debug.LogException(e);noticeKey="storage.error";confirmMode=null;Rebuild();}
        }
        public void RequestRestart(){if(runs?.Session==null)return;if(runs.Session.Finished){StartMode(runs.Session.Mode,true);return;}confirmMode=runs.Session.Mode;recovery=false;Rebuild();}
        public void ConfirmRestart(bool accept){string mode=confirmMode;confirmMode=null;if(accept&&mode!=null)StartMode(mode,true);else Rebuild();}
        public void Move(Direction direction)
        {
            if(!AcceptsSwipes)return;
            if(board.Busy)
            {
                // Keep the first follow-up only. Older animations never accumulate a backlog.
                if(!bufferedSwipe.HasValue)bufferedSwipe=direction;
                return;
            }
            try
            {
                long best=runs.Record(runs.Session.Mode).score;
                var turn=runs.Swipe(direction);
                suggestion=null;
                if(!turn.Changed){noticeKey="hint.blocked";RefreshHud();return;}
                if (runs.Session.Finished || Time.unscaledTime >= nextReport)
                {
                    nextReport = Time.unscaledTime + 15f;
                    SyncRecords();
                }
                noticeKey=null;lastTurn=turn;newRecord=runs.Session.Score>best;
                if(!options.HasSeen("red"))
                {
                    bool red=turn.Spawn?.ResultBlock.Kind==BlockKind.Obstacle;
                    foreach(var e in turn.Movement.Events)red|=e.Kind==TurnEventKind.CreateObstacle;
                    if(red){hintKey="tutorial.red";options.MarkSeen("red");}
                }
                feedback.Play(turn);
                board.Play(turn,options.ReducedMotion,FinishTurn);
            }
            catch(Exception e){Debug.LogException(e);noticeKey="storage.error";Rebuild();}
        }
        private void FinishTurn()
        {
            if(runs.Session.Finished){route="result";Rebuild();CloudCheckpoint?.Invoke();return;}
            RefreshHud();
            var next=bufferedSwipe;
            bufferedSwipe=null;
            if(next.HasValue)Move(next.Value);
        }
        private void CancelSwipes(){bufferedSwipe=null;input?.Cancel();}
        private void Persist(){try{runs?.Save();}catch(Exception e){Debug.LogException(e);noticeKey="storage.error";}}
        public void Back()
        {if(suspended||ads?.IsBusy==true)return;if(confirmMode!=null){ConfirmRestart(false);return;}switch(route){case "game":Navigate("pause");break;case "pause":Navigate("game");break;case "rules":if(rulesOrigin=="settings"){route="settings";Rebuild();}else Navigate("home");break;case "settings":Navigate(returnRoute);break;default:Navigate("home");break;}}
        private void OnApplicationPause(bool paused)
        {
            if(suspended==paused)return;
            suspended=paused;
            if(!paused)
            {
                Rebuild();
                return;
            }

            ads?.SetMenuBanner(null);
            bannerVisible=false;
            // Keep the committed turn, but don't build a hidden pause screen.
            if(route=="game"){route="pause";confirmMode=null;}
            Persist();
            ReleaseCanvas();
            ReleaseUnusedAssets();
        }
        private void HandleLowMemory()
        {
            Persist();
            ReleaseUnusedAssets();
        }
        private void ReleaseUnusedAssets()
        {
            if(unusedAssetCleanup==null||unusedAssetCleanup.isDone)
                unusedAssetCleanup=Resources.UnloadUnusedAssets();
        }
        private void OnApplicationFocus(bool value){if(!value){CancelSwipes();Persist();}}
        private void OnApplicationQuit(){Persist();}
        private void OnEnable(){UnityEngine.Application.lowMemory+=HandleLowMemory;lastWidth=-1;}
        private void OnDisable(){CancelSwipes();UnityEngine.Application.lowMemory-=HandleLowMemory;ads?.SetMenuBanner(null);bannerVisible=false;Persist();}
        private void OnDestroy(){if(text!=null)text.Changed-=Rebuild;ads?.Dispose();}

        public static RectTransform RectNode(string name,Transform parent,Rect bounds)
        {var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var rt=(RectTransform)go.transform;rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(0,1);rt.anchoredPosition=new Vector2(bounds.x,-bounds.y);rt.sizeDelta=bounds.size;return rt;}
        public static Image Picture(string name,Transform parent,Sprite sprite,Rect bounds)
        {var rt=RectNode(name,parent,bounds);var image=rt.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=sprite!=null&&sprite.border.sqrMagnitude>0?Image.Type.Sliced:Image.Type.Simple;image.raycastTarget=false;return image;}
        public static TextMeshProUGUI Label(string name,Transform parent,string value,TMP_FontAsset font,Rect bounds,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.Left)
        {
            var rt=RectNode(name,parent,bounds);var label=rt.gameObject.AddComponent<TextMeshProUGUI>();rt.sizeDelta=bounds.size;label.font=font;label.text=value;label.fontSize=size;label.color=color;label.alignment=align;label.raycastTarget=false;label.textWrappingMode=TextWrappingModes.Normal;label.overflowMode=TextOverflowModes.Overflow;label.margin=new Vector4(3,2,3,2);label.enableAutoSizing=true;label.fontSizeMin=size*.65f;label.fontSizeMax=size;return label;
        }
        private Image Panel(Transform parent,Rect rect,string name="Panel")=>Picture(name,parent,theme.Get("panel"),rect);
        private TextMeshProUGUI Text(Transform parent,string value,Rect rect,float size=18,bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.Left)
        =>Label("Text "+value,parent,value,bold?theme.display:theme.body,rect,size,theme.Ink,align);
        private Button Button(Transform parent,string name,string caption,Rect rect,Action action,bool primary=false,string icon=null)
        {
            var image=Picture(name,parent,theme.Get(primary?"primary":"panel"),rect);image.raycastTarget=true;var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            var colors=button.colors;colors.highlightedColor=new Color(.96f,.98f,1);colors.pressedColor=new Color(.66f,.79f,.95f);colors.fadeDuration=.06f;colors.selectedColor=Color.white;button.colors=colors;button.navigation=new Navigation{mode=Navigation.Mode.None};button.onClick.AddListener(()=>{if(ads?.IsBusy==true)return;feedback?.Click();action();});
            float inset=icon==null?12:rect.height*.80f;
            if(icon!=null){float side=rect.height*(string.IsNullOrEmpty(caption)?.68f:.52f);Picture(name+" icon",image.rectTransform,theme.Get(icon),new Rect(string.IsNullOrEmpty(caption)?(rect.width-side)/2:16,(rect.height-side)/2,side,side));}
            if(!string.IsNullOrEmpty(caption)){var label=Label(name+" label",image.rectTransform,caption,theme.display,new Rect(inset,9,rect.width-inset-12,rect.height-18),primary?28:20,primary?Color.white:theme.Ink,TextAlignmentOptions.Center);label.enableAutoSizing=true;label.fontSizeMin=13;label.fontSizeMax=primary?28:20;}
            image.gameObject.AddComponent<ButtonPressFeedback>().Initialize(options?.ReducedMotion??false);
            return button;
        }
        private void Header(string title,bool back=true)
        {if(back)Button(content,"Back","",new Rect(12,14,56,56),Back,icon:"back");Title(content,title,new Rect(back?74:14,12,width-(back?148:28),62),36,false);}
        private void Title(Transform parent,string value,Rect rect,float size,bool gold)
        {
            var shadow=Label("Title shadow",parent,value,theme.display,new Rect(rect.x+1,rect.y+4,rect.width,rect.height),size,new Color32(176,145,101,150),TextAlignmentOptions.Center);shadow.outlineWidth=.24f;shadow.outlineColor=new Color32(187,159,112,150);
            var halo=Label("Title cream rim",parent,value,theme.display,rect,size,new Color32(255,249,228,255),TextAlignmentOptions.Center);halo.outlineWidth=.24f;halo.outlineColor=new Color32(255,252,236,255);
            var face=Label("Title",parent,value,theme.display,rect,size,Color.white,TextAlignmentOptions.Center);face.enableVertexGradient=true;face.colorGradient=gold?new VertexGradient(new Color(1,.93f,.12f),new Color(1,.93f,.12f),new Color(1,.55f,0),new Color(1,.55f,0)):new VertexGradient(new Color(.1f,.85f,1),new Color(.1f,.85f,1),new Color(0,.32f,.94f),new Color(0,.32f,.94f));face.outlineWidth=.09f;face.outlineColor=gold?new Color32(178,82,0,255):new Color32(0,53,137,255);
        }
        private void DrawLeaves()
        {
            float leafSize=50;
            float scale=canvasRect.GetComponent<CanvasScaler>().scaleFactor,w=Screen.width/scale,h=Screen.height/scale;
            var left=Picture("Left decorative leaves",canvasRect,theme.Get("leaf"),new Rect(-8,h-leafSize,leafSize,leafSize));left.transform.SetSiblingIndex(1);
            var right=Picture("Right decorative leaves",canvasRect,theme.Get("leaf"),new Rect(w+8,h-leafSize,leafSize,leafSize));right.rectTransform.localScale=new Vector3(-1,1,1);right.transform.SetSiblingIndex(1);
        }
        private RectTransform Scroll(float top,float bottom,float contentHeight)
        {
            var viewport=RectNode("Scroll viewport",content,new Rect(8,top,width-16,height-top-bottom));viewport.gameObject.AddComponent<RectMask2D>();var blocker=viewport.gameObject.AddComponent<Image>();blocker.color=Color.clear;blocker.raycastTarget=true;
            var inner=RectNode("Scroll content",viewport,new Rect(0,0,width-16,contentHeight));var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=inner;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=32;return inner;
        }
        private sealed class TileIcon
        {
            public Image face, cue;
            public TextMeshProUGUI number;
            public int token=-1;
        }

        private TileIcon Token(Transform parent,int token,Rect rect,float rotation=0)
        {
            var face=Picture("Tile decoration",parent,null,rect);
            face.rectTransform.localRotation=Quaternion.Euler(0,0,rotation);
            var icon=new TileIcon {
                face=face,
                number=Label("Dynamic number",face.rectTransform,"",theme.display,
                    new Rect(rect.width*.1f,rect.height*.08f,rect.width*.8f,rect.height*.8f),
                    rect.height*.54f,Color.white,TextAlignmentOptions.Center),
                cue=Picture("Color cue",face.rectTransform,null,new Rect(rect.width*.68f,rect.height*.15f,rect.width*.18f,rect.height*.18f))
            };
            SetToken(icon,token);
            return icon;
        }

        private void SetToken(TileIcon icon,int token)
        {
            if(icon.token==token)return;
            icon.token=token;
            bool red=token==6;
            icon.number.gameObject.SetActive(!red);
            icon.cue.gameObject.SetActive(!red);
            icon.face.sprite=red?theme.Get("red"):theme.Tile(token/2);
            if(red)return;
            int color=token/2;
            icon.number.text=(token%2+1).ToString();
            icon.number.color=theme.NumberInk(color);
            icon.cue.sprite=theme.Get("cue-"+color);
            icon.cue.color=theme.CueInk(color);
        }
        private void ModeArt(Transform parent,string mode,Rect bounds)
        {
            float inset=bounds.width*.12f;var root=RectNode("Mode artwork "+mode,parent,new Rect(bounds.x+inset,bounds.y+inset,bounds.width-2*inset,bounds.height-2*inset));float s=bounds.width-2*inset;
            if(mode==FreeModes.Flow){Token(root,0,new Rect(0,s*.10f,s*.58f,s*.58f),15);Token(root,3,new Rect(s*.40f,s*.30f,s*.58f,s*.58f),-12);}
            else if(mode==FreeModes.Cascade){var a=Picture("Red cracked",root,theme.Get("red-crack"),new Rect(0,s*.09f,s*.63f,s*.63f));a.rectTransform.localRotation=Quaternion.Euler(0,0,13);var b=Picture("Red cracked",root,theme.Get("red-crack"),new Rect(s*.40f,s*.35f,s*.58f,s*.58f));b.rectTransform.localRotation=Quaternion.Euler(0,0,-12);}
            else if(mode==FreeModes.Spectrum)
            {for(int i=0;i<3;i++){var stripe=Picture("Color stripe",root,theme.Get("white"),new Rect(i*s*.31f,0,s*.30f,s*.91f));stripe.color=i==0?new Color(0,.7f,1,.18f):i==1?new Color(1,.8f,0,.25f):new Color(.7f,.3f,1,.2f);Picture("Color tile",root,theme.Tile(i),new Rect(i*s*.31f,s*.27f,s*.38f,s*.38f));}}
            else{for(int i=0;i<2;i++){var card=Panel(root,new Rect(i*s*.43f,s*.18f,s*.55f,s*.70f));card.rectTransform.localRotation=Quaternion.Euler(0,0,i==0?8:-8);var clip=Picture("Clipboard clip",card.rectTransform,theme.Get("white"),new Rect(s*.17f,-s*.07f,s*.19f,s*.16f));clip.color=new Color32(163,98,35,255);Token(card.rectTransform,i==0?0:3,new Rect(s*.04f,s*.15f,s*.47f,s*.47f));}}
        }
    }
}
