using System.Runtime.InteropServices;
using System.Windows;
namespace PresentationApp.Capture;

public sealed record MonitorInfo(string DeviceName, Rect Bounds, bool IsPrimary)
{
    public string Label => $"{DeviceName.Replace(@"\\.\DISPLAY", "Monitor ")} — {Bounds.Width:0} × {Bounds.Height:0}" + (IsPrimary ? " · Principal" : "");
}
public static class MonitorCatalog
{
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct NativeInfo
    {
        public int Size;
        public NativeRect Monitor, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }
    private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref NativeInfo info);
    [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    public static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        var previous = SetThreadDpiAwarenessContext(new IntPtr(-3));
        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, dc, rect, data) =>
            {
                var info = new NativeInfo { Size = Marshal.SizeOf<NativeInfo>() };
                if (GetMonitorInfo(handle, ref info))
                    monitors.Add(new MonitorInfo(info.Device, new Rect(info.Monitor.Left, info.Monitor.Top,
                        info.Monitor.Right - info.Monitor.Left, info.Monitor.Bottom - info.Monitor.Top), (info.Flags & 1) != 0));
                return true;
            }, IntPtr.Zero);
        }
        finally { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
        return monitors.OrderBy(m => m.DeviceName, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public static MonitorInfo? Resolve(string deviceName)
    {
        var monitors = GetMonitors();
        // Legacy sources select the primary display; missing explicit devices never capture a different display.
        return string.IsNullOrEmpty(deviceName)
            ? monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.FirstOrDefault()
            : monitors.FirstOrDefault(m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));
    }
}
