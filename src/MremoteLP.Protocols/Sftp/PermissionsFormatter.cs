namespace MremoteLP.Protocols;

/// <summary>Conversion entre mode Unix (0755) et notation « rwxr-xr-x ».</summary>
public static class PermissionsFormatter
{
    private const string Letters = "rwxrwxrwx";

    public static string Format(int mode)
    {
        var chars = new char[9];
        for (var i = 0; i < 9; i++)
        {
            var bit = 1 << (8 - i);
            chars[i] = (mode & bit) != 0 ? Letters[i] : '-';
        }

        if ((mode & 0x800) != 0)
        {
            chars[2] = chars[2] == 'x' ? 's' : 'S';
        }

        if ((mode & 0x400) != 0)
        {
            chars[5] = chars[5] == 'x' ? 's' : 'S';
        }

        if ((mode & 0x200) != 0)
        {
            chars[8] = chars[8] == 'x' ? 't' : 'T';
        }

        return new string(chars);
    }

    public static int FromFlags(
        bool ownerRead, bool ownerWrite, bool ownerExecute,
        bool groupRead, bool groupWrite, bool groupExecute,
        bool othersRead, bool othersWrite, bool othersExecute)
    {
        var mode = 0;
        mode |= ownerRead ? 0x100 : 0;
        mode |= ownerWrite ? 0x80 : 0;
        mode |= ownerExecute ? 0x40 : 0;
        mode |= groupRead ? 0x20 : 0;
        mode |= groupWrite ? 0x10 : 0;
        mode |= groupExecute ? 0x8 : 0;
        mode |= othersRead ? 0x4 : 0;
        mode |= othersWrite ? 0x2 : 0;
        mode |= othersExecute ? 0x1 : 0;
        return mode;
    }

    /// <summary>Représentation octale sur 4 chiffres (ex. « 0755 »).</summary>
    public static string ToOctal(int mode) => Convert.ToString(mode & 0xFFF, 8).PadLeft(4, '0');

    public static bool TryParseOctal(string? text, out int mode)
    {
        mode = 0;
        if (string.IsNullOrWhiteSpace(text) || text.Length > 4)
        {
            return false;
        }

        try
        {
            mode = Convert.ToInt32(text.Trim(), 8) & 0xFFF;
            return true;
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException or OverflowException)
        {
            return false;
        }
    }
}
