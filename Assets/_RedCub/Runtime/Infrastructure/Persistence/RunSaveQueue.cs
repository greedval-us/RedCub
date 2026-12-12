using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using RedCub.Application;

namespace RedCub.Infrastructure
{
    internal sealed class RunSaveQueue
    {
        private readonly Action<RunSnapshot> commit;
        private readonly LinkedList<RunSnapshot> pending = new LinkedList<RunSnapshot>();
        private bool writing;
        private Exception failure;
        private Exception unreportedFailure;

        public RunSaveQueue(Action<RunSnapshot> commit) => this.commit = commit;

        public void Enqueue(RunSnapshot snapshot)
        {
            lock (pending)
            {
                var last = pending.Last;
                // Each turn includes the entire run and its cumulative records.
                // Completed runs and different runs retain their own commits.
                if (last != null && !last.Value.finished && last.Value.runId == snapshot.runId &&
                    last.Value.mode == snapshot.mode && last.Value.moves <= snapshot.moves)
                    last.Value = snapshot;
                else
                    pending.AddLast(snapshot);
                StartWriter();
            }
        }

        public void Flush()
        {
            lock (pending)
            {
                StartWriter();
                while (writing) Monitor.Wait(pending);
                if (failure != null)
                    throw new IOException("Could not finish writing the saved game.", failure);
            }
        }

        public Exception TakeFailure() => Interlocked.Exchange(ref unreportedFailure, null);

        private void StartWriter()
        {
            if (writing || pending.Count == 0) return;
            writing = true;
            try
            {
                if (!ThreadPool.QueueUserWorkItem(Drain))
                    throw new IOException("The save worker could not start.");
            }
            catch (Exception error) { StopWithError(error); }
        }

        private void Drain(object unused)
        {
            while (true)
            {
                RunSnapshot snapshot;
                lock (pending)
                {
                    if (pending.Count == 0)
                    {
                        failure = null;
                        writing = false;
                        Monitor.PulseAll(pending);
                        return;
                    }
                    snapshot = pending.First.Value;
                    pending.RemoveFirst();
                }
                try { commit(snapshot); }
                catch (Exception error)
                {
                    lock (pending)
                    {
                        pending.AddFirst(snapshot);
                        StopWithError(error);
                    }
                    return;
                }
            }
        }

        private void StopWithError(Exception error)
        {
            failure = error;
            Interlocked.Exchange(ref unreportedFailure, error);
            writing = false;
            Monitor.PulseAll(pending);
        }
    }
}
