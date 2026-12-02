using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MremoteLP.Core.Security;

/// <summary>DPAPI (portée utilisateur courant) par P/Invoke crypt32.</summary>
internal static class DpapiNative
{
    private const uint CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DataBlob dataIn, string? description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, uint flags, out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description, ref DataBlob entropy, IntPtr reserved, IntPtr prompt, uint flags, out DataBlob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr handle);

    public static byte[] Protect(byte[] data, byte[] entropy) => Run(data, entropy, true);

    public static byte[] Unprotect(byte[] data, byte[] entropy) => Run(data, entropy, false);

    private static byte[] Run(byte[] data, byte[] entropy, bool protect)
    {
        var input = Alloc(data);
        var extra = Alloc(entropy);
        try
        {
            DataBlob output;
            var ok = protect
                ? CryptProtectData(ref input, null, ref extra, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output)
                : CryptUnprotectData(ref input, IntPtr.Zero, ref extra, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out output);
            if (!ok)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            try
            {
                var result = new byte[output.cbData];
                Marshal.Copy(output.pbData, result, 0, output.cbData);
                if (!protect)
                {
                    Marshal.Copy(new byte[output.cbData], 0, output.pbData, output.cbData);
                }

                return result;
            }
            finally
            {
                LocalFree(output.pbData);
            }
        }
        finally
        {
            Free(input);
            Free(extra);
        }
    }

    private static DataBlob Alloc(byte[] bytes)
    {
        var ptr = Marshal.AllocHGlobal(Math.Max(bytes.Length, 1));
        Marshal.Copy(bytes, 0, ptr, bytes.Length);
        return new DataBlob { cbData = bytes.Length, pbData = ptr };
    }

    private static void Free(DataBlob blob)
    {
        Marshal.Copy(new byte[blob.cbData], 0, blob.pbData, blob.cbData);
        Marshal.FreeHGlobal(blob.pbData);
    }
}
