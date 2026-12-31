// Diagnostic build only (branch claude/leak-diag, never merged): who asks the process heaps for the memory that
// grows. Every module's imports of RtlAllocateHeap and RtlReAllocateHeap are pointed at a few instructions of our own,
// which note the size and the stack of a middle-sized request and go on to the real function. Native code, since
// managed code may not run inside an allocation the runtime itself makes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda
{
    internal static class HeapTrace
    {
        private const int Slots = 2048, Depth = 96, SlotBytes = 8 * (2 + Depth), Head = 64;
        private const int Smallest = 2048, Largest = 1 << 18;
        private static IntPtr _ring;
        private static readonly List<(IntPtr target, IntPtr stub)> _hooks = new List<(IntPtr, IntPtr)>();

        private sealed class Module
        {
            public long From, To;
            public string Name;
            public List<(long from, long to)> Code = new List<(long, long)>();
            public (int rva, string name)[] Exports;
        }

        public static IEnumerable<string> Report()
        {
            var modules = Modules();
            if (_ring == IntPtr.Zero) Make();
            int patched = Patch(modules);
            int asked = Marshal.ReadInt32(_ring);
            var groups = new Dictionary<string, (int n, long bytes, long least, long most, long[] stack)>();
            for (int slot = 0; slot < Math.Min(asked, Slots); slot++)
            {
                IntPtr at = _ring + Head + slot * SlotBytes;
                long size = Marshal.ReadInt64(at);
                int count = (int)Math.Min(Depth, Marshal.ReadInt64(at + 8));
                long[] stack = Enumerable.Range(0, count).Select(i => Marshal.ReadInt64(at + 16 + 8 * i))
                    .Where(v => modules.Any(m => m.Code.Any(c => v >= c.from && v < c.to))).Take(12).ToArray();
                string key = string.Join(" ", stack.Take(8));
                if (!groups.TryGetValue(key, out var g)) g = (0, 0, long.MaxValue, 0, stack);
                groups[key] = (g.n + 1, g.bytes + size, Math.Min(g.least, size), Math.Max(g.most, size), g.stack);
            }
            Marshal.WriteInt32(_ring, 0);
            yield return $"{asked} requests of {Smallest}-{Largest} bytes since the last report, {patched} imports patched now";
            foreach (var g in groups.Values.OrderByDescending(g => g.bytes).Take(4))
            {
                yield return $"{g.n}x, {g.bytes >> 10}KB, sizes {g.least}-{g.most}, asked from:";
                foreach (long address in g.stack) yield return "  " + Name(modules, address);
            }
        }

        private static void Make()
        {
            _ring = VirtualAlloc(IntPtr.Zero, (IntPtr)(Head + Slots * SlotBytes), 0x3000, 0x04);
            IntPtr ntdll = NativeLibrary.Load("ntdll.dll");
            IntPtr allocate = NativeLibrary.GetExport(ntdll, "RtlAllocateHeap"), again = NativeLibrary.GetExport(ntdll, "RtlReAllocateHeap");
            _hooks.Add((allocate, Stub(allocate, sizeInR9: false)));   // (heap, flags, size)
            _hooks.Add((again, Stub(again, sizeInR9: true)));          // (heap, flags, memory, size)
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
            IntPtr memory = VirtualAlloc(IntPtr.Zero, (IntPtr)all.Length, 0x3000, 0x40);
            Marshal.Copy(all, 0, memory, all.Length);
            FlushInstructionCache((IntPtr)(-1), memory, (IntPtr)all.Length);
            return memory;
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

        // modules loaded since the last time are patched at this one
        private static int Patch(List<Module> modules)
        {
            int patched = 0;
            foreach (Module module in modules)
            {
                IntPtr at = (IntPtr)module.From, header = at + Marshal.ReadInt32(at, 0x3C);
                int imports = Marshal.ReadInt32(header, 24 + 112 + 8);
                if (imports == 0) continue;
                for (IntPtr entry = at + imports; Marshal.ReadInt32(entry, 16) != 0; entry += 20)
                    for (IntPtr thunk = at + Marshal.ReadInt32(entry, 16); Marshal.ReadIntPtr(thunk) != IntPtr.Zero; thunk += 8)
                        foreach (var (target, stub) in _hooks)
                        {
                            if (Marshal.ReadIntPtr(thunk) != target) continue;
                            if (!VirtualProtect(thunk, (IntPtr)8, 0x04, out uint old)) continue;
                            Marshal.WriteIntPtr(thunk, stub);
                            VirtualProtect(thunk, (IntPtr)8, old, out _);
                            patched++;
                        }
            }
            return patched;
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

        [DllImport("kernel32.dll")] private static extern IntPtr VirtualAlloc(IntPtr address, IntPtr size, int type, int protect);
        [DllImport("kernel32.dll")] private static extern bool VirtualProtect(IntPtr address, IntPtr size, uint protect, out uint old);
        [DllImport("kernel32.dll")] private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, IntPtr size);
    }
}
