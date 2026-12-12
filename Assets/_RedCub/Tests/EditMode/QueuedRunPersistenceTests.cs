using System;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using RedCub.Application;
using RedCub.Domain;
using RedCub.Infrastructure;

namespace RedCub.Tests
{
    public class QueuedRunPersistenceTests
    {
        private sealed class Options : IUserOptions
        {
            public bool Sound { get; set; }
            public bool ReducedMotion { get; set; }
            public string LastMode { get; set; } = FreeModes.Flow;
            public bool HasSeen(string key) => true;
            public void MarkSeen(string key) { }
            public event Action Changed { add { } remove { } }
        }

        private sealed class ImmediateRepository : IRunRepository
        {
            private readonly IRunRepository inner;
            public bool RejectWrites;
            public int Writes;

            public ImmediateRepository(IRunRepository inner) => this.inner = inner;
            public SaveLoadResult Load(string mode, out RunSnapshot snapshot) => inner.Load(mode, out snapshot);
            public ModeRecord Record(string mode) => inner.Record(mode);
            public void BackupBeforeReplacement(string mode) => inner.BackupBeforeReplacement(mode);
            public void Save(RunSnapshot snapshot)
            {
                if (RejectWrites) throw new IOException("Simulated synchronous write failure.");
                inner.Save(snapshot);
                Writes++;
            }
        }

        private string directory;
        private SessionFileStore store;
        private RunCoordinator runs;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "rcq-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            store = new SessionFileStore(directory);
            runs = new RunCoordinator(store, new Options(), () => 147);
            Assert.IsTrue(runs.Open(FreeModes.Flow));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string blockedPath in new[] { SlotPath + ".tmp", RecordsPath + ".tmp" })
                if (Directory.Exists(blockedPath)) Directory.Delete(blockedPath);
            store.Flush();
            Directory.Delete(directory, true);
        }

        private string SlotPath => Path.Combine(directory, "sessions", FreeModes.Flow + ".json");
        private string RecordsPath => Path.Combine(directory, "records-endless.json");

        private Direction PairDirection() => Enum.GetValues(typeof(Direction)).Cast<Direction>()
            .First(direction => runs.Session.Predict(direction).PairCount > 0);

        [Test]
        public void SynchronousRepositoryCommitsOnSwipeAndFailedOpenKeepsCurrentSession()
        {
            var immediate = new ImmediateRepository(store);
            var options = new Options();
            var coordinator = new RunCoordinator(immediate, options, () => 119);
            coordinator.Open(FreeModes.Flow);
            Assert.IsTrue(coordinator.Swipe(PairDirection()).Changed);
            Assert.AreEqual(2, immediate.Writes);
            var current = coordinator.Session;
            Assert.AreEqual(SaveLoadResult.Loaded, store.Load(FreeModes.Flow, out var saved));
            Assert.AreEqual(current.Score, saved.score);

            immediate.RejectWrites = true;
            Assert.Throws<IOException>(() => coordinator.Open(FreeModes.Cascade));
            Assert.AreSame(current, coordinator.Session);
            Assert.AreEqual(FreeModes.Flow, options.LastMode);
        }

        [Test]
        public void FailedWriteLeavesSwipePlayableAndPreventsReplacementUntilSaved()
        {
            Directory.CreateDirectory(SlotPath + ".tmp");
            var original = runs.Session.RunId;
            Assert.IsTrue(runs.Swipe(PairDirection()).Changed);
            long score = runs.Session.Score;
            Assert.Greater(score, 0);
            Assert.AreEqual(score, runs.Record(FreeModes.Flow).score);
            Assert.IsTrue(SpinWait.SpinUntil(() => runs.TakeSaveError() != null, 5000));
            Assert.IsNull(runs.TakeSaveError());
            Assert.Throws<IOException>(() => runs.Open(FreeModes.Flow, true));
            Assert.AreEqual(original, runs.Session.RunId);
            Assert.IsFalse(Directory.Exists(Path.Combine(directory, "technical-backup")));

            Directory.Delete(SlotPath + ".tmp");
            runs.Save();
            var reader = new SessionFileStore(directory);
            Assert.AreEqual(SaveLoadResult.Loaded, reader.Load(FreeModes.Flow, out var disk));
            Assert.AreEqual(original, disk.runId);
            Assert.AreEqual(score, disk.score);
            Assert.AreEqual(score, reader.Record(FreeModes.Flow).score);
        }

        [Test]
        public void RetriedRecordsWriteKeepsPreviousSlotBackup()
        {
            string initial = File.ReadAllText(SlotPath);
            Directory.CreateDirectory(RecordsPath + ".tmp");
            runs.Swipe(PairDirection());
            Assert.IsTrue(SpinWait.SpinUntil(() => runs.TakeSaveError() != null, 5000));
            Assert.AreEqual(initial, File.ReadAllText(SlotPath + ".bak"));
            Assert.IsFalse(File.Exists(RecordsPath));
            Directory.Delete(RecordsPath + ".tmp");
            runs.Save();
            Assert.IsTrue(File.Exists(RecordsPath));
            Assert.AreEqual(initial, File.ReadAllText(SlotPath + ".bak"));
            Assert.AreEqual(runs.Session.Score, new SessionFileStore(directory).Record(FreeModes.Flow).score);
        }

        [Test]
        public void ReplacementBacksUpLatestRapidSwipeAndRetainsRecord()
        {
            runs.Swipe(PairDirection());
            for (int i = 0; i < 12 && !runs.Session.Finished; i++)
            {
                var direction = Enum.GetValues(typeof(Direction)).Cast<Direction>()
                    .First(d => runs.Session.Predict(d).Changed);
                runs.Swipe(direction);
            }
            var previous = runs.Session.Snapshot();
            Assert.IsTrue(runs.Open(FreeModes.Flow, true));
            Assert.AreNotEqual(previous.runId, runs.Session.RunId);
            var backup = Directory.GetFiles(Path.Combine(directory, "technical-backup"),
                FreeModes.Flow + ".json", SearchOption.AllDirectories).Single();
            var backedUp = new AtomicJson<RunSnapshot>(backup, GameSession.Validate);
            Assert.AreEqual(SaveLoadResult.Loaded, backedUp.Load(out var old));
            Assert.AreEqual(previous.runId, old.runId);
            Assert.AreEqual(previous.moves, old.moves);
            Assert.AreEqual(previous.score, old.score);
            var reader = new SessionFileStore(directory);
            reader.Load(FreeModes.Flow, out var current);
            Assert.AreEqual(runs.Session.RunId, current.runId);
            Assert.AreEqual(previous.score, reader.Record(FreeModes.Flow).score);
        }

        [Test]
        public void TerminalRecordSurvivesImmediateNextRunExactlyOnce()
        {
            var finished = runs.Session.Snapshot();
            finished.tiles.Clear();
            for (int cell = 0; cell < 25; cell++)
                finished.tiles.Add(new TileSnapshot { id = cell + 1, x = cell % 5, y = cell / 5, red = true });
            finished.finished = true;
            finished.moves = 30;
            finished.score = 1800;
            store.QueueSave(finished);
            store.QueueSave(GameSession.Restore(finished).Snapshot());
            var next = GameSession.Start(FreeModes.Flow, 903).Snapshot();
            store.QueueSave(next);
            Assert.AreEqual(1, store.Record(FreeModes.Flow).finishedRuns);
            store.Flush();
            var reader = new SessionFileStore(directory);
            reader.Load(FreeModes.Flow, out var current);
            Assert.AreEqual(next.runId, current.runId);
            Assert.AreEqual(1, reader.Record(FreeModes.Flow).finishedRuns);
            Assert.AreEqual(1800, reader.Record(FreeModes.Flow).score);
        }
    }
}
