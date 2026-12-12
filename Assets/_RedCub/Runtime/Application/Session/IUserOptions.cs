using System;
namespace RedCub.Application
{
    public interface IUserOptions
    {
        bool Sound{get;set;}bool ReducedMotion{get;set;}string LastMode{get;set;}
        bool HasSeen(string key);void MarkSeen(string key);event Action Changed;
    }
    public interface IFlushableUserOptions
    {
        void Flush();
    }
    public enum SaveLoadResult { None, Loaded, Recovered, Invalid, Incompatible, ReadError }
    [Serializable] public sealed class ModeRecord
    {
        public string mode;public long score,bestPairs,bestStreak,bestRed,totalOrders,longestMoves,finishedRuns;
        public bool hasResult;
    }
    public interface IRunRepository
    {
        SaveLoadResult Load(string mode,out RunSnapshot snapshot);
        void Save(RunSnapshot snapshot);
        ModeRecord Record(string mode);
        void BackupBeforeReplacement(string mode);
    }
    public interface IQueuedRunRepository : IRunRepository
    {
        // Takes ownership of the detached snapshot. Flush completes all accepted writes or throws.
        void QueueSave(RunSnapshot snapshot);
        void Flush();
        Exception TakeSaveError();
    }
    public sealed class RunCoordinator
    {
        private readonly IRunRepository repository;private readonly IUserOptions options;private readonly Func<int> seed;
        private readonly IQueuedRunRepository queued;
        private RedCub.Domain.BoardState submittedBoard;
        public GameSession Session{get;private set;}public event Action Changed;
        public SaveLoadResult LastLoad{get;private set;}
        public RunCoordinator(IRunRepository repository,IUserOptions options,Func<int> seed)
        {this.repository=repository;this.options=options;this.seed=seed;queued=repository as IQueuedRunRepository;}
        public bool HasSaved(string mode){var r=repository.Load(mode,out var s);return (r==SaveLoadResult.Loaded||r==SaveLoadResult.Recovered)&&!s.finished;}
        public ModeRecord Record(string mode)=>repository.Record(mode);
        public bool Open(string mode,bool replace=false)
        {
            if(!FreeModes.Contains(mode))throw new ArgumentException("Unsupported mode.");
            queued?.Flush();
            LastLoad=repository.Load(mode,out var snapshot);
            if(!replace&&(LastLoad==SaveLoadResult.Incompatible||LastLoad==SaveLoadResult.Invalid||LastLoad==SaveLoadResult.ReadError))return false;
            int nextSeed=0;
            if(replace||snapshot==null||snapshot.finished){nextSeed=seed();if(snapshot!=null&&nextSeed==snapshot.seed)nextSeed=unchecked(nextSeed+1);}
            if(replace)repository.BackupBeforeReplacement(mode);
            var next=!replace&&snapshot!=null&&!snapshot.finished?GameSession.Restore(snapshot):GameSession.Start(mode,nextSeed);
            repository.Save(next.Snapshot());
            Session=next;submittedBoard=next.Board;options.LastMode=mode;Changed?.Invoke();return true;
        }
        public SessionTurn Swipe(RedCub.Domain.Direction direction)
        {
            if(Session==null)throw new InvalidOperationException("No active run.");var turn=Session.Swipe(direction);
            if(turn.Changed)
            {
                var snapshot=Session.Snapshot();
                if(queued==null)repository.Save(snapshot);
                else queued.QueueSave(snapshot);
                submittedBoard=Session.Board;
                Changed?.Invoke();
            }
            return turn;
        }
        public Exception TakeSaveError()=>queued?.TakeSaveError();
        public void Save()
        {
            if(Session!=null)
            {
                if(queued!=null&&ReferenceEquals(submittedBoard,Session.Board))queued.Flush();
                else
                {
                    repository.Save(Session.Snapshot());
                    submittedBoard=Session.Board;
                }
            }
            (options as IFlushableUserOptions)?.Flush();
        }
    }
}
