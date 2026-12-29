using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using ProConReconnect.Core;

namespace ProConReconnect.Windows;

internal static partial class NativeHid
{
    internal sealed record Match(BluetoothAddress Address, HidObservation Observation);

    internal static Match? Inspect(string instanceId, string interfacePath, BluetoothAddress? target)
        => Inspect(new NativeHidBindings(), instanceId, interfacePath, target);

    internal static Match? Inspect(NativeHidBindings api, string instanceId, string interfacePath, BluetoothAddress? target)
    {
        if (api.Locate(out uint node, instanceId, 0) != 0)
            throw new InvalidOperationException("Could not resolve a present HID devnode.");

        uint hidNode = node;
        BluetoothAddress? address = null;
        for (int depth = 0; depth < 20; depth++)
        {
            var id = new StringBuilder(512);
            if (api.Id(node, id, id.Capacity, 0) != 0)
                throw new InvalidOperationException("Could not inspect HID ancestry.");
            if (AddressFromAncestor(id.ToString()) is { } found)
            {
                address = found;
                break;
            }
            uint parentResult = api.Parent(out uint parent, node, 0);
            if (parentResult == 0x0D) break; // CR_NO_SUCH_DEVNODE: root has no parent.
            if (parentResult != 0) throw new InvalidOperationException("Could not inspect HID parent.");
            node = parent;
        }
        // USB and virtual interfaces cannot establish Bluetooth identity or availability.
        if (address is null || (target is not null && address != target)) return null;

        using var handle = api.Open(interfacePath, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception(api.LastError());
        var attributes = new HidAttributes { Size = Marshal.SizeOf<HidAttributes>() };
        if (!api.Attributes(handle, ref attributes))
            throw new System.ComponentModel.Win32Exception(api.LastError());
        if (attributes.VendorId != 0x057E || attributes.ProductId != 0x2009) return null;

        if (!api.Preparsed(handle, out var preparsed))
            throw new System.ComponentModel.Win32Exception(api.LastError());
        try
        {
            if (api.Caps(preparsed, out var caps) != 0x00110000) // HIDP_STATUS_SUCCESS
                throw new InvalidOperationException("Could not inspect HID collection capabilities.");
            if (caps.UsagePage != 1 || caps.Usage is not (4 or 5)) return null; // Generic Desktop joystick/gamepad
        }
        finally { api.Free(preparsed); }

        uint result = api.Status(out uint status, out uint problem, hidNode, 0);
        if (result != 0) return new Match(address, new(true, null, null));
        bool healthy = (status & 0x8) != 0 && (status & 0x400) == 0 && problem == 0; // DN_STARTED, DN_HAS_PROBLEM
        return new Match(address, new(true, healthy, checked((int)problem)));
    }

    internal static BluetoothAddress? AddressFromAncestor(string id)
    {
        var match = BluetoothAncestor().Match(id);
        if (!match.Success) return null;
        BluetoothAddress.TryParse(match.Groups[1].Value, out var address);
        return address;
    }

    [GeneratedRegex(@"\ABTHENUM\\DEV_([0-9A-F]{12})(?:\\|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex BluetoothAncestor();

    [StructLayout(LayoutKind.Sequential)]
    internal struct HidAttributes
    {
        public int Size;
        public ushort VendorId;
        public ushort ProductId;
        public ushort VersionNumber;
    }

    // HIDP_CAPS has 32 USHORT fields, including its reserved array.
    [StructLayout(LayoutKind.Explicit, Size = 64)]
    internal struct HidCaps
    {
        [FieldOffset(0)] public ushort Usage;
        [FieldOffset(2)] public ushort UsagePage;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    internal static extern uint CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    internal static extern uint CM_Get_Device_IDW(uint devInst, StringBuilder buffer, int bufferLength, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    internal static extern uint CM_Get_Parent(out uint parent, uint devInst, uint flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true)]
    internal static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    internal static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint creation, uint attributes, IntPtr template);
    [DllImport("hid.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static extern bool HidD_GetAttributes(SafeFileHandle handle, ref HidAttributes attributes);
    [DllImport("hid.dll", SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsed);
    [DllImport("hid.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    internal static extern bool HidD_FreePreparsedData(IntPtr preparsed);
    [DllImport("hid.dll", ExactSpelling = true)]
    internal static extern int HidP_GetCaps(IntPtr preparsed, out HidCaps caps);
}
