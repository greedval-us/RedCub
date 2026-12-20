using System;
using System.IO;
using NUnit.Framework;
using RedCub.Application;
using RedCub.Infrastructure;
using RedCub.Domain;

namespace RedCub.Tests
{
    public class CloudProgressTests
    {
        [Test]
        public void RestoreSlotsWithoutReplacingActiveGame()
        {
            var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            var a=new SessionFileStore(Path.Combine(root,"a"));
            var b=new SessionFileStore(Path.Combine(root,"b"));
            foreach(string mode in FreeModes.All)
            {
                var game=GameSession.Start(mode,42);
                foreach(Direction d in Enum.GetValues(typeof(Direction))) if(game.Swipe(d).Changed) break;
                Assert.Greater(game.Moves,0);
                a.Save(game.Snapshot());
            }
            string first=a.MergeCloud("","",true,out _);
            b.MergeCloud(first,"",false,out _);
            Assert.AreEqual(SaveLoadResult.None,b.Load(FreeModes.Flow,out _));
            string second=b.MergeCloud(first,"",true,out bool restored);
            Assert.IsTrue(restored);
            Assert.AreEqual(first,second);
            foreach(string mode in FreeModes.All)
            {
                a.Load(mode,out var old);
                b.Load(mode,out var copy);
                Assert.AreEqual(old.runId,copy.runId);
                Assert.AreEqual(old.moves,GameSession.Restore(copy).Moves);
                Assert.IsTrue(b.Record(mode).hasResult);
            }
            b.Load(FreeModes.Cascade,out var run);
            var next=GameSession.Restore(run);
            foreach(Direction d in Enum.GetValues(typeof(Direction))) if(next.Swipe(d).Changed) break;
            b.Save(next.Snapshot());
            string advanced=b.MergeCloud(first,"",true,out _);
            Assert.AreEqual(advanced,a.MergeCloud(first,advanced,true,out _));
            Assert.AreEqual(advanced,a.MergeCloud(advanced,first,true,out bool changed));
            Assert.IsFalse(changed);
            Assert.Throws<InvalidDataException>(()=>a.MergeCloud(first,"{\"version\":99}",true,out _));
            a.Load(FreeModes.Cascade,out var kept);
            Assert.AreEqual(next.Moves,kept.moves);
        }
    }
}
