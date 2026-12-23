using System.Runtime.InteropServices;
using NervOS.Application.Ports;

namespace NervOS.Infrastructure;

// All counters are machine-wide. Never attribute a shared process to a single agent.
public sealed class WindowsMonitor : IResourceMonitor
{
    private long lastTotal, lastIdle;
    private IntPtr query, counter;
    private bool initialized, disposed;
    private readonly object gate = new();

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
    public static bool FullScreenGame() => SHQueryUserNotificationState(out var state) == 0 && state == 3;

    public static bool? OnBattery() => GetSystemPowerStatus(out var power) ? power.Ac switch
    {
        0 => true,
        1 => false,
        _ => null
    } : null;

    public ResourcesSample Sample()
    {
        lock (gate)
        {
            if (disposed) return new(null, null, null, null);
            int? cpu = null;
            if (GetActiveProcessorGroupCount() == 1 && GetSystemTimes(out var idle, out var kernel, out var user))
            {
                var total = kernel + user;
                var delta = total - lastTotal;
                var free = idle - lastIdle;
                if (lastTotal > 0 && delta > 0 && free >= 0 && free <= delta)
                    cpu = (int)Math.Round(100d * (delta - free) / delta);
                lastTotal = total;
                lastIdle = idle;
            }
            var memory = new Memory { Size = (uint)Marshal.SizeOf<Memory>() };
            int? ram = GlobalMemoryStatusEx(ref memory) && memory.Load <= 100 ? (int)memory.Load : null;
            return new(cpu, ram, ReadGpu(), OnBattery());
        }
    }

    private int? ReadGpu()
    {
        if (!initialized)
        {
            initialized = true;
            if (PdhOpenQueryW(null, 0, out query) != 0 ||
                PdhAddEnglishCounterW(query, @"\GPU Engine(*)\Utilization Percentage", 0, out counter) != 0)
                counter = IntPtr.Zero;
        }
        if (counter == IntPtr.Zero || PdhCollectQueryData(query) != 0) return null;
        uint size = 0;
        const uint format = 0x200, moreData = 0x800007D2;
        if (PdhGetFormattedCounterArrayW(counter, format, ref size, out _, IntPtr.Zero) != moreData ||
            size is 0 or > 16777216) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            var stride = Marshal.SizeOf<Item>();
            if (PdhGetFormattedCounterArrayW(counter, format, ref size, out var count, buffer) != 0 ||
                count > size / stride) return null;
            // Sum processes sharing a physical engine. Use the busiest engine, not a sum across engines.
            Dictionary<string, double> engines = [];
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<Item>(buffer + i * stride);
                var name = Marshal.PtrToStringUni(item.Name);
                if (name == null) continue;
                var start = name.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
                var end = name.IndexOf("_engtype_", StringComparison.OrdinalIgnoreCase);
                if (start < 0 || end <= start || item.Status > 1 || !double.IsFinite(item.Value) || item.Value < 0) continue;
                var engine = name[start..end];
                engines[engine] = engines.GetValueOrDefault(engine) + item.Value;
            }
            return engines.Count == 0 ? null : (int)Math.Round(Math.Min(100, engines.Values.Max()));
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (!disposed && query != IntPtr.Zero) PdhCloseQuery(query);
            disposed = true;
        }
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct Memory { public uint Size, Load; }
    [StructLayout(LayoutKind.Sequential, Size = 12)]
    private struct Power { public byte Ac; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Item { public IntPtr Name; public uint Status; public double Value; }

    [DllImport("kernel32.dll")] private static extern ushort GetActiveProcessorGroupCount();
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref Memory memory);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out Power status);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint PdhOpenQueryW(string? source, nuint data, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, nuint data, out IntPtr counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", ExactSpelling = true)] private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);
}
