using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NetPeek.Core;

namespace NetPeek
{
    public abstract class Bindable : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void Changed(string name) { var handler = PropertyChanged; if (handler != null) handler(this, new PropertyChangedEventArgs(name)); }
        protected bool Set<T>(ref T field, T value, string name) { if (EqualityComparer<T>.Default.Equals(field, value)) return false; field = value; Changed(name); return true; }
    }

    public sealed class EndpointView : Bindable
    {
        public EndpointRecord Record { get; private set; }
        public string Key { get; private set; }
        public DateTime LastSeenUtc { get; private set; }
        private bool current;
        public bool IsCurrent { get { return current; } set { if (Set(ref current, value, "IsCurrent")) { Changed("Status"); Changed("StatusHint"); Changed("TimeText"); Changed("Opacity"); } } }
        public string Transport { get { return Record.Protocol + " / " + Record.AddressFamily; } }
        public string Local { get { return Format(Record.LocalAddress, Record.LocalPort); } }
        public string Remote { get { return Record.Protocol == "UDP" ? "未知 · 系统表不提供" : Record.State == "LISTEN" ? "—" : Format(Record.RemoteAddress, Record.RemotePort); } }
        public string Scope { get { return Record.Protocol == "UDP" || Record.State == "LISTEN" ? "本地端点" : AddressScope(Record.RemoteAddress); } }
        private bool UsesLocalEndpoint { get { return Record.Protocol == "UDP" || Record.State == "LISTEN"; } }
        public string PrimaryAddress { get { string address = UsesLocalEndpoint ? Record.LocalAddress : Record.RemoteAddress; return String.IsNullOrEmpty(address) ? "未知" : address.Contains(":") ? "[" + address + "]" : address; } }
        public string PrimaryPort { get { return String.IsNullOrEmpty(UsesLocalEndpoint ? Record.LocalAddress : Record.RemoteAddress) ? "" : ":" + (UsesLocalEndpoint ? Record.LocalPort : Record.RemotePort).ToString(CultureInfo.InvariantCulture); } }
        public string PrimaryRole { get { return Record.Protocol == "UDP" ? "本地 · 远端未知" : Record.State == "LISTEN" ? "本地 · 监听" : "远端"; } }
        public string PrimaryHint { get { return (UsesLocalEndpoint ? "本地端点：" : "远端端点：") + CopyText + (Record.Protocol == "UDP" ? "；UDP 系统表不提供远端。" : ""); } }
        public string Status { get { return (IsCurrent ? "" : "曾：") + (Record.State == "BOUND" ? "UDP 绑定" : StateLabel(Record.State)); } }
        public string StatusHint { get { return IsCurrent ? "当前快照：" + StateLabel(Record.State) + "（以画面时间为准）" : "历史记录 · 最后观察状态：" + StateLabel(Record.State) + "；不代表当前连接。"; } }
        public string TimeText { get { return IsCurrent ? "本次快照" : LastSeenUtc.ToLocalTime().ToString("HH:mm:ss"); } }
        public double Opacity { get { return IsCurrent ? 1 : 0.62; } }
        public string CopyText { get { return Record.Protocol == "UDP" || Record.State == "LISTEN" ? Local : Remote; } }
        public bool CanCopyRemote { get { return Record.Protocol != "UDP" && Record.State != "LISTEN" && !String.IsNullOrEmpty(Record.RemoteAddress); } }
        public string DetailsText
        {
            get {
                var process = Record.Process;
                string identity = process.StartTimeUtcTicks > 0 ? "已核验 · 创建于 " + new DateTime(process.StartTimeUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) : "身份不可核验 · 仅代表本次快照";
                return String.Join(Environment.NewLine, new[] {
                    "应用：" + process.Name, "PID：" + process.ProcessId, "进程身份：" + identity,
                    "路径：" + (String.IsNullOrEmpty(process.Path) ? "未知" : process.Path),
                    "协议：" + Transport, "本地端点：" + Local, "远端端点：" + Remote,
                    (IsCurrent ? "状态：" : "最后观察状态：") + StateLabel(Record.State),
                    "记录：" + (IsCurrent ? "当前快照（以采样时间为准）" : "近期历史（不代表当前连接）"),
                    (IsCurrent ? "采样时间：" : "最后观察时间：") + LastSeenUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
                    "说明：已建立不代表正在传输；最后观察时间不是准确断开时间。"
                });
            }
        }
        public EndpointView(EndpointRecord record, DateTime time) : this(record, time, record.Key) { }
        internal EndpointView(EndpointRecord record, DateTime time, string displayKey) { Key = displayKey; Record = record; LastSeenUtc = time; current = true; }
        public void Update(EndpointRecord record, DateTime time) { Update(record, time, true); }
        internal bool Update(EndpointRecord record, DateTime time, bool isCurrent)
        {
            bool state = Record.State != record.State;
            bool transport = Record.Protocol != record.Protocol || Record.AddressFamily != record.AddressFamily;
            bool local = Record.LocalAddress != record.LocalAddress || Record.LocalPort != record.LocalPort;
            bool remote = Record.RemoteAddress != record.RemoteAddress || Record.RemotePort != record.RemotePort;
            bool currentChanged = current != isCurrent;
            if (!state && !transport && !local && !remote && !currentChanged && current) {
                Record = record; LastSeenUtc = time;
                return false;
            }
            string previousTime = TimeText;
            string previousRemote = remote || transport || state ? Remote : null;
            string previousScope = remote || transport || state ? Scope : null;
            string previousCopy = local || remote || transport || state ? CopyText : null;
            string previousStatus = state || currentChanged ? Status : null;
            string previousStatusHint = state || currentChanged ? StatusHint : null;
            bool primaryChanged = local || remote || transport || state;
            string previousAddress = primaryChanged ? PrimaryAddress : null, previousPort = primaryChanged ? PrimaryPort : null;
            string previousRole = primaryChanged ? PrimaryRole : null, previousHint = primaryChanged ? PrimaryHint : null;
            Record = record; LastSeenUtc = time; current = isCurrent;
            if (transport) Changed("Transport");
            if (local) Changed("Local");
            if ((remote || transport || state) && previousRemote != Remote) Changed("Remote");
            if ((remote || transport || state) && previousScope != Scope) Changed("Scope");
            if ((local || remote || transport || state) && previousCopy != CopyText) Changed("CopyText");
            if ((state || currentChanged) && previousStatus != Status) Changed("Status");
            if ((state || currentChanged) && previousStatusHint != StatusHint) Changed("StatusHint");
            if (primaryChanged) {
                if (previousAddress != PrimaryAddress) Changed("PrimaryAddress");
                if (previousPort != PrimaryPort) Changed("PrimaryPort");
                if (previousRole != PrimaryRole) Changed("PrimaryRole");
                if (previousHint != PrimaryHint) Changed("PrimaryHint");
            }
            if (currentChanged) { Changed("IsCurrent"); Changed("Opacity"); }
            if (previousTime != TimeText) Changed("TimeText");
            return state || transport || local || remote || currentChanged;
        }
        public static string Format(string address, int port) { if (String.IsNullOrEmpty(address)) return "未知"; return (address.Contains(":") ? "[" + address + "]" : address) + ":" + port; }
        public static string StateLabel(string state)
        {
            switch (state) {
                case "ESTABLISHED": return "已建立"; case "LISTEN": return "监听"; case "BOUND": return "UDP 本地绑定";
                case "SYN_SENT": return "正在连接"; case "SYN_RECEIVED": case "SYN_RCVD": return "正在握手";
                case "TIME_WAIT": return "等待回收"; case "CLOSE_WAIT": return "等待关闭"; case "CLOSED": return "已关闭";
                case "FIN_WAIT1": case "FIN_WAIT_1": case "FIN_WAIT2": case "FIN_WAIT_2": case "CLOSING": case "LAST_ACK": return "正在关闭";
                case "DELETE_TCB": return "待删除"; default: return state ?? "未知";
            }
        }
        public static string AddressScope(string text)
        {
            IPAddress address;
            if (!IPAddress.TryParse(text, out address)) return "未知范围";
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            if (IPAddress.IsLoopback(address)) return "本机回环";
            byte[] b = address.GetAddressBytes();
            if (b.Length == 4) {
                if (b[0] == 0) return "未指定";
                if (b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 192 && b[1] == 168) return "私有地址";
                if (b[0] == 169 && b[1] == 254) return "链路本地";
                if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return "共享地址";
                if (b[0] == 198 && (b[1] == 18 || b[1] == 19)) return "基准测试地址";
                if (b[0] == 192 && b[1] == 0 && b[2] == 2 || b[0] == 198 && b[1] == 51 && b[2] == 100 || b[0] == 203 && b[1] == 0 && b[2] == 113) return "文档示例地址";
                if (b[0] >= 224) return "组播 / 保留";
                return "外部地址";
            }
            if (b[0] == 0x20 && b[1] == 1 && b[2] == 0x0d && b[3] == 0xb8) return "文档示例地址";
            if (address.Equals(IPAddress.IPv6Any)) return "未指定";
            if (address.IsIPv6LinkLocal) return "链路本地";
            if ((b[0] & 0xfe) == 0xfc) return "私有地址";
            if (address.IsIPv6Multicast) return "组播";
            return "外部地址";
        }
    }

    public sealed class ProcessView : Bindable
    {
        public ProcessIdentity Identity { get; private set; }
        public string Key { get; private set; }
        public string Title { get { return "PID " + Identity.ProcessId + "  ·  " + Identity.Name; } }
        public string Note { get { return Identity.StartTimeUtcTicks <= 0 ? (Identity.AccessNote != null && Identity.AccessNote.Contains("身份不可核验") ? Identity.AccessNote : "身份不可核验 · " + (Identity.AccessNote ?? "仅代表本次快照，不确定归属")) : String.IsNullOrEmpty(Identity.AccessNote) ? "进程创建于 " + new DateTime(Identity.StartTimeUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss") : Identity.AccessNote; } }
        private bool expanded;
        public bool IsExpanded { get { return expanded; } set { Set(ref expanded, value, "IsExpanded"); } }
        public ObservableCollection<EndpointView> Endpoints { get; private set; }
        private ObservableCollection<EndpointView> displayedEndpoints;
        public ObservableCollection<EndpointView> DisplayEndpoints { get { return displayedEndpoints ?? Endpoints; } }
        private string matchSummary;
        public string DisplayCountText { get { return matchSummary ?? CountText; } }
        private int currentCount;
        internal int CurrentCount { get { return currentCount; } }
        public string CountText { get { return currentCount + " 个当前端点"; } }
        public ProcessView(ProcessIdentity identity) : this(identity, identity.InstanceId) { }
        internal ProcessView(ProcessIdentity identity, string displayKey) { Key = displayKey; Identity = identity; Endpoints = new ObservableCollection<EndpointView>(); }
        public bool UpdateIdentity(ProcessIdentity identity)
        {
            bool titleChanged = Identity.ProcessId != identity.ProcessId || Identity.Name != identity.Name;
            bool noteChanged = Identity.StartTimeUtcTicks != identity.StartTimeUtcTicks || Identity.AccessNote != identity.AccessNote;
            string oldNote = noteChanged ? Note : null;
            bool searchChanged = titleChanged || Identity.Path != identity.Path;
            Identity = identity;
            if (titleChanged) Changed("Title");
            if (noteChanged && oldNote != Note) Changed("Note");
            return searchChanged;
        }
        internal void SetCurrentCount(int count) { if (currentCount != count) { currentCount = count; Changed("CountText"); if (matchSummary == null) Changed("DisplayCountText"); } }
        internal void ShowEndpoints(IList<EndpointView> visible, bool filtered, int current)
        {
            if (displayedEndpoints == null || (displayedEndpoints.Count == 0 && visible.Count > 64)) {
                displayedEndpoints = new ObservableCollection<EndpointView>(visible);
                Changed("DisplayEndpoints");
            } else DisplayCollection.Reconcile(displayedEndpoints, visible);
            string summary = filtered ? visible.Count + " 个匹配 · 当前 " + current + " · 历史 " + (visible.Count - current) : null;
            if (matchSummary != summary) { matchSummary = summary; Changed("DisplayCountText"); }
        }
        public void NotifyCounts() { SetCurrentCount(Endpoints.Count(x => x.IsCurrent)); }
    }

    // Mutually exclusive buckets. History never contributes to a current state count.
    public sealed class EndpointMix
    {
        public int Tcp { get; private set; }
        public int Listen { get; private set; }
        public int Udp { get; private set; }
        public int Other { get; private set; }
        public int History { get; private set; }
        public int Total { get; private set; }
        private static readonly Brush ActiveTint = ApplicationView.FrozenBrush(222, 244, 233);
        private static readonly Brush ListenTint = ApplicationView.FrozenBrush(227, 242, 249);
        private static readonly Brush DatagramTint = ApplicationView.FrozenBrush(240, 235, 250);
        private static readonly Brush NeutralTint = ApplicationView.FrozenBrush(238, 242, 239);
        public Brush Tint { get { return Tcp > 0 ? ActiveTint : Listen > 0 ? ListenTint : Udp > 0 ? DatagramTint : NeutralTint; } }
        public string Caption { get; private set; }
        public string Summary { get { return "已建立 " + Tcp + "，监听 " + Listen + "，UDP " + Udp + "，其他 TCP " + Other + "，历史 " + History; } }
        internal EndpointMix(int tcp, int listen, int udp, int current, int history)
        {
            Tcp = tcp; Listen = listen; Udp = udp; History = history;
            Other = current - tcp - listen - udp; Total = current + history;
            var labels = new List<string>(5);
            if (Tcp > 0) labels.Add("已建立 " + Tcp);
            if (Listen > 0) labels.Add("监听 " + Listen);
            if (Udp > 0) labels.Add("UDP " + Udp);
            if (Other > 0) labels.Add("其他 " + Other);
            if (History > 0) labels.Add("历史 " + History);
            Caption = labels.Count > 1 ? String.Join("   ·   ", labels)
                : Tcp > 0 ? "TCP 已建立" : Listen > 0 ? "TCP 监听" : Udp > 0 ? "UDP 绑定" : Other > 0 ? "其他 TCP" : "近期历史";
        }
    }

    public sealed class ApplicationView : Bindable
    {
        public string Key { get; private set; }
        public string Name { get; private set; }
        public string Path { get; private set; }
        public string PathText { get { return String.IsNullOrEmpty(Path) ? "路径未知 · 进程已退出或访问受限" : Path; } }
        public string Initial {
            get {
                if (String.IsNullOrEmpty(Name)) return "?";
                int start = Name.LastIndexOf('.') + 1;
                return StringInfo.GetNextTextElement(Name, start < Name.Length ? start : 0).ToUpperInvariant();
            }
        }
        private static readonly Brush[] Tints = {
            FrozenBrush(218, 231, 255), FrozenBrush(213, 244, 236), FrozenBrush(237, 226, 255),
            FrozenBrush(252, 233, 208), FrozenBrush(252, 225, 231), FrozenBrush(217, 239, 248)
        };
        public Brush InitialBackground { get { return Tints[((Name ?? "").GetHashCode() & Int32.MaxValue) % Tints.Length]; } }
        private ImageSource icon;
        public ImageSource Icon { get { return icon; } set { Set(ref icon, value, "Icon"); } }
        private bool expanded;
        public bool IsExpanded { get { return expanded; } set { if (Set(ref expanded, value, "IsExpanded") && value && DisplayProcesses.Count == 1) DisplayProcesses[0].IsExpanded = true; } }
        private int established, listening, udp, currentCount, processCount;
        private static readonly Brush ConnectedBrush = FrozenBrush(0xE1, 0xF1, 0xE7);
        private static readonly Brush HistoryBrush = FrozenBrush(0xEF, 0xF0, 0xED);
        private static readonly Brush OtherBrush = FrozenBrush(0xED, 0xF1, 0xF7);
        internal static Brush FrozenBrush(byte r, byte g, byte b) { SolidColorBrush result = new SolidColorBrush(Color.FromRgb(r, g, b)); result.Freeze(); return result; }
        public int Established { get { return established; } }
        public int CurrentCount { get { return currentCount; } }
        public string CountText { get { return currentCount.ToString(); } }
        public string CountLabel { get { return currentCount > 0 ? "当前端点" : "仅近期记录"; } }
        public string Subtitle { get { return Processes.Count + " 个进程" + (String.IsNullOrEmpty(Path) ? "  ·  归属信息受限" : "  ·  " + System.IO.Path.GetFileName(Path)); } }
        public string Status { get { return established > 0 ? "TCP 已建立" : currentCount == 0 ? "历史出现" : listening > 0 && udp == 0 && currentCount == listening ? "仅监听" : udp > 0 && currentCount == udp ? "UDP 本地端点" : "本地 / 其他状态"; } }
        public Brush StatusBrush { get { return established > 0 ? ConnectedBrush : currentCount == 0 ? HistoryBrush : OtherBrush; } }
        public ObservableCollection<ProcessView> Processes { get; private set; }
        private ObservableCollection<ProcessView> displayedProcesses;
        private bool filtered;
        private int shownCurrent, shownHistory;
        private string matchSummary;
        private bool canShowAll;
        public ObservableCollection<ProcessView> DisplayProcesses { get { return displayedProcesses ?? Processes; } }
        public string DisplayCountText { get { return filtered ? (shownCurrent + shownHistory).ToString() : CountText; } }
        public string DisplayCountLabel { get { return filtered ? "匹配端点" : CountLabel; } }
        public string DisplayStatus { get { return !filtered ? Status : shownCurrent == 0 ? "仅近期历史" : shownHistory > 0 ? "当前 + 历史" : "当前端点"; } }
        public Brush DisplayStatusBrush { get { return !filtered ? StatusBrush : shownCurrent == 0 ? HistoryBrush : OtherBrush; } }
        public string MatchSummary { get { return matchSummary; } }
        public bool CanShowAll { get { return canShowAll; } }
        private EndpointMix mix;
        public EndpointMix Mix { get { return mix; } }
        public string ProcessLabel {
            get {
                if (DisplayProcesses.Count != 1) return DisplayProcesses.Count + " 个进程";
                var identity = DisplayProcesses[0].Identity;
                return "PID  " + identity.ProcessId + (identity.StartTimeUtcTicks <= 0 ? "  ·  身份不可核验" : "");
            }
        }
        public string AllLabel { get { return Path == null ? "此 PID 全部端点" : "应用全部端点"; } }
        internal void ShowProcesses(IList<ProcessView> visible, bool isFiltered, int current, int history, int tcp, int listen, int bound)
        {
            string oldCount = DisplayCountText, oldLabel = DisplayCountLabel, oldStatus = DisplayStatus;
            Brush oldBrush = DisplayStatusBrush;
            if (displayedProcesses == null) { displayedProcesses = new ObservableCollection<ProcessView>(); Changed("DisplayProcesses"); }
            string previousLabel = ProcessLabel;
            DisplayCollection.Reconcile(displayedProcesses, visible);
            if (previousLabel != ProcessLabel) Changed("ProcessLabel");
            if (!isFiltered) { tcp = established; listen = listening; bound = udp; }
            if (mix == null || mix.Tcp != tcp || mix.Listen != listen || mix.Udp != bound || mix.Total != current + history || mix.History != history) {
                mix = new EndpointMix(tcp, listen, bound, current, history);
                Changed("Mix");
            }
            filtered = isFiltered; shownCurrent = current; shownHistory = history;
            Set(ref matchSummary, "显示 " + (current + history) + " 个端点 · 当前 " + current + " · 历史 " + history, "MatchSummary");
            Set(ref canShowAll, current + history < Processes.Sum(p => p.Endpoints.Count), "CanShowAll");
            if (oldCount != DisplayCountText) Changed("DisplayCountText");
            if (oldLabel != DisplayCountLabel) Changed("DisplayCountLabel");
            if (oldStatus != DisplayStatus) Changed("DisplayStatus");
            if (!Object.ReferenceEquals(oldBrush, DisplayStatusBrush)) Changed("DisplayStatusBrush");
        }
        public ApplicationView(ProcessIdentity identity) : this(identity, identity.AppKey) { }
        internal ApplicationView(ProcessIdentity identity, string displayKey) { Key = displayKey; Name = identity.Name; Path = identity.Path; Processes = new ObservableCollection<ProcessView>(); }
        internal bool UpdateMetadata(ProcessIdentity identity)
        {
            bool changed = false;
            if (!String.Equals(Name, identity.Name, StringComparison.OrdinalIgnoreCase)) { string oldInitial = Initial; Name = identity.Name; Changed("Name"); Changed("InitialBackground"); if (oldInitial != Initial) Changed("Initial"); changed = true; }
            if (!String.Equals(Path, identity.Path, StringComparison.OrdinalIgnoreCase)) { Path = identity.Path; Changed("Path"); Changed("PathText"); Changed("AllLabel"); Changed("Subtitle"); changed = true; }
            return changed;
        }
        public bool Recount()
        {
            int oldCurrent = currentCount, oldEstablished = established, oldProcesses = processCount;
            string oldStatus = Status; Brush oldBrush = StatusBrush;
            currentCount = established = listening = udp = 0;
            foreach (var process in Processes) {
                int count = 0;
                foreach (var endpoint in process.Endpoints) {
                    if (!endpoint.IsCurrent) continue;
                    count++; currentCount++;
                    if (endpoint.Record.Protocol == "TCP" && endpoint.Record.State == "ESTABLISHED") established++;
                    if (endpoint.Record.State == "LISTEN") listening++;
                    if (endpoint.Record.Protocol == "UDP") udp++;
                }
                process.SetCurrentCount(count);
            }
            processCount = Processes.Count;
            if (oldCurrent != currentCount) { Changed("CurrentCount"); Changed("CountText"); if ((oldCurrent == 0) != (currentCount == 0)) Changed("CountLabel"); }
            if (oldEstablished != established) Changed("Established");
            if (oldProcesses != processCount) Changed("Subtitle");
            if (oldStatus != Status) Changed("Status");
            if (!Object.ReferenceEquals(oldBrush, StatusBrush)) Changed("StatusBrush");
            if (!filtered) {
                if (oldCurrent != currentCount) { Changed("DisplayCountText"); Changed("DisplayCountLabel"); }
                if (oldStatus != Status) Changed("DisplayStatus");
                if (!Object.ReferenceEquals(oldBrush, StatusBrush)) Changed("DisplayStatusBrush");
            }
            return oldCurrent != currentCount || oldEstablished != established || oldProcesses != processCount || oldStatus != Status;
        }
    }

    // Stable view objects retain expansion, selection, focus and scroll across snapshots.
    public sealed class ConnectionStore
    {
        public const int HistoryLimit = CaptureHistory.HistoryLimit;
        public const int HistorySeconds = CaptureHistory.HistorySeconds;
        public ObservableCollection<ApplicationView> Applications { get; private set; }
        private readonly Dictionary<string, ApplicationView> applications = new Dictionary<string, ApplicationView>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ProcessView> processes = new Dictionary<string, ProcessView>();
        private readonly Dictionary<string, EndpointView> endpoints = new Dictionary<string, EndpointView>();
        private readonly Dictionary<string, DateTime> identityTimes = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, ApplicationView> processOwners = new Dictionary<string, ApplicationView>();
        private const int MaximumReusablePending = 4096;
        private Dictionary<string, Pending> reusablePending;
        private DateTime truncatedUntilUtc = DateTime.MinValue;
        private struct Pending { internal EndpointRecord Record; internal DateTime Seen; internal bool Current; }
        public bool HistoryTruncated { get; private set; }
        public ConnectionStore() { Applications = new ObservableCollection<ApplicationView>(); }
        public bool Apply(NetworkSnapshot snapshot)
        {
            return Apply(snapshot, null);
        }
        // True means search/filter membership or visible summaries may have changed.
        // Timestamp-only sampling does not require rebuilding the filtered collection.
        public bool Apply(NetworkSnapshot snapshot, IList<Observation> observed)
        {
            return Apply(snapshot, observed, false);
        }
        internal bool Apply(NetworkSnapshot snapshot, IList<Observation> observed, bool orderNewApplications)
        {
            if (!snapshot.IsComplete) return false; // A partial table read cannot prove an endpoint closed.
            bool smallSnapshot = snapshot.Endpoints.Count <= MaximumReusablePending;
            var pending = smallSnapshot ? reusablePending : null;
            if (pending == null) pending = new Dictionary<string, Pending>(snapshot.Endpoints.Count, StringComparer.Ordinal);
            else reusablePending = null;
            try {
                return ApplyComplete(snapshot, observed, orderNewApplications, pending);
            } finally {
                // Drop exceptional peaks and release record references before the next UI refresh.
                if (smallSnapshot && pending.Count <= MaximumReusablePending && reusablePending == null) {
                    pending.Clear();
                    reusablePending = pending;
                }
            }
        }
        private bool ApplyComplete(NetworkSnapshot snapshot, IList<Observation> observed, bool orderNewApplications, Dictionary<string, Pending> pending)
        {
            bool changed = false;
            HashSet<ApplicationView> recount = new HashSet<ApplicationView>();
            Dictionary<string, int> unknownDuplicates = new Dictionary<string, int>();
            foreach (var record in snapshot.Endpoints) {
                string key = DisplayEndpointKey(record, unknownDuplicates);
                pending[key] = new Pending { Record = record, Seen = snapshot.CapturedAtUtc, Current = true };
            }
            if (observed != null)
            {
                foreach (var observation in observed)
                {
                    if (observation == null || observation.Record == null || observation.Record.Process.StartTimeUtcTicks <= 0 ||
                        observation.LastSeenUtc > snapshot.CapturedAtUtc || (snapshot.CapturedAtUtc - observation.LastSeenUtc).TotalSeconds > HistorySeconds) continue;
                    Pending previous;
                    if (pending.TryGetValue(observation.Record.Key, out previous) && (previous.Current || previous.Seen >= observation.LastSeenUtc)) continue;
                    EndpointView existing;
                    if (endpoints.TryGetValue(observation.Record.Key, out existing) && existing.LastSeenUtc >= observation.LastSeenUtc) continue;
                    pending[observation.Record.Key] = new Pending { Record = observation.Record, Seen = observation.LastSeenUtc };
                }
            }
            // Select one newest identity per process before touching any endpoint.
            Dictionary<string, Pending> identities = new Dictionary<string, Pending>();
            foreach (var item in pending.Values) {
                string key = DisplayProcessKey(item.Record.Process);
                Pending previous;
                if (!identities.TryGetValue(key, out previous) || item.Current && !previous.Current || item.Current == previous.Current && item.Seen > previous.Seen) identities[key] = item;
            }
            IEnumerable<KeyValuePair<string, Pending>> ordered = identities;
            if (orderNewApplications && identities.Any(entry => !applications.ContainsKey(
                entry.Value.Record.Process.StartTimeUtcTicks > 0 ? entry.Value.Record.Process.AppKey : entry.Key))) {
                // Sort process identities only on first appearance of an app. Existing
                // cards stay in place and the encounter order within each process is retained.
                ordered = identities.Where(entry => entry.Value.Current)
                    .OrderBy(entry => entry.Value.Record.Process.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(entry => entry.Value.Record.Process.AppKey, StringComparer.OrdinalIgnoreCase)
                    .Concat(identities.Where(entry => !entry.Value.Current));
            }
            foreach (var identity in ordered) changed |= ApplyIdentity(identity.Key, identity.Value, recount);
            foreach (var pair in pending) {
                var item = pair.Value;
                EndpointView endpoint;
                if (endpoints.TryGetValue(pair.Key, out endpoint)) {
                    if (endpoint.Update(item.Record, item.Seen, item.Current)) { changed = true; recount.Add(processOwners[DisplayProcessKey(item.Record.Process)]); }
                }
                else {
                    endpoint = new EndpointView(item.Record, item.Seen, pair.Key); endpoint.IsCurrent = item.Current;
                    endpoints.Add(pair.Key, endpoint); processes[DisplayProcessKey(item.Record.Process)].Endpoints.Add(endpoint); changed = true;
                    recount.Add(processOwners[DisplayProcessKey(item.Record.Process)]);
                }
            }
            var expired = new List<EndpointView>();
            var history = new List<EndpointView>();
            foreach (var endpoint in endpoints.Values) {
                Pending item;
                if (endpoint.IsCurrent) {
                    if (pending.TryGetValue(endpoint.Key, out item) && item.Current) continue;
                    endpoint.IsCurrent = false; changed = true; recount.Add(processOwners[DisplayProcessKey(endpoint.Record.Process)]);
                }
                // Unverified rows represent a current snapshot only.
                if (endpoint.Record.Process.StartTimeUtcTicks <= 0 || endpoint.LastSeenUtc > snapshot.CapturedAtUtc ||
                    (snapshot.CapturedAtUtc - endpoint.LastSeenUtc).TotalSeconds > HistorySeconds) expired.Add(endpoint);
                else history.Add(endpoint);
            }
            if (history.Count > HistoryLimit) {
                foreach (var endpoint in history.OrderByDescending(e => e.LastSeenUtc).Skip(HistoryLimit)) {
                    DateTime expires = endpoint.LastSeenUtc.AddSeconds(HistorySeconds);
                    if (expires > truncatedUntilUtc) truncatedUntilUtc = expires;
                    expired.Add(endpoint);
                }
            }
            if (expired.Count != 0) {
                changed = true;
                // A large batch can expire at once after resume. Walk each affected
                // collection backwards once instead of searching it from the front per row.
                var affected = new HashSet<ProcessView>();
                foreach (var endpoint in expired) {
                    string key = DisplayProcessKey(endpoint.Record.Process);
                    recount.Add(processOwners[key]);
                    affected.Add(processes[key]);
                    endpoints.Remove(endpoint.Key);
                }
                foreach (var process in affected) {
                    var rows = process.Endpoints;
                    for (int i = rows.Count - 1; i >= 0; i--)
                        if (!endpoints.ContainsKey(rows[i].Key)) rows.RemoveAt(i);
                }
            }
            HistoryTruncated = truncatedUntilUtc != DateTime.MinValue && snapshot.CapturedAtUtc <= truncatedUntilUtc;
            foreach (var app in Applications.ToList()) {
                for (int i = app.Processes.Count - 1; i >= 0; i--) {
                    var process = app.Processes[i];
                    if (process.Endpoints.Count != 0) continue;
                    app.Processes.RemoveAt(i); processes.Remove(process.Key);
                    identityTimes.Remove(process.Key); processOwners.Remove(process.Key); changed = true;
                }
                if (app.Processes.Count == 0) { Applications.Remove(app); applications.Remove(app.Key); changed = true; } else if (recount.Contains(app)) changed |= app.Recount();
            }
            return changed;
        }
        private bool ApplyIdentity(string key, Pending item, HashSet<ApplicationView> recount)
        {
            bool changed = false;
            ProcessIdentity identity = item.Record.Process;
            ProcessView process;
            if (!processes.TryGetValue(key, out process)) {
                process = new ProcessView(identity, key); processes.Add(key, process); identityTimes[key] = item.Seen; changed = true;
            }
            else if (item.Current || identityTimes[key] <= item.Seen) {
                changed |= process.UpdateIdentity(identity); identityTimes[key] = item.Seen;
            }
            // Older historical records may have lacked path access. Use the newest
            // process identity so merging hidden history never moves it backwards.
            ApplicationView app;
            string appKey = process.Identity.StartTimeUtcTicks > 0 ? process.Identity.AppKey : key;
            if (!applications.TryGetValue(appKey, out app)) {
                app = new ApplicationView(process.Identity, appKey); applications.Add(app.Key, app); Applications.Add(app); changed = true;
            }
            else changed |= app.UpdateMetadata(process.Identity);
            ApplicationView owner;
            if (!processOwners.TryGetValue(key, out owner) || !Object.ReferenceEquals(owner, app)) {
                if (owner != null) { owner.Processes.Remove(process); recount.Add(owner); }
                app.Processes.Add(process); processOwners[key] = app; recount.Add(app); changed = true;
            }
            return changed;
        }
        private static string DisplayProcessKey(ProcessIdentity process)
        {
            // An unverified PID slot gives interaction continuity ONLY. It is not an
            // identity: raw InstanceId/endpoint keys retain their per-capture epoch,
            // and no absent unverified record is allowed into trusted history.
            return process.StartTimeUtcTicks > 0 ? process.InstanceId : "display-only:unverified-pid:" + process.ProcessId;
        }
        private static string DisplayEndpointKey(EndpointRecord record, Dictionary<string, int> duplicates)
        {
            if (record.Process.StartTimeUtcTicks > 0) return record.Key;
            string prefix = record.Process.InstanceId + "|";
            string tuple = record.Key != null && record.Key.StartsWith(prefix, StringComparison.Ordinal) ? record.Key.Substring(prefix.Length) :
                record.Protocol + "|" + record.AddressFamily + "|" + record.LocalAddress + ":" + record.LocalPort + "|" + record.RemoteAddress + ":" + record.RemotePort;
            string key = DisplayProcessKey(record.Process) + "|" + tuple;
            int count; duplicates.TryGetValue(key, out count); duplicates[key] = count + 1;
            return count == 0 ? key : key + "|duplicate:" + count;
        }
    }

    public static class ExecutableIcons
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint ExtractIconEx(string path, int index, IntPtr[] large, IntPtr[] small, uint count);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
        public static ImageSource Load(string path)
        {
            // Only local existing executable paths; never ask the shell to resolve a UNC target.
            if (String.IsNullOrEmpty(path) || path.StartsWith(@"\\")) return null;
            try { if (new DriveInfo(System.IO.Path.GetPathRoot(path)).DriveType != DriveType.Fixed || !File.Exists(path)) return null; } catch { return null; }
            IntPtr[] large = new IntPtr[1], small = new IntPtr[1];
            try {
                if (ExtractIconEx(path, 0, large, small, 1) == 0 || large[0] == IntPtr.Zero) return null;
                BitmapSource source = Imaging.CreateBitmapSourceFromHIcon(large[0], Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                source.Freeze(); return source;
            } catch { return null; }
            finally { if (large[0] != IntPtr.Zero) DestroyIcon(large[0]); if (small[0] != IntPtr.Zero && small[0] != large[0]) DestroyIcon(small[0]); }
        }
    }
}
