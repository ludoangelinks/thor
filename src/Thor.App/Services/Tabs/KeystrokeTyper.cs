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
    private static readonly TimeSpan PhysicalKeyDelay = TimeSpan.FromMilliseconds(25);
    private const ushort VkShift = 0x10;
    private const ushort VkControl = 0x11;
    private const ushort VkMenu = 0x12;

    /// <summary>
    /// S'arrête (faux) dès que le premier plan quitte Thor, pour ne jamais taper dans une autre application.
    /// <paramref name="physicalKeys"/> : vraies touches de la disposition (consoles Web type VMware qui ignorent l'Unicode).
    /// </summary>
    public static async Task<bool> TypeAsync(string text, bool physicalKeys = false, CancellationToken ct = default)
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
                _ => physicalKeys ? SendPhysical(c) : SendUnicode(c),
            };
            if (!sent)
            {
                return false;
            }

            await Task.Delay(physicalKeys ? PhysicalKeyDelay : KeyDelay, ct);
        }

        return true;
    }

    private static bool ForegroundIsThor()
    {
        var hwnd = GetForegroundWindow();
        return hwnd != IntPtr.Zero && GetWindowThreadProcessId(hwnd, out var pid) != 0 && pid == (uint)Environment.ProcessId;
    }

    private static bool SendVirtualKey(ushort vk) =>
        Send(Key(vk, Scan(vk, GetKeyboardLayout(0)), 0), Key(vk, Scan(vk, GetKeyboardLayout(0)), KeyEventKeyUp));

    // touche + Maj/Ctrl/Alt (AltGr = Ctrl+Alt) selon la disposition de Thor, avec code de balayage ; Unicode sinon
    private static bool SendPhysical(char c)
    {
        var layout = GetKeyboardLayout(0);
        var scan = VkKeyScanEx(c, layout);
        if (scan == -1 || (scan & 0xFF) == 0xFF)
        {
            return SendUnicode(c);
        }

        var vk = (ushort)(scan & 0xFF);
        var shiftState = (scan >> 8) & 0xFF;
        var modifiers = new List<ushort>(3);
        if ((shiftState & 2) != 0) { modifiers.Add(VkControl); }
        if ((shiftState & 4) != 0) { modifiers.Add(VkMenu); }
        if ((shiftState & 1) != 0) { modifiers.Add(VkShift); }

        var inputs = new List<Input>(modifiers.Count * 2 + 2);
        inputs.AddRange(modifiers.Select(m => Key(m, Scan(m, layout), 0)));
        inputs.Add(Key(vk, Scan(vk, layout), 0));
        inputs.Add(Key(vk, Scan(vk, layout), KeyEventKeyUp));
        inputs.AddRange(Enumerable.Reverse(modifiers).Select(m => Key(m, Scan(m, layout), KeyEventKeyUp)));
        return Send([.. inputs]);
    }

    private static ushort Scan(ushort vk, IntPtr layout) => (ushort)MapVirtualKeyEx(vk, 0, layout);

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

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern short VkKeyScanEx(char ch, IntPtr layout);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint threadId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
