using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Thor.App.Services.Tabs;

/// <summary>Frappe un texte comme au clavier (SendInput Unicode) dans la fenêtre au premier plan.</summary>
internal static class KeystrokeTyper
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint KeyEventUnicode = 0x0004;
    private const ushort VkReturn = 0x0D;
    private const ushort VkTab = 0x09;
    private static readonly TimeSpan KeyDelay = TimeSpan.FromMilliseconds(8);

    /// <summary>S'arrête (faux) dès que le premier plan quitte Thor, pour ne jamais taper dans une autre application.</summary>
    public static async Task<bool> TypeAsync(string text, CancellationToken ct = default)
    {
        for (var i = 0; i < text.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (!ForegroundIsThor())
            {
                return false;
            }

            var c = text[i];
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                continue;
            }

            var sent = c switch
            {
                '\r' or '\n' => SendVirtualKey(VkReturn),
                '\t' => SendVirtualKey(VkTab),
                _ => SendUnicode(c),
            };
            if (!sent)
            {
                return false;
            }

            await Task.Delay(KeyDelay, ct);
        }

        return true;
    }

    private static bool ForegroundIsThor()
    {
        var hwnd = GetForegroundWindow();
        return hwnd != IntPtr.Zero && GetWindowThreadProcessId(hwnd, out var pid) != 0 && pid == (uint)Environment.ProcessId;
    }

    private static bool SendVirtualKey(ushort vk) => Send(Key(vk, 0, 0), Key(vk, 0, KeyEventKeyUp));

    private static bool SendUnicode(char c) => Send(Key(0, c, KeyEventUnicode), Key(0, c, KeyEventUnicode | KeyEventKeyUp));

    private static Input Key(ushort vk, ushort scan, uint flags) =>
        new() { Type = InputKeyboard, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = vk, Scan = scan, Flags = flags } } };

    private static bool Send(params Input[] inputs)
    {
        var sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (sent != inputs.Length)
        {
            Debug.WriteLine($"SendInput : {sent}/{inputs.Length}");
            return false;
        }

        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mouse;
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
