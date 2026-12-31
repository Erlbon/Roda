// Diagnostic build only (branch claude/leak-diag, never merged): what piles up in the process heaps, and who asked
// for it. Every report walks the heaps and compares the blocks in use, by size, with the last walk. The first
// instructions of RtlAllocateHeap and RtlReAllocateHeap jump to a few of our own, which note the size and the stack of
// a middle-sized request and go on to the real function, so calls from inside ntdll are seen too. Native code, since
// managed code may not run inside an allocation the runtime itself makes.
// LiberNT's ntdll keeps memory for every load of a DLL with static TLS (LdrpGrowThreadTlsVector), so the loader is
// asked to tell of each load, and a DLL that is loaded a second time is pinned and never loaded again.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda
{
    internal static class HeapTrace
    {
        private const int Slots = 16384, Depth = 96, SlotBytes = 8 * (2 + Depth), Head = 64;
        private const int Smallest = 2048, Largest = 1 << 18;
        private const int Buckets = 1025;   // one a KB of block size, the last for everything of 1 MB or more
        private const int Jump = 12;        // mov rax, stub; jmp rax
        private static IntPtr _ring;
        private static string _hooked;
        private static readonly long[] _blocks = new long[Buckets], _bytes = new long[Buckets], _before = new long[Buckets];

        private sealed class Module
        {
            public long From, To;
            public string Name;
            public List<(long from, long to)> Code = new List<(long, long)>();
            public (int rva, string name)[] Exports;
        }

        public static void Hook()
        {
            _ring = VirtualAlloc(IntPtr.Zero, (IntPtr)(Head + Slots * SlotBytes), 0x3000, 0x04);
            IntPtr ntdll = NativeLibrary.Load("ntdll.dll");
            _hooked = Hook(ntdll, "RtlAllocateHeap", sizeInR9: false) + ", "   // (heap, flags, size)
                + Hook(ntdll, "RtlReAllocateHeap", sizeInR9: true);            // (heap, flags, memory, size)
        }

        private static string Hook(IntPtr ntdll, string name, bool sizeInR9)
        {
            IntPtr target = NativeLibrary.GetExport(ntdll, name);
            byte[] start = new byte[32];
            Marshal.Copy(target, start, 0, start.Length);
            int length = Prologue(start);
            if (length == 0) return $"{name} not hooked, it starts {Convert.ToHexString(start)}";
            var back = new List<byte>(start.Take(length));
            back.AddRange(new byte[] { 0xFF, 0x25, 0, 0, 0, 0 });              // jmp [the address that follows]
            back.AddRange(BitConverter.GetBytes((long)target + length));
            IntPtr stub = Stub(Runnable(back.ToArray()), sizeInR9);
            byte[] jump = new byte[] { 0x48, 0xB8 }.Concat(BitConverter.GetBytes((long)stub)).Concat(new byte[] { 0xFF, 0xE0 }).ToArray();
            if (!VirtualProtect(target, (IntPtr)Jump, 0x40, out uint old)) return $"{name} not hooked, its page stays read-only";
            Marshal.Copy(jump, 0, target, Jump);
            VirtualProtect(target, (IntPtr)Jump, old, out _);
            FlushInstructionCache((IntPtr)(-1), target, (IntPtr)Jump);
            return name + " hooked";
        }

        // the length of the whole instructions that the jump covers; only ones that do the same wherever they stand
        private static int Prologue(byte[] code)
        {
            int at = 0;
            while (at < Jump)
            {
                byte a = code[at], b = code[at + 1], c = code[at + 2];
                if (a >= 0x50 && a <= 0x57) at += 1;                                        // push
                else if ((a == 0x40 || a == 0x41) && b >= 0x50 && b <= 0x57) at += 2;
                else if (a == 0x48 && b == 0x81 && c == 0xEC) at += 7;                      // sub rsp, n
                else if (a == 0x48 && b == 0x83 && c == 0xEC) at += 4;
                else if ((a == 0x48 || a == 0x4C) && b == 0x89 && (c & 0xC7) == 0x44 && code[at + 3] == 0x24) at += 5;   // mov [rsp+n], register
                else if ((a == 0x48 || a == 0x4C) && b == 0x89 && (c & 0xC7) == 0x40) at += 4;   // mov [rax+n], register
                else if (a == 0x48 && b == 0x8B && c == 0xC4) at += 3;                      // mov rax, rsp
                else return 0;
            }
            return at;
        }

        // only rax, r10 and r11 are used: none of them carries an argument, and nothing is pushed, so there is no frame
        private static IntPtr Stub(IntPtr original, bool sizeInR9)
        {
            var code = new List<byte>();
            void Emit(params byte[] bytes) => code.AddRange(bytes);
            void Word(int value) => code.AddRange(BitConverter.GetBytes(value));
            void Long(long value) => code.AddRange(BitConverter.GetBytes(value));
            byte fromSize = sizeInR9 ? (byte)0xC8 : (byte)0xC0;

            Emit(0x4C, 0x89, fromSize);                     // mov rax, size
            Emit(0x48, 0x2D); Word(Smallest);               // sub rax, smallest
            Emit(0x48, 0x3D); Word(Largest - Smallest);     // cmp rax, range
            Emit(0x0F, 0x87); int skip = code.Count; Word(0);   // ja done
            Emit(0x49, 0xBB); Long((long)_ring);            // mov r11, ring
            Emit(0xB8); Word(1);                            // mov eax, 1
            Emit(0xF0, 0x41, 0x0F, 0xC1, 0x03);             // lock xadd [r11], eax
            Emit(0x25); Word(Slots - 1);                    // and eax, slots - 1
            Emit(0x69, 0xC0); Word(SlotBytes);              // imul eax, eax, slot size
            Emit(0x4D, 0x8D, 0x5C, 0x03, Head);             // lea r11, [r11 + rax + head]
            Emit(0x4C, 0x89, fromSize);                     // mov rax, size
            Emit(0x49, 0x89, 0x03);                         // mov [r11], rax
            Emit(0x65, 0x48, 0x8B, 0x04, 0x25); Word(8);    // mov rax, gs:[8] (top of this thread's stack)
            Emit(0x48, 0x29, 0xE0);                         // sub rax, rsp
            Emit(0x48, 0xC1, 0xE8, 0x03);                   // shr rax, 3
            Emit(0x48, 0x3D); Word(Depth);                  // cmp rax, depth
            Emit(0x76, 0x05);                               // jbe over the next
            Emit(0xB8); Word(Depth);                        // mov eax, depth
            Emit(0x49, 0x89, 0x43, 0x08);                   // mov [r11+8], rax
            Emit(0x31, 0xC0);                               // xor eax, eax
            int loop = code.Count;
            Emit(0x49, 0x3B, 0x43, 0x08);                   // cmp rax, [r11+8]
            Emit(0x73, 0x0E);                               // jae done
            Emit(0x4C, 0x8B, 0x14, 0xC4);                   // mov r10, [rsp+rax*8]
            Emit(0x4D, 0x89, 0x54, 0xC3, 0x10);             // mov [r11+rax*8+16], r10
            Emit(0x48, 0xFF, 0xC0);                         // inc rax
            Emit(0xEB, (byte)(loop - (code.Count + 2)));    // jmp loop
            int done = code.Count;
            Emit(0x48, 0xB8); Long((long)original);         // mov rax, original
            Emit(0xFF, 0xE0);                               // jmp rax

            byte[] all = code.ToArray();
            BitConverter.GetBytes(done - (skip + 4)).CopyTo(all, skip);
            return Runnable(all);
        }

        private static IntPtr Runnable(byte[] code)
        {
            IntPtr memory = VirtualAlloc(IntPtr.Zero, (IntPtr)code.Length, 0x3000, 0x40);
            Marshal.Copy(code, 0, memory, code.Length);
            FlushInstructionCache((IntPtr)(-1), memory, (IntPtr)code.Length);
            return memory;
        }

        public static IEnumerable<string> Report()
        {
            int asked = Marshal.ReadInt32(_ring), held = Math.Min(asked, Slots);
            var sizes = new long[held];
            for (int slot = 0; slot < held; slot++) sizes[slot] = Marshal.ReadInt64(_ring + Head + slot * SlotBytes);
            yield return $"{_hooked}; {asked} requests of {Smallest}-{Largest} bytes, {sizes.Sum() >> 20} MB, since the last report";

            foreach (string line in Walk()) yield return line;
            yield return "in use, by block size: " + string.Join(", ", Enumerable.Range(0, Buckets)
                .OrderByDescending(b => _bytes[b]).Take(8).Select(b => $"{b} KB x {_blocks[b]} = {_bytes[b] >> 20} MB"));

            var modules = Modules();
            var code = modules.SelectMany(m => m.Code).OrderBy(c => c.from).ToArray();
            long[] starts = code.Select(c => c.from).ToArray();
            bool Runs(long v)
            {
                int i = Array.BinarySearch(starts, v);
                if (i < 0) i = ~i - 1;
                return i >= 0 && v < code[i].to;
            }

            foreach (int bucket in Enumerable.Range(0, Buckets).OrderByDescending(b => _bytes[b] - _before[b]).Take(3))
            {
                // the first three callers tell one asker from another; further up, old values left on the stack differ
                var askers = new Dictionary<(long, long, long), (int n, long[] stack)>();
                int of = 0;
                for (int slot = 0; slot < held; slot++)
                {
                    if (Math.Min(sizes[slot] >> 10, Buckets - 1) != bucket) continue;
                    of++;
                    IntPtr at = _ring + Head + slot * SlotBytes;
                    int depth = (int)Math.Min(Depth, Marshal.ReadInt64(at + 8));
                    var stack = new long[12];
                    for (int i = 0, n = 0; i < depth && n < stack.Length; i++)
                    {
                        long v = Marshal.ReadInt64(at + 16 + 8 * i);
                        if (Runs(v)) stack[n++] = v;
                    }
                    var key = (stack[0], stack[1], stack[2]);
                    askers[key] = askers.TryGetValue(key, out var a) ? (a.n + 1, a.stack) : (1, stack);
                }
                yield return $"grew most: blocks of {bucket} KB, {(_bytes[bucket] - _before[bucket]) >> 20} MB more, "
                    + $"{_blocks[bucket]} in use, {of} requests of that size among the last {held}";
                foreach (var a in askers.Values.OrderByDescending(a => a.n).Take(3))
                {
                    yield return $"  {a.n}x asked from:";
                    foreach (long address in a.stack.Where(v => v != 0)) yield return "    " + Name(modules, address);
                }
            }
            Marshal.WriteInt32(_ring, 0);
        }

        private delegate void Notification(uint reason, IntPtr data, IntPtr context);
        private static Notification _notification;   // held, or the loader calls a collected delegate
        private static readonly ConcurrentDictionary<string, int> _loads = new ConcurrentDictionary<string, int>();
        private static readonly ConcurrentDictionary<string, int> _unloads = new ConcurrentDictionary<string, int>();
        private static readonly ConcurrentDictionary<string, bool> _loaded = new ConcurrentDictionary<string, bool>();
        private static readonly ConcurrentDictionary<string, bool> _pinned = new ConcurrentDictionary<string, bool>();
        private static readonly ConcurrentQueue<(string path, bool kept, long[] native, StackTrace managed)> _asked
            = new ConcurrentQueue<(string, bool, long[], StackTrace)>();
        private static string _listening;

        public static void PinReloads()
        {
            _notification = Notified;
            int status = LdrRegisterDllNotification(0, Marshal.GetFunctionPointerForDelegate(_notification), IntPtr.Zero, out _);
            _listening = status == 0 ? "listening" : $"not listening, status {status:x8}";
        }

        // runs under the loader's locks, on whichever thread loads
        private static void Notified(uint reason, IntPtr data, IntPtr context)
        {
            try
            {
                IntPtr name = Marshal.ReadIntPtr(data, 8);   // the full name, a UNICODE_STRING
                string path = Marshal.PtrToStringUni(Marshal.ReadIntPtr(name, 8), (ushort)Marshal.ReadInt16(name) / 2);
                (reason == 1 ? _loads : _unloads).AddOrUpdate(path, 1, (_, n) => n + 1);
                if (reason != 1 || _loaded.TryAdd(path, true) || !_pinned.TryAdd(path, true)) return;
                bool kept = GetModuleHandleExW(0x1 | 0x4, Marshal.ReadIntPtr(data, 24), out _);   // pin, by address
                _asked.Enqueue((path, kept, Stack(), new StackTrace()));
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        // this thread's stack as it is: an unwind gets lost between the loader's frames and the runtime's
        private static long[] Stack()
        {
            IntPtr context = Marshal.AllocHGlobal(1232);
            RtlCaptureContext(context);
            long rsp = Marshal.ReadInt64(context, 0x98);
            Marshal.FreeHGlobal(context);
            var region = new long[6];   // MEMORY_BASIC_INFORMATION: the base first, the size fourth
            VirtualQuery((IntPtr)rsp, region, (IntPtr)48);
            var stack = new long[Math.Min(8192, (region[0] + region[3] - rsp) / 8)];
            Marshal.Copy((IntPtr)rsp, stack, 0, stack.Length);
            return stack;
        }

        public static IEnumerable<string> Loads()
        {
            var loads = _loads.ToArray();
            var unloads = new Dictionary<string, int>(_unloads);
            _loads.Clear();
            _unloads.Clear();
            yield return $"{_listening}; {loads.Sum(p => p.Value)} loads and {unloads.Values.Sum()} unloads since the last report, {_pinned.Count} DLLs pinned so far";
            foreach (var p in loads.OrderByDescending(p => p.Value).Take(8))
                yield return $"{p.Value} loads, {unloads.GetValueOrDefault(p.Key)} unloads: {p.Key}" + (_pinned.ContainsKey(p.Key) ? " (pinned)" : "");
            var modules = Modules();
            while (_asked.TryDequeue(out var a))
            {
                yield return $"loaded again, {(a.kept ? "pinned" : "PIN FAILED")}: {a.path}";
                foreach (var frame in a.managed.GetFrames().Skip(1).Take(16))
                    yield return $"  managed {frame.GetMethod()?.DeclaringType?.FullName}.{frame.GetMethod()?.Name}";
                foreach (long address in a.native.Where(v => modules.Any(m => m.Code.Any(c => v >= c.from && v < c.to))).Take(48))
                    yield return "  stack " + Name(modules, address);
            }
        }

        // nothing in the walk may allocate from a heap it holds locked, so everything it fills is made beforehand
        private static List<string> Walk()
        {
            var heaps = new IntPtr[256];
            int count = Math.Min((int)GetProcessHeaps(heaps.Length, heaps), heaps.Length);
            var found = new (long blocks, long busy, long free, long committed, int segments, int error)[count];
            Array.Copy(_bytes, _before, Buckets);
            Array.Clear(_blocks);
            Array.Clear(_bytes);
            for (int i = 0; i < count; i++)
            {
                if (!HeapLock(heaps[i])) continue;
                var entry = default(HeapEntry);
                long blocks = 0, busy = 0, free = 0, committed = 0;
                int segments = 0;
                while (HeapWalk(heaps[i], ref entry))
                {
                    if ((entry.Flags & 4) != 0)
                    {
                        int bucket = (int)Math.Min(entry.Size >> 10, Buckets - 1);
                        _blocks[bucket]++;
                        _bytes[bucket] += entry.Size;
                        blocks++;
                        busy += entry.Size;
                    }
                    else if ((entry.Flags & 1) != 0) { segments++; committed += entry.Committed; }
                    else if (entry.Flags == 0) free += entry.Size;
                }
                int error = Marshal.GetLastWin32Error();
                HeapUnlock(heaps[i]);
                found[i] = (blocks, busy, free, committed, segments, error);
            }
            var lines = new List<string> { $"{count} heaps" };
            for (int i = 0; i < count; i++)
            {
                var f = found[i];
                if (f.busy + f.free < 4 << 20 && f.error == 259) continue;
                lines.Add($"heap {(long)heaps[i]:x}: {f.busy >> 20} MB in use in {f.blocks} blocks, {f.free >> 20} MB free, "
                    + $"{f.segments} segments with {f.committed >> 20} MB committed"
                    + (f.error == 259 ? "" : $", the walk stopped with error {f.error}"));
            }
            return lines;
        }

        private static List<Module> Modules()
        {
            var list = new List<Module>();
            using var me = Process.GetCurrentProcess();
            foreach (ProcessModule m in me.Modules)
            {
                var module = new Module { From = (long)m.BaseAddress, To = (long)m.BaseAddress + m.ModuleMemorySize, Name = m.ModuleName };
                IntPtr at = m.BaseAddress, header = at + Marshal.ReadInt32(at, 0x3C);
                int sections = (ushort)Marshal.ReadInt16(header, 6), optional = (ushort)Marshal.ReadInt16(header, 20);
                for (int i = 0; i < sections; i++)
                {
                    IntPtr section = header + 24 + optional + 40 * i;
                    if ((Marshal.ReadInt32(section, 36) & 0x20000000) == 0) continue;   // runs code
                    long from = module.From + Marshal.ReadInt32(section, 12);
                    module.Code.Add((from, from + Marshal.ReadInt32(section, 8)));
                }
                list.Add(module);
            }
            return list;
        }

        // module+offset, and the nearest exported name below it where there is one
        private static string Name(List<Module> modules, long address)
        {
            Module m = modules.FirstOrDefault(x => address >= x.From && address < x.To);
            if (m == null) return address.ToString("x");
            int rva = (int)(address - m.From);
            m.Exports ??= Exports((IntPtr)m.From);
            var near = m.Exports.LastOrDefault(e => e.rva <= rva);
            return $"{m.Name}+0x{rva:x}" + (near.name == null ? "" : $" ({near.name}+0x{rva - near.rva:x})");
        }

        private static (int rva, string name)[] Exports(IntPtr at)
        {
            IntPtr header = at + Marshal.ReadInt32(at, 0x3C);
            int table = Marshal.ReadInt32(header, 24 + 112);
            if (table == 0) return Array.Empty<(int, string)>();
            IntPtr directory = at + table;
            int names = Marshal.ReadInt32(directory, 24);
            IntPtr functions = at + Marshal.ReadInt32(directory, 28), nameList = at + Marshal.ReadInt32(directory, 32), ordinals = at + Marshal.ReadInt32(directory, 36);
            return Enumerable.Range(0, names)
                .Select(i => (rva: Marshal.ReadInt32(functions, 4 * (ushort)Marshal.ReadInt16(ordinals, 2 * i)),
                              name: Marshal.PtrToStringAnsi(at + Marshal.ReadInt32(nameList, 4 * i))))
                .OrderBy(e => e.rva).ToArray();
        }

        // PROCESS_HEAP_ENTRY: the fields the walk reads
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        private struct HeapEntry
        {
            [FieldOffset(8)] public uint Size;
            [FieldOffset(14)] public ushort Flags;
            [FieldOffset(16)] public uint Committed;
        }

        [DllImport("ntdll.dll")] private static extern int LdrRegisterDllNotification(int flags, IntPtr function, IntPtr context, out IntPtr cookie);
        [DllImport("ntdll.dll")] private static extern void RtlCaptureContext(IntPtr context);
        [DllImport("kernel32.dll")] private static extern IntPtr VirtualQuery(IntPtr address, long[] information, IntPtr length);
        [DllImport("kernel32.dll")] private static extern bool GetModuleHandleExW(int flags, IntPtr address, out IntPtr module);
        [DllImport("kernel32.dll")] private static extern uint GetProcessHeaps(int count, IntPtr[] heaps);
        [DllImport("kernel32.dll")] private static extern bool HeapLock(IntPtr heap);
        [DllImport("kernel32.dll")] private static extern bool HeapUnlock(IntPtr heap);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool HeapWalk(IntPtr heap, ref HeapEntry entry);
        [DllImport("kernel32.dll")] private static extern IntPtr VirtualAlloc(IntPtr address, IntPtr size, int type, int protect);
        [DllImport("kernel32.dll")] private static extern bool VirtualProtect(IntPtr address, IntPtr size, uint protect, out uint old);
        [DllImport("kernel32.dll")] private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, IntPtr size);
    }
}
