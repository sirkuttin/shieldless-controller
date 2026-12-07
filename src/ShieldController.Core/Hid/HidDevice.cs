using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using static ShieldController.Core.Hid.HidNative;

namespace ShieldController.Core.Hid;

/// <summary>An open HID device that reads input reports and writes output reports asynchronously.</summary>
public sealed class HidDevice : IDisposable
{
    private readonly SafeFileHandle _handle;
    private readonly FileStream _stream;

    private HidDevice(string path, SafeFileHandle handle, HIDP_CAPS caps, string product)
    {
        Path = path;
        _handle = handle;
        _stream = new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0, isAsync: true);
        InputReportLength = caps.InputReportByteLength;
        OutputReportLength = caps.OutputReportByteLength;
        Product = product;
    }

    public string Path { get; }
    public string Product { get; }
    public int InputReportLength { get; }
    public int OutputReportLength { get; }

    /// <summary>Returns the device interface paths of all present HID devices with the given vendor and product ID.</summary>
    public static IReadOnlyList<string> FindPaths(ushort vendorId, ushort productId)
    {
        var result = new List<string>();
        HidD_GetHidGuid(out var hidGuid);
        nint set = SetupDiGetClassDevs(ref hidGuid, 0, 0, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == -1)
            return result;
        try
        {
            for (int i = 0; ; i++)
            {
                var data = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>() };
                if (!SetupDiEnumDeviceInterfaces(set, 0, ref hidGuid, i, ref data))
                    break;
                string? path = GetInterfacePath(set, ref data);
                if (path is null)
                    continue;
                using var probe = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, 0, OPEN_EXISTING, 0, 0);
                if (probe.IsInvalid)
                    continue;
                var attrs = new HIDD_ATTRIBUTES { Size = Marshal.SizeOf<HIDD_ATTRIBUTES>() };
                if (HidD_GetAttributes(probe, ref attrs) && attrs.VendorID == vendorId && attrs.ProductID == productId)
                    result.Add(path);
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return result;
    }

    /// <summary>Returns the device instance ID (e.g. <c>HID\VID_0955&amp;PID_7214\...</c>) behind a device interface path.</summary>
    public static string? GetInstanceId(string path)
    {
        var key = DEVPKEY_Device_InstanceId;
        uint size = 0;
        int cr = CM_Get_Device_Interface_PropertyW(path, ref key, out _, null, ref size, 0);
        if (cr != CR_BUFFER_SMALL || size == 0)
            return null;
        var buffer = new byte[size];
        cr = CM_Get_Device_Interface_PropertyW(path, ref key, out _, buffer, ref size, 0);
        if (cr != CR_SUCCESS)
            return null;
        return System.Text.Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0');
    }

    /// <summary>Opens a HID device for shared read/write access.</summary>
    public static HidDevice Open(string path)
    {
        var handle = CreateFile(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE, 0, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, 0);
        if (handle.IsInvalid)
            throw new IOException($"Could not open HID device (Win32 error {Marshal.GetLastWin32Error()}): {path}");
        try
        {
            if (!HidD_GetPreparsedData(handle, out nint preparsed))
                throw new IOException($"Could not read HID descriptor (Win32 error {Marshal.GetLastWin32Error()}): {path}");
            HIDP_CAPS caps;
            try
            {
                if (HidP_GetCaps(preparsed, out caps) != HIDP_STATUS_SUCCESS)
                    throw new IOException($"Could not read HID capabilities: {path}");
            }
            finally
            {
                HidD_FreePreparsedData(preparsed);
            }
            var buffer = new char[128];
            string product = HidD_GetProductString(handle, buffer, buffer.Length * 2) ? new string(buffer).TrimEnd('\0') : "";
            return new HidDevice(path, handle, caps, product);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Waits for the next input report. The first byte is the report ID.</summary>
    public async Task<byte[]> ReadReportAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[InputReportLength];
        int read = await _stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (read == 0)
            throw new IOException("HID device returned no data (disconnected?).");
        return read == buffer.Length ? buffer : buffer[..read];
    }

    /// <summary>Writes an output report. The first byte must be the report ID; the report is zero-padded to the device's length.</summary>
    public async Task WriteReportAsync(ReadOnlyMemory<byte> report, CancellationToken cancellationToken)
    {
        if (report.Length > OutputReportLength)
            throw new ArgumentException($"Report is {report.Length} bytes; device accepts {OutputReportLength}.", nameof(report));
        var buffer = new byte[OutputReportLength];
        report.CopyTo(buffer);
        await _stream.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _stream.Dispose();
        _handle.Dispose();
    }

    private static string? GetInterfacePath(nint set, ref SP_DEVICE_INTERFACE_DATA data)
    {
        SetupDiGetDeviceInterfaceDetail(set, ref data, 0, 0, out int required, 0);
        if (required == 0)
            return null;
        nint buffer = Marshal.AllocHGlobal(required);
        try
        {
            // SP_DEVICE_INTERFACE_DETAIL_DATA.cbSize: 8 on 64-bit, 6 on 32-bit.
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
            if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, out _, 0))
                return null;
            return Marshal.PtrToStringUni(buffer + 4);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
