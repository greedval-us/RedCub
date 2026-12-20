using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using Newtonsoft.Json;
using RedCub.Application;

namespace RedCub.Infrastructure
{
    // The prior checksum/flush/atomic-replace approach is retained and extended to four slots.
    public sealed class AtomicJson<T> where T:class
    {
        [Serializable] private sealed class Envelope{public int format=1;public string payload,checksum;}
        public string PathName{get;}
        private readonly Action<T> validate;
        private static readonly JsonSerializerSettings Settings=new JsonSerializerSettings{Culture=CultureInfo.InvariantCulture,TypeNameHandling=TypeNameHandling.None,MissingMemberHandling=MissingMemberHandling.Error,MaxDepth=32};
        public AtomicJson(string path,Action<T> validator){PathName=path;validate=validator;}
        private static string Hash(string text){using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));}
        private T Read(string path)
        {
            if(new FileInfo(path).Length>8*1024*1024)throw new InvalidDataException("Save exceeds safety bound.");
            var envelope=JsonConvert.DeserializeObject<Envelope>(File.ReadAllText(path,Encoding.UTF8),Settings);
            if(envelope!=null&&envelope.format!=1)throw new SaveCompatibilityException("Envelope version differs.");
            if(envelope?.payload==null||envelope.checksum!=Hash(envelope.payload))throw new InvalidDataException("Checksum mismatch.");
            var data=JsonConvert.DeserializeObject<T>(envelope.payload,Settings);validate(data);return data;
        }
        public SaveLoadResult Load(out T value)
        {
            value=null;bool exists=false,io=false;
            foreach(var file in new[]{PathName,PathName+".bak"})
            {
                if(!File.Exists(file))continue;exists=true;
                try{value=Read(file);return file==PathName?SaveLoadResult.Loaded:SaveLoadResult.Recovered;}
                catch(SaveCompatibilityException){return SaveLoadResult.Incompatible;}
                catch(InvalidDataException){}catch(JsonException){}catch(ArgumentException){}catch(InvalidOperationException){}catch(IOException){io=true;}catch(UnauthorizedAccessException){io=true;}
            }
            return !exists?SaveLoadResult.None:io?SaveLoadResult.ReadError:SaveLoadResult.Invalid;
        }
        public void Save(T value)
        {
            validate(value);string payload=JsonConvert.SerializeObject(value,Formatting.None,Settings);string envelope=JsonConvert.SerializeObject(new Envelope{payload=payload,checksum=Hash(payload)},Settings);
            byte[] bytes=Encoding.UTF8.GetBytes(envelope);if(bytes.Length>8*1024*1024)throw new InvalidDataException("Save exceeds safety bound.");
            Directory.CreateDirectory(Path.GetDirectoryName(PathName));string temp=PathName+".tmp";
            using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(!File.Exists(PathName)){File.Move(temp,PathName);return;}
            bool good=true;try{Read(PathName);}catch(Exception e)when(e is IOException||e is JsonException||e is ArgumentException||e is InvalidOperationException||e is SaveCompatibilityException){good=false;}
            File.Replace(temp,PathName,good?PathName+".bak":null,true);
        }
    }
    public sealed class SessionFileStore:IQueuedRunRepository
    {
        [Serializable] public sealed class RecordsData
        {public int schema=4;public string rules=FreeModes.Rules;public List<ModeRecord> modes=new List<ModeRecord>();public List<string> completedRunIds=new List<string>();}
        private readonly string root;private readonly Dictionary<string,AtomicJson<RunSnapshot>> slots=new Dictionary<string,AtomicJson<RunSnapshot>>();
        private readonly AtomicJson<RecordsData> recordFile;private RecordsData records;
        private readonly object foreground = new object();
        private readonly RecordsData visibleRecords;
        private readonly RunSaveQueue writes;
        private bool recordsDirty;
        private RunSnapshot slotAwaitingRecords;
        public SessionFileStore(string directory)
        {
            root=directory;Directory.CreateDirectory(root);BackupLegacy();
            foreach(var mode in FreeModes.All){string id=mode;slots.Add(id,new AtomicJson<RunSnapshot>(Path.Combine(root,"sessions",id+".json"),s=>{GameSession.Restore(s);if(s.mode!=id||s.debug)throw new SaveCompatibilityException("Slot identity mismatch or debug run.");}));}
            recordFile=new AtomicJson<RecordsData>(Path.Combine(root,"records-endless.json"),ValidateRecords);
            var result=recordFile.Load(out records);
            if(result==SaveLoadResult.ReadError)throw new IOException("Existing records cannot be read; refusing to replace them.");
            if(records==null){if(result!=SaveLoadResult.None)BackupFile(recordFile.PathName,"incompatible-records");records=new RecordsData();foreach(var id in FreeModes.All)records.modes.Add(new ModeRecord{mode=id});}
            // Recover an interrupted records write from all valid committed slots, without counting twice.
            foreach(var mode in FreeModes.All){slots[mode].Load(out var snapshot);if(snapshot!=null)MergeDurably(snapshot);}
            visibleRecords = new RecordsData { completedRunIds = new List<string>(records.completedRunIds) };
            foreach (var record in records.modes) visibleRecords.modes.Add(CopyRecord(record));
            writes = new RunSaveQueue(Commit);
        }
        private static void ValidateRecords(RecordsData d)
        {
            if(d==null||d.schema!=4||d.rules!=FreeModes.Rules)throw new SaveCompatibilityException("Records use other rules.");
            if(d.modes==null||d.modes.Count!=4||d.completedRunIds==null)throw new ArgumentException("Invalid record data.");
            var modes=new HashSet<string>();foreach(var r in d.modes)if(r==null||!FreeModes.Contains(r.mode)||!modes.Add(r.mode)||r.score<0||r.bestPairs<0||r.bestPairs>12||r.bestStreak<0||r.bestRed<0||r.bestRed>25||r.totalOrders<0||r.longestMoves<0||r.finishedRuns<0)throw new ArgumentException("Invalid record.");
            var ids=new HashSet<string>();foreach(var id in d.completedRunIds)if(!Guid.TryParseExact(id,"N",out _)||!ids.Add(id))throw new ArgumentException("Invalid completion ledger.");
        }
        public SaveLoadResult Load(string mode,out RunSnapshot snapshot)
        {
            if(!slots.TryGetValue(mode,out var file))throw new ArgumentException("Unsupported mode.");
            lock (foreground)
            {
                try { writes.Flush(); }
                catch (IOException) { snapshot=null; return SaveLoadResult.ReadError; }
                var result=file.Load(out snapshot);
                if(snapshot!=null){MergeDurably(snapshot);MergeInto(visibleRecords,snapshot);}
                return result;
            }
        }
        public void Save(RunSnapshot snapshot)
        {
            if(snapshot.debug)return;
            lock (foreground)
            {
                writes.Flush();
                Commit(snapshot);
                MergeInto(visibleRecords, snapshot);
            }
        }
        public void QueueSave(RunSnapshot snapshot)
        {
            if(snapshot.debug)return;
            lock (foreground)
            {
                MergeInto(visibleRecords,snapshot);
                writes.Enqueue(snapshot);
            }
        }
        public void Flush() { lock (foreground) writes.Flush(); }
        public Exception TakeSaveError() => writes.TakeFailure();
        private void Commit(RunSnapshot snapshot)
        {
            // A retry of the records write must preserve the previous slot backup.
            if (!ReferenceEquals(slotAwaitingRecords, snapshot))
            {
                if (recordsDirty) WriteDirtyRecords();
                slots[snapshot.mode].Save(snapshot);
                slotAwaitingRecords = snapshot;
            }
            MergeDurably(snapshot);
            slotAwaitingRecords = null;
        }
        public ModeRecord Record(string mode)
        {lock(foreground)return CopyRecord(Find(visibleRecords,mode));}
        private static ModeRecord CopyRecord(ModeRecord r)
        {return new ModeRecord{mode=r.mode,score=r.score,bestPairs=r.bestPairs,bestStreak=r.bestStreak,bestRed=r.bestRed,totalOrders=r.totalOrders,longestMoves=r.longestMoves,finishedRuns=r.finishedRuns,hasResult=r.hasResult};}
        private static ModeRecord Find(RecordsData data,string mode){foreach(var r in data.modes)if(r.mode==mode)return r;throw new ArgumentException("Unsupported mode.");}
        private void MergeDurably(RunSnapshot snapshot)
        {
            recordsDirty |= MergeInto(records,snapshot);
            if(recordsDirty) WriteDirtyRecords();
        }
        private void WriteDirtyRecords()
        {
            recordFile.Save(records);
            recordsDirty=false;
        }
        private static bool MergeInto(RecordsData target,RunSnapshot s)
        {
            var r=Find(target,s.mode);bool changed=!r.hasResult&&s.moves>0||s.score>r.score||s.bestPairs>r.bestPairs||s.bestStreak>r.bestStreak||s.bestRed>r.bestRed||s.totalOrders>r.totalOrders||s.moves>r.longestMoves;
            r.score=Math.Max(r.score,s.score);r.bestPairs=Math.Max(r.bestPairs,s.bestPairs);r.bestStreak=Math.Max(r.bestStreak,s.bestStreak);r.bestRed=Math.Max(r.bestRed,s.bestRed);r.totalOrders=Math.Max(r.totalOrders,s.totalOrders);r.longestMoves=Math.Max(r.longestMoves,s.moves);r.hasResult|=s.moves>0;
            if(s.finished&&!target.completedRunIds.Contains(s.runId)){target.completedRunIds.Add(s.runId);r.finishedRuns=GameSession.Add(r.finishedRuns,1);changed=true;}
            return changed;
        }
        public void BackupBeforeReplacement(string mode)
        {if(!slots.TryGetValue(mode,out var file))throw new ArgumentException("Unsupported mode.");lock(foreground){writes.Flush();BackupFile(file.PathName,"replaced-"+mode);}}
        [Serializable] private sealed class CloudSave
        {
            public int version;
            public RecordsData stats;
            public List<RunSnapshot> runs;
        }

        private static CloudSave DecodeCloud(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var data = JsonConvert.DeserializeObject<CloudSave>(json, new JsonSerializerSettings {
                TypeNameHandling = TypeNameHandling.None, MissingMemberHandling = MissingMemberHandling.Error,
                MaxDepth = 32, MetadataPropertyHandling = MetadataPropertyHandling.Ignore
            });
            if (data == null || data.version != 1 || data.runs == null || data.runs.Count > 4)
                throw new InvalidDataException("Unknown cloud format");
            ValidateRecords(data.stats);
            var seen = new HashSet<string>();
            foreach (var run in data.runs)
            {
                if (run == null || run.debug || !FreeModes.Contains(run.mode) || !seen.Add(run.mode)
                    || run.cloudTime < 0 || run.cloudTime > DateTime.MaxValue.Ticks)
                    throw new InvalidDataException("Invalid saved mode");
                GameSession.Restore(run);
            }
            return data;
        }

        private static void CombineStats(RecordsData target, RecordsData other)
        {
            foreach (var r in other.modes)
            {
                var t = Find(target,r.mode);
                t.hasResult |= r.hasResult;
                t.score = Math.Max(t.score,r.score);
                t.bestPairs = Math.Max(t.bestPairs,r.bestPairs);
                t.bestStreak = Math.Max(t.bestStreak,r.bestStreak);
                t.bestRed = Math.Max(t.bestRed,r.bestRed);
                t.totalOrders = Math.Max(t.totalOrders,r.totalOrders);
                t.longestMoves = Math.Max(t.longestMoves,r.longestMoves);
                t.finishedRuns = Math.Max(t.finishedRuns,r.finishedRuns);
            }
            var ids = new HashSet<string>(target.completedRunIds);
            foreach (string id in other.completedRunIds)
                if (ids.Add(id)) target.completedRunIds.Add(id);
            target.completedRunIds.Sort(StringComparer.Ordinal);
        }

        private static RunSnapshot Prefer(RunSnapshot a, RunSnapshot b)
        {
            if (a == null) return b;
            if (b == null) return a;
            if (a.runId == b.runId)
            {
                if (a.moves != b.moves) return a.moves > b.moves ? a : b;
                if (a.score != b.score) return a.score > b.score ? a : b;
            }
            else if ((a.moves == 0) != (b.moves == 0) && !a.finished && !b.finished)
                return a.moves > 0 ? a : b;
            if (a.cloudTime != b.cloudTime) return a.cloudTime > b.cloudTime ? a : b;
            return string.CompareOrdinal(JsonConvert.SerializeObject(a),JsonConvert.SerializeObject(b)) >= 0 ? a : b;
        }

        public string MergeCloud(string left, string right, bool allowRestore, out bool restored)
        {
            restored = false;
            var incoming = new[] { DecodeCloud(left), DecodeCloud(right) };
            lock (foreground)
            {
                writes.Flush();
                var output = new CloudSave { version=1, stats=new RecordsData(), runs=new List<RunSnapshot>() };
                foreach (var mode in FreeModes.All) output.stats.modes.Add(CopyRecord(Find(records,mode)));
                CombineStats(output.stats,records);
                foreach (var cloud in incoming) if (cloud != null) CombineStats(output.stats,cloud.stats);
                var imports = new List<RunSnapshot>();
                foreach (var mode in FreeModes.All)
                {
                    var state = slots[mode].Load(out var local);
                    if (state != SaveLoadResult.None && state != SaveLoadResult.Loaded && state != SaveLoadResult.Recovered)
                        throw new IOException("Local slot requires recovery");
                    var chosen = local;
                    foreach (var cloud in incoming)
                        if (cloud != null) chosen = Prefer(chosen, cloud.runs.Find(r => r.mode == mode));
                    if (chosen == null) continue;
                    output.runs.Add(chosen);
                    MergeInto(output.stats,chosen);
                    if (chosen != local && JsonConvert.SerializeObject(chosen) != JsonConvert.SerializeObject(local))
                        imports.Add(chosen);
                }
                string json = JsonConvert.SerializeObject(output);
                if (Encoding.UTF8.GetByteCount(json) > 1024*1024) throw new InvalidDataException("Cloud size limit");
                if (JsonConvert.SerializeObject(records) != JsonConvert.SerializeObject(output.stats))
                {
                    recordFile.Save(output.stats);
                    records = output.stats;
                    CombineStats(visibleRecords,records);
                    restored = true;
                }
                // Never replace the board underneath an active player.
                if (allowRestore) foreach (var run in imports)
                {
                    BackupFile(slots[run.mode].PathName,"before-cloud-"+run.mode);
                    slots[run.mode].Save(run);
                    restored = true;
                }
                return json;
            }
        }

        private void BackupLegacy()
        {
            foreach(string name in new[]{"session.json","free-session.json","challenge-session.json"})
            {string path=Path.Combine(root,name);string marker=Path.Combine(root,"technical-backup","legacy-"+name);if(File.Exists(path)&&!File.Exists(marker)){Directory.CreateDirectory(Path.GetDirectoryName(marker));File.Copy(path,marker);if(File.Exists(path+".bak"))File.Copy(path+".bak",marker+".bak",true);}}
        }
        private void BackupFile(string path,string name)
        {
            string directory=Path.Combine(root,"technical-backup",name+"-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N"));
            foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix)){Directory.CreateDirectory(directory);File.Copy(path+suffix,Path.Combine(directory,Path.GetFileName(path+suffix)));}
        }
    }
}
