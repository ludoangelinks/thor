using System.Globalization;

namespace MremoteLP.Core.Updates;

public static class SemVersionComparer
{
    public static bool TryParse(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var s = text.Trim();
        if (s.Length > 0 && (s[0] == 'v' || s[0] == 'V'))
        {
            s = s[1..];
        }

        var cut = s.IndexOfAny(['-', '+']);
        if (cut >= 0)
        {
            s = s[..cut];
        }

        var parts = s.Split('.');
        if (parts.Length is < 1 or > 4)
        {
            return false;
        }

        var nums = new int[3];
        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                return false;
            }

            if (i < 3)
            {
                nums[i] = n;
            }
        }

        version = new Version(nums[0], nums[1], nums[2]);
        return true;
    }

    public static bool IsNewer(string candidate, string current) =>
        TryParse(candidate, out var c) && TryParse(current, out var k) && c > k;
}
