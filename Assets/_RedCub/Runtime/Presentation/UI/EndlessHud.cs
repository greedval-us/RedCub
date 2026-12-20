using System;
using System.Collections.Generic;
using RedCub.Application;
using RedCub.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RedCub.Presentation
{
    public sealed partial class EndlessView
    {
        private TextMeshProUGUI scoreLabel, recordLabel, movesLabel, streakLabel, feedbackLabel;
        private readonly Image[] multiplierSteps = new Image[5];
        private readonly TileIcon[] previewTiles = new TileIcon[2];
        private Action<GameSession> refreshModeDetail;

        private void DrawGame()
        {
            var session = runs.Session;
            ModeArt(content, session.Mode, new Rect(12, 7, 58, 58));
            Text(content, Name(session.Mode), new Rect(77, 7, width-167, 34), 29, true);
            movesLabel = Text(content, "", new Rect(77, 38, width-167, 22), 15);
            movesLabel.color = theme.Muted;
            Button(content, "Pause", "", new Rect(width-68, 8, 54, 54), () => Navigate("pause"), icon:"pause");

            var summary = Panel(content, new Rect(10, 67, width-20, 83), "Run statistics").rectTransform;
            float column = (width-44)/3;
            scoreLabel = Stat(summary, "star", "ui.score", 12, column);
            scoreLabel.color = new Color32(0, 86, 159, 255);
            recordLabel = Stat(summary, "trophy", "ui.best", 12+column, column);
            float nextX = 12+2*column;
            Text(summary, T("ui.next_tiles"), new Rect(nextX, 10, column, 22), 14, true, TextAlignmentOptions.Center);
            for (int i=0;i<previewTiles.Length;i++)
                previewTiles[i] = Token(summary, session.Queue[i], new Rect(nextX+column/2-36+i*38, 33, 34, 34));

            float meterWidth = 89;
            streakLabel = Text(content, "", new Rect(23, 151, width-61-meterWidth, 35), 16, true);
            for (int i=0;i<multiplierSteps.Length;i++)
                multiplierSteps[i] = Picture("Multiplier "+(i+1), content, null,
                    new Rect(width-24-meterWidth+i*18, 164, 14, 10));

            float top = 189;
            if (session.Mode==FreeModes.Orders || session.Mode==FreeModes.Spectrum)
            {
                DrawModeDetail(session, top);
                top += 62;
            }
            float footerHeight = 83;
            float available = height-top-footerHeight;
            float side = Mathf.Min(width-58, available-30);
            float boardTop = top+(available-side)/2;
            Picture("Board frame", content, theme.Get("frame"),
                new Rect((width-side)/2-14, boardTop-14, side+28, side+28));
            var area = RectNode("Playable board", content, new Rect((width-side)/2, boardTop, side, side));
            board = area.gameObject.AddComponent<BoardView>();
            board.Initialize(theme, side, session.Board, session.Mode==FreeModes.Spectrum, session.SpectrumBoundary);
            if(input!=null)input.boardArea=area;

            var footer = RectNode("Move feedback", content, new Rect(16,height-footerHeight,width-32,footerHeight));
            const float hintWidth=108;
            feedbackLabel = Text(footer, "", new Rect(3, 4, width-49-hintWidth, 67), 15);
            feedbackLabel.fontSizeMin = 12;
            feedbackLabel.color = theme.Ink;
            Button(footer, "Hint", T("action.hint"), new Rect(width-32-hintWidth, 12, hintWidth, 50), SuggestMove);
            RefreshHud();
        }

        private TextMeshProUGUI Stat(Transform parent, string icon, string key, float x, float width)
        {
            Picture(key+" icon", parent, theme.Get(icon), new Rect(x+8, 17, 19, 19));
            Text(parent, T(key), new Rect(x+30, 13, width-36, 24), 14, true);
            return Text(parent, "", new Rect(x+6, 37, width-14, 32), 26, true);
        }

        private void DrawModeDetail(GameSession session, float top)
        {
            float w=(width-28)/2;
            Action<GameSession> refresh=null;
            for(int i=0;i<2;i++)
            {
                int slot=i;
                var panel=Panel(content,new Rect(10+i*(w+8),top,w,57)).rectTransform;
                if(session.Mode==FreeModes.Orders)
                {
                    var tile=Token(panel,session.Order(i).color*2,new Rect(14,9,36,36));
                    Text(panel,T("order.title"),new Rect(56,6,w-68,20),14,true);
                    var progress=Text(panel,"",new Rect(56,24,w-68,23),19,true);
                    refresh+=s=>{
                        var order=s.Order(slot);
                        SetToken(tile,order.color*2);
                        progress.text=order.progress+" / 2";
                    };
                }
                else
                {
                    Text(panel,T(i==0?"ui.phase_now":"ui.phase_next"),new Rect(10,4,w-20,20),14,true,TextAlignmentOptions.Center);
                    var tiles=new Image[3];
                    var cues=new Image[3];
                    for(int j=0;j<3;j++)
                    {
                        float x=(w-92)/2+36*j;
                        tiles[j]=Picture("Phase color",panel,null,new Rect(x,25,20,20));
                        cues[j]=Picture("Phase symbol",panel,null,new Rect(x+6,31,8,8));
                        if(j<2)Text(panel,"→",new Rect(x+20,23,17,24),14,true,TextAlignmentOptions.Center);
                    }
                    refresh+=s=>{
                        bool reverse=slot==0?s.Reverse:!s.Reverse;
                        for(int j=0;j<3;j++)
                        {
                            int color=reverse&&j>0?3-j:j;
                            tiles[j].sprite=theme.Tile(color);
                            cues[j].sprite=theme.Get("cue-"+color);
                            cues[j].color=theme.CueInk(color);
                        }
                    };
                }
            }
            refreshModeDetail=refresh;
        }

        private void RefreshHud()
        {
            var session=runs.Session;
            scoreLabel.text=Number(session.Score);
            recordLabel.text=Number(runs.Record(session.Mode).score);
            movesLabel.text=T("ui.move_count",new{count=Number(session.Moves)});
            streakLabel.text=session.Streak==0 ? T("ui.next_multiplier",new{multiplier=session.NextMultiplier})
                : T("ui.series_next",new{streak=Number(session.Streak),multiplier=session.NextMultiplier});
            for(int i=0;i<multiplierSteps.Length;i++)
                {
                bool filled = i < session.NextMultiplier;
                var step = multiplierSteps[i];
                step.color = filled ? new Color32(0, 103, 176, 255) : new Color32(193, 173, 136, 255);
                step.rectTransform.localScale = new Vector3(1f, filled ? 1f : .4f, 1f);
            }
            for(int i=0;i<previewTiles.Length;i++)SetToken(previewTiles[i],session.Queue[i]);
            refreshModeDetail?.Invoke(session);
            feedbackLabel.text=MoveFeedback();
        }

        private void SuggestMove()
        {
            if(!CanMove || !runs.Session.TrySuggestMove(out var move))return;
            suggestion=move;
            feedbackLabel.text=MoveFeedback();
        }

        private string MoveFeedback()
        {
            if(suggestion.HasValue)
            {
                var move=suggestion.Value;
                string direction=T("direction."+move.Direction.ToString().ToLowerInvariant());
                return move.ScoreDelta>0 ? T("hint.score",new{direction, score=Number(move.ScoreDelta)})
                    : T("hint.setup",new{direction});
            }
            if(noticeKey!=null)return T(noticeKey);
            if(lastTurn==null || lastTurn.ScoreDelta==0)return T(hintKey);
            var lines=new List<string>(4);
            if(lastTurn.Movement.PairCount>0)
                lines.Add(T("feedback.combo",new{pairs=lastTurn.Movement.PairCount,multiplier=lastTurn.Multiplier,score=Number(lastTurn.PairScore)}));
            if(lastTurn.Movement.Destroyed>0)
                lines.Add(T("feedback.cascade",new{count=lastTurn.Movement.Destroyed,score=Number(lastTurn.RedScore)}));
            if(lastTurn.OrdersCompleted>0)
                lines.Add(T(lastTurn.OrdersCompleted==2?"feedback.double_order":"feedback.order",new{score=Number(lastTurn.OrderScore)}));
            if(newRecord)lines.Add(T("ui.new_record"));
            return string.Join("\n",lines);
        }

        private void ReplayFinished(string mode)
        {
            if(route!="result" || runs.Session?.Finished!=true)return;
            ads.Replay(()=>StartMode(mode,true));
        }
    }
}
