using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ProConReconnect.Windows.Tests;

internal sealed class NativeHidFixture
{
    internal List<string> Nodes { get; } = [@"BTHENUM\DEV_A1B2C3D41234\instance"];
    internal string? Failure { get; set; }
    internal ushort Vendor { get; set; } = 0x057E;
    internal ushort Product { get; set; } = 0x2009;
    internal ushort Usage { get; set; } = 5;
    internal ushort Page { get; set; } = 1;
    internal uint Status { get; set; } = 8;
    internal uint Problem { get; set; }
    internal bool Cycle { get; set; }
    internal int IdReads { get; private set; }
    internal int Opens { get; private set; }
    internal int Frees { get; private set; }
    internal uint? StatusNode { get; private set; }
    internal SafeFileHandle? Handle { get; private set; }
    internal string? OpenedPath { get; private set; }

    internal NativeHidBindings Api => new()
    {
        Locate = Locate, Id = Id, Parent = Parent, Status = ReadStatus,
        Open = (path, access, share, security, creation, attributes, template) =>
        {
            Assert.Equal((0U, 3U, IntPtr.Zero, 3U, 0U, IntPtr.Zero), (access, share, security, creation, attributes, template));
            OpenedPath = path;
            Opens++;
            return Handle = new SafeFileHandle(Failure == "open" ? new IntPtr(-1) : new IntPtr(42), ownsHandle: false);
        },
        Attributes = ReadAttributes, Preparsed = ReadPreparsed, Caps = ReadCaps,
        Free = value => { Assert.Equal(new IntPtr(17), value); Frees++; return true; },
        LastError = () => 32
    };

    private LocateNode Locate => (out uint node, string id, uint flags) =>
    {
        Assert.Equal("hid-instance", id);
        Assert.Equal(0U, flags);
        node = 1;
        return Failure == "locate" ? 1U : 0;
    };

    private ReadNodeId Id => (uint node, StringBuilder buffer, int length, uint flags) =>
    {
        Assert.Equal(512, length);
        Assert.Equal(0U, flags);
        IdReads++;
        Assert.InRange(IdReads, 1, 21);
        buffer.Append(Nodes[checked((int)node - 1)]);
        return Failure == "id" ? 1U : 0;
    };

    private ReadParent Parent => (out uint parent, uint node, uint flags) =>
    {
        Assert.Equal(0U, flags);
        parent = Cycle ? node : node + 1;
        if (Failure == "parent") return 5;
        return parent > Nodes.Count ? 0x0DU : 0;
    };

    private ReadNodeStatus ReadStatus => (out uint status, out uint problem, uint node, uint flags) =>
    {
        Assert.Equal(0U, flags);
        StatusNode = node;
        status = Status;
        problem = Problem;
        return Failure == "status" ? 1U : 0;
    };

    private ReadHidAttributes ReadAttributes => (SafeFileHandle handle, ref NativeHid.HidAttributes attributes) =>
    {
        Assert.Same(Handle, handle);
        Assert.Equal(Marshal.SizeOf<NativeHid.HidAttributes>(), attributes.Size);
        attributes.VendorId = Vendor;
        attributes.ProductId = Product;
        return Failure != "attributes";
    };

    private ReadPreparsed ReadPreparsed => (SafeFileHandle handle, out IntPtr value) =>
    {
        Assert.Same(Handle, handle);
        value = new IntPtr(17);
        return Failure != "preparsed";
    };

    private ReadCaps ReadCaps => (IntPtr value, out NativeHid.HidCaps caps) =>
    {
        Assert.Equal(new IntPtr(17), value);
        caps = new() { Usage = Usage, UsagePage = Page };
        return Failure == "caps" ? 0 : 0x00110000;
    };
}
