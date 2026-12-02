using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace NetPeek.Core
{
    internal sealed class NativeProcesses : IProcessSource
    {
        private const uint QueryLimitedInformation = 0x1000;
        private static readonly char[] InvalidFileNameChars = System.IO.Path.GetInvalidFileNameChars();
        private int[] ids = new int[1024];
        private readonly StringBuilder shortPath = new StringBuilder(260);

        [DllImport("psapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumProcesses([Out] int[] ids, int size, out int needed);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
        public Dictionary<int, long> CaptureStartTimes()
        {
            int needed = 0;
            while (true)
            {
                if (!EnumProcesses(ids, ids.Length * 4, out needed)) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (needed < ids.Length * 4) break;
                if (ids.Length == 131072) throw new InvalidOperationException("进程数量超出安全范围");
                ids = new int[ids.Length * 2];
            }
            var result = new Dictionary<int, long>(needed / 4);
            for (int i = 0; i < needed / 4; i++)
            {
                int pid = ids[i];
                if (pid <= 0) continue;
                IntPtr handle = OpenProcess(QueryLimitedInformation, false, pid);
                if (handle == IntPtr.Zero) continue;
                try {
                    long start;
                    int error;
                    if (TryGetRunningStartTime(handle, out start, out error)) result[pid] = start;
                } finally { CloseHandle(handle); }
            }
            return result;
        }
        internal static string NormalizeImagePath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) throw new ArgumentException("进程路径为空");
            // Normalize extended UNC before removing the generic extended-path prefix.
            // This is lexical only: never open the file or contact its server/share.
            path = path.Replace('/', '\\');
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) path = @"\\" + path.Substring(8);
            else if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) path = path.Substring(4);
            bool drive = path.Length >= 3 && (path[0] >= 'A' && path[0] <= 'Z' || path[0] >= 'a' && path[0] <= 'z') && path[1] == ':' && path[2] == '\\';
            bool unc = path.StartsWith(@"\\", StringComparison.Ordinal) && !path.StartsWith(@"\\.\", StringComparison.Ordinal) && !path.StartsWith(@"\\?\", StringComparison.Ordinal);
            if (!drive && !unc) throw new ArgumentException("进程路径不是完整绝对路径");
            // Avoid GetFullPath's legacy short-name expansion on network paths.
            // Normalize only path syntax, never resolve files, links or 8.3 aliases.
            string[] parts = path.Substring(drive ? 3 : 2).Split('\\');
            List<string> normalized = new List<string>();
            int rootParts = drive ? 0 : 2;
            foreach (string part in parts) {
                if (part.Length == 0 || part == ".") {
                    if (normalized.Count < rootParts) throw new ArgumentException("UNC 服务器或共享名无效");
                    continue;
                }
                if (part == "..") {
                    if (normalized.Count < rootParts) throw new ArgumentException("UNC 服务器或共享名无效");
                    if (normalized.Count > rootParts) normalized.RemoveAt(normalized.Count - 1);
                    continue;
                }
                if (part.IndexOfAny(InvalidFileNameChars) >= 0) throw new ArgumentException("进程路径包含无效字符");
                normalized.Add(part);
            }
            if (normalized.Count <= rootParts) throw new ArgumentException("进程路径缺少可执行文件名");
            return (drive ? path.Substring(0, 3) : @"\\") + String.Join(@"\", normalized);
        }
        private static bool TryGetRunningStartTime(IntPtr handle, out long start, out int error)
        {
            start = 0; error = 0;
            long creation, exit, kernel, user;
            if (!GetProcessTimes(handle, out creation, out exit, out kernel, out user)) {
                error = Marshal.GetLastWin32Error(); return false;
            }
            if (exit != 0) return false;
            start = DateTime.FromFileTimeUtc(creation).Ticks;
            return true;
        }

        public ProcessObservation Read(int pid)
        {
            ProcessObservation result = new ProcessObservation();
            if (pid <= 0) { result.Error = "系统未提供可验证的进程归属"; return result; }
            IntPtr handle = OpenProcess(QueryLimitedInformation, false, pid);
            if (handle == IntPtr.Zero) { result.Error = "进程已退出或访问受限 (Win32 " + Marshal.GetLastWin32Error() + ")"; return result; }
            try
            {
                long start;
                int error;
                if (!TryGetRunningStartTime(handle, out start, out error)) {
                    result.Error = error == 0 ? "进程已退出" : "无法校验进程启动时间 (Win32 " + error + ")";
                    return result;
                }
                result.StartTimeUtcTicks = start;
                StringBuilder path = shortPath;
                path.Clear();
                int length = path.Capacity;
                bool found = QueryFullProcessImageName(handle, 0, path, ref length);
                error = found ? 0 : Marshal.GetLastWin32Error();
                if (error == 122) {
                    length = 32768;
                    path = new StringBuilder(length);
                    found = QueryFullProcessImageName(handle, 0, path, ref length);
                    error = found ? 0 : Marshal.GetLastWin32Error();
                }
                if (found) result.Path = path.ToString();
                else result.Error = "进程路径访问受限 (Win32 " + error + ")";
                // A process may exit while its path is read. Keep identity only if still alive.
                if (!TryGetRunningStartTime(handle, out start, out error)) {
                    result.StartTimeUtcTicks = 0; result.Path = null; result.Error = "采集过程中进程已退出";
                }
                return result;
            }
            finally { CloseHandle(handle); }
        }
    }
}
