using System;
using System.Collections.Generic;
using System.Linq;
using NetPeek.Core;

namespace NetPeek
{
    public sealed class Observation
    {
        public EndpointRecord Record { get; set; }
        internal long Generation;
        public DateTime LastSeenUtc { get; set; }
    }

    // Capture-thread history is independent of UI visibility and refresh/pause state.
    // No WPF references: snapshots can be tested without creating a window.
    public sealed class CaptureHistory
    {
        public const int HistorySeconds = 60;
        public const int HistoryLimit = 12000;
        private readonly object gate = new object();
        private readonly Dictionary<string, Observation> observations = new Dictionary<string, Observation>();
        private long generation;
        private bool truncated;
        private DateTime truncatedUntilUtc = DateTime.MinValue;
        public bool Truncated { get { lock (gate) { return truncated; } } }

        public void Accept(NetworkSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.IsComplete) return;
            lock (gate) { Advance(snapshot, false); }
        }

        // Native captures are owned by the sampler. It publishes them and the historical
        // observations read-only. Public callers still receive and supply defensive copies.
        internal List<Observation> AcceptOwned(NetworkSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.IsComplete) return null;
            lock (gate) { return Advance(snapshot, true); }
        }

        private List<Observation> Advance(NetworkSnapshot snapshot, bool owned)
        {
            // UTC timestamps may repeat. Use capture membership without mutating published observations.
            generation++;
            foreach (EndpointRecord record in snapshot.Endpoints) {
                observations[record.Key] = new Observation { Generation = generation, Record = owned ? record : CopyRecord(record), LastSeenUtc = snapshot.CapturedAtUtc };
            }
            var expired = new List<string>();
            var history = new List<Observation>();
            foreach (var entry in observations) {
                if (entry.Value.Generation == generation) continue;
                // 不可核验身份仅显示当前快照，避免猜测历史归属。
                if (entry.Value.Record.Process.StartTimeUtcTicks <= 0 || entry.Value.LastSeenUtc > snapshot.CapturedAtUtc ||
                    (snapshot.CapturedAtUtc - entry.Value.LastSeenUtc).TotalSeconds > HistorySeconds) expired.Add(entry.Key);
                else history.Add(entry.Value);
            }
            foreach (string key in expired) observations.Remove(key);
            if (history.Count > HistoryLimit) {
                // Preserve existing insertion order for equal timestamps at the cutoff.
                var discarded = new HashSet<Observation>(history.OrderByDescending(o => o.LastSeenUtc).Skip(HistoryLimit));
                foreach (var dropped in discarded) {
                    DateTime expires = dropped.LastSeenUtc.AddSeconds(HistorySeconds);
                    if (expires > truncatedUntilUtc) truncatedUntilUtc = expires;
                    observations.Remove(dropped.Record.Key);
                }
                history.RemoveAll(discarded.Contains);
            }
            // A later small/empty sample cannot restore records already discarded.
            truncated = truncatedUntilUtc != DateTime.MinValue && snapshot.CapturedAtUtc <= truncatedUntilUtc;
            return history;
        }

        public List<Observation> Snapshot()
        {
            lock (gate)
            {
                return observations.Values.Select(o => new Observation { Record = CopyRecord(o.Record), LastSeenUtc = o.LastSeenUtc }).ToList();
            }
        }

        private static EndpointRecord CopyRecord(EndpointRecord record)
        {
            ProcessIdentity process = record.Process;
            return new EndpointRecord {
                Key = record.Key, Protocol = record.Protocol, AddressFamily = record.AddressFamily,
                LocalAddress = record.LocalAddress, LocalPort = record.LocalPort,
                RemoteAddress = record.RemoteAddress, RemotePort = record.RemotePort, State = record.State,
                Process = new ProcessIdentity { ProcessId = process.ProcessId, StartTimeUtcTicks = process.StartTimeUtcTicks,
                    InstanceId = process.InstanceId, AppKey = process.AppKey, Path = process.Path, Name = process.Name, AccessNote = process.AccessNote }
            };
        }
    }
}
