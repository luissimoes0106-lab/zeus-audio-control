using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ZeusAudioControl;

// Bateria real do Delux M900 Pro: receiver 2.4G 1d57:fa60, coleção
// vendor UsagePage 0x000A, input report 3 a cada ~2 s:
// 03 3d 40 <estado> <percent> (3d=M900PRO, 40=power, estado 2=cheio,
// 3=carregando com nível congelado). Leitura passiva, nada é enviado
// ao mouse. Protocolo documentado publicamente (omarchy-delux-m900).
internal static class DeluxBatteryReader
{
    public static async Task<(int Percent, bool Charging)?> ReadAsync()
    {
        try
        {
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            foreach (var path in Paths())
            {
                using var meta = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                if (!Matches(meta)) continue;
                using var handle = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
                if (handle.IsInvalid || !Matches(handle)) continue;
                using var reader = new FileStream(handle, FileAccess.Read, 64, isAsync: true);
                var buf = new byte[64];
                while (!budget.IsCancellationRequested)
                {
                    var read = await reader.ReadAsync(buf.AsMemory(), budget.Token).ConfigureAwait(false);
                    if (read >= 5 && MouseRules.ParseDeluxPower(buf.AsSpan(0, read)) is { } power)
                        return power;
                }
            }
        }
        catch { /* sem receiver/mouse dormindo: estado honesto null */ }
        return null;
    }

    private static bool Matches(SafeFileHandle h)
    {
        var a = new HidAttributes { Size = Marshal.SizeOf<HidAttributes>() };
        if (h.IsInvalid || !HidD_GetAttributes(h, ref a) || a.Vendor != 0x1d57 || a.Product != 0xfa60 ||
            !HidD_GetPreparsedData(h, out var d)) return false;
        try { return HidP_GetCaps(d, out var c) == 0x00110000 && c.Page == 0x000A; }
        finally { HidD_FreePreparsedData(d); }
    }

    private static IEnumerable<string> Paths()
    {
        HidD_GetHidGuid(out var hid);
        var devs = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, 0x12);
        if (devs == new IntPtr(-1)) yield break;
        try
        {
            for (uint i = 0; ; i++)
            {
                var e = new InterfaceData { Size = Marshal.SizeOf<InterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(devs, IntPtr.Zero, ref hid, i, ref e)) yield break;
                SetupDiGetDeviceInterfaceDetail(devs, ref e, IntPtr.Zero, 0, out var size, IntPtr.Zero);
                if (size is < 8 or > 65536) continue;
                var data = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.WriteInt32(data, IntPtr.Size == 8 ? 8 : 6);
                    if (SetupDiGetDeviceInterfaceDetail(devs, ref e, data, size, out _, IntPtr.Zero))
                    {
                        var path = Marshal.PtrToStringUni(IntPtr.Add(data, 4));
                        if (path is not null && path.Contains("vid_1d57", StringComparison.OrdinalIgnoreCase) &&
                            path.Contains("pid_fa60", StringComparison.OrdinalIgnoreCase)) yield return path;
                    }
                }
                finally { Marshal.FreeHGlobal(data); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(devs); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct InterfaceData { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Explicit, Size = 64)] private struct HidCaps { [FieldOffset(0)] public ushort Usage; [FieldOffset(2)] public ushort Page; }
    [StructLayout(LayoutKind.Sequential)] private struct HidAttributes { public int Size; public ushort Vendor, Product, Release; }
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool HidD_GetAttributes(SafeFileHandle d, ref HidAttributes a);
    [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool HidD_GetPreparsedData(SafeFileHandle d, out IntPtr data);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)] private static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] private static extern int HidP_GetCaps(IntPtr data, out HidCaps caps);
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string f, uint access, uint share, IntPtr sec, uint creation, uint flags, IntPtr template);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr p, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr d, IntPtr dev, ref Guid g, uint i, ref InterfaceData e);
    [DllImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr d, ref InterfaceData e, IntPtr detail, int size, out int required, IntPtr dev);
    [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr d);
}
