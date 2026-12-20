using System;
using RedCub.Application;
using RedCub.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RedCub.Presentation
{
    public sealed partial class EndlessView
    {
        private void DrawHome()
        {
            string mode=options?.LastMode??FreeModes.Flow;
            bool saved=runs!=null&&runs.HasSaved(mode);
            float margin=Mathf.Max(18,(width-420)/2);
            float inner=width-2*margin;
            Button(content,"How to play","",new Rect(margin,8,54,54),()=>Navigate("rules"),icon:"book");
            Button(content,"Settings","",new Rect(width-margin-54,8,54,54),()=>Navigate("settings"),icon:"gear");

            float top=Mathf.Clamp(height*.085f,48,88);
            Title(content,T("title.first"),new Rect(margin,top,inner,52),44,false);
            Title(content,T("title.second"),new Rect(margin,top+43,inner,58),39,true);

            float actionsTop=Mathf.Min(height-212, height*.60f);
            float exampleTop=(top+105+actionsTop-145)/2;
            var example=Panel(content,new Rect(margin,exampleTop,inner,140),"Pair example");
            var equation=RectNode("Scoring example",example.rectTransform,new Rect((inner-240)/2,18,240,64));
            Token(equation,0,new Rect(0,3,58,58),5);
            Text(equation,"+",new Rect(57,8,26,44),24,true,TextAlignmentOptions.Center);
            Token(equation,1,new Rect(83,0,58,58),-4);
            Text(equation,"→",new Rect(142,8,36,44),25,true,TextAlignmentOptions.Center);
            Picture("Score star",equation,theme.Get("star"),new Rect(182,7,28,28));
            Text(equation,"+100",new Rect(164,32,75,30),22,true,TextAlignmentOptions.Center);
            Text(example.rectTransform,T("home.pair"),new Rect(18,84,inner-36,38),20,true,TextAlignmentOptions.Center);

            Text(content,T("ui.mode_record",new{mode=Name(mode),score=Number(runs?.Record(mode).score??0)}),
                new Rect(margin,actionsTop,inner,29),17,true,TextAlignmentOptions.Center);
            Button(content,"Primary",T(saved?"action.continue":"action.play"),new Rect(margin,actionsTop+32,inner,70),()=>StartMode(mode),true,"play");
            float half=(inner-10)/2;
            Button(content,"Modes",T("action.modes"),new Rect(margin,actionsTop+114,half,60),()=>Navigate("modes"));
            Button(content,"Records",T("action.records"),new Rect(margin+half+10,actionsTop+114,half,60),()=>Navigate("records"),icon:"trophy");
            if(noticeKey=="storage.error")Text(content,T(noticeKey),new Rect(margin,height-37,inner,32),13,false,TextAlignmentOptions.Center);
        }
        private void DrawModes()
        {
            Header(T("action.modes"));Text(content,T("modes.subtitle"),new Rect(25,80,width-50,38),16,false,TextAlignmentOptions.Center);
            float cardHeight=148;var scroll=Scroll(126,18,4*(cardHeight+12)+8);float w=width-28;
            for(int i=0;i<4;i++)
            {
                string mode=FreeModes.All[i];var panel=Panel(scroll,new Rect(6,4+i*(cardHeight+12),w,cardHeight),"Mode "+mode);var button=panel.gameObject.AddComponent<Button>();panel.raycastTarget=true;button.targetGraphic=panel;button.navigation=new Navigation{mode=Navigation.Mode.None};button.onClick.AddListener(()=>{feedback?.Click();StartMode(mode);});panel.gameObject.AddComponent<ButtonPressFeedback>().Initialize(options?.ReducedMotion??false);var colors=button.colors;colors.pressedColor=new Color(.66f,.79f,.95f);colors.fadeDuration=.06f;button.colors=colors;
                float art=width<410?90:96;ModeArt(panel.rectTransform,mode,new Rect(10,16,art,art));float tx=art+18,tw=w-tx-58;
                Text(panel.rectTransform,Name(mode),new Rect(tx,14,tw,34),25,true);
                Text(panel.rectTransform,T("mode."+FreeModes.Key(mode)+".description"),new Rect(tx,49,tw,53),16);
                var record=runs?.Record(mode);Text(panel.rectTransform,T("ui.best")+" "+Number(record?.score??0),new Rect(tx,104,tw,24),14,true);
                Picture("Open mode",panel.rectTransform,theme.Get("primary"),new Rect(w-52,54,36,40));Picture("Open icon",panel.rectTransform,theme.Get("play"),new Rect(w-47,60,26,28));
                Text(panel.rectTransform,T(runs!=null&&runs.HasSaved(mode)?"action.continue":"action.play"),new Rect(12,117,art+10,20),12,false,TextAlignmentOptions.Center);
            }
        }
        private void DrawRecords()
        {
            Header(T("action.records"));
#if UNITY_ANDROID
            float half = (width - 40) / 2;
            Button(content,"PlayAchievements",Local("Достижения","Achievements","Logros","Conquistas"),
                new Rect(14,78,half,52),()=>SyncRecords(1));
            Button(content,"PlayLeaderboards",Local("Лидеры","Leaderboards","Clasificación","Ranking"),
                new Rect(26+half,78,half,52),()=>SyncRecords(2));
            const int top = 142;
#else
            Text(content,T("records.subtitle"),new Rect(22,78,width-44,36),16,false,TextAlignmentOptions.Center);
            const int top = 122;
#endif
            float row=164;var scroll=Scroll(top,18,4*(row+12)+8);float w=width-28;
            for(int i=0;i<4;i++)
            {
                string mode=FreeModes.All[i];var r=runs.Record(mode);var panel=Panel(scroll,new Rect(6,4+i*(row+12),w,row));ModeArt(panel.rectTransform,mode,new Rect(12,26,86,86));
                Text(panel.rectTransform,Name(mode),new Rect(110,13,w-124,32),25,true);
                if(!r.hasResult)Text(panel.rectTransform,T("ui.no_result"),new Rect(110,57,w-124,66),17);
                else
                {
                    Text(panel.rectTransform,Number(r.score),new Rect(110,48,w-124,42),30,true);
                    Text(panel.rectTransform,T("ui.best_move",new{count=r.bestPairs}),new Rect(110,96,w-124,25),15);
                    Text(panel.rectTransform,T("ui.best_streak",new{count=Number(r.bestStreak)}),new Rect(110,125,w-124,25),15);
                }
            }
        }
        private void DrawPause()
        {
            var shade=Picture("Pause backdrop",content,theme.Get("white"),new Rect(0,0,width,height));shade.color=new Color(1,.97f,.88f,.86f);shade.raycastTarget=true;
            var panel=Panel(content,new Rect(23,(height-390)/2,width-46,390));Title(panel.rectTransform,T("action.pause"),new Rect(10,17,width-66,60),36,false);
            Button(panel.rectTransform,"Resume",T("action.continue"),new Rect(20,93,width-86,68),()=>Navigate("game"),true,"play");
            Button(panel.rectTransform,"Restart",T("action.restart"),new Rect(20,176,width-86,62),RequestRestart);
            Button(panel.rectTransform,"Settings",T("action.settings"),new Rect(20,250,width-86,53),()=>Navigate("settings"));
            Button(panel.rectTransform,"Home",T("action.home"),new Rect(20,309,width-86,53),()=>Navigate("home"));
        }
        private void DrawConfirmation()
        {
            var shade=Picture("Confirmation backdrop",content,theme.Get("white"),new Rect(0,0,width,height));shade.color=new Color(1,.97f,.88f,.95f);shade.raycastTarget=true;
            var panel=Panel(content,new Rect(20,(height-286)/2,width-40,286));Text(panel.rectTransform,T(recovery?"storage.incompatible":"confirm.restart"),new Rect(22,23,width-84,115),21,true,TextAlignmentOptions.Center);
            Button(panel.rectTransform,"Confirm restart",T("action.play"),new Rect(20,151,width-80,59),()=>ConfirmRestart(true),true);
            Button(panel.rectTransform,"Cancel restart",T("action.cancel"),new Rect(20,217,width-80,52),()=>ConfirmRestart(false));
        }
        private void DrawResult()
        {
            var s=runs.Session.Snapshot();Header(T("result.no_moves"),false);Text(content,Name(s.mode),new Rect(20,80,width-40,35),24,true,TextAlignmentOptions.Center);
            float panelTop=Mathf.Max(130,height*.20f),mini=Mathf.Min(180,width*.46f);
            var panel=Panel(content,new Rect(12,panelTop,width-24,mini+28));var area=RectNode("Final board",panel.rectTransform,new Rect(12,14,mini,mini));area.gameObject.AddComponent<BoardView>().Initialize(theme,mini,runs.Session.Board,s.mode==FreeModes.Spectrum,s.spectrumBoundary);
            float x=mini+26,w=width-x-40;Text(panel.rectTransform,T("ui.score"),new Rect(x,22,w,25),17,true);Text(panel.rectTransform,Number(s.score),new Rect(x,52,w,51),31,true);
            Text(panel.rectTransform,T("ui.best")+"\n"+Number(runs.Record(s.mode).score),new Rect(x,112,w,66),19,true);
            float facts=panelTop+mini+48;var detail=Panel(content,new Rect(17,facts,width-34,90));Text(detail.rectTransform,T("ui.best_move",new{count=s.bestPairs})+"\n"+T("ui.best_streak",new{count=Number(s.bestStreak)})+" · "+T("ui.move_count",new{count=Number(s.moves)}),new Rect(16,10,width-66,70),19,true,TextAlignmentOptions.Center);
            float buttonTop=Mathf.Min(height-182,facts+114);Button(content,"Play again",T("action.another_run"),new Rect(23,buttonTop,width-46,74),()=>ReplayFinished(s.mode),true,"play");
            Button(content,"Result modes",T("action.modes"),new Rect(18,buttonTop+88,(width-48)/2,64),()=>Navigate("modes"));Button(content,"Result home",T("action.home"),new Rect(30+(width-48)/2,buttonTop+88,(width-48)/2,64),()=>Navigate("home"));
        }
        private void DrawSettings()
        {
            Header(T("action.settings"));var scroll=Scroll(100,20,647);float w=width-28;
            var language=Panel(scroll,new Rect(6,5,w,206));Text(language.rectTransform,T("settings.language"),new Rect(16,10,w-32,30),23,true);
            string[] languages={T("settings.system"),"Русский","English","Español","Português"};
            for(int i=0;i<languages.Length;i++)
            {
                var choice=(LanguageChoice)i;
                float cell=(w-24)/(i<3?3:2);
                Button(language.rectTransform,"Language "+choice,languages[i],
                    new Rect(16+(i<3?i:i-3)*cell,i<3?52:124,cell-8,63),()=>text.Select(choice),text.Choice==choice);
            }
            SettingToggle(scroll,T("settings.sound"),T("settings.sound.description"),237,options.Sound,()=>{options.Sound=!options.Sound;feedback.Preview();Rebuild();},"sound");
            SettingToggle(scroll,T("settings.reduced_motion"),T("settings.motion.description"),339,options.ReducedMotion,()=>{options.ReducedMotion=!options.ReducedMotion;Rebuild();},null);
            Button(scroll,"Rules",T("action.rules"),new Rect(6,439,w,68),()=>Navigate("rules"),icon:"book");
            Button(scroll, "Privacy policy", T("action.privacy_policy"), new Rect(6, 521, w, 68),
                () => UnityEngine.Application.OpenURL("https://sites.google.com/view/asteria-colorpuzzle-privacy"));
        }
        private void SettingToggle(Transform parent,string title,string description,float top,bool on,Action change,string icon)
        {
            float w=width-28;var panel=Panel(parent,new Rect(6,top,w,90));float x=icon!=null?61:16;
            if(icon!=null)Picture("Setting icon",panel.rectTransform,theme.Get(icon),new Rect(13,24,38,38));
            Text(panel.rectTransform,title,new Rect(x,14,w-x-90,29),20,true);Text(panel.rectTransform,description,new Rect(x,46,w-x-90,28),13);
            var button=Button(panel.rectTransform,"Toggle "+title,"",new Rect(w-80,16,66,60),change,on);var knob=Picture("Toggle knob",button.transform,theme.Get("white"),new Rect(on?34:10,18,22,24));knob.color=on?Color.white:new Color32(185,188,190,255);
        }
        private void DrawRules()
        {
            Header(T("action.rules"));float h=126;var scroll=Scroll(101,16,6*(h+12));float w=width-28;
            string[] descriptions={"rules.one","rules.pair","rules.red","tutorial.cascade","tutorial.spectrum","tutorial.orders"};
            for(int i=0;i<6;i++)
            {
                var panel=Panel(scroll,new Rect(6,i*(h+12),w,h));
                if(i<3){Token(panel.rectTransform,i==2?1:0,new Rect(12,25,44,44));Text(panel.rectTransform,"+",new Rect(58,27,18,40),22,true);Token(panel.rectTransform,i==0?0:1,new Rect(76,25,44,44));}
                else ModeArt(panel.rectTransform,FreeModes.All[i-2],new Rect(14,18,89,89));
                Text(panel.rectTransform,T(descriptions[i]),new Rect(130,12,w-145,h-24),17,true);
            }
        }
    }
}
