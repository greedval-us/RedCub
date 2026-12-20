using System;
using System.Collections.Generic;
using RedCub.Domain;

namespace RedCub.Application
{
    public static class FreeModes
    {
        public const string Rules="score-chase-3.0-draft1";
        public const string Flow="free.flow",Cascade="free.cascade",Spectrum="free.spectrum",Orders="free.orders";
        public static readonly IReadOnlyList<string> All=Array.AsReadOnly(new[]{Flow,Cascade,Spectrum,Orders});
        public static bool Contains(string id)=>id==Flow||id==Cascade||id==Spectrum||id==Orders;
        public static string Key(string id){if(!Contains(id))throw new ArgumentException("Unsupported mode.");return id.Substring(5);}
    }
    [Serializable] public sealed class TileSnapshot {public int id,x,y,color,number,damage;public bool red;}
    [Serializable] public sealed class OrderSnapshot {public int color,progress;}
    [Serializable] public sealed class RunSnapshot
    {
        public int schema=4;public string rules=FreeModes.Rules,mode,runId,rngVersion="xorshift32-three-streams-v1";
        public int spectrumBoundary=2;public int seed,nextId=1,arrivalProfile;public bool finished,reverse,debug;
        public long score,moves,streak,bestPairs,bestStreak,bestRed,totalOrders;
        public long cloudTime;
        public uint bagRng,cellRng,orderRng;
        public List<int> bag=new List<int>(),queue=new List<int>(),orderDeck=new List<int>();
        public List<TileSnapshot> tiles=new List<TileSnapshot>();public List<OrderSnapshot> orders=new List<OrderSnapshot>();
    }
    public sealed class SaveCompatibilityException:Exception {public SaveCompatibilityException(string message):base(message){}}
    public sealed class SessionTurn
    {
        public MoveResult Movement{get;}public BoardState Board{get;}public TurnEvent Spawn{get;}
        public long PairScore{get;}public long RedScore{get;}public long OrderScore{get;}public int Multiplier{get;}public int OrdersCompleted{get;}
        public long ScoreDelta=>PairScore+RedScore+OrderScore;public bool Changed=>Movement.Changed;
        public SessionTurn(MoveResult movement,BoardState board,TurnEvent spawn,long pairs=0,long reds=0,long orders=0,int multiplier=1,int completed=0)
        {Movement=movement;Board=board;Spawn=spawn;PairScore=pairs;RedScore=reds;OrderScore=orders;Multiplier=multiplier;OrdersCompleted=completed;}
    }
    // A single session implementation; modes only select their one documented supplement.
    public sealed class GameSession
    {
        private static readonly Direction[] Directions = { Direction.Left, Direction.Right, Direction.Up, Direction.Down };
        private RunSnapshot state;private readonly MoveEngine engine=new MoveEngine();
        public BoardState Board{get;private set;}
        public string Mode=>state.mode;public string RunId=>state.runId;public long Score=>state.score;public long Moves=>state.moves;
        public long Streak=>state.streak;public int SpectrumBoundary=>state.spectrumBoundary;public bool Reverse=>state.reverse;public bool Finished=>state.finished;public bool DebugRun=>state.debug;
        public IReadOnlyList<int> Queue=>state.queue.AsReadOnly();public int NextMultiplier=>(int)Math.Min(5,Math.Min(4,state.streak)+1);
        public OrderSnapshot Order(int i)=>new OrderSnapshot{color=state.orders[i].color,progress=state.orders[i].progress};
        public static GameSession Start(string mode,int seed,bool debug=false)
        {
            if(!FreeModes.Contains(mode))throw new ArgumentException("Unsupported mode.");
            var game=new GameSession();var s=new RunSnapshot{mode=mode,seed=seed,cloudTime=DateTime.UtcNow.Ticks,runId=Guid.NewGuid().ToString("N"),debug=debug,arrivalProfile=2};
            if(mode==FreeModes.Spectrum){uint geometry=Seed(seed,0x27d4eb2d);s.spectrumBoundary=1+Next(ref geometry,4);}
            s.bagRng=Seed(seed,0x9e3779b9);s.cellRng=Seed(seed,0x85ebca6b);s.orderRng=Seed(seed,0xc2b2ae35);game.state=s;
            game.Board = new BoardState();
            if (mode == FreeModes.Flow)
            {
                game.DealFlowOpening();
            }
            else
            {
                if (mode == FreeModes.Cascade)
                {
                    game.Board = game.Board.Place(new Cell(1, 1), Block.Obstacle(game.Id(), 1))
                        .Place(new Cell(2, 1), Block.Obstacle(game.Id(), 1))
                        .Place(new Cell(1, 2), Block.Obstacle(game.Id()))
                        .Place(new Cell(2, 2), Block.Obstacle(game.Id()));
                }
                for (int i = 0; i < 8; i++) game.Spawn(game.Draw());
            }

            s.queue.Add(game.DrawArrival());
            s.queue.Add(game.DrawArrival());
            if(mode==FreeModes.Orders){s.orders.Add(new OrderSnapshot{color=0});s.orders.Add(new OrderSnapshot{color=1});}
            return game;
        }
        private void DealFlowOpening()
        {
            int token = Draw();
            int partner = token ^ 1; // Each color owns two consecutive tokens for values 1 and 2.
            state.bag.Remove(partner);
            for (int i = 0; i < 4; i++) Spawn(Draw());

            // Four occupied cells always leave at least one clear row and column.
            // Deal the reserved pair anywhere on one such line so the first clear is discoverable.
            int size = BoardState.Size;
            var clearLines = new List<int>(2 * size);
            for (int line = 0; line < 2 * size; line++) clearLines.Add(line);
            foreach (var tile in Board.Occupied())
            {
                clearLines.Remove(tile.Cell.Y);
                clearLines.Remove(size + tile.Cell.X);
            }
            int chosen = clearLines[Next(ref state.cellRng, clearLines.Count)];
            int first = Next(ref state.cellRng, size);
            int second = Next(ref state.cellRng, size - 1);
            if (second >= first) second++;
            Cell OnLine(int offset) => chosen < size ? new Cell(offset, chosen) : new Cell(chosen - size, offset);
            PlaceToken(token, OnLine(first));
            PlaceToken(partner, OnLine(second));
        }
        public static GameSession Restore(RunSnapshot source)
        {
            Validate(source);var game=new GameSession{state=Copy(source)};
            // Upgrade ongoing runs without resetting score, board identities or ordinary previews.
            if(game.state.arrivalProfile<2)
            {
                if(game.Mode!=FreeModes.Cascade)
                {
                    for(int i=0;i<game.state.queue.Count;i++)if(game.state.queue[i]==6)game.state.queue[i]=game.Draw();
                    foreach(var tile in game.state.tiles)if(tile.red)tile.damage=0;
                }
                game.state.arrivalProfile=2;
            }
            game.Board=Decode(game.state);
            if(source.finished==game.HasLegalMove())throw new ArgumentException("Terminal state does not match legal moves.");return game;
        }
        public RunSnapshot Snapshot(){var copy=Copy(state);copy.tiles=Encode(Board);return copy;}
        public MoveResult Predict(Direction direction) => Predict(Board, direction, state.reverse);
        private MoveResult Predict(BoardState board, Direction direction, bool reverse)
            => engine.Calculate(board, direction, Mode == FreeModes.Cascade, Mode == FreeModes.Spectrum, reverse, state.spectrumBoundary);
        public bool HasLegalMove()=>engine.HasLegalMove(Board,Mode==FreeModes.Cascade,Mode==FreeModes.Spectrum,state.reverse,state.spectrumBoundary);

        public bool TrySuggestMove(out MoveHint hint)
        {
            hint = default;
            if (Finished) return false;

            // Equal gains favor a setup for the next pair, then room on the board.
            // Only visible tiles are considered. No future random spawn is sampled.
            (long score, int nextPairs, int freeCells) best = (-1, -1, -1);
            foreach (var direction in Directions)
            {
                var move = Predict(direction);
                if (!move.Changed) continue;
                long score = new TurnScoring(state, move).Total;
                if (score < best.score) continue;

                int nextPairs = 0;
                bool nextReverse = Mode == FreeModes.Spectrum && !Reverse;
                foreach (var next in Directions)
                    nextPairs = Math.Max(nextPairs, Predict(move.Board, next, nextReverse).PairCount);

                var rank = (score, nextPairs, BoardState.Size * BoardState.Size - move.Board.Count);
                if (rank.CompareTo(best) <= 0) continue;
                best = rank;
                hint = new MoveHint(direction, score, move.PairCount);
            }
            return best.score >= 0;
        }

        public SessionTurn Swipe(Direction direction)
        {
            var move = Predict(direction);
            if (state.finished || !move.Changed)
                return new SessionTurn(new MoveResult(Board, new List<TurnEvent>(), 0, 0), Board, null);

            var points = new TurnScoring(state, move);
            Board = move.Board;
            state.streak = points.Streak;
            state.score = Add(state.score, points.Total);
            state.bestPairs = Math.Max(state.bestPairs, move.PairCount);
            state.bestStreak = Math.Max(state.bestStreak, state.streak);
            state.bestRed = Math.Max(state.bestRed, move.Destroyed);
            state.totalOrders = Add(state.totalOrders, points.OrdersCompleted);

            TurnEvent spawn = null;
            if (Board.Count < BoardState.Size * BoardState.Size)
            {
                spawn = Spawn(state.queue[0]);
                state.queue.RemoveAt(0);
                state.queue.Add(DrawArrival());
            }
            state.moves = Add(state.moves, 1);
            if (Mode == FreeModes.Spectrum) state.reverse = !state.reverse;
            if (Mode == FreeModes.Orders)
            {
                UpdateOrder(0, points.LeftProgress);
                UpdateOrder(1, points.RightProgress);
            }
            state.finished = !HasLegalMove();
            return new SessionTurn(move, Board, spawn, points.PairScore, points.RedScore, points.OrderScore,
                points.Multiplier, points.OrdersCompleted);
        }

        private void UpdateOrder(int slot, int progress)
        {
            var order = state.orders[slot];
            order.progress = progress;
            if (progress < 2) return;
            int otherColor = state.orders[1 - slot].color;
            do { order.color = DrawOrder(); } while (order.color == otherColor);
            order.progress = 0;
        }
        private int Id()
        {
            // Recycle only unused positive IDs at the numeric boundary; live identities never change.
            int candidate=state.nextId;var used=new HashSet<int>();foreach(var p in Board.Occupied())used.Add(p.Block.Id);
            while(used.Contains(candidate))candidate=candidate==int.MaxValue?1:candidate+1;
            state.nextId=candidate==int.MaxValue?1:candidate+1;return candidate;
        }
        private TurnEvent Spawn(int token)
        {
            var empty = Board.EmptyCells();
            var at = empty[Next(ref state.cellRng, empty.Count)];
            var block = PlaceToken(token, at);
            return new TurnEvent(TurnEventKind.Spawn, block.Id, at, at, result: block);
        }

        private Block PlaceToken(int token, Cell at)
        {
            var block = token == 6 ? Block.Obstacle(Id()) : Block.Normal(Id(), token / 2, token % 2 + 1);
            Board = Board.Place(at, block);
            return block;
        }
        // Cascade tuning: higher pressure on sparse boards; reds and crowding lower it.
        public static int RedArrivalChance(BoardState board)
        {
            int free=board.EmptyCells().Count,reds=0;foreach(var p in board.Occupied())if(p.Block.Kind==BlockKind.Obstacle)reds++;
            return free==0?0:Math.Max(15,Math.Min(75,75*free/25-3*reds));
        }
        private int DrawArrival()
        {return Mode==FreeModes.Cascade&&Next(ref state.bagRng,100)<RedArrivalChance(Board)?6:Draw();}
        private int Draw()
        {
            if(state.bag.Count==0){for(int c=0;c<3;c++){for(int n=0;n<4;n++)state.bag.Add(c*2);state.bag.Add(c*2+1);state.bag.Add(c*2+1);}Shuffle(state.bag,ref state.bagRng);}
            int token=state.bag[0];state.bag.RemoveAt(0);return token;
        }
        private int DrawOrder()
        {if(state.orderDeck.Count==0){state.orderDeck.AddRange(new[]{0,1,2});Shuffle(state.orderDeck,ref state.orderRng);}int c=state.orderDeck[0];state.orderDeck.RemoveAt(0);return c;}
        private static uint Seed(int seed,uint salt){uint value=unchecked((uint)seed)^salt;return value==0?1:value;}
        private static uint NextRaw(ref uint value){value^=value<<13;value^=value>>17;value^=value<<5;return value;}
        public static int Next(ref uint state,int max)
        {
            if(max<=0||state==0)throw new ArgumentException("Invalid RNG state/range.");
            // xorshift32 has 2^32-1 nonzero outputs. Rejection gives an unbiased finite-cell draw.
            ulong range=uint.MaxValue,limit=range-range%(uint)max;uint value;
            do{value=NextRaw(ref state)-1;}while((ulong)value>=limit);return (int)(value%(uint)max);
        }
        private static void Shuffle(List<int> list,ref uint rng){for(int i=list.Count-1;i>0;i--){int j=Next(ref rng,i+1);int a=list[i];list[i]=list[j];list[j]=a;}}
        public static long Add(long a,long b)=>a>long.MaxValue-b?long.MaxValue:a+b;
        private static BoardState Decode(RunSnapshot s){var blocks=new List<PlacedBlock>();foreach(var t in s.tiles)blocks.Add(new PlacedBlock(new Cell(t.x,t.y),t.red?Block.Obstacle(t.id,t.damage):Block.Normal(t.id,t.color,t.number)));return new BoardState(blocks);}
        private static List<TileSnapshot> Encode(BoardState b){var list=new List<TileSnapshot>();foreach(var p in b.Occupied())list.Add(new TileSnapshot{id=p.Block.Id,x=p.Cell.X,y=p.Cell.Y,red=p.Block.Kind==BlockKind.Obstacle,color=p.Block.ColorId,number=p.Block.Number,damage=p.Block.Damage});return list;}
        public static void Validate(RunSnapshot s)
        {
            if(s==null)throw new ArgumentException("Missing run.");
            if(s.schema!=4||s.rules!=FreeModes.Rules||!FreeModes.Contains(s.mode)||s.rngVersion!="xorshift32-three-streams-v1")throw new SaveCompatibilityException("Unsupported run identity/rules.");
            if(s.spectrumBoundary<1||s.spectrumBoundary>4)throw new ArgumentException("Invalid Spectrum boundary.");
            if(s.arrivalProfile<0||s.arrivalProfile>2)throw new SaveCompatibilityException("Unsupported arrival profile.");
            if(!Guid.TryParseExact(s.runId,"N",out _)||s.nextId<1||s.bagRng==0||s.cellRng==0||s.orderRng==0||s.score<0||s.moves<0||s.streak<0||s.bestPairs<0||s.bestPairs>12||s.bestStreak<s.streak||s.bestRed<0||s.bestRed>25||s.totalOrders<0||s.streak>s.moves)throw new ArgumentException("Invalid run counters.");
            if(s.queue==null||s.queue.Count!=2||s.bag==null||s.bag.Count>18||s.tiles==null||s.tiles.Count>25||s.orders==null||s.orderDeck==null)throw new ArgumentException("Invalid run collections.");
            var count=new int[6];foreach(int v in s.bag){if(v<0||v>5)throw new ArgumentException("Invalid bag token.");count[v]++;if(count[v]>(v%2==0?4:2))throw new ArgumentException("Invalid bag composition.");}foreach(int v in s.queue)if(v<0||v>(s.arrivalProfile==1||s.arrivalProfile==2&&s.mode==FreeModes.Cascade?6:5))throw new ArgumentException("Invalid preview.");
            foreach(var tile in s.tiles)if(tile==null)throw new ArgumentException("Missing tile.");
            foreach(var order in s.orders)if(order==null)throw new ArgumentException("Missing order.");
            var colors=new HashSet<int>();foreach(int c in s.orderDeck)if(c<0||c>2||!colors.Add(c))throw new ArgumentException("Invalid order deck.");
            if(s.mode==FreeModes.Orders){if(s.orders.Count!=2||s.orders[0].color==s.orders[1].color)throw new ArgumentException("Invalid order slots.");foreach(var o in s.orders)if(o.color<0||o.color>2||o.progress<0||o.progress>=2)throw new ArgumentException("Invalid order progress.");}
            else if(s.orders.Count!=0||s.orderDeck.Count!=0||s.totalOrders!=0)throw new ArgumentException("Unexpected orders.");
            if(s.mode!=FreeModes.Spectrum&&s.reverse)throw new ArgumentException("Unexpected spectrum phase.");Decode(s);
        }
        private static RunSnapshot Copy(RunSnapshot s)
        {
            var c=new RunSnapshot{cloudTime=s.cloudTime,schema=s.schema,rules=s.rules,mode=s.mode,runId=s.runId,rngVersion=s.rngVersion,seed=s.seed,nextId=s.nextId,finished=s.finished,reverse=s.reverse,debug=s.debug,score=s.score,moves=s.moves,streak=s.streak,bestPairs=s.bestPairs,bestStreak=s.bestStreak,bestRed=s.bestRed,totalOrders=s.totalOrders,bagRng=s.bagRng,cellRng=s.cellRng,orderRng=s.orderRng,bag=new List<int>(s.bag),queue=new List<int>(s.queue),orderDeck=new List<int>(s.orderDeck)};
            c.spectrumBoundary=s.spectrumBoundary;c.arrivalProfile=s.arrivalProfile;foreach(var t in s.tiles)c.tiles.Add(new TileSnapshot{id=t.id,x=t.x,y=t.y,color=t.color,number=t.number,damage=t.damage,red=t.red});foreach(var o in s.orders)c.orders.Add(new OrderSnapshot{color=o.color,progress=o.progress});return c;
        }
    }
}
