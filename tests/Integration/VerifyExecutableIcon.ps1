param(
    [Parameter(Mandatory = $true)]
    [string] $ExecutablePath
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $ExecutablePath -PathType Leaf)) {
    throw "Executable not found: $ExecutablePath"
}

$source = @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class PeIconInspector
{
    private const uint LoadLibraryAsDataFile = 0x00000002;
    private static readonly IntPtr RtIcon = new IntPtr(3);
    private static readonly IntPtr RtGroupIcon = new IntPtr(14);

    [UnmanagedFunctionPointer(CallingConvention.Winapi, CharSet = CharSet.Unicode)]
    private delegate bool EnumResourceNamesCallback(
        IntPtr module, IntPtr type, IntPtr name, IntPtr parameter);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(
        string fileName, IntPtr fileHandle, uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeLibrary(IntPtr module);

    [DllImport("kernel32.dll", EntryPoint = "EnumResourceNamesW", SetLastError = true)]
    private static extern bool EnumResourceNames(
        IntPtr module, IntPtr type, EnumResourceNamesCallback callback, IntPtr parameter);

    [DllImport("kernel32.dll", EntryPoint = "FindResourceW", SetLastError = true)]
    private static extern IntPtr FindResource(IntPtr module, IntPtr name, IntPtr type);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LoadResource(IntPtr module, IntPtr resource);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LockResource(IntPtr resourceData);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint SizeofResource(IntPtr module, IntPtr resource);

    private static int ReadUInt16(IntPtr pointer, int offset) =>
        Marshal.ReadInt16(pointer, offset) & 0xffff;

    private static uint ReadUInt32BigEndian(byte[] bytes, int offset) =>
        ((uint)bytes[offset] << 24) |
        ((uint)bytes[offset + 1] << 16) |
        ((uint)bytes[offset + 2] << 8) |
        bytes[offset + 3];

    public static string Verify(string path)
    {
        IntPtr module = LoadLibraryEx(path, IntPtr.Zero, LoadLibraryAsDataFile);
        if (module == IntPtr.Zero)
            throw new InvalidOperationException("Could not load executable resources. Win32 error: " + Marshal.GetLastWin32Error());

        var found = new List<string>();
        try
        {
            EnumResourceNamesCallback callback = (h, type, name, parameter) =>
            {
                IntPtr group = FindResource(h, name, RtGroupIcon);
                if (group == IntPtr.Zero)
                    return true;

                IntPtr loaded = LoadResource(h, group);
                IntPtr data = loaded == IntPtr.Zero ? IntPtr.Zero : LockResource(loaded);
                uint size = SizeofResource(h, group);
                if (data == IntPtr.Zero || size < 6)
                    return true;

                int count = ReadUInt16(data, 4);
                for (int i = 0; i < count; i++)
                {
                    int entry = 6 + i * 14;
                    if ((uint)(entry + 14) > size)
                        break;

                    int width = Marshal.ReadByte(data, entry);
                    int height = Marshal.ReadByte(data, entry + 1);
                    width = width == 0 ? 256 : width;
                    height = height == 0 ? 256 : height;
                    int iconId = ReadUInt16(data, entry + 12);

                    if (width < 256 || height < 256)
                        continue;

                    IntPtr iconResource = FindResource(h, new IntPtr(iconId), RtIcon);
                    if (iconResource == IntPtr.Zero)
                        continue;

                    uint iconSize = SizeofResource(h, iconResource);
                    IntPtr iconLoaded = LoadResource(h, iconResource);
                    IntPtr iconData = iconLoaded == IntPtr.Zero ? IntPtr.Zero : LockResource(iconLoaded);
                    if (iconData == IntPtr.Zero || iconSize < 24)
                        continue;

                    byte[] header = new byte[24];
                    Marshal.Copy(iconData, header, 0, header.Length);
                    bool isPng =
                        header[0] == 0x89 && header[1] == 0x50 &&
                        header[2] == 0x4e && header[3] == 0x47 &&
                        header[4] == 0x0d && header[5] == 0x0a &&
                        header[6] == 0x1a && header[7] == 0x0a;

                    if (!isPng)
                        continue;

                    uint pngWidth = ReadUInt32BigEndian(header, 16);
                    uint pngHeight = ReadUInt32BigEndian(header, 20);
                    if (pngWidth >= 256 && pngHeight >= 256)
                        found.Add(pngWidth + "x" + pngHeight + " PNG icon resource");
                }

                return true;
            };

            if (!EnumResourceNames(module, RtGroupIcon, callback, IntPtr.Zero))
                throw new InvalidOperationException("Could not enumerate executable icon groups. Win32 error: " + Marshal.GetLastWin32Error());
        }
        finally
        {
            FreeLibrary(module);
        }

        if (found.Count == 0)
            throw new InvalidOperationException("The executable does not contain a 256x256-or-larger PNG icon resource.");

        return String.Join(", ", found);
    }
}
'@

if (-not ('PeIconInspector' -as [type])) {
    Add-Type -TypeDefinition $source
}

$result = [PeIconInspector]::Verify((Resolve-Path -LiteralPath $ExecutablePath).Path)
Write-Host "Verified embedded high-resolution application icon: $result"
