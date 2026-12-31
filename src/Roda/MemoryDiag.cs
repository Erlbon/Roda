// Diagnostic build only (branch claude/leak-diag, never merged): finds what grows when Roda leaks on LiberNT.
// Every 30 s a block goes to roda-memory.txt in the logs folder, on a thread of its own.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Threading;

namespace Roda
{
    internal static class MemoryDiag
    {
        private static readonly ConcurrentDictionary<string, long> _allocated = new ConcurrentDictionary<string, long>();
        private static readonly ConcurrentDictionary<string, long> _exceptions = new ConcurrentDictionary<string, long>();
        private static readonly ConcurrentDictionary<string, long> _dispatched = new ConcurrentDictionary<string, long>();
        [ThreadStatic] private static bool _inException;
        private static Listener _listener;

        public static void Start(Dispatcher ui, string file)
        {
            _listener = new Listener();
            AppDomain.CurrentDomain.FirstChanceException += (s, e) => Count(e.Exception);
            ui.Hooks.OperationStarted += (s, e) => Count(e.Operation);
            new Thread(() =>
            {
                Thread.Sleep(10_000);
                while (true)
                {
                    try { File.AppendAllText(file, Report()); }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    Thread.Sleep(30_000);
                }
            }) { IsBackground = true, Name = "MemoryDiag" }.Start();
        }

        private static string Report()
        {
            var text = new StringBuilder();
            string now = DateTime.Now.ToString("HH:mm:ss");
            void Section(string name, Func<IEnumerable<string>> lines)
            {
                // a part LiberNT cannot answer must not silence the others
                try { foreach (string line in lines()) text.AppendLine($"{now} {name}: {line}"); }
                catch (Exception ex) { text.AppendLine($"{now} {name}: failed, {ex.GetType().Name} {ex.Message}"); }
            }
            Section("totals", Totals);
            Section("handles", Handles);
            Section("memory", Memory);
            Section("thread starts", ThreadStarts);
            Section("alloc", () => Top(_allocated, 12, v => $"{v / 1024:n0} KB"));
            Section("threw", () => Top(_exceptions, 10, v => $"{v}x"));
            Section("ran", () => Top(_dispatched, 12, v => $"{v}x"));
            return text.ToString();
        }

        private static IEnumerable<string> Totals()
        {
            using var me = Process.GetCurrentProcess();
            var gc = GC.GetGCMemoryInfo();
            yield return $"ws={me.WorkingSet64 >> 20}MB private={me.PrivateMemorySize64 >> 20}MB gcheap={GC.GetTotalMemory(false) >> 20}MB gccommitted={gc.TotalCommittedBytes >> 20}MB";
            yield return $"gc={GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)} finalizers={gc.FinalizationPendingCount} threads={me.Threads.Count} handles={me.HandleCount} gdi={GetGuiResources(me.Handle, 0)} user={GetGuiResources(me.Handle, 1)}";
        }

        // what was counted since the last report, most first
        private static IEnumerable<string> Top(ConcurrentDictionary<string, long> counts, int most, Func<long, string> show)
        {
            var taken = new List<KeyValuePair<string, long>>();
            foreach (string key in counts.Keys)
                if (counts.TryRemove(key, out long value)) taken.Add(new KeyValuePair<string, long>(key, value));
            return taken.OrderByDescending(p => p.Value).Take(most).Select(p => $"{show(p.Value)} {Cut(p.Key, 160)}");
        }

        private static string Cut(string text, int length)
        {
            text = text.Replace('\r', ' ').Replace('\n', ' ');
            return text.Length <= length ? text : text.Substring(0, length);
        }

        private static void Count(Exception ex)
        {
            if (_inException) return;
            _inException = true;
            try
            {
                var frame = new StackTrace(ex, false).GetFrames().FirstOrDefault()?.GetMethod();
                _exceptions.AddOrUpdate($"{ex.GetType().Name} at {frame?.DeclaringType?.Name}.{frame?.Name}: {Cut(ex.Message, 80)}", 1, (_, n) => n + 1);
            }
            finally { _inException = false; }
        }

        private static void Count(DispatcherOperation operation)
        {
            object Field(string name) => typeof(DispatcherOperation).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(operation);
            var method = (Delegate)Field("_method");
            if (method == null) return;
            // a timer's tick says nothing by itself: name what the timer calls, and how often it is set to
            if (Field("_args") is DispatcherTimer timer
                && typeof(DispatcherTimer).GetField("Tick", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(timer) is Delegate tick)
            {
                foreach (Delegate one in tick.GetInvocationList())
                    Add($"timer {timer.Interval.TotalMilliseconds:0} ms {one.Method.DeclaringType?.FullName}.{one.Method.Name}");
            }
            else Add($"{method.Method.DeclaringType?.FullName}.{method.Method.Name} ({operation.Priority})");

            static void Add(string key) => _dispatched.AddOrUpdate(key, 1, (_, n) => n + 1);
        }

        private sealed class Listener : EventListener
        {
            protected override void OnEventSourceCreated(EventSource source)
            {
                if (source.Name == "Microsoft-Windows-DotNETRuntime") EnableEvents(source, EventLevel.Verbose, (EventKeywords)0x1);
            }

            protected override void OnEventWritten(EventWrittenEventArgs e)
            {
                if (e.EventName == null || !e.EventName.StartsWith("GCAllocationTick")) return;
                int type = e.PayloadNames.IndexOf("TypeName"), amount = e.PayloadNames.IndexOf("AllocationAmount64");
                if (type < 0 || amount < 0) return;
                long bytes = Convert.ToInt64(e.Payload[amount]);
                _allocated.AddOrUpdate((string)e.Payload[type], bytes, (_, n) => n + bytes);
            }
        }

        private static IEnumerable<string> Handles()
        {
            var types = new Dictionary<string, int>();
            var names = new Dictionary<string, int>();
            IntPtr buffer = Marshal.AllocHGlobal(4096);
            try
            {
                for (int value = 4; value < 0x10000; value += 4)
                {
                    string type = Query((IntPtr)value, 2, buffer);
                    if (type == null) continue;
                    types[type] = types.GetValueOrDefault(type) + 1;
                    // only the kinds whose name can be asked without hanging
                    if (type != "Key" && type != "Event" && type != "Section" && type != "Mutant" && type != "Semaphore") continue;
                    string name = type + " " + (Query((IntPtr)value, 1, buffer) ?? "(no name)");
                    names[name] = names.GetValueOrDefault(name) + 1;
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
            yield return Cut(string.Join(" ", types.OrderByDescending(p => p.Value).Select(p => $"{p.Key}={p.Value}")), 200);
            foreach (var p in names.OrderByDescending(p => p.Value).Take(8)) yield return $"{p.Value}x {Cut(p.Key, 170)}";
        }

        // both kinds of answer start with a UNICODE_STRING: its length in bytes, then the pointer to the text
        private static string Query(IntPtr handle, int kind, IntPtr buffer)
        {
            if (NtQueryObject(handle, kind, buffer, 4096, out _) != 0) return null;
            int length = Marshal.ReadInt16(buffer) & 0xFFFF;
            return length == 0 ? null : Marshal.PtrToStringUni(Marshal.ReadIntPtr(buffer, IntPtr.Size), length / 2);
        }

        private static IEnumerable<string> Memory()
        {
            var allocations = new Dictionary<IntPtr, long>();
            var regions = new List<(IntPtr of, long at, long length, uint protect)>();
            long reserved = 0, mapped = 0, image = 0;
            IntPtr size = (IntPtr)Marshal.SizeOf<MemoryInfo>();
            for (long address = 0; VirtualQuery((IntPtr)address, out MemoryInfo info, size) == size; address = (long)info.BaseAddress + (long)info.RegionSize)
            {
                if (info.State != 0x1000) continue;   // committed
                if (info.Type == 0x20000)
                {
                    allocations[info.AllocationBase] = allocations.GetValueOrDefault(info.AllocationBase) + (long)info.RegionSize;
                    reserved += (long)info.RegionSize;
                    regions.Add((info.AllocationBase, (long)info.BaseAddress, (long)info.RegionSize, info.Protect));
                }
                else if (info.Type == 0x40000) mapped += (long)info.RegionSize;
                else image += (long)info.RegionSize;
            }
            yield return $"private={reserved >> 20}MB mapped={mapped >> 20}MB image={image >> 20}MB private allocations={allocations.Count}";
            var bySize = allocations.Values.GroupBy(v => v >> 10).Select(g => (kb: g.Key, count: g.Count())).OrderByDescending(g => g.kb * g.count).Take(8);
            yield return "by size: " + string.Join(", ", bySize.Select(g => $"{g.count}x{g.kb}KB"));

            var fresh = allocations.Where(a => a.Value >= 1 << 20 && !_seen.Contains(a.Key)).OrderByDescending(a => a.Value).ToList();
            yield return $"new blocks of 1 MB or more since the last report: {fresh.Count}";
            _seen.UnionWith(allocations.Keys);
            foreach (var block in fresh.Take(3))
                foreach (string line in Contents(block.Key, block.Value, regions.Where(r => r.of == block.Key && (r.protect & 0x101) == 0)))
                    yield return line;
        }

        // what fills new memory: pointers into a module (an object's table, a return address) and the values and texts
        // that repeat name the part that asked for it
        private static IEnumerable<string> Contents(IntPtr block, long size, IEnumerable<(IntPtr of, long at, long length, uint protect)> regions)
        {
            var modules = Modules();
            var pointers = new Dictionary<ulong, int>();
            var values = new Dictionary<ulong, int>();
            var texts = new Dictionary<string, int>();
            long zero = 0, total = 0;
            string middle = "";
            foreach (var region in regions)
                for (long at = region.at; at < region.at + region.length; at += _buffer.Length)
                {
                    int want = (int)Math.Min(_buffer.Length, region.at + region.length - at);
                    if (!ReadProcessMemory((IntPtr)(-1), (IntPtr)at, _buffer, want, out IntPtr read)) continue;
                    foreach (ulong v in MemoryMarshal.Cast<byte, ulong>(_buffer.AsSpan(0, (int)read)))
                    {
                        total++;
                        if (v == 0) zero++;
                        else if (Module(modules, v) != null) Tally(pointers, v);
                        else Tally(values, v);
                    }
                    Texts(_buffer, (int)read, texts);
                    if (middle.Length == 0 && (int)read > 4096) middle = Convert.ToHexString(_buffer, (int)read / 2, 80);
                }
            yield return $"block {(long)block:x} {size >> 10}KB, {(total == 0 ? 0 : zero * 100 / total)}% zero";
            foreach (var p in pointers.OrderByDescending(p => p.Value).Take(10)) yield return $"  pointer {p.Value}x {Module(modules, p.Key)}";
            foreach (var p in values.OrderByDescending(p => p.Value).Take(6)) yield return $"  value {p.Value}x {p.Key:x16}";
            foreach (var p in texts.OrderByDescending(p => p.Value).Take(8)) yield return $"  text {p.Value}x {Cut(p.Key, 120)}";
            yield return "  middle " + middle;
        }

        private static void Tally<T>(Dictionary<T, int> counts, T key)
        {
            if (counts.TryGetValue(key, out int n)) counts[key] = n + 1;
            else if (counts.Count < 100_000) counts[key] = 1;
        }

        // runs of 8 printable characters or more, one byte or two bytes each
        private static void Texts(byte[] data, int length, Dictionary<string, int> texts)
        {
            foreach (int step in new[] { 1, 2 })
            {
                var run = new StringBuilder();
                for (int i = 0; i + step <= length; i += step)
                {
                    byte c = data[i];
                    if (c >= 32 && c < 127 && (step == 1 || data[i + 1] == 0)) { if (run.Length < 120) run.Append((char)c); continue; }
                    if (run.Length >= 8) Tally(texts, run.ToString());
                    run.Clear();
                }
            }
        }

        private static List<(ulong from, ulong to, string name)> Modules()
        {
            using var me = Process.GetCurrentProcess();
            return me.Modules.Cast<ProcessModule>()
                .Select(m => ((ulong)(long)m.BaseAddress, (ulong)(long)m.BaseAddress + (ulong)m.ModuleMemorySize, m.ModuleName)).ToList();
        }

        private static string Module(List<(ulong from, ulong to, string name)> modules, ulong address)
        {
            foreach (var m in modules)
                if (address >= m.from && address < m.to) return $"{m.name}+0x{address - m.from:x}";
            return null;
        }

        private static IEnumerable<string> ThreadStarts()
        {
            var modules = Modules();
            var starts = new Dictionary<string, int>();
            using var me = Process.GetCurrentProcess();
            foreach (ProcessThread thread in me.Threads)
            {
                IntPtr handle = OpenThread(0x40, false, thread.Id);   // THREAD_QUERY_INFORMATION
                if (handle == IntPtr.Zero) continue;
                if (NtQueryInformationThread(handle, 9, out IntPtr start, IntPtr.Size, IntPtr.Zero) == 0)   // the Win32 start address
                    Tally(starts, Module(modules, (ulong)(long)start) ?? "no module");
                CloseHandle(handle);
            }
            return starts.OrderByDescending(p => p.Value).Take(10).Select(p => $"{p.Value}x {p.Key}").ToList();
        }

        private static readonly HashSet<IntPtr> _seen = new HashSet<IntPtr>();
        private static readonly byte[] _buffer = new byte[1 << 20];

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryInfo
        {
            public IntPtr BaseAddress, AllocationBase;
            public uint AllocationProtect;
            public IntPtr RegionSize;
            public uint State, Protect, Type;
        }

        [DllImport("kernel32.dll")] private static extern IntPtr VirtualQuery(IntPtr address, out MemoryInfo info, IntPtr length);
        [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int flags);
        [DllImport("kernel32.dll")] private static extern bool ReadProcessMemory(IntPtr process, IntPtr from, byte[] to, int length, out IntPtr read);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(int access, bool inherit, int id);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("ntdll.dll")] private static extern int NtQueryInformationThread(IntPtr thread, int kind, out IntPtr value, int length, IntPtr needed);
        [DllImport("ntdll.dll")] private static extern int NtQueryObject(IntPtr handle, int kind, IntPtr buffer, int length, out int needed);
    }
}
