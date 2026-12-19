using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using NetPeek;
using NetPeek.Core;

// Separate measurements for live Windows capture and deterministic replay of its output.
internal static class PipelinePerformanceProbe
{
    private const int Samples = 120;
    private static readonly AppDomain Domain = AppDomain.CurrentDomain;

    public static int Main()
    {
        AppDomain.MonitoringIsEnabled = true;
        using (var collector = new NetworkCollector()) {
            for (int i = 0; i < 12; i++) Capture(collector);
            int min = Int32.MaxValue, max = 0;
            var capture = Measure(i => {
                int count = Capture(collector).Endpoints.Count;
                min = Math.Min(min, count); max = Math.Max(max, count);
            });
            var snapshot = Capture(collector);
            var seed = snapshot.Endpoints.Where(e => e.Process.StartTimeUtcTicks > 0)
                .GroupBy(e => e.Process.InstanceId).OrderByDescending(g => g.Count()).First();
            int retained = seed.Count();
            var rows = snapshot.Endpoints;
            DateTime epoch = snapshot.CapturedAtUtc;
            // Simulate a group which disappeared between samples while the live fixture stays open.
            var historicalSeed = new NetworkSnapshot { IsComplete = true, CapturedAtUtc = epoch.AddSeconds(-3),
                Endpoints = seed.Select(e => new EndpointRecord { Key = "history|" + e.Key, Process = e.Process,
                    Protocol = e.Protocol, AddressFamily = e.AddressFamily, State = e.State,
                    LocalAddress = e.LocalAddress, LocalPort = e.LocalPort, RemoteAddress = e.RemoteAddress, RemotePort = e.RemotePort }).ToList() };
            var replay = Enumerable.Range(0, Samples + 1).Select(i => new NetworkSnapshot {
                IsComplete = true, CapturedAtUtc = epoch.AddMilliseconds(20 * i), Endpoints = rows }).ToArray();
            var history = new CaptureHistory();
            history.Accept(historicalSeed);
            var acceptOwned = typeof(CaptureHistory).GetMethod("AcceptOwned", BindingFlags.NonPublic | BindingFlags.Instance);
            var publish = acceptOwned == null ? new Func<NetworkSnapshot, List<Observation>>(s => {
                history.Accept(s); return history.Snapshot();
            }) : (Func<NetworkSnapshot, List<Observation>>)Delegate.CreateDelegate(typeof(Func<NetworkSnapshot, List<Observation>>), history, acceptOwned);
            var observed = publish(replay[0]);
            var publishCost = Measure(i => observed = publish(replay[i + 1]));
            if (observed.Count(o => o.Record.Key.StartsWith("history|", StringComparison.Ordinal)) != retained)
                throw new InvalidOperationException("History replay lost observations.");
            var store = new ConnectionStore();
            store.Apply(replay[0], observed);
            var apply = Measure(i => {
                if (store.Apply(replay[i + 1], observed)) throw new InvalidOperationException("Unchanged replay changed the display.");
            });
            Console.WriteLine(new JavaScriptSerializer().Serialize(new {
                Samples, Current = rows.Count, RetainedHistory = retained, MinimumLiveEndpoints = min, MaximumLiveEndpoints = max,
                Capture = capture, HistoryPublication = publishCost, StoreApply = apply
            }));
        }
        return 0;
    }

    private static NetworkSnapshot Capture(NetworkCollector collector)
    {
        NetworkSnapshot result = collector.Capture();
        if (!result.IsComplete) throw new InvalidOperationException("Live table read failed.");
        return result;
    }

    private static object Measure(Action<int> action)
    {
        var timings = new long[Samples];
        using (var process = Process.GetCurrentProcess()) {
            GC.Collect();
            int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
            long allocation = Domain.MonitoringTotalAllocatedMemorySize;
            process.Refresh();
            double cpu = process.TotalProcessorTime.TotalMilliseconds;
            for (int i = 0; i < Samples; i++) {
                long start = Stopwatch.GetTimestamp();
                action(i);
                timings[i] = Stopwatch.GetTimestamp() - start;
            }
            process.Refresh();
            cpu = process.TotalProcessorTime.TotalMilliseconds - cpu;
            allocation = Domain.MonitoringTotalAllocatedMemorySize - allocation;
            Array.Sort(timings);
            return new { MedianMs = timings[Samples / 2] * 1000.0 / Stopwatch.Frequency,
                P95Ms = timings[(int)Math.Ceiling(Samples * 0.95) - 1] * 1000.0 / Stopwatch.Frequency,
                P99Ms = timings[(int)Math.Ceiling(Samples * 0.99) - 1] * 1000.0 / Stopwatch.Frequency,
                CpuMs = cpu, AllocatedBytes = allocation, Gen0 = GC.CollectionCount(0) - gen0,
                Gen1 = GC.CollectionCount(1) - gen1, Gen2 = GC.CollectionCount(2) - gen2 };
        }
    }
}
