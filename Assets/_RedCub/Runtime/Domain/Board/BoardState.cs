using System;
using System.Collections.Generic;

namespace RedCub.Domain
{
    public enum Direction { Left, Right, Up, Down }
    public enum BlockKind { Normal, Obstacle }
    public readonly struct Cell : IEquatable<Cell>
    {
        public int X { get; }
        public int Y { get; }
        public Cell(int x,int y){X=x;Y=y;}
        public bool Equals(Cell other)=>X==other.X&&Y==other.Y;
        public override bool Equals(object obj)=>obj is Cell c&&Equals(c);
        public override int GetHashCode()=>(X*397)^Y;
        public override string ToString()=>$"({X},{Y})";
    }
    public sealed class Block
    {
        public int Id{get;} public BlockKind Kind{get;} public int ColorId{get;} public int Number{get;} public int Damage{get;}
        private Block(int id,BlockKind kind,int color,int number,int damage)
        {if(id<=0)throw new ArgumentOutOfRangeException(nameof(id));Id=id;Kind=kind;ColorId=color;Number=number;Damage=damage;}
        public static Block Normal(int id,int color,int number)
        {if(color<0||color>2||(number!=1&&number!=2))throw new ArgumentException("Invalid normal tile.");return new Block(id,BlockKind.Normal,color,number,0);}
        public static Block Obstacle(int id,int damage=0)
        {if(damage<0||damage>1)throw new ArgumentOutOfRangeException(nameof(damage));return new Block(id,BlockKind.Obstacle,-1,0,damage);}
    }
    public readonly struct PlacedBlock
    {
        public Cell Cell{get;} public Block Block{get;}
        public PlacedBlock(Cell cell,Block block){Cell=cell;Block=block;}
    }
    // The existing immutable board contract is retained; the current product has only 25 single cells.
    public sealed class BoardState
    {
        public const int Size=5;
        private readonly Block[,] cells=new Block[Size,Size];
        private readonly IReadOnlyList<PlacedBlock> blocks;
        public int Width=>Size;public int Height=>Size;public int Count=>blocks.Count;
        public BoardState(IEnumerable<PlacedBlock> source=null)
        {
            var ids=new HashSet<int>();var list=new List<PlacedBlock>();
            if(source!=null)foreach(var p in source)
            {if(!Contains(p.Cell)||p.Block==null||cells[p.Cell.X,p.Cell.Y]!=null||!ids.Add(p.Block.Id))throw new ArgumentException("Invalid board placement.");cells[p.Cell.X,p.Cell.Y]=p.Block;list.Add(p);}
            list.Sort((a,b)=>a.Cell.Y==b.Cell.Y?a.Cell.X.CompareTo(b.Cell.X):a.Cell.Y.CompareTo(b.Cell.Y));blocks=list.AsReadOnly();
        }
        public bool Contains(Cell c)=>c.X>=0&&c.X<Size&&c.Y>=0&&c.Y<Size;
        public Block At(Cell c)=>Contains(c)?cells[c.X,c.Y]:null;
        public Block At(int x,int y)=>At(new Cell(x,y));
        public IReadOnlyList<PlacedBlock> Occupied()=>blocks;
        public IReadOnlyList<Cell> EmptyCells()
        {var list=new List<Cell>();for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)if(cells[x,y]==null)list.Add(new Cell(x,y));return list.AsReadOnly();}
        public BoardState Place(Cell c,Block b){var copy=new List<PlacedBlock>(blocks){new PlacedBlock(c,b)};return new BoardState(copy);}
    }
}
