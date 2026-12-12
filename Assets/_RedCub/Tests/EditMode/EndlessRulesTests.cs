using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using NUnit.Framework;
using RedCub.Application;
using RedCub.Domain;
using RedCub.Infrastructure;

namespace RedCub.Tests
{
    public class EndlessRulesTests
    {
        static TileSnapshot T(int id,int x,int y,int c,int n)=>new TileSnapshot{id=id,x=x,y=y,color=c,number=n};
        static TileSnapshot R(int id,int x,int y,int damage=0)=>new TileSnapshot{id=id,x=x,y=y,red=true,damage=damage};
        static GameSession Fixture(string mode,params TileSnapshot[] tiles){var s=GameSession.Start(mode,123).Snapshot();s.spectrumBoundary=2;s.tiles=tiles.ToList();s.nextId=100;return GameSession.Restore(s);}
        static string Json(object value)=>JsonConvert.SerializeObject(value);
        [TestCase(FreeModes.Flow,6,0)][TestCase(FreeModes.Cascade,8,4)][TestCase(FreeModes.Spectrum,8,0)][TestCase(FreeModes.Orders,8,0)]
        public void StartHasDocumentedPopulation(string mode,int normals,int reds)
        {var s=GameSession.Start(mode,1);Assert.AreEqual(normals,s.Board.Occupied().Count(x=>x.Block.Kind==BlockKind.Normal));Assert.AreEqual(reds,s.Board.Occupied().Count(x=>x.Block.Kind==BlockKind.Obstacle));Assert.AreEqual(2,s.Queue.Count);Assert.IsTrue(s.HasLegalMove());}
        [TestCase(1,1,2,0)][TestCase(1,2,0,1)][TestCase(2,1,0,1)][TestCase(2,2,0,0)]
        public void CollisionTable(int a,int b,int number,int pairs)
        {var game=Fixture(FreeModes.Flow,T(1,0,0,0,a),T(2,1,0,0,b));var r=game.Predict(Direction.Left);Assert.AreEqual(pairs,r.PairCount);if(pairs==0){var block=r.Board.At(new Cell(0,0));Assert.AreEqual(number,block.Number);Assert.AreEqual(number==0?BlockKind.Obstacle:BlockKind.Normal,block.Kind);}else Assert.AreEqual(0,r.Board.Occupied().Count());}
        [Test] public void DifferentColorsStop(){var g=Fixture(FreeModes.Flow,T(1,0,0,0,1),T(2,1,0,1,2));Assert.IsFalse(g.Predict(Direction.Left).Changed);}
        [Test] public void MergeResultCannotMergeTwice(){var g=Fixture(FreeModes.Flow,T(1,0,0,0,1),T(2,1,0,0,1),T(3,2,0,0,1));var r=g.Predict(Direction.Left);Assert.AreEqual(2,r.Board.At(new Cell(0,0)).Number);Assert.AreEqual(1,r.Board.At(new Cell(1,0)).Number);Assert.AreEqual(0,r.PairCount);}
        [Test] public void DirectionChangesOutcome(){var g=Fixture(FreeModes.Flow,T(1,0,0,0,1),T(2,1,0,0,2),T(3,2,0,0,2));var l=g.Predict(Direction.Left);var r=g.Predict(Direction.Right);Assert.AreEqual(1,l.PairCount);Assert.AreEqual(2,l.Board.At(new Cell(0,0)).Number);Assert.AreEqual(BlockKind.Obstacle,r.Board.At(new Cell(4,0)).Kind);Assert.AreEqual(1,r.Board.At(new Cell(3,0)).Number);}
        [Test] public void RedsReceiveDamageAtTheirFinalPosition(){var g=Fixture(FreeModes.Cascade,T(1,0,0,0,1),T(2,1,0,0,2),R(3,4,1));var r=g.Predict(Direction.Left);Assert.AreEqual(1,r.Board.At(new Cell(0,1)).Damage);}
        [Test] public void NewRedCanReceiveDamage(){var g=Fixture(FreeModes.Cascade,T(1,0,0,0,1),T(2,1,0,0,2),T(3,0,1,1,2),T(4,1,1,1,2));Assert.AreEqual(1,g.Predict(Direction.Left).Board.At(new Cell(0,1)).Damage);}
        [Test] public void DiagonalDoesNotHit(){var g=Fixture(FreeModes.Cascade,T(1,0,0,0,1),T(2,1,0,0,2),T(4,0,1,2,1),R(3,1,1));Assert.AreEqual(0,g.Predict(Direction.Left).Board.At(new Cell(1,1)).Damage);}
        [TestCase(FreeModes.Flow,0)][TestCase(FreeModes.Cascade,2)][TestCase(FreeModes.Spectrum,0)][TestCase(FreeModes.Orders,0)]
        public void CascadeOnlyPropagatesInCascade(string mode,int destroyed){var g=Fixture(mode,T(1,0,0,0,1),T(2,1,0,0,2),R(3,0,1,1),R(4,0,2,1));Assert.AreEqual(destroyed,g.Predict(Direction.Left).Destroyed);var turn=g.Swipe(Direction.Left);Assert.AreEqual(mode==FreeModes.Cascade?200:0,turn.RedScore);}
        [Test] public void RedDamageAggregatesPairs(){var g=Fixture(FreeModes.Cascade,T(1,0,0,0,1),T(2,1,0,0,2),R(3,0,1),T(4,0,2,1,1),T(5,1,2,1,2));Assert.AreEqual(1,g.Predict(Direction.Left).Destroyed);}
        [TestCase(false,1)][TestCase(true,2)] public void SpectrumCrossingTransforms(bool reverse,int expected){var s=Fixture(FreeModes.Spectrum,T(1,0,0,0,1)).Snapshot();s.reverse=reverse;var g=GameSession.Restore(s);var r=g.Predict(Direction.Right);Assert.AreEqual(expected,r.Board.At(new Cell(4,0)).ColorId);Assert.AreEqual(1,r.Events.Count(x=>x.Kind==TurnEventKind.TransformColor));}
        [Test] public void SpectrumBothDirectionsUseSameCycle(){var g=Fixture(FreeModes.Spectrum,T(1,4,0,0,1));Assert.AreEqual(1,g.Predict(Direction.Left).Board.At(new Cell(0,0)).ColorId);}
        [Test] public void SpectrumChecksConvertedColorBeforeCollision(){var g=Fixture(FreeModes.Spectrum,R(5,0,0),R(6,1,0),T(1,2,0,1,1),T(2,3,0,0,2));Assert.AreEqual(0,g.Predict(Direction.Left).PairCount);var h=Fixture(FreeModes.Spectrum,R(5,0,0),T(1,1,0,1,1),T(2,2,0,0,2));Assert.AreEqual(1,h.Predict(Direction.Left).PairCount);}
        [Test] public void DeniedSpectrumCrossingKeepsColor(){var g=Fixture(FreeModes.Spectrum,R(9,0,0),T(1,1,0,0,1),T(2,2,0,0,1));var r=g.Predict(Direction.Left);Assert.IsFalse(r.Changed);Assert.AreEqual(0,r.Board.At(new Cell(2,0)).ColorId);}
        [Test] public void SpectrumRedUnaffected(){var g=Fixture(FreeModes.Spectrum,R(1,4,0));var r=g.Predict(Direction.Left);Assert.AreEqual(BlockKind.Obstacle,r.Board.At(new Cell(0,0)).Kind);Assert.IsFalse(r.Events.Any(x=>x.Kind==TurnEventKind.TransformColor));}
        [TestCase(FreeModes.Flow)][TestCase(FreeModes.Cascade)][TestCase(FreeModes.Spectrum)][TestCase(FreeModes.Orders)]
        public void NoOpIsByteIdentical(string mode){var g=Fixture(mode,T(1,0,0,0,1));string before=Json(g.Snapshot());Assert.IsFalse(g.Swipe(Direction.Left).Changed);Assert.AreEqual(before,Json(g.Snapshot()));}
        [Test] public void TwoPairsScoreQuadratically(){var g=Fixture(FreeModes.Flow,T(1,0,0,0,1),T(2,1,0,0,2),T(3,0,1,1,1),T(4,1,1,1,2));Assert.AreEqual(400,g.Swipe(Direction.Left).PairScore);Assert.AreEqual(1,g.Streak);}
        [TestCase(0,100)][TestCase(3,400)][TestCase(4,500)][TestCase(8,500)] public void StreakMultiplierCapsAtFive(int streak,int expected){var s=Fixture(FreeModes.Flow,T(1,0,0,0,1),T(2,1,0,0,2)).Snapshot();s.streak=s.bestStreak=streak;s.moves=20;var g=GameSession.Restore(s);Assert.AreEqual(expected,g.Swipe(Direction.Left).PairScore);}
        [Test] public void ProductiveNoPairResetsStreak(){var s=Fixture(FreeModes.Flow,T(1,4,0,0,1)).Snapshot();s.streak=s.bestStreak=3;s.moves=4;var g=GameSession.Restore(s);g.Swipe(Direction.Left);Assert.AreEqual(0,g.Streak);}
        [Test] public void OrdersCompleteBothForBonusAndDoNotCarry(){var s=Fixture(FreeModes.Orders,T(1,0,0,0,1),T(2,1,0,0,2),T(3,0,1,1,1),T(4,1,1,1,2)).Snapshot();s.orders[0].progress=s.orders[1].progress=1;var g=GameSession.Restore(s);var t=g.Swipe(Direction.Left);Assert.AreEqual(2,t.OrdersCompleted);Assert.AreEqual(1200,t.OrderScore);Assert.AreEqual(0,g.Order(0).progress);Assert.AreEqual(0,g.Order(1).progress);Assert.AreNotEqual(g.Order(0).color,g.Order(1).color);}
        [Test] public void QueueAdvancesOncePerProductiveMove(){var g=Fixture(FreeModes.Flow,T(1,4,0,0,1));int first=g.Queue[0],second=g.Queue[1];var t=g.Swipe(Direction.Left);if(first==6)Assert.AreEqual(BlockKind.Obstacle,t.Spawn.ResultBlock.Kind);else{Assert.AreEqual(first/2,t.Spawn.ResultBlock.ColorId);Assert.AreEqual(first%2+1,t.Spawn.ResultBlock.Number);}Assert.AreEqual(second,g.Queue[0]);Assert.AreEqual(2,g.Queue.Count);}
        [Test] public void BagHasEighteenDocumentedTokens(){var g=GameSession.Start(FreeModes.Flow,4);var s=g.Snapshot();var all=s.tiles.Select(x=>x.color*2+x.number-1).Concat(s.queue.Where(x=>x!=6)).Concat(s.bag).ToArray();Assert.AreEqual(18,all.Length);for(int c=0;c<3;c++){Assert.AreEqual(4,all.Count(x=>x==c*2));Assert.AreEqual(2,all.Count(x=>x==c*2+1));}}
        [Test] public void EveryFlowOpeningOffersAPairFromTheOrdinaryBag()
        {
            for (int seed = -100; seed < 100; seed++)
            {
                var game = GameSession.Start(FreeModes.Flow, seed);
                Assert.IsTrue(game.TrySuggestMove(out var hint));
                Assert.GreaterOrEqual(hint.PairCount, 1, "seed " + seed);
                var snapshot = game.Snapshot();
                var tokens = snapshot.tiles.Select(t => t.color * 2 + t.number - 1)
                    .Concat(snapshot.queue).Concat(snapshot.bag).ToList();
                CollectionAssert.AreEquivalent(new[] { 0,0,0,0,1,1,2,2,2,2,3,3,4,4,4,4,5,5 }, tokens);
            }
        }

        [TestCase(FreeModes.Flow)][TestCase(FreeModes.Cascade)][TestCase(FreeModes.Spectrum)][TestCase(FreeModes.Orders)]
        public void SuggestionsMatchTheBestImmediateScoreAndLeaveEveryStreamUntouched(string mode)
        {
            var game = GameSession.Start(mode, 321);
            for (int step = 0; step < 20; step++)
            {
                if (game.Finished) break;
                var snapshot = game.Snapshot();
                string before = Json(snapshot);
                Assert.IsTrue(game.TrySuggestMove(out var hint));
                Assert.IsTrue(game.TrySuggestMove(out var repeat));
                Assert.AreEqual(hint.Direction, repeat.Direction);
                Assert.AreEqual(before, Json(game.Snapshot()));
                long best = Enum.GetValues(typeof(Direction)).Cast<Direction>()
                    .Max(d => GameSession.Restore(snapshot).Swipe(d).ScoreDelta);
                var turn = game.Swipe(hint.Direction);
                Assert.IsTrue(turn.Changed);
                Assert.AreEqual(best, hint.ScoreDelta);
                Assert.AreEqual(turn.ScoreDelta, hint.ScoreDelta);
                Assert.AreEqual(turn.Movement.PairCount, hint.PairCount);
            }
        }

        [Test] public void SuggestedScoreIncludesStreakAndBothCompletedOrders()
        {
            var snapshot = Fixture(FreeModes.Orders,
                T(1,0,0,0,1), T(2,1,0,0,2), T(3,0,1,1,1), T(4,1,1,1,2)).Snapshot();
            snapshot.streak = snapshot.bestStreak = snapshot.moves = 4;
            snapshot.orders[0].progress = snapshot.orders[1].progress = 1;
            var game = GameSession.Restore(snapshot);
            Assert.IsTrue(game.TrySuggestMove(out var hint));
            Assert.AreEqual(3200L, hint.ScoreDelta);
        }

        [Test] public void ZeroPointSuggestionAlignsAVisiblePairForTheFollowingTurn()
        {
            var game = Fixture(FreeModes.Flow, T(1,2,0,0,1), T(2,4,2,0,2), T(3,0,1,1,1));
            Assert.IsTrue(game.TrySuggestMove(out var hint));
            Assert.AreEqual(0, hint.ScoreDelta);
            var projected = game.Predict(hint.Direction).Board;
            Assert.AreEqual(1, new MoveEngine().Calculate(projected, Direction.Right).PairCount);
        }

        [Test] public void TerminalBoardHasNoSuggestion()
        {
            var snapshot = GameSession.Start(FreeModes.Flow, 17).Snapshot();
            snapshot.tiles.Clear();
            for (int y = 0; y < BoardState.Size; y++)
                for (int x = 0; x < BoardState.Size; x++)
                    snapshot.tiles.Add(R(1 + y * BoardState.Size + x, x, y));
            snapshot.finished = true;
            Assert.IsFalse(GameSession.Restore(snapshot).TrySuggestMove(out _));
        }
        [Test] public void CountersSaturateWithoutWrapping(){var s=Fixture(FreeModes.Flow,T(1,0,0,0,1),T(2,1,0,0,2)).Snapshot();s.score=long.MaxValue-10;s.moves=s.streak=s.bestStreak=long.MaxValue;var g=GameSession.Restore(s);g.Swipe(Direction.Left);Assert.AreEqual(long.MaxValue,g.Score);Assert.AreEqual(long.MaxValue,g.Moves);Assert.AreEqual(long.MaxValue,g.Streak);}
        [TestCase(FreeModes.Flow)][TestCase(FreeModes.Cascade)][TestCase(FreeModes.Spectrum)][TestCase(FreeModes.Orders)]
        public void LongSequenceAndResumeProduceIdenticalCommittedStates(string mode)
        {for(int seed=1;seed<=24;seed++){var g=GameSession.Start(mode,seed);var resumed=GameSession.Restore(g.Snapshot());for(int i=0;i<300&&!g.Finished;i++){Direction d=(Direction)((seed*7+i*13)%4);var a=g.Swipe(d);var b=resumed.Swipe(d);Assert.AreEqual(Json(g.Snapshot()),Json(resumed.Snapshot()));Assert.AreEqual(a.Changed,b.Changed);Assert.AreEqual(!g.HasLegalMove(),g.Finished);Assert.LessOrEqual(g.Board.Occupied().Count(),25);if(i%9==0)resumed=GameSession.Restore(resumed.Snapshot());}}}
        [Test] public void FullBoardWithMergeIsNotGameOver(){var list=new List<TileSnapshot>();for(int y=0;y<5;y++)for(int x=0;x<5;x++)list.Add(R(y*5+x+1,x,y));list[0]=T(1,0,0,0,1);list[1]=T(2,1,0,0,2);Assert.IsTrue(Fixture(FreeModes.Flow,list.ToArray()).HasLegalMove());}
        [Test] public void FullRedBoardIsTerminal(){var s=GameSession.Start(FreeModes.Flow,1).Snapshot();s.tiles.Clear();for(int y=0;y<5;y++)for(int x=0;x<5;x++)s.tiles.Add(R(y*5+x+1,x,y));s.finished=true;var g=GameSession.Restore(s);Assert.IsFalse(g.HasLegalMove());Assert.IsFalse(g.Swipe(Direction.Left).Changed);}
        [Test] public void RejectsNullEntriesAndLegacyIdentity(){var s=GameSession.Start(FreeModes.Flow,1).Snapshot();s.tiles[0]=null;Assert.Throws<ArgumentException>(()=>GameSession.Restore(s));s.mode="classic";Assert.Throws<SaveCompatibilityException>(()=>GameSession.Restore(s));}
        [Test] public void ArrivalPressureDecreasesWithCrowdingAndExistingReds()
        {
            Func<List<TileSnapshot>,BoardState> board=ts=>new BoardState(ts.Select(t=>new PlacedBlock(new Cell(t.x,t.y),t.red?Block.Obstacle(t.id):Block.Normal(t.id,t.color,t.number))));
            for(int occupied=0;occupied<25;occupied++)
            {
                var normals=new List<TileSnapshot>();for(int i=0;i<occupied;i++)normals.Add(T(i+1,i%5,i/5,0,1));
                int before=GameSession.RedArrivalChance(board(normals));
                normals.Add(T(occupied+1,occupied%5,occupied/5,0,1));
                int after=GameSession.RedArrivalChance(board(normals));Assert.LessOrEqual(after,before);
                if(occupied==6)Assert.AreEqual(57,before);
                for(int i=0;i<occupied;i++){normals[i]=R(i+1,i%5,i/5);int next=GameSession.RedArrivalChance(board(normals));Assert.LessOrEqual(next,after);after=next;}
            }
        }
        [TestCase(FreeModes.Cascade)]
        public void QueuedRedSpawnsIntactAndDoesNotReplaceSecondPreview(string mode)
        {
            var s=Fixture(mode,T(1,4,0,0,1)).Snapshot();s.queue[0]=6;s.queue[1]=3;
            var game=GameSession.Restore(s);var turn=game.Swipe(Direction.Left);
            Assert.AreEqual(BlockKind.Obstacle,turn.Spawn.ResultBlock.Kind);Assert.AreEqual(0,turn.Spawn.ResultBlock.Damage);
            Assert.AreEqual(2,game.Board.Occupied().Count());Assert.AreEqual(3,game.Queue[0]);
            Assert.IsTrue(game.HasLegalMove());Assert.AreEqual(2,game.Snapshot().arrivalProfile);
        }
        [Test] public void AdaptiveQueueCanDrawRedWithoutConsumingOrdinaryBag()
        {
            bool found=false;for(int seed=1;seed<=100;seed++){var s=GameSession.Start(FreeModes.Cascade,seed).Snapshot();if(!s.queue.Contains(6))continue;found=true;Assert.AreEqual(18,s.tiles.Count(x=>!x.red)+s.queue.Count(x=>x!=6)+s.bag.Count);}Assert.IsTrue(found);
        }
        [Test] public void MissingArrivalProfileUpgradesWithoutChangingOrdinaryPreview()
        {
            var s=Fixture(FreeModes.Flow,T(1,4,0,0,1)).Snapshot();s.arrivalProfile=0;s.queue=new List<int>{0,3};s.bag=new List<int>{2,4};
            var json=Newtonsoft.Json.Linq.JObject.Parse(Json(s));json.Remove("arrivalProfile");var legacy=GameSession.Restore(json.ToObject<RunSnapshot>());
            uint rng=legacy.Snapshot().bagRng;var turn=legacy.Swipe(Direction.Left);
            Assert.AreEqual(BlockKind.Normal,turn.Spawn.ResultBlock.Kind);CollectionAssert.AreEqual(new[]{3,2},legacy.Queue);
            Assert.AreEqual(rng,legacy.Snapshot().bagRng);Assert.AreEqual(2,legacy.Snapshot().arrivalProfile);
        }
        [Test] public void RejectsUnknownArrivalProfileAndLegacyRedPreview()
        {
            var s=GameSession.Start(FreeModes.Flow,1).Snapshot();s.arrivalProfile=3;Assert.Throws<SaveCompatibilityException>(()=>GameSession.Restore(s));
            s.arrivalProfile=0;s.queue[0]=6;Assert.Throws<ArgumentException>(()=>GameSession.Restore(s));
        }
        [TestCase(FreeModes.Flow)][TestCase(FreeModes.Spectrum)][TestCase(FreeModes.Orders)]
        public void OtherModesNeverDrawRedAndPairsDoNotDamageIt(string mode)
        {
            var game=Fixture(mode,T(1,0,0,0,1),T(2,1,0,0,2),R(3,0,1),T(4,0,2,1,1),T(5,1,2,1,2));
            var turn=game.Swipe(Direction.Left);Assert.AreEqual(0,turn.RedScore);Assert.AreEqual(0,turn.Movement.Destroyed);
            Assert.IsFalse(turn.Movement.Events.Any(e=>e.Kind==TurnEventKind.DamageObstacle||e.Kind==TurnEventKind.DestroyObstacle));
            Assert.AreEqual(0,turn.Board.At(new Cell(0,1)).Damage);
            for(int seed=1;seed<=100;seed++){var g=GameSession.Start(mode,seed);for(int i=0;i<100&&!g.Finished;i++){Assert.IsFalse(g.Queue.Contains(6));var t=g.Swipe((Direction)(i%4));if(t.Spawn!=null)Assert.AreEqual(BlockKind.Normal,t.Spawn.ResultBlock.Kind);}}
        }
        [TestCase(0)][TestCase(1)] public void ContinuedCascadeEnablesHigherArrivalChance(int profile)
        {
            int reds=0;for(int seed=1;seed<=100;seed++){
                var old=GameSession.Start(FreeModes.Cascade,seed).Snapshot();old.arrivalProfile=profile;old.queue=new List<int>{0,1};old.score=1234;
                var g=GameSession.Restore(old);Assert.AreEqual(Json(old.tiles),Json(g.Snapshot().tiles));Assert.AreEqual(1234,g.Score);CollectionAssert.AreEqual(new[]{0,1},g.Queue);
                Assert.AreEqual(27,GameSession.RedArrivalChance(g.Board));
                for(int i=0;i<12&&!g.Finished;i++){var d=Enum.GetValues(typeof(Direction)).Cast<Direction>().First(gd=>g.Predict(gd).Changed);var t=g.Swipe(d);if(t.Spawn.ResultBlock.Kind==BlockKind.Obstacle)reds++;}
                Assert.AreEqual(2,g.Snapshot().arrivalProfile);
            }Assert.Greater(reds,100,"Seed sweep should produce frequent red arrivals, including upgraded runs.");
        }
        [TestCase(FreeModes.Flow)][TestCase(FreeModes.Spectrum)][TestCase(FreeModes.Orders)]
        public void OldRedPreviewIsReplacedOnceOutsideCascade(string mode)
        {
            var old=GameSession.Start(mode,8).Snapshot();old.arrivalProfile=1;old.queue=new List<int>{6,3};old.score=4321;old.tiles.Add(R(100,4,4,1));
            old.tiles.RemoveAll(t=>t.id!=100&&t.x==4&&t.y==4);
            var game=GameSession.Restore(old);Assert.IsFalse(game.Queue.Contains(6));Assert.AreEqual(3,game.Queue[1]);Assert.AreEqual(4321,game.Score);Assert.AreEqual(old.runId,game.RunId);
            Assert.AreEqual(0,game.Board.At(new Cell(4,4)).Damage);Assert.AreEqual(6,old.queue[0]);Assert.AreEqual(Json(game.Snapshot()),Json(GameSession.Restore(game.Snapshot()).Snapshot()));
        }
        [Test] public void SpectrumStartChoosesAllFourGapsAndResumeKeepsGap()
        {
            var gaps=new HashSet<int>();for(int seed=0;seed<128;seed++){var game=GameSession.Start(FreeModes.Spectrum,seed);int gap=game.SpectrumBoundary;gaps.Add(gap);Assert.AreEqual(gap,GameSession.Start(FreeModes.Spectrum,seed).SpectrumBoundary);
                for(int i=0;i<20&&!game.Finished;i++){game.Swipe((Direction)(i%4));game=GameSession.Restore(game.Snapshot());Assert.AreEqual(gap,game.SpectrumBoundary);}}
            CollectionAssert.AreEquivalent(new[]{1,2,3,4},gaps);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void EverySpectrumGapTransformsOnlyActualCrossings(int gap)
        {
            foreach(bool reverse in new[]{false,true})foreach(Direction direction in new[]{Direction.Left,Direction.Right}){
                var s=Fixture(FreeModes.Spectrum,T(1,direction==Direction.Left?gap:gap-1,0,0,1)).Snapshot();s.spectrumBoundary=gap;s.reverse=reverse;
                var result=GameSession.Restore(s).Predict(direction);Assert.AreEqual(reverse?2:1,result.Board.Occupied().Single().Block.ColorId);Assert.AreEqual(1,result.Events.Count(e=>e.Kind==TurnEventKind.TransformColor));
            }
            var tiles=new List<TileSnapshot>();for(int x=0;x<gap-1;x++)tiles.Add(R(x+10,x,0));tiles.Add(T(1,gap-1,0,2,1));tiles.Add(T(2,gap,0,0,1));
            var denied=Fixture(FreeModes.Spectrum,tiles.ToArray()).Snapshot();denied.spectrumBoundary=gap;var g=GameSession.Restore(denied);Assert.IsFalse(g.Predict(Direction.Left).Changed);
        }
        [Test] public void MissingSpectrumGapRetainsPreviousFixedLine()
        {
            var json=Newtonsoft.Json.Linq.JObject.Parse(Json(GameSession.Start(FreeModes.Spectrum,91).Snapshot()));json.Remove("spectrumBoundary");Assert.AreEqual(2,GameSession.Restore(json.ToObject<RunSnapshot>()).SpectrumBoundary);
        }
        [TestCase(0)][TestCase(5)]public void RejectsGapOutsideBoard(int gap){var s=GameSession.Start(FreeModes.Spectrum,1).Snapshot();s.spectrumBoundary=gap;Assert.Throws<ArgumentException>(()=>GameSession.Restore(s));}
        [Test] public void RepeatedOrderReplenishmentDoesNotFinishOrConsumeExtraPreview()
        {
            var game=GameSession.Start(FreeModes.Orders,818);
            for(int i=0;i<256;i++)
            {
                var s=game.Snapshot();int a=s.orders[0].color,b=s.orders[1].color;
                s.tiles=new List<TileSnapshot>{T(1,0,0,a,1),T(2,1,0,a,2),T(3,0,1,b,1),T(4,1,1,b,2)};s.orders[0].progress=s.orders[1].progress=1;
                game=GameSession.Restore(s);int next=game.Queue[1];var turn=game.Swipe(Direction.Left);
                Assert.AreEqual(2,turn.OrdersCompleted);Assert.AreEqual(1,game.Board.Occupied().Count());Assert.AreEqual(next,game.Queue[0]);Assert.IsFalse(game.Finished);Assert.AreEqual(0,game.Order(0).progress);Assert.AreNotEqual(game.Order(0).color,game.Order(1).color);
            }
            Assert.AreEqual(512,game.Snapshot().totalOrders);
        }
    }
    public class EndlessPersistenceTests
    {
        string dir;
        [SetUp]public void Setup(){dir=Path.Combine(Path.GetTempPath(),"redcub-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);}
        [TearDown]public void Cleanup(){Directory.Delete(dir,true);}
        [Test]public void FourSlotsAreIndependent(){var r=new SessionFileStore(dir);var ids=new Dictionary<string,string>();foreach(var mode in FreeModes.All){var s=GameSession.Start(mode,19).Snapshot();ids[mode]=s.runId;r.Save(s);}foreach(var mode in FreeModes.All){Assert.AreEqual(SaveLoadResult.Loaded,r.Load(mode,out var s));Assert.AreEqual(ids[mode],s.runId);}}
        [Test]public void InvalidPrimaryFallsBackToLastGoodSnapshot(){var r=new SessionFileStore(dir);var g=GameSession.Start(FreeModes.Flow,1);r.Save(g.Snapshot());var first=JsonConvert.SerializeObject(g.Snapshot());g.Swipe(Direction.Left);r.Save(g.Snapshot());File.WriteAllText(Path.Combine(dir,"sessions",FreeModes.Flow+".json"),"broken");Assert.AreEqual(SaveLoadResult.Recovered,r.Load(FreeModes.Flow,out var s));Assert.AreEqual(first,JsonConvert.SerializeObject(s));}
        [Test]public void TemporaryFileIsNeverACommittedRun(){Directory.CreateDirectory(Path.Combine(dir,"sessions"));File.WriteAllText(Path.Combine(dir,"sessions",FreeModes.Flow+".json.tmp"),"partial");Assert.AreEqual(SaveLoadResult.None,new SessionFileStore(dir).Load(FreeModes.Flow,out _));}
        [Test]public void LegacyDataCopiedAndNeverInterpreted(){File.WriteAllText(Path.Combine(dir,"session.json"),"old-user-data");var r=new SessionFileStore(dir);Assert.AreEqual("old-user-data",File.ReadAllText(Path.Combine(dir,"technical-backup","legacy-session.json")));Assert.AreEqual("old-user-data",File.ReadAllText(Path.Combine(dir,"session.json")));Assert.AreEqual(SaveLoadResult.None,r.Load(FreeModes.Flow,out _));}
        [Test]public void RecordsAreRepairedFromCommittedSlot(){var r=new SessionFileStore(dir);var s=GameSession.Start(FreeModes.Flow,1).Snapshot();s.score=1200;s.moves=3;r.Save(s);File.Delete(Path.Combine(dir,"records-endless.json"));var again=new SessionFileStore(dir);Assert.AreEqual(1200,again.Record(FreeModes.Flow).score);}
        [Test]public void LowerScoreCannotEraseRecord(){var r=new SessionFileStore(dir);var s=GameSession.Start(FreeModes.Flow,1).Snapshot();s.score=900;s.moves=3;r.Save(s);r.Save(GameSession.Start(FreeModes.Flow,2).Snapshot());Assert.AreEqual(900,new SessionFileStore(dir).Record(FreeModes.Flow).score);}
        [Test]public void DebugRunDoesNotWriteSlotOrRecord(){var r=new SessionFileStore(dir);r.Save(GameSession.Start(FreeModes.Flow,1,true).Snapshot());Assert.AreEqual(SaveLoadResult.None,r.Load(FreeModes.Flow,out _));Assert.IsFalse(r.Record(FreeModes.Flow).hasResult);}
        [Test]public void ReplacementBacksUpOnlySelectedSlot(){var r=new SessionFileStore(dir);foreach(var m in FreeModes.All)r.Save(GameSession.Start(m,1).Snapshot());string other=File.ReadAllText(Path.Combine(dir,"sessions",FreeModes.Orders+".json"));r.BackupBeforeReplacement(FreeModes.Flow);r.Save(GameSession.Start(FreeModes.Flow,2).Snapshot());Assert.AreEqual(other,File.ReadAllText(Path.Combine(dir,"sessions",FreeModes.Orders+".json")));Assert.IsTrue(Directory.GetFiles(Path.Combine(dir,"technical-backup"),FreeModes.Flow+".json",SearchOption.AllDirectories).Length==1);}
        [Test]public void FinishedRunCountIsIdempotent(){var r=new SessionFileStore(dir);var s=GameSession.Start(FreeModes.Flow,1).Snapshot();s.tiles.Clear();for(int y=0;y<5;y++)for(int x=0;x<5;x++)s.tiles.Add(new TileSnapshot{id=y*5+x+1,x=x,y=y,red=true});s.finished=true;s.moves=10;r.Save(s);r.Save(s);Assert.AreEqual(1,new SessionFileStore(dir).Record(FreeModes.Flow).finishedRuns);}
    }
}
