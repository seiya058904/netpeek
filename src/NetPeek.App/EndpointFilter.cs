using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;

namespace NetPeek
{
    // Display-only projection. Never remove observations from the connection store.
    public sealed class EndpointFilter
    {
        private readonly string query;
        private readonly int state, time;
        private readonly int exactField, exactValue; // 0: free text, 1: PID, 2: port, 3: IP, 4: executable path
        private readonly string exactText;
        private readonly bool simpleFragment;
        public string Error { get; private set; }
        public bool IsActive { get { return query.Length > 0 || state != 0 || time != 0; } }
        public EndpointFilter(string search, int stateIndex, int timeIndex)
        {
            query = (search ?? "").Trim(); state = stateIndex; time = timeIndex;
            simpleFragment = IsSimpleFragment(query);
            if (query.StartsWith("pid:", StringComparison.OrdinalIgnoreCase)) exactField = 1;
            else if (query.StartsWith("port:", StringComparison.OrdinalIgnoreCase)) exactField = 2;
            else if (query.StartsWith("ip:", StringComparison.OrdinalIgnoreCase)) {
                exactField = 3;
                string value = query.Substring(3).Trim();
                int scope = value.IndexOf('%');
                long scopeId;
                bool invalidScope = scope >= 0 && (!Int64.TryParse(value.Substring(scope + 1), NumberStyles.None,
                    CultureInfo.InvariantCulture, out scopeId) || scopeId > UInt32.MaxValue);
                IPAddress address;
                if (invalidScope || !IPAddress.TryParse(value, out address) ||
                    (value.IndexOf(':') < 0 && address.ToString() != value) ||
                    value.StartsWith("[") || value.Contains("/"))
                    Error = "请输入完整 IP，不含端口，例如 ip:127.0.0.1 或 ip:fe80::1%12。";
                else exactText = address.ToString();
            } else if (query.StartsWith("path:", StringComparison.OrdinalIgnoreCase)) {
                exactField = 4; exactText = query.Substring(5).Trim();
                if (exactText.Length == 0) Error = "请输入完整的应用路径。";
            }
            if (exactField == 1 || exactField == 2) {
                string value = query.Substring(query.IndexOf(':') + 1).Trim();
                if (!Int32.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out exactValue) ||
                    exactValue < 0 || exactField == 2 && exactValue > 65535)
                    Error = exactField == 1 ? "PID 需为 0–2147483647 的整数，例如 pid:1234。" : "端口需为 0–65535 的整数，例如 port:443（匹配本地或远端端口）。";
            }
        }
        private static bool IsSimpleFragment(string value)
        {
            bool possiblePort = value.Length <= 5;
            foreach (char c in value) {
                if (c == ':' || c == '[' || c == ']' || c == ' ' || c == '/') return false;
                if (c < '0' || c > '9') possiblePort = false;
            }
            return !possiblePort;
        }
        private bool Contains(string text) { return (text ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0; }
        public bool Matches(ApplicationView app, ProcessView process, EndpointView endpoint)
        {
            return Error == null && Matches(endpoint, MatchesProcess(app, process), process.Identity.ProcessId);
        }
        private bool MatchesProcess(ApplicationView app, ProcessView process)
        {
            if (exactField == 4) return String.Equals(app.Path, exactText, StringComparison.OrdinalIgnoreCase);
            return exactField == 0 && (query.Length == 0 || Contains(app.Name) || Contains(app.Path) || process.Identity.ProcessId.ToString() == query);
        }
        private bool Matches(EndpointView endpoint, bool matchesProcess, int pid)
        {
            if (time == 1 && !endpoint.IsCurrent || time == 2 && endpoint.IsCurrent) return false;
            // Historical state is the last observed state, never a claim of a live connection.
            var record = endpoint.Record;
            if (state == 1 && (record.Protocol != "TCP" || record.State != "ESTABLISHED") ||
                state == 2 && (record.Protocol != "TCP" || record.State != "LISTEN") ||
                state == 3 && record.Protocol != "UDP" ||
                state == 4 && (record.Protocol != "TCP" || record.State == "ESTABLISHED" || record.State == "LISTEN")) return false;
            if (exactField == 1) return pid == exactValue;
            if (exactField == 2) return record.LocalPort == exactValue || endpoint.CanCopyRemote && record.RemotePort == exactValue;
            if (exactField == 3) return record.LocalAddress == exactText || endpoint.CanCopyRemote && record.RemoteAddress == exactText;
            if (matchesProcess || exactField == 4) return matchesProcess;
            // Plain names and IP fragments cannot cross address/port or protocol separators.
            if (simpleFragment) return Contains(record.LocalAddress) || Contains(record.Protocol) ||
                Contains(record.AddressFamily) || (endpoint.CanCopyRemote ? Contains(record.RemoteAddress) : Contains(endpoint.Remote));
            return Contains(endpoint.Local) || Contains(endpoint.Remote) || Contains(endpoint.Transport);
        }
        public int Apply(ApplicationView app)
        {
            var visible = new List<ProcessView>();
            int current = 0, history = 0, established = 0, listening = 0, udp = 0;
            foreach (var process in app.Processes) {
                IList<EndpointView> matches;
                int processCurrent = 0;
                if (!IsActive) {
                    matches = process.Endpoints;
                    processCurrent = process.CurrentCount;
                } else {
                    var filtered = new List<EndpointView>();
                    bool matchesProcess = MatchesProcess(app, process);
                    if (Error == null) {
                        foreach (var endpoint in process.Endpoints) {
                            if (!Matches(endpoint, matchesProcess, process.Identity.ProcessId)) continue;
                            filtered.Add(endpoint);
                            if (!endpoint.IsCurrent) continue;
                            processCurrent++;
                            var row = endpoint.Record;
                            if (row.Protocol == "UDP") udp++;
                            else if (row.State == "ESTABLISHED") established++;
                            else if (row.State == "LISTEN") listening++;
                        }
                    }
                    matches = filtered;
                }
                process.ShowEndpoints(matches, IsActive, processCurrent);
                if (matches.Count > 0) visible.Add(process);
                current += processCurrent; history += matches.Count - processCurrent;
            }
            app.ShowProcesses(visible, IsActive, current, history, established, listening, udp);
            return current + history;
        }
    }

    internal static class DisplayCollection
    {
        // Retained objects and order stay intact; no Reset notification on sampling.
        internal static void Reconcile<T>(ObservableCollection<T> target, IList<T> desired) where T : class
        {
            if (target.Count == desired.Count) {
                int i = 0;
                while (i < target.Count && Object.ReferenceEquals(target[i], desired[i])) i++;
                if (i == target.Count) return;
            }
            // A projection changing to/from empty has no retained rows, selection or
            // scroll anchor. Avoid thousands of individual WPF collection events.
            if (desired.Count == 0) { target.Clear(); return; }
            if (target.Count == 0) {
                foreach (var item in desired) target.Add(item);
                return;
            }
            var retained = new HashSet<T>(desired);
            for (int i = target.Count - 1; i >= 0; i--) if (!retained.Contains(target[i])) target.RemoveAt(i);
            for (int i = 0; i < desired.Count; i++) {
                if (i < target.Count && Object.ReferenceEquals(target[i], desired[i])) continue;
                if (i == target.Count) { target.Add(desired[i]); continue; }
                int previous = target.IndexOf(desired[i]);
                if (previous >= 0) target.Move(previous, i); else target.Insert(i, desired[i]);
            }
        }
    }
}
