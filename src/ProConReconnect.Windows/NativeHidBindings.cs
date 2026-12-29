using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ProConReconnect.Windows;

internal delegate uint LocateNode(out uint node, string id, uint flags);
internal delegate uint ReadNodeId(uint node, StringBuilder buffer, int length, uint flags);
internal delegate uint ReadParent(out uint parent, uint node, uint flags);
internal delegate uint ReadNodeStatus(out uint status, out uint problem, uint node, uint flags);
internal delegate SafeFileHandle OpenHid(string path, uint access, uint share, IntPtr security, uint creation, uint attributes, IntPtr template);
internal delegate bool ReadHidAttributes(SafeFileHandle handle, ref NativeHid.HidAttributes attributes);
internal delegate bool ReadPreparsed(SafeFileHandle handle, out IntPtr data);
internal delegate int ReadCaps(IntPtr data, out NativeHid.HidCaps caps);

internal sealed class NativeHidBindings
{
    internal LocateNode Locate { get; init; } = NativeHid.CM_Locate_DevNodeW;
    internal ReadNodeId Id { get; init; } = NativeHid.CM_Get_Device_IDW;
    internal ReadParent Parent { get; init; } = NativeHid.CM_Get_Parent;
    internal ReadNodeStatus Status { get; init; } = NativeHid.CM_Get_DevNode_Status;
    internal OpenHid Open { get; init; } = NativeHid.CreateFileW;
    internal ReadHidAttributes Attributes { get; init; } = NativeHid.HidD_GetAttributes;
    internal ReadPreparsed Preparsed { get; init; } = NativeHid.HidD_GetPreparsedData;
    internal ReadCaps Caps { get; init; } = NativeHid.HidP_GetCaps;
    internal Func<IntPtr, bool> Free { get; init; } = NativeHid.HidD_FreePreparsedData;
    internal Func<int> LastError { get; init; } = Marshal.GetLastWin32Error;
}
