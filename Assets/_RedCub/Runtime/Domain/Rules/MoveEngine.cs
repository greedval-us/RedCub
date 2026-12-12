using System;
using System.Collections.Generic;

namespace RedCub.Domain
{
    public enum TurnEventKind { Move, Merge, Disappear, CreateObstacle, DamageObstacle, DestroyObstacle, TransformColor, Spawn }
    public sealed class TurnEvent
    {
        public TurnEventKind Kind{get;}public int BlockId{get;}public int OtherId{get;}public Cell From{get;}public Cell To{get;}
        public Block ResultBlock{get;}public int PairColor{get;}public int Wave{get;}
        public TurnEvent(TurnEventKind kind,int id,Cell from,Cell to,int otherId=0,Block result=null,int color=-1,int wave=0)
        {Kind=kind;BlockId=id;From=from;To=to;OtherId=otherId;ResultBlock=result;PairColor=color;Wave=wave;}
    }
    public sealed class MoveResult
    {
        public BoardState Board{get;}public IReadOnlyList<TurnEvent> Events{get;}public int PairCount{get;}public int Destroyed{get;}
        public bool Changed=>Events.Count>0;
        public MoveResult(BoardState board,List<TurnEvent> events,int pairs,int destroyed)
        {Board=board;Events=events.AsReadOnly();PairCount=pairs;Destroyed=destroyed;}
    }
    // One pure solver is used by committed turns and legal-direction checks.
    public sealed class MoveEngine
    {
        public MoveResult Calculate(BoardState source,Direction direction,bool cascade=false,bool spectrum=false,bool reverse=false,int spectrumBoundary=2)
        {
            if(spectrumBoundary<1||spectrumBoundary>4)throw new ArgumentOutOfRangeException(nameof(spectrumBoundary));
            if(source==null||!Enum.IsDefined(typeof(Direction),direction))throw new ArgumentException("Invalid move.");
            var cells=new Block[5,5];var order=new List<PlacedBlock>(source.Occupied());
            foreach(var p in order)cells[p.Cell.X,p.Cell.Y]=p.Block;
            order.Sort((a,b)=>Rank(a.Cell,direction).CompareTo(Rank(b.Cell,direction)));
            var locked=new HashSet<int>();var transformed=new HashSet<int>();var events=new List<TurnEvent>();var centers=new List<Cell>();
            int dx=direction==Direction.Left?-1:direction==Direction.Right?1:0,dy=direction==Direction.Up?-1:direction==Direction.Down?1:0;
            foreach(var original in order)
            {
                var at=original.Cell;var block=cells[at.X,at.Y];if(block==null||block.Id!=original.Block.Id)continue;
                while(true)
                {
                    var next=new Cell(at.X+dx,at.Y+dy);if(!source.Contains(next))break;
                    var target=cells[next.X,next.Y];var entering=block;
                    bool crosses=spectrum&&block.Kind==BlockKind.Normal&&!transformed.Contains(block.Id)&&!locked.Contains(block.Id)&&((at.X==spectrumBoundary-1&&next.X==spectrumBoundary)||(at.X==spectrumBoundary&&next.X==spectrumBoundary-1));
                    if(crosses)entering=Block.Normal(block.Id,(block.ColorId+(reverse?2:1))%3,block.Number);
                    bool merge=target!=null&&entering.Kind==BlockKind.Normal&&target.Kind==BlockKind.Normal&&entering.ColorId==target.ColorId&&!locked.Contains(block.Id)&&!locked.Contains(target.Id);
                    if(target!=null&&!merge)break; // Denied crossing has no color or event side effect.
                    if(crosses){events.Add(new TurnEvent(TurnEventKind.TransformColor,block.Id,at,next,result:entering));transformed.Add(block.Id);block=entering;}
                    cells[at.X,at.Y]=null;
                    if(target==null)
                    {cells[next.X,next.Y]=block;events.Add(new TurnEvent(TurnEventKind.Move,block.Id,at,next,result:block));at=next;continue;}
                    locked.Add(target.Id);locked.Add(block.Id);
                    int sum=block.Number+target.Number;
                    if(sum==3)
                    {cells[next.X,next.Y]=null;centers.Add(next);events.Add(new TurnEvent(TurnEventKind.Disappear,block.Id,at,next,target.Id,color:block.ColorId));}
                    else
                    {
                        var result=sum==2?Block.Normal(target.Id,target.ColorId,2):Block.Obstacle(target.Id);
                        cells[next.X,next.Y]=result;
                        if(transformed.Contains(block.Id)||transformed.Contains(target.Id))transformed.Add(result.Id);
                        events.Add(new TurnEvent(sum==2?TurnEventKind.Merge:TurnEventKind.CreateObstacle,block.Id,at,next,target.Id,result));
                    }
                    break;
                }
            }
            // Preserve post-movement damage semantics and no second slide.
            var wave=new List<Cell>();int destroyed=cascade?Damage(cells,centers,events,wave,0):0;
            if(cascade)
            {
                int index=1;
                while(wave.Count>0)
                {var next=new List<Cell>();destroyed+=Damage(cells,wave,events,next,index++);wave=next;if(index>26)throw new InvalidOperationException("Unbounded red wave.");}
            }
            var final=new List<PlacedBlock>();for(int y=0;y<5;y++)for(int x=0;x<5;x++)if(cells[x,y]!=null)final.Add(new PlacedBlock(new Cell(x,y),cells[x,y]));
            return new MoveResult(new BoardState(final),events,centers.Count,destroyed);
        }
        private static int Damage(Block[,] cells,List<Cell> sources,List<TurnEvent> events,List<Cell> destroyed,int wave)
        {
            // Sources are fixed for this wave; every remaining red receives the aggregate once.
            for(int y=0;y<5;y++)for(int x=0;x<5;x++)
            {
                var b=cells[x,y];if(b==null||b.Kind!=BlockKind.Obstacle)continue;
                int hits=0;foreach(var c in sources)if(Math.Abs(c.X-x)+Math.Abs(c.Y-y)==1)hits++;
                if(hits==0)continue;var at=new Cell(x,y);bool dead=b.Damage+hits>=2;
                cells[x,y]=dead?null:Block.Obstacle(b.Id,b.Damage+hits);
                events.Add(new TurnEvent(dead?TurnEventKind.DestroyObstacle:TurnEventKind.DamageObstacle,b.Id,at,at,result:cells[x,y],wave:wave));
                if(dead)destroyed.Add(at);
            }
            return destroyed.Count;
        }
        private static int Rank(Cell c,Direction d)
        {switch(d){case Direction.Left:return c.Y*5+c.X;case Direction.Right:return c.Y*5+4-c.X;case Direction.Up:return c.X*5+c.Y;default:return c.X*5+4-c.Y;}}
        public bool HasLegalMove(BoardState b,bool cascade=false,bool spectrum=false,bool reverse=false,int spectrumBoundary=2)
        {foreach(Direction d in Enum.GetValues(typeof(Direction)))if(Calculate(b,d,cascade,spectrum,reverse,spectrumBoundary).Changed)return true;return false;}
    }
}
